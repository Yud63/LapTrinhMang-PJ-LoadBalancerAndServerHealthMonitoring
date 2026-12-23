using System.Net;
using System.Net.Sockets;
using LoadBalancer.Core;
using LoadBalancer.Core.Health;
using Shared.Logging;

namespace LoadBalancer.App;

// Lớp tạm cho GUI khi LoadBalancerServer của TV2 chưa triển khai ILoadBalancerControl.
// Phần nhận và chuyển request nằm trong CoreAdapter.Tcp.cs.
internal partial class CoreAdapter : ILoadBalancerControl, IDisposable
{
    private readonly DashboardConfig config;
    private readonly BackendPool pool = new BackendPool();
    private readonly Dictionary<Backend, long> totals = new Dictionary<Backend, long>();
    private readonly Dictionary<Backend, BackendState> previous = new Dictionary<Backend, BackendState>();
    private readonly object gate = new object();
    private readonly Logger logger;
    private string algorithm;

    public event Action<BackendStateChangedEventArgs>? BackendStateChanged;
    public event Action<RequestRoutedEventArgs>? RequestRouted;
    public event Action<string>? LogWritten;

    public CoreAdapter(DashboardConfig settings, bool mock)
    {
        settings.Validate();
        config = settings;
        algorithm = config.Algorithm;
        logger = new Logger("LB", config.LogDir, writeConsole: false);

        foreach (ServerAddress address in config.Backends)
        {
            Backend server = new Backend(address.Name, address.Host, address.Port);
            pool.Add(server);
            totals[server] = 0;
            previous[server] = server.State;
        }

        if (mock)
            LoadMockData();
        else
            listener = new TcpListener(IPAddress.Loopback, config.ListenPort);
    }

    // Chỉ dùng khi khởi động với --mock. Không mở cổng mạng ở chế độ này.
    private void LoadMockData()
    {
        IReadOnlyList<Backend> servers = pool.GetAll();
        totals[servers[0]] = 12;
        if (servers.Count >= 2)
            servers[1].ReportFailure(1);
        if (servers.Count >= 3)
            servers[2].Disable();
    }

    // Mỗi phần tử trả về tương ứng với một dòng trên giao diện.
    public IReadOnlyList<BackendInfo> GetBackends()
    {
        List<BackendInfo> rows = new List<BackendInfo>();
        lock (gate)
        {
            foreach (Backend server in pool.GetAll())
            {
                BackendInfo row = new BackendInfo(server.Name, server.Host, server.Port,
                    server.State, server.ActiveConnections, totals[server]);
                rows.Add(row);
            }
        }
        return rows;
    }

    public bool SetBackendEnabled(string name, bool enabled)
    {
        bool found = false;
        lock (gate)
        {
            foreach (Backend server in pool.GetAll())
            {
                if (server.Name != name)
                    continue;

                if (enabled)
                    server.Enable();
                else
                    server.Disable();
                found = true;
                break;
            }
        }

        if (found)
            PublishStates("admin");
        return found;
    }

    public string Algorithm
    {
        get
        {
            lock (gate)
            {
                return algorithm;
            }
        }
    }

    public bool SetAlgorithm(string next)
    {
        if (next != Algorithms.RoundRobin && next != Algorithms.LeastConnections)
            return false;

        lock (gate)
        {
            algorithm = next;
        }
        return true;
    }

    // So sánh trạng thái cũ và mới để không ghi lặp cùng một sự kiện.
    private void PublishStates(string reason)
    {
        foreach (Backend server in pool.GetAll())
        {
            BackendState oldState;
            BackendState newState;
            lock (gate)
            {
                oldState = previous[server];
                newState = server.State;
                previous[server] = newState;
            }

            if (oldState == newState)
                continue;

            Log(LogLevel.Info, "backend_state", ("backend", server.Name),
                ("from", oldState.ToString().ToUpperInvariant()),
                ("to", newState.ToString().ToUpperInvariant()), ("reason", reason));

            BackendStateChangedEventArgs change = new BackendStateChangedEventArgs(
                DateTimeOffset.Now, server.Name, oldState, newState, reason);
            BackendStateChanged?.Invoke(change);
        }
    }

    private void Log(LogLevel level, string name, params (string, object?)[] fields)
    {
        logger.Write(level, name, fields);
        string content = LogFormatter.BuildContent(name, fields);
        string line = LogFormatter.Format(DateTimeOffset.Now, level, "LB", content);
        LogWritten?.Invoke(line);
    }

    // Hai việc chạy cùng lúc trong chế độ TCP là nhận request và kiểm tra sức khỏe.
    private readonly TcpListener? listener;
    private readonly CancellationTokenSource stop = new CancellationTokenSource();
    private Task worker = Task.CompletedTask;

    public void Start()
    {
        if (listener == null)
        {
            PublishStates("mock");
            return;
        }

        listener.Start();
        Log(LogLevel.Info, "start", ("port", config.ListenPort));
        worker = Task.Run(RunServerAsync);
    }

    private async Task RunServerAsync()
    {
        if (listener == null)
            return;

        Task acceptClients = AcceptAsync(listener, stop.Token);
        Task checkHealth = CheckHealthAsync(stop.Token);
        await Task.WhenAll(acceptClients, checkHealth);
    }

    // HealthChecker của nhóm tự xử lý PING/PONG và số lần lỗi liên tiếp.
    private async Task CheckHealthAsync(CancellationToken token)
    {
        HealthCheckOptions options = config.HealthCheck;
        TcpBackendPinger pinger = new TcpBackendPinger(config.ConnectMs, options.TimeoutMs, config.MaxMessageBytes);
        Logger healthLog = new Logger("HEALTH", config.LogDir, false);
        HealthChecker checker = new HealthChecker(pool, options, pinger, healthLog);

        using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMilliseconds(options.IntervalMs));
        while (await timer.WaitForNextTickAsync(token))
        {
            await checker.RunOnceAsync(token);
            PublishStates("health");
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        try
        {
            worker.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            // Đóng cửa sổ trong lúc đang đợi kết nối hoặc đợi lần kiểm tra tiếp theo.
        }
        finally
        {
            if (listener != null)
            {
                listener.Stop();
                Log(LogLevel.Info, "stop");
            }
            stop.Dispose();
        }
    }
}
