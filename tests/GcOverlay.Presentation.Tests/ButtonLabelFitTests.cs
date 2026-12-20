using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace GcOverlay.Presentation.Tests;

/// <summary>
/// Texts in fixed-width places fit in every language (design 6.8), measured the way the windows draw them (Segoe UI).
/// The rooms come from the Options layout: buttons 84 / 176 px with 8 px on each side; section buttons leave 103 px
/// for the name (150 px wide, margins, icon); a key row leaves 174 px next to its Check button and key box.
/// </summary>
public class ButtonLabelFitTests
{
    private static readonly (string[] Keys, double Size, double Room, object[] Args)[] Places =
    [
        ([StringKeys.OptionsChange, StringKeys.OptionsCheck, StringKeys.OptionsReinstall, StringKeys.OptionsCancel, StringKeys.OptionsSave, StringKeys.FirstRunDone], 12, 84 - 16, []),
        ([StringKeys.OptionsCheckUpdates, StringKeys.FirstRunInstall, StringKeys.FirstRunChooseFolder], 12, 176 - 16, []),
        ([StringKeys.UpdateInstall], 12, 176 - 16, ["1.10"]),
        (["section.general", "section.overlay", "section.dataSources", "section.update"], 13, 103, []),
        ([StringKeys.OptionsSteamKey, StringKeys.OptionsStratzToken, StringKeys.OptionsOpenDotaKey], 12.5, 174, []),
        ([StringKeys.OptionsSteamKeyHint, StringKeys.OptionsStratzTokenHint, StringKeys.OptionsOpenDotaKeyHint, StringKeys.CheckWorks,
          StringKeys.CheckLimited, StringKeys.CheckEmptyKey, StringKeys.CheckEmptyToken, StringKeys.CheckChecking], 11, 174, []),
        ([StringKeys.CheckRejectedKey, StringKeys.CheckRejectedToken, StringKeys.CheckUnreachable], 11, 174, ["OpenDota"]),
        // The language box is 176 px with centered text and the arrow at the right: 140 px keep the name clear of it.
        (["language.name"], 12, 140, []),
    ];

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Strings");

    public static TheoryData<string> Languages =>
        [.. Directory.GetFiles(Folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!)];

    private static double Width(string text, double size) =>
        new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Brushes.White, 1.0)
            .WidthIncludingTrailingWhitespace;

    [Theory]
    [MemberData(nameof(Languages))]
    public void Fixed_width_texts_fit(string code)
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Folder, code + ".json")))!;
        var tooLong = new List<string>();
        foreach (var (keys, size, room, args) in Places)
        {
            foreach (var key in keys)
            {
                var text = args.Length > 0 ? string.Format(CultureInfo.InvariantCulture, texts[key], args) : texts[key];
                var width = Width(text, size);
                if (width > room)
                {
                    tooLong.Add($"{key}: \"{text}\" is {width:F0} px, room {room:F0}");
                }
            }
        }

        Assert.True(tooLong.Count == 0, $"{code}: {string.Join("; ", tooLong)}");
    }
}
