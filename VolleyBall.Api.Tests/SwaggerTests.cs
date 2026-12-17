using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace VolleyBall.Api.Tests;

/// <summary>Swagger UI and the API description it reads (/openapi/v1.json).</summary>
public class SwaggerTests : IDisposable
{
    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    private async Task<JsonElement> Document()
    {
        var json = await _api.CreateClient().GetStringAsync("/openapi/v1.json");
        return JsonDocument.Parse(json).RootElement;
    }

    /// <summary>The operation for "GET /api/teams" in the document.</summary>
    private static JsonElement Operation(JsonElement doc, string method, string path) =>
        doc.GetProperty("paths").GetProperty(path).GetProperty(method.ToLowerInvariant());

    private static bool NeedsToken(JsonElement operation) =>
        operation.TryGetProperty("security", out var security)
        && security.EnumerateArray().Any(r => r.TryGetProperty("Bearer", out _));

    [Fact]
    public async Task Serves_the_swagger_page()
    {
        var page = await _api.CreateClient().GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("swagger-ui", await page.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Describes_the_log_in_token()
    {
        var scheme = (await Document()).GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", scheme.GetProperty("bearerFormat").GetString());
    }

    [Theory]
    [InlineData("POST", "/api/teams")]
    [InlineData("PUT", "/api/matches/{id}/score")]
    [InlineData("GET", "/api/private")]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/room/bids")]
    public async Task Marks_endpoints_that_need_a_log_in(string method, string path) =>
        Assert.True(NeedsToken(Operation(await Document(), method, path)));

    [Theory]
    [InlineData("GET", "/api/teams")]
    [InlineData("GET", "/api/state")]
    [InlineData("GET", "/api/standings")]
    [InlineData("POST", "/api/auth/login")]
    [InlineData("POST", "/api/auth/code")]
    public async Task Leaves_public_endpoints_open(string method, string path) =>
        Assert.False(NeedsToken(Operation(await Document(), method, path)));

    /// <summary>
    /// Every controller action is in the document, with a padlock exactly when it has [Authorize].
    /// Catches a new endpoint whose padlock is missing or wrong.
    /// </summary>
    [Fact]
    public async Task Padlocks_match_authorize_on_every_endpoint()
    {
        var doc = await Document();
        var actions = _api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .ToList();
        Assert.NotEmpty(actions);

        foreach (var e in actions)
        {
            var path = "/" + e.RoutePattern.RawText!.TrimStart('/');
            foreach (var method in e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
            {
                var expected = e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any()
                               && e.Metadata.GetMetadata<IAllowAnonymous>() is null;
                Assert.True(expected == NeedsToken(Operation(doc, method, path)),
                    $"{method} {path}: padlock should be {(expected ? "on" : "off")}");
            }
        }
    }

    [Fact]
    public async Task Uses_the_code_comments_as_descriptions()
    {
        var standings = Operation(await Document(), "GET", "/api/standings");
        Assert.Equal("The points table, worked out from the completed matches.",
            standings.GetProperty("summary").GetString());
    }

    [Theory]
    [InlineData("/swagger/index.html")]
    [InlineData("/openapi/v1.json")]
    public async Task Is_not_served_in_production(string url)
    {
        using var production = _api.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        var response = await production.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
