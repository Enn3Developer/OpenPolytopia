namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

public class LobbyManagerTest {
  private const uint WORLD_SIZE = 16;
  private readonly LobbyManager _lobbies = new();

  private static LobbyPlayerData Player(uint id, string name = "Tester", uint tribe = 0) =>
    new() { PlayerId = id, Name = name, Tribe = tribe };

  private LobbyData NewLobby(uint maxPlayers, LobbyPlayerData creator, uint worldSize = WORLD_SIZE) {
    _lobbies.Create(UsualRules.For(maxPlayers, worldSize), creator, out var lobby).ShouldBe(LobbyActionResult.Ok);
    return lobby.ShouldNotBeNull();
  }

  private LobbyData ReadyLobby(uint maxPlayers) {
    var lobby = NewLobby(maxPlayers, Player(1));
    for (var id = 2u; id <= maxPlayers; id++) _lobbies.JoinLobby(lobby.Id, Player(id)).ShouldBe(LobbyActionResult.Ok);
    for (var id = 1u; id < maxPlayers; id++) _lobbies.SetReady(lobby.Id, id, true).ShouldBe(LobbyActionResult.Ok);
    return lobby;
  }

  [Fact]
  public void TestCreateLobbyIdsAndUnknownLobby() {
    _lobbies.Create(UsualRules.For(99, WORLD_SIZE), Player(1), out _).ShouldBe(LobbyActionResult.InvalidParameters);
    var first = NewLobby(4, Player(1, "Creator"));
    (first.Id, first.MaxPlayers, first.WorldSize, first.PlayersCount, first.Players[0].Name, first.Starting, first.Started)
      .ShouldBe((1u, 4u, WORLD_SIZE, 1u, "Creator", false, false));
    (_lobbies[first.Id], NewLobby(2, Player(2)).Id, _lobbies.LobbiesCount).ShouldBe((first, 2u, 2));
    _lobbies[42].ShouldBeNull();
    (_lobbies.JoinLobby(42, Player(1)), _lobbies.LeaveLobby(42, 1), _lobbies.SetReady(42, 1, true))
      .ShouldBe((LobbyActionResult.LobbyNotFound, LobbyActionResult.LobbyNotFound, LobbyActionResult.LobbyNotFound));
  }

  [Theory]
  [InlineData(1u, 16u)]
  [InlineData(17u, 16u)]
  [InlineData(10u, 13u)]
  [InlineData(2u, 10u)]
  [InlineData(2u, 31u)]
  public void TestCreateInvalidLobby(uint maxPlayers, uint worldSize) {
    _lobbies.Create(UsualRules.For(maxPlayers, worldSize), Player(1), out var lobby).ShouldBe(LobbyActionResult.InvalidParameters);
    (lobby == null, _lobbies.LobbiesCount).ShouldBe((true, 0));
  }

  [Fact]
  public void TestATableRemembersWhatPeopleHaveAgreedOn() {
    var id = 0u;
    foreach (var mode in Enum.GetValues<GameMode>()) {
      foreach (var map in Enum.GetValues<MapType>()) {
        var rules = UsualRules.For(2, WORLD_SIZE) with { Mode = mode, Map = map, MapSeed = 7, Teams = 2, House = HouseRules.Fireworks };
        _lobbies.Create(rules, Player(++id), out var lobby).ShouldBe(LobbyActionResult.Ok);
        lobby.ShouldNotBeNull().Rules.ShouldBe(rules);
        (lobby.GameMode, lobby.MapType).ShouldBe(((uint)mode, (uint)map), "The numbers are what goes over the wire");
      }
    }
  }

  [Fact]
  public void TestNobodyCanInventRules() {
    var usual = UsualRules.For(2, WORLD_SIZE);
    TableRules[] nonsense = [
      usual with { Mode = (GameMode)3 }, usual with { Map = (MapType)6 }, usual with { Draft = (TribeDraft)3 },
      usual with { Timer = (TurnTimerMode)3 }, usual with { Teams = 1 }, usual with { Teams = 5 }, usual with { Timer = TurnTimerMode.None }
    ];
    foreach (var rules in nonsense) _lobbies.Create(rules, Player(1), out _).ShouldBe(LobbyActionResult.InvalidParameters, $"{rules}");
    _lobbies.LobbiesCount.ShouldBe(0);
    var atHome = new LobbyManager { IsAtHome = () => true };
    atHome.Create(usual with { Timer = TurnTimerMode.None }, Player(1), out _)
      .ShouldBe(LobbyActionResult.Ok, "Nobody can go away from there");
  }

  [Fact]
  public void TestNobodyKeepsAllTheTablesForThemselves() {
    var usual = UsualRules.For(2, WORLD_SIZE);
    for (var i = 0; i < 10; i++) NewLobby(2, Player(1));
    _lobbies.Create(usual, Player(1), out _).ShouldBe(LobbyActionResult.TooManyLobbies);
    for (var id = 2u; _lobbies.LobbiesCount < 1000; id++) NewLobby(2, Player(id));
    _lobbies.Create(usual, Player(99), out _).ShouldBe(LobbyActionResult.TooManyLobbies, "There is no room for one more");
    _lobbies.LeaveLobby(1, 1).ShouldBe(LobbyActionResult.Ok);
    _lobbies.Create(usual, Player(99), out _).ShouldBe(LobbyActionResult.Ok);
  }

  [Fact]
  public void TestNobodyCollectsMatches() {
    var matches = 49;
    var lobbies = new LobbyManager { MatchesOf = id => id == 1 ? matches : 0 };
    lobbies.Create(UsualRules.For(2, WORLD_SIZE), Player(1), out var table).ShouldBe(LobbyActionResult.Ok);
    matches++;
    lobbies.Create(UsualRules.For(2, WORLD_SIZE), Player(1), out _).ShouldBe(LobbyActionResult.TooManyLobbies);
    lobbies.Create(UsualRules.For(2, WORLD_SIZE), Player(2), out var other).ShouldBe(LobbyActionResult.Ok);
    lobbies.JoinLobby(other!.Id, Player(1)).ShouldBe(LobbyActionResult.TooManyLobbies);
    lobbies.JoinLobby(table!.Id, Player(2)).ShouldBe(LobbyActionResult.Ok);
  }

  /// <summary>
  /// Who plays one turn a day may leave a table alone for weeks. When there are more of those than there is room for, the others must still be
  /// able to set a table.
  /// </summary>
  [Fact]
  public void TestTheLoneliestTableMakesRoom() {
    var away = new HashSet<uint>();
    var cleared = new List<uint>();
    var lobbies = new LobbyManager { IsOnline = id => !away.Contains(id), OnCleared = table => cleared.Add(table.Host!.PlayerId) };
    var daily = UsualRules.For(2, WORLD_SIZE) with { Timer = TurnTimerMode.Daily };
    for (var id = 1u; id <= 1000; id++) lobbies.Create(daily, Player(id), out _).ShouldBe(LobbyActionResult.Ok);
    lobbies.Create(daily, Player(2000), out _).ShouldBe(LobbyActionResult.TooManyLobbies, "Somebody is waiting at every single one");

    var now = DateTimeOffset.UnixEpoch;
    foreach (var id in (uint[])[700, 300, 500]) {
      away.Add(id);
      lobbies.RemoveAbandoned(now = now.AddHours(1)).ShouldBeEmpty();
    }
    lobbies.Create(daily with { WorldSize = 3 }, Player(2000), out _).ShouldBe(LobbyActionResult.InvalidParameters);
    cleared.ShouldBeEmpty("Nobody has to go because of a table that nobody can set");
    lobbies.Create(daily, Player(2000), out _).ShouldBe(LobbyActionResult.Ok);
    cleared.ShouldBe([700u], "They have been away for the longest time");
    lobbies.LobbiesCount.ShouldBe(1000);

    var shown = lobbies.FindFor(300, most: 100).ToList();
    shown.Count.ShouldBe(100);
    shown[0].Host!.PlayerId.ShouldBe(300u, "Their own table comes first, whoever is there");
    shown[1].Host!.PlayerId.ShouldBe(2000u, "Then the newest");
    shown.ShouldNotContain(table => table.Host!.PlayerId == 500, "Nobody is waiting there");
  }

  [Fact]
  public void TestJoinLeaveReadyStartingAndLocking() {
    var lobby = NewLobby(2, Player(1));
    (_lobbies.JoinLobby(lobby.Id, Player(1)), _lobbies.LeaveLobby(lobby.Id, 2), lobby.PlayersCount)
      .ShouldBe((LobbyActionResult.AlreadyJoinedLobby, LobbyActionResult.NotInLobby, 1u));
    _lobbies.JoinLobby(lobby.Id, Player(2, "Joiner")).ShouldBe(LobbyActionResult.Ok);
    (lobby.PlayersCount, lobby[2]!.Name, _lobbies.JoinLobby(lobby.Id, Player(3)), lobby.PlayersCount)
      .ShouldBe((2u, "Joiner", LobbyActionResult.LobbyFull, 2u));
    _lobbies.LeaveLobby(lobby.Id, 2).ShouldBe(LobbyActionResult.Ok);
    (lobby.PlayersCount, lobby[2] == null).ShouldBe((1u, true));
    _lobbies[lobby.Id].ShouldNotBeNull();

    var other = NewLobby(4, Player(2));
    _lobbies.LeaveLobby(lobby.Id, 1).ShouldBe(LobbyActionResult.Ok);
    (_lobbies[lobby.Id] == null, _lobbies[other.Id], _lobbies.LobbiesCount).ShouldBe((true, other, 1));
    _lobbies.LeaveLobby(other.Id, 2).ShouldBe(LobbyActionResult.Ok);
    _lobbies.LobbiesCount.ShouldBe(0);

    var partial = NewLobby(3, Player(1));
    (_lobbies.SetReady(partial.Id, 2, true), partial.ReadyCount).ShouldBe((LobbyActionResult.NotInLobby, 0u));
    (_lobbies.SetReady(partial.Id, 1, true), partial[1]!.Ready, partial.ReadyCount).ShouldBe((LobbyActionResult.Ok, true, 1u));
    (_lobbies.SetReady(partial.Id, 1, false), partial[1]!.Ready, partial.ReadyCount).ShouldBe((LobbyActionResult.Ok, false, 0u));
    _lobbies.JoinLobby(partial.Id, Player(2));
    _lobbies.SetReady(partial.Id, 1, true);
    _lobbies.SetReady(partial.Id, 2, true);
    (partial.ReadyCount, partial.Starting).ShouldBe((partial.PlayersCount, false));

    var joinReady = NewLobby(2, Player(1));
    _lobbies.SetReady(joinReady.Id, 1, true);
    var joiner = Player(2);
    joiner.Ready = true;
    _lobbies.JoinLobby(joinReady.Id, joiner).ShouldBe(LobbyActionResult.Ok);
    (joinReady.PlayersCount, joinReady.ReadyCount, joinReady.Starting).ShouldBe((joinReady.MaxPlayers, joinReady.PlayersCount, false));

    var full = ReadyLobby(3);
    full.Starting.ShouldBeFalse();
    (_lobbies.SetReady(full.Id, 3, true), full.Starting).ShouldBe((LobbyActionResult.Ok, true));
    (_lobbies.JoinLobby(full.Id, Player(4)), _lobbies.LeaveLobby(full.Id, 1), _lobbies.SetReady(full.Id, 1, false), full.PlayersCount)
      .ShouldBe((LobbyActionResult.LobbyAlreadyStarted, LobbyActionResult.LobbyAlreadyStarted, LobbyActionResult.LobbyAlreadyStarted, 3u));
  }

  [Fact]
  public void TestANewNameGetsToEveryTable() {
    var shared = NewLobby(4, Player(1, "Old"));
    var second = NewLobby(4, Player(2));
    _lobbies.JoinLobby(second.Id, Player(1, "Old"));
    _lobbies.Rename(1, "New").ShouldBe([shared, second]);
    (shared[1]!.Name, second[1]!.Name, second[2]!.Name).ShouldBe(("New", "New", "Tester"));
    _lobbies.Rename(99, "Nobody").ShouldBeEmpty();
  }

  [Fact]
  public void TestATableGoesAwayWhenItsMatchBegins() {
    var other = NewLobby(4, Player(3));
    var ready = ReadyLobby(2);
    ready.Starting.ShouldBeFalse();
    _lobbies.SetReady(ready.Id, 2, true);
    (ready.Starting, other.Starting).ShouldBe((true, false));
    _lobbies.Begin(ready.Id).ShouldBe(ready);
    (ready.Started, _lobbies[ready.Id] == null).ShouldBe((true, true));
    _lobbies.Lobbies.ShouldBe([other]);
  }

  [Fact]
  public void TestTheNextPersonBecomesHostNotTheBot() {
    static LobbyPlayerData Guest(uint id) => new() { PlayerId = id, Name = $"p{id}", Tribe = 0 };
    _lobbies.Create(UsualRules.For(4, 11) with { Draft = TribeDraft.Mirror }, Guest(1), out var lobby).ShouldBe(LobbyActionResult.Ok);
    _lobbies.AddBot(new AddBotPacket { LobbyId = lobby!.Id, Difficulty = 2 }, 1, out _).ShouldBe(LobbyActionResult.Ok);
    _lobbies.JoinLobby(lobby.Id, Guest(2)).ShouldBe(LobbyActionResult.Ok);

    _lobbies.LeaveLobby(lobby.Id, 1).ShouldBe(LobbyActionResult.Ok);
    lobby.Players.Select(p => p.IsBot).ShouldBe([false, true]);
    _lobbies.SetTribe(lobby.Id, 2, 1).ShouldBe(LobbyActionResult.Ok);
    lobby.Players.ShouldAllBe(p => p.Tribe == 1);
  }
}
