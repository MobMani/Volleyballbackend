using System.Net;
using System.Net.Http.Json;
using VolleyBall.Api.Models;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Tests;

public class SetRulesTests
{
    private static readonly Tournament Best5 = new() { BestOf = 5 };

    private static List<SetScore> Sets(string scores) =>
        scores == "" ? [] : scores.Split(' ').Select(s => s.Split('-').Select(int.Parse).ToArray())
            .Select(p => new SetScore { Home = p[0], Away = p[1] }).ToList();

    private static string? Check(string status, string scores, Tournament? t = null) =>
        SetRules.CheckMatch(status, Sets(scores), t ?? Best5);

    [Theory]
    [InlineData("25-20 25-18 25-22")]
    [InlineData("25-20 20-25 25-23 23-25 15-13")] // the 5th set goes to 15
    [InlineData("26-24 30-28 25-0")] // close sets go on until a 2-point lead
    [InlineData("1-25 1-25 1-25")]
    public void Accepts_finished_matches(string scores) => Assert.Null(Check("completed", scores));

    [Theory]
    [InlineData("25-20 25-18", "needs a team to win 3 sets")]
    [InlineData("25-20 25-18 24-22", "Set 3 is not finished")]
    [InlineData("25-20 25-18 25-24", "Set 3 is not finished")]
    [InlineData("25-20 25-18 25-22 25-10", "Set 4 was not needed")]
    [InlineData("30-20 25-18 25-22", "Set 1: Past 25 the set ends at a 2-point lead")]
    [InlineData("25-20 20-25 25-23 23-25 25-20", "Set 5: Past 15")]
    public void Refuses_impossible_results(string scores, string message) =>
        Assert.Contains(message, Check("completed", scores));

    [Fact]
    public void A_live_match_may_have_its_last_set_going_on()
    {
        Assert.Null(Check("live", ""));
        Assert.Null(Check("live", "25-20 12-10"));
        Assert.Contains("Set 1 is not finished", Check("live", "20-20 12-10"));
        Assert.Contains("has no set scores", Check("upcoming", "12-10"));
        Assert.Contains("status must be", Check("finished", ""));
    }

    [Fact]
    public void Uses_the_set_points_from_tournament_json()
    {
        var short3 = new Tournament { BestOf = 3, SetPoints = 21, DecidingSetPoints = 11 };
        Assert.Null(Check("completed", "21-15 19-21 11-9", short3));
        Assert.Contains("Set 1 is not finished", Check("completed", "20-15 21-19", short3));
        Assert.Null(Check("completed", "25-23", new Tournament { BestOf = 1 })); // one set goes to 25
    }
}

public class MatchCommandsTests
{
    private readonly DataStore _data = new(TestData.NewFolder(), TestData.Json);
    private readonly Commands _c;

    public MatchCommandsTests() => _c = new Commands(_data, new ImageStore(_data));

    private async Task TwoTeams()
    {
        await _c.AddTeam(new NewTeam("Smashers", "SMA", ""));
        await _c.AddTeam(new NewTeam("Spikers", "SPK", ""));
    }

    [Fact]
    public async Task Adds_a_fixture_and_numbers_it()
    {
        await TwoTeams();
        var m = await _c.AddMatch(new MatchDetails("sma", "spk", "2026-12-20T16:00", " Main Court "));
        Assert.Equal(("1", "upcoming", "Main Court"), (m.Id, m.Status, m.Venue));
        Assert.Equal("2", (await _c.AddMatch(new MatchDetails("spk", "sma", "2026-12-21T16:00", ""))).Id);
    }

    [Fact]
    public async Task Refuses_unknown_teams_a_team_playing_itself_and_a_bad_date()
    {
        await TwoTeams();
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() =>
            _c.AddMatch(new MatchDetails("sma", "nobody", "2026-12-20T16:00", "")))).Status);
        await Assert.ThrowsAsync<AppException>(() => _c.AddMatch(new MatchDetails("sma", "sma", "2026-12-20T16:00", "")));
        await Assert.ThrowsAsync<AppException>(() => _c.AddMatch(new MatchDetails("sma", "spk", "20/12/2026", "")));
    }

    [Fact]
    public async Task Enters_a_live_score_then_the_result_and_the_table_follows()
    {
        await TwoTeams();
        var m = await _c.AddMatch(new MatchDetails("sma", "spk", "2026-12-20T16:00", ""));
        await _c.SetScore(m.Id, new MatchScore("live", [new SetScore { Home = 12, Away = 10 }]));
        Assert.Equal("live", _data.Matches.Value[0].Status);

        var bad = await Assert.ThrowsAsync<AppException>(() =>
            _c.SetScore(m.Id, new MatchScore("completed", [new SetScore { Home = 25, Away = 20 }])));
        Assert.Contains("needs a team to win 3 sets", bad.Message);
        Assert.Equal(12, _data.Matches.Value[0].Sets[0].Home); // nothing saved

        await _c.SetScore(m.Id, new MatchScore("completed",
            [new() { Home = 25, Away = 20 }, new() { Home = 25, Away = 18 }, new() { Home = 25, Away = 22 }]));
        var table = Standings.Calculate(_data.Teams.Value, _data.Matches.Value, _data.Tournament.Value);
        Assert.Equal(("sma", 3), (table[0].TeamId, table[0].Points));
    }

    [Fact]
    public async Task Editing_details_keeps_the_score_and_a_team_with_matches_cannot_be_deleted()
    {
        await TwoTeams();
        var m = await _c.AddMatch(new MatchDetails("sma", "spk", "2026-12-20T16:00", ""));
        await _c.SetScore(m.Id, new MatchScore("live", [new SetScore { Home = 3, Away = 1 }]));
        await _c.UpdateMatch(m.Id, new MatchDetails("spk", "sma", "2026-12-20T17:30", "Court 2"));
        var saved = _data.Matches.Value[0];
        Assert.Equal(("spk", "2026-12-20T17:30", "Court 2", 3), (saved.HomeId, saved.DateTime, saved.Venue, saved.Sets[0].Home));

        Assert.Contains("Delete its matches first", (await Assert.ThrowsAsync<AppException>(() => _c.DeleteTeam("sma"))).Message);
        await _c.DeleteMatch(m.Id);
        await _c.DeleteTeam("sma");
    }
}

public class MatchApiTests : IDisposable
{
    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Only_the_organiser_can_add_matches_and_enter_scores()
    {
        var admin = await _api.LoggedIn(ApiFactory.Admin);
        await admin.PostAsJsonAsync("/api/teams", new { name = "Smashers", shortName = "SMA" });
        await admin.PostAsJsonAsync("/api/teams", new { name = "Spikers", shortName = "SPK" });
        var fixture = new { homeId = "sma", awayId = "spk", dateTime = "2026-12-20T16:00", venue = "Main" };

        var player = await _api.LoggedIn(ApiFactory.Player);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync("/api/matches", fixture)).StatusCode);

        var m = await (await admin.PostAsJsonAsync("/api/matches", fixture)).Content.ReadFromJsonAsync<Match>();
        var score = new { status = "completed", sets = new[] { new { home = 25, away = 20 }, new { home = 25, away = 10 }, new { home = 25, away = 5 } } };
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PutAsJsonAsync($"/api/matches/{m!.Id}/score", score)).StatusCode);
        (await admin.PutAsJsonAsync($"/api/matches/{m.Id}/score", score)).EnsureSuccessStatusCode();

        var table = await player.GetFromJsonAsync<List<Standing>>("/api/standings");
        Assert.Equal(("sma", 1, 3), (table![0].TeamId, table[0].Won, table[0].Points));
    }
}
