namespace GcOverlay.Core.Scoring;

public sealed record Score(int Percent, IReadOnlyList<Reason> Reasons, bool LimitedData)
{
    public static readonly Score Zero = new(0, [], true);
}

public sealed record Reason(string Key, IReadOnlyList<object> Args, double Strength);

public sealed record TextKey(string Key);

public sealed record SteamFacts(bool ProfilePublic, DateTimeOffset? AccountCreated, int? Level, int? GameCount, int? DotaHours, int? FriendCount, string? Name = null);

public sealed record PartyLink(uint A, uint B, int GamesTogether, int WinsTogether)
{
    public bool Involves(uint accountId) => A == accountId || B == accountId;

    public uint Other(uint accountId) => A == accountId ? B : A;
}
