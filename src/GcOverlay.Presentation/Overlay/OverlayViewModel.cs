using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Match;
using GcOverlay.Core.Settings;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Steam;

namespace GcOverlay.Presentation.Overlay;

public sealed partial class OverlayViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly HeroCatalog _heroes;
    private readonly ILocalizer _l;
    private readonly TimeProvider _time;
    private readonly Func<FeedStatus>? _feedStatus;
    private readonly Dictionary<uint, PlayerRowViewModel> _rows = [];
    private readonly Dictionary<uint, PlayerStats> _stats = [];
    private MatchRoster? _roster;
    private TrackerStatus _status = TrackerStatus.Idle;
    private int? _feedPortTaken;
    private bool _feedMissing;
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

    public OverlayViewModel(ISettingsService settings, HeroCatalog heroes, ILocalizer l, TimeProvider time, Func<FeedStatus>? feedStatus = null)
    {
        _settings = settings;
        _heroes = heroes;
        _l = l;
        _time = time;
        _feedStatus = feedStatus;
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHeader))]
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
    [NotifyPropertyChangedFor(nameof(ShowHeader))]
    public partial bool HeaderLoading { get; set; }

    [ObservableProperty]
    public partial PlayerRowViewModel? DetailsRow { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHeader))]
    public partial string? Notice { get; set; }

    public bool ShowHeader => HeaderLoading || ShowingSample || Notice is not null;

    [ObservableProperty]
    public partial double Scale { get; set; }

    [ObservableProperty]
    public partial double OverlayOpacity { get; set; }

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
            CheckFeed();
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

    public void OnRowClicked(PlayerRowViewModel? row)
    {
        _clickedRow = row is null || ReferenceEquals(row, _clickedRow) ? null : row;
        UpdateDetails();
    }

    public void OnClickedOutside()
    {
        _clickedRow = null;
        UpdateDetails();
    }

    public bool HasClickedList => _clickedRow is not null && ReferenceEquals(DetailsRow, _clickedRow);

    private void UpdateDetails() => DetailsRow = Visible ? _heldRow ?? _clickedRow : null;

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
        RenumberParties();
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
        RenumberParties();
        UpdateHeader();
        UpdateNotice();
    }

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

    public void OnDragged(double left, double top)
    {
        _settings.Apply(_settings.Current with { OverlayLeft = left, OverlayTop = top });
        if (!_previewing)
        {
            _settings.Save();
        }
    }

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
        CheckFeed();
    }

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
        RenumberParties();
        UpdateHeader();
        UpdateNotice();
    }

    private void RenumberParties()
    {
        var ordered = LeftRows.Concat(RightRows).Select(r => (r.AccountId, r.Team)).ToList();
        var numbers = PartyGroups.Number(ordered, _stats.Values.SelectMany(s => s.Party));
        foreach (var row in LeftRows.Concat(RightRows))
        {
            int? number = numbers.TryGetValue(row.AccountId, out var n) ? n : null;
            var partners = number is null
                ? []
                : LeftRows.Concat(RightRows)
                    .Where(other => other != row && numbers.TryGetValue(other.AccountId, out var m) && m == number)
                    .Select(other => other.Nickname)
                    .ToList();
            row.SetParty(number, partners);
        }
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
        var players = _rows.Values.ToList();
        var done = players.Count(r => _stats.GetValueOrDefault(r.AccountId) is { } s
            && (s.History is not null || s is { Stage: LoadStage.Failed, RetryAt: null }));
        HeaderLoading = players.Count > 0 && done < players.Count;
        HeaderText = HeaderLoading
            ? _l.Get(StringKeys.HeaderLoadingPlayers, done, players.Count)
            : string.Empty;
    }

    private void CheckFeed()
    {
        _feedMissing = _feedStatus is not null && _feedStatus() != FeedStatus.Installed;
        UpdateNotice();
    }

    private void UpdateNotice()
    {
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
        var stratzDown = fellBack.Count > 0 && fellBack.Count == _stats.Values.Count(s => s.History is not null);

        Notice = _status switch
        {
            _ when _feedPortTaken is { } port => _l.Get(StringKeys.NoticeFeedPortTaken, port),
            TrackerStatus.Idle when _feedMissing && _rows.Count == 0 => _l.Get(StringKeys.NoticeFeedNotInstalled),
            TrackerStatus.NeedsSteamKey => _l.Get(StringKeys.NoticeNeedsSteamKey),
            TrackerStatus.SteamKeyRejected => _l.Get(StringKeys.NoticeSteamKeyRejected),
            _ when steamIssue == SteamIssue.KeyRejected => _l.Get(StringKeys.NoticeSteamKeyRejected),
            TrackerStatus.SteamLimited => _l.Get(StringKeys.NoticeSteamLimited),
            _ when steamIssue == SteamIssue.Limited => _l.Get(StringKeys.NoticeSteamLimited),
            _ when daily is not null => _l.Get(StringKeys.NoticeDailyLimit, daily.ErrorSource ?? string.Empty),
            _ when stratzExpected && fellBack.Any(h => h.FallbackAfterLimit) => _l.Get(StringKeys.NoticeStratzLimited),
            _ when stratzExpected && stratzDown => _l.Get(StringKeys.NoticeStratzFallback),
            _ when _roster is { IsSpectating: true } && current.SteamApiKey.Length == 0 => _l.Get(StringKeys.NoticeSpectatingNoSteamKey),
            TrackerStatus.WaitingForPlayers when _rows.Count == 0 => _l.Get(StringKeys.NoticeWaitingForPlayers),
            TrackerStatus.CustomGameNoPlayers when _rows.Count == 0 => _l.Get(StringKeys.NoticeCustomGameNoPlayers),
            _ => null,
        };
    }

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
