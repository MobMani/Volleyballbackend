using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VolleyBall.Api.Models;

namespace VolleyBall.Api.Tests;

/// <summary>Log-in and who may do what, over HTTP.</summary>
public class AuthApiTests : IDisposable
{
    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    private record MeDto(string Phone, bool Organiser, string? PlayerId, string? BidderTeamId);

    private static async Task<string> Title(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("title").GetString()!;

    [Fact]
    public async Task Logs_in_with_the_code_and_says_who_is_logged_in()
    {
        var admin = await _api.LoggedIn("0000000000"); // typed without +91
        var me = await admin.GetFromJsonAsync<MeDto>("/api/auth/me");
        Assert.Equal(ApiFactory.Admin, me!.Phone);
        Assert.True(me.Organiser);

        var player = await _api.LoggedIn(ApiFactory.Player);
        Assert.False((await player.GetFromJsonAsync<MeDto>("/api/auth/me"))!.Organiser);
    }

    [Fact]
    public async Task Logs_in_with_only_the_number_when_no_code_is_required()
    {
        using var api = new ApiFactory { RequireCode = false };
        var http = api.CreateClient();
        var login = await http.PostAsJsonAsync("/api/auth/login", new { phone = "9876543210" });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ApiFactory.Player, body.GetProperty("user").GetProperty("phone").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task Refuses_a_wrong_code_and_numbers_it_cannot_send_sms_to()
    {
        var http = _api.CreateClient();
        await http.PostAsJsonAsync("/api/auth/code", new { phone = ApiFactory.Player });
        var wrong = await http.PostAsJsonAsync("/api/auth/login", new { phone = ApiFactory.Player, code = "000000" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("That code is not right. Check the SMS.", await Title(wrong));

        // No SMS provider is set up in the tests, and this is not a test number.
        var noSms = await http.PostAsJsonAsync("/api/auth/code", new { phone = "9111111111" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, noSms.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Only_the_organiser_can_register_teams_and_see_phone_numbers()
    {
        var team = new { name = "Smashers", shortName = "SMA", logo = "" };
        var anon = _api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/teams", team)).StatusCode);
        var player = await _api.LoggedIn(ApiFactory.Player);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync("/api/teams", team)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync("/api/private")).StatusCode);

        var admin = await _api.LoggedIn(ApiFactory.Admin);
        var created = await (await admin.PostAsJsonAsync("/api/teams", team)).Content.ReadFromJsonAsync<Team>();
        Assert.Equal("sma", created!.Id);
        (await admin.PostAsJsonAsync("/api/players",
            new { name = "Arjun", position = "Setter", photo = "", mobile = "9876543210" })).EnsureSuccessStatusCode();

        var priv = await admin.GetFromJsonAsync<PrivateData>("/api/private");
        Assert.Equal(ApiFactory.Player, priv!.Contacts["p1"]);
        Assert.DoesNotContain("9876543210", await anon.GetStringAsync("/api/state"));
    }

    [Fact]
    public async Task Gives_clear_messages_for_refused_changes()
    {
        var admin = await _api.LoggedIn(ApiFactory.Admin);
        var r = await admin.PostAsJsonAsync("/api/teams", new { name = "", shortName = "X" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("Team name is required.", await Title(r));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync("/api/teams/nobody")).StatusCode);
    }

    [Fact]
    public async Task A_person_registers_themselves_and_joins_a_tournament()
    {
        var admin = await _api.LoggedIn(ApiFactory.Admin);
        (await admin.PostAsJsonAsync("/api/tournaments",
            new { name = "Winter Cup", startDate = "2026-12-20", endDate = "", format = "league" })).EnsureSuccessStatusCode();

        var me = await _api.LoggedIn(ApiFactory.Player);
        Assert.Equal(HttpStatusCode.Forbidden, (await me.PostAsync("/api/tournaments/winter-cup/entries/me", null)).StatusCode);
        var player = await (await me.PostAsJsonAsync("/api/players/me", new { name = "Kiran", position = "Spiker" }))
            .Content.ReadFromJsonAsync<Player>();
        Assert.Equal("m9876543210", player!.Id);
        Assert.Equal("m9876543210", (await me.GetFromJsonAsync<MeDto>("/api/auth/me"))!.PlayerId);

        (await me.PostAsync("/api/tournaments/winter-cup/entries/me", null)).EnsureSuccessStatusCode();
        var state = await me.GetFromJsonAsync<JsonElement>("/api/state?areas=entries");
        Assert.Equal("m9876543210", state.GetProperty("entries").GetProperty("winter-cup")[0].GetString());
    }

    [Fact]
    public async Task A_bidder_enters_the_room_and_bids_from_their_phone()
    {
        var admin = await _api.LoggedIn(ApiFactory.Admin);
        await admin.PostAsJsonAsync("/api/teams", new { name = "Smashers", shortName = "SMA" });
        await admin.PostAsJsonAsync("/api/players", new { name = "Arjun", position = "Setter", mobile = ApiFactory.Player });
        await admin.PutAsJsonAsync("/api/teams/sma/bidder", new { phone = ApiFactory.Bidder });
        await admin.PostAsJsonAsync("/api/auction/lot", new { playerId = "p1" });

        var bidder = await _api.LoggedIn(ApiFactory.Bidder);
        Assert.Equal("sma", (await bidder.GetFromJsonAsync<MeDto>("/api/auth/me"))!.BidderTeamId);
        Assert.Equal(HttpStatusCode.Forbidden, (await bidder.PostAsJsonAsync("/api/auction/lot", new { playerId = "p1" })).StatusCode);
        (await bidder.PostAsync("/api/room/me", null)).EnsureSuccessStatusCode();
        (await bidder.PostAsJsonAsync("/api/room/bids", new { playerId = "p1", amount = 20 })).EnsureSuccessStatusCode();
        var late = await bidder.PostAsJsonAsync("/api/room/bids", new { playerId = "p1", amount = 20 });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);

        (await admin.PostAsync("/api/auction/sell", null)).EnsureSuccessStatusCode();
        var p1 = await admin.GetFromJsonAsync<Player>("/api/players/p1");
        Assert.Equal(("sma", 20), (p1!.TeamId, p1.SoldPrice));
    }

    [Fact]
    public async Task Saves_a_picked_photo_as_a_file_and_serves_it()
    {
        var admin = await _api.LoggedIn(ApiFactory.Admin);
        var png = Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        var team = await (await admin.PostAsJsonAsync("/api/teams",
            new { name = "Smashers", shortName = "SMA", logo = "data:image/png;base64," + png })).Content.ReadFromJsonAsync<Team>();
        Assert.Matches("^/api/uploads/teams/sma-[0-9a-f]{10}\\.png$", team!.Logo);

        var file = await _api.CreateClient().GetAsync(team.Logo);
        Assert.Equal("image/png", file.Content.Headers.ContentType!.MediaType);
        Assert.Equal(7, (await file.Content.ReadAsByteArrayAsync()).Length);

        var bad = await admin.PostAsJsonAsync("/api/teams", new { name = "X", shortName = "X", logo = "javascript:alert(1)" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/uploads/teams/..%2Fprivate.json")).StatusCode);
    }

    [Fact]
    public async Task Tells_open_apps_what_changed()
    {
        var http = _api.CreateClient();
        using var events = await http.GetStreamAsync("/api/events");
        using var reader = new StreamReader(events);
        async Task<string> NextEvent()
        {
            var lines = new List<string>();
            for (var line = await reader.ReadLineAsync(); line != ""; line = await reader.ReadLineAsync()) lines.Add(line!);
            return string.Join("|", lines);
        }
        Assert.Equal("event: ready|data: ", await NextEvent());

        var admin = await _api.LoggedIn(ApiFactory.Admin);
        await admin.PostAsJsonAsync("/api/players", new { name = "Arjun", position = "Setter", mobile = ApiFactory.Player });
        var changed = await NextEvent().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.StartsWith("event: changed|data: ", changed);
        Assert.Equal(["players", "private"], changed["event: changed|data: ".Length..].Split(',').Order());
    }
}
