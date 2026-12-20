using GcOverlay.Core.Settings;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Settings;

public class SettingsServiceTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    private SettingsStore Store() => new(_temp.Combine("settings.json"), new ReversingProtector(), new CapturingLogger<SettingsStore>());

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Apply_raises_changed_with_old_and_new()
    {
        var service = new SettingsService(Store());
        (AppSettings Old, AppSettings New)? seen = null;
        service.Changed += (o, n) => seen = (o, n);

        service.Apply(service.Current with { OpacityPercent = 70 });

        Assert.Equal(92, seen!.Value.Old.OpacityPercent);
        Assert.Equal(70, seen.Value.New.OpacityPercent);
        Assert.Equal(70, service.Current.OpacityPercent);
    }

    [Fact]
    public void Apply_without_change_raises_nothing()
    {
        var service = new SettingsService(Store());
        var raised = 0;
        service.Changed += (_, _) => raised++;

        service.Apply(service.Current with { });

        Assert.Equal(0, raised);
    }

    [Fact]
    public void Apply_normalizes()
    {
        var service = new SettingsService(Store());

        service.Apply(service.Current with { GamesToAnalyze = 500, Language = " " });

        Assert.Equal(50, service.Current.GamesToAnalyze);
        Assert.Equal("en", service.Current.Language);
    }

    [Fact]
    public void Apply_does_not_write_but_save_does()
    {
        var service = new SettingsService(Store());
        service.Apply(service.Current with { GamesToAnalyze = 33 });

        Assert.Equal(10, Store().Load().GamesToAnalyze);
        service.Save();
        Assert.Equal(33, Store().Load().GamesToAnalyze);
    }
}
