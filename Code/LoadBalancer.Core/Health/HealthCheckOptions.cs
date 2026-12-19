using Shared.Config;

namespace LoadBalancer.Core.Health;

// Tham số health check. Tên trường khớp mục "healthCheck" trong lb config
// nên ConfigLoader đọc thẳng vào được. Không ghi cứng số trong code.
public sealed record HealthCheckOptions
{
    public required int IntervalMs { get; init; }
    public required int TimeoutMs { get; init; }
    public required int FailThreshold { get; init; }
    public required int RecoverThreshold { get; init; }

    public void Validate()
    {
        ConfigCheck.RequirePositive("healthCheck.intervalMs", IntervalMs);
        ConfigCheck.RequirePositive("healthCheck.timeoutMs", TimeoutMs);
        ConfigCheck.RequirePositive("healthCheck.failThreshold", FailThreshold);
        ConfigCheck.RequirePositive("healthCheck.recoverThreshold", RecoverThreshold);
    }
}