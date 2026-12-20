namespace GcOverlay.Core.Gsi;

/// <summary>The GSI receiver could not start; the message is safe to show to the user.</summary>
public sealed class GsiListenerException(string message) : Exception(message);
