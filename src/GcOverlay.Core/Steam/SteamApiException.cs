namespace GcOverlay.Core.Steam;

public sealed class SteamApiException(int? statusCode, string message) : Exception(message)
{
    public int? StatusCode { get; } = statusCode;
}
