using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using VolleyBall.Api.Auth;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

var builder = WebApplication.CreateBuilder(args);

// Same JSON shape as the Angular models: camelCase names, optional fields left out when empty.
static void UseAppJson(JsonSerializerOptions o)
{
    o.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.DictionaryKeyPolicy = null; // ids and phone numbers used as keys stay as they are
    o.PropertyNameCaseInsensitive = true;
    o.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    o.WriteIndented = true;
    // Keep "+91..." and names readable in the files, rather than "\u002B91...".
    o.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
}
var fileJson = new JsonSerializerOptions();
UseAppJson(fileJson);

builder.Services.AddControllers().AddJsonOptions(o => UseAppJson(o.JsonSerializerOptions));
builder.Services.AddOpenApi(o =>
{
    o.AddDocumentTransformer<BearerSecurityTransformer>();
    o.AddOperationTransformer<BearerSecurityTransformer>();
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();

// ---- Data: the JSON files ----

// "DataFolder" is relative to the API folder unless it is a full path.
builder.Services.AddSingleton(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    var folder = Path.Combine(env.ContentRootPath, builder.Configuration["DataFolder"] ?? "App_Data");
    return new DataStore(folder, fileJson);
});
builder.Services.AddSingleton<ImageStore>();
builder.Services.AddSingleton<Commands>();
builder.Services.AddSingleton<ChangeFeed>();

// ---- Log in: SMS code, then a token ----

var authSection = builder.Configuration.GetSection("Auth");
var auth = authSection.Get<AuthOptions>() ?? new AuthOptions();
builder.Services.Configure<AuthOptions>(authSection);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CodeService>();
builder.Services.AddSingleton<TokenService>();
// To send real SMS, register your provider's ISmsSender here instead.
if (auth.LogCodes) builder.Services.AddSingleton<ISmsSender, LogSmsSender>();
else builder.Services.AddSingleton<ISmsSender, NoSmsSender>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = TokenService.Issuer,
        ValidAudience = TokenService.Issuer,
        IssuerSigningKey = TokenService.SigningKey(auth),
        RoleClaimType = System.Security.Claims.ClaimTypes.Role,
        NameClaimType = TokenService.PhoneClaim,
    };
});
builder.Services.AddAuthorization();

// The Angular app runs on another address while developing (ng serve on port 4200).
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

// Pictures arrive as data URLs inside the JSON, so allow a little over ImageStore.MaxBytes.
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 2_000_000);

var app = builder.Build();

// Open the files now, so a broken file stops the API at start-up rather than on the first
// request, and report mistakes in them.
var data = app.Services.GetRequiredService<DataStore>();
app.Services.GetRequiredService<ChangeFeed>();
app.Logger.LogInformation("Data folder: {Folder}", data.Folder);
foreach (var problem in Standings.FindDataProblems(
             data.Tournament.Value, data.Teams.Value, data.Players.Value, data.Matches.Value))
    app.Logger.LogWarning("[data] {Problem}", problem);
if (auth.Admins.Length == 0) app.Logger.LogWarning("No organiser numbers in Auth:Admins: nobody can make changes.");
if (auth.LogCodes) app.Logger.LogWarning("Auth:LogCodes is on: log-in codes are written to this log, not sent by SMS.");

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // the API description: /openapi/v1.json
    // Swagger UI to read and try the API: http://localhost:5080/swagger
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "VolleyBall API v1");
        o.DocumentTitle = "VolleyBall API";
        o.EnablePersistAuthorization(); // keep the pasted token across page reloads
    });
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

/// <summary>Lets the tests start the API.</summary>
public partial class Program;

/// <summary>Turns an AppException into an error response whose "title" is its message.</summary>
internal sealed class AppExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not AppException e) return false;
        http.Response.StatusCode = e.Status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = { Status = e.Status, Title = e.Message },
        });
    }
}
