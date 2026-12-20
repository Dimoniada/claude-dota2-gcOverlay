using System.Security.Cryptography;

namespace GcOverlay.Core.Gsi;

public sealed record GsiConfig(int Port, string Token)
{
    public const int DefaultPort = 52790;

    public static GsiConfig CreateNew(int port = DefaultPort) =>
        new(port, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)));
}
