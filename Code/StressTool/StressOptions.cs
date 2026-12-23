using Shared.Protocol;

namespace StressTool;

// Các lựa chọn của MỘT lần chạy stress test, nhập từ dòng lệnh. Ví dụ:
//   dotnet run -- --algo RR --op DELAY --value 100 --clients 10 --requests 20 --tag tai-thap
//
// Lưu ý: StressTool KHÔNG đổi thuật toán của Load Balancer (việc đó làm trên GUI quản trị
// hoặc trong lb.local.json). "--algo" chỉ là nhãn ghi vào kết quả để sau này so sánh hai thuật toán.
public class StressOptions
{
    public string Algo = "ROUND_ROBIN";          // nhãn: ROUND_ROBIN hoặc LEAST_CONNECTIONS (gõ RR / LC cũng được)
    public string Op = Ops.Echo;                 // loại request: ECHO, COMPUTE hoặc DELAY
    public int OpValue = 100;                    // COMPUTE: số n | DELAY: số ms | ECHO: không dùng
    public int Clients = 10;                     // số client chạy cùng lúc
    public int RequestsPerClient = 10;           // mỗi client gửi bao nhiêu request
    public string Tag = "run";                   // tên kịch bản: tai-thap, tai-cao, tat-backend...
    public string OutFolder = "results";         // thư mục chứa file CSV kết quả

    // Đọc mảng args. Mỗi tham số đi theo cặp: "--tên giá-trị".
    public static StressOptions Parse(string[] args)
    {
        StressOptions options = new StressOptions();

        for (int i = 0; i < args.Length; i += 2)
        {
            string key = args[i];

            if (i + 1 >= args.Length)
            {
                throw new ArgumentException("Thieu gia tri sau tham so " + key);
            }

            string value = args[i + 1];

            switch (key)
            {
                case "--algo":
                    options.Algo = NormalizeAlgo(value);
                    break;
                case "--op":
                    options.Op = value.ToUpperInvariant();
                    break;
                case "--value":
                    options.OpValue = ParseInt(key, value);
                    break;
                case "--clients":
                    options.Clients = ParseInt(key, value);
                    break;
                case "--requests":
                    options.RequestsPerClient = ParseInt(key, value);
                    break;
                case "--tag":
                    options.Tag = value;
                    break;
                case "--out":
                    options.OutFolder = value;
                    break;
                default:
                    throw new ArgumentException("Tham so khong biet: " + key);
            }
        }

        options.Validate();
        return options;
    }

    // Kiểm tra các giới hạn. Giới hạn của op lấy từ ProtocolLimits (đúng theo 04.md mục 4).
    public void Validate()
    {
        if (Algo != "ROUND_ROBIN" && Algo != "LEAST_CONNECTIONS")
        {
            throw new ArgumentException("--algo chi nhan ROUND_ROBIN (RR) hoac LEAST_CONNECTIONS (LC)");
        }

        if (Op != Ops.Echo && Op != Ops.Compute && Op != Ops.Delay)
        {
            throw new ArgumentException("--op chi nhan ECHO, COMPUTE hoac DELAY");
        }

        if (Op == Ops.Compute && (OpValue < 1 || OpValue > ProtocolLimits.MaxComputeN))
        {
            throw new ArgumentException("COMPUTE: --value (n) phai tu 1 den " + ProtocolLimits.MaxComputeN);
        }

        if (Op == Ops.Delay && (OpValue < 0 || OpValue > ProtocolLimits.MaxDelayMs))
        {
            throw new ArgumentException("DELAY: --value (ms) phai tu 0 den " + ProtocolLimits.MaxDelayMs);
        }

        if (Clients < 1 || Clients > 500)
        {
            throw new ArgumentException("--clients phai tu 1 den 500");
        }

        if (RequestsPerClient < 1 || RequestsPerClient > 100000)
        {
            throw new ArgumentException("--requests phai tu 1 den 100000");
        }

        CheckTag(Tag);

        if (string.IsNullOrWhiteSpace(OutFolder))
        {
            throw new ArgumentException("--out khong duoc de trong");
        }
    }

    // Tag được đưa vào tên file và file CSV (cột phân tách bằng dấu phẩy),
    // nên chỉ cho phép chữ, số, dấu gạch ngang và gạch dưới.
    private static void CheckTag(string tag)
    {
        if (tag.Length == 0)
        {
            throw new ArgumentException("--tag khong duoc de trong");
        }

        foreach (char c in tag)
        {
            bool ok = char.IsLetterOrDigit(c) || c == '-' || c == '_';
            if (!ok)
            {
                throw new ArgumentException("--tag chi gom chu, so, dau - va _ (dang nhap: " + tag + ")");
            }
        }
    }

    // Cho phép gõ tắt RR / LC.
    private static string NormalizeAlgo(string value)
    {
        string upper = value.ToUpperInvariant();

        if (upper == "RR")
        {
            return "ROUND_ROBIN";
        }

        if (upper == "LC")
        {
            return "LEAST_CONNECTIONS";
        }

        return upper;
    }

    // Đổi chữ sang số nguyên, sai thì báo lỗi dễ hiểu.
    private static int ParseInt(string key, string value)
    {
        int number;

        if (!int.TryParse(value, out number))
        {
            throw new ArgumentException(key + " phai la so nguyen (dang nhap: " + value + ")");
        }

        return number;
    }
}
