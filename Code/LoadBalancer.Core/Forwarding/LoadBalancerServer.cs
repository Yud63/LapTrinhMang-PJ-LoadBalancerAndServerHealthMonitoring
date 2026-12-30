using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using LoadBalancer.Core.Health;
using Shared.Logging;
using Shared.Protocol;

namespace LoadBalancer.Core.Forwarding;

// Server TCP của Load Balancer: nhận nhiều Client cùng lúc, chọn Backend theo thuật toán,
// chuyển tiếp request, thử lại một lần khi Backend lỗi và ghi log.
public sealed class LoadBalancerServer : ILoadBalancerControl, IDisposable
{
    private const string Component = "LB";

    private sealed record AlgorithmEntry(string Name, ILoadBalancingAlgorithm Impl);

    // Reply là byte sẽ gửi cho Client: nguyên văn trả lời của backend, hoặc ERROR do LB tạo ra.
    private sealed record RouteResult(
        byte[] Reply, string Algorithm, string? Backend, string Status, long ElapsedMs);

    private sealed record ClientRequest(RequestMessage Message, byte[] Raw);

    private readonly LoadBalancerConfig _config;
    private readonly Logger _logger;
    private readonly BackendPool _pool = new();
    private readonly RequestForwarder _forwarder;
    private readonly ConcurrentDictionary<string, long> _totals = new();
    private readonly Dictionary<string, AlgorithmEntry> _algorithms;
    private readonly object _selectLock = new();
    private readonly CancellationTokenSource _stop = new();
    private volatile AlgorithmEntry _current;
    private readonly HealthChecker? _healthChecker;
    private TcpListener? _listener;
    private Task? _acceptLoop;

    // pinger: cách gửi PING tới backend (mặc định là TCP thật, test có thể truyền bản giả).
    // runHealthCheck = false: không chạy health check (dùng trong các test không cần PING).
    public LoadBalancerServer(LoadBalancerConfig config, Logger logger,
                              IBackendPinger? pinger = null, bool runHealthCheck = true)
    {
        _config = config;
        _logger = logger;
        _forwarder = new RequestForwarder(config);

        _algorithms = new Dictionary<string, AlgorithmEntry>
        {
            [Algorithms.RoundRobin] = new(Algorithms.RoundRobin, new RoundRobinAlgorithm()),
            [Algorithms.LeastConnections] = new(Algorithms.LeastConnections, new LeastConnectionsAlgorithm())
        };
        _current = _algorithms.TryGetValue(config.Algorithm, out var entry)
            ? entry
            : throw new ArgumentException($"thuat toan khong hop le: {config.Algorithm}");

        foreach (var b in config.Backends)
            _pool.Add(new Backend(b.Name, b.Host, b.Port));

        if (runHealthCheck)
        {
            pinger ??= new TcpBackendPinger(config.ConnectMs, config.HealthCheck.TimeoutMs, config.MaxMessageBytes);
            _healthChecker = new HealthChecker(_pool, config.HealthCheck, pinger, logger);
            _healthChecker.StateChanged += OnHealthStateChanged;
        }
    }

    // Danh sách backend dùng chung. TV3 (health check) lấy từ đây để PING từng backend.
    public BackendPool Pool => _pool;

    // Cổng đang nghe thật sự (hữu ích khi test với ListenPort = 0).
    public int Port => ((IPEndPoint)_listener!.LocalEndpoint).Port;

    public string Algorithm => _current.Name;

    public event Action<BackendStateChangedEventArgs>? BackendStateChanged;
    public event Action<RequestRoutedEventArgs>? RequestRouted;
    public event Action<string>? LogWritten;

    // ---------- Chạy / dừng ----------

    public void Start()
    {
        _listener = new TcpListener(IPAddress.Any, _config.ListenPort);
        _listener.Start();
        Log(LogLevel.Info, "start", ("port", Port), ("algo", Algorithm), ("backends", _pool.GetAll().Count));
        // GUI gọi Start() trên luồng giao diện (có SynchronizationContext). Nếu để vòng lặp chạy thẳng
        // ở đây thì mọi "await" sau đó sẽ quay lại luồng giao diện, và Dispose() (đang chờ trên chính
        // luồng đó) sẽ bị treo. Task.Run cho vòng lặp chạy trên thread pool, không dính luồng giao diện.
        TcpListener listener = _listener;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(listener));
        if (_healthChecker is not null) Task.Run(() => _healthChecker.Start()).GetAwaiter().GetResult();
    }

    public async Task StopAsync()
    {
        _stop.Cancel();
        // ConfigureAwait(false): không quay lại luồng gọi sau mỗi await.
        if (_healthChecker is not null) await _healthChecker.StopAsync().ConfigureAwait(false);
        if (_acceptLoop is not null) await _acceptLoop.ConfigureAwait(false);
        _listener?.Stop();
        Log(LogLevel.Info, "stop");
    }

    // Task.Run: StopAsync chạy trên thread pool nên không chờ luồng giao diện, đóng cửa sổ không bị treo.
    public void Dispose() => Task.Run(StopAsync).GetAwaiter().GetResult();

    private async Task AcceptLoopAsync(TcpListener listener)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await listener.AcceptTcpClientAsync(_stop.Token);
                // Không await: quay lại nhận Client kế tiếp ngay, đây là chỗ xử lý đồng thời.
                _ = HandleClientAsync(client);
            }
            catch (OperationCanceledException)
            {
                break; // đang dừng server
            }
            catch (SocketException ex)
            {
                Log(LogLevel.Error, "accept_error", ("code", ex.SocketErrorCode));
            }
        }
    }

    // ---------- Điều khiển từ GUI ----------

    public IReadOnlyList<BackendInfo> GetBackends() =>
        _pool.GetAll()
            .Select(b => new BackendInfo(b.Name, b.Host, b.Port, b.State, b.ActiveConnections,
                                         _totals.GetValueOrDefault(b.Name)))
            .ToList();

    public bool SetBackendEnabled(string name, bool enabled)
    {
        Backend? backend = _pool.GetAll().FirstOrDefault(b => b.Name == name);
        if (backend is null) return false;

        BackendState oldState = backend.State;
        if (enabled) backend.Enable(); else backend.Disable();

        Log(LogLevel.Info, "admin", ("action", enabled ? "enable" : "disable"), ("backend", name));
        if (backend.State != oldState)
            RaiseStateChanged(name, oldState, backend.State, "admin");
        return true;
    }

    public bool SetAlgorithm(string algorithm)
    {
        if (!_algorithms.TryGetValue(algorithm, out var entry)) return false;

        _current = entry;
        Log(LogLevel.Info, "admin", ("action", "set_algorithm"), ("algo", entry.Name));
        return true;
    }

    // ---------- Đổi trạng thái backend ----------

    // Chỉ lỗi KẾT NỐI khi chuyển tiếp mới tính là một lần lỗi (đặc tả mục 7), để phát hiện backend chết nhanh hơn.
    // Kết quả PING/PONG do HealthChecker tự báo.
    private void ReportBackendFailure(Backend backend, string reason)
    {
        if (backend.ReportFailure(_config.HealthCheck.FailThreshold))
            RaiseStateChanged(backend.Name, BackendState.Up, BackendState.Down, reason);
    }

    // HealthChecker đã tự ghi log vào file; ở đây chỉ báo GUI (sự kiện và khung log).
    private void OnHealthStateChanged(Backend backend, BackendState oldState, BackendState newState)
    {
        Log(LogLevel.Info, "backend_state", writeFile: false, ("backend", backend.Name),
            ("from", oldState.ToString().ToUpperInvariant()), ("to", newState.ToString().ToUpperInvariant()));
        Raise(BackendStateChanged, new BackendStateChangedEventArgs(
            DateTimeOffset.Now, backend.Name, oldState, newState, "health_check"));
    }

    private void RaiseStateChanged(string name, BackendState oldState, BackendState newState, string reason)
    {
        Log(newState == BackendState.Down ? LogLevel.Warn : LogLevel.Info, "backend_state",
            ("backend", name), ("from", oldState.ToString().ToUpperInvariant()),
            ("to", newState.ToString().ToUpperInvariant()), ("reason", reason));
        Raise(BackendStateChanged, new BackendStateChangedEventArgs(DateTimeOffset.Now, name, oldState, newState, reason));
    }

    // ---------- Xử lý một Client ----------

    private async Task HandleClientAsync(TcpClient client)
    {
        // Mọi lỗi được bắt trong hàm này, nên 1 Client lỗi không ảnh hưởng Client khác.
        using (client)
        {
            string remote = "?";
            string? requestId = null;
            bool replied = false;
            NetworkStream? stream = null;
            try
            {
                remote = client.Client.RemoteEndPoint?.ToString() ?? "?";
                Log(LogLevel.Info, "connect", ("client", remote));
                stream = client.GetStream();

                ClientRequest? incoming = await ReadRequestAsync(stream, remote);
                if (incoming is null) return;
                RequestMessage request = incoming.Message;
                requestId = request.Id;

                var timer = Stopwatch.StartNew();
                RouteResult result;
                ErrorMessage? invalid = RequestValidator.Validate(request);
                if (invalid is not null)
                    result = new RouteResult(Encode(invalid), Algorithm, null, invalid.Code, 0);   // không gửi tới Backend
                else
                    result = await RouteAsync(request, incoming.Raw);

                await SendAsync(stream, result.Reply);
                replied = true;
                LogRequest(request, result, timer.ElapsedMilliseconds);
            }
            catch (OperationCanceledException)
            {
                // server đang dừng, hoặc ghi trả lời cho Client bị quá giờ
            }
            catch (Exception ex)
            {
                // Client ngắt đột ngột hoặc lỗi không lường trước: ghi log, LB vẫn chạy.
                Log(LogLevel.Error, "client_error", ("client", remote), ("reason", ex.Message));

                // Lỗi không lường trước (không phải do Client ngắt) thì báo INTERNAL cho Client (đặc tả mục 5).
                if (stream is not null && !replied && ex is not (IOException or SocketException))
                    await TrySendInternalErrorAsync(stream, requestId);
            }
            finally
            {
                Log(LogLevel.Info, "disconnect", ("client", remote));
            }
        }
    }

    private async Task TrySendInternalErrorAsync(Stream stream, string? id)
    {
        try
        {
            await SendAsync(stream, Encode(new ErrorMessage(id, ErrorCodes.Internal, "loi noi bo cua Load Balancer")));
        }
        catch (Exception)
        {
            // Client đã đi rồi thì thôi.
        }
    }

    // Đọc và kiểm tra khung gói. Trả null nếu không có request để xử lý (đã trả lỗi hoặc đóng kết nối).
    private async Task<ClientRequest?> ReadRequestAsync(NetworkStream stream, string remote)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(_config.ClientReadMs);

        try
        {
            byte[]? raw = await FrameCodec.ReadFrameAsync(stream, _config.MaxMessageBytes, timeout.Token);
            if (raw is null)
            {
                Log(LogLevel.Warn, "client_closed", ("client", remote));
                return null;
            }

            // Giữ byte gốc để chuyển tiếp nguyên văn; bản đã đọc dùng để kiểm tra.
            switch (MessageSerializer.Deserialize(raw))
            {
                case RequestMessage request:
                    return new ClientRequest(request, raw);
                default:
                    await RejectAsync(stream, remote,
                        new ErrorMessage(null, ErrorCodes.InvalidRequest, "chi nhan message type REQUEST"));
                    return null;
            }
        }
        catch (ProtocolException ex)
        {
            await RejectAsync(stream, remote, ex.ToErrorMessage());
            return null;
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
        {
            // Gói chưa nhận đủ thì không xử lý, chỉ đóng kết nối.
            Log(LogLevel.Warn, "client_read_timeout", ("client", remote));
            return null;
        }
    }

    private async Task RejectAsync(Stream stream, string remote, ErrorMessage error)
    {
        Log(LogLevel.Warn, "bad_request", ("client", remote), ("code", error.Code), ("reason", error.Message));
        await SendAsync(stream, Encode(error));
    }

    private static byte[] Encode(ErrorMessage error) => MessageSerializer.Serialize(error);

    private async Task SendAsync(Stream stream, byte[] frame)
    {
        // Ghi cũng cần timeout, phòng khi Client không chịu nhận dữ liệu.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(_config.ClientReadMs);
        await FrameCodec.WriteFrameAsync(stream, frame, _config.MaxMessageBytes, timeout.Token);
    }

    // ---------- Chọn backend, chuyển tiếp, thử lại (đặc tả mục 8) ----------

    private async Task<RouteResult> RouteAsync(RequestMessage request, byte[] rawRequest)
    {
        AlgorithmEntry algo = _current;   // giữ nguyên thuật toán trong suốt request, dù GUI đổi giữa chừng
        Backend? failed = null;
        BackendFailureException? lastFailure = null;

        for (int attempt = 1; attempt <= 2; attempt++)
        {
            Backend? backend = Acquire(algo, failed);
            if (backend is null)
            {
                // Lần 1: không có backend UP nào. Lần 2: không còn backend khác để thử lại,
                // nên trả lỗi của lần 1.
                ErrorMessage error = lastFailure is null
                    ? new ErrorMessage(request.Id, ErrorCodes.NoBackendAvailable, "khong co Backend nao dang UP")
                    : ToError(request, lastFailure);
                return new RouteResult(Encode(error), algo.Name, failed?.Name, error.Code, 0);
            }

            try
            {
                BackendReply reply = await _forwarder.ForwardAsync(backend, rawRequest, _stop.Token);

                if (reply.Message is ResponseMessage ok)
                {
                    _totals.AddOrUpdate(backend.Name, 1, (_, n) => n + 1);
                    return new RouteResult(reply.Raw, algo.Name, backend.Name, "OK", ok.ElapsedMs);
                }

                // Backend trả ERROR: chuyển nguyên văn cho Client, không thử lại.
                return new RouteResult(reply.Raw, algo.Name, backend.Name, ((ErrorMessage)reply.Message).Code, 0);
            }
            catch (BackendFailureException ex)
            {
                lastFailure = ex;
                failed = backend;
                Log(LogLevel.Warn, "backend_failure", ("id", request.Id), ("backend", backend.Name),
                    ("kind", ex.Kind), ("reason", ex.Message), ("attempt", attempt));

                // Lỗi connect cũng tính là một lần lỗi để phát hiện backend chết nhanh hơn.
                if (ex.Kind == FailureKind.Connect)
                    ReportBackendFailure(backend, ex.Message);
            }
            finally
            {
                backend.ConnectionClosed();   // luôn giảm số kết nối, kể cả khi lỗi
            }
        }

        ErrorMessage final = ToError(request, lastFailure!);
        return new RouteResult(Encode(final), algo.Name, failed?.Name, final.Code, 0);
    }

    // Chọn backend và tăng số kết nối trong cùng một khóa, để hai request đến cùng lúc
    // không cùng chọn một backend theo Least Connections.
    private Backend? Acquire(AlgorithmEntry algo, Backend? exclude)
    {
        lock (_selectLock)
        {
            Backend? backend = algo.Impl.Select(_pool, exclude);
            backend?.ConnectionOpened();
            return backend;
        }
    }

    private static ErrorMessage ToError(RequestMessage request, BackendFailureException failure) =>
        failure.Kind == FailureKind.Timeout
            ? new ErrorMessage(request.Id, ErrorCodes.Timeout, "Backend khong tra loi kip")
            : new ErrorMessage(request.Id, ErrorCodes.BackendError, "Loi ket noi toi Backend");

    // ---------- Log và sự kiện ----------

    private void LogRequest(RequestMessage request, RouteResult result, long totalMs)
    {
        Log(result.Status == "OK" ? LogLevel.Info : LogLevel.Warn, "request",
            ("id", request.Id), ("op", request.Op), ("algo", result.Algorithm), ("backend", result.Backend),
            ("elapsedMs", totalMs), ("backendMs", result.ElapsedMs), ("status", result.Status));

        Raise(RequestRouted, new RequestRoutedEventArgs(DateTimeOffset.Now, request.Id, request.Op,
            result.Algorithm, result.Backend, result.ElapsedMs, totalMs, result.Status));
    }

    private void Log(LogLevel level, string eventName, params (string Key, object? Value)[] fields) =>
        Log(level, eventName, true, fields);

    private void Log(LogLevel level, string eventName, bool writeFile, params (string Key, object? Value)[] fields)
    {
        if (writeFile) _logger.Write(level, eventName, fields);

        if (LogWritten is not null)
        {
            string line = LogFormatter.Format(DateTimeOffset.Now, level, Component,
                LogFormatter.BuildContent(eventName, fields));
            Raise(LogWritten, line);
        }
    }

    // Lỗi trong hàm của GUI không được làm hỏng việc xử lý request.
    private static void Raise<T>(Action<T>? handler, T argument)
    {
        try { handler?.Invoke(argument); }
        catch (Exception) { }
    }
}
