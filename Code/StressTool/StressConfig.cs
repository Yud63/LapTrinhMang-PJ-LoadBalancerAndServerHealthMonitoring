using Shared.Config;
using Shared.Protocol;

namespace StressTool;

// Các thông số đọc từ file Code/config/client.local.json (hoặc client.sample.json).
// StressTool dùng chung file cấu hình của Client vì cùng là "người gửi request tới Load Balancer".
// Tên thuộc tính ở đây khớp với tên trường trong file JSON (không phân biệt hoa/thường);
// trường nào file có mà lớp này không có (ví dụ clientId) thì được bỏ qua.
//
// IP và port KHÔNG có giá trị mặc định trong code vì đề bài cấm hard-code:
// thiếu trong file config thì Validate() sẽ báo lỗi rõ ràng.
public class StressConfig
{
    public string LbHost { get; set; } = "";     // địa chỉ IP/tên máy của Load Balancer
    public int LbPort { get; set; }              // cổng Load Balancer đang lắng nghe

    public int ConnectMs { get; set; } = 2000;         // chờ mở kết nối tối đa (ms)
    public int ReadTimeoutMs { get; set; } = 15000;    // chờ nhận trả lời tối đa (ms)
    public int MaxMessageBytes { get; set; } = ProtocolLimits.DefaultMaxMessageBytes;

    public string LogDir { get; set; } = "logs";       // thư mục ghi file log (file client không có thì dùng "logs")

    // Kiểm tra giá trị sau khi đọc file. Sai thì ném ConfigException.
    public void Validate()
    {
        ConfigCheck.RequireNotEmpty("lbHost", LbHost);
        ConfigCheck.RequirePort("lbPort", LbPort);
        ConfigCheck.RequirePositive("connectMs", ConnectMs);
        ConfigCheck.RequirePositive("readTimeoutMs", ReadTimeoutMs);
        ConfigCheck.RequirePositive("maxMessageBytes", MaxMessageBytes);
        ConfigCheck.RequireNotEmpty("logDir", LogDir);
    }
}
