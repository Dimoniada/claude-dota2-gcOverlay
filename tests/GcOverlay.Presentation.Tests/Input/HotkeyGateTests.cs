using GcOverlay.Presentation.Input;

namespace GcOverlay.Presentation.Tests.Input;

public class HotkeyGateTests
{
    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, true)]
    public void Show_hotkey_counts_with_dota_or_gcoverlay_in_front_but_not_while_options_records_a_key(
        bool dotaInFront, bool gcOverlayInFront, bool recordingKey, bool counts) =>
        Assert.Equal(counts, HotkeyGate.Allows(dotaInFront, gcOverlayInFront, recordingKey));
}
