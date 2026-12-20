namespace GcOverlay.Core.Stats;

public interface IHistoryClient
{
    HistoryProvider Provider { get; }

    IAsyncEnumerable<HistoryResult> GetHistoriesAsync(IReadOnlyList<uint> accountIds, int games, CancellationToken ct);
}
