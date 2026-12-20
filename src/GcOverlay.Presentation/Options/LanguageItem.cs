namespace GcOverlay.Presentation.Options;

/// <summary>One entry of the language picker: the file's code (e.g. "pt-BR") and its native name (e.g. "Português (Brasil)").</summary>
public sealed record LanguageItem(string Code, string Name)
{
    /// <summary>The picker shows items as text, so an item reads as its native name.</summary>
    public override string ToString() => Name;
}
