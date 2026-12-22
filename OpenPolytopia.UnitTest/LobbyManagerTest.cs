namespace OpenPolytopia;

using Common;
using Common.Network.Packets;
using Server;
using Shouldly;

public class LobbyManagerTest {
  private const uint WORLD_SIZE = 16;
  private readonly LobbyManager _lobbies = new();

  private static LobbyPlayerData Player(uint id, string name = "Tester", uint tribe = 0) =>
    new() { PlayerId = id, Name = name, Tribe = tribe };

  private LobbyData NewLobby(uint maxPlayers, LobbyPlayerData creator, uint worldSize = WORLD_SIZE) {
    _lobbies.CreateLobby(maxPlayers, worldSize, creator, out var lobby).ShouldBe(LobbyActionResult.Ok);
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
    _lobbies.CreateLobby(99, WORLD_SIZE, Player(1), out _).ShouldBe(LobbyActionResult.InvalidParameters);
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
    _lobbies.CreateLobby(maxPlayers, worldSize, Player(1), out var lobby).ShouldBe(LobbyActionResult.InvalidParameters);
    (lobby == null, _lobbies.LobbiesCount).ShouldBe((true, 0));
  }

  [Fact]
  public void TestCreateLobbyGameModeAndMapType() {
    for (var mode = 0u; mode <= 2u; mode++) {
      for (var mapType = 0u; mapType <= 3u; mapType++) {
        _lobbies.CreateLobby(2, WORLD_SIZE, Player(1), out var lobby, 1, mode, mapType).ShouldBe(LobbyActionResult.Ok);
        lobby.ShouldNotBeNull();
        (lobby.GameMode, lobby.MapType).ShouldBe((mode, mapType));
      }
    }
    var countBefore = _lobbies.LobbiesCount;
    _lobbies.CreateLobby(2, WORLD_SIZE, Player(1), out var badMode, 1, 3, 0).ShouldBe(LobbyActionResult.InvalidParameters);
    _lobbies.CreateLobby(2, WORLD_SIZE, Player(1), out var badMap, 1, 0, 4).ShouldBe(LobbyActionResult.InvalidParameters);
    (badMode, badMap, _lobbies.LobbiesCount).ShouldBe((null, null, countBefore));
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
  public void TestMembershipQueriesRenameRemovalAndTakeStarting() {
    var shared = NewLobby(4, Player(1, "Old"));
    var second = NewLobby(4, Player(2));
    _lobbies.JoinLobby(second.Id, Player(1, "Old"));
    (_lobbies.IsPlayerInAnyLobby(1), _lobbies.IsPlayerInAnyLobby(2), _lobbies.IsPlayerInAnyLobby(3)).ShouldBe((true, true, false));

    List<LobbyData> updated = [];
    _lobbies.RenamePlayerInLobbies(1, "New", updated);
    (updated.Count, shared[1]!.Name, second[1]!.Name, second[2]!.Name).ShouldBe((2, "New", "New", "Tester"));
    updated.Clear();
    _lobbies.RenamePlayerInLobbies(99, "Nobody", updated);
    updated.ShouldBeEmpty();

    var owned = NewLobby(4, Player(3));
    var untouched = NewLobby(4, Player(4));
    List<ulong> deleted = [];
    _lobbies.RemovePlayerFromAllLobbies(1, updated, deleted);
    _lobbies.RemovePlayerFromAllLobbies(3, updated, deleted);
    (_lobbies.IsPlayerInAnyLobby(1), second.PlayersCount, _lobbies[owned.Id] == null, _lobbies[untouched.Id]).ShouldBe((false, 1u, true, untouched));
    updated.ShouldBe([second]);
    deleted.ShouldBe([shared.Id, owned.Id]);

    _lobbies.RemoveLobby(untouched.Id);
    _lobbies.RemoveLobby(untouched.Id);
    (_lobbies[untouched.Id] == null, _lobbies.LobbiesCount).ShouldBe((true, 1));

    var starting = ReadyLobby(2);
    _lobbies.SetReady(starting.Id, 2, true);
    starting.Starting.ShouldBeTrue();
    updated.Clear();
    deleted.Clear();
    _lobbies.RemovePlayerFromAllLobbies(2, updated, deleted);
    starting.Starting.ShouldBeFalse();
    updated.ShouldContain(starting);
    deleted.ShouldContain(second.Id);

    _lobbies.TakeStartingLobbies().ShouldBeEmpty();
    var ready = ReadyLobby(2);
    _lobbies.SetReady(ready.Id, 2, true);
    _lobbies.TakeStartingLobbies().ShouldBe([ready]);
    (ready.Started, _lobbies[ready.Id] == null, _lobbies.LobbiesCount).ShouldBe((true, true, 1));
    _lobbies[starting.Id].ShouldNotBeNull();
    _lobbies.TakeStartingLobbies().ShouldBeEmpty();
  }

  [Fact]
  public void TestTheNextPersonBecomesHostNotTheBot() {
    static LobbyPlayerData Guest(uint id) => new() { PlayerId = id, Name = $"p{id}", Tribe = 0 };
    _lobbies.CreateLobby(4, 11, Guest(1), out var lobby, tribeDraftMode: 2).ShouldBe(LobbyActionResult.Ok);
    _lobbies.AddBot(lobby!.Id, 1, 2, uint.MaxValue, 0, [0u, 1u], out _).ShouldBe(LobbyActionResult.Ok);
    _lobbies.JoinLobby(lobby.Id, Guest(2)).ShouldBe(LobbyActionResult.Ok);

    _lobbies.LeaveLobby(lobby.Id, 1).ShouldBe(LobbyActionResult.Ok);
    lobby.Players.Select(p => p.IsBot).ShouldBe([false, true]);
    _lobbies.SetTribe(lobby.Id, 2, 1).ShouldBe(LobbyActionResult.Ok);
    lobby.Players.ShouldAllBe(p => p.Tribe == 1);
  }
}
