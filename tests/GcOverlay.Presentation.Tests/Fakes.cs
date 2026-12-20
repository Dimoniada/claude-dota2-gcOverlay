using GcOverlay.Core.Updates;
using GcOverlay.Core.Settings;
using GcOverlay.Presentation.Input;

namespace GcOverlay.Presentation.Tests;

/// <summary>Live settings in memory; counts saves.</summary>
internal sealed class FakeSettingsService : ISettingsService
{
    public AppSettings Current { get; private set; } = new();

    public int Saves { get; private set; }

    public List<AppSettings> Applied { get; } = [];

    public event Action<AppSettings, AppSettings>? Changed;

    public void Apply(AppSettings next)
    {
        var old = Current;
        var normalized = next.Normalize();
        Applied.Add(normalized);
        if (normalized == old)
        {
            return;
        }

        Current = normalized;
        Changed?.Invoke(old, normalized);
    }

    public void Save() => Saves++;
}

/// <summary>Key states set by the test.</summary>
internal sealed class FakeKeys : IKeyStateReader
{
    private readonly HashSet<int> _down = [];

    public bool IsDown(int virtualKey) => _down.Contains(virtualKey);

    public FakeKeys Press(params int[] keys)
    {
        foreach (var k in keys)
        {
            _down.Add(k);
        }

        return this;
    }

    public FakeKeys Release(params int[] keys)
    {
        foreach (var k in keys)
        {
            _down.Remove(k);
        }

        return this;
    }
}

/// <summary>Answers key checks as the test says; records what was checked.</summary>
internal sealed class FakeKeyChecker : GcOverlay.Core.Keys.IKeyChecker
{
    public Func<GcOverlay.Core.Keys.KeyService, string, Task<GcOverlay.Core.Keys.KeyCheckResult>> Answer { get; set; } =
        (_, key) => Task.FromResult(key.Trim().Length == 0 ? GcOverlay.Core.Keys.KeyCheckResult.Empty : GcOverlay.Core.Keys.KeyCheckResult.Works);

    public List<(GcOverlay.Core.Keys.KeyService Service, string Key)> Calls { get; } = [];

    public Task<GcOverlay.Core.Keys.KeyCheckResult> CheckAsync(GcOverlay.Core.Keys.KeyService service, string key, CancellationToken ct)
    {
        Calls.Add((service, key));
        return Answer(service, key);
    }
}

/// <summary>An update download that succeeds with a fixed path, or fails once when told to.</summary>
internal sealed class FakeDownloader : GcOverlay.Core.Updates.IUpdateDownloader
{
    public const string Path = @"C:\updates\gcOverlay-Setup-1.2.exe";

    public int Downloads { get; private set; }

    public bool FailNext { get; set; }

    public Task<string> DownloadAsync(GcOverlay.Core.Updates.UpdateCheck check, IProgress<int>? progress, CancellationToken ct)
    {
        Downloads++;
        if (FailNext)
        {
            FailNext = false;
            return Task.FromException<string>(new GcOverlay.Core.Updates.UpdateException("offline"));
        }

        progress?.Report(45);
        progress?.Report(100);
        return Task.FromResult(Path);
    }

    public void DeleteDownloads()
    {
    }
}

internal sealed class FakeUpdates : IUpdateService
{
    public UpdateCheck Result { get; set; } = new(UpdateStatus.NoReleases, null, null);

    public int Checks { get; private set; }

    public Task<UpdateCheck> CheckAsync(CancellationToken ct)
    {
        Checks++;
        return Task.FromResult(Result);
    }
}
