using System.Globalization;
using System.Text;
using System.Text.Json;

namespace GcOverlay.Probe;

/// <summary>Where the probe writes what it sees.</summary>
public interface IProbeRecorder
{
    void Record(string source, string payload);
}

/// <summary>
/// Writes one JSON object per line to probe-yyyyMMdd-HHmmss.jsonl:
/// <c>{"t":"&lt;UTC ISO-8601&gt;","source":"...","data":&lt;payload as JSON if it parses, else a string&gt;}</c>.
/// Thread-safe; each line is flushed so a crash or Ctrl+C keeps everything recorded so far.
/// </summary>
public sealed class ProbeRecorder : IProbeRecorder, IDisposable
{
    private readonly TimeProvider _time;
    private readonly TextWriter? _echo;
    private readonly StreamWriter _writer;
    private readonly Lock _gate = new();

    public ProbeRecorder(string directory, TimeProvider time, TextWriter? echo = null)
    {
        _time = time;
        _echo = echo;
        var stamp = time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        FilePath = Path.Combine(directory, $"probe-{stamp}.jsonl");
        _writer = new StreamWriter(FilePath, append: true, new UTF8Encoding(false)) { AutoFlush = true };
    }

    public string FilePath { get; }

    public void Record(string source, string payload)
    {
        var now = _time.GetUtcNow();
        var line = BuildLine(now, source, payload);
        lock (_gate)
        {
            _writer.WriteLine(line);
            _echo?.WriteLine($"{now.ToLocalTime():HH:mm:ss}  {source,-15} {payload.Length,7} chars");
        }
    }

    private static string BuildLine(DateTimeOffset now, string source, string payload)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("t", now.ToString("O", CultureInfo.InvariantCulture));
            json.WriteString("source", source);
            json.WritePropertyName("data");
            if (TryParse(payload) is { } doc)
            {
                using (doc)
                {
                    doc.RootElement.WriteTo(json);
                }
            }
            else
            {
                json.WriteStringValue(payload);
            }

            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static JsonDocument? TryParse(string payload)
    {
        try
        {
            return JsonDocument.Parse(payload);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _writer.Dispose();
        }
    }
}
