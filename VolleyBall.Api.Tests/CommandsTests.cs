using VolleyBall.Api.Models;
using VolleyBall.Api.Services;
using VolleyBall.Api.Storage;

namespace VolleyBall.Api.Tests;

/// <summary>
/// Registration and auction rules. These were tests of the Angular TournamentService and RoomHost;
/// the rules now run on the server.
/// </summary>
public class CommandsTests
{
    private readonly DataStore _data = new(TestData.NewFolder(), TestData.Json);
    private readonly Commands _c;

    public CommandsTests() => _c = new Commands(_data, new ImageStore(_data));

    private const string Phone1 = "+919876543210";
    private const string Phone2 = "+919876543211";
    private const string Bidder = "+919000000001";

    /// <summary>Two teams and two players, with a small purse so limits are easy to reach.</summary>
    private async Task<(string A, string B, string P1, string P2)> AuctionSetup()
    {
        var a = (await _c.AddTeam(new NewTeam("Smashers", "Smashers", ""))).Id;
        var b = (await _c.AddTeam(new NewTeam("Spikers", "Spikers", ""))).Id;
        var p1 = (await _c.AddPlayer(new NewPlayer("Arjun", "Setter", "", 9), Phone1)).Id;
        var p2 = (await _c.AddPlayer(new NewPlayer("Dev", "Libero", "", null), Phone2)).Id;
        await _c.SetAuctionSettings(new AuctionSettings { Purse = 100, BasePrice = 20, Increment = 10, MaxSquad = 1 });
        return (a, b, p1, p2);
    }

    private Player Player(string id) => _data.Players.Value.Single(p => p.Id == id);

    private static Task<AppException> Refused(Func<Task> act) => Assert.ThrowsAsync<AppException>(act);

    [Fact]
    public async Task Registers_players_with_no_team_and_keeps_numbers_private()
    {
        var (a, _, p1, _) = await AuctionSetup();
        Assert.Equal("smashers", a);
        Assert.All(_data.Players.Value, p => Assert.Equal("", p.TeamId));
        Assert.DoesNotContain(Phone1, File.ReadAllText(_data.Players.FilePath));
        Assert.Equal(Phone1, _data.Private.Value.Contacts[p1]);
    }

    [Fact]
    public async Task Refuses_a_second_team_with_the_same_name_or_a_second_player_with_the_same_number()
    {
        await AuctionSetup();
        await Refused(() => _c.AddTeam(new NewTeam("smashers", "SMA", "")));
        var e = await Refused(() => _c.AddPlayer(new NewPlayer("Other", "Setter", "", null), "98765 43210"));
        Assert.Equal(409, e.Status);
        await Refused(() => _c.AddPlayer(new NewPlayer("Other", "Setter", "", null), "12345"));
    }

    [Fact]
    public async Task Opens_at_the_base_price_raises_by_the_step_and_sells_to_the_highest_bidder()
    {
        var (a, b, p1, _) = await AuctionSetup();
        await _c.StartLot(p1);
        await _c.Bid(a);
        Assert.Equal("Highest bid", (await Refused(() => _c.Bid(a))).Message);
        await _c.Bid(b);
        Assert.Equal([20, 30], _data.Auction.Value.Lot!.Bids.Select(x => x.Amount));

        await _c.SellLot();
        Assert.Null(_data.Auction.Value.Lot);
        Assert.Equal(b, Player(p1).TeamId);
        Assert.Equal(30, Player(p1).SoldPrice);
        Assert.Equal(9, Player(p1).JerseyNo);
    }

    [Fact]
    public async Task Stops_teams_that_are_full_or_cannot_afford_the_next_bid()
    {
        var (a, b, p1, p2) = await AuctionSetup();
        await _c.StartLot(p1);
        await _c.Bid(a);
        await _c.SellLot(); // a is now full (squad of 1)
        await _c.StartLot(p2);
        Assert.Equal("Squad full", (await Refused(() => _c.Bid(a))).Message);

        await _c.SetAuctionSettings(new AuctionSettings { Purse = 100, BasePrice = 120, Increment = 10, MaxSquad = 5 });
        Assert.Equal("Not enough purse", (await Refused(() => _c.Bid(b))).Message);
    }

    [Fact]
    public async Task Unsold_players_can_be_brought_back_and_release_refunds_the_purse()
    {
        var (a, _, p1, _) = await AuctionSetup();
        await _c.StartLot(p1);
        await _c.UnsoldLot();
        Assert.Equal([p1], _data.Auction.Value.Unsold);

        await _c.StartLot(p1);
        Assert.Empty(_data.Auction.Value.Unsold);
        await _c.Bid(a);
        await _c.SellLot();
        await _c.SetCaptain(a, p1);
        await _c.Release(p1);
        Assert.Equal("", Player(p1).TeamId);
        Assert.Null(Player(p1).SoldPrice);
        Assert.Null(_data.Teams.Value.Single(t => t.Id == a).CaptainId);
    }

    [Fact]
    public async Task Only_one_player_at_a_time_and_only_players_without_a_team()
    {
        var (a, _, p1, p2) = await AuctionSetup();
        await _c.StartLot(p1);
        await Refused(() => _c.StartLot(p2));
        await _c.Bid(a);
        await _c.SellLot();
        await Refused(() => _c.StartLot(p1));
    }

    [Fact]
    public async Task Deleting_a_team_sends_its_players_back_to_the_pool()
    {
        var (a, _, p1, _) = await AuctionSetup();
        await _c.StartLot(p1);
        await _c.Bid(a);
        Assert.Equal(409, (await Refused(() => _c.DeleteTeam(a))).Status); // has a bid on the block
        await _c.SellLot();
        await _c.SetBidder(a, Bidder);

        await _c.DeleteTeam(a);
        Assert.DoesNotContain(_data.Teams.Value, t => t.Id == a);
        Assert.Equal("", Player(p1).TeamId);
        Assert.Empty(_data.Private.Value.Bidders);
    }

    [Fact]
    public async Task Will_not_delete_a_team_that_has_matches()
    {
        var (a, b, _, _) = await AuctionSetup();
        await _data.ChangeAsync(d => d.Matches.Add(new Match { Id = "1", HomeId = a, AwayId = b }));
        Assert.Contains("matches", (await Refused(() => _c.DeleteTeam(a))).Message);
    }

    [Fact]
    public async Task Deleting_a_player_clears_them_from_the_auction_entries_and_captaincy()
    {
        var (a, _, p1, p2) = await AuctionSetup();
        await _c.StartLot(p1);
        await _c.Bid(a);
        await _c.SellLot();
        await _c.SetCaptain(a, p1);
        await _c.AddTournament(new NewTournament("Cup", "2026-12-20", "", "league"));
        await _c.JoinTournament("cup", Phone1);
        await _c.StartLot(p2);
        await _c.UnsoldLot();

        await _c.DeletePlayer(p1);
        await _c.DeletePlayer(p2);
        Assert.Empty(_data.Players.Value);
        Assert.Empty(_data.Private.Value.Contacts);
        Assert.Empty(_data.Entries.Value["cup"]);
        Assert.Empty(_data.Auction.Value.Unsold);
        Assert.Null(_data.Teams.Value.Single(t => t.Id == a).CaptainId);
    }

    [Fact]
    public async Task The_captain_must_be_in_the_team()
    {
        var (a, _, p1, _) = await AuctionSetup();
        await Refused(() => _c.SetCaptain(a, p1));
    }

    [Fact]
    public async Task Gives_each_team_one_bidder_number_and_a_number_bids_for_one_team_only()
    {
        var (a, b, _, _) = await AuctionSetup();
        await _c.SetBidder(a, "9000000001");
        Assert.Equal(Bidder, _data.Private.Value.Bidders[a]);
        await _c.SetBidder(b, Bidder);
        Assert.Equal([b], _data.Private.Value.Bidders.Keys);
        await _c.SetBidder(b, "");
        Assert.Empty(_data.Private.Value.Bidders);
    }

    [Fact]
    public async Task Lets_a_registered_player_join_and_leave_a_tournament()
    {
        await AuctionSetup();
        var t = await _c.AddTournament(new NewTournament("Winter Cup", "2026-12-20", "2026-12-22", "knockout"));
        Assert.Equal("winter-cup", t.Id);

        await _c.JoinTournament(t.Id, Phone1);
        await _c.JoinTournament(t.Id, Phone1); // twice does nothing
        await _c.JoinTournament(t.Id, Phone2);
        Assert.Equal(["p1", "p2"], _data.Entries.Value[t.Id]);
        await _c.LeaveTournament(t.Id, Phone1);
        Assert.Equal(["p2"], _data.Entries.Value[t.Id]);

        Assert.Equal(403, (await Refused(() => _c.JoinTournament(t.Id, Bidder))).Status); // not a player
        await _c.DeleteTournament(t.Id);
        Assert.False(_data.Entries.Value.ContainsKey(t.Id));
    }

    [Fact]
    public async Task Checks_tournament_dates_and_format()
    {
        await Refused(() => _c.AddTournament(new NewTournament("Cup", "20-12-2026", "", "league")));
        await Refused(() => _c.AddTournament(new NewTournament("Cup", "2026-12-20", "2026-12-19", "league")));
        await Refused(() => _c.AddTournament(new NewTournament("Cup", "2026-12-20", "", "round-robin")));
    }

    [Fact]
    public async Task Lets_a_logged_in_person_register_themselves_once()
    {
        var me = await _c.RegisterSelf(new NewPlayer("Kiran", "Spiker", "", null), Phone1);
        Assert.Equal("m9876543210", me.Id);
        Assert.Equal("m9876543210", _c.Identify(Phone1).PlayerId);
        Assert.Equal(409, (await Refused(() => _c.RegisterSelf(new NewPlayer("Kiran", "Spiker", "", null), Phone1))).Status);
    }

    // ---- The room (was RoomHost) ----

    [Fact]
    public async Task Only_a_teams_bidder_number_can_enter_the_room_and_shows_their_player_name()
    {
        var (a, _, _, _) = await AuctionSetup();
        Assert.Equal(403, (await Refused(() => _c.EnterRoom(Bidder))).Status);

        await _c.SetBidder(a, Bidder);
        Assert.Equal("Smashers captain", (await _c.EnterRoom(Bidder)).Name);
        await _c.SetBidder(a, Phone1); // Arjun is a player
        Assert.Empty(_data.Auction.Value.Joined); // changing the number takes the old one out
        Assert.Equal("Arjun", (await _c.EnterRoom(Phone1)).Name);
        await _c.LeaveRoom(Phone1);
        Assert.Empty(_data.Auction.Value.Joined);
    }

    [Fact]
    public async Task Takes_room_bids_for_the_right_player_and_amount_and_refuses_late_ones()
    {
        var (a, b, p1, p2) = await AuctionSetup();
        await _c.SetBidder(a, Bidder);
        await _c.StartLot(p1);
        Assert.Equal(403, (await Refused(() => _c.BidFromRoom(Bidder, p1, 20))).Status); // not in the room
        await _c.EnterRoom(Bidder);

        await _c.BidFromRoom(Bidder, p1, 20);
        await _c.Bid(b); // the organiser bids 30 for b
        var late = await Refused(() => _c.BidFromRoom(Bidder, p1, 30)); // they saw 20, so they bid 30: now 40 is next
        Assert.Equal(409, late.Status);
        Assert.Contains("not taken", late.Message);
        await Refused(() => _c.BidFromRoom(Bidder, p2, 40)); // wrong player
        await _c.BidFromRoom(Bidder, p1, 40);
        Assert.Equal([(a, 20), (b, 30), (a, 40)], _data.Auction.Value.Lot!.Bids.Select(x => (x.TeamId, x.Amount)));
    }
}
