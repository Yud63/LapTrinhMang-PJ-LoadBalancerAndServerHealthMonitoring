using System.Net.Sockets;
using Shared.Protocol;

namespace LoadBalancer.Core.Health;

// Gửi PING tới một backend bằng kết nối riêng, chờ PONG (đặc tả mục 7).
// Mọi lỗi (không kết nối được, quá giờ, trả không phải PONG) đều tính là false.
public sealed class TcpBackendPinger(int connectMs, int timeoutMs, int maxMessageBytes) : IBackendPinger
{
    public async Task<bool> PingAsync(Backend backend, CancellationToken cancellationToken)
    {
        try
        {
            using var client = new TcpClient();

            using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                connectTimeout.CancelAfter(connectMs);
                await client.ConnectAsync(backend.Host, backend.Port, connectTimeout.Token);
            }

            using var pongTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            pongTimeout.CancelAfter(timeoutMs);

            NetworkStream stream = client.GetStream();
            await FrameCodec.WriteMessageAsync(stream, new PingMessage(), maxMessageBytes, pongTimeout.Token);
            ProtocolMessage? reply = await FrameCodec.ReadMessageAsync(stream, maxMessageBytes, pongTimeout.Token);

            return reply is PongMessage;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // đang dừng health check, không tính là lỗi của backend
        }
        catch (Exception)
        {
            return false; // hết giờ, đứt kết nối, dữ liệu sai... đều là một lần lỗi
        }
    }
}