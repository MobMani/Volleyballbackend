using System.Text.Json;
using System.Text.Json.Serialization;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Tests;

internal static class TestData
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The API project's App_Data folder, found by walking up from the test output.</summary>
    public static string AppDataFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "VolleyBall.Api", "App_Data");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException("VolleyBall.Api/App_Data not found");
    }

    /// <summary>A copy of App_Data in a new temporary folder, so tests never change the real files.</summary>
    public static string CopyOfAppData()
    {
        var folder = NewFolder();
        foreach (var file in Directory.GetFiles(AppDataFolder(), "*.json"))
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
        return folder;
    }

    public static DataStore OpenAppData() => new(CopyOfAppData(), Json);

    public static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "volleyball-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }
}
