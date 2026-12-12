using System.Net.Sockets;

namespace LoadBalancer.Core.Forwarding;

// Gửi 1 request tới Backend và chờ trả lời. Mỗi request dùng 1 kết nối riêng.
internal sealed class RequestForwarder(LoadBalancerOptions options)
{
    public async Task<byte[]> ForwardAsync(byte[] request, CancellationToken stopToken)
    {
        // "using": socket luôn được đóng, kể cả khi có lỗi.
        using var backend = new TcpClient();

        using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(stopToken))
        {
            connectTimeout.CancelAfter(options.ConnectMs);
            try
            {
                await backend.ConnectAsync(options.BackendHost, options.BackendPort, connectTimeout.Token);
            }
            catch (OperationCanceledException) when (!stopToken.IsCancellationRequested)
            {
                // Không kết nối được thì tính là lỗi Backend, khác với hết giờ chờ đọc.
                throw new IOException("Qua gio ket noi toi Backend");
            }
        }

        using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(stopToken);
        readTimeout.CancelAfter(options.ReadMs);

        NetworkStream stream = backend.GetStream();
        await TempFrame.WriteAsync(stream, request, readTimeout.Token);
        return await TempFrame.ReadAsync(stream, options.MaxMessageBytes, readTimeout.Token);
    }
}
