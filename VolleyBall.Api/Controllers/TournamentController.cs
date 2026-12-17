using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Models;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

/// <summary>The tournament settings, rules and points table.</summary>
[ApiController]
[Route("api")]
public class TournamentController(DataStore data) : ControllerBase
{
    /// <summary>Name, dates, best-of and points per result (tournament.json).</summary>
    [HttpGet("tournament")]
    public Tournament GetTournament() => data.Tournament.Value;

    /// <summary>Text for the Rules page (rules.json).</summary>
    [HttpGet("rules")]
    public IReadOnlyList<Rule> GetRules() => data.Rules.Value;

    /// <summary>The points table, worked out from the completed matches.</summary>
    [HttpGet("standings")]
    public List<Standing> GetStandings() =>
        Standings.Calculate(data.Teams.Value, data.Matches.Value, data.Tournament.Value);
}
