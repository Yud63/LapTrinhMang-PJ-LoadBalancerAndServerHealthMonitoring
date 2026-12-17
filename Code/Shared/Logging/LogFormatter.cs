using System.Globalization;
using System.Text;

namespace Shared.Logging;

// Biến thông tin thành MỘT dòng log đúng định dạng đặc tả 04.md mục 9:
//
//   <thời điểm ISO 8601> | <mức> | <thành phần> | <nội dung dạng khóa=giá trị>
//   2026-12-10T22:30:15.123+07:00 | INFO | LB | request id=c01-000123 op=COMPUTE backend=B2
public static class LogFormatter
{
    // Ghép 4 phần thành một dòng.
    public static string Format(DateTimeOffset time, LogLevel level, string component, string content)
    {
        // "fff" = 3 chữ số mili giây, "zzz" = múi giờ dạng +07:00
        string timeText = time.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture);
        string levelText = level.ToString().ToUpperInvariant();

        return timeText + " | " + levelText + " | " + component + " | " + MakeOneLine(content);
    }

    // Tạo phần nội dung: tên sự kiện rồi các cặp khóa=giá trị.
    // Ví dụ: BuildContent("request", ("id", "c01-000123"), ("op", "ECHO"))
    //        => "request id=c01-000123 op=ECHO"
    public static string BuildContent(string eventName, params (string Key, object? Value)[] fields)
    {
        StringBuilder sb = new StringBuilder(eventName);

        foreach (var field in fields)
        {
            sb.Append(' ');
            sb.Append(field.Key);
            sb.Append('=');
            sb.Append(FormatValue(field.Value));
        }

        return sb.ToString();
    }

    // Đổi giá trị thành chữ. Nếu có dấu cách / dấu nháy / dấu = thì đặt trong dấu "..."
    // để người đọc (và chương trình đọc log sau này) không bị nhầm ranh giới giữa các cặp.
    private static string FormatValue(object? value)
    {
        if (value == null)
        {
            return "null";
        }

        string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

        if (text.Length == 0 || text.IndexOfAny(new char[] { ' ', '"', '=' }) >= 0)
        {
            return "\"" + text.Replace("\"", "\\\"") + "\"";
        }

        return text;
    }

    // "Một sự kiện một dòng": thay xuống dòng bằng dấu cách.
    private static string MakeOneLine(string text)
    {
        return text.Replace("\r", " ").Replace("\n", " ");
    }
}
