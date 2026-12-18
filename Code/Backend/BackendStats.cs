namespace Backend;

// Số liệu của Backend, dùng cho PONG (và INFO ở giai đoạn sau).
// Nhiều kết nối cùng sửa nên dùng Interlocked.
public sealed class BackendStats
{
    private int _active;

    // Số request đang xử lý
    public int Active => Volatile.Read(ref _active);

    public void Begin() => Interlocked.Increment(ref _active);

    public void End() => Interlocked.Decrement(ref _active);
}
