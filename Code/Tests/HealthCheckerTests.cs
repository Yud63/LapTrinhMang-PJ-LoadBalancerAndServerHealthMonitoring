using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using LoadBalancer.Core;
using LoadBalancer.Core.Health;
using Shared.Config;
using Shared.Logging;
using Shared.Protocol;

namespace Tests;

using Backend = LoadBalancer.Core.Backend;

public class HealthCheckerTests
{
    private static readonly HealthCheckOptions Options = new()
    {
        IntervalMs = 2000,
        TimeoutMs = 1000,
        FailThreshold = 3,
        RecoverThreshold = 2
    };

    // Người hỏi thăm giả: tự quyết định backend nào "trả lời tốt", và ghi lại ai đã bị hỏi.
    private sealed class FakePinger : IBackendPinger
    {
        public Func<Backend, bool> Reply { get; set; } = _ => true;
        public ConcurrentQueue<string> Pinged { get; } = new();

        public Task<bool> PingAsync(Backend backend, CancellationToken cancellationToken)
        {
            Pinged.Enqueue(backend.Name);
            return Task.FromResult(Reply(backend));
        }
    }

    private static BackendPool CreatePool(int count)
    {
        var pool = new BackendPool();
        for (int i = 1; i <= count; i++)
        {
            pool.Add(new Backend($"b{i}", "127.0.0.1", 9000 + i));
        }
        return pool;
    }

    private static Logger QuietLogger() => new Logger("LB", writeConsole: false);

    private static async Task Rounds(HealthChecker checker, int times)
    {
        for (int i = 0; i < times; i++)
        {
            await checker.RunOnceAsync();
        }
    }

    // ---------- Logic UP / DOWN (dùng người hỏi thăm giả) ----------

    [Fact]
    public async Task Backend_BecomesDown_AfterThreeConsecutiveFailures()
    {
        var pool = CreatePool(1);
        var pinger = new FakePinger { Reply = _ => false };
        var checker = new HealthChecker(pool, Options, pinger, QuietLogger());
        var backend = pool.GetAll()[0];

        await Rounds(checker, 2);
        Assert.Equal(BackendState.Up, backend.State);

        await Rounds(checker, 1);
        Assert.Equal(BackendState.Down, backend.State);
    }

    [Fact]
    public async Task Backend_BecomesUp_AfterTwoConsecutivePongs()
    {
        var pool = CreatePool(1);
        var pinger = new FakePinger { Reply = _ => false };
        var checker = new HealthChecker(pool, Options, pinger, QuietLogger());
        var backend = pool.GetAll()[0];
        await Rounds(checker, 3);
        Assert.Equal(BackendState.Down, backend.State);

        pinger.Reply = _ => true;
        await Rounds(checker, 1);
        Assert.Equal(BackendState.Down, backend.State);

        await Rounds(checker, 1);
        Assert.Equal(BackendState.Up, backend.State);
    }

    [Fact]
    public async Task Backend_StaysUp_WhenFailuresAreNotConsecutive()
    {
        var pool = CreatePool(1);
        var pinger = new FakePinger { Reply = _ => false };
        var checker = new HealthChecker(pool, Options, pinger, QuietLogger());
        var backend = pool.GetAll()[0];

        await Rounds(checker, 2);
        pinger.Reply = _ => true;
        await Rounds(checker, 1);
        pinger.Reply = _ => false;
        await Rounds(checker, 2);

        Assert.Equal(BackendState.Up, backend.State);
    }

    [Fact]
    public async Task OnlyFailingBackend_BecomesDown_OthersStayUp()
    {
        var pool = CreatePool(3);
        var pinger = new FakePinger { Reply = b => b.Name != "b2" };
        var checker = new HealthChecker(pool, Options, pinger, QuietLogger());

        await Rounds(checker, 3);

        Assert.Equal(BackendState.Down, pool.GetAll()[1].State);
        Assert.Equal(new[] { "b1", "b3" }, pool.GetAvailable().Select(b => b.Name).ToArray());
    }

    [Fact]
    public async Task Backend_BecomesDown_WhenPingerThrows()
    {
        var pool = CreatePool(1);
        var pinger = new FakePinger { Reply = _ => throw new IOException("connection lost") };
        var checker = new HealthChecker(pool, Options, pinger, QuietLogger());

        await Rounds(checker, 3);

        Assert.Equal(BackendState.Down, pool.GetAll()[0].State);
    }

    [Fact]
    public async Task DisabledBackend_IsNotPinged()
    {
        var pool = CreatePool(3);
        pool.GetAll()[1].Disable();
        var pinger = new FakePinger { Reply = _ => false };
        var checker = new HealthChecker(pool, Options, pinger, QuietLogger());

        await Rounds(checker, 5);

        Assert.DoesNotContain("b2", pinger.Pinged);
        Assert.Equal(BackendState.Disabled, pool.GetAll()[1].State);
    }

    // ---------- Log và tham số ----------

    [Fact]
    public async Task StateChange_WritesExactlyOneLogLine()
    {
        string dir = Path.Combine(Path.GetTempPath(), "health-test-" + Guid.NewGuid());
        try
        {
            var pool = CreatePool(1);
            var pinger = new FakePinger { Reply = _ => false };
            var checker = new HealthChecker(pool, Options, pinger, new Logger("LB", dir, writeConsole: false));

            await Rounds(checker, 5);

            string text = File.ReadAllText(Path.Combine(dir, "lb.log"));
            Assert.Contains("backend_state backend=b1 from=UP to=DOWN", text);
            Assert.Equal(1, text.Split("backend_state").Length - 1);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    [Fact]
    public void InvalidOptions_AreRejected()
    {
        var bad = Options with { IntervalMs = 0 };

        Assert.Throws<ConfigException>(() => bad.Validate());
    }

    [Fact]
    public async Task StartRunsLoop_AndStopHaltsIt()
    {
        var pool = CreatePool(1);
        var pinger = new FakePinger();
        var fast = Options with { IntervalMs = 50 };
        var checker = new HealthChecker(pool, fast, pinger, QuietLogger());

        checker.Start();
        await Task.Delay(400);
        await checker.StopAsync();

        int afterStop = pinger.Pinged.Count;
        Assert.True(afterStop >= 2);

        await Task.Delay(200);
        Assert.Equal(afterStop, pinger.Pinged.Count);
    }

    [Fact]
    public async Task PingFailed_IsNotLoggedAgain_OnceBackendIsDown()
    {
        string dir = Path.Combine(Path.GetTempPath(), "health-test-" + Guid.NewGuid());
        try
        {
            var pool = CreatePool(1);
            var pinger = new FakePinger { Reply = _ => false };
            var checker = new HealthChecker(pool, Options, pinger, new Logger("LB", dir, writeConsole: false));

            await Rounds(checker, 6);

            string text = File.ReadAllText(Path.Combine(dir, "lb.log"));
            Assert.Equal(3, text.Split("ping_failed").Length - 1);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    // ---------- Người hỏi thăm thật (TCP) với backend giả ----------

    private static TcpBackendPinger RealPinger() => new(1000, 300, 65536);

    private static int PortOf(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    private static Backend BackendAt(int port) => new("b1", "127.0.0.1", port);

    // Backend giả: mỗi kết nối được giao cho handler xử lý.
    private static TcpListener StartFakeBackend(Func<NetworkStream, Task> handler)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    TcpClient client = await listener.AcceptTcpClientAsync();
                    _ = Task.Run(async () =>
                    {
                        using (client)
                        {
                            try
                            {
                                await handler(client.GetStream());
                            }
                            catch (Exception)
                            {
                                // lỗi của backend giả lúc test không quan trọng
                            }
                        }
                    });
                }
            }
            catch (Exception)
            {
                // listener đã dừng khi test kết thúc
            }
        });
        return listener;
    }

    [Fact]
    public async Task TcpPinger_ReturnsTrue_OnPong()
    {
        using var listener = StartFakeBackend(async stream =>
        {
            await FrameCodec.ReadMessageAsync(stream);
            await FrameCodec.WriteMessageAsync(stream, new PongMessage("b1", 0));
        });

        bool ok = await RealPinger().PingAsync(BackendAt(PortOf(listener)), CancellationToken.None);

        Assert.True(ok);
    }

    [Fact]
    public async Task TcpPinger_ReturnsFalse_OnErrorReply()
    {
        using var listener = StartFakeBackend(async stream =>
        {
            await FrameCodec.ReadMessageAsync(stream);
            await FrameCodec.WriteMessageAsync(stream, new ErrorMessage(null, ErrorCodes.InvalidRequest, "x"));
        });

        bool ok = await RealPinger().PingAsync(BackendAt(PortOf(listener)), CancellationToken.None);

        Assert.False(ok);
    }

    [Fact]
    public async Task TcpPinger_ReturnsFalse_OnTimeout()
    {
        using var listener = StartFakeBackend(async stream =>
        {
            await FrameCodec.ReadMessageAsync(stream);
            await Task.Delay(2000); // nhận PING nhưng không trả lời
        });

        var watch = Stopwatch.StartNew();
        bool ok = await RealPinger().PingAsync(BackendAt(PortOf(listener)), CancellationToken.None);
        watch.Stop();

        Assert.False(ok);
        Assert.True(watch.ElapsedMilliseconds < 1500);
    }

    [Fact]
    public async Task TcpPinger_ReturnsFalse_WhenCannotConnect()
    {
        var temp = new TcpListener(IPAddress.Loopback, 0);
        temp.Start();
        int closedPort = PortOf(temp);
        temp.Stop();

        bool ok = await RealPinger().PingAsync(BackendAt(closedPort), CancellationToken.None);

        Assert.False(ok);
    }

    [Fact]
    public async Task FakeBackend_DiesThenRecovers_GoesDownThenUp()
    {
        bool alive = true;
        using var listener = StartFakeBackend(async stream =>
        {
            await FrameCodec.ReadMessageAsync(stream);
            if (alive)
            {
                await FrameCodec.WriteMessageAsync(stream, new PongMessage("b1", 0));
            }
        });

        var pool = new BackendPool();
        pool.Add(BackendAt(PortOf(listener)));
        var backend = pool.GetAll()[0];
        var checker = new HealthChecker(pool, Options, RealPinger(), QuietLogger());

        await Rounds(checker, 1);
        Assert.Equal(BackendState.Up, backend.State);

        alive = false;
        await Rounds(checker, 3);
        Assert.Equal(BackendState.Down, backend.State);

        alive = true;
        await Rounds(checker, 2);
        Assert.Equal(BackendState.Up, backend.State);
    }
}
