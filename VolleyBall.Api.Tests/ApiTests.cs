using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using VolleyBall.Api.Models;

namespace VolleyBall.Api.Tests;

/// <summary>Starts the API on a copy of the data and calls it over HTTP.</summary>
public class ApiTests : IDisposable
{
    private readonly string _folder = TestData.NewFolder();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _http;

    public ApiTests()
    {
        File.WriteAllText(Path.Combine(_folder, "tournament.json"), """
            { "name": "Test Cup", "startDate": "2026-01-01", "endDate": "", "bestOf": 3,
              "points": { "win": 3, "decidingSetWin": 2, "decidingSetLoss": 1, "loss": 0 } }
            """);
        File.WriteAllText(Path.Combine(_folder, "teams.json"), """
            [ { "id": "a", "name": "Aces", "shortName": "ACE", "logo": "" },
              { "id": "b", "name": "Blockers", "shortName": "BLK", "logo": "", "captainId": "p1" } ]
            """);
        File.WriteAllText(Path.Combine(_folder, "players.json"), """
            [ { "id": "p1", "teamId": "b", "name": "Arjun", "position": "Setter", "photo": "", "soldPrice": 40 },
              { "id": "p2", "teamId": "", "name": "Dev", "position": "Libero", "photo": "" } ]
            """);
        File.WriteAllText(Path.Combine(_folder, "matches.json"), """
            [ { "id": "2", "homeId": "a", "awayId": "b", "dateTime": "2026-01-02T10:00", "venue": "Court 1",
                "status": "upcoming", "sets": [] },
              { "id": "1", "homeId": "a", "awayId": "b", "dateTime": "2026-01-01T10:00", "venue": "Court 1",
                "status": "completed", "sets": [ { "home": 20, "away": 25 }, { "home": 18, "away": 25 } ] } ]
            """);
        // rules.json is left out: the API creates it empty.

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("DataFolder", _folder));
        _http = _factory.CreateClient();
    }

    public void Dispose()
    {
        _http.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Serves_the_tournament_and_creates_missing_files()
    {
        var t = await _http.GetFromJsonAsync<Tournament>("/api/tournament");
        Assert.Equal("Test Cup", t!.Name);
        Assert.Empty((await _http.GetFromJsonAsync<List<Rule>>("/api/rules"))!);
        Assert.True(File.Exists(Path.Combine(_folder, "rules.json")));
    }

    [Fact]
    public async Task Serves_teams_players_and_squads_in_the_angular_shape()
    {
        var json = await _http.GetStringAsync("/api/players");
        Assert.Contains("\"teamId\": \"b\"", json);
        Assert.DoesNotContain("jerseyNo", json); // optional fields are left out, as in the files

        var squad = await _http.GetFromJsonAsync<List<Player>>("/api/teams/b/players");
        Assert.Equal("p1", Assert.Single(squad!).Id);
        Assert.Equal("p1", (await _http.GetFromJsonAsync<Team>("/api/teams/b"))!.CaptainId);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/teams/nobody")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/players/nobody")).StatusCode);
    }

    [Fact]
    public async Task Serves_matches_by_date_and_filters_by_status()
    {
        var all = await _http.GetFromJsonAsync<List<Match>>("/api/matches");
        Assert.Equal(["1", "2"], all!.Select(m => m.Id));

        var done = await _http.GetFromJsonAsync<List<Match>>("/api/matches?status=completed");
        Assert.Equal("1", Assert.Single(done!).Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync("/api/matches?status=finished")).StatusCode);
    }

    [Fact]
    public async Task Works_out_the_standings()
    {
        var table = (await _http.GetFromJsonAsync<List<Standing>>("/api/standings"))!;
        Assert.Equal(["b", "a"], table.Select(s => s.TeamId));
        Assert.Equal(3, table[0].Points);
    }

    [Fact]
    public async Task Lets_the_angular_dev_server_call_it()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/teams");
        request.Headers.Add("Origin", "http://localhost:4200");
        var response = await _http.SendAsync(request);
        Assert.Equal("http://localhost:4200", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }
}
