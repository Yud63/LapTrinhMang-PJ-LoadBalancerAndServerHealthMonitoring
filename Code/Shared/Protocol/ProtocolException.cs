namespace Shared.Protocol;

public sealed class ProtocolException : Exception
{
    public ProtocolException(string code, string message, string? id = null) : base(message)
    {
        Code = code;
        Id = id;
    }

    // Một trong các hằng số của ErrorCodes
    public string Code { get; }

    // null nếu chưa đọc được id
    public string? Id { get; }

    public ErrorMessage ToErrorMessage() => new(Id, Code, Message);
}
