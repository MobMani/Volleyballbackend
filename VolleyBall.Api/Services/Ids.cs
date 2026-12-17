using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VolleyBall.Api.Services;

/// <summary>Readable ids such as "smashers" or "smashers-2". Same as slug() and uniqueId() in the app.</summary>
public static partial class Ids
{
    public static string Slug(string text)
    {
        var plain = new StringBuilder();
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormKD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) plain.Append(c);
        return NotSlug().Replace(plain.ToString(), "-").Trim('-');
    }

    public static string Unique(string wanted, IEnumerable<string> taken)
    {
        var used = taken.ToHashSet();
        var id = wanted;
        for (var n = 2; used.Contains(id); n++) id = $"{wanted}-{n}";
        return id;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();
}
