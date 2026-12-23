using System.Net.Sockets;
using System.Text.Json;
using Shared.Protocol;

namespace Client.Core;

// Gửi một request: mở kết nối, gửi, đọc trả lời, đóng.
public sealed class LbClient
{
    private readonly ClientConfig _config;
    private int _sequence;

    public LbClient(ClientConfig config) => _config = config;

    public Task<ProtocolMessage> EchoAsync(string text) =>
        SendAsync(Ops.Echo, new { text });

    public Task<ProtocolMessage> ComputeAsync(int n) =>
        SendAsync(Ops.Compute, new { n });

    public Task<ProtocolMessage> DelayAsync(int ms) =>
        SendAsync(Ops.Delay, new { ms });

    public Task<ProtocolMessage> InfoAsync() =>
        SendAsync(Ops.Info, new { });

    // Trả về ResponseMessage hoặc ErrorMessage.
    // Không kết nối được thì ném SocketException / IOException / TimeoutException.
    public async Task<ProtocolMessage> SendAsync(string op, object payload)
    {
        var number = Interlocked.Increment(ref _sequence);
        var id = $"{_config.ClientId}-{number:D6}";
        var request = new RequestMessage(id, op, JsonSerializer.SerializeToElement(payload));

        using var client = new TcpClient();
        using (var connectTimeout = new CancellationTokenSource(_config.ConnectMs))
        {
            try
            {
                await client.ConnectAsync(_config.LbHost, _config.LbPort, connectTimeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException("Het gio khi mo ket noi");
            }
        }

        var stream = client.GetStream();
        using var readTimeout = new CancellationTokenSource(_config.ReadTimeoutMs);
        try
        {
            await FrameCodec.WriteMessageAsync(
                stream, request, _config.MaxMessageBytes, readTimeout.Token);
            var reply = await FrameCodec.ReadMessageAsync(
                stream, _config.MaxMessageBytes, readTimeout.Token);

            return reply ?? throw new IOException("Server dong ket noi ma khong tra loi");
        }
        catch (OperationCanceledException)
        {
            return new ErrorMessage(id, ErrorCodes.Timeout, "het gio cho tra loi");
        }
    }
}
