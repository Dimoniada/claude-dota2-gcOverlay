using System.Globalization;
using System.Text;

namespace GcOverlay.Core.Gsi;

/// <summary>Reads the body of one HTTP/1.1 request sent either with Content-Length or with chunked transfer encoding.</summary>
internal static class HttpRequestReader
{
    public const int MaxBodyBytes = 1_048_576;
    private const int MaxHeaderBytes = 16_384;
    private const int MaxChunkLineBytes = 256;
    private static readonly byte[] HeaderEnd = "\r\n\r\n"u8.ToArray();
    private static readonly byte[] LineEnd = "\r\n"u8.ToArray();

    /// <summary>The UTF-8 body, or null when the request is malformed, too large or cut short.</summary>
    public static async Task<string?> ReadBodyAsync(Stream stream, CancellationToken ct)
    {
        var source = new BufferedSource(stream);
        var headerBytes = await source.ReadUntilAsync(HeaderEnd, MaxHeaderBytes, ct).ConfigureAwait(false);
        if (headerBytes is null)
        {
            return null;
        }

        var headers = Encoding.ASCII.GetString(headerBytes);
        byte[]? body;
        if (Header(headers, "Transfer-Encoding")?.Contains("chunked", StringComparison.OrdinalIgnoreCase) == true)
        {
            body = await ReadChunkedAsync(source, ct).ConfigureAwait(false);
        }
        else if (int.TryParse(Header(headers, "Content-Length"), NumberStyles.None, CultureInfo.InvariantCulture, out var length)
                 && length <= MaxBodyBytes)
        {
            body = await source.ReadExactlyAsync(length, ct).ConfigureAwait(false);
        }
        else
        {
            body = null;
        }

        return body is null ? null : Encoding.UTF8.GetString(body);
    }

    private static async Task<byte[]?> ReadChunkedAsync(BufferedSource source, CancellationToken ct)
    {
        using var body = new MemoryStream();
        while (true)
        {
            var sizeLine = await source.ReadUntilAsync(LineEnd, MaxChunkLineBytes, ct).ConfigureAwait(false);
            if (sizeLine is null)
            {
                return null;
            }

            var sizeText = Encoding.ASCII.GetString(sizeLine).Split(';')[0].Trim();
            if (!int.TryParse(sizeText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var size) || size < 0)
            {
                return null;
            }

            if (size == 0)
            {
                return body.ToArray(); // trailers, if any, are ignored
            }

            if (body.Length + size > MaxBodyBytes)
            {
                return null;
            }

            var chunk = await source.ReadExactlyAsync(size, ct).ConfigureAwait(false);
            var chunkEnd = await source.ReadExactlyAsync(LineEnd.Length, ct).ConfigureAwait(false);
            if (chunk is null || chunkEnd is null || !chunkEnd.AsSpan().SequenceEqual(LineEnd))
            {
                return null;
            }

            body.Write(chunk);
        }
    }

    private static string? Header(string headers, string name)
    {
        foreach (var line in headers.Split("\r\n"))
        {
            var colon = line.IndexOf(':');
            if (colon > 0 && line.AsSpan(0, colon).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return line[(colon + 1)..].Trim();
            }
        }

        return null;
    }

    /// <summary>Reads from a stream through a small buffer so header, chunk-size lines and bodies can be split at any byte.</summary>
    private sealed class BufferedSource(Stream stream)
    {
        private readonly List<byte> _buffered = [];
        private readonly byte[] _readBuffer = new byte[4096];

        /// <summary>Bytes before <paramref name="delimiter"/> (the delimiter is consumed), or null at end of stream or past <paramref name="maxBytes"/>.</summary>
        public async Task<byte[]?> ReadUntilAsync(byte[] delimiter, int maxBytes, CancellationToken ct)
        {
            while (true)
            {
                var at = IndexOf(delimiter);
                if (at >= 0)
                {
                    var result = _buffered.GetRange(0, at).ToArray();
                    _buffered.RemoveRange(0, at + delimiter.Length);
                    return result;
                }

                if (_buffered.Count > maxBytes || !await FillAsync(ct).ConfigureAwait(false))
                {
                    return null;
                }
            }
        }

        /// <summary>Exactly <paramref name="count"/> bytes, or null when the stream ends first.</summary>
        public async Task<byte[]?> ReadExactlyAsync(int count, CancellationToken ct)
        {
            while (_buffered.Count < count)
            {
                if (!await FillAsync(ct).ConfigureAwait(false))
                {
                    return null;
                }
            }

            var result = _buffered.GetRange(0, count).ToArray();
            _buffered.RemoveRange(0, count);
            return result;
        }

        private async Task<bool> FillAsync(CancellationToken ct)
        {
            var read = await stream.ReadAsync(_readBuffer, ct).ConfigureAwait(false);
            if (read == 0)
            {
                return false;
            }

            _buffered.AddRange(_readBuffer.AsSpan(0, read));
            return true;
        }

        private int IndexOf(byte[] delimiter) =>
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_buffered).IndexOf(delimiter);
    }
}
