using System.Globalization;
using System.Text;

namespace GcOverlay.Core.Stats.Stratz;

/// <summary>
/// Builds one GraphQL query for all players, one alias per player (<c>p0</c>, <c>p1</c>, …). Only numbers go into the
/// text, so nothing can be injected.
/// </summary>
public static class StratzQuery
{
    public static string Build(IReadOnlyList<uint> accountIds, int games)
    {
        var take = games.ToString(CultureInfo.InvariantCulture);
        var query = new StringBuilder("query {\n");
        for (var i = 0; i < accountIds.Count; i++)
        {
            var id = accountIds[i].ToString(CultureInfo.InvariantCulture);
            query.Append(CultureInfo.InvariantCulture, $$"""
                  p{{i}}: player(steamAccountId: {{id}}) {
                    steamAccountId matchCount
                    steamAccount { name isAnonymous seasonRank }
                    matches(request: { take: {{take}}, lobbyTypeIds: [0, 7], gameModeIds: [1, 2, 3, 4, 5, 16, 22] }) {
                      id didRadiantWin startDateTime durationSeconds lobbyType
                      players(steamAccountId: {{id}}) { heroId isRadiant isVictory kills deaths assists goldPerMinute imp partyId }
                    }
                  }

                """);
        }

        return query.Append('}').ToString();
    }
}
