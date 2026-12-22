using GcOverlay.Core.Gsi;
using GcOverlay.Core.Match;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Steam;
using GcOverlay.Presentation.Overlay;
using Microsoft.Extensions.Time.Testing;
using static GcOverlay.Presentation.Tests.TestData;

namespace GcOverlay.Presentation.Tests.Overlay;

public class OverlayViewModelTests
{
    private readonly FakeSettingsService _settings = new();
    private readonly OverlayViewModel _vm;

    public OverlayViewModelTests()
    {
        _settings.Apply(_settings.Current with { AutoShow = true });
        _vm = new OverlayViewModel(_settings, Heroes, English, new FakeTimeProvider(Now));
    }

    private static MatchRoster OwnRoster(string matchId = "8000000001") => new(matchId, false, 3,
        Enumerable.Range(0, 10).Select(i => Player((uint)(1001 + i), team: i < 5 ? 3 : 2, slot: i % 5, own: i == 0)).ToList());

    private static MatchRoster SpectatorRoster() => new("8000000002", true, null,
        Enumerable.Range(0, 10).Select(i => Player((uint)(2001 + i), team: i < 5 ? 2 : 3, slot: i % 5)).ToList());

    private PlayerRowViewModel RowOf(uint id) => _vm.LeftRows.Concat(_vm.RightRows).Single(r => r.AccountId == id);

    [Fact]
    public void Hotkey_toggles_visible_and_clickable()
    {
        _vm.OnShowHotkey();
        Assert.True(_vm.Visible);
        Assert.True(_vm.Clickable);

        _vm.OnShowHotkey();
        Assert.False(_vm.Visible);
        Assert.False(_vm.Clickable);
    }

    [Fact]
    public void Esc_and_close_hide()
    {
        _vm.OnShowHotkey();
        _vm.OnEsc();
        Assert.False(_vm.Visible);

        _vm.OnShowHotkey();
        _vm.CloseCommand.Execute(null);
        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Auto_shows_as_soon_as_the_match_is_loaded()
    {
        _vm.OnTrackerStatus(TrackerStatus.WaitingForPlayers);
        _vm.OnPhase(MatchPhase.HeroSelection, -20);

        Assert.True(_vm.Visible);
        Assert.False(_vm.Clickable);
        Assert.Equal("Players appear right after picks", _vm.Notice);
    }

    [Fact]
    public void Auto_show_happens_once_per_match()
    {
        _vm.OnPhase(MatchPhase.HeroSelection, -20);
        _vm.OnEsc();

        _vm.OnPhase(MatchPhase.StrategyTime, -30);
        _vm.OnRoster(OwnRoster());

        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Closed_overlay_stays_closed_when_the_own_roster_arrives_later()
    {
        _vm.OnPhase(MatchPhase.StrategyTime, -30);
        Assert.True(_vm.Visible);
        _vm.OnEsc();

        _vm.OnRoster(OwnRoster());
        _vm.OnPhase(MatchPhase.StrategyTime, -22);

        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Next_match_auto_shows_again()
    {
        _vm.OnRoster(OwnRoster());
        _vm.OnPhase(MatchPhase.StrategyTime, -30);
        _vm.OnEsc();

        _vm.OnRoster(OwnRoster("8000000009"));
        _vm.OnPhase(MatchPhase.StrategyTime, -30);

        Assert.True(_vm.Visible);
    }

    [Fact]
    public void Auto_show_off_keeps_hidden()
    {
        _settings.Apply(_settings.Current with { AutoShow = false });

        _vm.OnPhase(MatchPhase.HeroSelection, -20);
        _vm.OnRoster(OwnRoster());
        _vm.OnPhase(MatchPhase.StrategyTime, -30);
        _vm.OnRoster(SpectatorRoster());

        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Auto_shown_overlay_stays_open_after_the_horn()
    {
        _vm.OnPhase(MatchPhase.HeroSelection, -20);
        _vm.OnRoster(OwnRoster());

        _vm.OnPhase(MatchPhase.PreGame, 0);
        _vm.OnPhase(MatchPhase.InProgress, 5);

        Assert.True(_vm.Visible);
    }

    [Fact]
    public void Spectating_a_game_already_past_the_horn_auto_shows_and_stays()
    {
        _vm.OnPhase(MatchPhase.InProgress, 1200);
        _vm.OnRoster(SpectatorRoster());
        _vm.OnPhase(MatchPhase.InProgress, 1201);

        Assert.True(_vm.Visible);
    }

    [Fact]
    public void Joining_after_the_game_ended_does_not_auto_show()
    {
        _vm.OnPhase(MatchPhase.PostGame, 2400);

        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Spectator_roster_auto_shows()
    {
        _vm.OnRoster(SpectatorRoster());

        Assert.True(_vm.Visible);
        Assert.False(_vm.Clickable);
    }

    [Fact]
    public void Details_open_only_while_held_over_row()
    {
        _vm.OnRoster(SpectatorRoster());
        var row = RowOf(2003u);

        _vm.OnDetails(held: false, rowUnderCursor: row, cursorOverOverlay: true);
        Assert.Null(_vm.DetailsRow);

        _vm.OnDetails(held: true, rowUnderCursor: row, cursorOverOverlay: true);
        Assert.Same(row, _vm.DetailsRow);

        _vm.OnDetails(held: false, rowUnderCursor: row, cursorOverOverlay: true);
        Assert.Null(_vm.DetailsRow);
    }

    [Fact]
    public void Details_stay_open_while_cursor_moves_into_list()
    {
        _vm.OnRoster(SpectatorRoster());
        var row = RowOf(2003u);
        _vm.OnDetails(true, row, true);

        _vm.OnDetails(true, rowUnderCursor: null, cursorOverOverlay: true);
        Assert.Same(row, _vm.DetailsRow);

        var other = RowOf(2004u);
        _vm.OnDetails(true, other, true);
        Assert.Same(row, _vm.DetailsRow);
    }

    [Fact]
    public void Click_opens_a_list_and_the_same_click_closes_it()
    {
        _vm.OnRoster(SpectatorRoster());
        Assert.True(_vm.Visible);

        _vm.OnRowClicked(RowOf(2003u));
        Assert.Same(RowOf(2003u), _vm.DetailsRow);

        _vm.OnRowClicked(RowOf(2003u));
        Assert.Null(_vm.DetailsRow);
    }

    [Fact]
    public void Click_on_another_row_switches_the_list()
    {
        _vm.OnRoster(SpectatorRoster());
        _vm.OnRowClicked(RowOf(2003u));

        _vm.OnRowClicked(RowOf(2007u));

        Assert.Same(RowOf(2007u), _vm.DetailsRow);
    }

    [Fact]
    public void Click_anywhere_else_closes_the_list()
    {
        _vm.OnRoster(SpectatorRoster());
        Assert.True(_vm.Visible);

        _vm.OnRowClicked(RowOf(2003u));
        _vm.OnRowClicked(null);
        Assert.Null(_vm.DetailsRow);

        _vm.OnRowClicked(RowOf(2003u));
        _vm.OnClickedOutside();
        Assert.Null(_vm.DetailsRow);
    }

    [Fact]
    public void Hiding_the_overlay_closes_a_clicked_list()
    {
        _vm.OnRoster(SpectatorRoster());
        _vm.OnRowClicked(RowOf(2003u));

        _vm.OnEsc();
        _vm.OnShowHotkey();
        Assert.True(_vm.Visible);

        Assert.Null(_vm.DetailsRow);
    }

    [Fact]
    public void Held_details_key_shows_its_row_then_the_clicked_list_returns()
    {
        _vm.OnRoster(SpectatorRoster());
        _vm.OnRowClicked(RowOf(2003u));

        _vm.OnDetails(true, RowOf(2005u), true);
        Assert.Same(RowOf(2005u), _vm.DetailsRow);

        _vm.OnDetails(false, RowOf(2005u), true);
        Assert.Same(RowOf(2003u), _vm.DetailsRow);
    }

    [Fact]
    public void Releasing_the_key_unlocks_the_list_for_the_next_row()
    {
        _vm.OnRoster(SpectatorRoster());
        _vm.OnDetails(true, RowOf(2003u), true);
        _vm.OnDetails(false, RowOf(2004u), true);

        _vm.OnDetails(true, RowOf(2004u), true);

        Assert.Same(RowOf(2004u), _vm.DetailsRow);
    }

    [Fact]
    public void Key_pressed_beside_the_rows_opens_the_first_row_reached()
    {
        _vm.OnRoster(SpectatorRoster());
        _vm.OnDetails(true, null, true);
        Assert.Null(_vm.DetailsRow);

        _vm.OnDetails(true, RowOf(2005u), true);
        _vm.OnDetails(true, RowOf(2006u), true);

        Assert.Same(RowOf(2005u), _vm.DetailsRow);
    }

    [Fact]
    public void Held_details_over_overlay_makes_auto_shown_clickable()
    {
        _vm.OnRoster(SpectatorRoster());
        Assert.False(_vm.Clickable);

        _vm.OnDetails(true, null, cursorOverOverlay: true);
        Assert.True(_vm.Clickable);

        _vm.OnDetails(true, null, cursorOverOverlay: false);
        Assert.False(_vm.Clickable);
    }

    [Fact]
    public void Own_team_left_when_playing()
    {
        _vm.OnRoster(OwnRoster());

        Assert.Equal("Your team", _vm.LeftTitle);
        Assert.Equal("Enemies", _vm.RightTitle);
        Assert.All(_vm.LeftRows, r => Assert.Equal(3, r.Team));
        Assert.Equal(5, _vm.RightRows.Count);
        Assert.Contains(_vm.LeftRows, r => r.IsOwn);
    }

    [Fact]
    public void Radiant_left_when_spectating()
    {
        _vm.OnRoster(SpectatorRoster());

        Assert.Equal("Radiant", _vm.LeftTitle);
        Assert.Equal("Dire", _vm.RightTitle);
        Assert.All(_vm.LeftRows, r => Assert.Equal(2, r.Team));
        Assert.Equal([0, 1, 2, 3, 4], _vm.LeftRows.Select(r => r.Slot));
    }

    [Fact]
    public void Roster_update_keeps_rows_and_updates_heroes()
    {
        _vm.OnRoster(SpectatorRoster());
        var row = RowOf(2001u);
        var withHero = SpectatorRoster() with { Players = SpectatorRoster().Players.Select(p => p with { HeroId = 53 }).ToList() };

        _vm.OnRoster(withHero);

        Assert.Same(row, RowOf(2001u));
        Assert.Equal("Nature's Prophet", row.HeroText);
    }

    [Fact]
    public void Header_shows_loading_count_then_nothing()
    {
        _vm.OnRoster(OwnRoster());
        Assert.True(_vm.HeaderLoading);
        Assert.True(_vm.ShowHeader);
        Assert.Equal("Loading players 0 of 10", _vm.HeaderText);

        _vm.OnStats(Stats(1002u, LoadStage.GamesLoaded, History(1002u, [])));
        Assert.Equal("Loading players 1 of 10", _vm.HeaderText);

        _vm.OnStats(Stats(1001u, LoadStage.Complete, History(1001u, [])));
        foreach (var id in Enumerable.Range(1003, 8).Select(i => (uint)i))
        {
            _vm.OnStats(Stats(id, LoadStage.Complete, History(id, [])));
        }

        Assert.False(_vm.HeaderLoading);
        Assert.Equal(string.Empty, _vm.HeaderText);
        Assert.False(_vm.ShowHeader);
    }

    [Fact]
    public void Stats_reach_their_row()
    {
        _vm.OnRoster(SpectatorRoster());

        _vm.OnStats(Stats(2005u, LoadStage.Complete, History(2005u, [Game(1, true)]), booster: ScoreOf(65)));

        Assert.Equal(65, RowOf(2005u).Booster.Percent);
        Assert.Equal("1-0", RowOf(2005u).RecordText);
    }

    [Fact]
    public void Shows_steam_key_notice_in_own_match_without_key()
    {
        _vm.OnTrackerStatus(TrackerStatus.NeedsSteamKey);

        Assert.Equal("Add a Steam Web API key in Options to see players in your own matches", _vm.Notice);

        _vm.OnTrackerStatus(TrackerStatus.Ready);
        Assert.Null(_vm.Notice);
    }

    [Fact]
    public void Stratz_limit_gets_its_own_notice()
    {
        _settings.Apply(_settings.Current with { HistorySite = HistorySite.Stratz, StratzToken = "token" });
        _vm.OnRoster(SpectatorRoster());

        _vm.OnStats(Stats(2003u, history: History(2003u, [], provider: HistoryProvider.OpenDota) with { FallbackAfterLimit = true }));

        Assert.Equal("STRATZ limit reached, using OpenDota", _vm.Notice);
    }

    [Theory]
    [InlineData(TrackerStatus.SteamKeyRejected, "Steam rejected the Steam Web API key: check it in Options")]
    [InlineData(TrackerStatus.SteamLimited, "Steam limit reached for this key, retrying")]
    public void Steam_problem_in_own_match_gets_a_notice(TrackerStatus status, string notice)
    {
        _vm.OnTrackerStatus(status);

        Assert.Equal(notice, _vm.Notice);
    }

    [Fact]
    public void Steam_problem_while_loading_profiles_gets_a_notice()
    {
        _vm.OnRoster(SpectatorRoster());

        _vm.OnStats(Stats(2002u, history: History(2002u, [])) with { SteamIssue = SteamIssue.KeyRejected });

        Assert.Equal("Steam rejected the Steam Web API key: check it in Options", _vm.Notice);
    }

    [Fact]
    public void Opendota_daily_limit_notice_says_what_to_do()
    {
        _vm.OnRoster(SpectatorRoster());

        _vm.OnStats(Stats(2002u, LoadStage.Failed) with { ErrorKey = "error.dailyLimit", ErrorSource = "OpenDota" });

        Assert.Equal("OpenDota daily limit reached: add an OpenDota key in Options, or try again tomorrow", _vm.Notice);
    }

    [Fact]
    public void Stratz_fallback_notice_when_every_history_came_from_opendota()
    {
        _settings.Apply(_settings.Current with { HistorySite = HistorySite.Stratz, StratzToken = "token" });
        _vm.OnRoster(SpectatorRoster());

        _vm.OnStats(Stats(2002u, history: History(2002u, [], provider: HistoryProvider.OpenDota)));
        _vm.OnStats(Stats(2003u, history: History(2003u, [], provider: HistoryProvider.OpenDota)));

        Assert.Equal("STRATZ unavailable, using OpenDota", _vm.Notice);
    }

    [Fact]
    public void One_player_from_opendota_does_not_say_stratz_is_unavailable()
    {
        _settings.Apply(_settings.Current with { HistorySite = HistorySite.Stratz, StratzToken = "token", SteamApiKey = "K" });
        _vm.OnRoster(SpectatorRoster());

        _vm.OnStats(Stats(2002u, history: History(2002u, [], provider: HistoryProvider.Stratz)));
        _vm.OnStats(Stats(2003u, history: History(2003u, [], provider: HistoryProvider.OpenDota)));

        Assert.Null(_vm.Notice);
    }

    [Fact]
    public void Options_opens_with_the_example_ready_but_hidden_until_the_hotkey()
    {
        Assert.False(_vm.Visible);

        _vm.BeginOptionsPreview();
        Assert.False(_vm.Visible);
        Assert.Equal(10, _vm.LeftRows.Count + _vm.RightRows.Count);

        _vm.OnShowHotkey();
        Assert.True(_vm.Visible);
        Assert.True(_vm.ShowingSample);

        _vm.EndOptionsPreview();
        Assert.False(_vm.Visible);
        Assert.Empty(_vm.LeftRows);
        Assert.Empty(_vm.RightRows);
    }

    [Fact]
    public void Sample_players_carry_the_example_title()
    {
        Assert.False(_vm.ShowingSample);

        _vm.BeginOptionsPreview();
        Assert.True(_vm.ShowingSample);

        _vm.OnRoster(SpectatorRoster());
        Assert.False(_vm.ShowingSample);
    }

    [Fact]
    public void Taken_feed_port_is_the_first_notice()
    {
        _vm.OnTrackerStatus(TrackerStatus.NeedsSteamKey);

        _vm.OnFeedPortTaken(52790);

        Assert.Equal("Port 52790 is blocked by another program or by Windows: close that program and restart gcOverlay, or restart Windows", _vm.Notice);
    }

    [Fact]
    public void Sample_players_bring_no_notices_about_real_data()
    {
        _settings.Apply(_settings.Current with { StratzToken = "token" });

        _vm.BeginOptionsPreview();
        _settings.Apply(_settings.Current with { OpacityPercent = 60 });

        Assert.True(_vm.ShowingSample);
        Assert.Null(_vm.Notice);
    }

    [Fact]
    public void Sample_players_follow_games_to_analyze_while_options_is_open()
    {
        _vm.BeginOptionsPreview();
        Assert.Equal(10, _vm.LeftRows[0].Games.Count);

        _settings.Apply(_settings.Current with { GamesToAnalyze = 20 });

        Assert.Equal(20, _vm.LeftRows[0].Games.Count);
        Assert.True(_vm.ShowingSample);
    }

    [Fact]
    public void Example_title_goes_away_with_the_preview()
    {
        _vm.BeginOptionsPreview();
        _vm.EndOptionsPreview();

        Assert.False(_vm.ShowingSample);
    }

    [Fact]
    public void Hotkey_hides_and_shows_the_preview_while_options_are_open()
    {
        _vm.BeginOptionsPreview();

        _vm.OnShowHotkey();
        Assert.True(_vm.Visible);
        Assert.True(_vm.Clickable);

        _vm.OnShowHotkey();
        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Closing_options_puts_the_overlay_back_as_it_was_before()
    {
        _vm.BeginOptionsPreview();
        _vm.OnShowHotkey();

        _vm.EndOptionsPreview();

        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Overlay_that_let_clicks_through_does_so_again_after_options()
    {
        _vm.OnRoster(SpectatorRoster());
        Assert.True(_vm.Visible);
        Assert.False(_vm.Clickable);

        _vm.BeginOptionsPreview();
        _vm.OnShowHotkey();
        _vm.OnShowHotkey();
        _vm.EndOptionsPreview();

        Assert.True(_vm.Visible);
        Assert.False(_vm.Clickable);
    }

    [Fact]
    public void Options_preview_keeps_real_roster()
    {
        _vm.OnRoster(SpectatorRoster());
        _vm.OnEsc();

        _vm.BeginOptionsPreview();
        Assert.Contains(_vm.LeftRows, r => r.AccountId == 2001u);
        _vm.EndOptionsPreview();

        Assert.False(_vm.Visible);
        Assert.Contains(_vm.LeftRows, r => r.AccountId == 2001u);
    }

    [Fact]
    public void Drag_while_options_are_open_waits_for_save()
    {
        _vm.BeginOptionsPreview();

        _vm.OnDragged(0.3, 0.4);

        Assert.Equal((0.3, 0.4), (_settings.Current.OverlayLeft, _settings.Current.OverlayTop));
        Assert.Equal(0, _settings.Saves);
    }

    [Fact]
    public void Drag_without_options_is_saved_at_once()
    {
        _vm.OnShowHotkey();

        _vm.OnDragged(0.3, 0.4);

        Assert.Equal((0.3, 0.4), (_settings.Current.OverlayLeft, _settings.Current.OverlayTop));
        Assert.Equal(1, _settings.Saves);
    }

    [Fact]
    public void Size_and_opacity_follow_settings_live()
    {
        _settings.Apply(_settings.Current with { SizePercent = 125, OpacityPercent = 60 });

        Assert.Equal(1.25, _vm.Scale);
        Assert.Equal(0.6, _vm.OverlayOpacity);
    }

    [Fact]
    public void History_site_change_updates_match_links()
    {
        _vm.OnRoster(SpectatorRoster());
        _vm.OnStats(Stats(2002u, history: History(2002u, [Game(100, true)])));

        _settings.Apply(_settings.Current with { HistorySite = HistorySite.OpenDota });

        Assert.Equal("https://www.opendota.com/matches/100", RowOf(2002u).Games[0].LinkUrl);
    }

    [Fact]
    public void Match_ended_clears_rows()
    {
        _vm.OnRoster(SpectatorRoster());

        _vm.OnMatchEnded();

        Assert.Empty(_vm.LeftRows);
        Assert.Empty(_vm.RightRows);
        Assert.False(_vm.Visible);
    }

    [Fact]
    public void Language_switch_rewrites_notice_columns_header_and_rows()
    {
        var l = EnglishAndRussian();
        var vm = new OverlayViewModel(_settings, Heroes, l, new FakeTimeProvider(Now));
        vm.OnTrackerStatus(TrackerStatus.WaitingForPlayers);

        l.Use("ru");
        Assert.Equal("Игроки появятся сразу после пиков", vm.Notice);

        vm.OnRoster(new MatchRoster("8000000001", false, 3, [Player(1001u, team: 3, own: true), Player(1002u, team: 2, hero: null)]));
        vm.OnStats(Stats(1002u, history: History(1002u, [Game(1, true), Game(2, false)])));
        l.Use("en");
        Assert.Equal("Your team", vm.LeftTitle);

        l.Use("ru");

        Assert.Equal("Ваша команда", vm.LeftTitle);
        Assert.Equal("Противники", vm.RightTitle);
        Assert.Equal("Последние 2 игры", vm.RightRows.Single().LastGamesText);
        Assert.Equal("Герой появится около 0:30", vm.RightRows.Single().HeroText);
    }

    [Fact]
    public void Custom_game_without_players_gets_its_own_notice()
    {
        _vm.OnTrackerStatus(TrackerStatus.CustomGameNoPlayers);

        Assert.Equal("Event and custom games don't share their player list", _vm.Notice);
    }

    [Fact]
    public void Sample_party_gets_number_one_on_both_partners()
    {
        _vm.BeginOptionsPreview();

        var tagged = _vm.LeftRows.Concat(_vm.RightRows).Where(r => r.PartyText is not null).ToList();

        Assert.Equal(2, tagged.Count);
        Assert.All(tagged, r => Assert.Equal("party 1", r.PartyText));
    }

    [Fact]
    public void Spectating_without_a_steam_key_says_names_may_differ()
    {
        _vm.OnRoster(SpectatorRoster());

        Assert.Equal("Without a Steam key, some names may differ from Dota 2's scoreboard", _vm.Notice);
    }

    [Fact]
    public void Spectating_with_a_steam_key_needs_no_name_notice()
    {
        _settings.Apply(_settings.Current with { SteamApiKey = "K" });

        _vm.OnRoster(SpectatorRoster());

        Assert.Null(_vm.Notice);
    }

    [Fact]
    public void Adding_a_steam_key_while_spectating_clears_the_name_notice()
    {
        _vm.OnRoster(SpectatorRoster());

        _settings.Apply(_settings.Current with { SteamApiKey = "K" });

        Assert.Null(_vm.Notice);
    }

    [Fact]
    public void Opening_without_the_game_data_feed_says_how_to_install_it()
    {
        var feed = FeedStatus.NotInstalled;
        var vm = new OverlayViewModel(_settings, Heroes, English, new FakeTimeProvider(Now), () => feed);

        vm.OnShowHotkey();
        Assert.Equal("Game data feed isn't installed: install it in Options → Data sources, then restart Dota 2", vm.Notice);

        feed = FeedStatus.Installed;
        vm.BeginOptionsPreview();
        Assert.Null(vm.Notice);
        vm.EndOptionsPreview();
        Assert.True(vm.Visible);
        Assert.Null(vm.Notice);
    }

    [Fact]
    public void Missing_dota_folder_gets_the_same_feed_notice()
    {
        var vm = new OverlayViewModel(_settings, Heroes, English, new FakeTimeProvider(Now), () => FeedStatus.DotaNotFound);

        vm.OnShowHotkey();

        Assert.StartsWith("Game data feed isn't installed", vm.Notice);
    }

    [Fact]
    public void Installed_feed_and_known_players_get_no_feed_notice()
    {
        _vm.OnShowHotkey();
        Assert.Null(_vm.Notice);

        _settings.Apply(_settings.Current with { SteamApiKey = "K" });
        var vm = new OverlayViewModel(_settings, Heroes, English, new FakeTimeProvider(Now), () => FeedStatus.NotInstalled);
        vm.OnTrackerStatus(TrackerStatus.Ready);
        vm.OnRoster(SpectatorRoster());
        vm.OnShowHotkey();

        Assert.Null(vm.Notice);
    }
}
