using System.Text.RegularExpressions;

namespace VolleyBall.Api.Services;

/// <summary>Mobile numbers, stored as "+919876543210". Same rules as src/app/services/phone.ts in the Angular app.</summary>
public static partial class Phone
{
    public const string DefaultCountryCode = "+91";

    /// <summary>"98765 43210", "+91 98765 43210" or "+919876543210" -> "+919876543210"; else null.</summary>
    public static string? Normalise(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed)) return null;
        var digits = Separators().Replace(typed.Trim(), "");
        digits = Prefix().Replace(digits, "");
        return TenDigits().IsMatch(digits) ? DefaultCountryCode + digits : null;
    }

    /// <summary>Normalise, or a 400 error with the app's usual message.</summary>
    public static string Require(string? typed) =>
        Normalise(typed) ?? throw new AppException("Enter a 10-digit mobile number.");

    [GeneratedRegex(@"[\s\-().]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^(\+91|0091|91(?=\d{10}$)|0(?=\d{10}$))")]
    private static partial Regex Prefix();

    [GeneratedRegex(@"^\d{10}$")]
    private static partial Regex TenDigits();
}
