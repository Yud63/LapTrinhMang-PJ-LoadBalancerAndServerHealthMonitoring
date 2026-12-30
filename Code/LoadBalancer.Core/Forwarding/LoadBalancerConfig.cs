using LoadBalancer.Core.Health;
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
    public HealthCheckOptions HealthCheck { get; set; } = new()
    {
        IntervalMs = 2000, TimeoutMs = 1000, FailThreshold = 3, RecoverThreshold = 2
    };
    public string LogDir { get; set; } = "logs";

    public void Validate()
    {
        ConfigCheck.RequirePort("listenPort", ListenPort);
        ConfigCheck.RequirePositive("maxMessageBytes", MaxMessageBytes);
        ConfigCheck.RequirePositive("connectMs", ConnectMs);
        ConfigCheck.RequirePositive("readMs", ReadMs);
        ConfigCheck.RequirePositive("clientReadMs", ClientReadMs);
        HealthCheck.Validate();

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
