using System.Diagnostics;

namespace Backend;
public sealed class BackendStats
{
    private readonly Stopwatch _uptime = Stopwatch.StartNew();
    private int _active;
    private long _totalHandled;

    public long UptimeSec => (long)_uptime.Elapsed.TotalSeconds;

    // Số request đang xử lý
    public int Active => Volatile.Read(ref _active);

    // Số request đã xử lý xong
    public long TotalHandled => Interlocked.Read(ref _totalHandled);

    public void Begin() => Interlocked.Increment(ref _active);

    public void End()
    {
        Interlocked.Decrement(ref _active);
        Interlocked.Increment(ref _totalHandled);
    }
}
