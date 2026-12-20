using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Stats;

/// <summary>
/// Uses <paramref name="primary"/> (STRATZ) and, when it fails for the whole batch, sends the same request to
/// <paramref name="fallback"/> (OpenDota). Each history's own <see cref="PlayerHistory.Provider"/> tells which one
/// supplied it; <see cref="Provider"/> always names the primary.
/// </summary>
public sealed class FallbackHistoryClient(IHistoryClient primary, IHistoryClient fallback, ILogger<FallbackHistoryClient> logger) : IHistoryClient
{
    private bool _loggedFallback;

    public HistoryProvider Provider => primary.Provider;

    public async IAsyncEnumerable<HistoryResult> GetHistoriesAsync(
        IReadOnlyList<uint> accountIds, int games, [EnumeratorCancellation] CancellationToken ct)
    {
        var (results, failure) = await TryPrimaryAsync(accountIds, games, ct).ConfigureAwait(false);
        var wholeBatchFailed = failure is not null || (results.Count > 0 && results.All(r => r.Error is not null));
        if (!wholeBatchFailed)
        {
            foreach (var result in results)
            {
                yield return result;
            }

            yield break;
        }

        var cause = failure ?? results[0].Error!;
        var reason = cause.Message;
        var limited = cause is RateLimitedException;
        if (!_loggedFallback)
        {
            logger.LogWarning("{Primary} failed, using {Fallback} instead: {Reason}", primary.Provider, fallback.Provider, reason);
            _loggedFallback = true;
        }
        else
        {
            logger.LogDebug("{Primary} failed again, using {Fallback}: {Reason}", primary.Provider, fallback.Provider, reason);
        }

        await foreach (var result in fallback.GetHistoriesAsync(accountIds, games, ct).ConfigureAwait(false))
        {
            // Say why, so the overlay can tell "STRATZ limit reached" from "STRATZ unavailable".
            yield return limited && result.History is { } history ? result with { History = history with { FallbackAfterLimit = true } } : result;
        }
    }

    private async Task<(List<HistoryResult> Results, Exception? Failure)> TryPrimaryAsync(
        IReadOnlyList<uint> accountIds, int games, CancellationToken ct)
    {
        var results = new List<HistoryResult>();
        try
        {
            await foreach (var result in primary.GetHistoriesAsync(accountIds, games, ct).ConfigureAwait(false))
            {
                results.Add(result);
            }

            return (results, null);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return (results, e);
        }
    }
}
