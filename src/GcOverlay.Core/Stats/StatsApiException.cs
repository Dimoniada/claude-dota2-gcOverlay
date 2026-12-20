namespace GcOverlay.Core.Stats;

/// <summary>A stats service call failed. The message never contains a key.</summary>
public class StatsApiException(string message, int? statusCode) : Exception(message)
{
    /// <summary>The HTTP status, or null for network failures, timeouts and unreadable answers.</summary>
    public int? StatusCode { get; } = statusCode;
}

/// <summary>
/// The service's rate limit was reached (HTTP 429); try again after <see cref="RetryAfter"/>. <see cref="Daily"/>: the
/// day's calls are used up, so retrying before tomorrow is pointless.
/// </summary>
public sealed class RateLimitedException(string service, TimeSpan retryAfter, bool daily = false)
    : StatsApiException(daily ? $"{service} daily limit reached." : $"{service} rate limit reached; retry in {retryAfter.TotalSeconds:0} s.", 429)
{
    public string Service { get; } = service;

    public TimeSpan RetryAfter { get; } = retryAfter;

    public bool Daily { get; } = daily;
}
