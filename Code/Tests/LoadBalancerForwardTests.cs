using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using LoadBalancer.Core.Forwarding;

namespace Tests;

public class LoadBalancerForwardTests
{
    private const string Request = """{"type":"REQUEST","id":"c01-000001","op":"ECHO","payload":{"text":"hi"}}""";
    private const string Reply = """{"type":"RESPONSE","id":"c01-000001","status":"OK","backend":"B1","result":{"text":"hi"},"elapsedMs":1}""";

    [Fact]
    public async Task Forwards_many_clients_at_the_same_time()
    {
        // Backend giả: đợi đủ 5 request rồi mới trả lời, chứng tỏ LB xử lý đồng thời.
        using var backend = new TcpListener(IPAddress.Loopback, 0);
        backend.Start();
        var fake = Task.Run(async () =>
        {
            var waiting = new List<TcpClient>();
            for (int i = 0; i < 5; i++)
            {
                var c = await backend.AcceptTcpClientAsync();
                Assert.Equal(Request, await ReadAsync(c.GetStream()));
                waiting.Add(c);
            }
            foreach (var c in waiting)
            {
                await WriteAsync(c.GetStream(), Reply);
                c.Dispose();
            }
        });

        var lb = StartLb(((IPEndPoint)backend.LocalEndpoint).Port);
        var replies = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendAsync(lb.Port, Request)));
        await fake;
        await lb.StopAsync();

        Assert.All(replies, r => Assert.Equal(Reply, r));
    }

    [Fact]
    public async Task Backend_down_returns_BACKEND_ERROR()
    {
        var temp = new TcpListener(IPAddress.Loopback, 0);
        temp.Start();
        int closedPort = ((IPEndPoint)temp.LocalEndpoint).Port;
        temp.Stop();

        var lb = StartLb(closedPort);
        var first = await SendAsync(lb.Port, Request);
        var second = await SendAsync(lb.Port, Request); // LB vẫn sống sau lỗi
        await lb.StopAsync();

        Assert.Contains("BACKEND_ERROR", first);
        Assert.Contains("BACKEND_ERROR", second);
    }

    [Fact]
    public async Task Silent_backend_returns_TIMEOUT()
    {
        using var backend = new TcpListener(IPAddress.Loopback, 0);
        backend.Start(); // nhận kết nối nhưng không bao giờ trả lời

        var lb = StartLb(((IPEndPoint)backend.LocalEndpoint).Port);
        var reply = await SendAsync(lb.Port, Request);
        await lb.StopAsync();

        Assert.Contains("TIMEOUT", reply);
    }

    [Fact]
    public async Task Bad_json_returns_INVALID_JSON()
    {
        var lb = StartLb(1);
        var reply = await SendAsync(lb.Port, "{abc");
        await lb.StopAsync();

        Assert.Contains("INVALID_JSON", reply);
    }

    private static LoadBalancerServer StartLb(int backendPort)
    {
        var lb = new LoadBalancerServer(new LoadBalancerOptions
        {
            ListenPort = 0,
            BackendHost = "127.0.0.1",
            BackendPort = backendPort,
            MaxMessageBytes = 65536,
            ConnectMs = 2000,
            ReadMs = 1000,
            ClientReadMs = 2000,
        }, _ => { });
        lb.Start();
        return lb;
    }

    private static async Task<string> SendAsync(int port, string json)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        await WriteAsync(client.GetStream(), json);
        return await ReadAsync(client.GetStream());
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
}
