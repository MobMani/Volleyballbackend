using VolleyBall.Api.Models;

namespace VolleyBall.Api.Services;

/// <summary>The auction rules. The same as src/app/services/auction-rules.ts in the Angular app.</summary>
public static class AuctionRules
{
    /// <summary>The amount the next bid must be: the base price, then the last bid plus the increment.</summary>
    public static int NextBid(Lot lot, AuctionSettings s) =>
        lot.Bids.Count > 0 ? lot.Bids[^1].Amount + s.Increment : s.BasePrice;

    /// <summary>What the team has left to spend.</summary>
    public static int PurseLeft(string teamId, IEnumerable<Player> players, AuctionSettings s) =>
        s.Purse - players.Where(p => p.TeamId == teamId).Sum(p => p.SoldPrice ?? 0);

    /// <summary>Why the team cannot make the next bid, or null when it can.</summary>
    public static string? CannotBid(string teamId, Lot lot, IReadOnlyList<Player> players, AuctionSettings s)
    {
        if (lot.Bids.Count > 0 && lot.Bids[^1].TeamId == teamId) return "Highest bid";
        if (players.Count(p => p.TeamId == teamId) >= s.MaxSquad) return "Squad full";
        if (PurseLeft(teamId, players, s) < NextBid(lot, s)) return "Not enough purse";
        return null;
    }
}
