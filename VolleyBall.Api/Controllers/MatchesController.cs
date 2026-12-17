using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Services;
using VolleyBall.Api.Models;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

[ApiController]
[Route("api/matches")]
public class MatchesController(DataStore data, Commands commands) : ControllerBase
{
    /// <summary>Fixtures and results by date (matches.json). ?status=upcoming|live|completed filters them.</summary>
    [HttpGet]
    public ActionResult<List<Match>> GetAll([FromQuery] string? status = null)
    {
        if (status is not null && !MatchStatus.All.Contains(status))
            return BadRequest($"status must be one of: {string.Join(", ", MatchStatus.All)}");
        return data.Matches.Value
            .Where(m => status is null || m.Status == status)
            .OrderBy(m => m.DateTime, StringComparer.Ordinal)
            .ToList();
    }

    [HttpGet("{id}")]
    public ActionResult<Match> Get(string id) =>
        data.Matches.Value.FirstOrDefault(m => m.Id == id) is { } match ? match : NotFound();

    /// <summary>Adds a fixture: homeId, awayId, dateTime ("2026-12-20T16:00"), venue.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPost]
    public Task<Match> Add(MatchDetails m) => commands.AddMatch(m);

    /// <summary>Changes who plays, when and where.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPut("{id}")]
    public Task<Match> Update(string id, MatchDetails m) => commands.UpdateMatch(id, m);

    /// <summary>Sets the status (upcoming, live, completed) and the set scores.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPut("{id}/score")]
    public Task<Match> SetScore(string id, MatchScore score) => commands.SetScore(id, score);

    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await commands.DeleteMatch(id);
        return NoContent();
    }
}
