using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats.OpenDota;
using GcOverlay.Core.Stats.Stratz;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Stats;

/// <summary>Creates the history client for a resolved source, once per load.</summary>
public interface IHistoryClientFactory
{
    IHistoryClient Create(HistorySource source);
}

/// <summary>OpenDota, or STRATZ with OpenDota as fallback. The STRATZ token is read when each client is created.</summary>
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
