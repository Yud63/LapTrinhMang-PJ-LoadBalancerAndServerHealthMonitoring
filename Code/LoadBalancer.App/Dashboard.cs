using LoadBalancer.Core;
using Shared.Logging;

namespace LoadBalancer.App;

// Form gửi lệnh qua lớp này để mỗi thao tác đều có nhật ký.
internal class Dashboard : IDisposable
{
    private readonly ILoadBalancerControl control;
    private readonly Logger logger;
    private readonly Queue<string> pendingLogs = new Queue<string>();

    public Dashboard(ILoadBalancerControl control, string logDir, string mode)
    {
        this.control = control;
        logger = new Logger("GUI", logDir, writeConsole: false);
        control.LogWritten += ReceiveLog;
        Log(LogLevel.Info, "start", ("mode", mode), ("algo", control.Algorithm));
    }

    public string Algorithm
    {
        get { return control.Algorithm; }
    }

    public IReadOnlyList<BackendInfo> GetBackends()
    {
        return control.GetBackends();
    }

    // true là bật, false là tắt. Server đang xử lý request vẫn được làm xong.
    public bool Toggle(string name, bool enabled)
    {
        string action = "disable_backend";
        if (enabled)
            action = "enable_backend";

        try
        {
            bool success = control.SetBackendEnabled(name, enabled);
            if (success)
                Log(LogLevel.Info, action, ("backend", name), ("status", "OK"));
            else
                Log(LogLevel.Warn, action, ("backend", name), ("status", "REJECTED"));

            return success;
        }
        catch (Exception ex)
        {
            Log(LogLevel.Error, action, ("backend", name), ("status", "ERROR"), ("reason", ex.Message));
            return false;
        }
    }

    public bool ChangeAlgorithm(string next)
    {
        string previous = control.Algorithm;
        try
        {
            bool success = control.SetAlgorithm(next);
            if (success)
                Log(LogLevel.Info, "change_algorithm", ("from", previous), ("to", next), ("status", "OK"));
            else
                Log(LogLevel.Warn, "change_algorithm", ("from", previous), ("to", next), ("status", "REJECTED"));

            return success;
        }
        catch (Exception ex)
        {
            Log(LogLevel.Error, "change_algorithm", ("from", previous), ("to", next),
                ("status", "ERROR"), ("reason", ex.Message));
            return false;
        }
    }

    // Dùng chung định dạng của nhóm cho file gui.log và khung nhật ký.
    private void Log(LogLevel level, string action, params (string, object?)[] fields)
    {
        logger.Write(level, action, fields);
        string content = LogFormatter.BuildContent(action, fields);
        string line = LogFormatter.Format(DateTimeOffset.Now, level, "GUI", content);
        ReceiveLog(line);
    }

    // Luồng mạng thêm log, Timer của Form lấy log. Khóa hàng đợi lúc đọc hoặc ghi.
    private void ReceiveLog(string line)
    {
        lock (pendingLogs)
        {
            // Giới hạn riêng phần chờ hiển thị, file log vẫn được ghi đầy đủ.
            if (pendingLogs.Count >= 1000)
                pendingLogs.Dequeue();
            pendingLogs.Enqueue(line);
        }
    }

    public bool TryRead(out string line)
    {
        lock (pendingLogs)
        {
            if (pendingLogs.Count == 0)
            {
                line = "";
                return false;
            }
            line = pendingLogs.Dequeue();
            return true;
        }
    }

    public void Dispose()
    {
        control.LogWritten -= ReceiveLog;
        Log(LogLevel.Info, "stop");
    }
}
