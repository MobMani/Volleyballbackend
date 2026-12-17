using VolleyBall.Api.Models;
using VolleyBall.Api.Services;

namespace VolleyBall.Api.Tests;

/// <summary>The same cases as src/app/services/standings.spec.ts in the Angular app.</summary>
public class StandingsTests
{
    private static readonly Tournament T = new()
    {
        Name = "Test",
        StartDate = "2026-01-01",
        EndDate = "2026-01-02",
        BestOf = 5,
        Points = new PointsConfig { Win = 3, DecidingSetWin = 2, DecidingSetLoss = 1, Loss = 0 },
    };

    private static Team Team(string id) => new() { Id = id, Name = id, ShortName = id };

    private static Match Match(string home, string away, string scores, string status = MatchStatus.Completed,
        string? id = null) => new()
    {
        Id = id ?? home + away + scores,
        HomeId = home,
        AwayId = away,
        DateTime = "2026-01-01T10:00",
        Status = status,
        Sets = scores.Split(' ').Select(s => s.Split('-').Select(int.Parse).ToArray())
            .Select(p => new SetScore { Home = p[0], Away = p[1] }).ToList(),
    };

    private static (int, int)? Points(Match m, Tournament t) =>
        Standings.MatchPoints(m, t) is { } p ? (p.Home, p.Away) : null;

    [Fact]
    public void Gives_3_0_for_a_win_in_three_or_four_sets()
    {
        Assert.Equal((3, 0), Points(Match("a", "b", "25-1 25-1 25-1"), T));
        Assert.Equal((0, 3), Points(Match("a", "b", "1-25 25-1 1-25 1-25"), T));
    }

    [Fact]
    public void Gives_2_1_when_the_deciding_set_is_played() =>
        Assert.Equal((2, 1), Points(Match("a", "b", "25-1 1-25 25-1 1-25 15-9"), T));

    [Fact]
    public void Supports_best_of_3()
    {
        var t3 = new Tournament { BestOf = 3, Points = T.Points };
        Assert.Equal((3, 0), Points(Match("a", "b", "25-1 25-1"), t3));
        Assert.Equal((1, 2), Points(Match("a", "b", "25-1 1-25 9-15"), t3));
    }

    [Fact]
    public void Gives_nothing_until_the_match_is_completed()
    {
        Assert.Null(Points(Match("a", "b", "25-1 25-1 25-1", MatchStatus.Live), T));
        Assert.Null(Points(Match("a", "b", "25-1 25-1"), T));
    }

    [Fact]
    public void Ranks_by_matches_won_before_points()
    {
        // b wins twice 3-2 (4 pts). a wins once 3-0 and loses twice 2-3 (5 pts).
        var table = Standings.Calculate(
            [Team("a"), Team("b"), Team("c")],
            [
                Match("b", "a", "25-1 1-25 25-1 1-25 15-9", id: "1"),
                Match("b", "a", "25-1 1-25 25-1 1-25 15-9", id: "2"),
                Match("a", "c", "25-1 25-1 25-1"),
            ],
            T);
        Assert.Equal(
            [("b", 2, 4), ("a", 1, 5), ("c", 0, 0)],
            table.Select(s => (s.TeamId, s.Won, s.Points)));
    }

    [Fact]
    public void Breaks_ties_by_set_ratio_then_rally_ratio()
    {
        var bySets = Standings.Calculate(
            [Team("a"), Team("b"), Team("c"), Team("d")],
            [Match("a", "c", "25-1 1-25 25-1 25-1"), Match("b", "d", "25-20 25-20 25-20")],
            T);
        Assert.Equal("b", bySets[0].TeamId);

        var byRallies = Standings.Calculate(
            [Team("a"), Team("b"), Team("c"), Team("d")],
            [Match("a", "c", "25-20 25-20 25-20"), Match("b", "d", "25-10 25-10 25-10")],
            T);
        Assert.Equal("b", byRallies[0].TeamId);
    }

    [Fact]
    public void Finds_no_mistakes_in_App_Data()
    {
        // Checks the real files, so "dotnet test" also checks your edits.
        var data = TestData.OpenAppData();
        Assert.Empty(Standings.FindDataProblems(
            data.Tournament.Value, data.Teams.Value, data.Players.Value, data.Matches.Value));
    }

    [Fact]
    public void Reports_an_unknown_team_and_an_unfinished_completed_match()
    {
        var problems = Standings.FindDataProblems(T, [Team("a")], [], [Match("a", "nobody", "25-1", id: "99")]);
        Assert.Equal(2, problems.Count);
        Assert.Contains("nobody", problems[0]);
    }
}
