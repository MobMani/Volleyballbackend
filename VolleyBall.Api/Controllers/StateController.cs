using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Models;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

/// <summary>Everything the app shows, in one request, and live updates.</summary>
[ApiController]
[Route("api")]
public class StateController(DataStore data, ChangeFeed feed, ImageStore images) : ControllerBase
{
    /// <summary>
    /// The public data by area: tournament, rules, teams, players, matches, tournaments, entries,
    /// auction. ?areas=auction,players returns only those. Phone numbers are never in here.
    /// </summary>
    [HttpGet("state")]
    public ActionResult<Dictionary<string, object>> GetState([FromQuery] string? areas = null)
    {
        var wanted = string.IsNullOrWhiteSpace(areas)
            ? DataStore.PublicAreas
            : areas.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var unknown = wanted.Except(DataStore.PublicAreas).ToList();
        if (unknown.Count > 0) return BadRequest($"Unknown areas: {string.Join(", ", unknown)}");
        return wanted.Distinct().ToDictionary(a => a, a => data.PublicValue(a)!);
    }

    /// <summary>Server-sent events: "changed" with the areas that changed, after each change.</summary>
    [HttpGet("events")]
    public IResult Events(CancellationToken ct)
    {
        // Ask IIS and nginx not to hold the events back.
        Response.Headers["X-Accel-Buffering"] = "no";
        Response.Headers.CacheControl = "no-cache";
        return TypedResults.ServerSentEvents(feed.Subscribe(ct));
    }

    [HttpGet("tournaments")]
    public IReadOnlyList<TournamentEntry> GetTournaments() => data.Tournaments.Value;

    [HttpGet("auction")]
    public AuctionState GetAuction() => data.Auction.Value;

    /// <summary>Phone numbers of players and team bidders. Organiser only.</summary>
    [Authorize(Roles = Auth.TokenService.OrganiserRole)]
    [HttpGet("private")]
    public PrivateData GetPrivate() => data.Private.Value;

    /// <summary>An uploaded photo or logo.</summary>
    [HttpGet("uploads/{kind}/{file}")]
    [ResponseCache(Duration = 31536000)] // the name changes when the picture does
    public IActionResult GetUpload(string kind, string file) =>
        images.Find(kind, file) is { } path ? PhysicalFile(path, ImageStore.ContentType(file)) : NotFound();
}
