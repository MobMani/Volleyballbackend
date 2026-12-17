using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = TokenService.OrganiserRole)]
public class AdminController(DataStore data) : ControllerBase
{
    /// <summary>Reads the JSON files again, after editing one by hand while the API runs.</summary>
    [HttpPost("reload")]
    public async Task<IActionResult> Reload(CancellationToken ct)
    {
        await data.ReloadAsync(ct);
        return NoContent();
    }
}
