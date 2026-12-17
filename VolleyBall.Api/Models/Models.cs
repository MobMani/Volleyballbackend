namespace VolleyBall.Api.Models;

// These match src/app/models/models.ts in the Angular app, so the JSON files keep the same shape.
// Property names are written in camelCase (see JsonOptions in Program.cs).

public class PointsConfig
{
    /// <summary>Win before the deciding set, e.g. 3-0 or 3-1.</summary>
    public int Win { get; set; } = 3;
    /// <summary>Win in the deciding set, e.g. 3-2.</summary>
    public int DecidingSetWin { get; set; } = 2;
    /// <summary>Loss in the deciding set, e.g. 2-3.</summary>
    public int DecidingSetLoss { get; set; } = 1;
    /// <summary>Loss before the deciding set, e.g. 0-3 or 1-3.</summary>
    public int Loss { get; set; }
}

public class Tournament
{
    public string Name { get; set; } = "";
    /// <summary>"2026-12-20"</summary>
    public string StartDate { get; set; } = "";
    public string EndDate { get; set; } = "";
    /// <summary>1, 3 or 5.</summary>
    public int BestOf { get; set; } = 5;
    public PointsConfig Points { get; set; } = new();
}

public class Team
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ShortName { get; set; } = "";
    public string Logo { get; set; } = "";
    public string? CaptainId { get; set; }
}

public class Player
{
    public string Id { get; set; } = "";
    /// <summary>Set at the player auction. Empty while the player is not in a team yet.</summary>
    public string TeamId { get; set; } = "";
    public string Name { get; set; } = "";
    public int? JerseyNo { get; set; }
    /// <summary>What the team paid at the auction, if anything.</summary>
    public int? SoldPrice { get; set; }
    public string Position { get; set; } = "";
    /// <summary>Path such as "images/players/arjun.webp". Empty for the default picture.</summary>
    public string Photo { get; set; } = "";
}

public class SetScore
{
    public int Home { get; set; }
    public int Away { get; set; }
}

public static class MatchStatus
{
    public const string Upcoming = "upcoming";
    public const string Live = "live";
    public const string Completed = "completed";
    public static readonly string[] All = [Upcoming, Live, Completed];
}

public class Match
{
    public string Id { get; set; } = "";
    public string HomeId { get; set; } = "";
    public string AwayId { get; set; } = "";
    /// <summary>Local time, e.g. "2026-12-20T16:00".</summary>
    public string DateTime { get; set; } = "";
    public string Venue { get; set; } = "";
    /// <summary>"upcoming", "live" or "completed".</summary>
    public string Status { get; set; } = MatchStatus.Upcoming;
    public List<SetScore> Sets { get; set; } = [];
}

public class Rule
{
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
}

public class Standing
{
    public string TeamId { get; set; } = "";
    public int Played { get; set; }
    public int Won { get; set; }
    public int Lost { get; set; }
    public int SetsWon { get; set; }
    public int SetsLost { get; set; }
    public int RalliesWon { get; set; }
    public int RalliesLost { get; set; }
    public int Points { get; set; }
}
