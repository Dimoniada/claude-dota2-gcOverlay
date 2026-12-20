namespace GcOverlay.Presentation;

/// <summary>
/// The app's command line. <c>--autostart</c>: started at login, stay quiet in the tray. <c>--remove-feed</c>: remove
/// the GSI config from Dota's folder and exit (the uninstaller uses it). <c>--updated</c>: started by the installer
/// after an automatic update; quiet, and the tray says "Updated to X". Unknown arguments are ignored.
/// </summary>
public sealed record AppCommandLine(bool Autostart, bool RemoveFeed, bool Updated = false)
{
    /// <summary>A manual start opens Options; a start at login or after an update stays in the tray.</summary>
    public bool ShowOptions => !Autostart && !Updated;

    public static AppCommandLine Parse(string[] args) => new(
        args.Contains("--autostart", StringComparer.OrdinalIgnoreCase),
        args.Contains("--remove-feed", StringComparer.OrdinalIgnoreCase),
        args.Contains("--updated", StringComparer.OrdinalIgnoreCase));
}
