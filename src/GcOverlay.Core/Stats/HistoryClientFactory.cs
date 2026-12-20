using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats.OpenDota;
using GcOverlay.Core.Stats.Stratz;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Stats;

public interface IHistoryClientFactory
{
    IHistoryClient Create(HistorySource source);
}

public sealed class HistoryClientFactory(
    HttpClient http,
    IOpenDotaApi openDota,
    Func<string?> stratzToken,
    ScoreWeights weights,
    ILogger<FallbackHistoryClient> fallbackLogger) : IHistoryClientFactory
{
    public IHistoryClient Create(HistorySource source) =>
        source.Provider == HistoryProvider.Stratz && stratzToken() is { Length: > 0 } token
            ? new FallbackHistoryClient(new StratzClient(http, token, weights.StratzImpScale), openDota, fallbackLogger)
            : openDota;
}
