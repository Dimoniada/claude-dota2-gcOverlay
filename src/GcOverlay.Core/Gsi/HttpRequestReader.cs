using System.Globalization;
using System.Text;

namespace GcOverlay.Core.Gsi;

/// <summary>Reads the body of one HTTP/1.1 request that carries a Content-Length header.</summary>
internal static class HttpRequestReader
{
    public const int MaxBodyBytes = 1_048_576;
    private const int MaxHeaderBytes = 16_384;
    private static readonly byte[] HeaderEnd = "\r\n\r\n"u8.ToArray();

    /// <summary>The UTF-8 body, or null when the request is malformed, too large or cut short.</summary>
    public static async Task<string?> ReadBodyAsync(Stream stream, CancellationToken ct)
    {
        var buffer = new byte[4096];
        var received = new MemoryStream();
        int headerEnd;
        while ((headerEnd = received.GetBuffer().AsSpan(0, (int)received.Length).IndexOf(HeaderEnd)) < 0)
        {
            if (received.Length > MaxHeaderBytes)
            {
                return null;
            }

            var read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read == 0)
            {
                return null;
            }

            received.Write(buffer, 0, read);
        }

        var headers = Encoding.ASCII.GetString(received.GetBuffer(), 0, headerEnd);
        var contentLength = FindContentLength(headers);
        if (contentLength is null or < 0 or > MaxBodyBytes)
        {
            return null;
        }

        var bodyStart = headerEnd + HeaderEnd.Length;
        var body = new byte[contentLength.Value];
        var have = (int)Math.Min(received.Length - bodyStart, body.Length);
        Array.Copy(received.GetBuffer(), bodyStart, body, 0, have);
        while (have < body.Length)
        {
            var read = await stream.ReadAsync(body.AsMemory(have), ct).ConfigureAwait(false);
            if (read == 0)
            {
                return null;
            }

            have += read;
        }

        return Encoding.UTF8.GetString(body);
    }

    private static int? FindContentLength(string headers)
    {
        foreach (var line in headers.Split("\r\n"))
        {
            var colon = line.IndexOf(':');
            if (colon > 0
                && line.AsSpan(0, colon).Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(line.AsSpan(colon + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var length)
                    ? length
                    : null;
            }
        }

        return null;
    }
}
