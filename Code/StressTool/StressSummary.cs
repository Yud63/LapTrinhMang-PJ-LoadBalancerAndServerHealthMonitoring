namespace StressTool;

// Tổng hợp số liệu của một lần chạy: bao nhiêu request, thành công / lỗi,
// thời gian trung bình, p95, số request mỗi giây, và mỗi backend nhận bao nhiêu request.
//
// Thời gian trung bình, p95 và lớn nhất chỉ tính trên các request THÀNH CÔNG,
// vì request lỗi (ví dụ hết giờ 15 giây) sẽ làm số liệu méo đi.
public class StressSummary
{
    public int Total { get; set; }                 // tổng số request
    public int OkCount { get; set; }               // số request thành công
    public int FailCount { get; set; }             // số request lỗi
    public double AvgMs { get; set; }              // thời gian phản hồi trung bình (ms)
    public long P95Ms { get; set; }                // p95: 95% request nhanh hơn hoặc bằng số này (ms)
    public long MaxMs { get; set; }                // thời gian phản hồi lớn nhất (ms)
    public double RequestsPerSecond { get; set; }  // tổng request / thời gian chạy (giây)

    // Số request thành công của từng backend, ví dụ B1 -> 34, B2 -> 33, B3 -> 33
    public Dictionary<string, int> BackendCounts { get; set; } = new Dictionary<string, int>();

    // totalMs = tổng thời gian chạy cả bài test (ms), đo bằng Stopwatch ở Program.
    public static StressSummary Calculate(List<RequestResult> results, long totalMs)
    {
        StressSummary summary = new StressSummary();
        summary.Total = results.Count;

        List<long> okLatencies = new List<long>();

        foreach (RequestResult r in results)
        {
            if (r.Ok)
            {
                summary.OkCount++;
                okLatencies.Add(r.LatencyMs);

                // Đếm số request của từng backend
                if (summary.BackendCounts.ContainsKey(r.Backend))
                {
                    summary.BackendCounts[r.Backend]++;
                }
                else
                {
                    summary.BackendCounts[r.Backend] = 1;
                }
            }
            else
            {
                summary.FailCount++;
            }
        }

        if (okLatencies.Count > 0)
        {
            okLatencies.Sort();   // xếp tăng dần: nhanh nhất ở đầu, chậm nhất ở cuối
            summary.AvgMs = okLatencies.Average();
            summary.MaxMs = okLatencies[okLatencies.Count - 1];
            summary.P95Ms = Percentile(okLatencies, 95);
        }

        // Math.Max(totalMs, 1): tránh chia cho 0 nếu chạy xong quá nhanh
        double seconds = Math.Max(totalMs, 1) / 1000.0;
        summary.RequestsPerSecond = summary.Total / seconds;

        return summary;
    }

    // Phân vị (percentile) theo cách "thứ hạng gần nhất":
    // danh sách đã xếp tăng dần, lấy phần tử ở vị trí làm tròn lên của (percent% x số phần tử).
    // Ví dụ 100 số, p95 -> phần tử thứ 95. Dùng toàn số nguyên để không bị sai số làm tròn.
    public static long Percentile(List<long> sortedValues, int percent)
    {
        int rank = (percent * sortedValues.Count + 99) / 100;   // chia làm tròn lên
        if (rank < 1)
        {
            rank = 1;
        }

        return sortedValues[rank - 1];   // vị trí tính từ 1, còn chỉ số mảng tính từ 0
    }

    // Phân bố tải dạng chữ, ví dụ "B1:34;B2:33;B3:33" (xếp theo tên backend).
    public string BackendText()
    {
        List<string> parts = new List<string>();

        foreach (string name in BackendCounts.Keys.OrderBy(k => k))
        {
            parts.Add(name + ":" + BackendCounts[name]);
        }

        return string.Join(";", parts);
    }
}
