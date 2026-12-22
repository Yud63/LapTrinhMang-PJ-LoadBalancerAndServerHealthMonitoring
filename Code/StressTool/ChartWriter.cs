using System.Globalization;
using System.Net;
using System.Text;

namespace StressTool;

// Tạo trang HTML gồm một bảng số liệu và các biểu đồ cột (vẽ bằng SVG).
// Không cần thư viện ngoài: SVG chỉ là chữ, trình duyệt tự vẽ thành hình.
// Mỗi cột là một hình chữ nhật <rect>, chiều cao tỉ lệ với giá trị.
public static class ChartWriter
{
    public static string BuildHtml(List<RunData> runs)
    {
        // Tính số liệu tổng hợp cho từng lần chạy
        List<string> labels = new List<string>();
        List<StressSummary> summaries = new List<StressSummary>();
        foreach (RunData run in runs)
        {
            labels.Add(run.Label);
            summaries.Add(StressSummary.Calculate(run.Results, run.DurationMs));
        }

        // Gom các giá trị để vẽ biểu đồ so sánh giữa các lần chạy
        List<double> avgValues = new List<double>();
        List<double> p95Values = new List<double>();
        List<double> rpsValues = new List<double>();
        foreach (StressSummary s in summaries)
        {
            avgValues.Add(s.AvgMs);
            p95Values.Add(s.P95Ms);
            rpsValues.Add(s.RequestsPerSecond);
        }

        StringBuilder html = new StringBuilder();
        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html lang=\"vi\"><head><meta charset=\"utf-8\"><title>Kết quả stress test</title>");
        html.AppendLine("<style>");
        html.AppendLine("body { font-family: Arial, sans-serif; margin: 20px; }");
        html.AppendLine("table { border-collapse: collapse; margin-bottom: 20px; }");
        html.AppendLine("th, td { border: 1px solid #999; padding: 6px 12px; text-align: right; }");
        html.AppendLine("th:first-child, td:first-child { text-align: left; }");
        html.AppendLine("svg { background: #fafafa; border: 1px solid #ddd; margin: 8px 8px 8px 0; }");
        html.AppendLine("</style></head><body>");
        html.AppendLine("<h1>Kết quả stress test</h1>");

        html.AppendLine(BuildTable(labels, summaries));

        html.AppendLine("<h2>So sánh các lần chạy</h2>");
        html.AppendLine(BarChart("Thời gian phản hồi trung bình (ms)", labels, avgValues));
        html.AppendLine(BarChart("p95 (ms)", labels, p95Values));
        html.AppendLine(BarChart("Số request mỗi giây", labels, rpsValues));

        html.AppendLine("<h2>Phân bố request theo backend</h2>");
        for (int i = 0; i < runs.Count; i++)
        {
            List<string> names = new List<string>();
            List<double> counts = new List<double>();

            foreach (string name in summaries[i].BackendCounts.Keys.OrderBy(k => k))
            {
                names.Add(name);
                counts.Add(summaries[i].BackendCounts[name]);
            }

            html.AppendLine(BarChart("Phân bố backend - " + labels[i], names, counts));
        }

        html.AppendLine("</body></html>");
        return html.ToString();
    }

    // Bảng số liệu: mỗi lần chạy một dòng.
    private static string BuildTable(List<string> labels, List<StressSummary> summaries)
    {
        StringBuilder table = new StringBuilder();
        table.AppendLine("<table>");
        table.AppendLine("<tr><th>Lần chạy</th><th>Tổng</th><th>Thành công</th><th>Lỗi</th>"
                         + "<th>Trung bình (ms)</th><th>p95 (ms)</th><th>Lớn nhất (ms)</th><th>Request/giây</th></tr>");

        for (int i = 0; i < summaries.Count; i++)
        {
            StressSummary s = summaries[i];
            table.AppendLine("<tr><td>" + WebUtility.HtmlEncode(labels[i]) + "</td>"
                             + "<td>" + s.Total + "</td>"
                             + "<td>" + s.OkCount + "</td>"
                             + "<td>" + s.FailCount + "</td>"
                             + "<td>" + Num(s.AvgMs) + "</td>"
                             + "<td>" + s.P95Ms + "</td>"
                             + "<td>" + s.MaxMs + "</td>"
                             + "<td>" + Num(s.RequestsPerSecond) + "</td></tr>");
        }

        table.AppendLine("</table>");
        return table.ToString();
    }

    // Vẽ một biểu đồ cột: mỗi nhãn (labels[i]) có một cột cao theo values[i].
    private static string BarChart(string title, List<string> labels, List<double> values)
    {
        int barWidth = 60;        // bề rộng một cột
        int gap = 30;             // khoảng cách giữa các cột
        int left = 40;            // lề trái
        int top = 40;             // chừa chỗ cho tiêu đề phía trên
        int chartHeight = 180;    // chiều cao tối đa của cột

        int width = left * 2 + labels.Count * (barWidth + gap);
        if (width < 320)
        {
            width = 320;          // đủ chỗ cho tiêu đề
        }
        int height = top + chartHeight + 50;

        // Tìm giá trị lớn nhất để quy đổi ra chiều cao: cột lớn nhất cao đúng chartHeight
        double max = 0;
        foreach (double v in values)
        {
            if (v > max)
            {
                max = v;
            }
        }
        if (max <= 0)
        {
            max = 1;              // tránh chia cho 0 khi mọi giá trị bằng 0
        }

        StringBuilder svg = new StringBuilder();
        svg.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"" + width + "\" height=\"" + height + "\">");
        svg.AppendLine("<text x=\"10\" y=\"24\" font-size=\"15\" font-weight=\"bold\">" + WebUtility.HtmlEncode(title) + "</text>");

        for (int i = 0; i < labels.Count; i++)
        {
            double barHeight = values[i] / max * chartHeight;
            double x = left + i * (barWidth + gap);
            double y = top + chartHeight - barHeight;      // trục y của SVG đi từ trên xuống dưới
            double centerX = x + barWidth / 2.0;

            svg.AppendLine("<rect x=\"" + Num(x) + "\" y=\"" + Num(y) + "\" width=\"" + barWidth
                           + "\" height=\"" + Num(barHeight) + "\" fill=\"#4a90d9\" />");
            svg.AppendLine("<text x=\"" + Num(centerX) + "\" y=\"" + Num(y - 5)
                           + "\" font-size=\"12\" text-anchor=\"middle\">" + Num(values[i]) + "</text>");
            svg.AppendLine("<text x=\"" + Num(centerX) + "\" y=\"" + (top + chartHeight + 20)
                           + "\" font-size=\"11\" text-anchor=\"middle\">" + WebUtility.HtmlEncode(labels[i]) + "</text>");
        }

        svg.AppendLine("</svg>");
        return svg.ToString();
    }

    // Đổi số sang chữ theo kiểu "12.5" (dấu chấm). Bắt buộc dùng InvariantCulture:
    // máy Việt Nam mặc định dùng dấu phẩy "12,5" sẽ làm SVG vẽ sai.
    private static string Num(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
