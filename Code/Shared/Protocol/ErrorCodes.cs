namespace Shared.Protocol;

public static class ErrorCodes
{
    public const string InvalidFrame = "INVALID_FRAME";
    public const string InvalidJson = "INVALID_JSON";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string UnknownOp = "UNKNOWN_OP";
    public const string NoBackendAvailable = "NO_BACKEND_AVAILABLE";
    public const string BackendError = "BACKEND_ERROR";
    public const string Timeout = "TIMEOUT";
    public const string Internal = "INTERNAL";
}