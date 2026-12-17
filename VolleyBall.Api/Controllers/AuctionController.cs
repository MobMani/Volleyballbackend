using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Models;
using VolleyBall.Api.Services;

namespace VolleyBall.Api.Controllers;

public record LotRequest(string PlayerId);

public record TeamBidRequest(string TeamId);

/// <summary>A bid from the room: the player and amount the bidder saw, so a bid made too late is refused.</summary>
public record RoomBidRequest(string PlayerId, int Amount);

/// <summary>The player auction. The organiser runs it; teams' bidders bid from the room.</summary>
[ApiController]
[Route("api/auction")]
[Authorize(Roles = TokenService.OrganiserRole)]
public class AuctionController(Commands commands) : ControllerBase
{
    [HttpPut("settings")]
    public Task<IActionResult> Settings(AuctionSettings s) => Done(commands.SetAuctionSettings(s));

    /// <summary>Puts a player up for auction.</summary>
    [HttpPost("lot")]
    public Task<IActionResult> Start(LotRequest req) => Done(commands.StartLot(req.PlayerId));

    /// <summary>The organiser bids the next amount for a team whose bidder is not online.</summary>
    [HttpPost("bids")]
    public Task<IActionResult> Bid(TeamBidRequest req) => Done(commands.Bid(req.TeamId));

    [HttpPost("undo")]
    public Task<IActionResult> Undo() => Done(commands.UndoBid());

    /// <summary>Sells the player to the highest bidder.</summary>
    [HttpPost("sell")]
    public Task<IActionResult> Sell() => Done(commands.SellLot());

    [HttpPost("unsold")]
    public Task<IActionResult> Unsold() => Done(commands.UnsoldLot());

    [HttpPost("cancel")]
    public Task<IActionResult> Cancel() => Done(commands.CancelLot());

    private async Task<IActionResult> Done(Task change)
    {
        await change;
        return NoContent();
    }
}

/// <summary>The online auction room: teams' bidders enter it on their phones.</summary>
[ApiController]
[Route("api/room")]
public class RoomController(Commands commands) : ControllerBase
{
    /// <summary>The logged-in team bidder enters the room.</summary>
    [Authorize]
    [HttpPost("me")]
    public Task<JoinedCaptain> Enter() => commands.EnterRoom(User.Phone());

    [Authorize]
    [HttpDelete("me")]
    public async Task<IActionResult> Leave()
    {
        await commands.LeaveRoom(User.Phone());
        return NoContent();
    }

    /// <summary>The logged-in team bidder bids the next amount for their team.</summary>
    [Authorize]
    [HttpPost("bids")]
    public async Task<IActionResult> Bid(RoomBidRequest req)
    {
        await commands.BidFromRoom(User.Phone(), req.PlayerId, req.Amount);
        return NoContent();
    }

    /// <summary>The organiser takes a team's bidder out of the room.</summary>
    [Authorize(Roles = TokenService.OrganiserRole)]
    [HttpDelete("{teamId}")]
    public async Task<IActionResult> Remove(string teamId)
    {
        await commands.RemoveFromRoom(teamId);
        return NoContent();
    }
}
