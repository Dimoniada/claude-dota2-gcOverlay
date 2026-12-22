using System.Globalization;

namespace GcOverlay.Core.Dota;

public enum DisplayMode
{
    Unknown,
    ExclusiveFullscreen,
    Borderless,
    Windowed,
}

public static class DotaDisplayMode
{
    public static string PathFor(string steamFolder, uint accountId) =>
        Path.Combine(steamFolder, "userdata", accountId.ToString(CultureInfo.InvariantCulture), "570", "local", "cfg", "video.txt");

    public static DisplayMode Read(string steamFolder, uint accountId)
    {
        try
        {
            var path = PathFor(steamFolder, accountId);
            if (!File.Exists(path))
            {
                return DisplayMode.Unknown;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var root = VdfParser.Parse(reader.ReadToEnd());
            if (!root.Children.TryGetValue("video.cfg", out var video))
            {
                return DisplayMode.Unknown;
            }

            string? Value(string key) => video.Children.TryGetValue(key, out var node) ? node.Value : null;
            return (Value("setting.fullscreen"), Value("setting.coop_fullscreen"), Value("setting.nowindowborder")) switch
            {
                ("1", "0" or null, _) => DisplayMode.ExclusiveFullscreen,
                ("0", _, "1") => DisplayMode.Borderless,
                ("0", _, "0") => DisplayMode.Windowed,
                _ => DisplayMode.Unknown,
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            return DisplayMode.Unknown;
        }
    }
}

public sealed class ExclusiveFullscreenNotice
{
    private DateTime? _shownFor;

    public bool ShouldShow(DisplayMode mode, DateTime dotaStarted)
    {
        if (mode != DisplayMode.ExclusiveFullscreen || _shownFor == dotaStarted)
        {
            return false;
        }

        _shownFor = dotaStarted;
        return true;
    }
}
