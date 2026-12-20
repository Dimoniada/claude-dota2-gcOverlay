using GcOverlay.Core.Localization;
using GcOverlay.Core.Settings;

namespace GcOverlay.Presentation;

public sealed class LanguageSync : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly ILocalizer _l;

    public LanguageSync(ISettingsService settings, ILocalizer l)
    {
        _settings = settings;
        _l = l;
        _l.Use(settings.Current.Language);
        settings.Changed += OnSettingsChanged;
    }

    public void Dispose() => _settings.Changed -= OnSettingsChanged;

    private void OnSettingsChanged(AppSettings old, AppSettings next)
    {
        if (old.Language != next.Language)
        {
            _l.Use(next.Language);
        }
    }
}
