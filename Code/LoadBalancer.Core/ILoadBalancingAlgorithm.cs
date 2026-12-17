namespace LoadBalancer.Core;

public interface ILoadBalancingAlgorithm
{
    // exclude: server vừa lỗi, không chọn lại khi thử lại
    Backend? Select(BackendPool pool, Backend? exclude = null);
}