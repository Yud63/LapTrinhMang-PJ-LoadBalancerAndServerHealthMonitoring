using System.Globalization;

namespace StressTool;

// Ghi kết quả stress test ra file CSV: mỗi request là một dòng.
//
// Các cột: time,algo,tag,id,op,backend,latencyMs,status,errorCode
//   time       thời điểm bắt đầu gửi (ISO 8601)
//   algo       nhãn thuật toán (ROUND_ROBIN / LEAST_CONNECTIONS)
//   tag        tên kịch bản (tai-thap, tai-cao...)
//   id         mã request, ví dụ s01-000001
//   op         ECHO / COMPUTE / DELAY
//   backend    backend xử lý (rỗng nếu lỗi)
//   latencyMs  thời gian client chờ (ms)
//   status     OK hoặc ERROR
//   errorCode  mã lỗi (rỗng nếu OK)
//
// Không cần xử lý dấu phẩy trong dữ liệu vì mọi giá trị đều không chứa dấu phẩy
// (tag đã được StressOptions kiểm tra chỉ gồm chữ, số, - và _).
public static class ResultCsvWriter
{
    public const string Header = "time,algo,tag,id,op,backend,latencyMs,status,errorCode";

    // Đổi MỘT kết quả thành MỘT dòng CSV.
    public static string ToLine(RequestResult r, string algo, string tag)
    {
        string time = r.Time.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture);
        string status = r.Ok ? "OK" : "ERROR";

        return string.Join(",", time, algo, tag, r.Id, r.Op, r.Backend, r.LatencyMs, status, r.ErrorCode);
    }

    // Ghi toàn bộ kết quả ra file mới trong thư mục folder. Trả về đường dẫn file.
    // Tên file: stress-RR-DELAY-tai-thap-20261220-103015.csv
    public static string Write(string folder, string algo, string tag, string op, List<RequestResult> results)
    {
        Directory.CreateDirectory(folder);

        string fileName = "stress-" + ShortAlgo(algo) + "-" + op + "-" + tag + "-"
                          + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv";
        string path = Path.Combine(folder, fileName);

        // Các luồng xong lúc khác nhau nên danh sách đang lộn xộn: sắp xếp theo thời điểm gửi
        List<RequestResult> sorted = results.OrderBy(r => r.Time).ToList();

        List<string> lines = new List<string>();
        lines.Add(Header);
        foreach (RequestResult r in sorted)
        {
            lines.Add(ToLine(r, algo, tag));
        }

        File.WriteAllLines(path, lines);
        return path;
    }

    // Tên ngắn của thuật toán dùng cho tên file và nhãn biểu đồ.
    public static string ShortAlgo(string algo)
    {
        if (algo == "ROUND_ROBIN")
        {
            return "RR";
        }

        if (algo == "LEAST_CONNECTIONS")
        {
            return "LC";
        }

        return algo;
    }
}
