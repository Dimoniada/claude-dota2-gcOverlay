using System.Net;
using System.Text.Json;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Updates;

public enum UpdateStatus
{
    UpToDate,
    Available,
    NoReleases,
    Failed,
}

public sealed record InstallerAsset(string Name, string Url, string Sha256, long Size);

public sealed record UpdateCheck(UpdateStatus Status, AppVersion? Latest, string? ReleaseUrl, InstallerAsset? Installer = null, bool Immutable = false);

public interface IUpdateService
{
    Task<UpdateCheck> CheckAsync(CancellationToken ct);
}

public sealed class GitHubUpdateService(HttpClient http, AppVersion current, string latestUrl = GitHubUpdateService.DefaultLatestUrl) : IUpdateService
{
    public const string DefaultLatestUrl = "https://api.github.com/repos/Dimoniada/claude-dota2-gcOverlay/releases/latest";

    public async Task<UpdateCheck> CheckAsync(CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, latestUrl);
            request.Headers.TryAddWithoutValidation("User-Agent", AppInfo.UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheck(UpdateStatus.NoReleases, null, null);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Failed;
            }

            using var doc = JsonRead.TryParse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            if (!AppVersion.TryParse(JsonRead.String(doc?.RootElement, "tag_name"), out var latest))
            {
                return Failed;
            }

            var root = doc?.RootElement;
            var url = JsonRead.String(root, "html_url");
            var installer = Installer(root, latest);
            return new UpdateCheck(latest > current ? UpdateStatus.Available : UpdateStatus.UpToDate, latest, url,
                installer, installer is not null && JsonRead.Bool(root, "immutable") == true);
        }
        catch (HttpRequestException)
        {
            return Failed;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return Failed;
        }
    }

    private static InstallerAsset? Installer(JsonElement? release, AppVersion version)
    {
        var name = $"gcOverlay-Setup-{version}.exe";
        if (JsonRead.Array(release, "assets") is not { } assets)
        {
            return null;
        }

        foreach (var asset in assets.EnumerateArray())
        {
            if (JsonRead.String(asset, "name") == name
                && JsonRead.String(asset, "browser_download_url") is { } url
                && JsonRead.String(asset, "digest") is { } digest
                && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                && digest.Length == 7 + 64
                && digest[7..].All(Uri.IsHexDigit))
            {
                return new InstallerAsset(name, url, digest[7..].ToLowerInvariant(), JsonRead.Long(asset, "size") ?? 0);
            }
        }

        return null;
    }

    private static UpdateCheck Failed { get; } = new(UpdateStatus.Failed, null, null);
}
