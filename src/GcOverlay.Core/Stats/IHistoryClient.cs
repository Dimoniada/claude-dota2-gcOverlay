namespace GcOverlay.Core.Stats;

/// <summary>A service that supplies players' recent games.</summary>
public interface IHistoryClient
{
    HistoryProvider Provider { get; }

    /// <summary>
    /// Yields one result per player as each finishes. A failure for one player is a result with
    /// <see cref="HistoryResult.Error"/> set, never a thrown exception; only cancellation throws.
    /// </summary>
    IAsyncEnumerable<HistoryResult> GetHistoriesAsync(IReadOnlyList<uint> accountIds, int games, CancellationToken ct);
}
