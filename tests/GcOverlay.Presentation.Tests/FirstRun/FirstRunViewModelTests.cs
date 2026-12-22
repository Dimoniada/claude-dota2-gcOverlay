using GcOverlay.Core.Dota;
using GcOverlay.Core;
using GcOverlay.Core.Gsi;
using GcOverlay.Presentation.FirstRun;
using static GcOverlay.Presentation.Tests.TestData;

namespace GcOverlay.Presentation.Tests.FirstRun;

public class FirstRunViewModelTests
{
    private sealed class FakeFeed(FeedStatus status) : IFeedInstaller
    {
        public FeedStatus Current { get; private set; } = status;

        public string? InstalledTo { get; private set; }

        public FeedStatus Status() => Current;

        public FeedStatus Reinstall() => Current = Current == FeedStatus.DotaNotFound ? FeedStatus.DotaNotFound : FeedStatus.Installed;

        public FeedStatus InstallTo(string dotaFolder)
        {
            InstalledTo = dotaFolder;
            return Current = FeedStatus.Installed;
        }

        public bool? CondebugActive() => null;
    }

    [Fact]
    public void Texts_explain_borderless_and_keys()
    {
        var vm = new FirstRunViewModel(new FakeFeed(FeedStatus.NotInstalled), English);

        Assert.Equal("Set Dota2 to Borderless Window: Settings → Video → Display mode", vm.BorderlessText);
        Assert.Contains("Steam Web API key", vm.KeysText);
    }

    [Fact]
    public void Install_feed_updates_status()
    {
        var vm = new FirstRunViewModel(new FakeFeed(FeedStatus.NotInstalled), English);
        Assert.Equal("Not installed", vm.FeedStatusText);
        Assert.False(vm.RestartDotaVisible);

        vm.InstallFeedCommand.Execute(null);

        Assert.Equal("Installed", vm.FeedStatusText);
        Assert.True(vm.RestartDotaVisible);
        Assert.Equal(FeedStatus.Installed, vm.FeedState);
    }

    [Fact]
    public void Dota_not_found_offers_choose_folder()
    {
        var vm = new FirstRunViewModel(new FakeFeed(FeedStatus.DotaNotFound), English);

        Assert.True(vm.DotaNotFound);
        Assert.Equal("Dota2 not found", vm.FeedStatusText);
        Assert.Equal(FeedStatus.DotaNotFound, vm.FeedState);
    }

    [Fact]
    public void Choose_folder_installs_there()
    {
        var feed = new FakeFeed(FeedStatus.DotaNotFound);
        var vm = new FirstRunViewModel(feed, English);

        vm.ChooseFolderCommand.Execute(@"E:\Games\dota 2 beta");

        Assert.Equal(@"E:\Games\dota 2 beta", feed.InstalledTo);
        Assert.False(vm.DotaNotFound);
        Assert.Equal("Installed", vm.FeedStatusText);
    }

    [Fact]
    public void Links_are_the_documented_urls()
    {
        var vm = new FirstRunViewModel(new FakeFeed(FeedStatus.Installed), English);
        var opened = new List<string>();
        var closed = 0;
        vm.OpenUrl += opened.Add;
        vm.RequestClose += () => closed++;

        vm.OpenLinkCommand.Execute(AppInfo.SteamKeyPage);
        vm.OpenLinkCommand.Execute(AppInfo.StratzTokenPage);
        vm.OpenLinkCommand.Execute(AppInfo.ProjectUrl);
        vm.OpenLinkCommand.Execute("  ");
        vm.DoneCommand.Execute(null);

        Assert.Equal([
            "https://steamcommunity.com/dev/apikey", "https://stratz.com/api", "https://github.com/Dimoniada/claude-dota2-gcOverlay"
        ], opened);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Texts_follow_a_language_switch()
    {
        var l = EnglishAndRussian();
        using var vm = new FirstRunViewModel(new FakeFeed(FeedStatus.NotInstalled), l);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        l.Use("ru");

        Assert.Equal("Включите в Dota2 оконный режим без рамки", vm.BorderlessText);
        Assert.Contains(nameof(vm.BorderlessText), changed);
        Assert.Contains(nameof(vm.KeysText), changed);
    }

    [Theory]
    [InlineData(DisplayMode.Borderless, "✓ Dota2 is in Borderless Window", true)]
    [InlineData(DisplayMode.ExclusiveFullscreen, "Set Dota2 to Borderless Window: Settings → Video → Display mode", false)]
    [InlineData(DisplayMode.Windowed, "Set Dota2 to Borderless Window: Settings → Video → Display mode", false)]
    [InlineData(DisplayMode.Unknown, "Set Dota2 to Borderless Window: Settings → Video → Display mode", false)]
    public void Borderless_line_follows_dota2s_display_mode(DisplayMode mode, string text, bool done)
    {
        var vm = new FirstRunViewModel(new FakeFeed(FeedStatus.Installed), English, () => mode);

        Assert.Equal(text, vm.BorderlessText);
        Assert.Equal(done, vm.BorderlessDone);
        Assert.Equal(mode == DisplayMode.ExclusiveFullscreen, vm.BorderlessNeeded);
    }
}
