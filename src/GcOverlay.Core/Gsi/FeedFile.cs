using System.Diagnostics.CodeAnalysis;

namespace GcOverlay.Core.Gsi;

public static class FeedFile
{
    public static bool TryInstall(
        string dotaFolder,
        GsiConfig config,
        [NotNullWhen(true)] out string? path,
        [NotNullWhen(false)] out string? error)
    {
        try
        {
            path = GsiConfigWriter.Install(dotaFolder, config);
            error = null;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            path = null;
            error = $"Can't write the game data feed file into Dota 2's folder: {e.Message}";
            return false;
        }
    }
}
