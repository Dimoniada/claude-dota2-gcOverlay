namespace GcOverlay.Presentation.Common;

public static class CutTextHint
{
    private const double Tolerance = 1;

    public static bool ShouldShow(string? text, object? hint, double textWidth, double shownWidth) =>
        hint is not string repeated || repeated != text || textWidth > shownWidth + Tolerance;
}
