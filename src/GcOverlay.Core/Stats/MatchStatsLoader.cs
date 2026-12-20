using System.Collections.Concurrent;
using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats.OpenDota;
using GcOverlay.Core.Steam;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Stats;

/// <summary>
/// Loads everything for one roster and reports each player's progress (design 6.4, loading stages):
/// Known → GamesLoaded (games and booster score) → Complete (carried score and party links). Failed players retry
/// on their own, up to 5 times, without holding back the others. Cancelling stops all work and all reports.
/// </summary>
public sealed class MatchStatsLoader
{
    private const int MaxRetries = 5;
    private const int SteamParallel = 4;
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(30);

    private readonly IHistoryClientFactory _factory;
    private readonly ISteamWebApi _steam;
    private readonly IOpenDotaApi _openDota;
    private readonly BoosterScorer _booster;
    private readonly CarriedScorer _carried;
    private readonly PlayerDataCache _cache;
    private readonly TimeProvider _time;
    private readonly ILogger<MatchStatsLoader> _logger;

    public MatchStatsLoader(
        IHistoryClientFactory factory,
        ISteamWebApi steam,
        IOpenDotaApi openDota,
        BoosterScorer booster,
        CarriedScorer carried,
        PlayerDataCache cache,
        TimeProvider time,
        ILogger<MatchStatsLoader> logger)
    {
        _factory = factory;
        _steam = steam;
        _openDota = openDota;
        _booster = booster;
        _carried = carried;
        _cache = cache;
        _time = time;
        _logger = logger;
    }

    public Task LoadAsync(LoadRequest request, IProgress<PlayerStats> progress, CancellationToken ct) =>
        new Run(this, request, progress, ct).ExecuteAsync();

    /// <summary>The state of one load. All state changes and reports happen under <see cref="_gate"/>.</summary>
    private sealed class Run
    {
        private readonly MatchStatsLoader _owner;
        private readonly LoadRequest _request;
        private readonly IProgress<PlayerStats> _progress;
        private readonly CancellationToken _ct;
        private readonly HistorySource _source;
        private readonly IReadOnlyList<uint> _ids;
        private readonly uint? _ownId;
        private readonly Dictionary<uint, string> _names;
        private readonly Lock _gate = new();
        private readonly Dictionary<uint, PlayerStats> _stats = [];
        private readonly Dictionary<uint, PlayerHistory> _histories = [];
        private readonly ConcurrentDictionary<uint, SteamFacts> _steamFacts = new();
        private SteamIssue _steamIssue;
        private readonly Dictionary<uint, IReadOnlyList<Peer>> _peers = [];
        private readonly List<Task> _retries = [];
        private IHistoryClient? _client;
        private bool _firstRoundDone;

        public Run(MatchStatsLoader owner, LoadRequest request, IProgress<PlayerStats> progress, CancellationToken ct)
        {
            _owner = owner;
            _request = request;
            _progress = progress;
            _ct = ct;
            _source = HistorySourcePolicy.Resolve(request.Site, request.HasStratzToken);
            _ids = request.Roster.Players.Select(p => p.AccountId).ToList();
            _ownId = request.Roster.Players.FirstOrDefault(p => p.IsOwn)?.AccountId;
            _names = request.Roster.Players.ToDictionary(p => p.AccountId, p => p.Name);
        }

        private IHistoryClient Client => _client ??= _owner._factory.Create(_source);

        public async Task ExecuteAsync()
        {
            foreach (var id in _ids)
            {
                Set(id, _ => PlayerStats.Known(id));
            }

            var steamTask = LoadSteamAsync();
            await LoadHistoriesAsync().ConfigureAwait(false);
            await steamTask.ConfigureAwait(false);
            RescoreAll();
            await LoadPeersIfNeededAsync().ConfigureAwait(false);
            FinishRound();

            Task[] retries;
            lock (_gate)
            {
                retries = [.. _retries];
            }

            await Task.WhenAll(retries).ConfigureAwait(false);
        }

        private async Task LoadHistoriesAsync()
        {
            var missing = new List<uint>();
            foreach (var id in _ids)
            {
                if (_owner._cache.TryGetHistory(_source.Provider, id, _request.Games, out var cached))
                {
                    OnHistory(id, cached);
                }
                else
                {
                    missing.Add(id);
                }
            }

            if (missing.Count == 0)
            {
                return;
            }

            await foreach (var result in Client.GetHistoriesAsync(missing, _request.Games, _ct).ConfigureAwait(false))
            {
                Accept(result, attempt: 0);
            }
        }

        private void Accept(HistoryResult result, int attempt)
        {
            if (result.History is { } history)
            {
                _owner._cache.PutHistory(_source.Provider, result.AccountId, _request.Games, history);
                OnHistory(result.AccountId, history);
                return;
            }

            var error = result.Error ?? new StatsApiException("No history returned.", null);
            if (attempt == 0)
            {
                lock (_gate)
                {
                    _retries.Add(RetryAsync(result.AccountId, error));
                }
            }
        }

        private async Task RetryAsync(uint id, Exception error)
        {
            for (var attempt = 1; ; attempt++)
            {
                if (attempt > MaxRetries || error is RateLimitedException { Daily: true })
                {
                    _owner._logger.LogInformation("Giving up on games for {AccountId}: {Message}", id, error.Message);
                    Set(id, s => s with { Stage = LoadStage.Failed, ErrorKey = ErrorKey(error), ErrorSource = ErrorSource(error), RetryAt = null });
                    return;
                }

                var delay = error is RateLimitedException limited ? limited.RetryAfter : DefaultRetryAfter;
                var retryAt = _owner._time.GetUtcNow() + delay;
                var wait = Task.Delay(delay, _owner._time, _ct);
                Set(id, s => s with { Stage = LoadStage.Failed, ErrorKey = ErrorKey(error), ErrorSource = ErrorSource(error), RetryAt = retryAt });
                await wait.ConfigureAwait(false);

                HistoryResult? result = null;
                await foreach (var r in Client.GetHistoriesAsync([id], _request.Games, _ct).ConfigureAwait(false))
                {
                    result = r;
                }

                if (result?.History is not null)
                {
                    Accept(result, attempt);
                    return;
                }

                error = result?.Error ?? new StatsApiException("No history returned.", null);
            }
        }

        private void OnHistory(uint id, PlayerHistory history)
        {
            lock (_gate)
            {
                _histories[id] = history;
                if (_firstRoundDone)
                {
                    FinishRound();
                    return;
                }

                Set(id, s => s with
                {
                    Stage = LoadStage.GamesLoaded,
                    History = history,
                    Booster = BoosterOf(id, []),
                    ErrorKey = null,
                    ErrorSource = null,
                    RetryAt = null,
                });
            }
        }

        private async Task LoadSteamAsync()
        {
            if (!_owner._steam.HasKey)
            {
                return;
            }

            var needed = new List<uint>();
            foreach (var id in _ids)
            {
                if (_owner._cache.TryGetSteam(id, out var cached))
                {
                    _steamFacts[id] = cached;
                }
                else
                {
                    needed.Add(id);
                }
            }

            if (needed.Count == 0)
            {
                return;
            }

            IReadOnlyList<PlayerSummary> summaries;
            try
            {
                summaries = await _owner._steam.GetPlayerSummariesAsync(needed.Select(SteamIds.FromAccountId).ToList(), _ct).ConfigureAwait(false);
            }
            catch (SteamApiException e)
            {
                // Unknown, not "hidden": no Steam facts for these players and nothing cached, so the next load retries.
                _owner._logger.LogInformation("Steam summaries failed: {Message}", e.Message);
                _steamIssue = SteamIssues.Of(e);
                return;
            }

            var byId = summaries.ToDictionary(s => SteamIds.ToAccountId(s.SteamId64));
            var gate = new SemaphoreSlim(SteamParallel);
            await Task.WhenAll(needed.Select(async id =>
            {
                var summary = byId.GetValueOrDefault(id);
                var facts = new SteamFacts(
                    summary?.CommunityVisibilityState == 3,
                    summary?.TimeCreated is { } created ? DateTimeOffset.FromUnixTimeSeconds(created) : null,
                    null, null, null, null);
                var complete = true;
                if (id != _ownId)
                {
                    await gate.WaitAsync(_ct).ConfigureAwait(false);
                    try
                    {
                        (facts, complete) = await AddProfileFactsAsync(id, facts).ConfigureAwait(false);
                    }
                    finally
                    {
                        gate.Release();
                    }
                }

                _steamFacts[id] = facts;
                if (complete)
                {
                    _owner._cache.PutSteam(id, facts);
                }
            })).ConfigureAwait(false);
        }

        /// <summary>Adds level, games and friends. <c>Complete</c> is false when a call failed (then the facts are not cached).</summary>
        private async Task<(SteamFacts Facts, bool Complete)> AddProfileFactsAsync(uint id, SteamFacts facts)
        {
            var steamId = SteamIds.FromAccountId(id);
            var level = await Try(() => _owner._steam.GetSteamLevelAsync(steamId, _ct)).ConfigureAwait(false);
            var games = await Try(() => _owner._steam.GetOwnedGamesAsync(steamId, _ct)).ConfigureAwait(false);
            var friends = await Try(() => _owner._steam.GetFriendCountAsync(steamId, _ct)).ConfigureAwait(false);
            var withFacts = facts with
            {
                Level = level.Value,
                GameCount = games.Value?.GameCount,
                DotaHours = games.Value?.DotaMinutes / 60,
                FriendCount = friends.Value,
            };
            return (withFacts, level.Ok && games.Ok && friends.Ok);
        }

        private async Task<(T? Value, bool Ok)> Try<T>(Func<Task<T?>> call)
        {
            try
            {
                return (await call().ConfigureAwait(false), true);
            }
            catch (SteamApiException e)
            {
                _owner._logger.LogDebug("Steam profile call failed: {Message}", e.Message);
                return (default, false);
            }
        }

        private async Task LoadPeersIfNeededAsync()
        {
            uint[] publicIds;
            lock (_gate)
            {
                if (_histories.Values.All(h => h.IsMatchDataPublic))
                {
                    return;
                }

                publicIds = [.. _histories.Values.Where(h => h.IsMatchDataPublic).Select(h => h.AccountId)];
            }

            async Task<(uint Id, IReadOnlyList<Peer> Peers)> PeersOf(uint id)
            {
                if (_owner._cache.TryGetPeers(id, _request.Games, out var cached))
                {
                    return (id, cached);
                }

                try
                {
                    var peers = await _owner._openDota.GetPeersAsync(id, _request.Games, _ct).ConfigureAwait(false);
                    _owner._cache.PutPeers(id, _request.Games, peers);
                    return (id, peers);
                }
                catch (StatsApiException e)
                {
                    _owner._logger.LogDebug("Peers for {AccountId} failed: {Message}", id, e.Message);
                    return (id, []);
                }
            }

            var lists = await Task.WhenAll(publicIds.Select(PeersOf)).ConfigureAwait(false);

            lock (_gate)
            {
                foreach (var (id, peers) in lists)
                {
                    _peers[id] = peers;
                }
            }
        }

        /// <summary>Puts Steam facts on every row and re-scores boosters with them (they may arrive after the games).</summary>
        private void RescoreAll()
        {
            lock (_gate)
            {
                foreach (var id in _ids)
                {
                    Set(id, s => s with
                    {
                        Steam = _steamFacts.GetValueOrDefault(id),
                        SteamIssue = _steamIssue,
                        Booster = _histories.ContainsKey(id) ? BoosterOf(id, []) : s.Booster,
                    });
                }
            }
        }

        /// <summary>Party links, boosters with links, then carried scores, for every player loaded so far.</summary>
        private void FinishRound()
        {
            lock (_gate)
            {
                _firstRoundDone = true;
                var links = PartyDetector.Find(_histories, _peers);
                var boosters = _histories.Keys
                    .Where(id => id != _ownId)
                    .ToDictionary(id => id, id => BoosterOf(id, links)!);
                foreach (var id in _histories.Keys)
                {
                    var isOwn = id == _ownId;
                    Set(id, s => s with
                    {
                        Stage = LoadStage.Complete,
                        History = _histories[id],
                        Steam = _steamFacts.GetValueOrDefault(id),
                        SteamIssue = _steamIssue,
                        Booster = isOwn ? null : boosters[id],
                        Carried = isOwn ? null : _owner._carried.Score(id, _histories[id], links, boosters, _names),
                        Party = links.Where(l => l.Involves(id)).ToList(),
                        ErrorKey = null,
                        ErrorSource = null,
                        RetryAt = null,
                    });
                }
            }
        }

        private Score? BoosterOf(uint id, IReadOnlyList<PartyLink> links)
        {
            if (id == _ownId)
            {
                return null;
            }

            var toPublic = links
                .Where(l => l.Involves(id) && _histories.TryGetValue(l.Other(id), out var other) && other.IsMatchDataPublic)
                .ToList();
            return _owner._booster.Score(id, _histories.GetValueOrDefault(id), _steamFacts.GetValueOrDefault(id), toPublic, _names);
        }

        private void Set(uint id, Func<PlayerStats, PlayerStats> change)
        {
            lock (_gate)
            {
                _ct.ThrowIfCancellationRequested();
                var next = change(_stats.GetValueOrDefault(id) ?? PlayerStats.Known(id));
                _stats[id] = next;
                _progress.Report(next);
            }
        }

        private static string ErrorKey(Exception error) => error switch
        {
            RateLimitedException { Daily: true } => "error.dailyLimit",
            RateLimitedException => "error.rateLimited",
            _ => "error.loadFailed",
        };

        private static string? ErrorSource(Exception error) => (error as RateLimitedException)?.Service;
    }
}
