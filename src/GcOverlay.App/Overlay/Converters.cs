using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GcOverlay.Core.Localization;
using GcOverlay.Presentation.Overlay;

namespace GcOverlay.App.Overlay;

public sealed class LocalizedText : INotifyPropertyChanged, IDisposable
{
    private readonly ILocalizer _l;

    public LocalizedText(ILocalizer l)
    {
        _l = l;
        _l.LanguageChanged += OnLanguageChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => _l.Get(key);

    public void Dispose() => _l.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
}

public sealed class BadgeBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        BadgeLevel.Red => Application.Current.FindResource("RedBadgeBrush"),
        BadgeLevel.Amber => Application.Current.FindResource("AmberBadgeBrush"),
        _ => Application.Current.FindResource("GreyBadgeBrush"),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class WinBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        Application.Current.FindResource(value is true ? "WinBrush" : "LossBrush");

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class PercentToWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var full = double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 60;
        return value is int pct ? Math.Clamp(pct, 0, 100) / 100.0 * full : 0.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class VisibleWhenConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var visible = value switch
        {
            null => false,
            bool b => b,
            string s => s.Length > 0,
            System.Collections.ICollection c => c.Count > 0,
            _ => true,
        };
        if (parameter as string == "Invert")
        {
            visible = !visible;
        }

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class SiteIconConverter : IValueConverter
{
    private static readonly Dictionary<string, ImageSource> Cache = [];

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var name = (value as string ?? string.Empty).ToLowerInvariant();
        if (!Cache.TryGetValue(name, out var image))
        {
            image = new BitmapImage(new Uri($"pack://application:,,,/Assets/Icons/{name}.png"));
            image.Freeze();
            Cache[name] = image;
        }

        return image;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
