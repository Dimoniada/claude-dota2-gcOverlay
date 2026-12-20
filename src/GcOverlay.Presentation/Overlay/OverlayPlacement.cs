namespace GcOverlay.Presentation.Overlay;

public readonly record struct ScreenRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;
}

public readonly record struct ScreenPoint(double X, double Y);

public readonly record struct ScreenSize(double Width, double Height);

public static class OverlayPlacement
{
    public const double BaseWidth = 660;

    private const double TopShare = 0.13;

    public static ScreenRect Default(ScreenRect workArea, double width)
    {
        width = Math.Min(width, workArea.Width);
        return new ScreenRect(workArea.X + ((workArea.Width - width) / 2), workArea.Y + (workArea.Height * TopShare), width, 0);
    }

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
