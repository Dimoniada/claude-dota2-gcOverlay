using System.Diagnostics.CodeAnalysis;
using GcOverlay.Core.Gsi;

namespace GcOverlay.Probe;

/// <summary>Installs the GSI config ("game data feed file") and turns file-system failures into one plain sentence.</summary>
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
            error = $"Can't write the game data feed file into Dota's folder: {e.Message}";
            return false;
        }
    }
}
