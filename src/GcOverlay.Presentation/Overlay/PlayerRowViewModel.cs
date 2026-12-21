using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Steam;

namespace GcOverlay.Presentation.Overlay;

public sealed partial class PlayerRowViewModel : ObservableObject
{
    private const int MaxSquares = 10;
    private const int InvestigationBelowGames = 5;

    private readonly HeroCatalog _heroes;
    private readonly ILocalizer _l;
    private readonly TimeProvider _time;
    private string _feedName = string.Empty;
    private string? _steamName;
    private PlayerStats? _stats;

    public PlayerRowViewModel(RosterPlayer player, HeroCatalog heroes, ILocalizer l, TimeProvider time)
    {
        _heroes = heroes;
        _l = l;
        _time = time;
        AccountId = player.AccountId;
        IsOwn = player.IsOwn;
        _feedName = player.Name;
        Nickname = player.Name;
        Team = player.Team;
        Slot = player.Slot;
        HeroText = string.Empty;
        RecordText = string.Empty;
        WhyText = string.Empty;
        PerformanceHeader = l.Get(StringKeys.DetailsVsSameHero);
        Links = BuildLinks(null);
        UpdatePlayer(player);
    }

    public uint AccountId { get; }

    public bool IsOwn { get; }

    public int Team { get; private set; }

    public int Slot { get; private set; }

    [ObservableProperty]
    public partial string Nickname { get; set; }

    [ObservableProperty]
    public partial string HeroText { get; set; }

    [ObservableProperty]
    public partial bool HeroPending { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<SiteLinkViewModel> Links { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<bool> Squares { get; set; } = [];

    [ObservableProperty]
    public partial string RecordText { get; set; }

    [ObservableProperty]
    public partial string? RecordTooltip { get; set; }

    public BadgeViewModel Booster { get; } = new();

    public BadgeViewModel Carried { get; } = new();

    [ObservableProperty]
    public partial string? PartyText { get; set; }

    [ObservableProperty]
    public partial string? PartyTooltip { get; set; }

    [ObservableProperty]
    public partial int? PartyNumber { get; set; }

    [ObservableProperty]
    public partial bool IsLoadingGames { get; set; } = true;

    [ObservableProperty]
    public partial string? ErrorText { get; set; }

    [ObservableProperty]
    public partial string WhyText { get; set; }

    [ObservableProperty]
    public partial string PerformanceHeader { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<GameLineViewModel> Games { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<InvestigationRowViewModel> Investigation { get; set; } = [];

    [ObservableProperty]
    public partial bool ShowInvestigation { get; set; }

    [ObservableProperty]
    public partial string? HiddenNote { get; set; }

    [ObservableProperty]
    public partial bool ShowRank { get; set; }

    [ObservableProperty]
    public partial int? RankTier { get; set; }

    [ObservableProperty]
    public partial int? LeaderboardPlace { get; set; }

    [ObservableProperty]
    public partial string? MmrText { get; set; }

    [ObservableProperty]
    public partial string? RankTooltip { get; set; }

    [ObservableProperty]
    public partial string? AccountLevelText { get; set; }

    [ObservableProperty]
    public partial string? LastGamesText { get; set; }

    public void UpdatePlayer(RosterPlayer player)
    {
        _feedName = player.Name;
        Nickname = _steamName ?? _feedName;
        Team = player.Team;
        Slot = player.Slot;
        HeroPending = player.HeroId is null;
        HeroText = player.HeroId is { } hero
            ? _heroes.NameOf(hero) ?? _l.Get(StringKeys.UnknownHero, hero)
            : _l.Get(StringKeys.HeroPending);
    }

    public void SetParty(int? number, IReadOnlyList<string> partners)
    {
        PartyNumber = number;
        PartyText = number is { } n ? $"{_l.Get(StringKeys.Party)} {n}" : null;
        PartyTooltip = number is not null && partners.Count > 0 ? _l.Get(StringKeys.PartyWith, string.Join(", ", partners)) : null;
    }

    public void Update(PlayerStats stats, HistorySite site, IReadOnlyDictionary<uint, string> names)
    {
        if (stats.Steam?.Name is { } steamName && !string.IsNullOrWhiteSpace(steamName))
        {
            _steamName = steamName;
            Nickname = steamName;
        }

        _stats = stats;
        var history = stats.History;
        var gaveUp = stats is { Stage: LoadStage.Failed, RetryAt: null };

        IsLoadingGames = history is null && stats.Stage != LoadStage.Failed;
        Links = BuildLinks(stats);
        Booster.Show(stats.Booster, stillLoading: !gaveUp);
        Carried.Show(stats.Carried, stillLoading: !gaveUp);

        var games = history?.Games ?? [];
        Squares = games.Take(MaxSquares).Select(g => g.Won).ToList();
        var wins = games.Count(g => g.Won);
        RecordText = history is null ? string.Empty
            : games.Count == 0 ? _l.Get(StringKeys.NoGames)
            : $"{wins}-{games.Count - wins}";
        RecordTooltip = games.Count > 0 ? _l.Get(StringKeys.RecordTooltip, wins, games.Count - wins, games.Count) : RecordText.Length > 0 ? RecordText : null;
        PerformanceHeader = _l.Get(history?.Provider == HistoryProvider.Stratz ? StringKeys.DetailsVsSameHeroAndRank : StringKeys.DetailsVsSameHero);
        Games = games.Select(g => Line(g, site)).ToList();

        WhyText = string.Join(" · ", (stats.Booster?.Reasons ?? []).Concat(stats.Carried?.Reasons ?? [])
            .Where(r => r.Key != "reason.record")
            .Select(r => _l.Get(r.Key, [.. r.Args])));

        var partners = stats.Party.Select(p => names.GetValueOrDefault(p.Other(AccountId)) ?? string.Empty).Where(n => n.Length > 0).ToList();
        var hidden = history is { IsMatchDataPublic: false };
        HiddenNote = hidden ? _l.Get(StringKeys.DetailsHiddenData) : null;
        ShowInvestigation = hidden && games.Count < InvestigationBelowGames;
        Investigation = ShowInvestigation ? BuildInvestigation(stats, partners) : [];
        ShowRankOf(history);
        AccountLevelText = history?.AccountLevel is { } level ? level.ToString(CultureInfo.InvariantCulture) + "+" : null;
        LastGamesText = games.Count > 0 ? _l.Get(StringKeys.HeaderLastGames, games.Count) : null;

        Tick();
    }

    private void ShowRankOf(PlayerHistory? history)
    {
        ShowRank = history is not null;
        RankTier = history?.RankTier;
        LeaderboardPlace = history?.RankTier == 80 ? history.LeaderboardRank : null;
        var estimate = RankTiers.Estimate(history?.RankTier);
        var medal = RankTiers.MedalKey(history?.RankTier) is { } key ? _l.Get(key) : null;
        (MmrText, RankTooltip) = (estimate, LeaderboardPlace) switch
        {
            (null, _) => (_l.Get(StringKeys.RankUnknown), null),
            (_, { } place) => (_l.Get(StringKeys.LeaderboardPlace, place), _l.Get(StringKeys.RankTooltipPlace, medal!, place)),
            ({ High: null } top, _) => (_l.Get(StringKeys.MmrImmortal, top.Low), _l.Get(StringKeys.RankTooltipImmortal, medal!, top.Low)),
            ({ High: { } high } range, _) => (_l.Get(StringKeys.Mmr, range.Middle), _l.Get(StringKeys.RankTooltip, medal!, history!.RankTier!.Value % 10, range.Low, high)),
        };
    }

    public void Tick() => ErrorText = _stats is { Stage: LoadStage.Failed } failed ? ErrorTextOf(failed) : null;

    private string ErrorTextOf(PlayerStats failed)
    {
        if (failed.RetryAt is not { } retryAt)
        {
            return failed.ErrorKey switch
            {
                StringKeys.ErrorDailyLimit => _l.Get(StringKeys.ErrorDailyLimit, failed.ErrorSource ?? string.Empty),
                StringKeys.ErrorRateLimited => _l.Get(StringKeys.ErrorGaveUpLimited, failed.ErrorSource ?? string.Empty),
                _ => _l.Get(StringKeys.ErrorGaveUp),
            };
        }

        var seconds = Math.Max(0, (int)Math.Ceiling((retryAt - _time.GetUtcNow()).TotalSeconds));
        return failed.ErrorKey == StringKeys.ErrorRateLimited
            ? _l.Get(StringKeys.ErrorRateLimited, failed.ErrorSource ?? string.Empty, seconds)
            : _l.Get(StringKeys.ErrorLoadFailed, seconds);
    }

    private IReadOnlyList<SiteLinkViewModel> BuildLinks(PlayerStats? stats)
    {
        var dotaLocked = stats?.History is { IsMatchDataPublic: false };
        return
        [
            new("Steam", SiteLinks.SteamProfile(SteamIds.FromAccountId(AccountId)), stats?.Steam is { ProfilePublic: false }),
            new(SiteLinks.SiteName(HistorySite.Dotabuff), SiteLinks.DotabuffPlayer(AccountId), dotaLocked),
            new(SiteLinks.SiteName(HistorySite.OpenDota), SiteLinks.OpenDotaPlayer(AccountId), dotaLocked),
        ];
    }

    private GameLineViewModel Line(GameRecord g, HistorySite site) => new(
        When: RelativeTime.Format(g.StartTime, _time.GetUtcNow(), _l),
        IsRanked: g.IsRanked,
        Hero: _heroes.NameOf(g.HeroId) ?? _l.Get(StringKeys.UnknownHero, g.HeroId),
        Won: g.Won,
        Kda: string.Create(CultureInfo.InvariantCulture, $"{g.Kills}/{g.Deaths}/{g.Assists}"),
        Gpm: g.Gpm.ToString(CultureInfo.InvariantCulture),
        PerformancePct: g.PerformancePct,
        Performance: g.PerformancePct is { } p ? string.Create(CultureInfo.InvariantCulture, $"{p}%") : "—",
        PerformanceColor: PerformanceScale.ColorOf(g.PerformancePct),
        Party: _l.Get(g.PartyId is not null || g.PartySize > 1 ? StringKeys.DetailsInParty : StringKeys.DetailsSolo),
        LinkText: SiteLinks.SiteName(site),
        LinkUrl: SiteLinks.Match(site, g.MatchId));

    private List<InvestigationRowViewModel> BuildInvestigation(PlayerStats stats, IReadOnlyList<string> partners)
    {
        var steam = stats.Steam;
        string Value(int? v) => v is { } n ? n.ToString(CultureInfo.InvariantCulture) : _l.Get(StringKeys.InvestigationHidden);
        var ageDays = steam?.AccountCreated is { } created ? (int?)(_time.GetUtcNow() - created).TotalDays : null;

        return
        [
            new(_l.Get(StringKeys.InvestigationAccountAge), ageDays is { } d ? _l.Get(StringKeys.InvestigationDays, d) : _l.Get(StringKeys.InvestigationHidden)),
            new(_l.Get(StringKeys.InvestigationLevel), Value(steam?.Level)),
            new(_l.Get(StringKeys.InvestigationGames), Value(steam?.GameCount)),
            new(_l.Get(StringKeys.InvestigationDotaHours), Value(steam?.DotaHours)),
            new(_l.Get(StringKeys.InvestigationFriends), Value(steam?.FriendCount)),
            new(_l.Get(StringKeys.InvestigationPartnerOf), partners.Count > 0 ? string.Join(", ", partners) : _l.Get(StringKeys.InvestigationNone)),
        ];
    }
}
