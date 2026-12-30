using System.Net;
using System.Net.Sockets;
using Backend;
using LoadBalancer.Core;
using LoadBalancer.Core.Health;
using Shared.Logging;
using BackendNode = LoadBalancer.Core.Backend;

namespace Tests;

// Health check chạy với Backend thật (BackendServer của TV4) trên cổng trống của máy.
public sealed class HealthCheckIntegrationTests
{
    private static readonly HealthCheckOptions Options = new()
    {
        IntervalMs = 2000,
        TimeoutMs = 1000,
        FailThreshold = 3,
        RecoverThreshold = 2
    };

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    // Bật một Backend thật, trả về cách tắt nó.
    private static (CancellationTokenSource Stop, Task Run) StartRealBackend(int port)
    {
        var config = new BackendConfig { Name = "B1", ListenPort = port, ReadMs = 1000 };
        var stop = new CancellationTokenSource();
        var run = new BackendServer(config, new Logger("B1", null, writeConsole: false)).RunAsync(stop.Token);
        return (stop, run);
    }

    private static (BackendPool Pool, BackendNode Node, HealthChecker Checker) CreateChecker(int port)
    {
        var pool = new BackendPool();
        var node = new BackendNode("B1", "127.0.0.1", port);
        pool.Add(node);
        var pinger = new TcpBackendPinger(1000, 300, 65536);
        var checker = new HealthChecker(pool, Options, pinger, new Logger("LB", null, writeConsole: false));
        return (pool, node, checker);
    }

    [Fact]
    public async Task RealBackend_Running_StaysUp()
    {
        int port = FreePort();
        var (stop, run) = StartRealBackend(port);
        await Task.Delay(200); // chờ listener mở xong
        var (_, node, checker) = CreateChecker(port);

        for (int i = 0; i < 5; i++)
        {
            await checker.RunOnceAsync();
        }

        Assert.Equal(BackendState.Up, node.State);

        stop.Cancel();
        await run;
    }

    [Fact]
    public async Task RealBackend_StoppedThenStartedAgain_GoesDownThenUp()
    {
        int port = FreePort();
        var (stop, run) = StartRealBackend(port);
        await Task.Delay(200);
        var (_, node, checker) = CreateChecker(port);

        await checker.RunOnceAsync();
        Assert.Equal(BackendState.Up, node.State);

        // Tắt backend: 3 lần lỗi liên tiếp thì DOWN
        stop.Cancel();
        await run;
        for (int i = 0; i < 3; i++)
        {
            await checker.RunOnceAsync();
        }
        Assert.Equal(BackendState.Down, node.State);

        // Bật lại cùng cổng: 2 lần PONG liên tiếp thì UP
        (stop, run) = StartRealBackend(port);
        await Task.Delay(200);

        await checker.RunOnceAsync();
        Assert.Equal(BackendState.Down, node.State);

        await checker.RunOnceAsync();
        Assert.Equal(BackendState.Up, node.State);

        stop.Cancel();
        await run;
    }
}