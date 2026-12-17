using System.Security.Cryptography;
using System.Text.RegularExpressions;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Services;

/// <summary>
/// Player photos and team logos. The app sends a picked picture as a data URL
/// ("data:image/webp;base64,..."); it is saved as a file in the data folder (uploads/players or
/// uploads/teams) and the player or team keeps only its address, "/api/uploads/players/x.webp".
/// That keeps players.json small, so sending it to every phone after each sale stays cheap.
/// </summary>
public partial class ImageStore(DataStore data)
{
    public const int MaxBytes = 1_000_000;
    public static readonly string[] Kinds = ["players", "teams"];

    private string Folder(string kind) => Path.Combine(data.Folder, "uploads", kind);

    /// <summary>
    /// What to store for a picture the app sent: "" for none, a path to a picture that is already
    /// there, or the address of the new file for a data URL. Anything else is refused.
    /// </summary>
    public string Save(string kind, string id, string? picture)
    {
        picture = picture?.Trim() ?? "";
        if (picture == "") return "";
        if (AppImagePath().IsMatch(picture) || UploadPath().IsMatch(picture)) return picture;

        var m = DataUrl().Match(picture);
        if (!m.Success) throw new AppException("The picture must be a WebP, JPEG or PNG image.");
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(m.Groups["data"].Value);
        }
        catch (FormatException)
        {
            throw new AppException("The picture could not be read.");
        }
        if (bytes.Length > MaxBytes) throw new AppException("The picture is too big (1 MB at most).");

        var ext = m.Groups["type"].Value == "jpeg" ? "jpg" : m.Groups["type"].Value;
        // The content in the name means a new picture gets a new address, so phones do not show
        // an old copy from their cache.
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes))[..10];
        var file = $"{Ids.Slug(id)}-{hash}.{ext}";
        Directory.CreateDirectory(Folder(kind));
        File.WriteAllBytes(Path.Combine(Folder(kind), file), bytes);
        return $"/api/uploads/{kind}/{file}";
    }

    /// <summary>The file for /api/uploads/{kind}/{file}, or null if there is none.</summary>
    public string? Find(string kind, string file)
    {
        if (!Kinds.Contains(kind) || !FileName().IsMatch(file)) return null;
        var path = Path.Combine(Folder(kind), file);
        return File.Exists(path) ? path : null;
    }

    public static string ContentType(string file) => Path.GetExtension(file) switch
    {
        ".webp" => "image/webp",
        ".png" => "image/png",
        _ => "image/jpeg",
    };

    [GeneratedRegex(@"^data:image/(?<type>webp|jpeg|png);base64,(?<data>[A-Za-z0-9+/=]+)$")]
    private static partial Regex DataUrl();

    /// <summary>Pictures that come with the app, e.g. "images/players/arjun.webp".</summary>
    [GeneratedRegex(@"^images/(players|teams)/[a-zA-Z0-9._-]+$")]
    private static partial Regex AppImagePath();

    [GeneratedRegex(@"^/api/uploads/(players|teams)/[a-z0-9-]+\.(webp|jpg|png)$")]
    private static partial Regex UploadPath();

    [GeneratedRegex(@"^[a-z0-9-]+\.(webp|jpg|png)$")]
    private static partial Regex FileName();
}
