namespace GcOverlay.Presentation;

/// <summary>
/// The app's command line. <c>--autostart</c>: started at login, stay quiet in the tray. <c>--remove-feed</c>: remove
/// the GSI config from Dota's folder and exit (the uninstaller uses it). Unknown arguments are ignored.
/// </summary>
public sealed record AppCommandLine(bool Autostart, bool RemoveFeed)
{
    public static AppCommandLine Parse(string[] args) => new(
        args.Contains("--autostart", StringComparer.OrdinalIgnoreCase),
        args.Contains("--remove-feed", StringComparer.OrdinalIgnoreCase));
}
