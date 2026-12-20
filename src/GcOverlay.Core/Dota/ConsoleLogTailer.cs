using System.Text;

namespace GcOverlay.Core.Dota;

public sealed class ConsoleLogTailer
{
    private readonly string _path;
    private readonly List<byte> _pending = [];
    private long _position;

    public ConsoleLogTailer(string path, bool startAtEnd = true)
    {
        _path = path;
        if (startAtEnd && File.Exists(path))
        {
            _position = new FileInfo(path).Length;
        }
    }

    public static string DefaultPath(string dotaFolder) => Path.Combine(dotaFolder, "game", "dota", "console.log");

    public IReadOnlyList<string> ReadNewLines()
    {
        byte[] chunk;
        try
        {
            if (!File.Exists(_path))
            {
                return [];
            }

            using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < _position)
            {
                _position = 0;
                _pending.Clear();
            }

            stream.Seek(_position, SeekOrigin.Begin);
            chunk = new byte[stream.Length - _position];
            stream.ReadExactly(chunk);
            _position += chunk.Length;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        _pending.AddRange(chunk);
        return TakeCompleteLines();
    }

    private List<string> TakeCompleteLines()
    {
        var lines = new List<string>();
        var start = 0;
        for (var i = 0; i < _pending.Count; i++)
        {
            if (_pending[i] != (byte)'\n')
            {
                continue;
            }

            var end = i > start && _pending[i - 1] == (byte)'\r' ? i - 1 : i;
            lines.Add(Encoding.UTF8.GetString(_pending.GetRange(start, end - start).ToArray()));
            start = i + 1;
        }

        _pending.RemoveRange(0, start);
        return lines;
    }
}
