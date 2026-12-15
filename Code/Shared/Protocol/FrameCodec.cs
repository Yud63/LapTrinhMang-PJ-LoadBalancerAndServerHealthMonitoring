using System.Buffers.Binary;

namespace Shared.Protocol;

// Khung gói: 4 byte độ dài big-endian + nội dung.
// Timeout do bên gọi đặt qua CancellationToken.
public static class FrameCodec
{
    private const int HeaderBytes = 4;

    // Trả null nếu đối phương đóng kết nối trước khi gửi byte nào.
    public static async Task<byte[]?> ReadFrameAsync(
        Stream stream,
        int maxMessageBytes = ProtocolLimits.DefaultMaxMessageBytes,
        CancellationToken cancellationToken = default)
    {
        var header = new byte[HeaderBytes];
        var read = await stream.ReadAtLeastAsync(header, HeaderBytes, false, cancellationToken);

        if (read == 0)
            return null;
        if (read < HeaderBytes)
            throw InvalidFrame("ket noi dut giua phan do dai");

        var length = BinaryPrimitives.ReadUInt32BigEndian(header);
        if (length == 0 || length > maxMessageBytes)
            throw InvalidFrame($"do dai goi khong hop le: {length}");

        var body = new byte[length];
        read = await stream.ReadAtLeastAsync(body, body.Length, false, cancellationToken);

        if (read < body.Length)
            throw InvalidFrame("ket noi dut giua phan noi dung");

        return body;
    }

    public static async Task WriteFrameAsync(
        Stream stream,
        ReadOnlyMemory<byte> body,
        int maxMessageBytes = ProtocolLimits.DefaultMaxMessageBytes,
        CancellationToken cancellationToken = default)
    {
        if (body.Length == 0 || body.Length > maxMessageBytes)
            throw InvalidFrame($"do dai goi khong hop le: {body.Length}");

        var frame = new byte[HeaderBytes + body.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame, (uint)body.Length);
        body.Span.CopyTo(frame.AsSpan(HeaderBytes));

        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    public static async Task<ProtocolMessage?> ReadMessageAsync(
        Stream stream,
        int maxMessageBytes = ProtocolLimits.DefaultMaxMessageBytes,
        CancellationToken cancellationToken = default)
    {
        var body = await ReadFrameAsync(stream, maxMessageBytes, cancellationToken);
        return body is null ? null : MessageSerializer.Deserialize(body);
    }

    public static Task WriteMessageAsync(
        Stream stream,
        ProtocolMessage message,
        int maxMessageBytes = ProtocolLimits.DefaultMaxMessageBytes,
        CancellationToken cancellationToken = default) =>
        WriteFrameAsync(stream, MessageSerializer.Serialize(message), maxMessageBytes, cancellationToken);

    private static ProtocolException InvalidFrame(string message) =>
        new(ErrorCodes.InvalidFrame, message);
}
