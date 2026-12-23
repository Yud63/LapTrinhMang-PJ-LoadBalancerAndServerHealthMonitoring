using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Shared.Logging;
using Shared.Protocol;

namespace Backend;

public sealed class BackendServer
{
    private readonly BackendConfig _config;
    private readonly Logger _log;
    private readonly BackendStats _stats = new();
    private readonly RequestHandler _handler;

    public BackendServer(BackendConfig config, Logger log)
    {
        _config = config;
        _log = log;
        _handler = new RequestHandler(config.Name, _stats);
    }

    public async Task RunAsync(CancellationToken stop)
    {
        var listener = new TcpListener(IPAddress.Any, _config.ListenPort);
        listener.Start();
        _log.Info("start", ("port", _config.ListenPort));

        try
        {
            while (true)
            {
                var client = await listener.AcceptTcpClientAsync(stop);
                _ = HandleClientAsync(client, stop);   // không await: nhận tiếp kết nối khác ngay
            }
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C
        }
        finally
        {
            listener.Stop();
            _log.Info("stop");
        }
    }

    // Mỗi kết nối xử lý đúng một request rồi đóng 
    private async Task HandleClientAsync(TcpClient client, CancellationToken stop)
    {
        using (client)
        {
            try
            {
                var remote = client.Client.RemoteEndPoint;
                _log.Info("connect", ("from", remote));

                var stream = client.GetStream();
                using var timeout = new CancellationTokenSource(_config.ReadMs);
                ProtocolMessage? reply;

                try
                {
                    var message = await FrameCodec.ReadMessageAsync(
                        stream, _config.MaxMessageBytes, timeout.Token);

                    reply = message switch
                    {
                        null => null,                       // bên kia đóng, không gửi gì
                        RequestMessage request => await ProcessAsync(request, stop),
                        // PING của health check: trả PONG kèm số request đang xử lý
                        PingMessage => new PongMessage(_config.Name, _stats.Active),
                        _ => new ErrorMessage(null, ErrorCodes.InvalidRequest, "type khong duoc ho tro")
                    };
                }
                catch (ProtocolException ex)
                {
                    _log.Warn("bad_request", ("code", ex.Code), ("reason", ex.Message));
                    reply = ex.ToErrorMessage();
                }

                if (reply is not null)
                {
                    using var writeTimeout = new CancellationTokenSource(_config.ReadMs);
                    await FrameCodec.WriteMessageAsync(
                        stream, reply, _config.MaxMessageBytes, writeTimeout.Token);
                }

                _log.Info("disconnect", ("from", remote));
            }
            catch (Exception ex)    // lỗi của một kết nối không được làm dừng server
            {
                _log.Error("connection_error", ("reason", ex.Message));
            }
        }
    }

    // Xử lý một REQUEST: đếm request đang chạy, ghi log 
    private async Task<ProtocolMessage> ProcessAsync(RequestMessage request, CancellationToken stop)
    {
        var watch = Stopwatch.StartNew();
        var status = ErrorCodes.Internal;
        _stats.Begin();

        try
        {
            var reply = await _handler.HandleAsync(request, stop);
            status = reply is ErrorMessage error ? error.Code : "OK";
            return reply;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Error("internal_error", ("id", request.Id), ("reason", ex.Message));
            return new ErrorMessage(request.Id, ErrorCodes.Internal, "loi xu ly o Backend");
        }
        finally
        {
            _stats.End();
            _log.Info("request", ("id", request.Id), ("op", request.Op),
                      ("backend", _config.Name), ("elapsedMs", watch.ElapsedMilliseconds),
                      ("status", status));
        }
    }
}
