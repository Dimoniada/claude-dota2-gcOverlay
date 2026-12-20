using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Localization;

namespace GcOverlay.Presentation.FirstRun;

/// <summary>
/// The first-run screen (design 6.5): switch Dota to Borderless Window, where to get each key, and install the game
/// data feed, with a folder picker when Dota isn't found.
/// </summary>
public sealed partial class FirstRunViewModel : ObservableObject, IDisposable
{
    private readonly IFeedInstaller _feed;
    private readonly ILocalizer _l;

    public FirstRunViewModel(IFeedInstaller feed, ILocalizer l)
    {
        _feed = feed;
        _l = l;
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

    public string BorderlessText => _l.Get(StringKeys.FirstRunBorderless);

    public string KeysText => _l.Get(StringKeys.FirstRunKeys);

    [ObservableProperty]
    public partial string FeedStatusText { get; set; }

    /// <summary>Colors the status: installed green, not installed amber, Dota not found red.</summary>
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
