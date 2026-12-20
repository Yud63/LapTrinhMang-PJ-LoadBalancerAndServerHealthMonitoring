namespace StressTool;

// Lệnh "chart": đọc mọi file stress-*.csv trong một thư mục rồi tạo trang HTML có bảng và biểu đồ.
//   dotnet run -- chart --in results --out results/chart.html
// Mở file chart.html bằng trình duyệt để xem, chụp ảnh làm bằng chứng cho báo cáo.
public static class ChartCommand
{
    // args[0] là chữ "chart", các tham số tiếp theo đi theo cặp "--tên giá-trị".
    // Trả về 0 nếu thành công, khác 0 nếu lỗi.
    public static int Run(string[] args)
    {
        string inFolder = "results";   // thư mục chứa các file CSV
        string outFile = "";           // file HTML kết quả (mặc định nằm trong thư mục CSV)

        try
        {
            for (int i = 1; i < args.Length; i += 2)
            {
                if (i + 1 >= args.Length)
                {
                    throw new ArgumentException("Thieu gia tri sau tham so " + args[i]);
                }

                if (args[i] == "--in")
                {
                    inFolder = args[i + 1];
                }
                else if (args[i] == "--out")
                {
                    outFile = args[i + 1];
                }
                else
                {
                    throw new ArgumentException("Tham so khong biet: " + args[i]);
                }
            }

            if (outFile.Length == 0)
            {
                outFile = Path.Combine(inFolder, "chart.html");
            }

            if (!Directory.Exists(inFolder))
            {
                Console.WriteLine("Khong thay thu muc: " + inFolder);
                return 2;
            }

            // Lấy các file CSV và xếp theo tên cho thứ tự biểu đồ ổn định
            string[] files = Directory.GetFiles(inFolder, "stress-*.csv");
            Array.Sort(files);

            List<RunData> runs = new List<RunData>();
            foreach (string file in files)
            {
                RunData run = CsvResultReader.Read(file);

                if (run.Results.Count == 0)
                {
                    Console.WriteLine("Bo qua file khong co du lieu: " + file);
                    continue;
                }

                runs.Add(run);
            }

            if (runs.Count == 0)
            {
                Console.WriteLine("Khong co file stress-*.csv hop le trong " + inFolder);
                return 2;
            }

            // Tạo thư mục chứa file HTML nếu chưa có
            string? outFolder = Path.GetDirectoryName(Path.GetFullPath(outFile));
            if (!string.IsNullOrEmpty(outFolder))
            {
                Directory.CreateDirectory(outFolder);
            }

            File.WriteAllText(outFile, ChartWriter.BuildHtml(runs));
            Console.WriteLine("Da tao " + outFile + " tu " + runs.Count + " file CSV");
            return 0;
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine("Loi tham so: " + ex.Message);
            Console.WriteLine("Cach dung: dotnet run -- chart [--in THUMUC_CSV] [--out FILE_HTML]");
            return 1;
        }
        catch (IOException ex)
        {
            Console.WriteLine("Loi doc/ghi file: " + ex.Message);
            return 2;
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.WriteLine("Khong co quyen doc/ghi file: " + ex.Message);
            return 2;
        }
    }
}
