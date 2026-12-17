namespace VolleyBall.Api.Auth;

/// <summary>The "Auth" section of appsettings.json.</summary>
public class AuthOptions
{
    /// <summary>
    /// Organisers' mobile numbers, e.g. ["+919876543210"]. They can change everything.
    /// </summary>
    public string[] Admins { get; set; } = [];

    /// <summary>
    /// Secret for signing log-in tokens: at least 32 random characters. Keep it out of git in
    /// production: set it as the environment variable Auth__JwtKey or in user secrets.
    /// </summary>
    public string JwtKey { get; set; } = "";

    /// <summary>How long a log-in lasts.</summary>
    public int TokenHours { get; set; } = 12;

    /// <summary>
    /// Numbers that log in with a fixed code and no SMS, for testing, e.g.
    /// { "+910000000000": "123456" }. Leave empty in production.
    /// </summary>
    public Dictionary<string, string> TestCodes { get; set; } = [];

    /// <summary>
    /// Writes each code to the API's log instead of sending an SMS. For development only:
    /// anyone who can read the log could log in as anyone.
    /// </summary>
    public bool LogCodes { get; set; }

    /// <summary>
    /// When false, logging in needs only the mobile number: no SMS code. Anyone who types a
    /// number, the organiser's included, is logged in as that number.
    /// </summary>
    public bool RequireCode { get; set; } = true;
}
