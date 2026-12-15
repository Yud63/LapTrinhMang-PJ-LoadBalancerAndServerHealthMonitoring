using System.Text;
using System.Text.Json;

namespace Shared.Protocol;

public static class MessageSerializer
{
    private const int MaxIdChars = 64;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static byte[] Serialize(ProtocolMessage message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, message.GetType(), Options);

    public static ProtocolMessage Deserialize(byte[] body)
    {
        using var document = ParseJson(body);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
            throw Invalid("message phai la object", null);

        var id = TryReadId(root);

        try
        {
            return ReadString(root, "type", id) switch
            {
                MessageTypes.Request => new RequestMessage(
                    RequireId(id),
                    ReadString(root, "op", id),
                    ReadObject(root, "payload", id)),
                MessageTypes.Response => ReadResponse(root, id),
                MessageTypes.Error => new ErrorMessage(
                    ReadNullableId(root, id),
                    ReadString(root, "code", id),
                    ReadString(root, "message", id)),
                MessageTypes.Ping => new PingMessage(),
                MessageTypes.Pong => new PongMessage(
                    ReadString(root, "backend", id),
                    (int)ReadNumber(root, "active", int.MaxValue, id)),
                var type => throw Invalid($"type khong duoc ho tro: {type}", id)
            };
        }
        catch (InvalidOperationException)
        {
            // Chuỗi chứa ký tự thay thế (surrogate) lẻ
            throw Invalid("chuoi khong hop le", id);
        }
    }

    private static JsonDocument ParseJson(byte[] body)
    {
        try
        {
            return JsonDocument.Parse(StrictUtf8.GetString(body));
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException)
        {
            throw new ProtocolException(ErrorCodes.InvalidJson, "noi dung khong phai JSON UTF-8 hop le");
        }
    }

    private static ResponseMessage ReadResponse(JsonElement root, string? id)
    {
        var requestId = RequireId(id);

        if (ReadString(root, "status", id) != "OK")
            throw Invalid("status phai la OK", id);

        return new ResponseMessage(
            requestId,
            ReadString(root, "backend", id),
            ReadObject(root, "result", id),
            ReadNumber(root, "elapsedMs", long.MaxValue, id));
    }

    private static string? TryReadId(JsonElement root)
    {
        if (!root.TryGetProperty("id", out var value) || value.ValueKind != JsonValueKind.String)
            return null;

        try
        {
            var id = value.GetString()!;
            return id.Length is >= 1 and <= MaxIdChars ? id : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string RequireId(string? id) =>
        id ?? throw Invalid("id phai la chuoi 1 den 64 ky tu", null);

    private static string? ReadNullableId(JsonElement root, string? id)
    {
        if (root.TryGetProperty("id", out var value) && value.ValueKind == JsonValueKind.Null)
            return null;

        return RequireId(id);
    }

    private static string ReadString(JsonElement root, string name, string? id)
    {
        if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            return value.GetString()!;

        throw Invalid($"thieu hoac sai kieu truong {name}", id);
    }

    private static JsonElement ReadObject(JsonElement root, string name, string? id)
    {
        if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object)
            return value.Clone();

        throw Invalid($"thieu hoac sai kieu truong {name}", id);
    }

    private static long ReadNumber(JsonElement root, string name, long max, string? id)
    {
        if (root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var number)
            && number >= 0 && number <= max)
            return number;

        throw Invalid($"thieu hoac sai kieu truong {name}", id);
    }

    private static ProtocolException Invalid(string message, string? id) =>
        new(ErrorCodes.InvalidRequest, message, id);
}
