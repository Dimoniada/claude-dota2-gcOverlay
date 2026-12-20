using System.Text.Json;
using GcOverlay.Probe;
using Microsoft.Extensions.Time.Testing;

namespace GcOverlay.Probe.Tests;

public class ProbeRecorderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "gco-probe-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));

    public ProbeRecorderTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private JsonElement SingleLine(string path)
    {
        var line = Assert.Single(File.ReadAllLines(path));
        return JsonDocument.Parse(line).RootElement.Clone();
    }

    [Fact]
    public void Names_file_after_start_time()
    {
        using var recorder = new ProbeRecorder(_dir, _time);

        Assert.Equal(Path.Combine(_dir, "probe-20261220-120000.jsonl"), recorder.FilePath);
    }

    [Fact]
    public void Names_file_in_local_time()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("UTC+3", TimeSpan.FromHours(3), "UTC+3", "UTC+3"));
        using var recorder = new ProbeRecorder(_dir, _time);

        Assert.Equal(Path.Combine(_dir, "probe-20261220-150000.jsonl"), recorder.FilePath);
    }

    [Fact]
    public void Writes_json_payload_as_object()
    {
        string path;
        using (var recorder = new ProbeRecorder(_dir, _time))
        {
            recorder.Record("gsi", "{\"map\":{\"clock_time\":-38}}");
            path = recorder.FilePath;
        }

        var line = SingleLine(path);
        Assert.Equal("2026-12-20T12:00:00.0000000+00:00", line.GetProperty("t").GetString());
        Assert.Equal("gsi", line.GetProperty("source").GetString());
        Assert.Equal(-38, line.GetProperty("data").GetProperty("map").GetProperty("clock_time").GetInt32());
    }

    [Fact]
    public void Writes_non_json_payload_as_string()
    {
        string path;
        using (var recorder = new ProbeRecorder(_dir, _time))
        {
            recorder.Record("console", "Connecting to [A:1:123:1]");
            path = recorder.FilePath;
        }

        Assert.Equal("Connecting to [A:1:123:1]", SingleLine(path).GetProperty("data").GetString());
    }
}
