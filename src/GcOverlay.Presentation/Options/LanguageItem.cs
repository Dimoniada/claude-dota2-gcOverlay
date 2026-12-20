namespace GcOverlay.Presentation.Options;

public sealed record LanguageItem(string Code, string Name)
{
    public override string ToString() => Name;
}
