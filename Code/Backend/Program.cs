using System.Net.Sockets;
using Backend;
using Shared.Config;
using Shared.Logging;

try
{
    var config = ConfigLoader.Load<BackendConfig>("backend");

    // Chạy nhiều instance: dotnet run --project Backend -- B2 6002
    if (args.Length == 2)
    {
        config.Name = args[0];
        config.ListenPort = int.TryParse(args[1], out var port) ? port : 0;
    }
    config.Validate();

    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

    var log = new Logger(config.Name, config.LogDir);
    await new BackendServer(config, log).RunAsync(stop.Token);
}
catch (Exception ex) when (ex is ConfigException or SocketException)
{
    Console.Error.WriteLine("Loi khoi dong Backend: " + ex.Message);
    Environment.ExitCode = 1;
}
