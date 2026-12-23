using System.Text.Json;
using LoadBalancer.Core.Forwarding;
using Shared.Protocol;

namespace Tests;

public class RequestValidatorTests
{
    private static string? Check(string op, string payloadJson)
    {
        var request = new RequestMessage("c01-000001", op, JsonDocument.Parse(payloadJson).RootElement.Clone());
        return RequestValidator.Validate(request)?.Code;
    }

    [Fact]
    public void Echo_accepts_text_up_to_the_limit()
    {
        Assert.Equal("none", Check("ECHO", """{"text":"xin chao"}""") ?? "none");
        Assert.Equal("none", Check("ECHO", $$"""{"text":"{{new string('a', 1024)}}"}""") ?? "none");
        Assert.Equal("INVALID_REQUEST", Check("ECHO", $$"""{"text":"{{new string('a', 1025)}}"}"""));
        Assert.Equal("INVALID_REQUEST", Check("ECHO", """{"text":5}"""));
        Assert.Equal("INVALID_REQUEST", Check("ECHO", "{}"));
    }

    [Fact]
    public void Compute_checks_the_range_of_n()
    {
        Assert.Equal("none", Check("COMPUTE", """{"n":1}""") ?? "none");
        Assert.Equal("none", Check("COMPUTE", """{"n":10000000}""") ?? "none");
        Assert.Equal("INVALID_REQUEST", Check("COMPUTE", """{"n":0}"""));
        Assert.Equal("INVALID_REQUEST", Check("COMPUTE", """{"n":10000001}"""));
        Assert.Equal("INVALID_REQUEST", Check("COMPUTE", """{"n":1.5}"""));
        Assert.Equal("INVALID_REQUEST", Check("COMPUTE", """{"n":"abc"}"""));
    }

    [Fact]
    public void Delay_checks_the_range_of_ms()
    {
        Assert.Equal("none", Check("DELAY", """{"ms":0}""") ?? "none");
        Assert.Equal("none", Check("DELAY", """{"ms":3000}""") ?? "none");
        Assert.Equal("INVALID_REQUEST", Check("DELAY", """{"ms":3001}"""));
        Assert.Equal("INVALID_REQUEST", Check("DELAY", """{"ms":-1}"""));
    }

    [Fact]
    public void Info_and_unknown_op()
    {
        Assert.Equal("none", Check("INFO", "{}") ?? "none");
        Assert.Equal("UNKNOWN_OP", Check("SORT", "{}"));
    }
}
