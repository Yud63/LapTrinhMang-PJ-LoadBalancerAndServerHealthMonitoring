using System.Text;
using System.Text.Json;
using Shared.Protocol;

namespace Tests;

public class ProtocolTests
{
    // Mỗi lần đọc chỉ trả 1 byte, giống TCP chia nhỏ dữ liệu
    private sealed class OneByteStream(byte[] data) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer.Length > 1 ? buffer[..1] : buffer, cancellationToken);
    }

    [Fact]
    public async Task WriteMessage_UsesBigEndianLength()
    {
        var stream = new MemoryStream();

        await FrameCodec.WriteMessageAsync(stream, new PingMessage());

        var bytes = stream.ToArray();
        Assert.Equal(new byte[] { 0, 0, 0, 15 }, bytes[..4]);
        Assert.Equal("{\"type\":\"PING\"}", Encoding.UTF8.GetString(bytes[4..]));
    }

    [Fact]
    public async Task ReadMessage_HandlesPartialReads()
    {
        var output = new MemoryStream();
        var payload = JsonSerializer.SerializeToElement(new { text = "xin chào" });
        await FrameCodec.WriteMessageAsync(output, new RequestMessage("c01-000001", Ops.Echo, payload));

        var message = await FrameCodec.ReadMessageAsync(new OneByteStream(output.ToArray()));

        var request = Assert.IsType<RequestMessage>(message);
        Assert.Equal("c01-000001", request.Id);
        Assert.Equal("xin chào", request.Payload.GetProperty("text").GetString());
    }

    [Fact]
    public async Task ReadFrame_ReturnsNullWhenClosedBeforeAnyByte()
    {
        Assert.Null(await FrameCodec.ReadFrameAsync(new MemoryStream()));
    }

    [Theory]
    [InlineData(new byte[] { 0, 0, 0, 0 })]             // độ dài 0
    [InlineData(new byte[] { 0, 1, 0, 1 })]             // 65537
    [InlineData(new byte[] { 255, 255, 255, 255 })]     // không được hiểu là số âm
    [InlineData(new byte[] { 0, 0 })]                   // đứt giữa phần độ dài
    [InlineData(new byte[] { 0, 0, 0, 5, 1, 2 })]       // đứt giữa phần nội dung
    public async Task ReadFrame_RejectsBadFrame(byte[] data)
    {
        var error = await Assert.ThrowsAsync<ProtocolException>(
            () => FrameCodec.ReadFrameAsync(new MemoryStream(data)));

        Assert.Equal(ErrorCodes.InvalidFrame, error.Code);
    }

    [Theory]
    [InlineData("abc", ErrorCodes.InvalidJson)]
    [InlineData("[1]", ErrorCodes.InvalidRequest)]
    [InlineData("{\"type\":\"HELLO\"}", ErrorCodes.InvalidRequest)]
    [InlineData("{\"type\":\"REQUEST\",\"op\":\"INFO\",\"payload\":{}}", ErrorCodes.InvalidRequest)]
    [InlineData("{\"type\":\"REQUEST\",\"id\":\"c01\",\"op\":\"INFO\",\"payload\":1}", ErrorCodes.InvalidRequest)]
    [InlineData("{\"type\":\"PONG\",\"backend\":\"B1\",\"active\":\"4\"}", ErrorCodes.InvalidRequest)]
    public void Deserialize_RejectsBadMessage(string json, string code)
    {
        var error = Assert.Throws<ProtocolException>(
            () => MessageSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));

        Assert.Equal(code, error.Code);
    }

    [Fact]
    public void Deserialize_RejectsInvalidUtf8()
    {
        var error = Assert.Throws<ProtocolException>(
            () => MessageSerializer.Deserialize([(byte)'"', 0xFF, (byte)'"']));

        Assert.Equal(ErrorCodes.InvalidJson, error.Code);
    }

    [Fact]
    public void Deserialize_KeepsIdForErrorReply()
    {
        var body = Encoding.UTF8.GetBytes("{\"type\":\"REQUEST\",\"id\":\"c01-000009\"}");

        var error = Assert.Throws<ProtocolException>(() => MessageSerializer.Deserialize(body));

        Assert.Equal("c01-000009", error.Id);
    }

    [Fact]
    public void Serialize_RoundTripsOtherMessages()
    {
        var result = JsonSerializer.SerializeToElement(new { primeCount = 9592 });
        ProtocolMessage[] messages =
        [
            new ResponseMessage("c01-000001", "B2", result, 42),
            new ErrorMessage(null, ErrorCodes.InvalidJson, "loi"),
            new PongMessage("B1", 4)
        ];

        foreach (var message in messages)
        {
            var bytes = MessageSerializer.Serialize(message);
            var parsed = MessageSerializer.Deserialize(bytes);

            Assert.Equal(bytes, MessageSerializer.Serialize(parsed));
        }
    }
}
