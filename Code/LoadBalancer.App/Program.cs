using System.Net.Sockets;
using Shared.Config;

namespace LoadBalancer.App;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            // Ưu tiên lb.local.json. Nếu chưa có, nhóm dùng lb.sample.json.
            DashboardConfig config = ConfigLoader.Load<DashboardConfig>("lb");
            bool mock = Array.IndexOf(args, "--mock") >= 0;

            string mode;
            if (mock)
                mode = "MÔ PHỎNG";
            else
                mode = "TCP  127.0.0.1:" + config.ListenPort + "  •  Adapter tạm";

            // Sau này thay CoreAdapter bằng server của TV2 có ILoadBalancerControl.
            using CoreAdapter server = new CoreAdapter(config, mock);
            using Form1 form = new Form1(server, config.LogDir, mode);
            server.Start();
            Application.Run(form);
        }
        catch (ConfigException ex)
        {
            ShowError(ex.Message);
        }
        catch (SocketException ex)
        {
            ShowError(ex.Message);
        }
    }

    static void ShowError(string message)
    {
        MessageBox.Show(message + "\nKiểm tra Code/config/lb.local.json và cổng đang dùng.",
            "Không thể khởi động Load Balancer", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
