using System.Diagnostics;
using System.Net.Sockets;
using Client.Core;
using Shared.Logging;
using Shared.Protocol;

namespace StressTool;

// Chạy stress test: tạo nhiều "client ảo", mỗi client là một luồng (Thread)
// chạy song song, mỗi luồng gửi lần lượt nhiều request rồi ghi lại kết quả.
public class StressRunner
{
    private readonly StressConfig _config;
    private readonly StressOptions _options;
    private readonly Logger _log;

    // Mọi luồng cùng thêm kết quả vào MỘT danh sách chung => phải có khóa
    // vì List không an toàn khi nhiều luồng cùng thêm một lúc.
    private readonly List<RequestResult> _results = new List<RequestResult>();
    private readonly object _resultsLock = new object();

    public StressRunner(StressConfig config, StressOptions options, Logger log)
    {
        _config = config;
        _options = options;
        _log = log;
    }

    // Chạy toàn bộ bài test, đợi mọi client xong rồi trả về danh sách kết quả.
    public List<RequestResult> Run()
    {
        List<Thread> threads = new List<Thread>();

        for (int i = 1; i <= _options.Clients; i++)
        {
            // Chép i sang biến mới: nếu dùng thẳng i trong lambda thì mọi luồng
            // cùng nhìn vào MỘT biến i (đã chạy xong vòng lặp) => sai số thứ tự client.
            int clientNumber = i;

            Thread thread = new Thread(() => RunOneClient(clientNumber));
            threads.Add(thread);
            thread.Start();
        }

        // Join = đợi luồng đó chạy xong
        foreach (Thread thread in threads)
        {
            thread.Join();
        }

        return _results;
    }

    // Công việc của MỘT client ảo: gửi lần lượt RequestsPerClient request.
    private void RunOneClient(int clientNumber)
    {
        // Mã client theo 04.md mục 3: <mã client>-<số thứ tự 6 chữ số>, ví dụ s01-000001
        string clientCode = "s" + clientNumber.ToString("00");

        // Mỗi client ảo dùng một LbClient riêng (của TV4, trong Client.Core).
        // LbClient tự đánh số request theo ClientId nên id có dạng s01-000001, s01-000002...
        ClientConfig clientConfig = new ClientConfig();
        clientConfig.ClientId = clientCode;
        clientConfig.LbHost = _config.LbHost;
        clientConfig.LbPort = _config.LbPort;
        clientConfig.ConnectMs = _config.ConnectMs;
        clientConfig.ReadTimeoutMs = _config.ReadTimeoutMs;
        clientConfig.MaxMessageBytes = _config.MaxMessageBytes;
        LbClient client = new LbClient(clientConfig);

        for (int i = 1; i <= _options.RequestsPerClient; i++)
        {
            string id = clientCode + "-" + i.ToString("000000");

            RequestResult result;
            DateTimeOffset startTime = DateTimeOffset.Now;   // thời điểm bắt đầu gửi
            Stopwatch watch = Stopwatch.StartNew();          // bấm đồng hồ

            try
            {
                result = SendOneRequest(client, id);
            }
            catch (Exception ex)
            {
                // Lỗi bất ngờ của một request không được làm sập cả chương trình
                // (lỗi chưa bắt trong một Thread sẽ làm cả chương trình dừng).
                result = new RequestResult();
                result.Id = id;
                result.Ok = false;
                result.ErrorCode = ErrorCodes.Internal;
                _log.Error("request_exception", ("id", id), ("reason", ex.Message));
            }

            watch.Stop();   // dừng đồng hồ
            result.Time = startTime;
            result.Op = _options.Op;
            result.LatencyMs = watch.ElapsedMilliseconds;

            lock (_resultsLock)
            {
                _results.Add(result);
            }
        }
    }

    // Gửi MỘT request tới Load Balancer (qua LbClient) và đổi trả lời thành RequestResult.
    private RequestResult SendOneRequest(LbClient client, string id)
    {
        RequestResult result = new RequestResult();
        result.Id = id;

        try
        {
            object payload = MakePayload();

            // SendAsync là hàm async (trả về Task). GetAwaiter().GetResult() nghĩa là
            // "đứng chờ cho nó chạy xong rồi lấy kết quả" - hợp với luồng Thread của ta.
            ProtocolMessage reply = client.SendAsync(_options.Op, payload).GetAwaiter().GetResult();

            if (reply is ResponseMessage response)
            {
                // Thành công: lấy tên backend đã xử lý (B1, B2...) để thống kê phân bố tải
                result.Ok = true;
                result.Backend = response.Backend;
            }
            else if (reply is ErrorMessage error)
            {
                // LB hoặc Backend trả ERROR: lấy mã lỗi (NO_BACKEND_AVAILABLE, TIMEOUT...)
                result.Ok = false;
                result.ErrorCode = error.Code;
            }
            else
            {
                result.Ok = false;
                result.ErrorCode = ErrorCodes.Internal;   // loại message không mong đợi
            }
        }
        catch (TimeoutException)
        {
            result.Ok = false;
            result.ErrorCode = ErrorCodes.Timeout;       // hết giờ mở kết nối
        }
        catch (SocketException)
        {
            result.Ok = false;
            result.ErrorCode = "CONNECT_ERROR";          // không kết nối được tới LB
        }
        catch (IOException)
        {
            result.Ok = false;
            result.ErrorCode = "CONNECT_ERROR";          // kết nối bị đứt giữa chừng
        }
        catch (ProtocolException ex)
        {
            result.Ok = false;
            result.ErrorCode = ex.Code;                  // gói trả lời sai định dạng
        }

        return result;
    }

    // Tạo payload (phần dữ liệu) theo loại request, đúng 04.md mục 4.
    private object MakePayload()
    {
        if (_options.Op == Ops.Compute)
        {
            return new { n = _options.OpValue };
        }

        if (_options.Op == Ops.Delay)
        {
            return new { ms = _options.OpValue };
        }

        return new { text = "stress test" };   // ECHO
    }
}
