using StressTool;

namespace Tests;

// Test cho CsvResultReader và ChartWriter (TV6).
public class CsvResultReaderTests
{
    // Ghi file CSV tạm từ các dòng cho trước, trả về đường dẫn
    private static string WriteTempCsv(string[] lines)
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + ".csv");
        File.WriteAllLines(path, lines);
        return path;
    }

    [Fact]
    public void Read_ParsesRowsAlgoTagAndDuration()
    {
        string[] lines =
        {
            ResultCsvWriter.Header,
            "2026-12-20T10:00:00.000+07:00,ROUND_ROBIN,tai-thap,s01-000001,ECHO,B1,100,OK,",
            "2026-12-20T10:00:00.200+07:00,ROUND_ROBIN,tai-thap,s02-000001,ECHO,,10,ERROR,CONNECT_ERROR",
            "2026-12-20T10:00:00.500+07:00,ROUND_ROBIN,tai-thap,s01-000002,ECHO,B2,50,OK,"
        };
        string path = WriteTempCsv(lines);
        try
        {
            RunData run = CsvResultReader.Read(path);

            Assert.Equal(3, run.Results.Count);
            Assert.Equal("ROUND_ROBIN", run.Algo);
            Assert.Equal("tai-thap", run.Tag);
            Assert.Equal("RR tai-thap", run.Label);

            // Request đầu bắt đầu lúc 0 ms, request cuối kết thúc lúc 500 + 50 = 550 ms
            Assert.Equal(550, run.DurationMs);

            Assert.True(run.Results[0].Ok);
            Assert.Equal("B1", run.Results[0].Backend);
            Assert.False(run.Results[1].Ok);
            Assert.Equal("CONNECT_ERROR", run.Results[1].ErrorCode);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Read_SkipsBrokenAndEmptyLines()
    {
        string[] lines =
        {
            ResultCsvWriter.Header,
            "",
            "day-la-dong-hong",
            "2026-12-20T10:00:00.000+07:00,LEAST_CONNECTIONS,tai-cao,s01-000001,ECHO,B3,20,OK,"
        };
        string path = WriteTempCsv(lines);
        try
        {
            RunData run = CsvResultReader.Read(path);

            Assert.Single(run.Results);
            Assert.Equal("LC tai-cao", run.Label);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BuildHtml_ContainsLabelBackendNamesAndSvg()
    {
        RunData run = new RunData();
        run.Algo = "LEAST_CONNECTIONS";
        run.Tag = "tai-cao";
        run.DurationMs = 1000;
        run.Results.Add(MakeOk("B1", 10));
        run.Results.Add(MakeOk("B2", 30));

        string html = ChartWriter.BuildHtml(new List<RunData> { run });

        Assert.Contains("LC tai-cao", html);
        Assert.Contains("<svg", html);
        Assert.Contains("B1", html);
        Assert.Contains("B2", html);
    }

    private static RequestResult MakeOk(string backend, long latencyMs)
    {
        RequestResult r = new RequestResult();
        r.Ok = true;
        r.Backend = backend;
        r.LatencyMs = latencyMs;
        return r;
    }
}
