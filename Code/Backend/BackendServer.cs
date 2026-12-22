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

    public BackendServer(BackendConfig config, Logger log)
    {
        _config = config;
        _log = log;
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
                _ = HandleClientAsync(client);   // không await: nhận tiếp kết nối khác ngay
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            listener.Stop();
            _log.Info("stop");
        }
    }

    // Mỗi kết nối xử lý đúng một request rồi đóng 
    private async Task HandleClientAsync(TcpClient client)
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
                        RequestMessage request => Process(request),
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

    // Xử lý một REQUEST, đếm số request đang chạy để PONG báo đúng
    private ProtocolMessage Process(RequestMessage request)
    {
        _stats.Begin();
        try
        {
            var reply = RequestHandler.Handle(request, _config.Name);
            _log.Info("request", ("id", request.Id), ("op", request.Op),
                      ("status", reply is ErrorMessage e ? e.Code : "OK"));
            return reply;
        }
        finally
        {
            _stats.End();
        }
    }
}
