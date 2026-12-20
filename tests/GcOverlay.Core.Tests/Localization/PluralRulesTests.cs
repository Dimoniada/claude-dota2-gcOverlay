using GcOverlay.Core.Localization;

namespace GcOverlay.Core.Tests.Localization;

public class PluralRulesTests
{
    [Theory]
    [InlineData("ru", 1, "one")]
    [InlineData("ru", 21, "one")]
    [InlineData("ru", 101, "one")]
    [InlineData("ru", 2, "few")]
    [InlineData("ru", 4, "few")]
    [InlineData("ru", 22, "few")]
    [InlineData("ru", 0, "many")]
    [InlineData("ru", 5, "many")]
    [InlineData("ru", 11, "many")]
    [InlineData("ru", 12, "many")]
    [InlineData("ru", 14, "many")]
    [InlineData("ru", 25, "many")]
    [InlineData("ru", 111, "many")]
    [InlineData("uk", 1, "one")]
    [InlineData("uk", 3, "few")]
    [InlineData("uk", 11, "many")]
    [InlineData("uk", 50, "many")]
    [InlineData("en", 1, "one")]
    [InlineData("en", 0, "other")]
    [InlineData("en", 2, "other")]
    [InlineData("es", 1, "one")]
    [InlineData("es", 5, "other")]
    [InlineData("pt-BR", 0, "one")]
    [InlineData("pt-BR", 1, "one")]
    [InlineData("pt-BR", 2, "other")]
    [InlineData("zh-CN", 1, "other")]
    [InlineData("zh-CN", 5, "other")]
    [InlineData("xx", 1, "one")]
    [InlineData("xx", 7, "other")]
    public void Category_follows_the_language(string language, long n, string expected) =>
        Assert.Equal(expected, PluralRules.Category(language, n));

    [Theory]
    [InlineData("en", 2)]
    [InlineData("es", 2)]
    [InlineData("pt-BR", 2)]
    [InlineData("ru", 3)]
    [InlineData("uk", 3)]
    [InlineData("zh-CN", 1)]
    public void Form_count_per_language(string language, int count) =>
        Assert.Equal(count, PluralRules.FormCount(language));

    [Fact]
    public void Negative_numbers_use_their_size() => Assert.Equal("few", PluralRules.Category("ru", -2));
}
