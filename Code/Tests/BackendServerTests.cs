using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Backend;
using Shared.Logging;
using Shared.Protocol;

namespace Tests;

// Chạy Backend thật trên cổng trống của máy, gửi gói bằng FrameCodec
public sealed class BackendServerTests : IAsyncLifetime
{
    private readonly CancellationTokenSource _stop = new();
    private BackendConfig _config = null!;
    private Task _run = null!;

    public async Task InitializeAsync()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        _config = new BackendConfig { Name = "BT", ListenPort = port, ReadMs = 1000 };
        var log = new Logger("BT", null, writeConsole: false);
        _run = new BackendServer(_config, log).RunAsync(_stop.Token);
        await Task.Delay(200);               // chờ listener mở xong
    }

    public async Task DisposeAsync()
    {
        _stop.Cancel();
        await _run;
    }

    private async Task<ProtocolMessage?> SendAsync(ProtocolMessage message)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, _config.ListenPort);
        var stream = client.GetStream();
        using var cts = new CancellationTokenSource(5000);
        await FrameCodec.WriteMessageAsync(stream, message, cancellationToken: cts.Token);
        return await FrameCodec.ReadMessageAsync(stream, cancellationToken: cts.Token);
    }

    private static RequestMessage Req(string id, string op, string payload) =>
        new(id, op, JsonDocument.Parse(payload).RootElement.Clone());

    [Fact]
    public async Task Ping_ReturnsPongWithNameAndActive()
    {
        var reply = await SendAsync(new PingMessage());

        var pong = Assert.IsType<PongMessage>(reply);
        Assert.Equal("BT", pong.Backend);
        Assert.Equal(0, pong.Active);
    }

    [Fact]
    public async Task Pong_CountsRunningRequests()
    {
        var slow = SendAsync(Req("c01-000001", "DELAY", """{"ms":800}"""));
        await Task.Delay(300);

        var pong = Assert.IsType<PongMessage>(await SendAsync(new PingMessage()));
        Assert.Equal(1, pong.Active);

        Assert.IsType<ResponseMessage>(await slow);
        pong = Assert.IsType<PongMessage>(await SendAsync(new PingMessage()));
        Assert.Equal(0, pong.Active);
    }

    [Fact]
    public async Task Request_ReturnsResponseWithSameId()
    {
        var reply = await SendAsync(Req("c01-000007", "ECHO", """{"text":"hi"}"""));

        var r = Assert.IsType<ResponseMessage>(reply);
        Assert.Equal("c01-000007", r.Id);
        Assert.Equal("BT", r.Backend);
    }

    [Fact]
    public async Task Info_CountsHandledRequests()
    {
        await SendAsync(Req("c01-000001", "ECHO", """{"text":"a"}"""));
        await SendAsync(Req("c01-000002", "ECHO", """{"text":"b"}"""));

        var reply = await SendAsync(Req("c01-000003", "INFO", "{}"));

        var r = Assert.IsType<ResponseMessage>(reply);
        Assert.Equal(2, r.Result.GetProperty("totalHandled").GetInt64());
    }

    [Fact]
    public async Task ResponseFrame_HasValidFourByteLengthPrefix()
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, _config.ListenPort);
        var stream = client.GetStream();
        await FrameCodec.WriteMessageAsync(stream, new PingMessage());

        var body = await FrameCodec.ReadFrameAsync(stream);

        Assert.NotNull(body);
        Assert.Contains("\"type\":\"PONG\"", Encoding.UTF8.GetString(body!));
    }

    [Fact]
    public async Task ZeroLengthFrame_GetsInvalidFrameError()
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, _config.ListenPort);
        var stream = client.GetStream();
        await stream.WriteAsync(new byte[] { 0, 0, 0, 0 });

        var reply = await FrameCodec.ReadMessageAsync(stream);

        var e = Assert.IsType<ErrorMessage>(reply);
        Assert.Equal(ErrorCodes.InvalidFrame, e.Code);
    }

    [Fact]
    public async Task BadJson_GetsInvalidJsonError()
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, _config.ListenPort);
        var stream = client.GetStream();
        await FrameCodec.WriteFrameAsync(stream, Encoding.UTF8.GetBytes("{khong phai json"));

        var reply = await FrameCodec.ReadMessageAsync(stream);

        var e = Assert.IsType<ErrorMessage>(reply);
        Assert.Equal(ErrorCodes.InvalidJson, e.Code);
    }

    [Fact]
    public async Task UnknownOp_GetsUnknownOpError()
    {
        var reply = await SendAsync(Req("c01-000009", "SORT", "{}"));

        var e = Assert.IsType<ErrorMessage>(reply);
        Assert.Equal(ErrorCodes.UnknownOp, e.Code);
        Assert.Equal("c01-000009", e.Id);
    }

    [Fact]
    public async Task ClientClosingWithoutData_DoesNotStopServer()
    {
        using (var silent = new TcpClient())
            await silent.ConnectAsync(IPAddress.Loopback, _config.ListenPort);

        Assert.IsType<PongMessage>(await SendAsync(new PingMessage()));
    }

    [Fact]
    public async Task ManyParallelRequests_AllAnswered()
    {
        var tasks = Enumerable.Range(0, 30)
            .Select(i => SendAsync(Req($"c01-{i:D6}", "ECHO", $$"""{"text":"m{{i}}"}""")));

        var replies = await Task.WhenAll(tasks);

        Assert.All(replies, r => Assert.IsType<ResponseMessage>(r));
    }
}
