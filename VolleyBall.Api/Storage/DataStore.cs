using System.Text.Json;
using VolleyBall.Api.Models;

namespace VolleyBall.Api.Storage;

/// <summary>
/// All the JSON files in the data folder (App_Data by default, see "DataFolder" in
/// appsettings.json). Registered as a singleton, so every request shares the same copies.
///
/// Every change goes through <see cref="ChangeAsync{TResult}"/>, which holds one lock for all the
/// files. So changes happen one at a time, and a change that touches several files (selling a
/// player changes the auction and the players) is never mixed up with another one.
/// </summary>
public sealed class DataStore
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly IJsonFileStore[] _all;

    public DataStore(string folder, JsonSerializerOptions json)
    {
        Folder = folder;
        JsonFileStore<TData> Open<TData>(string area, Func<TData> empty) where TData : class =>
            new(area, Path.Combine(folder, area + ".json"), empty, json);

        Tournament = Open("tournament", () => new Tournament());
        Rules = Open("rules", () => new List<Rule>());
        Teams = Open("teams", () => new List<Team>());
        Players = Open("players", () => new List<Player>());
        Matches = Open("matches", () => new List<Match>());
        Tournaments = Open("tournaments", () => new List<TournamentEntry>());
        Entries = Open("entries", () => new Dictionary<string, List<string>>());
        Auction = Open("auction", () => new AuctionState());
        Private = Open("private", () => new PrivateData());
        _all = [Tournament, Rules, Teams, Players, Matches, Tournaments, Entries, Auction, Private];
    }

    public string Folder { get; }
    public JsonFileStore<Tournament> Tournament { get; }
    public JsonFileStore<List<Rule>> Rules { get; }
    public JsonFileStore<List<Team>> Teams { get; }
    public JsonFileStore<List<Player>> Players { get; }
    public JsonFileStore<List<Match>> Matches { get; }
    public JsonFileStore<List<TournamentEntry>> Tournaments { get; }
    /// <summary>Players who joined each tournament: tournament id -> player ids, in joining order.</summary>
    public JsonFileStore<Dictionary<string, List<string>>> Entries { get; }
    public JsonFileStore<AuctionState> Auction { get; }
    /// <summary>Phone numbers. Never send this to anyone but the organiser.</summary>
    public JsonFileStore<PrivateData> Private { get; }

    /// <summary>Areas anyone may read. "private" is left out.</summary>
    public static readonly string[] PublicAreas =
        ["tournament", "rules", "teams", "players", "matches", "tournaments", "entries", "auction"];

    /// <summary>The current data of a public area, or null for an unknown or private one.</summary>
    public object? PublicValue(string area) =>
        PublicAreas.Contains(area) ? _all.First(s => s.Area == area).Value : null;

    /// <summary>Called after each change with the areas that changed, e.g. ["auction", "players"].</summary>
    public event Action<IReadOnlyList<string>>? Changed;

    /// <summary>
    /// Makes a change. <paramref name="change"/> gets a <see cref="Draft"/>: copies of the files it
    /// may edit freely. If it throws, nothing is saved. Otherwise each file that differs is saved.
    /// </summary>
    public async Task<TResult> ChangeAsync<TResult>(Func<Draft, TResult> change, CancellationToken ct = default)
    {
        IReadOnlyList<string> changed;
        TResult result;
        await _lock.WaitAsync(ct);
        try
        {
            var draft = new Draft(this);
            result = change(draft);
            changed = draft.Copies
                .Where(c => c.Key.Save(c.Value))
                .Select(c => c.Key.Area)
                .ToList();
        }
        finally
        {
            _lock.Release();
        }
        if (changed.Count > 0) Changed?.Invoke(changed);
        return result;
    }

    public Task ChangeAsync(Action<Draft> change, CancellationToken ct = default) =>
        ChangeAsync(d => { change(d); return true; }, ct);

    /// <summary>Reads every file again, e.g. after one was edited by hand.</summary>
    public async Task ReloadAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            foreach (var store in _all) store.Reload();
        }
        finally
        {
            _lock.Release();
        }
        Changed?.Invoke([.. _all.Select(s => s.Area)]);
    }

    /// <summary>Copies of the files for one change. A file is copied the first time it is used.</summary>
    public sealed class Draft(DataStore store)
    {
        internal readonly Dictionary<IJsonFileStore, object> Copies = [];

        private TData Get<TData>(JsonFileStore<TData> file) where TData : class
        {
            if (!Copies.TryGetValue(file, out var copy)) Copies[file] = copy = file.Clone();
            return (TData)copy;
        }

        public Tournament Tournament => Get(store.Tournament);
        public List<Rule> Rules => Get(store.Rules);
        public List<Team> Teams => Get(store.Teams);
        public List<Player> Players => Get(store.Players);
        public List<Match> Matches => Get(store.Matches);
        public List<TournamentEntry> Tournaments => Get(store.Tournaments);
        public Dictionary<string, List<string>> Entries => Get(store.Entries);
        public AuctionState Auction => Get(store.Auction);
        public PrivateData Private => Get(store.Private);
    }
}
