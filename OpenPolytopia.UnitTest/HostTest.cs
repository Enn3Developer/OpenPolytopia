namespace OpenPolytopia;

using Common;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>What whoever sets the table can do with it, and what happens when they are not there.</summary>
public class HostTest {
  private const uint HOST = 1, GUEST = 2, OTHER = 3;
  private const byte UNIQUE = 1, MIRROR = 2;
  private static readonly uint[] _tribes = [0, 1, 2, 3, 4];

  private readonly HashSet<uint> _away = [];
  private readonly LobbyManager _lobbies;
  private readonly LobbyData _table;

  public HostTest() {
    _lobbies = new LobbyManager { IsOnline = id => !_away.Contains(id) };
    _table = NewTable();
  }

  private LobbyData NewTable(uint timer = 0) {
    _lobbies.CreateLobby(4, 14, new LobbyPlayerData { PlayerId = HOST, Name = "Clara" }, out var lobby, timer).ShouldBe(LobbyActionResult.Ok);
    return lobby!;
  }

  private void Sit(uint id, uint tribe = 0) => _lobbies.JoinLobby(_table.Id, new LobbyPlayerData { PlayerId = id, Name = $"p{id}", Tribe = tribe }).ShouldBe(LobbyActionResult.Ok);
  private void Ready(uint id, bool ready = true) => _lobbies.SetReady(_table.Id, id, ready).ShouldBe(LobbyActionResult.Ok);
  private uint Bot(uint tribe = 0) {
    _lobbies.AddBot(_table.Id, HOST, 2, tribe, 0, _tribes, out var id).ShouldBe(LobbyActionResult.Ok);
    return id;
  }

  /// <summary>The rules as they are, to change some of them.</summary>
  private ChangeLobbyPacket Rules() => new() {
    LobbyId = _table.Id, MaxPlayers = _table.MaxPlayers, WorldSize = _table.WorldSize, TimerMode = _table.TimerMode, GameMode = _table.GameMode, MapType = _table.MapType,
    MapSeed = _table.MapSeed, TribeDraftMode = _table.TribeDraftMode, FogEnabled = _table.FogEnabled, AllowSpectators = _table.AllowSpectators, Teams = _table.Teams,
  };
  private LobbyActionResult Change(Action<ChangeLobbyPacket> change, uint who = HOST) {
    var rules = Rules();
    change(rules);
    return _lobbies.Change(rules, who, _tribes);
  }

  [Fact]
  public void TestOtherRulesNeedAnotherYes() {
    Sit(GUEST);
    Ready(GUEST);
    // One seat more or less is the same match.
    Change(rules => rules.MaxPlayers = 3).ShouldBe(LobbyActionResult.Ok);
    _table[GUEST]!.Ready.ShouldBeTrue();
    Change(rules => (rules.WorldSize, rules.MapType, rules.GameMode, rules.FogEnabled) = (18, 2, 1, false)).ShouldBe(LobbyActionResult.Ok);
    (_table.WorldSize, _table.MapType, _table.GameMode, _table.FogEnabled, _table.MaxPlayers).ShouldBe((18u, 2u, 1u, false, 3u));
    _table[GUEST]!.Ready.ShouldBeFalse("They had said yes to something else");
  }

  [Fact]
  public void TestImpossibleRulesChangeNothing() {
    Sit(GUEST);
    Sit(OTHER);
    Change(rules => rules.MaxPlayers = 2).ShouldBe(LobbyActionResult.NoRoom);
    Change(rules => rules.WorldSize = 9).ShouldBe(LobbyActionResult.InvalidParameters);
    Change(rules => rules.Teams = 1).ShouldBe(LobbyActionResult.InvalidParameters);
    Change(rules => rules.Teams = 5).ShouldBe(LobbyActionResult.InvalidParameters);
    Change(rules => rules.MapType = 9).ShouldBe(LobbyActionResult.InvalidParameters);
    Change(rules => rules.MapType = 1, GUEST).ShouldBe(LobbyActionResult.NotHost);
    Change(rules => rules.LobbyId = 99).ShouldBe(LobbyActionResult.LobbyNotFound);
    (_table.MaxPlayers, _table.WorldSize, _table.Teams, _table.MapType).ShouldBe((4u, 14u, (byte)0, 0u));
  }

  [Fact]
  public void TestTeamsAreDealtAndFilled() {
    Sit(GUEST);
    var bot = Bot();
    Change(rules => rules.Teams = 2).ShouldBe(LobbyActionResult.Ok);
    _table.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)2, (byte)1]);
    Sit(OTHER);
    _table[OTHER]!.TeamId.ShouldBe((byte)2, "There were fewer of them");

    // The host moves anybody, the others only themselves.
    _lobbies.ChangeSeat(new ChangeSeatPacket { LobbyId = _table.Id, PlayerId = GUEST, TeamId = 1 }, HOST, _tribes).ShouldBe(LobbyActionResult.Ok);
    _table[GUEST]!.TeamId.ShouldBe((byte)1);
    _lobbies.ChangeSeat(new ChangeSeatPacket { LobbyId = _table.Id, PlayerId = bot, TeamId = 2, BotDifficulty = 1 }, GUEST, _tribes).ShouldBe(LobbyActionResult.NotHost);
    _lobbies.SetTeam(_table.Id, GUEST, 2).ShouldBe(LobbyActionResult.Ok);
    Change(rules => rules.Teams = 0).ShouldBe(LobbyActionResult.Ok);
    _table.Players.ShouldAllBe(p => p.TeamId == 0);
  }

  [Fact]
  public void TestTheDraftSettlesTheTribes() {
    var bot = Bot(tribe: 1);
    Sit(GUEST, tribe: 1);
    Sit(OTHER, tribe: 0);
    Change(rules => rules.TribeDraftMode = UNIQUE).ShouldBe(LobbyActionResult.Ok);
    _table.Players.Select(p => p.Tribe).Distinct().Count().ShouldBe(4);
    (_table[HOST]!.Tribe, _table[GUEST]!.Tribe).ShouldBe((0u, 1u), "Bots give up theirs before people do");
    _table[bot]!.Tribe.ShouldNotBe(1u);
    _lobbies.ChangeSeat(new ChangeSeatPacket { LobbyId = _table.Id, PlayerId = bot, Tribe = 1, BotDifficulty = 2 }, HOST, _tribes).ShouldBe(LobbyActionResult.TribeTaken);

    Change(rules => rules.TribeDraftMode = MIRROR).ShouldBe(LobbyActionResult.Ok);
    _table.Players.ShouldAllBe(p => p.Tribe == 0);
  }

  [Fact]
  public void TestTheHostChangesBotsAndEmptiesSeats() {
    Sit(GUEST);
    var bot = Bot();
    var name = _table[bot]!.Name;
    _lobbies.ChangeSeat(new ChangeSeatPacket { LobbyId = _table.Id, PlayerId = bot, Tribe = 3, BotDifficulty = 4 }, HOST, _tribes).ShouldBe(LobbyActionResult.Ok);
    (_table[bot]!.Tribe, _table[bot]!.BotDifficulty, _table[bot]!.Name, _table[bot]!.Ready).ShouldBe((3u, (byte)4, name, true), "It's still the same person");
    foreach (var (tribe, difficulty) in ((uint, byte)[])[(9, 1), (1, 0), (1, 5)])
      _lobbies.ChangeSeat(new ChangeSeatPacket { LobbyId = _table.Id, PlayerId = bot, Tribe = tribe, BotDifficulty = difficulty }, HOST, _tribes).ShouldBe(LobbyActionResult.InvalidParameters);
    // The tribe of a person is their own business.
    _lobbies.ChangeSeat(new ChangeSeatPacket { LobbyId = _table.Id, PlayerId = GUEST, Tribe = 3, BotDifficulty = 4 }, HOST, _tribes).ShouldBe(LobbyActionResult.Ok);
    (_table[GUEST]!.Tribe, _table[GUEST]!.IsBot, _table[GUEST]!.BotDifficulty).ShouldBe((0u, false, (byte)0));

    _lobbies.EmptySeat(_table.Id, GUEST, bot).ShouldBe(LobbyActionResult.NotHost);
    _lobbies.EmptySeat(_table.Id, HOST, HOST).ShouldBe(LobbyActionResult.InvalidParameters);
    _lobbies.EmptySeat(_table.Id, HOST, GUEST).ShouldBe(LobbyActionResult.Ok);
    _lobbies.EmptySeat(_table.Id, HOST, bot).ShouldBe(LobbyActionResult.Ok);
    _lobbies.EmptySeat(_table.Id, HOST, bot).ShouldBe(LobbyActionResult.NotInLobby);
    _table.Players.Select(p => p.PlayerId).ShouldBe([HOST]);
  }

  [Fact]
  public void TestTheHostStartsWithWhoeverIsThere() {
    _lobbies.Start(_table.Id, HOST).ShouldBe(LobbyActionResult.NotEnoughPlayers);
    Sit(GUEST);
    _lobbies.Start(_table.Id, HOST).ShouldBe(LobbyActionResult.NotEverybodyReady);
    Ready(GUEST);
    _table.Starting.ShouldBeFalse("Two seats are free and nobody has said not to wait");
    _lobbies.Start(_table.Id, GUEST).ShouldBe(LobbyActionResult.NotHost);
    _lobbies.Start(_table.Id, HOST).ShouldBe(LobbyActionResult.Ok);
    (_table.Starting, _table.MaxPlayers).ShouldBe((true, 2u));
  }

  [Fact]
  public void TestAMatchThatCannotBeginNeedsAnotherYes() {
    Sit(GUEST);
    var bot = Bot();
    Ready(GUEST);
    _lobbies.Start(_table.Id, HOST).ShouldBe(LobbyActionResult.Ok);
    Change(rules => rules.MapType = 1).ShouldBe(LobbyActionResult.LobbyAlreadyStarted);
    _lobbies.CallOff(_table.Id).ShouldBe(_table);
    (_table.Starting, _table[HOST]!.Ready, _table[GUEST]!.Ready, _table[bot]!.Ready).ShouldBe((false, false, false, true));
    Change(rules => rules.MapType = 1).ShouldBe(LobbyActionResult.Ok);
  }

  [Fact]
  public void TestNobodyPlaysAgainstNobody() {
    Sit(GUEST);
    Change(rules => (rules.Teams, rules.MaxPlayers) = (2, 2)).ShouldBe(LobbyActionResult.Ok);
    _lobbies.SetTeam(_table.Id, GUEST, 1).ShouldBe(LobbyActionResult.Ok);
    Ready(GUEST);
    _lobbies.Start(_table.Id, HOST).ShouldBe(LobbyActionResult.OneTeam);
    Ready(HOST);
    _table.Starting.ShouldBeFalse("Not even by itself");
    _lobbies.SetTeam(_table.Id, GUEST, 2).ShouldBe(LobbyActionResult.Ok);
    _table.Starting.ShouldBeTrue();
  }

  [Fact]
  public void TestTheNextOneDecidesWhileTheHostIsAway() {
    Sit(GUEST);
    Ready(HOST);
    _away.Add(HOST);
    _lobbies.Look(_table).Host!.PlayerId.ShouldBe(GUEST);
    (_table[HOST]!.Online, _table[GUEST]!.Online).ShouldBe((false, true));
    Change(rules => rules.MapType = 1).ShouldBe(LobbyActionResult.NotHost);
    Change(rules => rules.MapType = 1, GUEST).ShouldBe(LobbyActionResult.Ok);
    _away.Remove(HOST);
    Change(rules => rules.MapType = 2, GUEST).ShouldBe(LobbyActionResult.NotHost);
    Change(rules => rules.MapType = 2).ShouldBe(LobbyActionResult.Ok);
    // With nobody there it is still the table of whoever set it.
    _away.UnionWith([HOST, GUEST]);
    _lobbies.Look(_table).Host!.PlayerId.ShouldBe(HOST);
  }

  [Fact]
  public void TestLiveTablesGoAwayAfterTheirPeople() {
    var daily = NewTable(timer: 1);
    var now = DateTimeOffset.UnixEpoch;
    _lobbies.RemoveAbandoned(now).ShouldBeEmpty();
    _away.Add(HOST);
    Bot(); // A bot is no company.
    _lobbies.RemoveAbandoned(now).ShouldBeEmpty();
    _away.Remove(HOST);
    _lobbies.RemoveAbandoned(now.AddMinutes(4)).ShouldBeEmpty();
    _away.Add(HOST);
    _lobbies.RemoveAbandoned(now.AddMinutes(6)).ShouldBeEmpty("They were back in the meantime");
    _lobbies.RemoveAbandoned(now.AddMinutes(11)).ShouldBe([_table.Id]);
    _lobbies.Lobbies.ShouldBe([daily], "Who plays one turn a day doesn't have to stay");
  }

  [Fact]
  public void TestNobodyWaitsForeverForWhoHasForgottenATable() {
    var daily = NewTable(timer: 1);
    _lobbies.JoinLobby(daily.Id, new LobbyPlayerData { PlayerId = GUEST, Name = "Dario" }).ShouldBe(LobbyActionResult.Ok);
    var now = DateTimeOffset.UnixEpoch;
    _away.UnionWith([HOST, GUEST]);
    _lobbies.RemoveAbandoned(now).ShouldBeEmpty();
    // The server starts again in between, and still knows since when nobody has been there.
    var later = new LobbyManager { IsOnline = id => !_away.Contains(id) };
    later.Restore(_lobbies.LastId, [daily]);
    later.RemoveAbandoned(now.AddDays(29)).ShouldBeEmpty();
    _away.Remove(GUEST);
    later.RemoveAbandoned(now.AddDays(30)).ShouldBeEmpty("Dario has just looked in, and still wants to play");
    _away.Add(GUEST);
    later.RemoveAbandoned(now.AddDays(31)).ShouldBeEmpty();
    later.RemoveAbandoned(now.AddDays(61)).ShouldBe([daily.Id]);
    later.LobbiesCount.ShouldBe(0);
  }

  [Fact]
  public void TestTeamsAreARuleOfTheTable() {
    // Two people who bring the same team along to a table without teams would be the only ones who know about it.
    foreach (var id in (uint[])[GUEST, OTHER])
      _lobbies.JoinLobby(_table.Id, new LobbyPlayerData { PlayerId = id, Name = $"p{id}", TeamId = 1 }).ShouldBe(LobbyActionResult.Ok);
    _lobbies.AddBot(_table.Id, HOST, 2, 0, 1, _tribes, out _).ShouldBe(LobbyActionResult.Ok);
    _table.Players.ShouldAllBe(player => player.TeamId == 0);
    _lobbies.SetTeam(_table.Id, GUEST, 1).ShouldBe(LobbyActionResult.InvalidParameters, "Nobody has agreed on teams");
    _table.Teams.ShouldBe((byte)0);
    Change(rules => rules.Teams = 2).ShouldBe(LobbyActionResult.Ok);
    _lobbies.SetTeam(_table.Id, GUEST, 3).ShouldBe(LobbyActionResult.InvalidParameters, "There is no third one");
    _lobbies.SetTeam(_table.Id, GUEST, 1).ShouldBe(LobbyActionResult.Ok);
    _table[GUEST]!.TeamId.ShouldBe((byte)1);
  }

  [Fact]
  public void TestEveryTableHasANameOfItsOwn() {
    Sit(GUEST);
    Ready(GUEST);
    var name = _table.Name;
    name.ShouldNotBeEmpty();
    NewTable().Name.ShouldNotBe(name);
    _away.Add(HOST);
    _lobbies.Look(_table).Name.ShouldBe(name, "It doesn't matter who decides now");
    _away.Remove(HOST);

    _lobbies.RollName(_table.Id, GUEST).ShouldBe(LobbyActionResult.NotHost);
    _lobbies.RollName(99, HOST).ShouldBe(LobbyActionResult.LobbyNotFound);
    _table.Name.ShouldBe(name);
    _lobbies.RollName(_table.Id, HOST).ShouldBe(LobbyActionResult.Ok);
    _table.Name.ShouldNotBe(name);
    _table[GUEST]!.Ready.ShouldBeTrue("It's still the same match");
  }

  [Fact]
  public void TestNamesOfMatchesAreNotForTables() {
    HashSet<string> asked = [];
    // Somebody is already playing with the first ten.
    var lobbies = new LobbyManager { IsNameTaken = name => asked.Contains(name) || (asked.Count < 10 && asked.Add(name)) };
    lobbies.CreateLobby(4, 14, new LobbyPlayerData { PlayerId = HOST }, out var lobby).ShouldBe(LobbyActionResult.Ok);
    asked.Count.ShouldBe(10);
    asked.ShouldNotContain(lobby!.Name);
  }

  [Fact]
  public void TestOldTablesStillHaveTheirTeams() {
    var old = new LobbyData { Id = 7, MaxPlayers = 4, WorldSize = 14, Players = [new LobbyPlayerData { PlayerId = 1, TeamId = 3 }, new LobbyPlayerData { PlayerId = 2, TeamId = 1 }] };
    var lobbies = new LobbyManager();
    lobbies.Restore(7, [old]);
    old.Teams.ShouldBe((byte)3);
    old.Name.ShouldNotBeEmpty();
  }
}
