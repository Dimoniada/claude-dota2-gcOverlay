using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;
using GcOverlay.Presentation.Overlay;
using Microsoft.Extensions.Time.Testing;
using static GcOverlay.Presentation.Tests.TestData;

namespace GcOverlay.Presentation.Tests.Overlay;

public class PlayerRowViewModelTests
{
    private static readonly IReadOnlyDictionary<uint, string> Names = new Dictionary<uint, string> { [1002u] = "P1002", [1003u] = "x1" };
    private readonly FakeTimeProvider _time = new(Now);

    private PlayerRowViewModel Row(int? hero = 8, bool own = false) => new(Player(hero: hero, own: own), Heroes, English, _time);

    [Fact]
    public void Known_player_shows_hero_name_nickname_and_links_with_spinners()
    {
        var row = Row();

        Assert.Equal("Juggernaut", row.HeroText);
        Assert.False(row.HeroPending);
        Assert.Equal("P1002", row.Nickname);
        Assert.Equal(["Steam", "Dotabuff", "OpenDota"], row.Links.Select(l => l.Site));
        Assert.Equal("https://steamcommunity.com/profiles/76561197960266730", row.Links[0].Url);
        Assert.Equal("https://www.dotabuff.com/players/1002", row.Links[1].Url);
        Assert.Equal("https://www.opendota.com/players/1002", row.Links[2].Url);
        Assert.All(row.Links, l => Assert.False(l.Locked));
        Assert.True(row.IsLoadingGames);
        Assert.True(row.Booster.IsLoading);
        Assert.True(row.Carried.IsLoading);
        Assert.Empty(row.Squares);
    }

    [Fact]
    public void Hero_pending_text_when_hero_unknown()
    {
        var row = Row(hero: null);

        Assert.True(row.HeroPending);
        Assert.Equal("Hero shows at about 0:30", row.HeroText);

        row.UpdatePlayer(Player(hero: 53));
        Assert.False(row.HeroPending);
        Assert.Equal("Nature's Prophet", row.HeroText);
    }

    [Fact]
    public void Long_hero_names_unchanged() => Assert.Equal("Keeper of the Light", Row(hero: 90).HeroText);

    [Fact]
    public void Games_loaded_fills_squares_newest_first_max_ten_and_record()
    {
        var games = Enumerable.Range(0, 12).Select(i => Game((ulong)(100 + i), won: i % 3 != 0, hoursAgo: i + 1)).ToList();
        var row = Row();

        row.Update(Stats(1002u, LoadStage.GamesLoaded, History(1002u, games), booster: ScoreOf(40)), HistorySite.Dotabuff, Names);

        Assert.Equal(10, row.Squares.Count);
        Assert.Equal(games.Take(10).Select(g => g.Won), row.Squares);
        Assert.Equal("8-4", row.RecordText);
        Assert.False(row.IsLoadingGames);
        Assert.Equal(40, row.Booster.Percent);
        Assert.False(row.Booster.IsLoading);
        Assert.True(row.Carried.IsLoading);
    }

    [Theory]
    [InlineData(0, BadgeLevel.Grey)]
    [InlineData(29, BadgeLevel.Grey)]
    [InlineData(30, BadgeLevel.Amber)]
    [InlineData(59, BadgeLevel.Amber)]
    [InlineData(60, BadgeLevel.Red)]
    [InlineData(100, BadgeLevel.Red)]
    public void Badge_levels_split_at_30_and_60(int percent, BadgeLevel level) => Assert.Equal(level, BadgeLevels.For(percent));

    [Fact]
    public void Own_row_shows_badges_while_loading_like_others()
    {
        var own = Row(own: true);
        own.Update(Stats(1001u, LoadStage.GamesLoaded, History(1001u, [])), HistorySite.Dotabuff, Names);

        Assert.True(own.Booster.IsLoading);
        Assert.True(own.Carried.IsLoading);
        Assert.True(own.IsOwn);
    }

    [Fact]
    public void Steam_lock_and_dota_locks_follow_visibility()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [], isPublic: false), steam: new SteamFacts(false, null, null, null, null, null)), HistorySite.Dotabuff, Names);
        Assert.All(row.Links, l => Assert.True(l.Locked));

        row.Update(Stats(1002u, history: History(1002u, []), steam: new SteamFacts(true, null, null, null, null, null)), HistorySite.Dotabuff, Names);
        Assert.All(row.Links, l => Assert.False(l.Locked));
    }

    [Theory]
    [InlineData(HistorySite.Dotabuff, "Dotabuff", "https://www.dotabuff.com/matches/100")]
    [InlineData(HistorySite.OpenDota, "OpenDota", "https://www.opendota.com/matches/100")]
    [InlineData(HistorySite.Stratz, "STRATZ", "https://stratz.com/matches/100")]
    public void Match_links_follow_selected_site(HistorySite site, string text, string url)
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [Game(100, won: true)])), site, Names);

        Assert.Equal(text, row.Games[0].LinkText);
        Assert.Equal(url, row.Games[0].LinkUrl);
    }

    [Fact]
    public void Performance_header_follows_provider()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [], provider: HistoryProvider.Stratz)), HistorySite.Stratz, Names);
        Assert.Equal("vs same hero and rank", row.PerformanceHeader);

        row.Update(Stats(1002u, history: History(1002u, [], provider: HistoryProvider.OpenDota)), HistorySite.Stratz, Names);
        Assert.Equal("vs same hero", row.PerformanceHeader);
    }

    [Fact]
    public void Game_line_texts()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [Game(100, won: true, perf: 19, hoursAgo: 3)])), HistorySite.Dotabuff, Names);

        var line = row.Games.Single();
        Assert.Equal("3 h ago", line.When);
        Assert.True(line.IsRanked);
        Assert.Equal("Juggernaut", line.Hero);
        Assert.True(line.Won);
        Assert.Equal("12/3/9", line.Kda);
        Assert.Equal("650", line.Gpm);
        Assert.Equal("19%", line.Performance);
        Assert.Equal("solo", line.Party);
    }

    [Theory]
    [InlineData(54, null, "~3620 mmr", "Legend 4 · about 3542–3695 MMR")]
    [InlineData(75, null, "~5520 mmr", "Divine 5 · about 5420–5619 MMR")]
    [InlineData(80, null, "5620+ mmr", "Immortal · 5620+ MMR")]
    [InlineData(80, 1240, "№1240", "Immortal · №1240 on the leaderboard")]
    [InlineData(null, null, "unknown", null)]
    public void Rank_medal_shows_estimated_mmr_or_leaderboard_place(int? tier, int? place, string text, string? tooltip)
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [], rankTier: tier) with { LeaderboardRank = place }), HistorySite.Dotabuff, Names);

        Assert.True(row.ShowRank);
        Assert.Equal(tier, row.RankTier);
        Assert.Equal(place, row.LeaderboardPlace);
        Assert.Equal(text, row.MmrText);
        Assert.Equal(tooltip, row.RankTooltip);
    }

    [Theory]
    [InlineData(173, "173+")]
    [InlineData(null, null)]
    public void Details_header_shows_the_known_trophy_level_as_a_minimum(int? level, string? text)
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, []) with { AccountLevel = level }), HistorySite.Dotabuff, Names);

        Assert.Equal(text, row.AccountLevelText);
    }

    [Fact]
    public void Details_list_names_how_many_games_it_shows()
    {
        var row = Row();
        Assert.Null(row.LastGamesText);

        row.Update(Stats(1002u, history: History(1002u, [Game(100, won: true), Game(101, won: false), Game(102, won: true)])), HistorySite.Dotabuff, Names);
        Assert.Equal("Last 3 games", row.LastGamesText);

        row.Update(Stats(1002u, history: History(1002u, [])), HistorySite.Dotabuff, Names);
        Assert.Null(row.LastGamesText);
    }

    [Fact]
    public void Record_tooltip_says_how_many_games_and_which_side_is_newest()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [Game(100, won: true), Game(101, won: false), Game(102, won: true)])), HistorySite.Dotabuff, Names);

        Assert.Equal("2-1 in the last 3 games, newest on the left", row.RecordTooltip);
    }

    [Fact]
    public void Rank_medal_waits_for_the_player_stats()
    {
        var row = Row();
        Assert.False(row.ShowRank);

        row.Update(Stats(1002u, LoadStage.Known), HistorySite.Dotabuff, Names);

        Assert.False(row.ShowRank);
    }

    [Fact]
    public void Each_bar_takes_the_color_of_its_value()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [Game(100, won: true, perf: 100), Game(101, won: true, perf: 0)])), HistorySite.Dotabuff, Names);

        Assert.Equal("#1FAE4B", row.Games[0].PerformanceColor);
        Assert.Equal("#B02A20", row.Games[1].PerformanceColor);
    }

    [Fact]
    public void Missing_performance_shows_dash()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [Game(100, won: false, perf: null, partySize: 2)])), HistorySite.Dotabuff, Names);

        Assert.Equal("—", row.Games[0].Performance);
        Assert.Equal("party", row.Games[0].Party);
    }

    [Fact]
    public void Hidden_profile_shows_investigation_and_note()
    {
        var row = Row();
        var steam = new SteamFacts(false, Now.AddDays(-120), 2, null, 340, 4);
        var party = new[] { new PartyLink(1002u, 1003u, 4, 3) };

        row.Update(Stats(1002u, history: History(1002u, [], isPublic: false, rankTier: 74), steam: steam, party: party), HistorySite.Dotabuff, Names);

        Assert.True(row.ShowInvestigation);
        Assert.Equal("Match data hidden, score uses limited data", row.HiddenNote);
        Assert.Equal(
            [
                ("Steam account age", "120 days"),
                ("Steam level", "2"),
                ("Games on Steam", "hidden"),
                ("Dota 2 hours", "340"),
                ("Steam friends", "4"),
                ("Frequent partner of", "x1"),
            ],
            row.Investigation.Select(r => (r.Label, r.Value)));
    }

    [Fact]
    public void No_games_says_so_instead_of_a_record()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, [], isPublic: false)), HistorySite.Dotabuff, Names);

        Assert.Equal("No recent normal games", row.RecordText);
        Assert.Empty(row.Squares);
        Assert.Equal("No recent normal games", row.RecordTooltip);
    }

    [Fact]
    public void Public_profile_has_no_investigation()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, Enumerable.Range(0, 6).Select(i => Game((ulong)i, true)))), HistorySite.Dotabuff, Names);

        Assert.False(row.ShowInvestigation);
        Assert.Null(row.HiddenNote);
        Assert.Null(row.PartyText);
    }

    [Fact]
    public void Final_error_keeps_the_limit_as_the_reason()
    {
        var row = Row();
        var failed = Stats(1002u, LoadStage.Failed) with { ErrorKey = "error.dailyLimit", ErrorSource = "OpenDota", RetryAt = null };

        row.Update(failed, HistorySite.Dotabuff, Names);
        Assert.Equal("OpenDota daily limit reached, try again tomorrow", row.ErrorText);

        row.Update(failed with { ErrorKey = "error.rateLimited" }, HistorySite.Dotabuff, Names);
        Assert.Equal("OpenDota limit reached, couldn't load games", row.ErrorText);
    }

    [Fact]
    public void Error_text_counts_down()
    {
        var row = Row();
        var failed = Stats(1002u, LoadStage.Failed) with
        {
            ErrorKey = "error.rateLimited",
            ErrorSource = "OpenDota",
            RetryAt = Now.AddSeconds(30),
        };

        row.Update(failed, HistorySite.Dotabuff, Names);
        Assert.Equal("OpenDota limit reached, retrying in 30 s", row.ErrorText);

        _time.Advance(TimeSpan.FromSeconds(10));
        row.Tick();
        Assert.Equal("OpenDota limit reached, retrying in 20 s", row.ErrorText);

        row.Update(failed with { ErrorKey = "error.loadFailed", RetryAt = null }, HistorySite.Dotabuff, Names);
        Assert.Equal("Couldn't load games", row.ErrorText);

        row.Update(Stats(1002u, history: History(1002u, [])), HistorySite.Dotabuff, Names);
        Assert.Null(row.ErrorText);
    }

    [Fact]
    public void Why_text_lists_top_reasons()
    {
        var row = Row();
        var booster = ScoreOf(70, new Reason("reason.record", [10, 0], 0.45), new Reason("reason.lowMatches", [300, new TextKey("rank.ancient")], 0.3));
        var carried = ScoreOf(54, new Reason("reason.queuesWith", ["x1", 90], 0.54));

        row.Update(Stats(1002u, history: History(1002u, []), booster: booster, carried: carried), HistorySite.Dotabuff, Names);

        Assert.Equal("Only 300 matches at Ancient · Queues with x1 (booster 90%)", row.WhyText);
        Assert.Equal(BadgeLevel.Red, row.Booster.Level);
        Assert.Equal(BadgeLevel.Amber, row.Carried.Level);
    }

    [Fact]
    public void Limited_data_marked_on_badge()
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, []), booster: new Score(20, [], true)), HistorySite.Dotabuff, Names);

        Assert.True(row.Booster.LimitedData);
    }

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(5, "5 min ago")]
    [InlineData(90, "1 h ago")]
    [InlineData(60 * 47, "47 h ago")]
    [InlineData(60 * 72, "3 d ago")]
    public void Relative_time(int minutesAgo, string expected) =>
        Assert.Equal(expected, RelativeTime.Format(Now.AddMinutes(-minutesAgo), Now, English));

    [Fact]
    public void Party_tag_shows_its_number_and_partners()
    {
        var row = Row();

        row.SetParty(2, ["Kiki", "Metro"]);

        Assert.Equal(2, row.PartyNumber);
        Assert.Equal("party 2", row.PartyText);
        Assert.Equal("Played together recently with Kiki, Metro", row.PartyTooltip);

        row.SetParty(null, []);

        Assert.Null(row.PartyNumber);
        Assert.Null(row.PartyText);
        Assert.Null(row.PartyTooltip);
    }

    [Fact]
    public void Current_steam_name_replaces_the_feeds_name_and_stays()
    {
        var row = Row();
        Assert.Equal("P1002", row.Nickname);

        row.Update(Stats(1002u, history: History(1002u, []), steam: new SteamFacts(true, null, null, null, null, null, "Давиче")), HistorySite.Dotabuff, Names);
        Assert.Equal("Давиче", row.Nickname);

        row.UpdatePlayer(Player(hero: 8));
        Assert.Equal("Давиче", row.Nickname);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Without_a_steam_name_the_feeds_name_stays(string? steamName)
    {
        var row = Row();

        row.Update(Stats(1002u, history: History(1002u, []), steam: new SteamFacts(true, null, null, null, null, null, steamName)), HistorySite.Dotabuff, Names);

        Assert.Equal("P1002", row.Nickname);
    }
}
