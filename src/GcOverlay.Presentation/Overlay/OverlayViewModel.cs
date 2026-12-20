using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Match;
using GcOverlay.Core.Settings;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Steam;

namespace GcOverlay.Presentation.Overlay;

/// <summary>
/// The overlay panel: two columns of player rows, the header, notices, and the rules for showing, hiding and catching
/// clicks (design 6.4). The window only renders this state and feeds in input.
/// </summary>
public sealed partial class OverlayViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly HeroCatalog _heroes;
    private readonly ILocalizer _l;
    private readonly TimeProvider _time;
    private readonly Dictionary<uint, PlayerRowViewModel> _rows = [];
    private readonly Dictionary<uint, PlayerStats> _stats = [];
    private MatchRoster? _roster;
    private TrackerStatus _status = TrackerStatus.Idle;
    private int? _feedPortTaken;
    private bool _openedByHotkey;
    private bool _autoShown;
    private bool _autoShowDone;
    private bool _detailsHeld;
    private bool _cursorOver;
    private PlayerRowViewModel? _heldRow;
    private PlayerRowViewModel? _clickedRow;
    private bool _previewing;
    private bool _visibleBeforePreview;
    private bool _openedByHotkeyBeforePreview;
    private bool _autoShownBeforePreview;

    public OverlayViewModel(ISettingsService settings, HeroCatalog heroes, ILocalizer l, TimeProvider time)
    {
        _settings = settings;
        _heroes = heroes;
        _l = l;
        _time = time;
        LeftTitle = l.Get(StringKeys.ColumnYourTeam);
        RightTitle = l.Get(StringKeys.ColumnEnemies);
        HeaderText = string.Empty;
        ApplySettings(settings.Current);
        UpdateHeader();
        settings.Changed += (previous, next) => OnSettingsChanged(next, previous);
        l.LanguageChanged += OnLanguageChanged;
    }

    [ObservableProperty]
    public partial bool Visible { get; set; }

    /// <summary>True while the rows are sample players (options preview without a match); shows the "example" title.</summary>
    [ObservableProperty]
    public partial bool ShowingSample { get; set; }

    [ObservableProperty]
    public partial bool Clickable { get; set; }

    [ObservableProperty]
    public partial string LeftTitle { get; set; }

    [ObservableProperty]
    public partial string RightTitle { get; set; }

    public ObservableCollection<PlayerRowViewModel> LeftRows { get; } = [];

    public ObservableCollection<PlayerRowViewModel> RightRows { get; } = [];

    [ObservableProperty]
    public partial string HeaderText { get; set; }

    [ObservableProperty]
    public partial bool HeaderLoading { get; set; }

    [ObservableProperty]
    public partial PlayerRowViewModel? DetailsRow { get; set; }

    [ObservableProperty]
    public partial string? Notice { get; set; }

    [ObservableProperty]
    public partial double Scale { get; set; }

    [ObservableProperty]
    public partial double OverlayOpacity { get; set; }

    /// <summary>
    /// Shows or hides the overlay. While Options is open it hides and shows the preview too; closing Options then puts
    /// the overlay back as it was before (owner, 2026-12-20).
    /// </summary>
    public void OnShowHotkey()
    {
        if (Visible)
        {
            Hide();
        }
        else
        {
            Visible = true;
            _openedByHotkey = true;
            UpdateClickable();
        }
    }

    public void OnEsc()
    {
        if (Visible && !_previewing)
        {
            Hide();
        }
    }

    [RelayCommand]
    private void Close() => Hide();

    /// <summary>
    /// Details key state and what the cursor is over, about 30 times a second. The list opens for the first row the
    /// cursor is on while the key is held and stays with that row until the key is released, so the mouse can cross
    /// other rows to reach the list (owner, 2026-12-20).
    /// </summary>
    public void OnDetails(bool held, PlayerRowViewModel? rowUnderCursor, bool cursorOverOverlay)
    {
        _detailsHeld = held;
        _cursorOver = cursorOverOverlay;
        if (!held || !Visible)
        {
            _heldRow = null;
        }
        else if (_heldRow is null && rowUnderCursor is not null)
        {
            _heldRow = rowUnderCursor;
        }

        UpdateDetails();
        UpdateClickable();
    }

    /// <summary>
    /// A click on the overlay (owner, 2026-12-20): on a row it opens that row's list, or closes it if it is the open
    /// one; on another row it switches; anywhere else on the overlay (<paramref name="row"/> null) it closes.
    /// </summary>
    public void OnRowClicked(PlayerRowViewModel? row)
    {
        _clickedRow = row is null || ReferenceEquals(row, _clickedRow) ? null : row;
        UpdateDetails();
    }

    /// <summary>A click outside the overlay and its list closes a list opened by a click.</summary>
    public void OnClickedOutside()
    {
        _clickedRow = null;
        UpdateDetails();
    }

    /// <summary>True while a list opened by a click is showing; the window then watches for clicks elsewhere.</summary>
    public bool HasClickedList => _clickedRow is not null && ReferenceEquals(DetailsRow, _clickedRow);

    /// <summary>The held details key wins while it is down; otherwise the clicked row, if any.</summary>
    private void UpdateDetails() => DetailsRow = Visible ? _heldRow ?? _clickedRow : null;

    /// <summary>
    /// "Show automatically in loaded match": opens once the match is loaded (hero selection or later, own or spectated)
    /// and stays open until the user closes it or the match ends. In an own match the rows come after picks; until
    /// then the overlay says so, then shows each player's loading progress.
    /// </summary>
    public void OnPhase(MatchPhase phase, int? clock)
    {
        if (phase is MatchPhase.HeroSelection or MatchPhase.StrategyTime or MatchPhase.PreGame or MatchPhase.InProgress)
        {
            AutoShow();
        }
    }

    public void OnRoster(MatchRoster roster)
    {
        if (ShowingSample || (_roster is not null && _roster.MatchId != roster.MatchId))
        {
            ClearRows();
        }

        // Only a different match starts a new auto-show; the first roster of a match often arrives after strategy
        // time already showed (and the user maybe closed) the overlay. OnMatchEnded resets it too.
        if (_roster is not null && _roster.MatchId != roster.MatchId)
        {
            _autoShowDone = false;
        }

        _roster = roster;
        foreach (var player in roster.Players)
        {
            if (_rows.TryGetValue(player.AccountId, out var row))
            {
                row.UpdatePlayer(player);
            }
            else
            {
                _rows[player.AccountId] = new PlayerRowViewModel(player, _heroes, _l, _time);
            }
        }

        LayoutColumns();
        UpdateHeader();
        UpdateNotice();
        if (roster.IsSpectating)
        {
            AutoShow();
        }
    }

    public void OnStats(PlayerStats stats)
    {
        if (!_rows.TryGetValue(stats.AccountId, out var row))
        {
            return;
        }

        _stats[stats.AccountId] = stats;
        row.Update(stats, _settings.Current.HistorySite, Names());
        UpdateHeader();
        UpdateNotice();
    }

    /// <summary>The game data feed could not listen: another program has its port. Nothing works until that is fixed.</summary>
    public void OnFeedPortTaken(int port)
    {
        _feedPortTaken = port;
        UpdateNotice();
    }

    public void OnTrackerStatus(TrackerStatus status)
    {
        _status = status;
        UpdateNotice();
    }

    public void OnMatchEnded()
    {
        ClearRows();
        _roster = null;
        _autoShowDone = false;
        if (_autoShown && !_previewing)
        {
            Hide();
        }

        UpdateHeader();
        UpdateNotice();
    }

    /// <summary>
    /// The user dropped the overlay at a new spot (fractions of the work area). With the options window open it waits
    /// for Save or Cancel there; otherwise it is kept at once.
    /// </summary>
    public void OnDragged(double left, double top)
    {
        _settings.Apply(_settings.Current with { OverlayLeft = left, OverlayTop = top });
        if (!_previewing)
        {
            _settings.Save();
        }
    }

    /// <summary>While the options window is open the overlay stays visible, with sample players if there is no match.</summary>
    public void BeginOptionsPreview()
    {
        if (_previewing)
        {
            return;
        }

        _previewing = true;
        _visibleBeforePreview = Visible;
        _openedByHotkeyBeforePreview = _openedByHotkey;
        _autoShownBeforePreview = _autoShown;
        if (_roster is null)
        {
            ShowSamples();
        }

        Visible = true;
        UpdateClickable();
    }

    public void EndOptionsPreview()
    {
        if (!_previewing)
        {
            return;
        }

        _previewing = false;
        if (ShowingSample)
        {
            ClearRows();
            UpdateHeader();
            UpdateNotice();
        }

        Visible = _visibleBeforePreview;
        _openedByHotkey = _openedByHotkeyBeforePreview;
        _autoShown = _autoShownBeforePreview;
        UpdateClickable();
    }

    /// <summary>Called once a second: refreshes the rows' retry countdowns.</summary>
    public void Tick()
    {
        foreach (var row in _rows.Values)
        {
            row.Tick();
        }
    }

    private void AutoShow()
    {
        if (_autoShowDone || !_settings.Current.AutoShow)
        {
            return;
        }

        _autoShowDone = true;
        if (!Visible)
        {
            Visible = true;
            _autoShown = true;
            _openedByHotkey = false;
            UpdateClickable();
        }
    }

    private void Hide()
    {
        Visible = false;
        _openedByHotkey = false;
        _autoShown = false;
        _heldRow = null;
        _clickedRow = null;
        DetailsRow = null;
        UpdateClickable();
    }

    private void UpdateClickable() => Clickable = Visible && (_openedByHotkey || _previewing || (_detailsHeld && _cursorOver));

    private void ShowSamples()
    {
        ClearRows();
        ShowingSample = true;
        foreach (var player in SamplePlayers.Roster.Players)
        {
            _rows[player.AccountId] = new PlayerRowViewModel(player, _heroes, _l, _time);
        }

        var names = SamplePlayers.Roster.Players.ToDictionary(p => p.AccountId, p => p.Name);
        foreach (var stats in SamplePlayers.Stats(_time.GetUtcNow(), _settings.Current.GamesToAnalyze))
        {
            _stats[stats.AccountId] = stats;
            _rows[stats.AccountId].Update(stats, _settings.Current.HistorySite, names);
        }

        LayoutColumns(SamplePlayers.Roster);
        UpdateHeader();
        UpdateNotice();
    }

    private void ClearRows()
    {
        _rows.Clear();
        _stats.Clear();
        ShowingSample = false;
        _heldRow = null;
        _clickedRow = null;
        DetailsRow = null;
        LeftRows.Clear();
        RightRows.Clear();
    }

    private void LayoutColumns(MatchRoster? roster = null)
    {
        roster ??= _roster;
        if (roster is null)
        {
            return;
        }

        var leftTeam = roster.IsSpectating ? 2 : roster.OwnTeam ?? 2;
        LeftTitle = _l.Get(roster.IsSpectating ? StringKeys.ColumnRadiant : StringKeys.ColumnYourTeam);
        RightTitle = _l.Get(roster.IsSpectating ? StringKeys.ColumnDire : StringKeys.ColumnEnemies);
        Fill(LeftRows, _rows.Values.Where(r => r.Team == leftTeam));
        Fill(RightRows, _rows.Values.Where(r => r.Team != leftTeam));
    }

    private static void Fill(ObservableCollection<PlayerRowViewModel> target, IEnumerable<PlayerRowViewModel> rows)
    {
        var ordered = rows.OrderBy(r => r.Slot).ToList();
        if (target.SequenceEqual(ordered))
        {
            return;
        }

        target.Clear();
        foreach (var row in ordered)
        {
            target.Add(row);
        }
    }

    private void UpdateHeader()
    {
        var others = _rows.Values.Where(r => !r.IsOwn).ToList();
        var done = others.Count(r => _stats.GetValueOrDefault(r.AccountId) is { } s
            && (s.History is not null || s is { Stage: LoadStage.Failed, RetryAt: null }));
        HeaderLoading = others.Count > 0 && done < others.Count;
        HeaderText = HeaderLoading
            ? _l.Get(StringKeys.HeaderLoadingPlayers, done, others.Count)
            : _l.Get(StringKeys.HeaderLastGames, _settings.Current.GamesToAnalyze);
    }

    private void UpdateNotice()
    {
        // Sample players are not real data: no notices about them (they would sit under the "example only" title).
        if (ShowingSample)
        {
            Notice = null;
            return;
        }

        var current = _settings.Current;
        var stratzExpected = HistorySourcePolicy.Resolve(current.HistorySite, current.StratzToken.Length > 0).Provider == HistoryProvider.Stratz;
        var steamIssue = _stats.Values.Select(s => s.SteamIssue).FirstOrDefault(i => i != SteamIssue.None);
        var daily = _stats.Values.FirstOrDefault(s => s.ErrorKey == StringKeys.ErrorDailyLimit);
        var fellBack = _stats.Values.Where(s => s.History?.Provider == HistoryProvider.OpenDota).Select(s => s.History!).ToList();
        // A STRATZ outage fails the whole batch, so every player comes from OpenDota. One player alone from OpenDota
        // (STRATZ gave nothing for them) doesn't mean STRATZ is down; a limit is still worth saying.
        var stratzDown = fellBack.Count > 0 && fellBack.Count == _stats.Values.Count(s => s.History is not null);

        // Most important first: what blocks everything, then what the user can fix, then passing states.
        Notice = _status switch
        {
            _ when _feedPortTaken is { } port => _l.Get(StringKeys.NoticeFeedPortTaken, port),
            TrackerStatus.NeedsSteamKey => _l.Get(StringKeys.NoticeNeedsSteamKey),
            TrackerStatus.SteamKeyRejected => _l.Get(StringKeys.NoticeSteamKeyRejected),
            _ when steamIssue == SteamIssue.KeyRejected => _l.Get(StringKeys.NoticeSteamKeyRejected),
            TrackerStatus.SteamLimited => _l.Get(StringKeys.NoticeSteamLimited),
            _ when steamIssue == SteamIssue.Limited => _l.Get(StringKeys.NoticeSteamLimited),
            _ when daily is not null => _l.Get(StringKeys.NoticeDailyLimit, daily.ErrorSource ?? string.Empty),
            _ when stratzExpected && fellBack.Any(h => h.FallbackAfterLimit) => _l.Get(StringKeys.NoticeStratzLimited),
            _ when stratzExpected && stratzDown => _l.Get(StringKeys.NoticeStratzFallback),
            TrackerStatus.WaitingForPlayers when _rows.Count == 0 => _l.Get(StringKeys.NoticeWaitingForPlayers),
            _ => null,
        };
    }

    /// <summary>Everything the overlay wrote itself is written again in the new language (the XAML texts follow on their own).</summary>
    private void OnLanguageChanged()
    {
        if (_roster is not null)
        {
            foreach (var player in _roster.Players)
            {
                if (_rows.TryGetValue(player.AccountId, out var row))
                {
                    row.UpdatePlayer(player);
                }
            }
        }

        LayoutColumns();
        OnSettingsChanged(_settings.Current);
    }

    private void OnSettingsChanged(AppSettings next, AppSettings? previous = null)
    {
        ApplySettings(next);
        if (ShowingSample && previous is not null && previous.GamesToAnalyze != next.GamesToAnalyze)
        {
            // The preview shows as many sample games as the setting says (owner, 2026-12-21).
            ShowSamples();
            return;
        }

        var names = Names();
        foreach (var (id, stats) in _stats)
        {
            _rows[id].Update(stats, next.HistorySite, names);
        }

        UpdateHeader();
        UpdateNotice();
    }

    private void ApplySettings(AppSettings settings)
    {
        Scale = settings.SizePercent / 100.0;
        OverlayOpacity = settings.OpacityPercent / 100.0;
    }

    private Dictionary<uint, string> Names() => _rows.Values.ToDictionary(r => r.AccountId, r => r.Nickname);
}
