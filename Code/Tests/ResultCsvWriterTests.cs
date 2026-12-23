using StressTool;

namespace Tests;

// Test cho ResultCsvWriter (TV6): kiểm tra dòng CSV và file CSV được ghi ra.
public class ResultCsvWriterTests
{
    // Tạo nhanh một kết quả để test
    private static RequestResult MakeResult(string id, DateTimeOffset time, bool ok, string backend, long latencyMs, string errorCode)
    {
        RequestResult r = new RequestResult();
        r.Id = id;
        r.Time = time;
        r.Op = "ECHO";
        r.Ok = ok;
        r.Backend = backend;
        r.LatencyMs = latencyMs;
        r.ErrorCode = errorCode;
        return r;
    }

    [Fact]
    public void ToLine_OkRequest_HasAllColumnsInOrder()
    {
        DateTimeOffset time = new DateTimeOffset(2026, 12, 20, 10, 30, 15, 123, TimeSpan.FromHours(7));
        RequestResult r = MakeResult("s01-000001", time, true, "B2", 42, "");

        string line = ResultCsvWriter.ToLine(r, "ROUND_ROBIN", "tai-thap");

        Assert.Equal("2026-12-20T10:30:15.123+07:00,ROUND_ROBIN,tai-thap,s01-000001,ECHO,B2,42,OK,", line);
    }

    [Fact]
    public void ToLine_FailedRequest_HasErrorStatusAndCode()
    {
        DateTimeOffset time = new DateTimeOffset(2026, 12, 20, 10, 30, 15, 123, TimeSpan.FromHours(7));
        RequestResult r = MakeResult("s02-000007", time, false, "", 15000, "TIMEOUT");

        string line = ResultCsvWriter.ToLine(r, "LEAST_CONNECTIONS", "tat-backend");

        Assert.Equal("2026-12-20T10:30:15.123+07:00,LEAST_CONNECTIONS,tat-backend,s02-000007,ECHO,,15000,ERROR,TIMEOUT", line);
    }

    [Fact]
    public void ShortAlgo_ShortensKnownNames()
    {
        Assert.Equal("RR", ResultCsvWriter.ShortAlgo("ROUND_ROBIN"));
        Assert.Equal("LC", ResultCsvWriter.ShortAlgo("LEAST_CONNECTIONS"));
    }

    [Fact]
    public void Write_CreatesFileWithHeaderAndRowsSortedByTime()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            DateTimeOffset early = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.FromHours(7));
            DateTimeOffset late = early.AddSeconds(5);

            // Cố ý đưa request muộn vào danh sách trước để kiểm tra việc sắp xếp theo thời gian
            List<RequestResult> results = new List<RequestResult>();
            results.Add(MakeResult("s01-000002", late, true, "B1", 10, ""));
            results.Add(MakeResult("s01-000001", early, true, "B2", 20, ""));

            string path = ResultCsvWriter.Write(folder, "ROUND_ROBIN", "kiem-tra", "ECHO", results);

            string[] lines = File.ReadAllLines(path);
            Assert.Equal(3, lines.Length);
            Assert.Equal(ResultCsvWriter.Header, lines[0]);
            Assert.Contains("s01-000001", lines[1]);
            Assert.Contains("s01-000002", lines[2]);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
