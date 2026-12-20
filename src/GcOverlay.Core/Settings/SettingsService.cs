namespace GcOverlay.Core.Settings;

public interface ISettingsService
{
    AppSettings Current { get; }

    event Action<AppSettings, AppSettings>? Changed;

    void Apply(AppSettings next);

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
