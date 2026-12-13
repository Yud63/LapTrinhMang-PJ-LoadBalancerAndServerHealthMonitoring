using Shared.Logging;

namespace Tests;

// Test cho Shared/Logging (TV6).
public class LoggingTests
{
    [Fact]
    public void Format_MatchesSpecExample()
    {
        // Thời điểm mẫu: 10/12/2026 22:30:15.123 múi giờ +07:00
        DateTimeOffset time = new DateTimeOffset(2026, 12, 10, 22, 30, 15, 123, TimeSpan.FromHours(7));

        string line = LogFormatter.Format(time, LogLevel.Info, "LB", "request id=c01-000123");

        Assert.Equal("2026-12-10T22:30:15.123+07:00 | INFO | LB | request id=c01-000123", line);
    }

    [Fact]
    public void BuildContent_JoinsKeyValuePairs()
    {
        string content = LogFormatter.BuildContent("request", ("id", "c01-000123"), ("op", "ECHO"), ("elapsedMs", 42));

        Assert.Equal("request id=c01-000123 op=ECHO elapsedMs=42", content);
    }

    [Fact]
    public void BuildContent_ValueWithSpace_IsQuoted()
    {
        string content = LogFormatter.BuildContent("error", ("reason", "connect timeout"));

        Assert.Equal("error reason=\"connect timeout\"", content);
    }

    [Fact]
    public void Format_MultiLineContent_BecomesOneLine()
    {
        string line = LogFormatter.Format(DateTimeOffset.Now, LogLevel.Error, "LB", "dong 1\r\ndong 2");

        Assert.DoesNotContain("\n", line);
        Assert.DoesNotContain("\r", line);
    }

    [Fact]
    public void Logger_WritesOneLineToFile()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Logger log = new Logger("TEST", folder, false);
            log.Info("hello", ("a", 1));

            string text = File.ReadAllText(Path.Combine(folder, "test.log"));

            Assert.Contains("| INFO | TEST | hello a=1", text);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
