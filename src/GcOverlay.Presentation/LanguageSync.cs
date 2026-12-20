using GcOverlay.Core.Localization;
using GcOverlay.Core.Settings;

namespace GcOverlay.Presentation;

/// <summary>
/// Keeps the texts in the language the settings name, live (design 6.8): choosing a language in Options switches at
/// once, and Cancel, which puts the old settings back, switches back.
/// </summary>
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
