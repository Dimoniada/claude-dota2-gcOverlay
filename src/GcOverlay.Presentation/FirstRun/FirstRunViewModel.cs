using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Localization;

namespace GcOverlay.Presentation.FirstRun;

public sealed partial class FirstRunViewModel : ObservableObject, IDisposable
{
    private readonly IFeedInstaller _feed;
    private readonly ILocalizer _l;
    private readonly DisplayMode _displayMode;

    public FirstRunViewModel(IFeedInstaller feed, ILocalizer l, Func<DisplayMode>? displayMode = null)
    {
        _feed = feed;
        _l = l;
        _displayMode = displayMode?.Invoke() ?? DisplayMode.Unknown;
        FeedStatusText = string.Empty;
        Show(feed.Status(), justInstalled: false);
        _l.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose() => _l.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(BorderlessText));
        OnPropertyChanged(nameof(KeysText));
        Show(FeedState, RestartDotaVisible);
    }

    public event Action<string>? OpenUrl;

    public event Action? RequestClose;

    public bool BorderlessDone => _displayMode == DisplayMode.Borderless;

    public bool BorderlessNeeded => _displayMode == DisplayMode.ExclusiveFullscreen;

    public string BorderlessText => _l.Get(BorderlessDone ? StringKeys.FirstRunBorderlessDone : StringKeys.FirstRunBorderless);

    public string KeysText => _l.Get(StringKeys.FirstRunKeys);

    [ObservableProperty]
    public partial string FeedStatusText { get; set; }

    [ObservableProperty]
    public partial FeedStatus FeedState { get; set; }

    [ObservableProperty]
    public partial bool DotaNotFound { get; set; }

    [ObservableProperty]
    public partial bool RestartDotaVisible { get; set; }

    [RelayCommand]
    private void InstallFeed() => Show(_feed.Reinstall(), justInstalled: true);

    [RelayCommand]
    private void ChooseFolder(string? folder)
    {
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Show(_feed.InstallTo(folder), justInstalled: true);
        }
    }

    [RelayCommand]
    private void OpenLink(string? url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            OpenUrl?.Invoke(url);
        }
    }

    [RelayCommand]
    private void Done() => RequestClose?.Invoke();

    private void Show(FeedStatus status, bool justInstalled)
    {
        FeedState = status;
        DotaNotFound = status == FeedStatus.DotaNotFound;
        RestartDotaVisible = justInstalled && status == FeedStatus.Installed;
        FeedStatusText = _l.Get(status switch
        {
            FeedStatus.Installed => StringKeys.OptionsFeedInstalled,
            FeedStatus.NotInstalled => StringKeys.OptionsFeedNotInstalled,
            _ => StringKeys.OptionsFeedDotaNotFound,
        });
    }
}
