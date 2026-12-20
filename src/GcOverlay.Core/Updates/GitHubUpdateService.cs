using System.Net;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Updates;

public enum UpdateStatus
{
    UpToDate,
    Available,
    NoReleases,
    Failed,
}

/// <summary>The result of one update check.</summary>
public sealed record UpdateCheck(UpdateStatus Status, AppVersion? Latest, string? ReleaseUrl);

/// <summary>The update system (design 6.7). v1.0 implements only the check; installing comes later.</summary>
public interface IUpdateService
{
    Task<UpdateCheck> CheckAsync(CancellationToken ct);

    /// <summary>Downloads and runs the new installer. Not supported in v1.0.</summary>
    Task InstallAsync(UpdateCheck check, CancellationToken ct);
}

/// <summary>Reads the latest GitHub release of Dimoniada/claude-dota2-gcOverlay. 404 means there are no releases yet.</summary>
public sealed class GitHubUpdateService(HttpClient http, AppVersion current) : IUpdateService
{
    private const string LatestUrl = "https://api.github.com/repos/Dimoniada/claude-dota2-gcOverlay/releases/latest";

    public async Task<UpdateCheck> CheckAsync(CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestUrl);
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

            var url = JsonRead.String(doc?.RootElement, "html_url");
            return new UpdateCheck(latest > current ? UpdateStatus.Available : UpdateStatus.UpToDate, latest, url);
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

    public Task InstallAsync(UpdateCheck check, CancellationToken ct) =>
        throw new NotSupportedException("Automatic installation comes in a later version; v1.0 opens the release page instead.");

    private static UpdateCheck Failed { get; } = new(UpdateStatus.Failed, null, null);
}
