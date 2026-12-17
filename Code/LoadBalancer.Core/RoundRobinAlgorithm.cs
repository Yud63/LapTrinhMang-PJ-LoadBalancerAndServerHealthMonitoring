namespace LoadBalancer.Core;

public class RoundRobinAlgorithm : ILoadBalancingAlgorithm
{
    private int _next;
    private readonly object _lock = new();

    public Backend? Select(BackendPool pool, Backend? exclude = null)
    {
        var available = pool.GetAvailable(exclude);
        if (available.Count == 0)
        {
            return null;
        }

        lock (_lock)
        {
            int index = _next % available.Count;
            _next = (index + 1) % available.Count;
            return available[index];
        }
    }
}