using System.Net.Sockets;
using LoadBalancer.Core.Forwarding;
using Shared.Config;
using Shared.Logging;

namespace LoadBalancer.App;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        try
        {
            // Dùng cùng cấu hình với LoadBalancer.Core.
            LoadBalancerConfig config = ConfigLoader.Load<LoadBalancerConfig>("lb");
            ValidateConfig(config);

            Logger logger = new Logger("LB", config.LogDir, writeConsole: false);
            using var server = new LoadBalancerServer(config, logger);

            // Form đăng ký nhận log trước khi server bắt đầu lắng nghe.
            string mode = $"TCP • Cổng {config.ListenPort}";
            using var form = new Form1(server, config.LogDir, mode);

            // Server tự chạy vòng lặp TCP và health check trên luồng nền.
            server.Start();
            Application.Run(form);
            // Khi đóng form, using sẽ dừng server và health check.
        }
        catch (ConfigException ex)
        {
            ShowError(ex.Message);
        }
        catch (SocketException ex)
        {
            ShowError("Lỗi mở cổng TCP. " + ex.Message);
        }
    }

    private static void ValidateConfig(LoadBalancerConfig config)
    {
        if (config.Backends == null || config.Backends.Any(b => b == null) || config.HealthCheck == null)
            throw new ConfigException("Thiếu thông tin backend hoặc healthCheck.");

        config.Validate();
        ConfigCheck.RequireNotEmpty("logDir", config.LogDir);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (BackendEntry backend in config.Backends)
        {
            if (!names.Add(backend.Name))
                throw new ConfigException("Trùng tên backend " + backend.Name);

            string host = backend.Host.ToLowerInvariant();
            bool local = host == "127.0.0.1" || host == "localhost" || host == "::1";
            if (local && backend.Port == config.ListenPort)
                throw new ConfigException("Backend trùng cổng với Load Balancer.");
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message + "\nKiểm tra cấu hình lb trong Code/config và cổng đang dùng.",
            "Không thể khởi động Load Balancer", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
