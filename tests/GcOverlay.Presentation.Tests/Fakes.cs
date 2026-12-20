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
