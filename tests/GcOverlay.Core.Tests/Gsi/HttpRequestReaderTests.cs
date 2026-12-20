using System.Text;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Gsi;

public class HttpRequestReaderTests
{
    private static Stream Request(string body, string lengthHeader = "Content-Length", int? declaredLength = null)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        var head = $"POST / HTTP/1.1\r\nHost: 127.0.0.1\r\n{lengthHeader}: {declaredLength ?? bytes.Length}\r\n\r\n";
        return new MemoryStream([.. Encoding.ASCII.GetBytes(head), .. bytes]);
    }

    private static Task<string?> Read(Stream stream) =>
        HttpRequestReader.ReadBodyAsync(stream, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Reads_body_from_single_chunk()
    {
        Assert.Equal("{\"a\":\"hello\"}", await Read(Request("{\"a\":\"hello\"}")));
    }

    [Fact]
    public async Task Reads_body_delivered_one_byte_at_a_time()
    {
        var body = "{\"map\":{\"game_state\":\"DOTA_GAMERULES_STATE_STRATEGY_TIME\"}}";

        Assert.Equal(body, await Read(new TrickleStream(Request(body))));
    }

    [Fact]
    public async Task Accepts_lowercase_content_length()
    {
        Assert.Equal("{}", await Read(Request("{}", lengthHeader: "content-length")));
    }

    [Fact]
    public async Task Returns_null_without_content_length()
    {
        var stream = new MemoryStream(Encoding.ASCII.GetBytes("POST / HTTP/1.1\r\nHost: x\r\n\r\n{}"));

        Assert.Null(await Read(stream));
    }

    [Fact]
    public async Task Returns_null_when_body_exceeds_max()
    {
        Assert.Null(await Read(Request("{}", declaredLength: HttpRequestReader.MaxBodyBytes + 1)));
    }

    [Fact]
    public async Task Returns_null_when_stream_ends_early()
    {
        Assert.Null(await Read(Request("{\"short\":1}", declaredLength: 100)));
    }
}
