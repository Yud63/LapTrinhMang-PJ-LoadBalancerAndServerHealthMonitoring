namespace LoadBalancer.Core;

// Tên thuật toán dùng trong config, GUI và log.
public static class Algorithms
{
    public const string RoundRobin = "ROUND_ROBIN";
    public const string LeastConnections = "LEAST_CONNECTIONS";
}

// Ảnh chụp trạng thái của một backend tại một thời điểm. GUI đọc để vẽ bảng.
public sealed record BackendInfo(
    string Name,
    string Host,
    int Port,
    BackendState State,
    int ActiveConnections,   // số kết nối LB -> backend đang mở
    long TotalRequests);     // số request backend này đã xử lý thành công

// Sự kiện: một backend đổi trạng thái (health check hoặc admin bật/tắt).
public sealed record BackendStateChangedEventArgs(
    DateTimeOffset Time,
    string Name,
    BackendState OldState,
    BackendState NewState,
    string Reason);

// Sự kiện: LB vừa xử lý xong một request.
public sealed record RequestRoutedEventArgs(
    DateTimeOffset Time,
    string Id,
    string Op,
    string Algorithm,
    string? Backend,         // null nếu chưa chọn được backend (lỗi từ trước)
    long ElapsedMs,          // thời gian backend xử lý (0 nếu lỗi)
    long TotalMs,            // thời gian LB xử lý cả request
    string Status);          // "OK" hoặc mã lỗi, ví dụ TIMEOUT

// Hợp đồng giữa Core và GUI quản trị (Loan).
//
// Lưu ý quan trọng: các event được gọi từ luồng mạng, KHÔNG phải luồng giao diện.
// GUI phải chuyển sang luồng giao diện (Control.BeginInvoke) trước khi cập nhật màn hình.
public interface ILoadBalancerControl
{
    // Thuật toán đang dùng: Algorithms.RoundRobin hoặc Algorithms.LeastConnections.
    string Algorithm { get; }

    // Danh sách backend kèm số liệu. GUI gọi định kỳ (ví dụ mỗi giây) để làm mới bảng.
    IReadOnlyList<BackendInfo> GetBackends();

    // Admin bật/tắt backend. Trả false nếu không có backend tên đó.
    // Tắt: backend chuyển DISABLED, request đang xử lý vẫn chạy xong.
    bool SetBackendEnabled(string name, bool enabled);

    // Admin đổi thuật toán. Trả false nếu tên không hợp lệ.
    bool SetAlgorithm(string algorithm);

    event Action<BackendStateChangedEventArgs>? BackendStateChanged;
    event Action<RequestRoutedEventArgs>? RequestRouted;

    // Mỗi dòng log (đúng định dạng đặc tả mục 9) để GUI hiện trong khung log.
    event Action<string>? LogWritten;
}
