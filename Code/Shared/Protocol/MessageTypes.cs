namespace Shared.Protocol;

public static class MessageTypes
{
    public const string Request = "REQUEST";
    public const string Response = "RESPONSE";
    public const string Error = "ERROR";
    public const string Ping = "PING";
    public const string Pong = "PONG";
}

public static class Ops
{
    public const string Echo = "ECHO";
    public const string Compute = "COMPUTE";
    public const string Delay = "DELAY";
    public const string Info = "INFO";
}

public static class ProtocolLimits
{
    public const int DefaultMaxMessageBytes = 65536;
    public const int MaxEchoChars = 1024;
    public const int MaxComputeN = 10_000_000;
    public const int MaxDelayMs = 3000;
}