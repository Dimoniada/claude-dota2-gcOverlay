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
    RateLimited,
}

public sealed record InstallerAsset(string Name, string Url, string Sha256, long Size);

public sealed record UpdateCheck(
    UpdateStatus Status,
    AppVersion? Latest,
    string? ReleaseUrl,
    InstallerAsset? Installer = null,
    bool Immutable = false,
    DateTimeOffset? RetryAt = null);

public interface IUpdateService
{
    Task<UpdateCheck> CheckAsync(CancellationToken ct);
}

public sealed class GitHubUpdateService(
    HttpClient http,
    AppVersion current,
    string latestUrl = GitHubUpdateService.DefaultLatestUrl,
    string? latestPageUrl = GitHubUpdateService.DefaultLatestPageUrl) : IUpdateService
{
    public const string DefaultLatestUrl = "https://api.github.com/repos/Dimoniada/claude-dota2-gcOverlay/releases/latest";

    public const string DefaultLatestPageUrl = AppInfo.ProjectUrl + "/releases/latest";

    public async Task<UpdateCheck> CheckAsync(CancellationToken ct)
    {
        try
        {
            if (latestPageUrl is not null && await FromReleasePageAsync(latestPageUrl, ct).ConfigureAwait(false) is { } fromPage)
            {
                return fromPage;
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, latestUrl);
            request.Headers.TryAddWithoutValidation("User-Agent", AppInfo.UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheck(UpdateStatus.NoReleases, null, null);
            }

            if (LimitResetOf(response) is { } resetAt)
            {
                return new UpdateCheck(UpdateStatus.RateLimited, null, null, RetryAt: resetAt);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Failed;
            }

            return Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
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

    private UpdateCheck Parse(string body)
    {
        using var doc = JsonRead.TryParse(body);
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

    private static DateTimeOffset? LimitResetOf(HttpResponseMessage response)
    {
        if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests))
        {
            return null;
        }

        if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.FirstOrDefault() == "0"
            && response.Headers.TryGetValues("X-RateLimit-Reset", out var reset)
            && long.TryParse(reset.FirstOrDefault(), out var unix))
        {
            return DateTimeOffset.FromUnixTimeSeconds(unix);
        }

        return response.Headers.RetryAfter?.Delta is { } wait ? DateTimeOffset.UtcNow + wait : null;
    }

    private async Task<UpdateCheck?> FromReleasePageAsync(string pageUrl, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, pageUrl);
            request.Headers.TryAddWithoutValidation("User-Agent", AppInfo.UserAgent);
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.RequestMessage?.RequestUri is not { } finalUrl)
            {
                return null;
            }

            const string tagPath = "/releases/tag/v";
            var path = finalUrl.AbsolutePath;
            var at = path.IndexOf(tagPath, StringComparison.Ordinal);
            if (at < 0)
            {
                return path.EndsWith("/releases", StringComparison.Ordinal) ? new UpdateCheck(UpdateStatus.NoReleases, null, null) : null;
            }

            if (!AppVersion.TryParse(path[(at + tagPath.Length)..], out var latest))
            {
                return null;
            }

            return latest > current ? null : new UpdateCheck(UpdateStatus.UpToDate, latest, finalUrl.ToString());
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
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
