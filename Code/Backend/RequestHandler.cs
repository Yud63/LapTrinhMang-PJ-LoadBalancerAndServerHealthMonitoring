using System.Diagnostics;
using System.Text.Json;
using Shared.Protocol;

namespace Backend;

// Nhận một REQUEST, trả về RESPONSE hoặc ERROR. Không đụng tới socket.
public static class RequestHandler
{
    public static ProtocolMessage Handle(RequestMessage request, string backendName)
    {
        var watch = Stopwatch.StartNew();

        return request.Op switch
        {
            Ops.Echo => Echo(request, backendName, watch),
            // Tuần 2: thêm COMPUTE, DELAY, INFO ở đây
            _ => new ErrorMessage(request.Id, ErrorCodes.UnknownOp,
                                  $"op khong duoc ho tro: {request.Op}")
        };
    }

    private static ProtocolMessage Echo(RequestMessage request, string backendName, Stopwatch watch)
    {
        if (!request.Payload.TryGetProperty("text", out var value)
            || value.ValueKind != JsonValueKind.String)
            return Invalid(request, "payload.text phai la chuoi");

        string text;
        try
        {
            text = value.GetString()!;
        }
        catch (InvalidOperationException)   // chuỗi chứa ký tự surrogate lẻ
        {
            return Invalid(request, "payload.text khong hop le");
        }

        if (text.Length > ProtocolLimits.MaxEchoChars)
            return Invalid(request, $"text toi da {ProtocolLimits.MaxEchoChars} ky tu");

        var result = JsonSerializer.SerializeToElement(new { text });
        return new ResponseMessage(request.Id, backendName, result, watch.ElapsedMilliseconds);
    }

    private static ErrorMessage Invalid(RequestMessage request, string message) =>
        new(request.Id, ErrorCodes.InvalidRequest, message);
}
