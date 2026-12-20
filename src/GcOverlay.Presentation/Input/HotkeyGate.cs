namespace GcOverlay.Presentation.Input;

public static class HotkeyGate
{
    public static bool Allows(bool dotaInFront, bool gcOverlayInFront, bool recordingKey) =>
        dotaInFront || (gcOverlayInFront && !recordingKey);
}
