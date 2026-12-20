using System.Security.Cryptography;

namespace GcOverlay.Core.Gsi;

/// <summary>Where Dota sends Game State Integration data, and the token that proves a payload came from our config.</summary>
public sealed record GsiConfig(int Port, string Token)
{
    public const int DefaultPort = 52790;

    /// <summary>A config with a fresh random 32-character lowercase hex token.</summary>
    public static GsiConfig CreateNew(int port = DefaultPort) =>
        new(port, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)));
}
