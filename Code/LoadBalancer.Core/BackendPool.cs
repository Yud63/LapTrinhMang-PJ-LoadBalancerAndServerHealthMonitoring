using System.Collections.Generic;
using System.Linq;

namespace LoadBalancer.Core;

public class BackendPool
{
    private readonly List<Backend> _backends = new();
    private readonly object _lock = new();

    public void Add(Backend backend)
    {
        lock (_lock)
        {
            _backends.Add(backend);
        }
    }

    public IReadOnlyList<Backend> GetAll()
    {
        lock (_lock)
        {
            return _backends.ToList();
        }
    }

    public IReadOnlyList<Backend> GetAvailable(Backend? exclude = null)
    {
        lock (_lock)
        {
            return _backends.Where(b => b.State == BackendState.Up && b != exclude).ToList();
        }
    }
}