using System.Text.Json;
using Shared.Protocol;

namespace LoadBalancer.Core.Forwarding;

// Kiểm tra REQUEST theo đặc tả mục 4 trước khi chuyển tiếp.
// Hợp lệ thì trả null, không hợp lệ thì trả ErrorMessage (UNKNOWN_OP hoặc INVALID_REQUEST).
public static class RequestValidator
{
    public static ErrorMessage? Validate(RequestMessage request)
    {
        return request.Op switch
        {
            Ops.Echo => CheckEcho(request),
            Ops.Compute => CheckNumber(request, "n", 1, ProtocolLimits.MaxComputeN),
            Ops.Delay => CheckNumber(request, "ms", 0, ProtocolLimits.MaxDelayMs),
            Ops.Info => null,
            _ => new ErrorMessage(request.Id, ErrorCodes.UnknownOp, $"op khong duoc ho tro: {request.Op}")
        };
    }

    private static ErrorMessage? CheckEcho(RequestMessage request)
    {
        if (!request.Payload.TryGetProperty("text", out var value) || value.ValueKind != JsonValueKind.String)
            return Invalid(request, "payload.text phai la chuoi");

        try
        {
            if (value.GetString()!.Length > ProtocolLimits.MaxEchoChars)
                return Invalid(request, $"text toi da {ProtocolLimits.MaxEchoChars} ky tu");
        }
        catch (InvalidOperationException)   // chuỗi chứa ký tự surrogate lẻ
        {
            return Invalid(request, "payload.text khong hop le");
        }

        return null;
    }

    private static ErrorMessage? CheckNumber(RequestMessage request, string field, int min, int max)
    {
        if (!request.Payload.TryGetProperty(field, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var number))
            return Invalid(request, $"payload.{field} phai la so nguyen");

        if (number < min || number > max)
            return Invalid(request, $"payload.{field} phai trong khoang {min} den {max}");

        return null;
    }

    private static ErrorMessage Invalid(RequestMessage request, string message) =>
        new(request.Id, ErrorCodes.InvalidRequest, message);
}
