namespace GcOverlay.Core.Steam;

public enum SteamIssue
{
    None,

    KeyRejected,

    Limited,
}

public static class SteamIssues
{
    public static SteamIssue Of(SteamApiException error) => error.StatusCode switch
    {
        401 or 403 => SteamIssue.KeyRejected,
        429 => SteamIssue.Limited,
        _ => SteamIssue.None,
    };
}
