using System.Text.Json;
using System.Text.Json.Serialization;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

var builder = WebApplication.CreateBuilder(args);

// Same JSON shape as the Angular models: camelCase names, optional fields left out when empty.
static void UseAppJson(JsonSerializerOptions o)
{
    o.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.PropertyNameCaseInsensitive = true;
    o.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    o.WriteIndented = true;
}
var fileJson = new JsonSerializerOptions();
UseAppJson(fileJson);

builder.Services.AddControllers().AddJsonOptions(o => UseAppJson(o.JsonSerializerOptions));
builder.Services.AddOpenApi();

// The JSON files. "DataFolder" is relative to the API folder unless it is a full path.
builder.Services.AddSingleton(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    var folder = Path.Combine(env.ContentRootPath, builder.Configuration["DataFolder"] ?? "App_Data");
    return new DataStore(folder, fileJson);
});

// The Angular app runs on another address while developing (ng serve on port 4200).
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Open the files now, so a broken file stops the API at start-up rather than on the first
// request, and report mistakes in them.
var data = app.Services.GetRequiredService<DataStore>();
app.Logger.LogInformation("Data folder: {Folder}", data.Folder);
foreach (var problem in Standings.FindDataProblems(
             data.Tournament.Value, data.Teams.Value, data.Players.Value, data.Matches.Value))
    app.Logger.LogWarning("[data] {Problem}", problem);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // the API description: /openapi/v1.json
}

app.UseCors();
app.MapControllers();

app.Run();

/// <summary>Lets the tests start the API.</summary>
public partial class Program;
