using System.Net;
using System.Net.Sockets;
using Shared.Logging;
using Shared.Protocol;

namespace Backend;

public sealed class BackendServer
{
    private readonly BackendConfig _config;
    private readonly Logger _log;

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
            // Ctrl+C
        }
        finally
        {
            listener.Stop();
            _log.Info("stop");
        }
    }

    // Mỗi kết nối xử lý đúng một request rồi đóng (04.md mục 1)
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
                        RequestMessage request => RequestHandler.Handle(request, _config.Name),
                        // Tuần 2: PingMessage => new PongMessage(...)
                        _ => new ErrorMessage(null, ErrorCodes.InvalidRequest, "type khong duoc ho tro")
                    };

                    if (message is RequestMessage r)
                        _log.Info("request", ("id", r.Id), ("op", r.Op),
                                  ("status", reply is ErrorMessage e ? e.Code : "OK"));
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
}
