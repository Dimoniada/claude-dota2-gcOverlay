namespace GcOverlay.Presentation.Input;

/// <summary>
/// When the show hotkey counts (owner, 2026-12-20). Key states are global, so it must not fire in other apps (Shift+Tab
/// in a browser), but it does fire with Dota or gcOverlay's own Options window in front, except while Options is
/// recording a new key (that press is the new key, not a toggle).
/// </summary>
public static class HotkeyGate
{
    public static bool Allows(bool dotaInFront, bool gcOverlayInFront, bool recordingKey) =>
        dotaInFront || (gcOverlayInFront && !recordingKey);
}
