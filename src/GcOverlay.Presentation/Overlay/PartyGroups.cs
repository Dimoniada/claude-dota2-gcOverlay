using GcOverlay.Core.Scoring;

namespace GcOverlay.Presentation.Overlay;

public static class PartyGroups
{
    public static IReadOnlyDictionary<uint, int> Number(IReadOnlyList<(uint Id, int Team)> ordered, IEnumerable<PartyLink> links)
    {
        var team = ordered.ToDictionary(p => p.Id, p => p.Team);
        var root = ordered.ToDictionary(p => p.Id, p => p.Id);
        uint Find(uint id) => root[id] == id ? id : root[id] = Find(root[id]);

        var linked = new HashSet<uint>();
        foreach (var link in links)
        {
            if (team.TryGetValue(link.A, out var teamA) && team.TryGetValue(link.B, out var teamB) && teamA == teamB)
            {
                root[Find(link.A)] = Find(link.B);
                linked.Add(link.A);
                linked.Add(link.B);
            }
        }

        var numbers = new Dictionary<uint, int>();
        var byGroup = new Dictionary<uint, int>();
        foreach (var (id, _) in ordered.Where(p => linked.Contains(p.Id)))
        {
            var group = Find(id);
            if (!byGroup.TryGetValue(group, out var number))
            {
                number = byGroup[group] = byGroup.Count + 1;
            }

            numbers[id] = number;
        }

        return numbers;
    }
}
