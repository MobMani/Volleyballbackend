using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VolleyBall.Api.Tests;

/// <summary>Starts the API on its own data folder, with test numbers that log in without SMS.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string Admin = "+910000000000";
    public const string Player = "+919876543210";
    public const string Bidder = "+919000000001";
    public const string Code = "123456";

    public string Folder { get; } = TestData.NewFolder();

    /// <summary>Whether logging in needs the SMS code.</summary>
    public bool RequireCode { get; init; } = true;

    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseSetting("DataFolder", Folder);
        b.UseSetting("Auth:Admins:0", Admin);
        b.UseSetting("Auth:JwtKey", "test-key-test-key-test-key-test-key-1234");
        b.UseSetting("Auth:LogCodes", "false");
        b.UseSetting("Auth:RequireCode", RequireCode ? "true" : "false");
        foreach (var phone in new[] { Admin, Player, Bidder }) b.UseSetting($"Auth:TestCodes:{phone}", Code);
    }

    /// <summary>A client logged in with the number, through the real log-in requests.</summary>
    public async Task<HttpClient> LoggedIn(string phone)
    {
        var http = CreateClient();
        (await http.PostAsJsonAsync("/api/auth/code", new { phone })).EnsureSuccessStatusCode();
        var login = await http.PostAsJsonAsync("/api/auth/login", new { phone, code = Code });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<TokenOnly>())!.Token;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    private record TokenOnly(string Token);
}
