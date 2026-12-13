using System.Diagnostics;
using Shared.Logging;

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

        for (int i = 1; i <= _options.RequestsPerClient; i++)
        {
            string id = clientCode + "-" + i.ToString("000000");

            RequestResult result;
            Stopwatch watch = Stopwatch.StartNew();   // bấm đồng hồ

            try
            {
                result = SendOneRequest(id);
            }
            catch (Exception ex)
            {
                // Lỗi bất ngờ của một request không được làm sập cả chương trình
                // (lỗi chưa bắt trong một Thread sẽ làm cả chương trình dừng).
                result = new RequestResult();
                result.Id = id;
                result.Ok = false;
                result.ErrorCode = "INTERNAL";
                _log.Error("request_exception", ("id", id), ("reason", ex.Message));
            }

            watch.Stop();   // dừng đồng hồ
            result.LatencyMs = watch.ElapsedMilliseconds;

            lock (_resultsLock)
            {
                _results.Add(result);
            }
        }
    }

    // Gửi MỘT request tới Load Balancer và đọc trả lời.
    //
    // TODO: viết sau khi leader đưa FrameCodec và Message lên main (Shared/Protocol).
    // Các bước sẽ làm (theo 04.md v1.0):
    //   1. Mở kết nối TCP tới _config.LbHost:_config.LbPort (timeout _config.ConnectMs).
    //   2. Tạo REQUEST { id, op = _options.Op, payload } và gửi bằng FrameCodec (4 byte độ dài + JSON).
    //   3. Đọc trả lời (timeout _config.ReadTimeoutMs): RESPONSE thì lấy "backend", ERROR thì lấy "code".
    //   4. Đóng kết nối (dùng using để chắc chắn giải phóng socket).
    //
    // Hiện tại chưa có FrameCodec nên mỗi request được ghi nhận là thất bại NOT_IMPLEMENTED.
    private RequestResult SendOneRequest(string id)
    {
        RequestResult result = new RequestResult();
        result.Id = id;
        result.Ok = false;
        result.ErrorCode = "NOT_IMPLEMENTED";
        return result;
    }
}
