using System.Buffers.Binary;

namespace LoadBalancer.Core.Forwarding;

// TẠM THỜI: thay bằng FrameCodec trong Shared khi Leader đẩy lên main.
// Một gói = 4 byte độ dài (big-endian) + nội dung JSON UTF-8.
internal static class TempFrame
{
    public static async Task<byte[]> ReadAsync(Stream stream, int maxBytes, CancellationToken token)
    {
        var header = new byte[4];
        // ReadExactlyAsync tự lặp cho đến khi đủ byte; đứt giữa chừng thì ném EndOfStreamException.
        await stream.ReadExactlyAsync(header, token);

        uint length = BinaryPrimitives.ReadUInt32BigEndian(header);
        if (length == 0 || length > maxBytes)
            throw new InvalidDataException($"Do dai goi khong hop le: {length}");

        var body = new byte[length];
        await stream.ReadExactlyAsync(body, token);
        return body;
    }

    public static async Task WriteAsync(Stream stream, byte[] body, CancellationToken token)
    {
        var frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame, (uint)body.Length);
        body.CopyTo(frame, 4);
        await stream.WriteAsync(frame, token);
    }
}
