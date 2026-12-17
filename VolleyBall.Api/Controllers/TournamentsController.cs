using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Models;
using VolleyBall.Api.Services;

namespace VolleyBall.Api.Controllers;

/// <summary>Tournaments created in the app, and the players who joined them.</summary>
[ApiController]
[Route("api/tournaments")]
public class TournamentsController(Commands commands) : ControllerBase
{
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPost]
    public Task<TournamentEntry> Add(NewTournament t) => commands.AddTournament(t);

    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await commands.DeleteTournament(id);
        return NoContent();
    }

    /// <summary>The logged-in player joins.</summary>
    [Authorize]
    [HttpPost("{id}/entries/me")]
    public async Task<IActionResult> Join(string id)
    {
        await commands.JoinTournament(id, User.Phone());
        return NoContent();
    }

    /// <summary>The logged-in player leaves.</summary>
    [Authorize]
    [HttpDelete("{id}/entries/me")]
    public async Task<IActionResult> Leave(string id)
    {
        await commands.LeaveTournament(id, User.Phone());
        return NoContent();
    }
}
