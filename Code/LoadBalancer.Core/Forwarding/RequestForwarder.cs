using System.Net.Sockets;
using Shared.Protocol;

namespace LoadBalancer.Core.Forwarding;

internal enum FailureKind
{
    Connect,   // không mở được kết nối tới backend
    Timeout,   // đã kết nối nhưng backend không trả lời kịp
    Broken     // kết nối đứt hoặc backend trả dữ liệu sai
}

// Lỗi khi làm việc với một backend. LB bắt lỗi này để thử lại backend khác.
internal sealed class BackendFailureException(FailureKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public FailureKind Kind { get; } = kind;
}

// Trả lời của backend: giữ nguyên byte để chuyển tiếp nguyên văn, kèm bản đã đọc để LB biết là RESPONSE hay ERROR.
internal sealed record BackendReply(byte[] Raw, ProtocolMessage Message);

// Gửi 1 request tới 1 backend và chờ trả lời. Mỗi request dùng 1 kết nối riêng.
// Request và trả lời được chuyển tiếp NGUYÊN VĂN (đặc tả mục 8, bước 3 và 4).
internal sealed class RequestForwarder(LoadBalancerConfig config)
{
    public async Task<BackendReply> ForwardAsync(Backend backend, byte[] rawRequest, CancellationToken stopToken)
    {
        // "using": socket luôn được đóng, kể cả khi có lỗi.
        using var tcp = new TcpClient();

        try
        {
            using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
            connectTimeout.CancelAfter(config.ConnectMs);
            await tcp.ConnectAsync(backend.Host, backend.Port, connectTimeout.Token);
        }
        catch (OperationCanceledException) when (!stopToken.IsCancellationRequested)
        {
            throw new BackendFailureException(FailureKind.Connect, "qua gio ket noi");
        }
        catch (SocketException ex)
        {
            throw new BackendFailureException(FailureKind.Connect, ex.SocketErrorCode.ToString(), ex);
        }

        using var ioTimeout = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
        ioTimeout.CancelAfter(config.ReadMs);

        try
        {
            NetworkStream stream = tcp.GetStream();
            await FrameCodec.WriteFrameAsync(stream, rawRequest, config.MaxMessageBytes, ioTimeout.Token);
            byte[]? raw = await FrameCodec.ReadFrameAsync(stream, config.MaxMessageBytes, ioTimeout.Token);
            if (raw is null)
                throw new BackendFailureException(FailureKind.Broken, "backend dong ket noi khi chua tra loi");

            ProtocolMessage message = MessageSerializer.Deserialize(raw);   // dữ liệu sai thì ném ProtocolException
            if (message is not (ResponseMessage or ErrorMessage))
                throw new BackendFailureException(FailureKind.Broken, "backend tra sai loai message");

            return new BackendReply(raw, message);
        }
        catch (OperationCanceledException) when (!stopToken.IsCancellationRequested)
        {
            throw new BackendFailureException(FailureKind.Timeout, "backend khong tra loi kip");
        }
        catch (Exception ex) when (ex is IOException or SocketException or ProtocolException)
        {
            throw new BackendFailureException(FailureKind.Broken, ex.Message, ex);
        }
    }
}
