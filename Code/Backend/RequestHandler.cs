using System.Diagnostics;
using System.Text.Json;
using Shared.Protocol;

namespace Backend;

// Nhận một REQUEST, trả về RESPONSE hoặc ERROR. Không đụng tới socket.
public sealed class RequestHandler
{
    private readonly string _name;
    private readonly BackendStats _stats;

    public RequestHandler(string name, BackendStats stats)
    {
        _name = name;
        _stats = stats;
    }

    public async Task<ProtocolMessage> HandleAsync(RequestMessage request, CancellationToken stop)
    {
        var watch = Stopwatch.StartNew();
        object result;

        switch (request.Op)
        {
            case Ops.Echo:
                if (!TryGetText(request.Payload, out var text))
                    return Invalid(request,
                        $"payload.text phai la chuoi toi da {ProtocolLimits.MaxEchoChars} ky tu");
                result = new { text };
                break;

            case Ops.Compute:
                if (!TryGetInt(request.Payload, "n", 1, ProtocolLimits.MaxComputeN, out var n))
                    return Invalid(request,
                        $"payload.n phai la so nguyen tu 1 den {ProtocolLimits.MaxComputeN}");
                result = new { primeCount = CountPrimes(n) };
                break;

            case Ops.Delay:
                if (!TryGetInt(request.Payload, "ms", 0, ProtocolLimits.MaxDelayMs, out var ms))
                    return Invalid(request,
                        $"payload.ms phai la so nguyen tu 0 den {ProtocolLimits.MaxDelayMs}");
                await Task.Delay(ms, stop);     // chờ mà không giữ luồng
                result = new { sleptMs = ms };
                break;

            case Ops.Info:
                result = new
                {
                    name = _name,
                    uptimeSec = _stats.UptimeSec,
                    active = _stats.Active,             // tính cả request INFO này
                    totalHandled = _stats.TotalHandled  // số request đã xử lý xong
                };
                break;

            default:
                return new ErrorMessage(request.Id, ErrorCodes.UnknownOp,
                                        $"op khong duoc ho tro: {request.Op}");
        }

        return new ResponseMessage(request.Id, _name,
            JsonSerializer.SerializeToElement(result), watch.ElapsedMilliseconds);
    }

    private static bool TryGetText(JsonElement payload, out string text)
    {
        text = "";
        if (!payload.TryGetProperty("text", out var value) || value.ValueKind != JsonValueKind.String)
            return false;

        try
        {
            text = value.GetString()!;
        }
        catch (InvalidOperationException)   // chuỗi chứa ký tự surrogate lẻ
        {
            return false;
        }

        return text.Length <= ProtocolLimits.MaxEchoChars;
    }

    private static bool TryGetInt(JsonElement payload, string name, int min, int max, out int number)
    {
        number = 0;
        return payload.TryGetProperty(name, out var value)
               && value.ValueKind == JsonValueKind.Number
               && value.TryGetInt32(out number)
               && number >= min && number <= max;
    }

    // Sàng Eratosthenes: đếm số nguyên tố <= n
    private static int CountPrimes(int n)
    {
        var composite = new bool[n + 1];
        var count = 0;

        for (var i = 2; i <= n; i++)
        {
            if (composite[i])
                continue;

            count++;
            for (var j = (long)i * i; j <= n; j += i)
                composite[j] = true;
        }

        return count;
    }

    private static ErrorMessage Invalid(RequestMessage request, string message) =>
        new(request.Id, ErrorCodes.InvalidRequest, message);
}
