using System.Globalization;
using GcOverlay.Core.Settings;

namespace GcOverlay.Presentation.Options;

/// <summary>
/// Key names as printed on keyboards ("Shift+Tab", "Ctrl+Alt+O"). They are the same in every language the app will
/// ship, so they aren't localized.
/// </summary>
public static class KeyNames
{
    public static string Format(KeyCombo combo)
    {
        var parts = new List<string>(4);
        if (combo.Ctrl)
        {
            parts.Add("Ctrl");
        }

        if (combo.Alt)
        {
            parts.Add("Alt");
        }

        if (combo.Shift)
        {
            parts.Add("Shift");
        }

        parts.Add(Key(combo.Key));
        return string.Join('+', parts);
    }

    public static string Key(int virtualKey) => virtualKey switch
    {
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x10 => "Shift",
        0x11 => "Ctrl",
        0x12 => "Alt",
        0x13 => "Pause",
        0x14 => "Caps Lock",
        0x20 => "Space",
        0x21 => "Page Up",
        0x22 => "Page Down",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "Left",
        0x26 => "Up",
        0x27 => "Right",
        0x28 => "Down",
        0x2D => "Insert",
        0x2E => "Delete",
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
        >= 0x60 and <= 0x69 => "Num " + (virtualKey - 0x60).ToString(CultureInfo.InvariantCulture),
        >= 0x70 and <= 0x87 => "F" + (virtualKey - 0x6F).ToString(CultureInfo.InvariantCulture),
        0xC0 => "`",
        _ => "Key " + virtualKey.ToString("X2", CultureInfo.InvariantCulture),
    };
}
