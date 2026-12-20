using GcOverlay.Core.Dota;
using GcOverlay.Core.Settings;

namespace GcOverlay.Core.Tests.TestDoubles;

/// <summary>Reverses the text and adds a marker, so tests can see a value was protected without real DPAPI.</summary>
public sealed class ReversingProtector : ISecretProtector
{
    public string Protect(string plain) => "enc:" + new string(plain.Reverse().ToArray());

    public string? Unprotect(string protectedText) =>
        protectedText.StartsWith("enc:", StringComparison.Ordinal) ? new string(protectedText[4..].Reverse().ToArray()) : null;
}

/// <summary>Registry answers chosen by the test.</summary>
public sealed class FakeRegistry(string? steamPath = null, uint? activeUser = null) : IRegistryReader
{
    public string? ReadSteamPath() => steamPath;

    public uint? ReadActiveUserAccountId() => activeUser;
}
