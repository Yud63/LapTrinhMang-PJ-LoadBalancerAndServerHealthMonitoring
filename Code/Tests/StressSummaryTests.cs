using StressTool;

namespace Tests;

// Test cho StressSummary (TV6): kiểm tra các con số tổng hợp tính đúng.
public class StressSummaryTests
{
    private static RequestResult Ok(string backend, long latencyMs)
    {
        RequestResult r = new RequestResult();
        r.Ok = true;
        r.Backend = backend;
        r.LatencyMs = latencyMs;
        return r;
    }

    private static RequestResult Fail(string errorCode, long latencyMs)
    {
        RequestResult r = new RequestResult();
        r.Ok = false;
        r.ErrorCode = errorCode;
        r.LatencyMs = latencyMs;
        return r;
    }

    [Fact]
    public void Calculate_CountsOkAndFail()
    {
        List<RequestResult> results = new List<RequestResult>();
        results.Add(Ok("B1", 10));
        results.Add(Ok("B2", 20));
        results.Add(Fail("TIMEOUT", 15000));

        StressSummary summary = StressSummary.Calculate(results, 1000);

        Assert.Equal(3, summary.Total);
        Assert.Equal(2, summary.OkCount);
        Assert.Equal(1, summary.FailCount);
    }

    [Fact]
    public void Calculate_AverageAndMaxIgnoreFailedRequests()
    {
        List<RequestResult> results = new List<RequestResult>();
        results.Add(Ok("B1", 10));
        results.Add(Ok("B2", 30));
        results.Add(Fail("TIMEOUT", 15000));   // request lỗi không được tính vào trung bình

        StressSummary summary = StressSummary.Calculate(results, 1000);

        Assert.Equal(20.0, summary.AvgMs, 3);
        Assert.Equal(30, summary.MaxMs);
    }

    [Fact]
    public void Calculate_RequestsPerSecond_IsTotalDividedBySeconds()
    {
        List<RequestResult> results = new List<RequestResult>();
        for (int i = 0; i < 10; i++)
        {
            results.Add(Ok("B1", 5));
        }

        StressSummary summary = StressSummary.Calculate(results, 2000);   // 10 request trong 2 giây

        Assert.Equal(5.0, summary.RequestsPerSecond, 3);
    }

    [Fact]
    public void Calculate_NoSuccess_DoesNotThrowAndGivesZeros()
    {
        List<RequestResult> results = new List<RequestResult>();
        results.Add(Fail("CONNECT_ERROR", 3));

        StressSummary summary = StressSummary.Calculate(results, 100);

        Assert.Equal(0, summary.OkCount);
        Assert.Equal(0.0, summary.AvgMs);
        Assert.Equal(0, summary.P95Ms);
    }

    [Fact]
    public void Calculate_CountsRequestsPerBackend()
    {
        List<RequestResult> results = new List<RequestResult>();
        results.Add(Ok("B1", 1));
        results.Add(Ok("B2", 1));
        results.Add(Ok("B1", 1));

        StressSummary summary = StressSummary.Calculate(results, 100);

        Assert.Equal(2, summary.BackendCounts["B1"]);
        Assert.Equal(1, summary.BackendCounts["B2"]);
        Assert.Equal("B1:2;B2:1", summary.BackendText());
    }

    [Fact]
    public void Percentile_P95OfOneToHundred_Is95()
    {
        List<long> values = new List<long>();
        for (int i = 1; i <= 100; i++)
        {
            values.Add(i);
        }

        Assert.Equal(95, StressSummary.Percentile(values, 95));
    }

    [Fact]
    public void Percentile_FourValues_P95IsTheLargest()
    {
        List<long> values = new List<long> { 10, 20, 30, 40 };

        Assert.Equal(40, StressSummary.Percentile(values, 95));
    }
}
