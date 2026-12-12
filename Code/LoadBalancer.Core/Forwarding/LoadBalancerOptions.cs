namespace LoadBalancer.Core.Forwarding;

// Các tham số LB cần để chạy. Giá trị lấy từ Code/config, không ghi cứng trong code.
public sealed record LoadBalancerOptions
{
    public required int ListenPort { get; init; }

    // Tạm thời chỉ có 1 Backend cố định. Sau này thay bằng BackendPool của TV3.
    public required string BackendHost { get; init; }
    public required int BackendPort { get; init; }

    public required int MaxMessageBytes { get; init; }
    public required int ConnectMs { get; init; }
    public required int ReadMs { get; init; }        // chờ Backend trả lời
    public required int ClientReadMs { get; init; }  // chờ Client gửi request
}
