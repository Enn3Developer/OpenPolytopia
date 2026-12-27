namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Server;
using Shouldly;

public class ServerStoreTest : IDisposable {
  private const string USERNAME = "Tester";
  private const string PASSWORD = "correct horse battery";
  private readonly TempDatabase _db = new();

  private ServerStore Open(TimeProvider? time = null) => _db.Open(time);
  public void Dispose() { GC.SuppressFinalize(this); _db.Dispose(); }

  [Fact]
  public void RegisterReturnsAccountSessionDistinctIdsAndRejectsDuplicates() {
    using var store = Open();
    var reg = store.Accounts.Register(USERNAME, PASSWORD);
    (reg.Account.Id, reg.Account.Username, reg.Account.DisplayName).ShouldBe((1u, "tester", USERNAME));
    reg.Token.ShouldNotBeNullOrWhiteSpace();
    store.Accounts.Resume(reg.Token).ShouldNotBeNull().Id.ShouldBe(reg.Account.Id);
    store.Accounts.Register("second_user", PASSWORD).Account.Id.ShouldNotBe(reg.Account.Id);
    Should.Throw<ArgumentException>(() => store.Accounts.Register("tEsTeR", PASSWORD));
    Should.Throw<ArgumentException>(() => store.Accounts.Register("TESTER", "a different password"));
    store.Accounts.Login("tester", PASSWORD).ShouldNotBeNull().Account.Id.ShouldBe(reg.Account.Id);
    store.Accounts.Login("tester", "a different password").ShouldBeNull();
    store.Accounts.Register("shortest", new string('x', 12)).ShouldNotBeNull();
    store.Accounts.Register("longest", new string('x', 128)).ShouldNotBeNull();

    var login = store.Accounts.Login("TESTER", PASSWORD).ShouldNotBeNull();
    (login.Account.Id, login.Account.DisplayName, login.Token != reg.Token).ShouldBe((reg.Account.Id, USERNAME, true));
    store.Accounts.Resume(login.Token).ShouldNotBeNull();
    store.Accounts.Resume(reg.Token).ShouldNotBeNull();
  }

  /// <summary>Nobody can try out many passwords, and whoever has an older one keeps it when that gets even harder.</summary>
  [Fact]
  public void APasswordIsALotOfWork() {
    using (var usual = new ServerStore(":memory:")) usual.Accounts.PasswordRounds.ShouldBeGreaterThanOrEqualTo(600_000);
    using (var before = Open()) before.Accounts.Register(USERNAME, PASSWORD);
    using var store = Open();
    store.Accounts.PasswordRounds *= 2;
    store.Accounts.Login(USERNAME, PASSWORD).ShouldNotBeNull();
    store.Accounts.Meet(USERNAME, PASSWORD).ShouldNotBeNull();
    store.Accounts.Meet(USERNAME, "a different password").ShouldBeNull();
  }

  [Theory]
  [InlineData("")]
  [InlineData("ab")]
  [InlineData("this_username_is_way_too_long_to_be_accepted")]
  [InlineData("has space")]
  [InlineData("has-dash")]
  [InlineData("\u00fc\u00f1\u00ef\u00e7\u00f6\u00e9")]
  public void RegisterRejectsAnInvalidUsername(string username) {
    using var store = Open();
    Should.Throw<ArgumentException>(() => store.Accounts.Register(username, PASSWORD));
  }

  [Theory]
  [InlineData(0)]
  [InlineData(5)]
  [InlineData(11)]
  [InlineData(129)]
  public void RegisterRejectsInvalidPasswordLength(int length) {
    using var store = Open();
    Should.Throw<ArgumentException>(() => store.Accounts.Register(USERNAME, new string('x', length)));
  }

  [Theory]
  [InlineData(USERNAME, "wrong password!")]
  [InlineData("nobody", PASSWORD)]
  [InlineData("ab", PASSWORD)]
  [InlineData("has space", PASSWORD)]
  [InlineData(USERNAME, "short")]
  public void LoginRejectsInvalidCredentialsWithoutThrowing(string username, string password) {
    using var store = Open();
    store.Accounts.Register(USERNAME, PASSWORD);
    store.Accounts.Login(username, password).ShouldBeNull();
  }

  [Fact]
  public void SessionsValidateTokensLogoutAndExpiration() {
    var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
    string expiredToken;
    using (var store = Open(clock)) {
      var reg = store.Accounts.Register(USERNAME, PASSWORD);
      var other = store.Accounts.Login(USERNAME, PASSWORD).ShouldNotBeNull();
      string[] badTokens = [
        "", "not base64 at all!", Convert.ToBase64String(new byte[16]),
        Convert.ToBase64String(new byte[32]), (reg.Token[0] == 'A' ? 'B' : 'A') + reg.Token[1..]
      ];
      foreach (var bad in badTokens) store.Accounts.Resume(bad).ShouldBeNull();
      (store.Accounts.Logout(reg.Token), store.Accounts.Resume(reg.Token) == null, store.Accounts.Logout(reg.Token),
        store.Accounts.Logout("garbage"))
        .ShouldBe((true, true, false, false));
      store.Accounts.Resume(other.Token).ShouldNotBeNull();

      clock.Advance(Accounts.SESSION_LIFETIME - TimeSpan.FromMinutes(1));
      store.Accounts.Resume(other.Token).ShouldNotBeNull();
      clock.Advance(TimeSpan.FromMinutes(2));
      store.Accounts.Resume(other.Token).ShouldBeNull();
      var renewed = store.Accounts.Login(USERNAME, PASSWORD).ShouldNotBeNull();
      store.Accounts.Resume(renewed.Token).ShouldNotBeNull();
      expiredToken = renewed.Token;
    }
    clock.Advance(Accounts.SESSION_LIFETIME + TimeSpan.FromDays(1));
    _db.Count("sessions").ShouldBeGreaterThan(0);
    using var restarted = Open(clock);
    _db.Count("sessions").ShouldBe(0, "Nobody can use them any more");
    restarted.Accounts.Resume(expiredToken).ShouldBeNull();
  }

  [Fact]
  public void AccountsIdsStateSchemaAndDisposal() {
    uint accountId;
    string token;
    using (var store = Open()) {
      store.LoadState().Server.ShouldBeNull();
      var reg = store.Accounts.Register(USERNAME, PASSWORD);
      (accountId, token) = (reg.Account.Id, reg.Token);
      store.SaveState(new() { Server = "one", Games = { [1] = "turn 1", [ulong.MaxValue] = "far away" } });
      store.SaveState(new() { Games = { [1] = "turn 12" } });
      Check(store);
    }
    using (Open()) { }
    var restarted = Open();
    var resumed = restarted.Accounts.Resume(token).ShouldNotBeNull();
    (resumed.Id, resumed.Username, resumed.DisplayName).ShouldBe((accountId, "tester", USERNAME));
    restarted.Accounts.Login(USERNAME, PASSWORD).ShouldNotBeNull().Account.Id.ShouldBe(accountId);
    restarted.Accounts.Login(USERNAME, "wrong password!").ShouldBeNull();
    restarted.Accounts.Register("second_user", PASSWORD).Account.Id.ShouldBeGreaterThan(accountId);
    Check(restarted);
    restarted.Dispose();
    restarted.Dispose();
    Should.Throw<ObjectDisposedException>(() => restarted.LoadState());
    _db.ExecSql($"PRAGMA user_version = {Migrations.VERSION + 1};");
    Should.Throw<InvalidOperationException>(() => Open());

    static void Check(ServerStore store) {
      var state = store.LoadState();
      (state.Server, state.Lobbies.Count, state.Games.Count, state.Games[1], state.Games[ulong.MaxValue])
        .ShouldBe(("one", 0, 2, "turn 12", "far away"));
    }
  }

  private static CompletedMatchRecord Match(ulong id, int winner, params (uint Account, int Score, byte Team, uint Tribe)[] players) =>
    new(id, 0, 0, 11, true, 12, winner, players[winner - 1].Team, (long)id, 0, [], [],
      [.. players.Select((p, i) => new CompletedMatchPlayer(i + 1, p.Account, $"p{p.Account}", p.Tribe, p.Team, p.Score, p.Account >= 100))]);

  private static (uint Account, uint Wins, uint Losses, int Best, uint Tribe)[] Board(ServerStore store, byte bracket) =>
    [.. store.GetLeaderboard(bracket).Select(e => (e.AccountId, e.Wins, e.Losses, e.HighestScore, e.FavoriteTribe))];

  [Fact]
  public void LeaderboardsOnlyCountMatchesOfTheirBracketAgainstPeople() {
    using var store = Open();
    for (var i = 0; i < 4; i++) store.Accounts.Register($"player_{i}", PASSWORD);
    store.SaveState(new() {
      CompletedMatches = [
      // 1v1: player 1 beats player 2 twice, then loses to player 2.
      Match(1, 1, (1, 900, 0, 3), (2, 500, 0, 4)),
      Match(2, 2, (2, 700, 0, 4), (1, 800, 0, 3)),
      Match(3, 2, (1, 100, 0, 5), (2, 400, 0, 4)),
      // Free for all: player 3 wins with a huge score that has no place on the other boards.
      Match(4, 3, (1, 200, 0, 7), (2, 300, 0, 7), (3, 9000, 0, 8)),
      // Teams: 3 and 4 against 1 and 2.
      Match(5, 3, (1, 200, 1, 7), (2, 300, 1, 7), (3, 900, 2, 9), (4, 700, 2, 9)),
      // Beating a bot is good fun, and nothing else.
      Match(6, 1, (4, 9999, 0, 1), (100, 10, 0, 2)),
    ]
    });

    Board(store, 0).ShouldBe([(1u, 2u, 1u, 900, 3u), (2u, 1u, 2u, 700, 4u)]);
    Board(store, 1).ShouldBe([(3u, 1u, 0u, 9000, 8u), (2u, 0u, 1u, 300, 7u), (1u, 0u, 1u, 200, 7u)]);
    Board(store, 2).Select(e => (e.Account, e.Wins, e.Losses)).ShouldBe([(3u, 1u, 0u), (4u, 1u, 0u), (1u, 0u, 1u), (2u, 0u, 1u)],
      ignoreOrder: true);
    // A player's own page still tells the whole story.
    var history = store.GetMatchHistory(4);
    (history.Wins, history.Losses, history.HighestScore, history.Matches.Count).ShouldBe((2u, 0u, 9999, 2));
  }

  /// <summary>However the server finds the best players, it has to be those that anybody would find who counts everything by hand.</summary>
  [Fact]
  public void TestTheBestAreTheBest() {
    using var store = Open();
    var dice = new Random(7);
    for (var i = 1; i <= 40; i++) store.Accounts.Register($"player_{i}", PASSWORD);
    List<CompletedMatchRecord> matches = [];
    for (var id = 1ul; id <= 400; id++) {
      // The last ones have an account and have never played with anybody, and whoever has a high number is a bot.
      var people = Enumerable.Range(1, 34).OrderBy(_ => dice.Next()).Take(dice.Next(1, 5)).ToList();
      var hasTeams = people.Count == 4 && dice.Next(2) == 0;
      var seats = people.Select((person, i) => ((uint)person, dice.Next(20) * 100, (byte)(hasTeams ? (i / 2) + 1 : 0), (uint)dice.Next(16))).ToList();
      if (people.Count == 1) seats.Add((100, 50, 0, 2u));
      matches.Add(Match(id, 1 + dice.Next(seats.Count), [.. seats]) with { House = dice.Next(6) == 0 ? HouseRules.RollForIt : HouseRules.None });
    }
    foreach (var some in matches.Chunk(50)) store.SaveState(new() { CompletedMatches = [.. some] });

    int EloOf(uint account, byte bracket) {
      var stats = store.GetMatchHistory(account);
      return bracket switch { 0 => stats.Elo1v1, 1 => stats.EloFfa, _ => stats.EloTeam };
    }
    for (byte bracket = 0; bracket < 3; bracket++) {
      var ofPeople = from match in matches
                     where match.House == HouseRules.None && match.Bracket == (Bracket)bracket && match.Players.Count(player => !player.IsBot) > 1
                     from player in match.Players
                     where !player.IsBot
                     select (player.AccountId, HasWon: match.HasWon(player), player.Score, player.Tribe);
      var byHand = ofPeople.GroupBy(played => played.AccountId).Select(all => (Account: all.Key, Wins: (uint)all.Count(one => one.HasWon),
        Losses: (uint)all.Count(one => !one.HasWon), Best: all.Max(one => one.Score),
        Tribe: all.GroupBy(one => one.Tribe).OrderByDescending(tribe => tribe.Count()).ThenBy(tribe => tribe.Key).First().Key,
        Elo: EloOf(all.Key, bracket)));
      var expected = byHand.OrderByDescending(one => one.Elo).ThenByDescending(one => one.Wins).ThenBy(one => one.Account).ToList();
      expected.Count.ShouldBeGreaterThan(20);
      foreach (var limit in (uint[])[3, 10, 100])
        store.GetLeaderboard(bracket, limit).Select(e => (e.AccountId, e.Wins, e.Losses, e.HighestScore, e.FavoriteTribe, e.Elo)).ShouldBe(expected.Take((int)limit));
    }
  }

  [Fact]
  public void ALeaderboardIsWorkedOutAgainWhenItHasChanged() {
    using var store = Open();
    for (var i = 1; i <= 2; i++) store.Accounts.Register($"player_{i}", PASSWORD);
    store.SaveState(new() { CompletedMatches = [Match(1, 1, (1, 900, 0, 3), (2, 500, 0, 4))] });
    var before = store.GetLeaderboard(0);
    store.SaveState(new() { Games = { [7] = "somebody has moved" } });
    store.GetLeaderboard(0).ShouldBeSameAs(before);
    store.GetLeaderboard(0, limit: 1).Count.ShouldBe(1);
    store.SaveState(new() { Renames = { [2] = "Dario" } });
    store.GetLeaderboard(0).Select(entry => entry.Name).ShouldBe(["player_1", "Dario"]);
    foreach (var id in (ulong[])[2, 3]) store.SaveState(new() { CompletedMatches = [Match(id, 2, (1, 100, 0, 3), (2, 500, 0, 4))] });
    store.GetLeaderboard(0)[0].Name.ShouldBe("Dario");
  }

  /// <summary>The recording of a match gets another page with every order, and from time to time the loose ones are bound.</summary>
  [Fact]
  public void TestLoosePagesAreBoundAndGoAwayWithTheMatch() {
    using var store = Open();
    static ReplayPage Loose(int number) => new(number, [(byte)number], IsBound: false);
    List<int> Numbers(ulong match) => [.. store.State.LoadRecording(match).Select(page => page.Number)];
    store.SaveState(new() { Games = { [1] = "a match", [2] = "another" }, Pages = { [1] = [Loose(0), Loose(1)], [2] = [Loose(0)] } });
    store.SaveState(new() { Pages = { [1] = [Loose(2)] } });
    Numbers(1).ShouldBe([0, 1, 2]);
    store.SaveState(new() { Pages = { [1] = [new(0, [7, 7], IsBound: true), Loose(1)] } });
    var pages = store.State.LoadRecording(1);
    pages.Select(page => (page.Number, page.IsBound, page.Bytes.Length)).ShouldBe([(0, true, 2), (1, false, 1)]);
    Numbers(2).ShouldBe([0], "Every match has its own");
    store.SaveState(new() { Games = { [1] = null } });
    (Numbers(1).Count, Numbers(2).Count).ShouldBe((0, 1));
  }

  [Fact]
  public void OlderHistoriesAreSortedIntoBrackets() {
    using (var store = Open()) {
      for (var i = 0; i < 2; i++) store.Accounts.Register($"player_{i}", PASSWORD);
      var players = """[{"Id":1,"Tribe":"bardur","TeamId":0,"Score":640},{"Id":2,"Tribe":"oumaji","TeamId":0,"Score":320}]""";
      store.SaveState(new() {
        CompletedGames = [new(7, $$$"""{"Id":7,"Game":{"Winner":1,"Players":{{{players}}}},"Accounts":{"1":2,"2":1}}""", [1, 2])],
        CompletedMatches = [Match(7, 1, (2, 640, 0, 1), (1, 320, 0, 2))]
      });
    }
    _db.PutEverythingInOneRow();
    // What a database looked like before histories knew about brackets.
    _db.ExecSql("""
      DROP INDEX match_history_bracket; DROP INDEX match_history_game;
      ALTER TABLE match_history DROP COLUMN bracket; ALTER TABLE match_history DROP COLUMN won;
      ALTER TABLE match_history DROP COLUMN score; ALTER TABLE match_history DROP COLUMN tribe;
      PRAGMA user_version = 3;
      """);

    using var migrated = Open();
    Board(migrated, 0).ShouldBe([(2u, 1u, 0u, 640, 1u), (1u, 0u, 1u, 320, 2u)], ignoreOrder: true);
    Board(migrated, 1).ShouldBeEmpty();
  }
}
