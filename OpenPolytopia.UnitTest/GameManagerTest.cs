namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Server;
using Shouldly;

public class GameManagerTest {
  private const int SEED = 1234;
  private const uint WORLD_SIZE = 11;
  private readonly GameManager _gameManager = new();

  private static LobbyData NewLobby(int players = 2, ulong id = 7, uint worldSize = WORLD_SIZE,
    uint gameMode = 0, uint mapType = 0) => new() {
      Id = id, MaxPlayers = (uint)players, WorldSize = worldSize, GameMode = gameMode, MapType = mapType,
      Players = [.. Enumerable.Range(0, players).Select(i => new LobbyPlayerData { PlayerId = (uint)(100 + i), Name = $"Player{i}", Tribe = 0 })]
    };

  /// <summary>Begins the match of a table. Everybody is there, and their connection has the same number as they do.</summary>
  private async Task<GameSession> CreateGameAsync(LobbyData lobby) {
    var match = await GameManager.LayAsync(lobby, Field.Data, SEED);
    _gameManager.Open(match, lobby.Players.ToDictionary(player => player.PlayerId, player => player.PlayerId), DateTimeOffset.UnixEpoch);
    return match;
  }

  [Fact]
  public async Task TestCreateGameRegistersSessionMapsPlayersAndSpawnsWarriors() {
    var lobby = NewLobby();
    var session = await CreateGameAsync(lobby);
    (_gameManager[lobby.Id], session.Id, session.Game.Grid.Size).ShouldBe((session, lobby.Id, WORLD_SIZE));
    var (one, two) = (lobby.Players[0].PlayerId, lobby.Players[1].PlayerId);
    (session.Connections[1], session.Connections[2], session.PlayerIdOf(one), session.PlayerIdOf(two)).ShouldBe((one, two, 1, 2));
    _gameManager.IsWatching(one).ShouldBeTrue();

    foreach (var player in session.Game.Players) {
      var pos = session.Game.Grid.IndexToGridPosition(session.Game.Cities.GetIndex(session.Game.CityIdsOf(player.Id).First()));
      var troop = session.Game.Troops[pos];
      (troop.IsValid(), troop.Type, troop.Player).ShouldBe((true, TroopType.Warrior, (uint)player.Id));
    }
  }

  [Theory]
  [InlineData(1)]
  [InlineData(17)]
  public Task TestCreateGameRejectsInvalidPlayerCount(int players) =>
    Should.ThrowAsync<ArgumentException>(() => CreateGameAsync(NewLobby(players)));

  [Theory]
  [InlineData(3u, 0u)]
  [InlineData(0u, 6u)]
  public Task TestCreateGameRejectsInvalidModeOrMapType(uint gameMode, uint mapType) =>
    Should.ThrowAsync<ArgumentException>(() => CreateGameAsync(NewLobby(gameMode: gameMode, mapType: mapType)));

  [Fact]
  public async Task TestWhoeverComesLateHearsWhatTheyHaveMissed() {
    var match = await GameManager.LayAsync(NewLobby(), Field.Data, SEED);
    _gameManager.Open(match, new Dictionary<uint, uint> { [100] = 5 }, DateTimeOffset.UnixEpoch);
    (match.Connections[1], match.Absent.ShouldHaveSingleItem()).ShouldBe((5u, 2));
    match.Miss(2, new Common.Network.Packets.MapPingPacket { GameId = match.Id });
    match.Join(2, 6).ShouldNotBeNull().Count.ShouldBe(1);
    match.Absent.ShouldBeEmpty();
    match.Join(2, 7).ShouldBeNull("They were there all the time, only at another computer");
    match.ConnectionIds.ShouldBe([5u, 7u]);
  }

  [Fact]
  public async Task TestCreateGameWiresGameModeAndMapType() {
    var perfection = await CreateGameAsync(NewLobby(id: 10, gameMode: (uint)GameMode.Perfection, mapType: (uint)MapType.Dryland));
    (perfection.Game.Settings.Mode, perfection.Game.Settings.MaxTurns, perfection.Game.Settings.MapType)
      .ShouldBe((GameMode.Perfection, GameSettings.DEFAULT_PERFECTION_TURNS, MapType.Dryland));

    var glory = await CreateGameAsync(NewLobby(id: 11, gameMode: (uint)GameMode.Glory, mapType: (uint)MapType.Archipelago));
    (glory.Game.Settings.Mode, glory.Game.Settings.MaxTurns, glory.Game.Settings.MapType)
      .ShouldBe((GameMode.Glory, 0u, MapType.Archipelago));

    static int CountLandTiles(Grid grid) {
      var land = 0;
      for (var i = 0u; i < grid.Size * grid.Size; i++)
        if (grid[i].Kind is not TileKind.Water and not TileKind.Ocean) land++;
      return land;
    }

    CountLandTiles(perfection.Game.Grid).ShouldBeGreaterThan(CountLandTiles(glory.Game.Grid));
  }

  [Fact]
  public async Task TestWhoeverHangsUpStillHasTheirMatches() {
    var (first, second) = (NewLobby(), NewLobby(id: 8));
    second.Players[1].PlayerId = 102;
    var sessions = new[] { await CreateGameAsync(first), await CreateGameAsync(second) };
    const uint clara = 100, dario = 101;
    _gameManager.FindByAccount(clara).Select(match => match.About.GameId).ShouldBe([first.Id, second.Id], ignoreOrder: true);

    _gameManager.Disconnect(clara);
    (_gameManager.IsWatching(clara), _gameManager.IsWatching(dario), sessions[0].PlayerIdOf(clara)).ShouldBe((false, true, 0));
    _gameManager.FindByAccount(clara).Count().ShouldBe(2, "They can come back whenever they want");
    sessions[0].ConnectionIds.ShouldBe([dario]);

    _gameManager.RemoveGame(first.Id);
    _gameManager.Commit(second.Id, null);
    (_gameManager[first.Id], _gameManager.Knows(second.Id)).ShouldBe((null, false));
    _gameManager.IsWatching(dario).ShouldBeFalse();
    _gameManager.CountOf(clara).ShouldBe(0, "Nothing is left of a match that is over, or one day the server would be full of them");
  }
}
