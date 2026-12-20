using System.Security.Cryptography;

namespace GcOverlay.Core.Updates;

/// <summary>Why an update could not be downloaded or verified; nothing is installed then.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Fetches and verifies a release's installer (design 6.8).</summary>
public interface IUpdateDownloader
{
    /// <summary>The verified installer's path. Throws <see cref="UpdateException"/> and keeps nothing when it can't be trusted.</summary>
    Task<string> DownloadAsync(UpdateCheck check, IProgress<int>? progress, CancellationToken ct);

    /// <summary>Removes downloaded installers, after an update finished or failed.</summary>
    void DeleteDownloads();
}

/// <summary>
/// Downloads the installer to <c>&lt;folder&gt;\&lt;name&gt;.part</c>, hashing while it writes, and keeps it as
/// <c>&lt;folder&gt;\&lt;name&gt;</c> only if the release is immutable, the address is the project's own and the SHA-256
/// equals the digest GitHub publishes. Any failure deletes the partial file.
/// </summary>
/// <param name="allowedPrefix">The only addresses installers may come from, e.g. the repository's release downloads.</param>
/// <param name="readIdleLimit">
/// How long one read may wait for data (default 60 s). HttpClient's timeout only covers the reply's headers, so without
/// this a connection that stalls mid-download would wait until it dies, perhaps for hours.
/// </param>
public sealed class UpdateDownloader(HttpClient http, string folder, string allowedPrefix, TimeSpan? readIdleLimit = null) : IUpdateDownloader
{
    private readonly TimeSpan _idleLimit = readIdleLimit ?? TimeSpan.FromSeconds(60);

    public async Task<string> DownloadAsync(UpdateCheck check, IProgress<int>? progress, CancellationToken ct)
    {
        if (check.Installer is not { } installer)
        {
            throw new UpdateException("The release has no installer with a SHA-256 digest.");
        }

        if (!check.Immutable)
        {
            throw new UpdateException("The release is not immutable, so it is not installed.");
        }

        if (!installer.Url.StartsWith(allowedPrefix, StringComparison.Ordinal)
            || installer.Name != Path.GetFileName(installer.Name)
            || !installer.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new UpdateException($"Unexpected installer: {installer.Name} from {installer.Url}.");
        }

        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, installer.Name);
        var part = target + ".part";
        var kept = false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, installer.Url);
            request.Headers.TryAddWithoutValidation("User-Agent", AppInfo.UserAgent);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateException($"Download failed: HTTP {(int)response.StatusCode}.");
            }

            var total = response.Content.Headers.ContentLength ?? installer.Size;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var file = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long done = 0;
                var reported = -1;
                int read;
                while ((read = await ReadWithinLimitAsync(source, buffer, ct).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    done += read;
                    var percent = total > 0 ? (int)Math.Min(99, done * 100 / total) : 0;
                    if (percent != reported)
                    {
                        progress?.Report(percent);
                        reported = percent;
                    }
                }
            }

            var actual = Convert.ToHexStringLower(hash.GetHashAndReset());
            if (!string.Equals(actual, installer.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateException($"SHA-256 mismatch: expected {installer.Sha256}, got {actual}.");
            }

            File.Move(part, target, overwrite: true);
            kept = true;
            progress?.Report(100);
            return target;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException
                                  || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new UpdateException("Download failed: " + e.Message, e);
        }
        finally
        {
            if (!kept)
            {
                TryDelete(part);
            }
        }
    }

    /// <summary>One read that gives up when no data arrives within the idle limit.</summary>
    private async Task<int> ReadWithinLimitAsync(Stream source, byte[] buffer, CancellationToken ct)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        idle.CancelAfter(_idleLimit);
        try
        {
            return await source.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UpdateException($"Download stalled: no data for {_idleLimit.TotalSeconds:F0} s.");
        }
    }

    public void DeleteDownloads()
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(folder))
        {
            TryDelete(file);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Still open or locked: the next update or start removes it.
        }
    }
}
