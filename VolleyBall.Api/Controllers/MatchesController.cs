using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Models;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

[ApiController]
[Route("api/matches")]
public class MatchesController(DataStore data) : ControllerBase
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
}
