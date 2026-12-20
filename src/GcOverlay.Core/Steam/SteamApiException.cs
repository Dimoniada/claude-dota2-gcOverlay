namespace GcOverlay.Core.Steam;

/// <summary>A Steam Web API call failed. The message never contains the API key.</summary>
public sealed class SteamApiException(int? statusCode, string message) : Exception(message)
{
    /// <summary>The HTTP status, or null for network failures and unreadable answers.</summary>
    public int? StatusCode { get; } = statusCode;
}
