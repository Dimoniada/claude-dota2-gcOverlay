using GcOverlay.Core.Settings;
using GcOverlay.Presentation.Input;

namespace GcOverlay.Presentation.Tests.Input;

public class HotkeyWatcherTests
{
    private const int Tab = 0x09, Shift = 0x10, Ctrl = 0x11, Alt = 0x12, Esc = 0x1B, O = 0x4F;

    private readonly FakeKeys _keys = new();
    private bool _gameInFront = true;
    private int _shows;
    private int _escapes;

    private HotkeyWatcher NewWatcher()
    {
        var watcher = new HotkeyWatcher(_keys, () => _gameInFront) { ShowHotkey = KeyCombo.ShowDefault, DetailsKey = Ctrl };
        watcher.ShowPressed += () => _shows++;
        watcher.EscPressed += () => _escapes++;
        return watcher;
    }

    [Fact]
    public void Shift_tab_fires_once_per_press()
    {
        var watcher = NewWatcher();

        _keys.Press(Shift);
        watcher.Tick();
        _keys.Press(Tab);
        watcher.Tick();
        _keys.Release(Tab);
        watcher.Tick();
        _keys.Press(Tab);
        watcher.Tick();

        Assert.Equal(2, _shows);
    }

    [Fact]
    public void Held_combo_does_not_repeat()
    {
        var watcher = NewWatcher();
        _keys.Press(Shift, Tab);

        for (var i = 0; i < 30; i++)
        {
            watcher.Tick();
        }

        Assert.Equal(1, _shows);
    }

    [Fact]
    public void Extra_modifier_blocks_combo()
    {
        var watcher = NewWatcher();

        _keys.Press(Ctrl, Shift, Tab);
        watcher.Tick();
        _keys.Release(Ctrl, Shift, Tab).Press(Tab);
        watcher.Tick();

        Assert.Equal(0, _shows);
    }

    [Fact]
    public void Esc_fires_on_edge()
    {
        var watcher = NewWatcher();

        _keys.Press(Esc);
        watcher.Tick();
        watcher.Tick();
        _keys.Release(Esc);
        watcher.Tick();
        _keys.Press(Esc);
        watcher.Tick();

        Assert.Equal(2, _escapes);
    }

    [Fact]
    public void Details_held_follows_key()
    {
        var watcher = NewWatcher();

        _keys.Press(Ctrl);
        watcher.Tick();
        Assert.True(watcher.DetailsHeld);

        _keys.Release(Ctrl);
        watcher.Tick();
        Assert.False(watcher.DetailsHeld);
    }

    [Fact]
    public void Changed_hotkey_used_on_next_tick()
    {
        var watcher = NewWatcher();
        watcher.ShowHotkey = new KeyCombo(true, false, true, O);

        _keys.Press(Shift, Tab);
        watcher.Tick();
        _keys.Release(Shift, Tab).Press(Ctrl, Alt, O);
        watcher.Tick();

        Assert.Equal(1, _shows);
    }

    [Fact]
    public void Show_hotkey_ignored_when_game_not_in_front()
    {
        var watcher = NewWatcher();
        _gameInFront = false;

        _keys.Press(Shift, Tab);
        watcher.Tick();
        _gameInFront = true;
        watcher.Tick();

        Assert.Equal(0, _shows);
    }
}
