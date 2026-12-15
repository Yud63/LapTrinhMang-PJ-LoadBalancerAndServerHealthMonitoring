using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shared.Protocol;

public abstract record ProtocolMessage
{
    [JsonPropertyOrder(-1)]
    public abstract string Type { get; }
}

public sealed record RequestMessage(string Id, string Op, JsonElement Payload) : ProtocolMessage
{
    [JsonPropertyOrder(-1)]
    public override string Type => MessageTypes.Request;
}

public sealed record ResponseMessage(string Id, string Backend, JsonElement Result, long ElapsedMs) : ProtocolMessage
{
    [JsonPropertyOrder(-1)]
    public override string Type => MessageTypes.Response;

    public string Status => "OK";
}

public sealed record ErrorMessage(string? Id, string Code, string Message) : ProtocolMessage
{
    [JsonPropertyOrder(-1)]
    public override string Type => MessageTypes.Error;
}

public sealed record PingMessage : ProtocolMessage
{
    [JsonPropertyOrder(-1)]
    public override string Type => MessageTypes.Ping;
}

public sealed record PongMessage(string Backend, int Active) : ProtocolMessage
{
    [JsonPropertyOrder(-1)]
    public override string Type => MessageTypes.Pong;
}
