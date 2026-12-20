using GcOverlay.Core.Updates;

namespace GcOverlay.Core.Tests.Updates;

public class AppVersionTests
{
    [Theory]
    [InlineData("1.0", 1, 0)]
    [InlineData("v1.10", 1, 10)]
    [InlineData("V2.3", 2, 3)]
    [InlineData("1.0.0.0", 1, 0)]
    [InlineData(" 3 ", 3, 0)]
    public void Version_parses_two_part_and_tag_forms(string text, int major, int minor)
    {
        Assert.True(AppVersion.TryParse(text, out var version));
        Assert.Equal(new AppVersion(major, minor), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v")]
    [InlineData("one.two")]
    [InlineData("1.-2")]
    public void Version_rejects_garbage(string? text) => Assert.False(AppVersion.TryParse(text, out _));

    [Fact]
    public void Version_compares_numerically()
    {
        Assert.True(new AppVersion(1, 10).CompareTo(new AppVersion(1, 9)) > 0);
        Assert.True(new AppVersion(2, 0) > new AppVersion(1, 99));
        Assert.True(new AppVersion(1, 0) < new AppVersion(1, 1));
    }

    [Fact]
    public void Version_to_string_has_two_numbers() => Assert.Equal("1.0", new AppVersion(1, 0).ToString());
}
