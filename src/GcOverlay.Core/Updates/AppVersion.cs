using System.Globalization;

namespace GcOverlay.Core.Updates;

public readonly record struct AppVersion(int Major, int Minor) : IComparable<AppVersion>
{
    public static AppVersion Current => TryParse(AppInfo.Version, out var v) ? v : default;

    public static bool TryParse(string? text, out AppVersion version)
    {
        version = default;
        var parts = text?.Trim().TrimStart('v', 'V').Split('.');
        if (parts is null || parts.Length == 0
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major))
        {
            return false;
        }

        var minor = 0;
        if (parts.Length > 1 && !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor))
        {
            return false;
        }

        version = new AppVersion(major, minor);
        return true;
    }

    public int CompareTo(AppVersion other) => Major != other.Major ? Major.CompareTo(other.Major) : Minor.CompareTo(other.Minor);

    public static bool operator >(AppVersion a, AppVersion b) => a.CompareTo(b) > 0;

    public static bool operator <(AppVersion a, AppVersion b) => a.CompareTo(b) < 0;

    public static bool operator >=(AppVersion a, AppVersion b) => a.CompareTo(b) >= 0;

    public static bool operator <=(AppVersion a, AppVersion b) => a.CompareTo(b) <= 0;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}");
}
