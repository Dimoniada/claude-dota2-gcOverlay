namespace GcOverlay.Core.Settings;

/// <summary>The live settings: every change takes effect at once (design goal 4); only <see cref="Save"/> writes the file.</summary>
public interface ISettingsService
{
    AppSettings Current { get; }

    /// <summary>Raised with the old and the new settings after a change.</summary>
    event Action<AppSettings, AppSettings>? Changed;

    /// <summary>Normalizes <paramref name="next"/> and makes it current, without writing the file.</summary>
    void Apply(AppSettings next);

    /// <summary>Writes the current settings to the file.</summary>
    void Save();
}

public sealed class SettingsService : ISettingsService
{
    private readonly SettingsStore _store;
    private volatile AppSettings _current;

    public SettingsService(SettingsStore store)
    {
        _store = store;
        _current = store.Load();
        IsFirstRun = !store.Existed;
    }

    public event Action<AppSettings, AppSettings>? Changed;

    /// <summary>True when there was no settings file when the app started.</summary>
    public bool IsFirstRun { get; }

    public AppSettings Current => _current;

    public void Apply(AppSettings next)
    {
        var old = _current;
        var normalized = next.Normalize();
        if (normalized == old)
        {
            return;
        }

        _current = normalized;
        Changed?.Invoke(old, normalized);
    }

    public void Save() => _store.Save(_current);
}
