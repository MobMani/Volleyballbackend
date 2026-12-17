using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Models;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

public record CaptainRequest(string PlayerId);
public record BidderRequest(string? Phone);

[ApiController]
[Route("api/teams")]
public class TeamsController(DataStore data, Commands commands) : ControllerBase
{
    /// <summary>All teams, in registration order (teams.json).</summary>
    [HttpGet]
    public IReadOnlyList<Team> GetAll() => data.Teams.Value;

    [HttpGet("{id}")]
    public ActionResult<Team> Get(string id) =>
        data.Teams.Value.FirstOrDefault(t => t.Id == id) is { } team ? team : NotFound();

    /// <summary>The team's squad.</summary>
    [HttpGet("{id}/players")]
    public ActionResult<List<Player>> GetSquad(string id)
    {
        if (data.Teams.Value.All(t => t.Id != id)) return NotFound();
        return data.Players.Value.Where(p => p.TeamId == id).ToList();
    }

    /// <summary>Registers a team. logo may be a data URL from the app's picture picker.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPost]
    public Task<Team> Add(NewTeam team) => commands.AddTeam(team);

    /// <summary>Deletes a team. Its players go back to the auction pool.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await commands.DeleteTeam(id);
        return NoContent();
    }

    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPut("{id}/captain")]
    public async Task<IActionResult> SetCaptain(string id, CaptainRequest req)
    {
        await commands.SetCaptain(id, req.PlayerId);
        return NoContent();
    }

    /// <summary>The number that may bid for the team in the auction room; empty for none.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPut("{id}/bidder")]
    public async Task<IActionResult> SetBidder(string id, BidderRequest req)
    {
        await commands.SetBidder(id, req.Phone);
        return NoContent();
    }
}
