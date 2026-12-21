using GcOverlay.Presentation.Common;

namespace GcOverlay.Presentation.Tests.Common;

public class CutTextHintTests
{
    [Fact]
    public void Hint_that_repeats_a_fully_shown_text_stays_hidden() =>
        Assert.False(CutTextHint.ShouldShow("Players appear right after picks", "Players appear right after picks", textWidth: 180, shownWidth: 400));

    [Fact]
    public void Hint_that_repeats_a_cut_text_shows() =>
        Assert.True(CutTextHint.ShouldShow("wwwwwwwwwwwwwwwwwwww", "wwwwwwwwwwwwwwwwwwww", textWidth: 150, shownWidth: 74));

    [Fact]
    public void Hint_with_its_own_information_always_shows() =>
        Assert.True(CutTextHint.ShouldShow("7-3", "7-3 in the last 10 games, newest on the left", textWidth: 20, shownWidth: 140));

    [Fact]
    public void Rounding_doesnt_count_as_cut() =>
        Assert.False(CutTextHint.ShouldShow("Player 2", "Player 2", textWidth: 52.3, shownWidth: 52));
}
