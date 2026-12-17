using VolleyBall.Api.Models;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Tests;

public class JsonFileStoreTests
{
    private static JsonFileStore<List<Team>> Open(string folder) =>
        new(Path.Combine(folder, "teams.json"), () => [], TestData.Json);

    [Fact]
    public void Creates_a_missing_file_empty()
    {
        var folder = TestData.NewFolder();
        var store = Open(folder);
        Assert.Empty(store.Value);
        Assert.Equal("[]", File.ReadAllText(Path.Combine(folder, "teams.json")).Trim());
    }

    [Fact]
    public async Task Saves_changes_and_reads_them_back_after_a_restart()
    {
        var folder = TestData.NewFolder();
        await Open(folder).UpdateAsync(t => t.Add(new Team { Id = "smashers", Name = "Smashers" }));

        var reopened = Open(folder); // as if the API restarted
        Assert.Equal("smashers", Assert.Single(reopened.Value).Id);
        Assert.Contains("\"shortName\"", File.ReadAllText(reopened.FilePath)); // camelCase, like Angular
        Assert.False(File.Exists(reopened.FilePath + ".tmp"));
        Assert.True(File.Exists(reopened.FilePath + ".bak"));
    }

    [Fact]
    public async Task Leaves_the_data_unchanged_when_a_change_fails()
    {
        var store = Open(TestData.NewFolder());
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.UpdateAsync(t =>
        {
            t.Add(new Team { Id = "half-done" });
            throw new InvalidOperationException("bad request");
        }));
        Assert.Empty(store.Value);
        Assert.Empty(Open(Path.GetDirectoryName(store.FilePath)!).Value);
    }

    [Fact]
    public async Task Readers_keep_their_copy_while_a_change_is_saved()
    {
        var store = Open(TestData.NewFolder());
        var before = store.Value;
        await store.UpdateAsync(t => t.Add(new Team { Id = "a" }));
        Assert.Empty(before);
        Assert.Single(store.Value);
    }

    [Fact]
    public async Task Does_not_lose_changes_made_at_the_same_time()
    {
        var store = Open(TestData.NewFolder());
        await Task.WhenAll(Enumerable.Range(0, 50).Select(i =>
            Task.Run(() => store.UpdateAsync(t => t.Add(new Team { Id = $"team{i}" })))));

        Assert.Equal(50, store.Value.Count);
        Assert.Equal(50, Open(Path.GetDirectoryName(store.FilePath)!).Value.Count);
    }

    [Fact]
    public async Task Reload_picks_up_a_file_edited_by_hand()
    {
        var store = Open(TestData.NewFolder());
        File.WriteAllText(store.FilePath, """[{ "id": "x", "name": "X" }]""");
        await store.ReloadAsync();
        Assert.Equal("X", Assert.Single(store.Value).Name);
    }
}
