using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace GcOverlay.Presentation.Tests;

public class XamlRulesTests
{
    private static string AppFolder([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "src", "GcOverlay.App"));

    private static IEnumerable<(string File, XDocument Doc)> Layouts() =>
        Directory.GetFiles(AppFolder(), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Select(f => (Path.GetFileName(f), XDocument.Load(f)));

    [Fact]
    public void Every_text_that_can_be_cut_has_a_hover_hint()
    {
        var missing = new List<string>();
        foreach (var (file, doc) in Layouts())
        {
            missing.AddRange(doc.Descendants()
                .Where(e => e.Attribute("TextTrimming") is { Value: not "None" } && e.Attribute("ToolTip") is null)
                .Select(e => $"{file}: {e.Name.LocalName} {e.Attribute("Text")?.Value}"));

            missing.AddRange(doc.Descendants().Where(e => e.Name.LocalName == "Style")
                .Where(style => Setters(style).Any(s => s.Property == "TextTrimming" && s.Value != "None")
                    && Setters(style).All(s => s.Property != "ToolTip"))
                .Select(style => $"{file}: style {style.Attributes().FirstOrDefault(a => a.Name.LocalName == "Key")?.Value}"));
        }

        Assert.True(Layouts().Count() >= 4, "window layouts not found");
        Assert.Empty(missing);
    }

    private static IEnumerable<(string? Property, string? Value)> Setters(XElement style) =>
        style.Elements().Where(e => e.Name.LocalName == "Setter")
            .Select(s => (s.Attribute("Property")?.Value, s.Attribute("Value")?.Value));
}
