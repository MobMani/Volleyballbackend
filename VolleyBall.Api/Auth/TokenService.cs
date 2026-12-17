using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace VolleyBall.Api.Auth;

/// <summary>
/// Log-in tokens (JWT). A token holds the mobile number and, for the organiser, the role
/// "organiser". Whether a number is a player or a team's bidder is looked up on each request,
/// because the organiser can change that at any time.
/// </summary>
public class TokenService(IOptions<AuthOptions> options, TimeProvider clock)
{
    public const string PhoneClaim = "phone";
    public const string OrganiserRole = "organiser";
    public const string Issuer = "volleyball-api";

    public bool IsAdmin(string phone) => options.Value.Admins.Contains(phone);

    public (string Token, DateTimeOffset Expires) Create(string phone)
    {
        var expires = clock.GetUtcNow().AddHours(options.Value.TokenHours);
        List<Claim> claims = [new(JwtRegisteredClaimNames.Sub, phone), new(PhoneClaim, phone)];
        if (IsAdmin(phone)) claims.Add(new Claim(ClaimTypes.Role, OrganiserRole));
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Issuer,
            claims: claims,
            notBefore: clock.GetUtcNow().UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(SigningKey(options.Value), SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public static SymmetricSecurityKey SigningKey(AuthOptions o)
    {
        if (o.JwtKey.Length < 32)
            throw new InvalidOperationException(
                "Set Auth:JwtKey to a secret of at least 32 characters (e.g. the environment variable Auth__JwtKey).");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.JwtKey));
    }
}

public static class ClaimsExtensions
{
    /// <summary>The logged-in mobile number, "+919876543210".</summary>
    public static string Phone(this ClaimsPrincipal user) =>
        user.FindFirstValue(TokenService.PhoneClaim) ?? throw new InvalidOperationException("Not logged in");

    public static bool IsOrganiser(this ClaimsPrincipal user) => user.IsInRole(TokenService.OrganiserRole);
}
