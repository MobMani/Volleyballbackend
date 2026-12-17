using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Models;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

[ApiController]
[Route("api/players")]
public class PlayersController(DataStore data) : ControllerBase
{
    /// <summary>All players, in registration order (players.json). No phone numbers.</summary>
    [HttpGet]
    public IReadOnlyList<Player> GetAll() => data.Players.Value;

    [HttpGet("{id}")]
    public ActionResult<Player> Get(string id) =>
        data.Players.Value.FirstOrDefault(p => p.Id == id) is { } player ? player : NotFound();
}
