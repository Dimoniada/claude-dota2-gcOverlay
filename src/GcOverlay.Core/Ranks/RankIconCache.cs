using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace GcOverlay.Core.Ranks;

public interface IRankIcons
{
    Task<string?> GetAsync(string name, CancellationToken ct);
}

public sealed partial class RankIconCache(HttpClient http, string folder) : IRankIcons
{
    public const string BaseUrl = "https://www.opendota.com/assets/images/dota2/rank_icons/";
    private const int MaxBytes = 512 * 1024;
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> _pending = new(StringComparer.Ordinal);

    public Task<string?> GetAsync(string name, CancellationToken ct)
    {
        if (!MedalName().IsMatch(name))
        {
            return Task.FromResult<string?>(null);
        }

        var path = Path.Combine(folder, name);
        if (File.Exists(path))
        {
            return Task.FromResult<string?>(path);
        }

        var load = _pending.GetOrAdd(name, n => new Lazy<Task<string?>>(() => DownloadAsync(n, path, ct)));
        return AwaitAndForgetFailureAsync(name, load);
    }

    private async Task<string?> AwaitAndForgetFailureAsync(string name, Lazy<Task<string?>> load)
    {
        var result = await load.Value.ConfigureAwait(false);
        if (result is null)
        {
            _pending.TryRemove(new KeyValuePair<string, Lazy<Task<string?>>>(name, load));
        }

        return result;
    }

    private async Task<string?> DownloadAsync(string name, string path, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(new Uri(BaseUrl + name), ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes)
            {
                return null;
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            if (bytes.Length > MaxBytes || !bytes.AsSpan().StartsWith(PngSignature))
            {
                return null;
            }

            Directory.CreateDirectory(folder);
            var part = path + ".part";
            await File.WriteAllBytesAsync(part, bytes, ct).ConfigureAwait(false);
            File.Move(part, path, overwrite: true);
            return path;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"^rank_(icon_[0-8][bc]?|star_[1-5])\.png$", RegexOptions.CultureInvariant)]
    private static partial Regex MedalName();
}
