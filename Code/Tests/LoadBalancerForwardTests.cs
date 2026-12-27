using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using LoadBalancer.Core;
using LoadBalancer.Core.Forwarding;
using Shared.Logging;

namespace Tests;

public class LoadBalancerForwardTests
{
    // ---------- Chuyển tiếp và xử lý đồng thời ----------

    [Fact]
    public async Task Forwards_many_clients_at_the_same_time()
    {
        // Backend giả đợi đủ 5 request rồi mới trả lời: chứng tỏ LB xử lý đồng thời.
        int arrived = 0;
        var allArrived = new TaskCompletionSource();
        using var b1 = new FakeBackend(async request =>
        {
            if (Interlocked.Increment(ref arrived) == 5) allArrived.SetResult();
            await allArrived.Task;
            return Ok("B1", request);
        });

        var lb = StartLb(b1.Port);
        var replies = await Task.WhenAll(Enumerable.Range(1, 5).Select(i => SendAsync(lb.Port, Echo($"c01-00000{i}"))));
        await lb.StopAsync();

        Assert.All(replies, r => Assert.Equal("RESPONSE", Field(r, "type")));
    }

    [Fact]
    public async Task RoundRobin_spreads_requests_across_backends()
    {
        using var b1 = new FakeBackend(r => Task.FromResult<string?>(Ok("B1", r)));
        using var b2 = new FakeBackend(r => Task.FromResult<string?>(Ok("B2", r)));
        using var b3 = new FakeBackend(r => Task.FromResult<string?>(Ok("B3", r)));

        var lb = StartLb(b1.Port, b2.Port, b3.Port);
        var names = new List<string>();
        for (int i = 1; i <= 6; i++)
            names.Add(Field(await SendAsync(lb.Port, Echo($"c01-00000{i}")), "backend"));
        await lb.StopAsync();

        Assert.Equal("B1,B2,B3,B1,B2,B3", string.Join(",", names));
    }

    [Fact]
    public async Task LeastConnections_avoids_the_busy_backend()
    {
        var release = new TaskCompletionSource();
        using var b1 = new FakeBackend(async r => { await release.Task; return Ok("B1", r); });
        using var b2 = new FakeBackend(r => Task.FromResult<string?>(Ok("B2", r)));

        var lb = StartLb(b1.Port, b2.Port);
        Assert.True(lb.SetAlgorithm(Algorithms.LeastConnections));

        var first = SendAsync(lb.Port, Echo("c01-000001"));          // hòa nhau nên vào B1 và bị giữ lại
        await WaitUntil(() => b1.Received == 1);
        var second = await SendAsync(lb.Port, Echo("c01-000002"));   // B1 đang có 1 kết nối nên phải vào B2

        Assert.Equal("B2", Field(second, "backend"));
        Assert.Equal(1, lb.GetBackends().First(b => b.Name == "B1").ActiveConnections);

        release.SetResult();
        Assert.Equal("B1", Field(await first, "backend"));
        await lb.StopAsync();
    }

    [Fact]
    public async Task Request_and_reply_are_forwarded_verbatim()
    {
        // Có trường thừa và khoảng trắng: LB phải chuyển nguyên văn, không viết lại (đặc tả mục 8, bước 3 và 4).
        const string request = """{ "type":"REQUEST", "id":"c01-000001", "op":"ECHO", "payload":{"text":"hi"}, "x":1 }""";
        const string reply = """{"type":"RESPONSE","id":"c01-000001","status":"OK","backend":"B1","result":{"text":"hi"},"elapsedMs":1,"y":[1,2]}""";
        string? seen = null;
        using var b1 = new FakeBackend(r => { seen = r; return Task.FromResult<string?>(reply); });

        var lb = StartLb(b1.Port);
        var received = await SendAsync(lb.Port, request);
        await lb.StopAsync();

        Assert.Equal(request, seen!);
        Assert.Equal(reply, received);
    }

    // ---------- Lỗi Backend và thử lại ----------

    [Fact]
    public async Task Connect_failure_retries_on_another_backend_and_marks_dead_one_DOWN()
    {
        using var b2 = new FakeBackend(r => Task.FromResult<string?>(Ok("B2", r)));
        var lb = StartLb(ClosedPort(), b2.Port);

        for (int i = 1; i <= 3; i++)   // mỗi lần B1 lỗi connect rồi request được thử lại sang B2
            Assert.Equal("B2", Field(await SendAsync(lb.Port, Echo($"c01-00000{i}")), "backend"));
        await lb.StopAsync();

        var info = lb.GetBackends();
        Assert.Equal(BackendState.Down, info.First(b => b.Name == "B1").State);   // 3 lỗi liên tiếp
        Assert.Equal(3, (int)info.First(b => b.Name == "B2").TotalRequests);
        Assert.All(info, b => Assert.Equal(0, b.ActiveConnections));              // đã giảm số kết nối
    }

    [Fact]
    public async Task Silent_backends_return_TIMEOUT_after_one_retry()
    {
        using var b1 = new FakeBackend(Silent);
        using var b2 = new FakeBackend(Silent);

        var lb = StartLb(b1.Port, b2.Port);
        var reply = await SendAsync(lb.Port, Echo("c01-000001"));
        await lb.StopAsync();

        Assert.Equal("TIMEOUT", Field(reply, "code"));
        Assert.Equal(1, b1.Received);
        Assert.Equal(1, b2.Received);   // thử lại đúng một lần sang backend khác
    }

    [Fact]
    public async Task Single_dead_backend_returns_BACKEND_ERROR_and_LB_keeps_running()
    {
        var lb = StartLb(ClosedPort());

        var first = await SendAsync(lb.Port, Echo("c01-000001"));
        var second = await SendAsync(lb.Port, Echo("c01-000002"));
        await lb.StopAsync();

        Assert.Equal("BACKEND_ERROR", Field(first, "code"));
        Assert.Equal("BACKEND_ERROR", Field(second, "code"));
    }

    [Fact]
    public async Task Backend_ERROR_is_forwarded_without_retry()
    {
        using var b1 = new FakeBackend(r => Task.FromResult<string?>(
            $$"""{"type":"ERROR","id":"{{Field(r, "id")}}","code":"INVALID_REQUEST","message":"x"}"""));
        using var b2 = new FakeBackend(r => Task.FromResult<string?>(Ok("B2", r)));

        var lb = StartLb(b1.Port, b2.Port);
        var reply = await SendAsync(lb.Port, Echo("c01-000001"));
        await lb.StopAsync();

        Assert.Equal("INVALID_REQUEST", Field(reply, "code"));
        Assert.Equal(0, b2.Received);
    }

    // ---------- Bật/tắt backend ----------

    [Fact]
    public async Task Disabled_backend_gets_no_requests_and_all_disabled_returns_NO_BACKEND_AVAILABLE()
    {
        using var b1 = new FakeBackend(r => Task.FromResult<string?>(Ok("B1", r)));
        using var b2 = new FakeBackend(r => Task.FromResult<string?>(Ok("B2", r)));
        var lb = StartLb(b1.Port, b2.Port);

        Assert.True(lb.SetBackendEnabled("B1", false));
        for (int i = 1; i <= 4; i++)
            Assert.Equal("B2", Field(await SendAsync(lb.Port, Echo($"c01-00000{i}")), "backend"));
        Assert.Equal(0, b1.Received);

        Assert.True(lb.SetBackendEnabled("B2", false));
        Assert.Equal("NO_BACKEND_AVAILABLE", Field(await SendAsync(lb.Port, Echo("c01-000005")), "code"));

        Assert.True(lb.SetBackendEnabled("B1", true));   // bật lại thì phục vụ tiếp
        Assert.Equal("B1", Field(await SendAsync(lb.Port, Echo("c01-000006")), "backend"));
        Assert.True(!lb.SetBackendEnabled("khong-co", true));
        await lb.StopAsync();
    }

    // ---------- Dữ liệu sai ----------

    [Fact]
    public async Task Invalid_requests_are_rejected_and_not_forwarded()
    {
        using var b1 = new FakeBackend(r => Task.FromResult<string?>(Ok("B1", r)));
        var lb = StartLb(b1.Port);

        var unknownOp = await SendAsync(lb.Port, """{"type":"REQUEST","id":"c01-000001","op":"SORT","payload":{}}""");
        var badRange = await SendAsync(lb.Port, """{"type":"REQUEST","id":"c01-000002","op":"COMPUTE","payload":{"n":0}}""");
        var noText = await SendAsync(lb.Port, """{"type":"REQUEST","id":"c01-000003","op":"ECHO","payload":{}}""");
        var notRequest = await SendAsync(lb.Port, """{"type":"PING"}""");
        await lb.StopAsync();

        Assert.Equal("UNKNOWN_OP", Field(unknownOp, "code"));
        Assert.Equal("INVALID_REQUEST", Field(badRange, "code"));
        Assert.Equal("INVALID_REQUEST", Field(noText, "code"));
        Assert.Equal("INVALID_REQUEST", Field(notRequest, "code"));
        Assert.Equal(0, b1.Received);
    }

    [Fact]
    public async Task Bad_json_and_bad_frame_are_rejected()
    {
        var lb = StartLb(ClosedPort());

        var badJson = await SendAsync(lb.Port, "{abc");
        var zeroLength = Encoding.UTF8.GetString(await SendRawAsync(lb.Port, new byte[] { 0, 0, 0, 0 }));
        await lb.StopAsync();

        Assert.Equal("INVALID_JSON", Field(badJson, "code"));
        Assert.Contains("INVALID_FRAME", zeroLength);
    }

    [Fact]
    public async Task Client_disconnecting_midway_does_not_stop_the_LB()
    {
        using var b1 = new FakeBackend(r => Task.FromResult<string?>(Ok("B1", r)));
        var lb = StartLb(b1.Port);

        using (var rude = new TcpClient())
        {
            await rude.ConnectAsync(IPAddress.Loopback, lb.Port);
            await rude.GetStream().WriteAsync(new byte[] { 0, 0 });   // mới gửi nửa phần độ dài rồi ngắt
        }

        Assert.Equal("RESPONSE", Field(await SendAsync(lb.Port, Echo("c01-000001")), "type"));
        await lb.StopAsync();
    }

    // ---------- Sự kiện cho GUI ----------

    [Fact]
    public async Task Events_and_log_lines_reach_the_GUI()
    {
        using var b1 = new FakeBackend(r => Task.FromResult<string?>(Ok("B1", r)));
        var lb = StartLb(b1.Port);
        var states = new List<BackendStateChangedEventArgs>();
        var routed = new List<RequestRoutedEventArgs>();
        var lines = new List<string>();
        lb.BackendStateChanged += e => { lock (states) states.Add(e); };
        lb.RequestRouted += e => { lock (routed) routed.Add(e); };
        lb.LogWritten += l => { lock (lines) lines.Add(l); };

        lb.SetBackendEnabled("B1", false);
        lb.SetBackendEnabled("B1", true);
        await SendAsync(lb.Port, Echo("c01-000001"));
        await WaitUntil(() => { lock (routed) return routed.Count == 1; });
        await lb.StopAsync();

        Assert.Equal(BackendState.Disabled, states[0].NewState);
        Assert.Equal(BackendState.Up, states[1].NewState);
        Assert.Equal("B1", routed[0].Backend);
        Assert.Equal("OK", routed[0].Status);
        Assert.True(lines.Any(l => l.Contains("| INFO | LB | request id=c01-000001 op=ECHO algo=ROUND_ROBIN backend=B1")));
        Assert.True(lines.Any(l => l.Contains("admin action=disable backend=B1")));
        Assert.True(lines.Any(l => l.Contains("elapsedMs=") && l.Contains("backendMs=") && l.Contains("status=OK")));
    }

    // ---------- Công cụ dùng chung cho test ----------

    private static LoadBalancerServer StartLb(params int[] backendPorts)
    {
        var config = new LoadBalancerConfig
        {
            ListenPort = 0,
            Algorithm = Algorithms.RoundRobin,
            ConnectMs = 500,
            ReadMs = 500,
            ClientReadMs = 2000,
            Backends = backendPorts
                .Select((port, i) => new BackendEntry { Name = $"B{i + 1}", Host = "127.0.0.1", Port = port })
                .ToList()
        };
        var lb = new LoadBalancerServer(config, new Logger("LB", null, writeConsole: false));
        lb.Start();
        return lb;
    }

    private static int ClosedPort()
    {
        var temp = new TcpListener(IPAddress.Loopback, 0);
        temp.Start();
        int port = ((IPEndPoint)temp.LocalEndpoint).Port;
        temp.Stop();
        return port;
    }

    private static string Echo(string id) =>
        $$$"""{"type":"REQUEST","id":"{{{id}}}","op":"ECHO","payload":{"text":"hi"}}""";

    private static string Ok(string backend, string requestJson) =>
        $$"""{"type":"RESPONSE","id":"{{Field(requestJson, "id")}}","status":"OK","backend":"{{backend}}","result":{"text":"hi"},"elapsedMs":1}""";

    private static string Field(string json, string name)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty(name).GetString()!;
    }

    private static async Task<string?> Silent(string request)
    {
        await Task.Delay(10_000);   // im lặng lâu hơn ReadMs; không dùng Timeout.Infinite vì GC có thể đóng kết nối
        return null;
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++) await Task.Delay(25);
        Assert.True(condition());
    }

    private static async Task<string> SendAsync(int port, string json)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        await WriteAsync(client.GetStream(), json);
        return await ReadAsync(client.GetStream());
    }

    private static async Task<byte[]> SendRawAsync(int port, byte[] bytes)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        await client.GetStream().WriteAsync(bytes);
        return Encoding.UTF8.GetBytes(await ReadAsync(client.GetStream()));
    }

    private static async Task WriteAsync(Stream stream, string json)
    {
        byte[] body = Encoding.UTF8.GetBytes(json);
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, body.Length);
        await stream.WriteAsync(header);
        await stream.WriteAsync(body);
    }

    private static async Task<string> ReadAsync(Stream stream)
    {
        using var timeout = new CancellationTokenSource(10_000);
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, timeout.Token);
        var body = new byte[BinaryPrimitives.ReadInt32BigEndian(header)];
        await stream.ReadExactlyAsync(body, timeout.Token);
        return Encoding.UTF8.GetString(body);
    }

    // Backend giả: mỗi kết nối nhận 1 request, gọi handler để lấy trả lời (null = không trả lời).
    private sealed class FakeBackend : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Func<string, Task<string?>> _handler;
        private int _received;

        public FakeBackend(Func<string, Task<string?>> handler)
        {
            _handler = handler;
            _listener.Start();
            _ = Task.Run(AcceptLoopAsync);
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public int Received => Volatile.Read(ref _received);

        private async Task AcceptLoopAsync()
        {
            try
            {
                while (true)
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync();
                    _ = Task.Run(() => ServeAsync(client));
                }
            }
            catch (Exception) { }   // listener đã đóng
        }

        private async Task ServeAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    string request = await ReadAsync(client.GetStream());
                    Interlocked.Increment(ref _received);
                    string? reply = await _handler(request);
                    if (reply is not null) await WriteAsync(client.GetStream(), reply);
                }
                catch (Exception) { }
            }
        }

        public void Dispose() => _listener.Stop();
    }
}
