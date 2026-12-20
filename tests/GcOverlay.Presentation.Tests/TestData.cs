using GcOverlay.Core.Localization;
using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;
using Microsoft.Extensions.Logging.Abstractions;

namespace GcOverlay.Presentation.Tests;

/// <summary>Shared builders: the real English strings, a fixed clock and sample data.</summary>
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    public static ILocalizer English { get; } =
        new JsonLocalizer(Path.Combine(AppContext.BaseDirectory, "Strings"), "en", NullLogger<JsonLocalizer>.Instance);

    /// <summary>A few Russian texts for tests that switch language; every other key falls back to English.</summary>
    public const string RussianSample = """
        {
          "language.name": "Русский",
          "notice.waitingForPlayers": "Игроки появятся сразу после пиков",
          "column.yourTeam": "Ваша команда",
          "column.enemies": "Противники",
          "header.lastGames": "Последние {0} {0:p:игра|игры|игр}",
          "row.heroPending": "Герой появится около 0:30",
          "options.feedNotInstalled": "Не установлен",
          "check.works": "✓ Работает",
          "update.upToDate": "У вас последняя версия",
          "firstrun.borderless": "Включите в Dota 2 оконный режим без рамки"
        }
        """;

    /// <summary>A localizer of the test's own (it may switch language): the real English texts plus <paramref name="others"/> (code, json).</summary>
    public static JsonLocalizer OwnLocalizer(params (string Code, string Json)[] others)
    {
        var folder = Directory.CreateTempSubdirectory("gco-l10n-").FullName;
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Strings", "en.json"), Path.Combine(folder, "en.json"));
        foreach (var (code, json) in others)
        {
            File.WriteAllText(Path.Combine(folder, code + ".json"), json);
        }

        return new JsonLocalizer(folder, "en", NullLogger<JsonLocalizer>.Instance);
    }

    public static JsonLocalizer EnglishAndRussian() => OwnLocalizer(("ru", RussianSample));

    public static HeroCatalog Heroes { get; } = HeroCatalog.LoadBundled();

    public static RosterPlayer Player(uint id = 1002u, int team = 2, int slot = 1, int? hero = 8, bool own = false, string? name = null) =>
        new(id, name ?? $"P{id}", team, slot, hero, own);

    public static GameRecord Game(ulong matchId, bool won, int hero = 8, int? perf = 60, int hoursAgo = 2, bool ranked = true, int? partySize = 1) =>
        new(matchId, Now.AddHours(-hoursAgo), hero, true, won, ranked, 12, 3, 9, 650, perf, partySize, null);

    public static PlayerHistory History(uint id, IEnumerable<GameRecord> games, bool isPublic = true, HistoryProvider provider = HistoryProvider.OpenDota, int? rankTier = 65) =>
        new(id, $"P{id}", rankTier, isPublic, 2000, games.ToList(), provider);

    public static PlayerStats Stats(
        uint id,
        LoadStage stage = LoadStage.Complete,
        PlayerHistory? history = null,
        SteamFacts? steam = null,
        Score? booster = null,
        Score? carried = null,
        IReadOnlyList<PartyLink>? party = null) =>
        new(id, stage, history, steam, booster, carried, party ?? [], null, null, null);

    public static Score ScoreOf(int percent, params Reason[] reasons) => new(percent, reasons, false);
}
