using GcOverlay.Core.Scoring;
using GcOverlay.Presentation.Overlay;

namespace GcOverlay.Presentation.Tests.Overlay;

public class PartyGroupsTests
{
    private static readonly (uint Id, int Team)[] TenPlayers =
        [(1, 2), (2, 2), (3, 2), (4, 2), (5, 2), (6, 3), (7, 3), (8, 3), (9, 3), (10, 3)];

    private static PartyLink Link(uint a, uint b) => new(Math.Min(a, b), Math.Max(a, b), 3, 2);

    [Fact]
    public void Chained_partners_are_one_party()
    {
        var parties = PartyGroups.Number(TenPlayers, [Link(1, 2), Link(2, 3)]);

        Assert.Equal(1, parties[1]);
        Assert.Equal(1, parties[2]);
        Assert.Equal(1, parties[3]);
        Assert.False(parties.ContainsKey(4));
    }

    [Fact]
    public void Parties_are_numbered_top_to_bottom_left_column_first()
    {
        var parties = PartyGroups.Number(TenPlayers, [Link(4, 5), Link(1, 3), Link(6, 9), Link(7, 8)]);

        Assert.Equal([1, 1, 2, 2, 3, 4, 4, 3], new uint[] { 1, 3, 4, 5, 6, 7, 8, 9 }.Select(id => parties[id]));
    }

    [Fact]
    public void Partners_on_opposite_teams_are_no_party_in_this_match()
    {
        var parties = PartyGroups.Number(TenPlayers, [Link(1, 6)]);

        Assert.Empty(parties);
    }

    [Fact]
    public void Links_to_players_outside_the_match_are_ignored()
    {
        var parties = PartyGroups.Number(TenPlayers, [Link(1, 42)]);

        Assert.Empty(parties);
    }

    [Fact]
    public void Order_follows_the_list_so_the_left_team_can_be_dire()
    {
        (uint Id, int Team)[] direLeft = [(6, 3), (7, 3), (1, 2), (2, 2)];

        var parties = PartyGroups.Number(direLeft, [Link(1, 2), Link(6, 7)]);

        Assert.Equal(1, parties[6]);
        Assert.Equal(2, parties[1]);
    }
}
