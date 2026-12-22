using System.Diagnostics;
using Shared.Config;
using Shared.Logging;

namespace StressTool;

internal static class Program
{
    // Trả về 0 = thành công, khác 0 = có lỗi (để script/CI biết kết quả)
    private static int Main(string[] args)
    {
        if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h"))
        {
            PrintUsage();
            return 0;
        }

        // Lệnh vẽ biểu đồ: dotnet run -- chart --in results --out results/chart.html
        if (args.Length > 0 && args[0] == "chart")
        {
            return ChartCommand.Run(args);
        }

        Logger? log = null;

        try
        {
            // 1. Đọc tham số dòng lệnh và file cấu hình (đều được kiểm tra trước khi dùng)
            StressOptions options = StressOptions.Parse(args);
            StressConfig config = ConfigLoader.Load<StressConfig>("client");
            config.Validate();

            // 2. Tạo logger dùng chung (ghi màn hình + file logs/stress.log)
            log = new Logger("STRESS", config.LogDir);
            log.Info("start", ("algo", options.Algo), ("op", options.Op), ("value", options.OpValue),
                     ("clients", options.Clients), ("requestsPerClient", options.RequestsPerClient),
                     ("tag", options.Tag), ("target", config.LbHost + ":" + config.LbPort));

            // 3. Chạy stress test và đo tổng thời gian
            StressRunner runner = new StressRunner(config, options, log);
            Stopwatch total = Stopwatch.StartNew();
            List<RequestResult> results = runner.Run();
            total.Stop();

            // 4. Tổng hợp số liệu: số request, thành công/lỗi, trung bình, p95, request mỗi giây
            StressSummary summary = StressSummary.Calculate(results, total.ElapsedMilliseconds);

            // 5. Ghi từng request ra file CSV (dùng để vẽ biểu đồ và làm bằng chứng test)
            string csvPath = ResultCsvWriter.Write(options.OutFolder, options.Algo, options.Tag, options.Op, results);

            log.Info("summary", ("total", summary.Total), ("ok", summary.OkCount), ("fail", summary.FailCount),
                     ("avgMs", Math.Round(summary.AvgMs, 1)), ("p95Ms", summary.P95Ms), ("maxMs", summary.MaxMs),
                     ("rps", Math.Round(summary.RequestsPerSecond, 1)), ("backends", summary.BackendText()));
            log.Info("finish", ("totalMs", total.ElapsedMilliseconds), ("csv", csvPath));
            return 0;
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine("Loi tham so: " + ex.Message);
            PrintUsage();
            return 1;
        }
        catch (ConfigException ex)
        {
            Console.WriteLine("Loi cau hinh: " + ex.Message);
            return 2;
        }
        catch (Exception ex)
        {
            // Lỗi không lường trước: vẫn ghi log rõ ràng thay vì sập im lặng
            if (log != null)
            {
                log.Error("crash", ("reason", ex.Message));
            }
            else
            {
                Console.WriteLine("Loi khong mong doi: " + ex.Message);
            }
            return 3;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Cach dung: dotnet run -- [--algo RR|LC] [--op ECHO|COMPUTE|DELAY] [--value N]");
        Console.WriteLine("                         [--clients N] [--requests N] [--tag TEN] [--out THUMUC]");
        Console.WriteLine("  --algo      nhan thuat toan ghi vao ket qua: ROUND_ROBIN (RR) hoac LEAST_CONNECTIONS (LC)");
        Console.WriteLine("  --op        loai request (mac dinh ECHO)");
        Console.WriteLine("  --value     COMPUTE: so n | DELAY: so ms (mac dinh 100)");
        Console.WriteLine("  --clients   so client chay cung luc (mac dinh 10)");
        Console.WriteLine("  --requests  so request moi client gui (mac dinh 10)");
        Console.WriteLine("  --tag       ten kich ban, vi du tai-thap (mac dinh run)");
        Console.WriteLine("  --out       thu muc ghi file CSV (mac dinh results)");
        Console.WriteLine("Ve bieu do tu cac file CSV: dotnet run -- chart [--in THUMUC_CSV] [--out FILE_HTML]");
    }
}
