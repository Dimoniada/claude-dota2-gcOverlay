using GcOverlay.Probe;

namespace GcOverlay.Probe.Tests;

public class HiddenInputTests
{
    private static ConsoleKeyInfo Char(char c) => new(c, ConsoleKey.A, false, false, false);
    private static readonly ConsoleKeyInfo Enter = new('\r', ConsoleKey.Enter, false, false, false);
    private static readonly ConsoleKeyInfo Backspace = new('\b', ConsoleKey.Backspace, false, false, false);

    private static string Type(params ConsoleKeyInfo[] keys)
    {
        var queue = new Queue<ConsoleKeyInfo>(keys);
        return HiddenInput.Read(queue.Dequeue);
    }

    [Fact]
    public void Reads_typed_text_until_enter() =>
        Assert.Equal("abc", Type(Char('a'), Char('b'), Char('c'), Enter));

    [Fact]
    public void Backspace_removes_last_character() =>
        Assert.Equal("ac", Type(Char('a'), Char('b'), Backspace, Char('c'), Enter));

    [Fact]
    public void Backspace_on_empty_input_is_ignored() =>
        Assert.Equal("a", Type(Backspace, Char('a'), Enter));

    [Fact]
    public void Enter_alone_gives_empty_text() =>
        Assert.Equal("", Type(Enter));
}
