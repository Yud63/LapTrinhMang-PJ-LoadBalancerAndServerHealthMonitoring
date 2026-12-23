using System.Globalization;

namespace StressTool;

// Dữ liệu của MỘT file CSV, tức là MỘT lần chạy stress test.
public class RunData
{
    public string Algo { get; set; } = "";       // ROUND_ROBIN hoặc LEAST_CONNECTIONS
    public string Tag { get; set; } = "";        // tên kịch bản, ví dụ tai-thap
    public List<RequestResult> Results { get; set; } = new List<RequestResult>();
    public long DurationMs { get; set; }         // thời gian chạy cả bài test (ms)

    // Nhãn hiển thị trên biểu đồ, ví dụ "RR tai-thap"
    public string Label
    {
        get { return ResultCsvWriter.ShortAlgo(Algo) + " " + Tag; }
    }
}

// Đọc lại file CSV do ResultCsvWriter ghi (cùng thứ tự cột) để vẽ biểu đồ.
public static class CsvResultReader
{
    public static RunData Read(string path)
    {
        string[] lines = File.ReadAllLines(path);
        RunData run = new RunData();

        // Để tính thời gian chạy: lấy lúc request đầu tiên bắt đầu và lúc request cuối cùng kết thúc
        DateTimeOffset firstStart = DateTimeOffset.MaxValue;
        DateTimeOffset lastEnd = DateTimeOffset.MinValue;

        // Dòng 0 là dòng tiêu đề nên bắt đầu đọc từ dòng 1
        for (int i = 1; i < lines.Length; i++)
        {
            string[] parts = lines[i].Split(',');

            // Phải đủ 9 cột; dòng trống hoặc dòng hỏng thì bỏ qua
            if (parts.Length < 9)
            {
                continue;
            }

            DateTimeOffset time;
            long latency;

            if (!DateTimeOffset.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
            {
                continue;
            }

            if (!long.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out latency))
            {
                continue;
            }

            RequestResult r = new RequestResult();
            r.Time = time;
            r.Id = parts[3];
            r.Op = parts[4];
            r.Backend = parts[5];
            r.LatencyMs = latency;
            r.Ok = parts[7] == "OK";
            r.ErrorCode = parts[8];
            run.Results.Add(r);

            run.Algo = parts[1];
            run.Tag = parts[2];

            DateTimeOffset end = time.AddMilliseconds(latency);
            if (time < firstStart)
            {
                firstStart = time;
            }
            if (end > lastEnd)
            {
                lastEnd = end;
            }
        }

        if (run.Results.Count > 0)
        {
            run.DurationMs = (long)(lastEnd - firstStart).TotalMilliseconds;
        }

        return run;
    }
}
