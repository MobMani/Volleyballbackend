using VolleyBall.Api.Models;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Services;

public record NewTeam(string Name, string ShortName, string? Logo);
public record NewPlayer(string Name, string Position, string? Photo, int? JerseyNo);
public record NewTournament(string Name, string StartDate, string? EndDate, string Format);
/// <summary>Who plays, when and where. dateTime is local time, "2026-12-20T16:00".</summary>
public record MatchDetails(string HomeId, string AwayId, string DateTime, string? Venue);
public record MatchScore(string Status, List<SetScore> Sets);

/// <summary>Who the logged-in number is, besides the organiser.</summary>
public record Identity(string? PlayerId, string? BidderTeamId);

/// <summary>
/// Every change the app can make, with its checks. These are the rules that the Firestore rules
/// and the organiser's screen used to enforce; now the server does, so no phone can get round
/// them. Controllers check who may call what; these check that the change makes sense.
/// </summary>
public class Commands(DataStore data, ImageStore images)
{
    private static readonly string[] Formats = ["league", "knockout"];

    // ---- Who is who ----

    public Identity Identify(string phone)
    {
        var priv = data.Private.Value;
        return new Identity(
            priv.Contacts.FirstOrDefault(c => c.Value == phone).Key,
            priv.Bidders.FirstOrDefault(b => b.Value == phone).Key);
    }

    // ---- Teams ----

    public async Task<Team> AddTeam(NewTeam t)
    {
        var name = Text(t.Name, "Team name", 40);
        var shortName = Text(t.ShortName, "Short name", 14);
        var id = Ids.Unique(Ids.Slug(shortName) is { Length: > 0 } s ? s : "team", data.Teams.Value.Select(x => x.Id));
        var logo = images.Save("teams", id, t.Logo);
        return await data.ChangeAsync(d =>
        {
            if (d.Teams.Any(x => Same(x.Name, name))) throw new AppException("A team with this name is already registered.");
            if (d.Teams.Any(x => Same(x.ShortName, shortName))) throw new AppException("A team with this short name is already registered.");
            // Taken again under the lock, in case another team was added in the meantime.
            var team = new Team { Id = Ids.Unique(id, d.Teams.Select(x => x.Id)), Name = name, ShortName = shortName, Logo = logo };
            d.Teams.Add(team);
            return team;
        });
    }

    /// <summary>Deletes a team. Its players go back to the auction pool, with their money.</summary>
    public Task DeleteTeam(string teamId) => data.ChangeAsync(d =>
    {
        FindTeam(d, teamId);
        if (d.Auction.Lot?.Bids.Any(b => b.TeamId == teamId) == true)
            throw Conflict("This team has bid on the player up for auction. Finish that player first.");
        if (d.Matches.Any(m => m.HomeId == teamId || m.AwayId == teamId))
            throw Conflict("This team has matches. Delete its matches first.");
        d.Teams.RemoveAll(t => t.Id == teamId);
        foreach (var p in d.Players.Where(p => p.TeamId == teamId))
        {
            p.TeamId = "";
            p.SoldPrice = null;
        }
        d.Private.Bidders.Remove(teamId);
        d.Auction.Joined.Remove(teamId);
    });

    public Task SetCaptain(string teamId, string playerId) => data.ChangeAsync(d =>
    {
        var team = FindTeam(d, teamId);
        if (FindPlayer(d, playerId).TeamId != teamId) throw new AppException("The captain must be a player in this team.");
        team.CaptainId = playerId;
    });

    /// <summary>
    /// Sets the mobile number allowed to bid for the team in the online room ("" or null for none).
    /// One number bids for one team only. Changing it takes the old bidder out of the room.
    /// </summary>
    public Task SetBidder(string teamId, string? mobile) => data.ChangeAsync(d =>
    {
        FindTeam(d, teamId);
        var phone = string.IsNullOrWhiteSpace(mobile) ? null : Phone.Require(mobile);
        var bidders = d.Private.Bidders;
        if (bidders.GetValueOrDefault(teamId) == phone) return;
        if (phone is not null && bidders.FirstOrDefault(b => b.Value == phone).Key is { } other)
        {
            bidders.Remove(other);
            d.Auction.Joined.Remove(other);
        }
        if (phone is null) bidders.Remove(teamId);
        else bidders[teamId] = phone;
        d.Auction.Joined.Remove(teamId);
    });

    // ---- Players ----

    /// <summary>The organiser registers a player, with no team. The team is set at the auction.</summary>
    public Task<Player> AddPlayer(NewPlayer p, string mobile)
    {
        var phone = Phone.Require(mobile);
        return CreatePlayer(p, phone, taken => Ids.Unique("p" + (taken.Count + 1), taken.Select(x => x.Id)));
    }

    /// <summary>A logged-in person registers themselves, with the number they logged in with.</summary>
    public Task<Player> RegisterSelf(NewPlayer p, string phone) =>
        // The id comes from the number, so two people registering at once cannot clash.
        CreatePlayer(p, phone, taken => Ids.Unique("m" + phone[^10..], taken.Select(x => x.Id)));

    private async Task<Player> CreatePlayer(NewPlayer p, string phone, Func<List<Player>, string> newId)
    {
        var name = Text(p.Name, "Name", 40);
        var position = Text(p.Position, "Position", 40);
        if (p.JerseyNo is < 0 or > 99) throw new AppException("The jersey number must be 0 to 99.");
        var id = newId(data.Players.Value);
        var photo = images.Save("players", id, p.Photo);
        return await data.ChangeAsync(d =>
        {
            if (d.Private.Contacts.ContainsValue(phone))
                throw Conflict("A player is already registered with this mobile number.");
            var player = new Player
            {
                Id = d.Players.Any(x => x.Id == id) ? newId(d.Players) : id,
                Name = name,
                Position = position,
                Photo = photo,
                JerseyNo = p.JerseyNo,
            };
            d.Players.Add(player);
            d.Private.Contacts[player.Id] = phone;
            return player;
        });
    }

    /// <summary>Deletes a player, their sale (the team gets the money back) and their entries.</summary>
    public Task DeletePlayer(string playerId) => data.ChangeAsync(d =>
    {
        FindPlayer(d, playerId);
        d.Players.RemoveAll(p => p.Id == playerId);
        d.Private.Contacts.Remove(playerId);
        foreach (var ids in d.Entries.Values) ids.Remove(playerId);
        ClearCaptain(d, playerId);
        if (d.Auction.Lot?.PlayerId == playerId) d.Auction.Lot = null;
        d.Auction.Unsold.Remove(playerId);
    });

    /// <summary>Undoes a sale: the player goes back to the pool and the team gets the money back.</summary>
    public Task Release(string playerId) => data.ChangeAsync(d =>
    {
        var p = FindPlayer(d, playerId);
        p.TeamId = "";
        p.SoldPrice = null;
        ClearCaptain(d, playerId);
    });

    // ---- Tournaments ----

    public Task<TournamentEntry> AddTournament(NewTournament t)
    {
        var name = Text(t.Name, "Name", 60);
        if (!DateOnly.TryParseExact(t.StartDate, "yyyy-MM-dd", out var start)) throw new AppException("Enter the start date.");
        var end = t.EndDate?.Trim() ?? "";
        if (end != "" && (!DateOnly.TryParseExact(end, "yyyy-MM-dd", out var e) || e < start))
            throw new AppException("The end date must be on or after the start date.");
        if (!Formats.Contains(t.Format)) throw new AppException("The format must be league or knockout.");
        return data.ChangeAsync(d =>
        {
            var entry = new TournamentEntry
            {
                Id = Ids.Unique(Ids.Slug(name) is { Length: > 0 } s ? s : "tournament", d.Tournaments.Select(x => x.Id)),
                Name = name,
                StartDate = t.StartDate,
                EndDate = end,
                Format = t.Format,
            };
            d.Tournaments.Add(entry);
            return entry;
        });
    }

    /// <summary>Deletes a tournament and the list of players who joined it.</summary>
    public Task DeleteTournament(string id) => data.ChangeAsync(d =>
    {
        if (d.Tournaments.RemoveAll(t => t.Id == id) == 0) throw AppException.NotFound("There is no such tournament.");
        d.Entries.Remove(id);
    });

    /// <summary>The logged-in player joins a tournament. Joining twice does nothing.</summary>
    public Task JoinTournament(string tournamentId, string phone) => data.ChangeAsync(d =>
    {
        var playerId = PlayerOf(d, phone);
        if (d.Tournaments.All(t => t.Id != tournamentId)) throw AppException.NotFound("There is no such tournament.");
        var ids = d.Entries.TryGetValue(tournamentId, out var list) ? list : d.Entries[tournamentId] = [];
        if (!ids.Contains(playerId)) ids.Add(playerId);
    });

    public Task LeaveTournament(string tournamentId, string phone) => data.ChangeAsync(d =>
    {
        var playerId = PlayerOf(d, phone);
        if (d.Entries.TryGetValue(tournamentId, out var ids)) ids.Remove(playerId);
    });

    // ---- Matches ----

    /// <summary>Adds a fixture. Ids are numbers as text: "1", "2", ...</summary>
    public Task<Match> AddMatch(MatchDetails m) => data.ChangeAsync(d =>
    {
        var match = new Match
        {
            Id = (d.Matches.Select(x => int.TryParse(x.Id, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1).ToString(),
        };
        ApplyDetails(d, match, m);
        d.Matches.Add(match);
        return match;
    });

    /// <summary>Changes who plays, when and where. The score is kept.</summary>
    public Task<Match> UpdateMatch(string id, MatchDetails m) => data.ChangeAsync(d =>
    {
        var match = FindMatch(d, id);
        ApplyDetails(d, match, m);
        return match;
    });

    /// <summary>
    /// Sets the status and set scores, e.g. during the match (live) and at the end (completed).
    /// The points table follows from the completed matches.
    /// </summary>
    public Task<Match> SetScore(string id, MatchScore score) => data.ChangeAsync(d =>
    {
        var match = FindMatch(d, id);
        var sets = score.Sets ?? [];
        if (SetRules.CheckMatch(score.Status, sets, d.Tournament) is { } problem) throw new AppException(problem);
        match.Status = score.Status;
        match.Sets = sets.Select(x => new SetScore { Home = x.Home, Away = x.Away }).ToList();
        return match;
    });

    public Task DeleteMatch(string id) => data.ChangeAsync(d =>
    {
        if (d.Matches.RemoveAll(m => m.Id == id) == 0) throw AppException.NotFound("There is no such match.");
    });

    private static void ApplyDetails(DataStore.Draft d, Match match, MatchDetails m)
    {
        FindTeam(d, m.HomeId);
        FindTeam(d, m.AwayId);
        if (m.HomeId == m.AwayId) throw new AppException("A team cannot play itself.");
        if (!System.DateTime.TryParseExact(m.DateTime, ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"],
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var when))
            throw new AppException("Enter the date and time of the match.");
        var venue = m.Venue?.Trim() ?? "";
        if (venue.Length > 60) throw new AppException("Venue can be 60 characters at most.");
        match.HomeId = m.HomeId;
        match.AwayId = m.AwayId;
        match.DateTime = when.ToString("yyyy-MM-ddTHH:mm");
        match.Venue = venue;
    }

    // ---- Auction ----

    public Task SetAuctionSettings(AuctionSettings s) => data.ChangeAsync(d =>
    {
        if (s.Purse < 1 || s.BasePrice < 0 || s.Increment < 1 || s.MaxSquad < 1)
            throw new AppException("Purse, increment and squad size must be at least 1, and the base price at least 0.");
        d.Auction.Settings = s;
    });

    /// <summary>Puts a player up for auction.</summary>
    public Task StartLot(string playerId) => data.ChangeAsync(d =>
    {
        if (d.Auction.Lot is not null) throw Conflict("Another player is up for auction. Finish that player first.");
        if (FindPlayer(d, playerId).TeamId != "") throw Conflict("This player is already in a team.");
        d.Auction.Unsold.Remove(playerId);
        d.Auction.Lot = new Lot { PlayerId = playerId };
    });

    /// <summary>The organiser bids the next amount for a team (for a team whose bidder is not online).</summary>
    public Task Bid(string teamId) => data.ChangeAsync(d =>
    {
        FindTeam(d, teamId);
        PlaceBid(d, teamId);
    });

    /// <summary>
    /// A bidder bids from their phone. It counts only if it is for the player up now and for the
    /// exact amount that is next, so a late or double tap is refused, not raised.
    /// </summary>
    public Task BidFromRoom(string phone, string playerId, int amount) => data.ChangeAsync(d =>
    {
        var teamId = d.Private.Bidders.FirstOrDefault(b => b.Value == phone).Key
            ?? throw AppException.Forbidden("This number is not a team's bidder.");
        if (!d.Auction.Joined.ContainsKey(teamId)) throw AppException.Forbidden("Enter the room first.");
        var lot = d.Auction.Lot;
        if (lot is null || lot.PlayerId != playerId || amount != AuctionRules.NextBid(lot, d.Auction.Settings))
            throw Conflict("Your bid was not taken. Someone may have bid first. Try again.");
        PlaceBid(d, teamId);
    });

    private static void PlaceBid(DataStore.Draft d, string teamId)
    {
        var lot = d.Auction.Lot ?? throw Conflict("No player is up for auction.");
        if (AuctionRules.CannotBid(teamId, lot, d.Players, d.Auction.Settings) is { } reason) throw Conflict(reason);
        lot.Bids.Add(new Bid { TeamId = teamId, Amount = AuctionRules.NextBid(lot, d.Auction.Settings) });
    }

    public Task UndoBid() => data.ChangeAsync(d =>
    {
        if (d.Auction.Lot is { Bids.Count: > 0 } lot) lot.Bids.RemoveAt(lot.Bids.Count - 1);
    });

    /// <summary>Sells the player up for auction to the highest bidder.</summary>
    public Task SellLot() => data.ChangeAsync(d =>
    {
        var lot = d.Auction.Lot;
        if (lot is not { Bids.Count: > 0 }) throw Conflict("There is no bid to sell for.");
        var top = lot.Bids[^1];
        var player = FindPlayer(d, lot.PlayerId);
        player.TeamId = top.TeamId;
        player.SoldPrice = top.Amount;
        d.Auction.Lot = null;
    });

    /// <summary>No team wanted the player: move them to the unsold list.</summary>
    public Task UnsoldLot() => data.ChangeAsync(d =>
    {
        if (d.Auction.Lot is not { } lot) return;
        d.Auction.Unsold.Add(lot.PlayerId);
        d.Auction.Lot = null;
    });

    /// <summary>Takes the player off the block without a result, back into the pool.</summary>
    public Task CancelLot() => data.ChangeAsync(d => { d.Auction.Lot = null; });

    // ---- Auction room ----

    /// <summary>A team's bidder enters the room. Shown by their player name if they registered as a player.</summary>
    public Task<JoinedCaptain> EnterRoom(string phone) => data.ChangeAsync(d =>
    {
        var teamId = d.Private.Bidders.FirstOrDefault(b => b.Value == phone).Key
            ?? throw AppException.Forbidden("This number is not a team's bidder. Ask the organiser to add it to your team.");
        var playerId = d.Private.Contacts.FirstOrDefault(c => c.Value == phone).Key;
        var name = d.Players.FirstOrDefault(p => p.Id == playerId)?.Name
            ?? $"{d.Teams.FirstOrDefault(t => t.Id == teamId)?.ShortName ?? "Team"} captain";
        return d.Auction.Joined[teamId] = new JoinedCaptain { TeamId = teamId, Name = name };
    });

    /// <summary>The bidder leaves the room.</summary>
    public Task LeaveRoom(string phone) => data.ChangeAsync(d =>
    {
        if (d.Private.Bidders.FirstOrDefault(b => b.Value == phone).Key is { } teamId) d.Auction.Joined.Remove(teamId);
    });

    /// <summary>The organiser takes a team's bidder out of the room. They can come back.</summary>
    public Task RemoveFromRoom(string teamId) => data.ChangeAsync(d => { d.Auction.Joined.Remove(teamId); });

    // ---- Helpers ----

    private static string Text(string? value, string label, int max)
    {
        var text = value?.Trim() ?? "";
        if (text == "") throw new AppException($"{label} is required.");
        if (text.Length > max) throw new AppException($"{label} can be {max} characters at most.");
        return text;
    }

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static AppException Conflict(string message) => AppException.Conflict(message);

    private static Team FindTeam(DataStore.Draft d, string id) =>
        d.Teams.FirstOrDefault(t => t.Id == id) ?? throw AppException.NotFound("There is no such team.");

    private static Match FindMatch(DataStore.Draft d, string id) =>
        d.Matches.FirstOrDefault(m => m.Id == id) ?? throw AppException.NotFound("There is no such match.");

    private static Player FindPlayer(DataStore.Draft d, string id) =>
        d.Players.FirstOrDefault(p => p.Id == id) ?? throw AppException.NotFound("There is no such player.");

    private static string PlayerOf(DataStore.Draft d, string phone) =>
        d.Private.Contacts.FirstOrDefault(c => c.Value == phone).Key
        ?? throw AppException.Forbidden("Only a registered player can join. Register first.");

    private static void ClearCaptain(DataStore.Draft d, string playerId)
    {
        foreach (var t in d.Teams.Where(t => t.CaptainId == playerId)) t.CaptainId = null;
    }
}
