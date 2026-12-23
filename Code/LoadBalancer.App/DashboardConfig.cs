using LoadBalancer.Core;
using LoadBalancer.Core.Health;
using Shared.Config;

namespace LoadBalancer.App;

// Mỗi phần tử trong danh sách backends có ba thông tin này.
internal record ServerAddress(string Name, string Host, int Port);

// Tên các thuộc tính tương ứng với các mục trong file cấu hình LB.
internal record DashboardConfig
{
    public int ListenPort { get; set; }
    public string Algorithm { get; set; } = "";
    public int MaxMessageBytes { get; set; }
    public int ConnectMs { get; set; }
    public int ReadMs { get; set; }
    public int ClientReadMs { get; set; }
    public ServerAddress[] Backends { get; set; } = Array.Empty<ServerAddress>();
    public required HealthCheckOptions HealthCheck { get; set; }
    public string LogDir { get; set; } = "";

    public void Validate()
    {
        ConfigCheck.RequirePort("listenPort", ListenPort);
        ConfigCheck.RequirePositive("maxMessageBytes", MaxMessageBytes);
        ConfigCheck.RequirePositive("connectMs", ConnectMs);
        ConfigCheck.RequirePositive("readMs", ReadMs);
        ConfigCheck.RequirePositive("clientReadMs", ClientReadMs);
        ConfigCheck.RequireNotEmpty("logDir", LogDir);

        if (Algorithm != Algorithms.RoundRobin && Algorithm != Algorithms.LeastConnections)
            throw new ConfigException("Thuật toán không hợp lệ.");
        if (HealthCheck == null)
            throw new ConfigException("Thiếu cấu hình healthCheck.");
        HealthCheck.Validate();

        if (Backends == null || Backends.Length == 0)
            throw new ConfigException("Chưa có backend.");

        // Tên phải duy nhất vì nút bật/tắt tìm server theo tên.
        HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ServerAddress server in Backends)
        {
            if (server == null)
                throw new ConfigException("Backend rỗng.");
            ConfigCheck.RequireNotEmpty("name", server.Name);
            ConfigCheck.RequireNotEmpty("host", server.Host);
            ConfigCheck.RequirePort("port", server.Port);
            if (!names.Add(server.Name))
                throw new ConfigException("Trùng backend " + server.Name);

            string host = server.Host.ToLowerInvariant();
            bool local = host == "127.0.0.1" || host == "localhost" || host == "::1";
            if (local && server.Port == ListenPort)
                throw new ConfigException("Backend trùng cổng với Load Balancer.");
        }
    }
}
