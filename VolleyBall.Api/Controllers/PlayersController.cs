using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Models;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

public record AddPlayerRequest(string Name, string Position, string? Photo, int? JerseyNo, string Mobile);

[ApiController]
[Route("api/players")]
public class PlayersController(DataStore data, Commands commands) : ControllerBase
{
    /// <summary>All players, in registration order (players.json). No phone numbers.</summary>
    [HttpGet]
    public IReadOnlyList<Player> GetAll() => data.Players.Value;

    [HttpGet("{id}")]
    public ActionResult<Player> Get(string id) =>
        data.Players.Value.FirstOrDefault(p => p.Id == id) is { } player ? player : NotFound();

    /// <summary>The organiser registers a player with their mobile number. No team yet.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPost]
    public Task<Player> Add(AddPlayerRequest req) =>
        commands.AddPlayer(new NewPlayer(req.Name, req.Position, req.Photo, req.JerseyNo), req.Mobile);

    /// <summary>A logged-in person registers themselves, with the number they logged in with.</summary>
    [Authorize]
    [HttpPost("me")]
    public Task<Player> RegisterMe(NewPlayer player) => commands.RegisterSelf(player, User.Phone());

    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await commands.DeletePlayer(id);
        return NoContent();
    }

    /// <summary>Undoes the player's sale: back to the pool, the team gets the money back.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpPost("{id}/release")]
    public async Task<IActionResult> Release(string id)
    {
        await commands.Release(id);
        return NoContent();
    }
}
