namespace GcOverlay.Core.Stats;

public class StatsApiException(string message, int? statusCode) : Exception(message)
{
    public int? StatusCode { get; } = statusCode;
}

public sealed class RateLimitedException(string service, TimeSpan retryAfter, bool daily = false)
    : StatsApiException(daily ? $"{service} daily limit reached." : $"{service} rate limit reached; retry in {retryAfter.TotalSeconds:0} s.", 429)
{
    public string Service { get; } = service;

    public TimeSpan RetryAfter { get; } = retryAfter;

    public bool Daily { get; } = daily;
}
