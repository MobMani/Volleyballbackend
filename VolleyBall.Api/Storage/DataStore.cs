using System.Text.Json;
using VolleyBall.Api.Models;

namespace VolleyBall.Api.Storage;

/// <summary>
/// All the JSON files in the data folder (App_Data by default, see "DataFolder" in
/// appsettings.json). Registered as a singleton, so every request shares the same copies.
/// </summary>
public sealed class DataStore
{
    public DataStore(string folder, JsonSerializerOptions json)
    {
        Folder = folder;
        JsonFileStore<TData> Open<TData>(string file, Func<TData> empty) where TData : class =>
            new(Path.Combine(folder, file), empty, json);

        Tournament = Open("tournament.json", () => new Tournament());
        Rules = Open("rules.json", () => new List<Rule>());
        Teams = Open("teams.json", () => new List<Team>());
        Players = Open("players.json", () => new List<Player>());
        Matches = Open("matches.json", () => new List<Match>());
    }

    public string Folder { get; }
    public JsonFileStore<Tournament> Tournament { get; }
    public JsonFileStore<List<Rule>> Rules { get; }
    public JsonFileStore<List<Team>> Teams { get; }
    public JsonFileStore<List<Player>> Players { get; }
    public JsonFileStore<List<Match>> Matches { get; }

    /// <summary>Reads every file again.</summary>
    public Task ReloadAsync(CancellationToken ct = default) =>
        Task.WhenAll(
            Tournament.ReloadAsync(ct),
            Rules.ReloadAsync(ct),
            Teams.ReloadAsync(ct),
            Players.ReloadAsync(ct),
            Matches.ReloadAsync(ct));
}
