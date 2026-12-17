namespace Shared.Config;

// Lỗi riêng cho việc đọc/kiểm tra file cấu hình.
// Tại sao tạo riêng? Để chỗ gọi (Program) bắt đúng loại lỗi này
// và in ra câu thông báo rõ ràng, thay vì để chương trình sập với lỗi khó hiểu.
public class ConfigException : Exception
{
    public ConfigException(string message) : base(message)
    {
    }

    // inner = lỗi gốc (ví dụ lỗi đọc file), giữ lại để tra cứu khi cần
    public ConfigException(string message, Exception inner) : base(message, inner)
    {
    }
}
