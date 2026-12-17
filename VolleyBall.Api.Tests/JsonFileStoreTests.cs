using VolleyBall.Api.Models;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Tests;

public class JsonFileStoreTests
{
    private static DataStore Open(string folder) => new(folder, TestData.Json);

    [Fact]
    public void Creates_missing_files_empty()
    {
        var folder = TestData.NewFolder();
        var store = Open(folder);
        Assert.Empty(store.Teams.Value);
        Assert.Equal("[]", File.ReadAllText(Path.Combine(folder, "teams.json")).Trim());
        Assert.True(File.Exists(Path.Combine(folder, "private.json")));
    }

    [Fact]
    public async Task Saves_changes_and_reads_them_back_after_a_restart()
    {
        var folder = TestData.NewFolder();
        await Open(folder).ChangeAsync(d => d.Teams.Add(new Team { Id = "smashers", Name = "Smashers" }));

        var reopened = Open(folder); // as if the API restarted
        Assert.Equal("smashers", Assert.Single(reopened.Teams.Value).Id);
        var path = reopened.Teams.FilePath;
        Assert.Contains("\"shortName\"", File.ReadAllText(path)); // camelCase, like Angular
        Assert.False(File.Exists(path + ".tmp"));
        Assert.True(File.Exists(path + ".bak"));
    }

    [Fact]
    public async Task Saves_nothing_when_a_change_fails()
    {
        var store = Open(TestData.NewFolder());
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ChangeAsync(d =>
        {
            d.Teams.Add(new Team { Id = "half-done" });
            d.Private.Contacts["p1"] = "+919876543210";
            throw new InvalidOperationException("bad request");
        }));
        Assert.Empty(store.Teams.Value);
        Assert.Empty(Open(store.Folder).Private.Value.Contacts);
    }

    [Fact]
    public async Task Saves_a_change_to_several_files_and_reports_what_changed()
    {
        var store = Open(TestData.NewFolder());
        IReadOnlyList<string>? changed = null;
        store.Changed += areas => changed = areas;
        await store.ChangeAsync(d =>
        {
            d.Players.Add(new Player { Id = "p1" });
            d.Private.Contacts["p1"] = "+919876543210";
            _ = d.Teams; // read but not changed
        });
        Assert.Equal(["players", "private"], changed!.Order());
    }

    [Fact]
    public async Task Readers_keep_their_copy_while_a_change_is_saved()
    {
        var store = Open(TestData.NewFolder());
        var before = store.Teams.Value;
        await store.ChangeAsync(d => d.Teams.Add(new Team { Id = "a" }));
        Assert.Empty(before);
        Assert.Single(store.Teams.Value);
    }

    [Fact]
    public async Task Does_not_lose_changes_made_at_the_same_time()
    {
        var store = Open(TestData.NewFolder());
        await Task.WhenAll(Enumerable.Range(0, 50).Select(i =>
            Task.Run(() => store.ChangeAsync(d => d.Teams.Add(new Team { Id = $"team{i}" })))));

        Assert.Equal(50, store.Teams.Value.Count);
        Assert.Equal(50, Open(store.Folder).Teams.Value.Count);
    }

    [Fact]
    public async Task Reload_picks_up_a_file_edited_by_hand()
    {
        var store = Open(TestData.NewFolder());
        File.WriteAllText(store.Teams.FilePath, """[{ "id": "x", "name": "X" }]""");
        await store.ReloadAsync();
        Assert.Equal("X", Assert.Single(store.Teams.Value).Name);
    }
}
