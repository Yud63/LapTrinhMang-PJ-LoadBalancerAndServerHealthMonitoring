using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Shared.Protocol;

namespace LoadBalancer.Core.Forwarding;

// Server TCP của Load Balancer: nhận nhiều Client cùng lúc và chuyển request tới Backend.
public sealed class LoadBalancerServer(LoadBalancerOptions options, Action<string> log)
{
    private readonly RequestForwarder _forwarder = new(options);
    private readonly CancellationTokenSource _stop = new();
    private TcpListener? _listener;
    private Task? _acceptLoop;

    // Cổng đang nghe thật sự (hữu ích khi test với ListenPort = 0).
    public int Port => ((IPEndPoint)_listener!.LocalEndpoint).Port;

    public void Start()
    {
        _listener = new TcpListener(IPAddress.Any, options.ListenPort);
        _listener.Start();
        log($"start port={Port}");
        _acceptLoop = AcceptLoopAsync(_listener);
    }

    public async Task StopAsync()
    {
        _stop.Cancel();
        if (_acceptLoop is not null) await _acceptLoop;
        _listener?.Stop();
        log("stop");
    }

    private async Task AcceptLoopAsync(TcpListener listener)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await listener.AcceptTcpClientAsync(_stop.Token);
                // Không await: để quay lại nhận Client kế tiếp ngay, đây là chỗ xử lý đồng thời.
                _ = HandleClientAsync(client);
            }
            catch (OperationCanceledException)
            {
                break; // đang dừng server
            }
            catch (SocketException ex)
            {
                log($"accept error={ex.SocketErrorCode}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        // Mọi lỗi được bắt trong hàm này, nên 1 Client lỗi không ảnh hưởng Client khác.
        using (client)
        {
            string remote = "?";
            string? id = null;
            try
            {
                remote = client.Client.RemoteEndPoint?.ToString() ?? "?";
                log($"connected client={remote}");
                NetworkStream stream = client.GetStream();

                byte[] request;
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token))
                {
                    timeout.CancelAfter(options.ClientReadMs);
                    try
                    {
                        request = await TempFrame.ReadAsync(stream, options.MaxMessageBytes, timeout.Token);
                    }
                    catch (InvalidDataException ex)
                    {
                        await SendErrorAsync(stream, null, ErrorCodes.InvalidFrame, ex.Message);
                        return;
                    }
                    catch (OperationCanceledException)
                    {
                        log($"client read timeout client={remote}");
                        return; // gói chưa đủ thì không xử lý, chỉ đóng kết nối
                    }
                }

                try
                {
                    using var json = JsonDocument.Parse(request);
                    if (json.RootElement.ValueKind == JsonValueKind.Object &&
                        json.RootElement.TryGetProperty("id", out var value) &&
                        value.ValueKind == JsonValueKind.String)
                        id = value.GetString();
                }
                catch (JsonException)
                {
                    await SendErrorAsync(stream, null, ErrorCodes.InvalidJson, "Noi dung khong phai JSON hop le");
                    return;
                }

                // TODO: kiểm tra đủ trường của REQUEST (mục 3, 4) khi có class Message.

                byte[] response;
                try
                {
                    response = await _forwarder.ForwardAsync(request, _stop.Token);
                }
                catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
                {
                    await SendErrorAsync(stream, id, ErrorCodes.Timeout, "Backend khong tra loi kip");
                    return;
                }
                catch (Exception ex) when (ex is IOException or SocketException or InvalidDataException)
                {
                    log($"backend error id={id} detail={ex.Message}");
                    await SendErrorAsync(stream, id, ErrorCodes.BackendError, "Loi ket noi toi Backend");
                    return;
                }

                await SendAsync(stream, response);
                log($"request id={id} status=forwarded");
            }
            catch (Exception ex)
            {
                // Client ngắt đột ngột hoặc lỗi không lường trước: ghi log, LB vẫn chạy.
                log($"error client={remote} detail={ex.Message}");
            }
            finally
            {
                log($"disconnected client={remote}");
            }
        }
    }

    private Task SendErrorAsync(Stream stream, string? id, string code, string message)
    {
        log($"error id={id ?? "null"} code={code}");
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(
            new { type = MessageTypes.Error, id, code, message });
        return SendAsync(stream, body);
    }

    private async Task SendAsync(Stream stream, byte[] body)
    {
        // Ghi cũng cần timeout, phòng khi Client không chịu nhận dữ liệu.
        using var timeout = new CancellationTokenSource(options.ClientReadMs);
        await TempFrame.WriteAsync(stream, body, timeout.Token);
    }
}
