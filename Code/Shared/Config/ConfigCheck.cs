namespace Shared.Config;

// Các hàm kiểm tra giá trị cấu hình. Đặc tả 04.md: "Dữ liệu sai thì trả lỗi rõ ràng",
// nên đọc xong file config phải kiểm tra rồi mới dùng.
// Sai thì ném ConfigException kèm tên trường để người sửa biết sửa chỗ nào.
public static class ConfigCheck
{
    // Số phải lớn hơn 0 (dùng cho timeout, số lượng...)
    public static void RequirePositive(string fieldName, int value)
    {
        if (value <= 0)
        {
            throw new ConfigException("Cau hinh '" + fieldName
                                      + "' phai lon hon 0 (dang la " + value + ")");
        }
    }

    // Port hợp lệ trong khoảng 1..65535
    public static void RequirePort(string fieldName, int value)
    {
        if (value < 1 || value > 65535)
        {
            throw new ConfigException("Cau hinh '" + fieldName
                                      + "' phai trong khoang 1-65535 (dang la " + value + ")");
        }
    }

    // Chuỗi không được rỗng (ví dụ địa chỉ IP)
    public static void RequireNotEmpty(string fieldName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ConfigException("Cau hinh '" + fieldName + "' dang bi thieu hoac rong");
        }
    }
}
