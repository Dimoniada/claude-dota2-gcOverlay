namespace GcOverlay.Presentation;

public sealed record AppCommandLine(bool Autostart, bool RemoveFeed, bool Updated = false)
{
    public bool ShowOptions => !Autostart && !Updated;

    public static AppCommandLine Parse(string[] args) => new(
        args.Contains("--autostart", StringComparer.OrdinalIgnoreCase),
        args.Contains("--remove-feed", StringComparer.OrdinalIgnoreCase),
        args.Contains("--updated", StringComparer.OrdinalIgnoreCase));
}
