using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GcOverlay.Core.Ranks;
using GcOverlay.Core.Scoring;

namespace GcOverlay.App.Overlay;

public sealed class RankMedal : Grid
{
    public static readonly DependencyProperty RankTierProperty = DependencyProperty.Register(
        nameof(RankTier), typeof(int?), typeof(RankMedal), new PropertyMetadata(null, (d, _) => ((RankMedal)d).Load()));

    public static readonly DependencyProperty LeaderboardPlaceProperty = DependencyProperty.Register(
        nameof(LeaderboardPlace), typeof(int?), typeof(RankMedal), new PropertyMetadata(null, (d, _) => ((RankMedal)d).Load()));

    private readonly Image _icon = new();
    private readonly Image _star = new();
    private int _version;

    public RankMedal()
    {
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(_star, BitmapScalingMode.HighQuality);
        Children.Add(_icon);
        Children.Add(_star);
        Loaded += (_, _) => Load();
    }

    public static IRankIcons? Icons { get; set; }

    public int? RankTier
    {
        get => (int?)GetValue(RankTierProperty);
        set => SetValue(RankTierProperty, value);
    }

    public int? LeaderboardPlace
    {
        get => (int?)GetValue(LeaderboardPlaceProperty);
        set => SetValue(LeaderboardPlaceProperty, value);
    }

    private async void Load()
    {
        var version = ++_version;
        _icon.Source = null;
        _star.Source = null;
        if (Icons is not { } icons)
        {
            return;
        }

        var iconName = RankTiers.IconName(RankTier, LeaderboardPlace);
        var starName = RankTiers.StarName(RankTier);
        var icon = await icons.GetAsync(iconName, CancellationToken.None).ConfigureAwait(true);
        var star = starName is null ? null : await icons.GetAsync(starName, CancellationToken.None).ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        _icon.Source = Read(icon);
        _star.Source = Read(star);
    }

    private static BitmapImage? Read(string? path)
    {
        if (path is null)
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 64;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or FormatException)
        {
            return null;
        }
    }
}
