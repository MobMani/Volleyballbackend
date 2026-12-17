using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Services;

namespace VolleyBall.Api.Controllers;

public record SendCodeRequest(string Phone);
public record LoginRequest(string Phone, string? Code);
public record Me(string Phone, bool Organiser, string? PlayerId, string? BidderTeamId);
public record LoginResponse(string Token, DateTimeOffset Expires, Me User);

/// <summary>Log in with a mobile number and a 6-digit code sent by SMS.</summary>
[ApiController]
[Route("api/auth")]
public class AuthController(
    CodeService codes,
    TokenService tokens,
    Commands commands,
    IOptions<AuthOptions> options) : ControllerBase
{
    /// <summary>Sends a code to the number.</summary>
    [HttpPost("code")]
    public async Task<IActionResult> SendCode(SendCodeRequest req, CancellationToken ct)
    {
        await codes.SendAsync(Phone.Require(req.Phone), ct);
        return NoContent();
    }

    /// <summary>Checks the code (unless Auth:RequireCode is false) and returns a token for the Authorization header ("Bearer ...").</summary>
    [HttpPost("login")]
    public LoginResponse Login(LoginRequest req)
    {
        var phone = Phone.Require(req.Phone);
        if (options.Value.RequireCode) codes.Verify(phone, req.Code ?? "");
        var (token, expires) = tokens.Create(phone);
        return new LoginResponse(token, expires, MeFor(phone));
    }

    /// <summary>Who is logged in: organiser, player, team bidder.</summary>
    [Authorize]
    [HttpGet("me")]
    public Me GetMe() => MeFor(User.Phone());

    private Me MeFor(string phone)
    {
        var id = commands.Identify(phone);
        return new Me(phone, tokens.IsAdmin(phone), id.PlayerId, id.BidderTeamId);
    }
}
