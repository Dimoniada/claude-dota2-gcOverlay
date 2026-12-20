using System.Globalization;
using System.Text.RegularExpressions;

namespace GcOverlay.Core.Steam;

public static partial class SteamIds
{
    public const ulong IndividualBase = 76561197960265728UL;

    private const ulong PublicUniverse = 1UL;
    private const ulong IndividualType = 1UL;
    private const ulong AnonGameServerType = 4UL;
    private const ulong DesktopInstance = 1UL;

    public static uint ToAccountId(ulong steamId64) => (uint)(steamId64 & 0xFFFFFFFFUL);

    public static ulong FromAccountId(uint accountId) => IndividualBase + accountId;

    public static bool TryParseBracketed(string? text, out ulong steamId64)
    {
        steamId64 = 0;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var match = BracketedId().Match(text);
        if (!match.Success
            || !uint.TryParse(match.Groups["account"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var account))
        {
            return false;
        }

        ulong type, instance;
        if (match.Groups["type"].Value == "U")
        {
            type = IndividualType;
            instance = DesktopInstance;
        }
        else
        {
            if (!uint.TryParse(match.Groups["instance"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedInstance))
            {
                return false;
            }

            type = AnonGameServerType;
            instance = parsedInstance;
        }

        steamId64 = (PublicUniverse << 56) | (type << 52) | (instance << 32) | account;
        return true;
    }

    [GeneratedRegex(@"^\[(?<type>U):1:(?<account>\d+)\]$|^\[(?<type>A):1:(?<account>\d+):(?<instance>\d+)\]$", RegexOptions.CultureInvariant)]
    private static partial Regex BracketedId();
}
