namespace GcOverlay.Presentation.Overlay;

/// <summary>A rectangle on screen, in one unit throughout (the app uses device-independent pixels).</summary>
public readonly record struct ScreenRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;
}

public readonly record struct ScreenPoint(double X, double Y);

public readonly record struct ScreenSize(double Width, double Height);

/// <summary>
/// Where the overlay goes (design 6.4): by default centered horizontally, top edge at 13% of the monitor's height,
/// as wide as the options window (owner, 2026-12-20) times the size option. A dragged position is saved as fractions of the work area so it survives
/// resolution changes, and is clamped so the overlay stays on screen.
/// </summary>
public static class OverlayPlacement
{
    /// <summary>The overlay's width at 100% size: the same as the options window's (OptionsWindow.xaml, Width).</summary>
    public const double BaseWidth = 660;

    private const double TopShare = 0.13;

    /// <summary>Position for an overlay <paramref name="width"/> wide (capped to the work area); the height follows the content.</summary>
    public static ScreenRect Default(ScreenRect workArea, double width)
    {
        width = Math.Min(width, workArea.Width);
        return new ScreenRect(workArea.X + ((workArea.Width - width) / 2), workArea.Y + (workArea.Height * TopShare), width, 0);
    }

    /// <summary>Moves a saved window corner the least needed to keep a window of <paramref name="size"/> inside the work area.</summary>
    public static ScreenPoint KeepOnScreen(ScreenRect workArea, ScreenPoint corner, ScreenSize size) => new(
        Math.Clamp(corner.X, workArea.X, Math.Max(workArea.X, workArea.Right - size.Width)),
        Math.Clamp(corner.Y, workArea.Y, Math.Max(workArea.Y, workArea.Bottom - size.Height)));

    public static ScreenRect FromSaved(ScreenRect workArea, double left, double top, ScreenSize size)
    {
        var x = workArea.X + (Math.Clamp(left, 0, 1) * workArea.Width);
        var y = workArea.Y + (Math.Clamp(top, 0, 1) * workArea.Height);
        x = Math.Clamp(x, workArea.X, Math.Max(workArea.X, workArea.Right - size.Width));
        y = Math.Clamp(y, workArea.Y, Math.Max(workArea.Y, workArea.Bottom - size.Height));
        return new ScreenRect(x, y, size.Width, size.Height);
    }

    /// <summary>
    /// Where to put the options window so the overlay preview stays visible next to it (design goal 4): to the right
    /// of the overlay if it fits, else to the left, else centered below it, always kept inside the work area.
    /// </summary>
    public static ScreenPoint Beside(ScreenRect overlay, ScreenSize window, ScreenRect workArea, double gap)
    {
        var topY = Math.Clamp(overlay.Y, workArea.Y, Math.Max(workArea.Y, workArea.Bottom - window.Height));
        if (overlay.Right + gap + window.Width <= workArea.Right)
        {
            return new ScreenPoint(overlay.Right + gap, topY);
        }

        if (overlay.X - gap - window.Width >= workArea.X)
        {
            return new ScreenPoint(overlay.X - gap - window.Width, topY);
        }

        var below = Math.Min(overlay.Bottom + gap, workArea.Bottom - window.Height);
        return new ScreenPoint(workArea.X + ((workArea.Width - window.Width) / 2), Math.Max(workArea.Y, below));
    }

    /// <summary>
    /// The first time Options opens (nothing saved yet): the overlay above the options window, <paramref name="gap"/>
    /// apart, the pair centered on the work area as one group (owner, 2026-12-20). Null when the pair is too tall.
    /// </summary>
    public static (ScreenPoint Top, ScreenPoint Bottom)? CenteredStack(ScreenRect workArea, ScreenSize top, ScreenSize bottom, double gap)
    {
        var height = top.Height + gap + bottom.Height;
        if (height > workArea.Height)
        {
            return null;
        }

        var y = workArea.Y + ((workArea.Height - height) / 2);
        return (
            new ScreenPoint(workArea.X + ((workArea.Width - top.Width) / 2), y),
            new ScreenPoint(workArea.X + ((workArea.Width - bottom.Width) / 2), y + top.Height + gap));
    }

    public static (double Left, double Top) ToSaved(ScreenRect workArea, ScreenPoint topLeft) => (
        Math.Clamp((topLeft.X - workArea.X) / workArea.Width, 0, 1),
        Math.Clamp((topLeft.Y - workArea.Y) / workArea.Height, 0, 1));
}
