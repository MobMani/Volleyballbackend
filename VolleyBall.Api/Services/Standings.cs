using VolleyBall.Api.Models;

namespace VolleyBall.Api.Services;

/// <summary>
/// The points table and the data checks. A C# copy of src/app/services/standings.ts in the Angular app:
/// keep the two the same until the Angular app reads the table from the API.
/// </summary>
public static class Standings
{
    public static SetScore SetsWon(IReadOnlyList<SetScore> sets) => new()
    {
        Home = sets.Count(s => s.Home > s.Away),
        Away = sets.Count(s => s.Away > s.Home),
    };

    public static SetScore RallyTotals(IReadOnlyList<SetScore> sets) => new()
    {
        Home = sets.Sum(s => s.Home),
        Away = sets.Sum(s => s.Away),
    };

    public static int SetsNeeded(int bestOf) => bestOf / 2 + 1;

    /// <summary>Table points for each side, or null while the match has no winner.</summary>
    public static SetScore? MatchPoints(Match match, Tournament t)
    {
        var score = SetsWon(match.Sets);
        if (match.Status != MatchStatus.Completed || Math.Max(score.Home, score.Away) != SetsNeeded(t.BestOf))
            return null;

        // In a single-set match there is no deciding set, so a win is always a full win.
        var deciding = t.BestOf > 1 && match.Sets.Count == t.BestOf;
        var win = deciding ? t.Points.DecidingSetWin : t.Points.Win;
        var loss = deciding ? t.Points.DecidingSetLoss : t.Points.Loss;
        return score.Home > score.Away
            ? new SetScore { Home = win, Away = loss }
            : new SetScore { Home = loss, Away = win };
    }

    /// <summary>Ranked by matches won, points, set ratio, then rally-point ratio.</summary>
    public static List<Standing> Calculate(IEnumerable<Team> teams, IEnumerable<Match> matches, Tournament t)
    {
        var table = new Dictionary<string, Standing>();
        foreach (var team in teams) table[team.Id] = new Standing { TeamId = team.Id };

        foreach (var match in matches)
        {
            var points = MatchPoints(match, t);
            if (points is null
                || !table.TryGetValue(match.HomeId, out var home)
                || !table.TryGetValue(match.AwayId, out var away))
                continue;

            var sets = SetsWon(match.Sets);
            var rallies = RallyTotals(match.Sets);
            AddResult(home, sets.Home, sets.Away, rallies.Home, rallies.Away, points.Home);
            AddResult(away, sets.Away, sets.Home, rallies.Away, rallies.Home, points.Away);
        }

        var rows = table.Values.ToList();
        // List.Sort is not stable, so keep the team order for full ties, as the TS version does.
        var order = rows.Select((r, i) => (r, i)).ToDictionary(x => x.r, x => x.i);
        rows.Sort((a, b) =>
        {
            var c = b.Won.CompareTo(a.Won);
            if (c == 0) c = b.Points.CompareTo(a.Points);
            if (c == 0) c = CompareRatio(b.SetsWon, b.SetsLost, a.SetsWon, a.SetsLost);
            if (c == 0) c = CompareRatio(b.RalliesWon, b.RalliesLost, a.RalliesWon, a.RalliesLost);
            if (c == 0) c = order[a].CompareTo(order[b]);
            return c;
        });
        return rows;
    }

    private static void AddResult(Standing row, int setsFor, int setsAgainst, int ralliesFor, int ralliesAgainst, int points)
    {
        row.Played++;
        if (setsFor > setsAgainst) row.Won++;
        else row.Lost++;
        row.SetsWon += setsFor;
        row.SetsLost += setsAgainst;
        row.RalliesWon += ralliesFor;
        row.RalliesLost += ralliesAgainst;
        row.Points += points;
    }

    /// <summary>Positive when won1:lost1 is the better ratio. Cross-multiplying avoids dividing by zero.</summary>
    private static int CompareRatio(int won1, int lost1, int won2, int lost2) =>
        ((long)won1 * lost2 - (long)won2 * lost1).CompareTo(0);

    /// <summary>Finds typing mistakes in the JSON files. Returns one message per problem.</summary>
    public static List<string> FindDataProblems(Tournament tournament, IReadOnlyList<Team> teams,
        IReadOnlyList<Player> players, IReadOnlyList<Match> matches)
    {
        var problems = new List<string>();
        var teamIds = teams.Select(t => t.Id).ToHashSet();
        var playerTeams = new Dictionary<string, string>();
        foreach (var p in players) playerTeams[p.Id] = p.TeamId;
        var needed = SetsNeeded(tournament.BestOf);

        void Duplicates(string label, IEnumerable<string> ids)
        {
            var seen = new HashSet<string>();
            foreach (var id in ids)
                if (!seen.Add(id)) problems.Add($"Duplicate {label} id \"{id}\"");
        }
        Duplicates("team", teams.Select(t => t.Id));
        Duplicates("player", players.Select(p => p.Id));
        Duplicates("match", matches.Select(m => m.Id));

        if (tournament.BestOf is not (1 or 3 or 5))
            problems.Add($"Tournament: bestOf must be 1, 3 or 5, not {tournament.BestOf}");

        foreach (var team in teams)
        {
            if (!string.IsNullOrEmpty(team.CaptainId)
                && (!playerTeams.TryGetValue(team.CaptainId, out var captainTeam) || captainTeam != team.Id))
                problems.Add($"{team.Name}: captain \"{team.CaptainId}\" is not in this team");
        }
        foreach (var player in players)
        {
            if (!string.IsNullOrEmpty(player.TeamId) && !teamIds.Contains(player.TeamId))
                problems.Add($"Player {player.Name}: unknown team \"{player.TeamId}\"");
        }
        foreach (var match in matches)
        {
            var name = $"Match {match.Id}";
            foreach (var id in new[] { match.HomeId, match.AwayId })
                if (!teamIds.Contains(id)) problems.Add($"{name}: unknown team \"{id}\"");
            if (match.HomeId == match.AwayId) problems.Add($"{name}: a team cannot play itself");
            if (!System.DateTime.TryParse(match.DateTime, out _)) problems.Add($"{name}: invalid dateTime");
            if (!MatchStatus.All.Contains(match.Status)) problems.Add($"{name}: unknown status \"{match.Status}\"");
            if (match.Status == MatchStatus.Upcoming && match.Sets.Count > 0)
                problems.Add($"{name}: has set scores but is still \"upcoming\"");
            if (match.Status == MatchStatus.Completed)
            {
                var score = SetsWon(match.Sets);
                var high = Math.Max(score.Home, score.Away);
                var low = Math.Min(score.Home, score.Away);
                if (high != needed || low >= needed || high + low != match.Sets.Count)
                    problems.Add($"{name}: completed, but no team has won exactly {needed} set(s)");
            }
        }
        return problems;
    }
}
