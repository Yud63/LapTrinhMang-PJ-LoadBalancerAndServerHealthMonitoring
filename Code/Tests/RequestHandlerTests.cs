using System.Text.Json;
using Backend;
using Shared.Protocol;

namespace Tests;

public class RequestHandlerTests
{
    private static RequestHandler NewHandler() => new("B1", new BackendStats());

    private static RequestMessage Request(string op, string payloadJson) =>
        new("c01-000001", op, JsonDocument.Parse(payloadJson).RootElement.Clone());

    private static async Task<ResponseMessage> Ok(string op, string payloadJson)
    {
        var reply = await NewHandler().HandleAsync(Request(op, payloadJson), CancellationToken.None);
        return Assert.IsType<ResponseMessage>(reply);
    }

    private static async Task<ErrorMessage> Fail(string op, string payloadJson)
    {
        var reply = await NewHandler().HandleAsync(Request(op, payloadJson), CancellationToken.None);
        return Assert.IsType<ErrorMessage>(reply);
    }

    [Fact]
    public async Task Echo_ReturnsSameText()
    {
        var r = await Ok("ECHO", """{"text":"xin chao"}""");
        Assert.Equal("c01-000001", r.Id);
        Assert.Equal("B1", r.Backend);
        Assert.Equal("xin chao", r.Result.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Echo_Accepts1024Chars_Rejects1025()
    {
        await Ok("ECHO", "{\"text\":\"" + new string('a', 1024) + "\"}");
        var e = await Fail("ECHO", "{\"text\":\"" + new string('a', 1025) + "\"}");
        Assert.Equal(ErrorCodes.InvalidRequest, e.Code);
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"text":5}""")]
    [InlineData("""{"text":null}""")]
    public async Task Echo_BadPayload_IsInvalidRequest(string payload)
    {
        var e = await Fail("ECHO", payload);
        Assert.Equal(ErrorCodes.InvalidRequest, e.Code);
        Assert.Equal("c01-000001", e.Id);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(10, 4)]
    [InlineData(100, 25)]
    [InlineData(100000, 9592)]
    public async Task Compute_CountsPrimes(int n, int expected)
    {
        var r = await Ok("COMPUTE", $$"""{"n":{{n}}}""");
        Assert.Equal(expected, r.Result.GetProperty("primeCount").GetInt32());
    }

    [Fact]
    public async Task Compute_MaxLimit_Works()
    {
        var r = await Ok("COMPUTE", """{"n":10000000}""");
        Assert.Equal(664579, r.Result.GetProperty("primeCount").GetInt32());
    }

    [Theory]
    [InlineData("""{"n":0}""")]
    [InlineData("""{"n":-5}""")]
    [InlineData("""{"n":10000001}""")]
    [InlineData("""{"n":2.5}""")]
    [InlineData("""{"n":"7"}""")]
    [InlineData("""{}""")]
    public async Task Compute_BadPayload_IsInvalidRequest(string payload)
    {
        var e = await Fail("COMPUTE", payload);
        Assert.Equal(ErrorCodes.InvalidRequest, e.Code);
    }

    [Fact]
    public async Task Delay_ZeroAndSmall_ReturnSleptMs()
    {
        var r = await Ok("DELAY", """{"ms":50}""");
        Assert.Equal(50, r.Result.GetProperty("sleptMs").GetInt32());
        Assert.True(r.ElapsedMs >= 40);

        r = await Ok("DELAY", """{"ms":0}""");
        Assert.Equal(0, r.Result.GetProperty("sleptMs").GetInt32());
    }

    [Theory]
    [InlineData("""{"ms":-1}""")]
    [InlineData("""{"ms":3001}""")]
    [InlineData("""{"ms":1.5}""")]
    [InlineData("""{"ms":"10"}""")]
    [InlineData("""{}""")]
    public async Task Delay_BadPayload_IsInvalidRequest(string payload)
    {
        var e = await Fail("DELAY", payload);
        Assert.Equal(ErrorCodes.InvalidRequest, e.Code);
    }

    [Fact]
    public async Task Info_ReturnsNameAndCounters()
    {
        var stats = new BackendStats();
        stats.Begin();                       // một request đang chạy (chính INFO này)
        var handler = new RequestHandler("B2", stats);

        var reply = await handler.HandleAsync(Request("INFO", "{}"), CancellationToken.None);

        var r = Assert.IsType<ResponseMessage>(reply);
        Assert.Equal("B2", r.Result.GetProperty("name").GetString());
        Assert.Equal(1, r.Result.GetProperty("active").GetInt32());
        Assert.Equal(0, r.Result.GetProperty("totalHandled").GetInt64());
        Assert.True(r.Result.GetProperty("uptimeSec").GetInt64() >= 0);
    }

    [Theory]
    [InlineData("SORT")]
    [InlineData("echo")]
    [InlineData("")]
    public async Task UnknownOp_IsUnknownOp(string op)
    {
        var e = await Fail(op, "{}");
        Assert.Equal(ErrorCodes.UnknownOp, e.Code);
    }
}
