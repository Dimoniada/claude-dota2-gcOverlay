namespace GcOverlay.Core.Scoring;

/// <summary>A suspicion score (not a true probability) with its strongest reasons (design 6.3).</summary>
/// <param name="LimitedData">The score rests on little data, e.g. a hidden profile or too few games.</param>
public sealed record Score(int Percent, IReadOnlyList<Reason> Reasons, bool LimitedData)
{
    public static readonly Score Zero = new(0, [], true);
}

/// <summary>One reason behind a score: a localization key under <c>reason.*</c> and its arguments.</summary>
/// <param name="Args">Format arguments; a <see cref="TextKey"/> argument is itself localized before formatting.</param>
/// <param name="Strength">Weight × signal strength, used to rank the reasons.</param>
public sealed record Reason(string Key, IReadOnlyList<object> Args, double Strength);

/// <summary>An argument that is a localization key, such as a rank medal's name.</summary>
public sealed record TextKey(string Key);

/// <summary>What Steam tells about a player's account. Unknown values are null (private or not fetched).</summary>
public sealed record SteamFacts(bool ProfilePublic, DateTimeOffset? AccountCreated, int? Level, int? GameCount, int? DotaHours, int? FriendCount);

/// <summary>Two players of this match who recently played on the same side as a party. <see cref="A"/> &lt; <see cref="B"/>.</summary>
public sealed record PartyLink(uint A, uint B, int GamesTogether, int WinsTogether)
{
    public bool Involves(uint accountId) => A == accountId || B == accountId;

    public uint Other(uint accountId) => A == accountId ? B : A;
}
