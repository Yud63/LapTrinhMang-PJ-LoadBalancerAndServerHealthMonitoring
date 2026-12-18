namespace LoadBalancer.Core;

public class Backend
{
    private readonly object _lock = new();
    private BackendState _state = BackendState.Up;
    private int _failCount;
    private int _successCount;
    private int _activeConnections;

    public string Name { get; }
    public string Host { get; }
    public int Port { get; }

    public BackendState State
    {
        get { lock (_lock) { return _state; } }
    }

    public int ActiveConnections => Volatile.Read(ref _activeConnections);

    public Backend(string name, string host, int port)
    {
        Name = name;
        Host = host;
        Port = port;
    }

    // LB gọi khi mở / đóng kết nối tới backend này
    public void ConnectionOpened() => Interlocked.Increment(ref _activeConnections);
    public void ConnectionClosed() => Interlocked.Decrement(ref _activeConnections);

    // Health check gọi khi có một lần lỗi. Trả về true nếu trạng thái vừa đổi.
    public bool ReportFailure(int failThreshold)
    {
        lock (_lock)
        {
            if (_state == BackendState.Disabled) return false;

            _successCount = 0;
            _failCount++;
            if (_state == BackendState.Up && _failCount >= failThreshold)
            {
                _state = BackendState.Down;
                _failCount = 0;
                return true;
            }
            return false;
        }
    }

    // Health check gọi khi nhận PONG hợp lệ. Trả về true nếu trạng thái vừa đổi.
    public bool ReportSuccess(int recoverThreshold)
    {
        lock (_lock)
        {
            if (_state == BackendState.Disabled) return false;

            _failCount = 0;
            if (_state == BackendState.Down)
            {
                _successCount++;
                if (_successCount >= recoverThreshold)
                {
                    _state = BackendState.Up;
                    _successCount = 0;
                    return true;
                }
            }
            return false;
        }
    }

    // Admin tắt / bật từ GUI
    public void Disable()
    {
        lock (_lock)
        {
            _state = BackendState.Disabled;
            _failCount = 0;
            _successCount = 0;
        }
    }

    public void Enable()
    {
        lock (_lock)
        {
            if (_state != BackendState.Disabled) return;
            _state = BackendState.Up;
            _failCount = 0;
            _successCount = 0;
        }
    }
}