namespace StressTool;

// Kết quả của MỘT request, để tính thống kê và ghi file CSV.
public class RequestResult
{
    public DateTimeOffset Time { get; set; }      // thời điểm bắt đầu gửi request
    public string Id { get; set; } = "";          // mã request, ví dụ s01-000001
    public string Op { get; set; } = "";          // loại request: ECHO, COMPUTE hoặc DELAY
    public bool Ok { get; set; }                  // true nếu nhận RESPONSE thành công
    public string ErrorCode { get; set; } = "";   // mã lỗi theo 04.md mục 5 (rỗng nếu Ok)
    public string Backend { get; set; } = "";     // backend đã xử lý (B1, B2...) lấy từ RESPONSE
    public long LatencyMs { get; set; }           // thời gian client chờ, đo bằng Stopwatch (ms)
}
