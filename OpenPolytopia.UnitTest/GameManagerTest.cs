namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Server;
using Shouldly;

public class GameManagerTest {
  private const int SEED = 1234;
  private const uint WORLD_SIZE = 11;
  private static readonly GameData _data = GameData.LoadEmbedded();
  private readonly GameManager _gameManager = new();

  private static LobbyData NewLobby(int players = 2, ulong id = 7, uint worldSize = WORLD_SIZE,
    uint gameMode = 0, uint mapType = 0) => new() {
    Id = id, MaxPlayers = (uint)players, WorldSize = worldSize, GameMode = gameMode, MapType = mapType,
    Players = [.. Enumerable.Range(0, players).Select(i => new LobbyPlayerData { PlayerId = (uint)(100 + i), Name = $"Player{i}", Tribe = 0 })]
  };

  private Task<GameSession> CreateGameAsync(LobbyData? lobby = null) =>
    _gameManager.CreateGameAsync(lobby ?? NewLobby(), _data, SEED);

  [Fact]
  public async Task TestCreateGameRegistersSessionMapsPlayersAndSpawnsWarriors() {
    var lobby = NewLobby();
    var session = await CreateGameAsync(lobby);
    (_gameManager[lobby.Id], session.Id, session.Game.Grid.Size).ShouldBe((session, lobby.Id, WORLD_SIZE));
    (session.Connections[1], session.Connections[2], session.PlayerIdOf(lobby.Players[0].PlayerId),
      session.PlayerIdOf(lobby.Players[1].PlayerId), _gameManager.FindByConnection(lobby.Players[0].PlayerId))
      .ShouldBe((lobby.Players[0].PlayerId, lobby.Players[1].PlayerId, 1, 2, session));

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
  public async Task TestMultipleGamesRemovePlayerAndRemoveGame() {
    _gameManager.RemovePlayer(999, out _).ShouldBeNull();

    var firstLobby = NewLobby();
    var firstSession = await CreateGameAsync(firstLobby);
    var secondLobby = NewLobby(id: 8);
    secondLobby.Players[1].PlayerId = 102;
    var secondSession = await CreateGameAsync(secondLobby);

    (_gameManager[firstLobby.Id], _gameManager[secondLobby.Id],
      _gameManager.FindByAccount(firstLobby.Players[0].PlayerId).Count(),
      _gameManager.FindByConnection(firstLobby.Players[0].PlayerId))
      .ShouldBe((firstSession, secondSession, 2, firstSession));

    _gameManager.RemovePlayer(firstLobby.Players[0].PlayerId, out var playerId).ShouldBe(firstSession);
    (playerId, _gameManager.FindByConnection(firstLobby.Players[0].PlayerId), firstSession.PlayerIdOf(firstLobby.Players[0].PlayerId))
      .ShouldBe((1, secondSession, 0));
    firstSession.ConnectionIds.ShouldBe([firstLobby.Players[1].PlayerId]);

    _gameManager.RemoveGame(secondLobby.Id);
    _gameManager.RemoveGame(firstLobby.Id);
    _gameManager[firstLobby.Id].ShouldBeNull();
    foreach (var player in firstLobby.Players) _gameManager.FindByConnection(player.PlayerId).ShouldBeNull();
  }
}
