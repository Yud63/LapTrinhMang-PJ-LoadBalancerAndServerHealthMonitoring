using Shared.Config;
using Shared.Protocol;

namespace LoadBalancer.Core.Forwarding;

// Cấu hình của Load Balancer, đọc từ Code/config/lb.*.json:
//   var config = ConfigLoader.Load<LoadBalancerConfig>("lb");
//   config.Validate();
public sealed class LoadBalancerConfig
{
    public int ListenPort { get; set; }
    public string Algorithm { get; set; } = Algorithms.RoundRobin;
    public int MaxMessageBytes { get; set; } = ProtocolLimits.DefaultMaxMessageBytes;
    public int ConnectMs { get; set; } = 2000;       // mở kết nối tới backend
    public int ReadMs { get; set; } = 5000;          // chờ backend trả lời
    public int ClientReadMs { get; set; } = 5000;    // chờ client gửi request
    public List<BackendEntry> Backends { get; set; } = new();
    public HealthCheckConfig HealthCheck { get; set; } = new();
    public string LogDir { get; set; } = "logs";

    public void Validate()
    {
        ConfigCheck.RequirePort("listenPort", ListenPort);
        ConfigCheck.RequirePositive("maxMessageBytes", MaxMessageBytes);
        ConfigCheck.RequirePositive("connectMs", ConnectMs);
        ConfigCheck.RequirePositive("readMs", ReadMs);
        ConfigCheck.RequirePositive("clientReadMs", ClientReadMs);
        ConfigCheck.RequirePositive("healthCheck.failThreshold", HealthCheck.FailThreshold);
        ConfigCheck.RequirePositive("healthCheck.recoverThreshold", HealthCheck.RecoverThreshold);

        if (Algorithm != Algorithms.RoundRobin && Algorithm != Algorithms.LeastConnections)
            throw new ConfigException("Cau hinh 'algorithm' chi nhan ROUND_ROBIN hoac LEAST_CONNECTIONS");

        if (Backends.Count == 0)
            throw new ConfigException("Cau hinh 'backends' dang rong");

        foreach (var backend in Backends)
        {
            ConfigCheck.RequireNotEmpty("backends[].name", backend.Name);
            ConfigCheck.RequireNotEmpty("backends[].host", backend.Host);
            ConfigCheck.RequirePort("backends[].port", backend.Port);
        }

        if (Backends.Select(b => b.Name).Distinct().Count() != Backends.Count)
            throw new ConfigException("Ten backend trong 'backends' bi trung");
    }
}

public sealed class BackendEntry
{
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; }
}

// Ngưỡng health check. LB dùng 2 ngưỡng để đổi trạng thái backend; TV3 dùng cả 4 giá trị.
public sealed class HealthCheckConfig
{
    public int IntervalMs { get; set; } = 2000;
    public int TimeoutMs { get; set; } = 1000;
    public int FailThreshold { get; set; } = 3;
    public int RecoverThreshold { get; set; } = 2;
}
