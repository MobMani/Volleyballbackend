namespace VolleyBall.Api.Models;

// These match src/app/models/models.ts in the Angular app (MobMani/VolleyBall), so the JSON files keep the same shape.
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
    /// <summary>Points to win a set (with a 2-point lead). Leave out for 25.</summary>
    public int? SetPoints { get; set; }
    /// <summary>Points to win the deciding set, e.g. the 5th of 5. Leave out for 15.</summary>
    public int? DecidingSetPoints { get; set; }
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

// ---- Entered in the app (phase 2) ----

/// <summary>A tournament created in the app (tournaments.json). Fixtures are not generated yet.</summary>
public class TournamentEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>"2026-12-20"</summary>
    public string StartDate { get; set; } = "";
    /// <summary>Empty when not decided.</summary>
    public string EndDate { get; set; } = "";
    /// <summary>"league" or "knockout".</summary>
    public string Format { get; set; } = "league";
}

/// <summary>Rules for the player auction, set by the organiser before it starts.</summary>
public class AuctionSettings
{
    /// <summary>Money each team can spend in total.</summary>
    public int Purse { get; set; } = 1000;
    /// <summary>Opening bid for every player.</summary>
    public int BasePrice { get; set; } = 20;
    /// <summary>Each new bid is the last bid plus this.</summary>
    public int Increment { get; set; } = 10;
    /// <summary>Most players a team can buy.</summary>
    public int MaxSquad { get; set; } = 12;
}

public class Bid
{
    public string TeamId { get; set; } = "";
    public int Amount { get; set; }
}

/// <summary>The player being auctioned now and the bids so far, oldest first.</summary>
public class Lot
{
    public string PlayerId { get; set; } = "";
    public List<Bid> Bids { get; set; } = [];
}

/// <summary>A team's bidder who has entered the online auction room.</summary>
public class JoinedCaptain
{
    public string TeamId { get; set; } = "";
    public string Name { get; set; } = "";
}

/// <summary>The auction (auction.json). Everyone can see it.</summary>
public class AuctionState
{
    public AuctionSettings Settings { get; set; } = new();
    public Lot? Lot { get; set; }
    /// <summary>Players who got no bid. They can be brought back later.</summary>
    public List<string> Unsold { get; set; } = [];
    /// <summary>Bidders in the online room, by team id.</summary>
    public Dictionary<string, JoinedCaptain> Joined { get; set; } = [];
}

/// <summary>Mobile numbers (private.json). Only the organiser can see these.</summary>
public class PrivateData
{
    /// <summary>Players' mobile numbers (+919876543210), by player id.</summary>
    public Dictionary<string, string> Contacts { get; set; } = [];
    /// <summary>The mobile number allowed to bid for each team in the online room, by team id.</summary>
    public Dictionary<string, string> Bidders { get; set; } = [];
}
