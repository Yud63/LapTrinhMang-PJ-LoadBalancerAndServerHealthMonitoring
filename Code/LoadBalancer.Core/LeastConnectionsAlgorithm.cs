namespace LoadBalancer.Core;

public class LeastConnectionsAlgorithm : ILoadBalancingAlgorithm
{
    public Backend? Select(BackendPool pool, Backend? exclude = null)
    {
        var available = pool.GetAvailable(exclude);
        if (available.Count == 0)
        {
            return null;
        }

        return available.OrderBy(b => b.ActiveConnections).First();
    }
}