using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GcOverlay.Presentation.Common;

namespace GcOverlay.App;

internal static class CutTextHints
{
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.ToolTipOpeningEvent, new ToolTipEventHandler(OnOpening));

    private static void OnOpening(object sender, ToolTipEventArgs e)
    {
        if (sender is not TextBlock block || block.TextTrimming == TextTrimming.None)
        {
            return;
        }

        var full = new FormattedText(
            block.Text,
            CultureInfo.CurrentUICulture,
            block.FlowDirection,
            new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch),
            block.FontSize,
            Brushes.Black,
            VisualTreeHelper.GetDpi(block).PixelsPerDip).WidthIncludingTrailingWhitespace;
        var shown = block.ActualWidth - block.Padding.Left - block.Padding.Right;
        if (!CutTextHint.ShouldShow(block.Text, block.ToolTip, full, shown))
        {
            e.Handled = true;
        }
    }
}
