using System.Net;
using System.Security.Cryptography;
using GcOverlay.Core.Tests.TestDoubles;
using GcOverlay.Core.Updates;

namespace GcOverlay.Core.Tests.Updates;

public class UpdateDownloaderTests : IDisposable
{
    private const string Prefix = "https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/download/";
    private const string Url = Prefix + "v1.1/gcOverlay-Setup-1.1.exe";
    private static readonly byte[] Payload = [.. Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7))];
    private readonly TempDirectory _temp = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _temp.Dispose();

    private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static UpdateCheck Check(string? sha = null, bool immutable = true, string url = Url) =>
        new(UpdateStatus.Available, new AppVersion(1, 1), "https://github.com/x/releases/tag/v1.1",
            new InstallerAsset("gcOverlay-Setup-1.1.exe", url, sha ?? Sha(Payload), Payload.Length), immutable);

    private static RoutingHttpHandler Serving(byte[] bytes) =>
        new RoutingHttpHandler().On(_ => true, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });

    private UpdateDownloader NewDownloader(RoutingHttpHandler handler) => new(new HttpClient(handler), _temp.Path, Prefix);

    private string[] Files() => Directory.Exists(_temp.Path) ? Directory.GetFiles(_temp.Path) : [];

    [Fact]
    public async Task Verified_download_is_kept_under_its_name()
    {
        var progress = new List<int>();

        var path = await NewDownloader(Serving(Payload)).DownloadAsync(Check(), new SyncProgress(progress), Ct);

        Assert.Equal(_temp.Combine("gcOverlay-Setup-1.1.exe"), path);
        Assert.Equal(Payload, File.ReadAllBytes(path));
        Assert.Equal([path], Files());
        Assert.Equal(100, progress[^1]);
    }

    [Fact]
    public async Task Wrong_sha256_deletes_the_download_and_fails()
    {
        var error = await Assert.ThrowsAsync<UpdateException>(() =>
            NewDownloader(Serving(Payload)).DownloadAsync(Check(sha: Sha([1, 2, 3])), null, Ct));

        Assert.Contains("SHA-256", error.Message);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task Release_that_is_not_immutable_is_refused_without_downloading()
    {
        var handler = Serving(Payload);

        await Assert.ThrowsAsync<UpdateException>(() => NewDownloader(handler).DownloadAsync(Check(immutable: false), null, Ct));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Release_without_installer_is_refused()
    {
        var check = new UpdateCheck(UpdateStatus.Available, new AppVersion(1, 1), "https://x", null, true);

        await Assert.ThrowsAsync<UpdateException>(() => NewDownloader(Serving(Payload)).DownloadAsync(check, null, Ct));
    }

    [Theory]
    [InlineData("https://evil.example/gcOverlay-Setup-1.1.exe")]
    [InlineData("http://github.com/Dimoniada/claude-dota2-gcOverlay/releases/download/v1.1/gcOverlay-Setup-1.1.exe")]
    public async Task Download_from_an_unexpected_address_is_refused(string url)
    {
        var handler = Serving(Payload);

        await Assert.ThrowsAsync<UpdateException>(() => NewDownloader(handler).DownloadAsync(Check(url: url), null, Ct));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Broken_connection_leaves_no_partial_file()
    {
        var handler = new RoutingHttpHandler().On(_ => true, _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new BreakingStream(Payload, breakAfter: 100_000)),
        });

        await Assert.ThrowsAsync<UpdateException>(() => NewDownloader(handler).DownloadAsync(Check(), null, Ct));

        Assert.Empty(Files());
    }

    [Fact]
    public async Task Server_error_fails_and_leaves_nothing()
    {
        var handler = new RoutingHttpHandler().On(_ => true, _ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<UpdateException>(() => NewDownloader(handler).DownloadAsync(Check(), null, Ct));

        Assert.Empty(Files());
    }

    [Fact(Timeout = 10_000)]
    public async Task Stalled_download_fails_and_leaves_no_partial_file()
    {
        // A connection that sends some bytes and then nothing: HttpClient's own timeout doesn't cover reading the body.
        var handler = new RoutingHttpHandler().On(_ => true, _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new StallingStream(Payload[..50_000])),
        });
        var downloader = new UpdateDownloader(new HttpClient(handler), _temp.Path, Prefix, readIdleLimit: TimeSpan.FromMilliseconds(200));

        var error = await Assert.ThrowsAsync<UpdateException>(() => downloader.DownloadAsync(Check(), null, TestContext.Current.CancellationToken));

        Assert.Contains("stalled", error.Message);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task Delete_downloads_empties_the_folder()
    {
        var downloader = NewDownloader(Serving(Payload));
        await downloader.DownloadAsync(Check(), null, Ct);

        downloader.DeleteDownloads();

        Assert.Empty(Files());
    }

    /// <summary>Serves the first bytes, then waits for data that never comes (until the read is cancelled).</summary>
    private sealed class StallingStream(byte[] first) : Stream
    {
        private bool _sent;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_sent)
            {
                _sent = true;
                var n = Math.Min(buffer.Length, first.Length);
                first.AsMemory(0, n).CopyTo(buffer);
                return n;
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class SyncProgress(List<int> values) : IProgress<int>
    {
        public void Report(int value) => values.Add(value);
    }

    /// <summary>Serves the first bytes, then fails like a dropped connection.</summary>
    private sealed class BreakingStream(byte[] data, int breakAfter) : Stream
    {
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => data.Length;
        public override long Position { get => _position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_position >= breakAfter)
            {
                throw new IOException("Connection reset");
            }

            var n = Math.Min(count, breakAfter - _position);
            Array.Copy(data, _position, buffer, offset, n);
            _position += n;
            return n;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
