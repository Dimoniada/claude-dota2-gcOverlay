using System.Globalization;
using GcOverlay.Core.Gsi;

namespace GcOverlay.Probe;

/// <summary>Command line: <c>GcOverlay.Probe.exe [--steam-key KEY] [--port N]</c>; the key may also come from GCO_STEAM_KEY.</summary>
public sealed record ProbeOptions(string? SteamKey, int Port)
{
    public const string SteamKeyEnvironmentVariable = "GCO_STEAM_KEY";

    /// <exception cref="ArgumentException">An unknown option, a missing value or an invalid port.</exception>
    public static ProbeOptions Parse(string[] args, Func<string, string?> getEnv)
    {
        string? key = null;
        var port = GsiConfig.DefaultPort;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--steam-key":
                    key = ValueAfter(args, ref i);
                    break;
                case "--port":
                    var text = ValueAfter(args, ref i);
                    if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535)
                    {
                        throw new ArgumentException($"--port must be a number from 1 to 65535, not '{text}'.");
                    }

                    break;
                default:
                    throw new ArgumentException($"Unknown option '{args[i]}'. Usage: GcOverlay.Probe.exe [--steam-key KEY] [--port N]");
            }
        }

        key ??= getEnv(SteamKeyEnvironmentVariable);
        return new ProbeOptions(string.IsNullOrWhiteSpace(key) ? null : key.Trim(), port);
    }

    private static string ValueAfter(string[] args, ref int i)
    {
        if (i + 1 >= args.Length)
        {
            throw new ArgumentException($"{args[i]} needs a value.");
        }

        return args[++i];
    }
}
