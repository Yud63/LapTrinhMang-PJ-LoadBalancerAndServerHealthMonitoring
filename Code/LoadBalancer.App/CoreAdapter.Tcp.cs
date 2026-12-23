using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;
using LoadBalancer.Core;
using Shared.Logging;
using Shared.Protocol;

namespace LoadBalancer.App;

// Phần TCP tạm để thử GUI với backend thật trên máy.
// Dùng FrameCodec của nhóm để đọc và ghi gói tin.
internal partial class CoreAdapter
{
    private readonly RoundRobinAlgorithm roundRobin = new RoundRobinAlgorithm();
    private readonly LeastConnectionsAlgorithm leastConnections = new LeastConnectionsAlgorithm();

    private async Task AcceptAsync(TcpListener listener, CancellationToken token)
    {
        List<Task> clients = new List<Task>();
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(token);
                // Giữ lại các tác vụ đang chạy để đợi chúng khi đóng ứng dụng.
                for (int i = clients.Count - 1; i >= 0; i--)
                {
                    if (clients[i].IsCompleted)
                        clients.RemoveAt(i);
                }
                clients.Add(HandleClientAsync(client, token));
            }
        }
        finally
        {
            await Task.WhenAll(clients);
        }
    }

    // Một kết nối của client chỉ gửi một request.
    private async Task HandleClientAsync(TcpClient client, CancellationToken token)
    {
        string? address = null;
        try
        {
            address = client.Client.RemoteEndPoint?.ToString();
            Log(LogLevel.Info, "connected", ("client", address));
            NetworkStream stream = client.GetStream();
            byte[] reply;
            try
            {
                using CancellationTokenSource read = CreateTimeout(config.ClientReadMs, token);
                byte[]? data = await FrameCodec.ReadFrameAsync(stream, config.MaxMessageBytes, read.Token);
                if (data == null)
                    return;

                RequestMessage request = ValidateRequest(data);
                reply = await RouteAsync(request, data, token);
            }
            catch (ProtocolException ex)
            {
                Log(LogLevel.Warn, "error", ("id", ex.Id), ("code", ex.Code));
                reply = MessageSerializer.Serialize(ex.ToErrorMessage());
            }

            using CancellationTokenSource write = CreateTimeout(config.ClientReadMs, token);
            await FrameCodec.WriteFrameAsync(stream, reply, config.MaxMessageBytes, write.Token);
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
                Log(LogLevel.Warn, "client_error", ("client", address), ("reason", ex.Message));
        }
        finally
        {
            client.Dispose();
            Log(LogLevel.Info, "disconnected", ("client", address));
        }
    }

    // Kiểm tra dữ liệu theo mục 4 trước khi gửi cho backend.
    private static RequestMessage ValidateRequest(byte[] data)
    {
        RequestMessage? request = MessageSerializer.Deserialize(data) as RequestMessage;
        if (request == null)
            throw new ProtocolException(ErrorCodes.InvalidRequest, "Cần REQUEST.");

        JsonElement payload = request.Payload;
        bool valid;
        switch (request.Op)
        {
            case Ops.Echo:
                valid = ValidText(payload);
                break;
            case Ops.Compute:
                valid = InRange(payload, "n", 1, ProtocolLimits.MaxComputeN);
                break;
            case Ops.Delay:
                valid = InRange(payload, "ms", 0, ProtocolLimits.MaxDelayMs);
                break;
            case Ops.Info:
                valid = payload.GetPropertyCount() == 0;
                break;
            default:
                throw new ProtocolException(ErrorCodes.UnknownOp, "Op không hỗ trợ.", request.Id);
        }

        if (!valid)
            throw new ProtocolException(ErrorCodes.InvalidRequest, "Payload không hợp lệ.", request.Id);
        return request;
    }

    private static bool ValidText(JsonElement payload)
    {
        if (!payload.TryGetProperty("text", out JsonElement value))
            return false;
        if (value.ValueKind != JsonValueKind.String)
            return false;

        try
        {
            string? text = value.GetString();
            return text != null && text.Length <= ProtocolLimits.MaxEchoChars;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool InRange(JsonElement payload, string key, int min, int max)
    {
        if (!payload.TryGetProperty(key, out JsonElement value))
            return false;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int number))
            return false;
        return number >= min && number <= max;
    }

    private Backend? ChooseBackend(string algorithmName, Backend? failed)
    {
        // Chọn và tăng bộ đếm trong cùng một lần khóa để request kế tiếp thấy đúng tải.
        lock (gate)
        {
            Backend? server;
            if (algorithmName == Algorithms.RoundRobin)
                server = roundRobin.Select(pool, failed);
            else
                server = leastConnections.Select(pool, failed);

            if (server != null)
                server.ConnectionOpened();
            return server;
        }
    }

    private async Task<byte[]> RouteAsync(RequestMessage request, byte[] data, CancellationToken token)
    {
        Stopwatch watch = Stopwatch.StartNew();
        string selectedAlgorithm = Algorithm;
        Backend? lastServer = null;
        string status = ErrorCodes.NoBackendAvailable;
        long elapsed = 0;
        byte[]? reply = null;

        // Lần đầu gửi bình thường. Nếu lỗi đường truyền, chỉ thử thêm một backend khác.
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            Backend? server = ChooseBackend(selectedAlgorithm, lastServer);
            if (server == null)
                break;

            lastServer = server;
            try
            {
                byte[] answer = await ForwardAsync(server, data, token);
                ProtocolMessage message = MessageSerializer.Deserialize(answer);
                if (message is ResponseMessage result && result.Id == request.Id)
                {
                    lock (gate)
                    {
                        totals[server]++;
                    }
                    elapsed = result.ElapsedMs;
                    status = result.Status;
                }
                else if (message is ErrorMessage error && (error.Id == null || error.Id == request.Id))
                {
                    // Backend đã trả ERROR thì giữ nguyên gói lỗi và không thử lại.
                    status = error.Code;
                }
                else
                {
                    throw new IOException("Phản hồi backend không hợp lệ.");
                }

                reply = answer;
                break;
            }
            catch (Exception ex) when (ex is SocketException || ex is IOException ||
                                       ex is ProtocolException || ex is OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                if (ex is OperationCanceledException)
                    status = ErrorCodes.Timeout;
                else
                    status = ErrorCodes.BackendError;

                server.ReportFailure(config.HealthCheck.FailThreshold);
                PublishStates("forward");
                Log(LogLevel.Warn, "backend_error", ("backend", server.Name), ("id", request.Id), ("code", status));
            }
            finally
            {
                // Dù thành công hay lỗi cũng phải giảm số kết nối.
                server.ConnectionClosed();
            }
        }

        RequestRoutedEventArgs info = new RequestRoutedEventArgs(DateTimeOffset.Now, request.Id,
            request.Op, selectedAlgorithm, lastServer?.Name, elapsed, watch.ElapsedMilliseconds, status);
        LogRequest(info);

        if (reply != null)
            return reply;
        ErrorMessage failure = new ErrorMessage(request.Id, status, "Không chuyển được request.");
        return MessageSerializer.Serialize(failure);
    }

    private void LogRequest(RequestRoutedEventArgs info)
    {
        LogLevel level = LogLevel.Info;
        if (info.Status != "OK")
            level = LogLevel.Warn;

        Log(level, "request", ("id", info.Id), ("op", info.Op), ("algo", info.Algorithm),
            ("backend", info.Backend), ("elapsedMs", info.ElapsedMs),
            ("totalMs", info.TotalMs), ("status", info.Status));
        RequestRouted?.Invoke(info);
    }

    private async Task<byte[]> ForwardAsync(Backend server, byte[] data, CancellationToken token)
    {
        using TcpClient client = new TcpClient();
        using CancellationTokenSource connect = CreateTimeout(config.ConnectMs, token);
        try
        {
            await client.ConnectAsync(server.Host, server.Port, connect.Token);
        }
        catch (OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            throw new IOException("Quá giờ kết nối backend.");
        }

        // Chuyển nguyên các byte nhận được. Không tự đóng gói JSON lần nữa.
        using CancellationTokenSource read = CreateTimeout(config.ReadMs, token);
        NetworkStream stream = client.GetStream();
        await FrameCodec.WriteFrameAsync(stream, data, config.MaxMessageBytes, read.Token);
        byte[]? reply = await FrameCodec.ReadFrameAsync(stream, config.MaxMessageBytes, read.Token);
        if (reply == null)
            throw new IOException("Backend đóng kết nối.");
        return reply;
    }

    // Ngừng chờ khi hết thời gian cho phép hoặc khi người dùng đóng Form.
    private static CancellationTokenSource CreateTimeout(int ms, CancellationToken token)
    {
        CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(ms);
        return timeout;
    }
}
