using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Models;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

[ApiController]
[Route("api/teams")]
public class TeamsController(DataStore data) : ControllerBase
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
}
