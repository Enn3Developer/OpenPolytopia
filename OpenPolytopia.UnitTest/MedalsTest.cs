namespace OpenPolytopia;

using System.Globalization;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>Who gets a medal, and when. And what the past says about two people.</summary>
public class MedalsTest {
  private const uint BOT = 0x8000_0001u;
  private static readonly int _saturday = Day("2026-12-26");

  private static int Day(string date) => DateOnly.Parse(date, CultureInfo.InvariantCulture).DayNumber;

  /// <summary>A match that says nothing special about anybody: every test adds what it needs.</summary>
  private static CompletedMatchRecord Match(ulong id, int winner, params CompletedMatchPlayer[] players) =>
    new(id, 0, 0, 14, true, 22, winner, players[winner - 1].TeamId, (long)id * 1000, 14, [], [], players) {
      Name = $"Match {id}", Tale = new MatchTale { IsWhole = true, Players = [.. players.Select(p => new PlayerTale { PlayerId = (uint)p.PlayerId, Lost = 1 })] }
    };

  private static CompletedMatchPlayer Person(int seat, uint account, int score = 1230, uint tribe = 0, byte team = 0) => new(seat, account, $"p{account}", tribe, team, score, false);
  private static CompletedMatchPlayer Bot(int seat, int score = 905) => new(seat, BOT + (uint)seat, "Old Stump", 3, 0, score, true);

  private static List<Medal> Judge(CompletedMatchRecord match, int seat = 1, Career career = default) =>
    MedalJudge.Judge(match, match.Players[seat - 1], match.WinnerPlayerId == seat || (match.WinnerTeamId > 0 && match.Players[seat - 1].TeamId == match.WinnerTeamId), career);

  private static CompletedMatchRecord With(CompletedMatchRecord match, Action<PlayerTale> mine, Feats? feats = null, int seat = 1) {
    mine(match.Tale[(uint)seat]!);
    return match with { Feats = new Dictionary<int, Feats> { [seat] = feats ?? new Feats() } };
  }

  [Fact]
  public void TestTheFirstMatchIsWorthSomethingToEverybody() {
    Judge(Match(1, 1, Person(1, 7), Bot(2))).ShouldBe([Medal.OutOfTheBox, Medal.BeginnersLuck]);
    Judge(Match(1, 2, Person(1, 7), Bot(2))).ShouldBe([Medal.OutOfTheBox], "It counts however it goes");
    var friends = Match(1, 1, Person(1, 7), Person(2, 8), Bot(3));
    Judge(friends).ShouldBe([Medal.OutOfTheBox, Medal.BeginnersLuck, Medal.NoHardFeelings]);
    Judge(friends, seat: 2).ShouldBe([Medal.OutOfTheBox]);
    // Whoever wins together with a friend hasn't beaten anybody but the bots.
    var team = Match(1, 1, Person(1, 7, team: 1), Person(2, 8, team: 1), Bot(3));
    foreach (var seat in (int[])[1, 2]) Judge(team, seat).ShouldBe([Medal.OutOfTheBox, Medal.BeginnersLuck]);
  }

  [Fact]
  public void TestWhoeverWalksOutTakesNothingHome() {
    var match = With(Match(1, 2, Person(1, 7), Bot(2)), mine => (mine.Kills, mine.CapitalsTaken, mine.Left, mine.OutAt) = (90, 2, true, 9));
    Judge(match).ShouldBeEmpty();
    // Who is conquered has played to the end: theirs.
    match.Tale[1]!.Left = false;
    Judge(match).ShouldBe([Medal.OutOfTheBox, Medal.CapitalGains, Medal.ChoppingBoard]);
    Judge(match with { Turns = 3 }).ShouldBeEmpty("It was over before it began");
    Judge(match with { House = HouseRules.BigBrother }).ShouldBeEmpty("Whoever makes the rules shouldn't give the medals, too");
  }

  [Fact]
  public void TestDeedsOfAMatch() {
    List<Medal> Lose(Action<PlayerTale> mine, Feats? feats = null) => [.. Judge(With(Match(1, 2, Person(1, 7), Bot(2)), mine, feats)).Skip(1)];
    List<Medal> Win(Action<PlayerTale> mine, Feats? feats = null, uint turns = 22) => [.. Judge(With(Match(1, 1, Person(1, 7), Bot(2)) with { Turns = turns }, mine, feats)).Skip(2)];

    Lose(mine => mine.Kills = 29).ShouldBeEmpty();
    Lose(mine => mine.Kills = 30).ShouldBe([Medal.ChoppingBoard]);
    Lose(mine => mine.CapitalsTaken = 1).ShouldBe([Medal.CapitalGains]);
    Lose(mine => mine.Giants = 4).ShouldBeEmpty();
    Lose(mine => mine.Giants = 5).ShouldBe([Medal.FriendsInHighPlaces]);
    Lose(_ => { }, new Feats(HasMonument: true)).ShouldBe([Medal.MonumentalEgo]);
    Lose(_ => { }, new Feats(SawEverything: true, KnowsEverything: true)).ShouldBe([Medal.NoTileUnturned, Medal.TechTreeHugger]);
    Lose(mine => mine.LostCapital = true).ShouldBeEmpty();
    Win(mine => mine.LostCapital = true).ShouldBe([Medal.BackToTheDrawingBoard]);

    Win(mine => (mine.Lost, mine.Kills) = (0, 5)).ShouldBe([Medal.NotAScratch]);
    Win(mine => (mine.Lost, mine.Kills) = (0, 4)).ShouldBeEmpty("There was no war to speak of");
    Win(mine => (mine.Lost, mine.Kills) = (1, 25)).ShouldBeEmpty();
    var late = With(Match(1, 1, Person(1, 7), Bot(2)), mine => (mine.Lost, mine.Kills) = (0, 9));
    late.Tale.IsWhole = false;
    Judge(late).ShouldNotContain(Medal.NotAScratch, "Nobody knows what happened before");

    Win(_ => { }, new Feats(HasAttacked: false)).ShouldBe([Medal.NobodyGotHurt]);
    Win(_ => { }, new Feats(HasAttacked: false), turns: 14).ShouldBeEmpty("Being nice for so little is easy");
    Lose(_ => { }, new Feats(HasAttacked: false)).ShouldBeEmpty();
  }

  [Fact]
  public void TestHomeByDinnerMeansThatEverybodyWasConquered() {
    CompletedMatchRecord Conquest(uint turns, bool leaves) {
      var match = Match(1, 1, Person(1, 7), Bot(2), Bot(3)) with { Turns = turns };
      foreach (var seat in (uint[])[2, 3]) match.Tale[seat]!.OutAt = 9;
      match.Tale[3]!.Left = leaves;
      return match;
    }
    Judge(Conquest(15, leaves: false)).ShouldContain(Medal.HomeByDinner);
    Judge(Conquest(16, leaves: false)).ShouldNotContain(Medal.HomeByDinner);
    Judge(Conquest(9, leaves: true)).ShouldNotContain(Medal.HomeByDinner, "The last one just went away");
    Judge(Match(1, 1, Person(1, 7), Bot(2)) with { Turns = 10 }).ShouldNotContain(Medal.HomeByDinner, "The other one is still there");
  }

  [Fact]
  public void TestCareers() {
    var match = Match(1, 2, Person(1, 7), Bot(2));
    var tribes = (uint)Enum.GetValues<TribeType>().Length;
    Judge(match, career: new(49, tribes - 1, 0)).ShouldBe([Medal.OutOfTheBox]);
    Judge(match, career: new(50, 0, 0)).ShouldContain(Medal.PartOfTheFurniture);
    Judge(match, career: new(1, tribes, 0)).ShouldContain(Medal.IdentityCrisis);
    // The days only count when it's their match.
    Judge(match, career: new(1, 0, 7)).ShouldBe([Medal.OutOfTheBox]);
    Judge(match with { Day = _saturday }, career: new(1, 0, 6)).ShouldBe([Medal.OutOfTheBox]);
    Judge(match with { Day = _saturday }, career: new(1, 0, 7)).ShouldBe([Medal.OutOfTheBox, Medal.SevenDayItch]);
    var won = Match(1, 1, Person(1, 7), Bot(2));
    Judge(won with { Day = _saturday }).ShouldContain(Medal.SaturdayKnight);
    Judge(won with { Day = _saturday + 1 }).ShouldNotContain(Medal.SaturdayKnight);
  }

  [Fact]
  public void TestSecrets() {
    var last = Match(1, 2, Person(1, 7, score: 310), Bot(2), Bot(3), Bot(4));
    Judge(last).ShouldBe([Medal.OutOfTheBox, Medal.WoodenSpoon]);
    Judge(Match(1, 2, Person(1, 7, score: 310), Bot(2), Bot(3))).ShouldNotContain(Medal.WoodenSpoon, "The last of three is also the third");
    last.Tale[3]!.OutAt = 12;
    Judge(last).ShouldNotContain(Medal.WoodenSpoon, "Somebody had to go home before");
    last.Tale[3]!.Left = true;
    Judge(last).ShouldContain(Medal.WoodenSpoon, "Who walks out isn't last, but gone");
    last.Tale[1]!.OutAt = 5;
    Judge(last).ShouldContain(Medal.WoodenSpoon);

    Judge(With(Match(1, 2, Person(1, 7), Bot(2)), _ => { }, new Feats(Ducks: 9))).ShouldNotContain(Medal.Quack);
    Judge(With(Match(1, 2, Person(1, 7), Bot(2)), _ => { }, new Feats(Ducks: 10))).ShouldContain(Medal.Quack);
    Judge(Match(1, 2, Person(1, 7, score: 4500), Bot(2))).ShouldContain(Medal.NiceRoundNumber);
    Judge(Match(1, 2, Person(1, 7, score: 4505), Bot(2))).ShouldNotContain(Medal.NiceRoundNumber);
    Judge(Match(1, 2, Person(1, 7, score: 0), Bot(2))).ShouldNotContain(Medal.NiceRoundNumber, "Nothing is not a number to be proud of");
    foreach (var medal in Enum.GetValues<Medal>()) MedalRules.IsSecret(medal).ShouldBe(medal is >= Medal.WoodenSpoon and <= Medal.NiceRoundNumber);
  }

  [Fact]
  public void TestAMedalIsGivenOnceWithItsDateAndItsMatch() {
    using var db = new TempDatabase();
    using var store = db.Open();
    for (var i = 1; i <= 2; i++) store.Accounts.Register($"player_{i}", TestGames.PASSWORD);
    store.SaveState(new() { CompletedMatches = [Match(5, 2, Person(1, 1), Bot(2))] });
    var first = store.Medals.Show(1, today: 0, isLooking: false).Medals.ShouldHaveSingleItem();
    (first.Medal, first.AccountId, first.GameId, first.Match, first.EarnedAtUnixMs, first.IsNew).ShouldBe((Medal.OutOfTheBox, 1u, 5ul, "Match 5", 5000L, true));

    // The next match gives what was still missing, and leaves the first one where it was.
    store.SaveState(new() { CompletedMatches = [Match(6, 1, Person(1, 1), Bot(2)), Match(6, 1, Person(1, 1), Bot(2))] });
    store.SaveState(new() { CompletedMatches = [Match(7, 1, Person(1, 1), Bot(2))] });
    store.Medals.Show(1, 0, isLooking: true).Medals.Select(m => (m.Medal, m.GameId, m.IsNew))
      .ShouldBe([(Medal.OutOfTheBox, 5ul, true), (Medal.BeginnersLuck, 6ul, true)]);
    store.Medals.Show(1, 0, isLooking: false).Medals.ShouldAllBe(medal => !medal.IsNew, "Now they have been seen");
    store.Medals.From(6, 1).ShouldHaveSingleItem().Medal.ShouldBe(Medal.BeginnersLuck);
    store.Medals.From(7, 1).ShouldBeEmpty();
    store.Medals.Show(2, 0, false).Medals.ShouldBeEmpty();
    store.Medals.Show(99, 0, true).Matches.ShouldBe(0u, "Nobody knows who that is");
  }

  [Fact]
  public void TestTheShelfKnowsTribesMatchesAndDays() {
    using var db = new TempDatabase();
    using var store = db.Open();
    store.Accounts.Register("player_1", TestGames.PASSWORD);
    var id = 0ul;
    // Seven days in a row: a match of the day each, and with every victory another tribe.
    for (var day = 0; day < 7; day++) {
      store.Medals.Show(1, _saturday, false).Medals.ShouldNotContain(medal => medal.Medal == Medal.SevenDayItch);
      store.SaveState(new() { CompletedMatches = [Match(++id, day % 2 == 0 ? 1 : 2, Person(1, 1, tribe: (uint)(day / 4)), Bot(2)) with { Day = _saturday - 6 + day }] });
    }
    var shelf = store.Medals.Show(1, _saturday, false);
    shelf.Medals.Select(m => m.Medal).ShouldBe([Medal.OutOfTheBox, Medal.BeginnersLuck, Medal.SaturdayKnight, Medal.SevenDayItch], ignoreOrder: true);
    (shelf.Matches, shelf.Streak).ShouldBe((7u, 7u));
    shelf.Tribes.Select(t => (t.Tribe, t.Wins)).ShouldBe([(0u, 2u), (1u, 2u)]);

    // A victory with each of the others makes the collection complete.
    foreach (var tribe in Enum.GetValues<TribeType>().Skip(2)) {
      store.Medals.Show(1, 0, false).Medals.ShouldNotContain(medal => medal.Medal == Medal.IdentityCrisis);
      store.SaveState(new() { CompletedMatches = [Match(++id, 1, Person(1, 1, tribe: (uint)tribe), Bot(2))] });
    }
    store.Medals.Show(1, 0, false).Medals.ShouldContain(medal => medal.Medal == Medal.IdentityCrisis);
  }

  [Fact]
  public void TestHouseRulesCountForNothing() {
    using var db = new TempDatabase();
    using var store = db.Open();
    for (var i = 1; i <= 2; i++) store.Accounts.Register($"player_{i}", TestGames.PASSWORD);
    var rich = Match(1, 1, Person(1, 1, score: 99000, tribe: 5), Person(2, 2, score: 40)) with { House = HouseRules.BigBrother | HouseRules.RollForIt };
    store.SaveState(new() { CompletedMatches = [rich] });
    var shelf = store.Medals.Show(1, 0, false);
    (shelf.Medals.Count, shelf.Matches, shelf.Tribes.Count).ShouldBe((0, 0u, 0));
    store.GetLeaderboard(0).ShouldBeEmpty();
    var past = store.GetMatchHistory(1);
    (past.Matches.ShouldHaveSingleItem().IsRanked, past.HighestScore, past.Wins).ShouldBe((false, 0, 1u), "It has been played, though, and won");
    store.GetHeadToHead(1, [2]).Select(v => (v.Won, v.Lost)).ShouldBe([(1u, 0u)], "The two of them had the same coins");

    store.SaveState(new() { CompletedMatches = [Match(2, 1, Person(1, 1, score: 1200, tribe: 5), Person(2, 2, score: 40))] });
    shelf = store.Medals.Show(1, 0, false);
    (shelf.Matches, shelf.Tribes.ShouldHaveSingleItem().Wins).ShouldBe((1u, 1u));
    store.GetLeaderboard(0).Select(e => (e.Name, e.HighestScore, e.Wins)).ShouldBe([("player_1", 1200, 1u), ("player_2", 40, 0u)]);
  }

  [Fact]
  public void TestTwoPeopleAndTheirMatches() {
    using var db = new TempDatabase();
    using var store = db.Open();
    for (var i = 1; i <= 4; i++) store.Accounts.Register($"player_{i}", TestGames.PASSWORD);
    store.SaveState(new() {
      CompletedMatches = [
      Match(1, 1, Person(1, 1), Person(2, 2)), Match(2, 2, Person(1, 1), Person(2, 2)), Match(3, 1, Person(1, 2), Person(2, 1), Person(3, 3)),
      // Somebody else has won, a bot has won, or both have won together: it says nothing about these two.
      Match(4, 3, Person(1, 1), Person(2, 2), Person(3, 3)), Match(5, 3, Person(1, 1), Person(2, 2), Bot(3)), Match(6, 1, Person(1, 1, team: 1), Person(2, 2, team: 1), Person(3, 3, team: 2)),
      Match(7, 1, Person(1, 1), Bot(2)),
    ]
    });
    List<(uint, uint, uint)> Versus(uint account, params uint[] others) => [.. store.GetHeadToHead(account, others).Select(v => (v.AccountId, v.Won, v.Lost))];
    Versus(1, 2).ShouldBe([(2u, 1u, 2u)]);
    Versus(2, 1).ShouldBe([(1u, 2u, 1u)], "The same from the other side of the table");
    Versus(1, 1, 3, 4, 3).ShouldBe([(3u, 1u, 1u), (4u, 0u, 0u)]);
    store.PeopleOf(3).ShouldBe([1u, 2u, 3u]);
    store.PeopleOf(7).ShouldBe([1u], "Bots have no past");
  }

  [Fact]
  public void TestAnOlderDatabaseGetsAShelf() {
    using var db = new TempDatabase();
    using (var store = db.Open()) {
      store.Accounts.Register("player_1", TestGames.PASSWORD);
      store.SaveState(new() { CompletedMatches = [Match(1, 1, Person(1, 1, tribe: 4), Bot(2)) with { Day = _saturday }] });
    }
    db.UnfoldMatches();
    db.ExecSql("DROP TABLE medals; PRAGMA user_version = 6;");
    using var migrated = db.Open();
    var shelf = migrated.Medals.Show(1, _saturday, false);
    shelf.Medals.ShouldBeEmpty("The past gives no medals");
    (shelf.Matches, shelf.Streak, shelf.Tribes.Single().Tribe).ShouldBe((1u, 1u, 4u), "But nobody has forgotten it");
    migrated.SaveState(new() { CompletedMatches = [Match(2, 2, Person(1, 1), Bot(2))] });
    migrated.Medals.Show(1, 0, false).Medals.ShouldHaveSingleItem().GameId.ShouldBe(2ul);
  }

  [Fact]
  public async Task TestTheEndOfAMatchBetweenPeople() {
    await using var server = await TestServer.StartTempAsync();
    using var stranger = await server.RegisterAsync("medal_bea");
    // Somebody who asks how a match went before it's played doesn't spoil its story.
    for (var id = 1ul; id < 5; id++) (await stranger.RequestAsync<EndingPacket>(new GetEndingPacket { GameId = id })).Tale.Players.ShouldBeEmpty();
    using var match = await server.StartMatchAsync("medal_clara", "medal_dario");
    async Task<EndingPacket> EndingAsync(TestClient player) => await player.RequestAsync<EndingPacket>(new GetEndingPacket { GameId = match.Id });
    for (var turn = 1; turn < 5; turn++) {
      (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
      (await match.B.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    }
    var soon = await EndingAsync(match.A);
    (soon.Tale.Players.Count, soon.Medals.Count, soon.Versus.Count).ShouldBe((0, 0, 0), "It's not over yet");

    await match.B.SendAsync(new ResignGamePacket { GameId = match.Id });
    await match.A.ExpectAsync<GameOverPacket>(p => p.GameId == match.Id);
    var hers = await EndingAsync(match.A);
    hers.Medals.Select(m => (m.Medal, m.AccountId)).ShouldBe([(Medal.OutOfTheBox, match.A.AccountId), (Medal.BeginnersLuck, match.A.AccountId), (Medal.NoHardFeelings, match.A.AccountId)]);
    hers.Tale.Players.Select(p => (p.PlayerId, p.Scores.Length, p.Left)).ShouldBe([(1u, 6, false), (2u, 5, true)]);
    hers.Versus.Select(v => (v.AccountId, v.Won, v.Lost)).ShouldBe([(match.B.AccountId, 1u, 0u)]);
    var his = await EndingAsync(match.B);
    his.Medals.ShouldBeEmpty();
    his.Versus.Select(v => (v.AccountId, v.Won, v.Lost)).ShouldBe([(match.A.AccountId, 0u, 1u)]);

    // Whoever only watched gets to know how it went, and nothing about the two of them.
    var theirs = await EndingAsync(stranger);
    (theirs.Tale.Players.Count, theirs.Medals.Count, theirs.Versus.Count).ShouldBe((2, 0, 0));
    (await EndingAsync(stranger)).GameId.ShouldBe(match.Id);
    (await stranger.RequestAsync<EndingPacket>(new GetEndingPacket { GameId = 999 })).Tale.Players.ShouldBeEmpty();

    var shelf = await match.A.RequestAsync<MedalsPacket>(new GetMedalsPacket { Looking = true });
    (shelf.Medals.Count, shelf.Medals.TrueForAll(m => m.IsNew), shelf.Matches, shelf.Tribes.Count).ShouldBe((3, true, 1u, 1));
    (await match.A.RequestAsync<MedalsPacket>(new GetMedalsPacket())).Medals.ShouldAllBe(m => !m.IsNew);
    (await stranger.RequestAsync<HeadToHeadPacket>(new GetHeadToHeadPacket { AccountIds = [match.A.AccountId] })).Versus.Single().Won.ShouldBe(0u);
  }

  [Fact]
  public async Task TestAroundAComputerEverybodySeesAllTheMedals() {
    var time = new ManualTimeProvider(DateTimeOffset.Parse("2026-12-24T12:00:00Z", CultureInfo.InvariantCulture));
    await using var server = await TestServer.StartTempAsync(time, house: TestGames.PASSWORD);
    using var clara = await server.RegisterAsync("couch_clara");
    var table = (await clara.CreateLobbyAsync(maxPlayers: 2, timerMode: 2)).LobbyId;
    await clara.RequestAsync<HostActionResponsePacket>(new SeatFriendPacket { LobbyId = table, Name = "Dario", Tribe = 1 });
    var dario = (await clara.GetLobbiesAsync()).Lobbies.Single().Players[1].PlayerId;
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = table })).Result.ShouldBe(LobbyActionResult.Ok);
    await clara.ExpectAsync<GameStatePacket>(p => p.GameId == table, TimeSpan.FromSeconds(30));
    // Ten ducks take some patience.
    for (var i = 0; i < 10; i++) {
      time.Advance(TimeSpan.FromSeconds(2));
      await clara.RequestAsync<ReactionPacket>(new ReactionPacket { GameId = table, Reaction = Reaction.Duck });
    }
    for (var turn = 1; turn < 5; turn++) {
      (await clara.EndTurnAsync(table)).Result.ShouldBe(GameActionResult.Ok);
      await clara.SendAsync(new SitDownPacket { GameId = table, PlayerId = 2 });
      await clara.ExpectAsync<SatDownPacket>();
      (await clara.EndTurnAsync(table)).Result.ShouldBe(GameActionResult.Ok);
      if (turn == 4) break;
      await clara.SendAsync(new SitDownPacket { GameId = table, PlayerId = 1 });
      await clara.ExpectAsync<SatDownPacket>();
    }
    // Dario is in front of the computer, and gives up.
    await clara.SendAsync(new ResignGamePacket { GameId = table });
    await clara.ExpectAsync<GameOverPacket>(p => p.GameId == table);
    var ending = await clara.RequestAsync<EndingPacket>(new GetEndingPacket { GameId = table });
    ending.Medals.Select(m => (m.Medal, m.AccountId)).ShouldBe([(Medal.OutOfTheBox, clara.AccountId), (Medal.BeginnersLuck, clara.AccountId), (Medal.NoHardFeelings, clara.AccountId), (Medal.Quack, clara.AccountId)]);
    ending.Versus.Single().AccountId.ShouldBe(clara.AccountId, "He is the one who is asking");
    (ending.Versus.Single().Won, ending.Versus.Single().Lost).ShouldBe((0u, 1u));
    dario.ShouldNotBe(clara.AccountId);
  }

  [Fact]
  public void TestPackets() {
    static T RoundTrip<T>(T packet) where T : Common.Network.INetworkSerializable, new() {
      List<byte> bytes = [];
      packet.Serialize(bytes);
      var (back, index) = (new T(), 0u);
      back.Deserialize([.. bytes], ref index);
      index.ShouldBe((uint)bytes.Count);
      return back;
    }
    var tale = new PlayerTale {
      PlayerId = 1, Scores = [2, 3, 5], Kills = 4, Attacks = 5, Lost = 6, Trained = 7, Built = 8, Techs = 9, Taken = 10, Villages = 11, CapitalsTaken = 12, LostCapital = true, Steps = 13,
      MostUnits = 14, Giants = 15, TurnsAhead = 16, Sailed = true, OutAt = 17, Left = true
    };
    var ending = RoundTrip(new EndingPacket {
      GameId = 3, Tale = new MatchTale { IsWhole = true, FirstBlood = 1, FirstBloodTurn = 2, MostTaken = 3, Players = [tale] },
      Medals = [new MedalEntry { Medal = Medal.Quack, AccountId = 4, GameId = 5, Match = "Whale, Whale, Whale", EarnedAtUnixMs = 6, IsNew = true }], Versus = [new HeadToHead { AccountId = 7, Won = 8, Lost = 9 }]
    });
    (ending.GameId, ending.Tale.IsWhole, ending.Tale.FirstBlood, ending.Tale.FirstBloodTurn, ending.Tale.MostTaken).ShouldBe((3ul, true, 1u, 2u, 3u));
    foreach (var field in typeof(PlayerTale).GetFields()) field.GetValue(ending.Tale.Players.Single()).ShouldBe(field.GetValue(tale), field.Name);
    foreach (var medal in ending.Medals) (medal.Medal, medal.AccountId, medal.GameId, medal.Match, medal.EarnedAtUnixMs, medal.IsNew).ShouldBe((Medal.Quack, 4u, 5ul, "Whale, Whale, Whale", 6L, true));
    (ending.Versus.Single().AccountId, ending.Versus.Single().Won, ending.Versus.Single().Lost).ShouldBe((7u, 8u, 9u));
    var shelf = RoundTrip(new MedalsPacket { Matches = 3, Streak = 2, Tribes = [new TribeWins { Tribe = 5, Wins = 6 }] });
    (shelf.Matches, shelf.Streak, shelf.Tribes.Single().Tribe, shelf.Tribes.Single().Wins).ShouldBe((3u, 2u, 5u, 6u));
    RoundTrip(new GetMedalsPacket { Looking = true }).Looking.ShouldBeTrue();
    RoundTrip(new GetEndingPacket { GameId = 9 }).GameId.ShouldBe(9ul);
    RoundTrip(new GetHeadToHeadPacket { AccountIds = [1, 2] }).AccountIds.ShouldBe([1u, 2u]);
    RoundTrip(new HeadToHeadPacket { Versus = [new HeadToHead { AccountId = 1, Won = 2, Lost = 3 }] }).Versus.Single().Lost.ShouldBe(3u);
  }
}
