using Shared.Logging;

namespace LoadBalancer.Core.Health;

// Mỗi intervalMs hỏi thăm (PING) tất cả backend không bị DISABLED,
// rồi báo kết quả cho Backend để nó tự đổi trạng thái UP/DOWN (đặc tả mục 7).
public sealed class HealthChecker(
    BackendPool pool,
    HealthCheckOptions options,
    IBackendPinger pinger,
    Logger log)
{
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;

    // Báo cho LB biết backend vừa đổi trạng thái (để báo GUI). Tham số: backend, trạng thái cũ, trạng thái mới.
    public event Action<Backend, BackendState, BackendState>? StateChanged;

    public void Start()
    {
        options.Validate();
        log.Info("health_start", ("intervalMs", options.IntervalMs), ("timeoutMs", options.TimeoutMs));
        _loop = RunLoopAsync(_stop.Token);
    }

    public async Task StopAsync()
    {
        _stop.Cancel();
        if (_loop is not null)
        {
            await _loop;
        }
        log.Info("health_stop");
    }

    private async Task RunLoopAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(options.IntervalMs));
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                await RunOnceAsync(token);
            }
        }
        catch (OperationCanceledException)
        {
            // đang dừng health check
        }
    }

    // Một vòng kiểm tra: hỏi thăm các backend cùng lúc. Public để test gọi trực tiếp.
    public async Task RunOnceAsync(CancellationToken token = default)
    {
        var targets = pool.GetAll().Where(b => b.State != BackendState.Disabled).ToList();
        await Task.WhenAll(targets.Select(b => CheckOneAsync(b, token)));
    }

    private async Task CheckOneAsync(Backend backend, CancellationToken token)
    {
        BackendState previous = backend.State;
        string before = previous.ToString().ToUpperInvariant();

        bool ok;
        try
        {
            ok = await pinger.PingAsync(backend, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return; // đang dừng, không tính là lỗi của backend
        }
        catch (Exception)
        {
            ok = false;
        }

        bool changed = ok
            ? backend.ReportSuccess(options.RecoverThreshold)
            : backend.ReportFailure(options.FailThreshold);

        if (!ok && before != "DOWN")
        {
            log.Warn("ping_failed", ("backend", backend.Name));
        }

        if (changed)
        {
            log.Info("backend_state",
                ("backend", backend.Name),
                ("from", before),
                ("to", backend.State.ToString().ToUpperInvariant()));
            StateChanged?.Invoke(backend, previous, backend.State);
        }
    }
}