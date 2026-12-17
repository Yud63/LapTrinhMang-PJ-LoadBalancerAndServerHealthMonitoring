using System.Text;

namespace Shared.Logging;

// Ghi log ra màn hình và (nếu có logDir) ra file "<logDir>/<tên thành phần>.log".
// Dùng chung cho LB, Backend, Client, StressTool.
//
// Cách dùng (logDir lấy từ file config, ví dụ "logs"):
//   Logger log = new Logger("LB", "logs");          // ghi vào logs/lb.log
//   log.Info("request", ("id", "c01-000123"), ("op", "ECHO"), ("backend", "B2"));
//   log.Error("backend_error", ("backend", "B1"), ("reason", "connect timeout"));
//
// Hai yêu cầu quan trọng:
//  1. An toàn khi nhiều luồng (thread) cùng ghi: dùng lock để các dòng không bị trộn vào nhau.
//  2. Ghi log bị lỗi (đĩa đầy, file đang bị khóa...) KHÔNG được làm sập chương trình.
public class Logger
{
    // Một khóa dùng chung cho mọi Logger (static). Ai muốn ghi phải "cầm khóa" trước,
    // người khác phải chờ => mỗi lần chỉ một luồng ghi, dòng log luôn nguyên vẹn.
    private static readonly object WriteLock = new object();

    // UTF8 không có BOM để file log sạch
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    private readonly string _component;    // tên thành phần: "LB", "B1", "STRESS"...
    private readonly string? _filePath;    // null = không ghi file
    private readonly bool _writeConsole;   // có in ra màn hình không

    public Logger(string component, string? logDir = null, bool writeConsole = true)
    {
        _component = component;
        _writeConsole = writeConsole;

        if (!string.IsNullOrWhiteSpace(logDir))
        {
            _filePath = Path.Combine(logDir, component.ToLowerInvariant() + ".log");

            // Tạo sẵn thư mục log nếu chưa có
            try
            {
                Directory.CreateDirectory(logDir);
            }
            catch (Exception)
            {
                // không tạo được thì thôi, lúc ghi file sẽ tự bỏ qua lỗi
            }
        }
    }

    public void Info(string eventName, params (string Key, object? Value)[] fields)
    {
        Write(LogLevel.Info, eventName, fields);
    }

    public void Warn(string eventName, params (string Key, object? Value)[] fields)
    {
        Write(LogLevel.Warn, eventName, fields);
    }

    public void Error(string eventName, params (string Key, object? Value)[] fields)
    {
        Write(LogLevel.Error, eventName, fields);
    }

    // Hàm gốc: tạo dòng log rồi ghi ra màn hình + file.
    public void Write(LogLevel level, string eventName, params (string Key, object? Value)[] fields)
    {
        string content = LogFormatter.BuildContent(eventName, fields);
        string line = LogFormatter.Format(DateTimeOffset.Now, level, _component, content);

        lock (WriteLock)
        {
            try
            {
                if (_writeConsole)
                {
                    Console.WriteLine(line);
                }

                if (_filePath != null)
                {
                    // AppendAllText: mở file, ghi nối vào cuối, rồi đóng file ngay
                    // => không giữ file mở, không lo quên giải phóng.
                    File.AppendAllText(_filePath, line + Environment.NewLine, Utf8NoBom);
                }
            }
            catch (Exception)
            {
                // Nuốt lỗi có chủ đích: log hỏng không được làm sập Server.
            }
        }
    }
}
