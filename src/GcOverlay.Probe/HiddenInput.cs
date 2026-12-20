using System.Text;

namespace GcOverlay.Probe;

/// <summary>Reads a line without showing it, so secrets typed or pasted at a prompt never reach the screen or shell history.</summary>
public static class HiddenInput
{
    /// <param name="readKey">Usually <c>() => Console.ReadKey(intercept: true)</c>.</param>
    public static string Read(Func<ConsoleKeyInfo> readKey)
    {
        var text = new StringBuilder();
        while (true)
        {
            var key = readKey();
            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    return text.ToString();
                case ConsoleKey.Backspace:
                    if (text.Length > 0)
                    {
                        text.Length--;
                    }

                    break;
                default:
                    if (!char.IsControl(key.KeyChar))
                    {
                        text.Append(key.KeyChar);
                    }

                    break;
            }
        }
    }
}
