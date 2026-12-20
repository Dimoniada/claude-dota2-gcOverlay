using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace GcOverlay.App.Overlay;

/// <summary>
/// A small spinning arc for loading states. It animates only while visible, so hidden spinners cost nothing next to
/// the game, and it needs no named template parts (WPF can't resolve those for collapsed controls).
/// </summary>
public sealed class Spinner : Grid
{
    private const double Size = 12;
    private readonly RotateTransform _rotation = new();

    public Spinner()
    {
        Width = Size;
        Height = Size;
        IsHitTestVisible = false;
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderTransform = _rotation;
        Children.Add(new Ellipse { Stroke = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)), StrokeThickness = 2 });
        Children.Add(new Path
        {
            Stroke = (Brush)Application.Current.FindResource("TextBrush"),
            StrokeThickness = 2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = Geometry.Parse("M 6,1 A 5,5 0 0 1 11,6"),
        });
        IsVisibleChanged += (_, e) => _rotation.BeginAnimation(
            RotateTransform.AngleProperty,
            e.NewValue is true ? new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever } : null);
    }
}
