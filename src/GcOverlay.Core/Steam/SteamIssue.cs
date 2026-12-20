namespace GcOverlay.Core.Steam;

/// <summary>A Steam problem the user can act on, shown as a notice in the overlay.</summary>
public enum SteamIssue
{
    None,

    /// <summary>Steam refused the Web API key (HTTP 401 or 403): wrong, revoked or missing.</summary>
    KeyRejected,

    /// <summary>Steam's limit for the key was reached (HTTP 429).</summary>
    Limited,
}

public static class SteamIssues
{
    /// <summary>Other failures (5xx, timeouts, network) are passing problems: no notice, the next call retries.</summary>
    public static SteamIssue Of(SteamApiException error) => error.StatusCode switch
    {
        401 or 403 => SteamIssue.KeyRejected,
        429 => SteamIssue.Limited,
        _ => SteamIssue.None,
    };
}
