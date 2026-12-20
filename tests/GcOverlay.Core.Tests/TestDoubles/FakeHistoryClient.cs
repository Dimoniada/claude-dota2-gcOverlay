using System.Runtime.CompilerServices;
using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Tests.TestDoubles;

/// <summary>A scripted history client: per-player answers (or errors), or a whole-batch failure.</summary>
public sealed class FakeHistoryClient(HistoryProvider provider) : IHistoryClient
{
    /// <summary>Answer per account; a missing account gets an empty public history.</summary>
    public Dictionary<uint, Func<HistoryResult>> Answers { get; } = [];

    /// <summary>When set, enumerating throws this before yielding anything.</summary>
    public Exception? ThrowWholeBatch { get; set; }

    private readonly Lock _gate = new();
    private readonly List<IReadOnlyList<uint>> _calls = [];

    public IReadOnlyList<IReadOnlyList<uint>> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    public HistoryProvider Provider => provider;

    public static PlayerHistory History(uint accountId, HistoryProvider provider, params GameRecord[] games) =>
        new(accountId, $"P{accountId}", 50, true, 1000, games, provider);

    public async IAsyncEnumerable<HistoryResult> GetHistoriesAsync(
        IReadOnlyList<uint> accountIds, int games, [EnumeratorCancellation] CancellationToken ct)
    {
        lock (_gate)
        {
            _calls.Add(accountIds);
        }

        await Task.Yield();
        if (ThrowWholeBatch is not null)
        {
            throw ThrowWholeBatch;
        }

        foreach (var id in accountIds)
        {
            ct.ThrowIfCancellationRequested();
            yield return Answers.TryGetValue(id, out var answer)
                ? answer()
                : new HistoryResult(id, History(id, provider), null);
        }
    }
}
