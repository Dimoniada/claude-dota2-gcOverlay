using GcOverlay.Core.Dota;
using GcOverlay.Core.Settings;

namespace GcOverlay.Core.Tests.TestDoubles;

public sealed class ReversingProtector : ISecretProtector
{
    public string Protect(string plain) => "enc:" + new string(plain.Reverse().ToArray());

    public string? Unprotect(string protectedText) =>
        protectedText.StartsWith("enc:", StringComparison.Ordinal) ? new string(protectedText[4..].Reverse().ToArray()) : null;
}

public sealed class FakeRegistry(string? steamPath = null, uint? activeUser = null) : IRegistryReader
{
    public string? ReadSteamPath() => steamPath;

    public uint? ReadActiveUserAccountId() => activeUser;
}
