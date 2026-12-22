namespace LoadBalancer.Core.Health;

// Gửi một PING tới backend. Trả true nếu nhận được PONG hợp lệ,
// false nếu lỗi kết nối, quá giờ, hoặc phản hồi không phải PONG.
public interface IBackendPinger
{
    Task<bool> PingAsync(Backend backend, CancellationToken cancellationToken);
}