using GcOverlay.Core.Settings;

namespace GcOverlay.Presentation.Input;

public interface IKeyStateReader
{
    bool IsDown(int virtualKey);
}

public sealed class HotkeyWatcher(IKeyStateReader keys, Func<bool> gameInFront)
{
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkEscape = 0x1B;

    private bool _comboWasDown;
    private bool _escWasDown;

    public KeyCombo ShowHotkey { get; set; } = KeyCombo.ShowDefault;

    public int DetailsKey { get; set; } = AppSettings.DefaultDetailsKey;

    public bool DetailsHeld { get; private set; }

    public event Action? ShowPressed;

    public event Action? EscPressed;

    public void Tick()
    {
        var combo = ShowHotkey;
        var comboDown = keys.IsDown(combo.Key)
            && keys.IsDown(VkControl) == combo.Ctrl
            && keys.IsDown(VkShift) == combo.Shift
            && keys.IsDown(VkMenu) == combo.Alt;
        if (comboDown && !_comboWasDown && gameInFront())
        {
            ShowPressed?.Invoke();
        }

        _comboWasDown = comboDown;

        var escDown = keys.IsDown(VkEscape);
        if (escDown && !_escWasDown)
        {
            EscPressed?.Invoke();
        }

        _escWasDown = escDown;
        DetailsHeld = keys.IsDown(DetailsKey);
    }
}
