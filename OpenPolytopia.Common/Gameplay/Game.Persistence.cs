namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Snapshot capture and restore for persisting a <see cref="Game"/>.</summary>
public partial class Game {
  private Game(Grid grid, CityManager cityManager, TroopManager troopManager, BuildingManager buildingManager,
    GameSettings settings, List<PlayerState> players) {
    Grid = grid;
    Cities = cityManager;
    Troops = troopManager;
    Buildings = buildingManager;
    Settings = settings;
    Players = players;
    _playersById = players.ToDictionary(p => p.Id);
    _turnIndexById = players.Select((p, i) => (p.Id, i)).ToDictionary(e => e.Id, e => e.i);
  }

  public GameSnapshot ToSnapshot() {
    var cells = Grid.Size * Grid.Size;
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    for (var index = 0u; index < cells; index++) {
      tiles[index] = Grid[index].Raw;
      troops[index] = Troops[index].Raw;
    }

    return new GameSnapshot {
      Version = GameSnapshot.CURRENT_VERSION,
      GridSize = Grid.Size,
      Tiles = tiles,
      Troops = troops,
      CityIndexes = [.. Cities.Cities],
      Players = [.. Players.Select(p => new PlayerSnapshot {
        Id = p.Id,
        Tribe = p.Tribe,
        Stars = p.Stars,
        Score = p.Score.ScoreValue,
        Alive = p.Alive,
        ResearchedTechs = [.. p.TechTree.ResearchedIds()],
      })],
      MaxTurns = Settings.MaxTurns,
      Turn = Turn,
      CurrentPlayer = CurrentPlayer,
      Started = Started,
      Over = Over,
      Winner = Winner,
    };
  }

  public static Game Restore(GameSnapshot snapshot, TroopManager troopManager, TribeManager tribeManager,
    BuildingManager buildingManager, TechTreeDefinition techTreeDefinition) {
    ArgumentNullException.ThrowIfNull(snapshot);
    ArgumentNullException.ThrowIfNull(troopManager);
    ArgumentNullException.ThrowIfNull(tribeManager);
    ArgumentNullException.ThrowIfNull(buildingManager);
    ArgumentNullException.ThrowIfNull(techTreeDefinition);
    ArgumentNullException.ThrowIfNull(snapshot.Tiles);
    ArgumentNullException.ThrowIfNull(snapshot.Troops);
    ArgumentNullException.ThrowIfNull(snapshot.CityIndexes);
    ArgumentNullException.ThrowIfNull(snapshot.Players);

    if (snapshot.Version != GameSnapshot.CURRENT_VERSION)
      throw new ArgumentException(
        $"snapshot version {snapshot.Version} can't be restored; this build writes version {GameSnapshot.CURRENT_VERSION}",
        nameof(snapshot));
    if (snapshot.GridSize == 0)
      throw new ArgumentException("a snapshot of a game has a grid", nameof(snapshot));

    var cells = snapshot.GridSize * snapshot.GridSize;
    if (snapshot.Tiles.Length != cells)
      throw new ArgumentException(
        $"a {snapshot.GridSize}x{snapshot.GridSize} grid has {cells} tiles, the snapshot has {snapshot.Tiles.Length}",
        nameof(snapshot));
    if (snapshot.Troops.Length != cells)
      throw new ArgumentException(
        $"a {snapshot.GridSize}x{snapshot.GridSize} grid has {cells} cells, the snapshot has {snapshot.Troops.Length} troop slots",
        nameof(snapshot));
    if (troopManager.Size != snapshot.GridSize)
      throw new ArgumentException(
        $"the troop manager is sized {troopManager.Size}, the snapshot needs {snapshot.GridSize}", nameof(troopManager));
    if (snapshot.Players.Count is < 2 or > 16)
      throw new ArgumentException($"a game needs 2 to 16 players, the snapshot has {snapshot.Players.Count}",
        nameof(snapshot));

    var grid = new Grid(snapshot.GridSize);
    var cityManager = new CityManager(grid);
    foreach (var index in snapshot.CityIndexes) {
      if (index >= cells)
        throw new ArgumentException($"city index {index} is outside a {snapshot.GridSize}x{snapshot.GridSize} grid",
          nameof(snapshot));
      cityManager.RegisterCity(index);
    }

    for (var index = 0u; index < cells; index++) {
      grid[index] = new Tile { Raw = snapshot.Tiles[index] };
      troopManager.SetRaw(index, snapshot.Troops[index]);
    }

    var players = new List<PlayerState>(snapshot.Players.Count);
    var seenIds = new HashSet<int>(snapshot.Players.Count);
    foreach (var ps in snapshot.Players) {
      ArgumentNullException.ThrowIfNull(ps, nameof(snapshot));
      ArgumentNullException.ThrowIfNull(ps.ResearchedTechs, nameof(snapshot));
      if (ps.Id is < 1 or > 16)
        throw new ArgumentException($"player id {ps.Id} is out of range; ids must be between 1 and 16", nameof(snapshot));
      if (!seenIds.Add(ps.Id))
        throw new ArgumentException($"player id {ps.Id} is used by more than one player", nameof(snapshot));
      var tribe = tribeManager[ps.Tribe] ??
        throw new ArgumentException($"tribe {ps.Tribe} of player {ps.Id} isn't registered", nameof(snapshot));
      players.Add(RestorePlayer(ps, tribe, techTreeDefinition));
    }

    var game = new Game(grid, cityManager, troopManager, buildingManager,
      new GameSettings { MaxTurns = snapshot.MaxTurns }, players) {
      Turn = snapshot.Turn,
      CurrentPlayer = snapshot.CurrentPlayer,
      Started = snapshot.Started,
      Over = snapshot.Over,
      Winner = snapshot.Winner,
    };

    if (game is { Started: true, Over: false } && !game._turnIndexById.ContainsKey(game.CurrentPlayer))
      throw new ArgumentException($"player {snapshot.CurrentPlayer} holds the turn but isn't in the game",
        nameof(snapshot));

    return game;
  }

  private static PlayerState RestorePlayer(PlayerSnapshot snapshot, Tribe tribe,
    TechTreeDefinition techTreeDefinition) {
    var definition = tribe.TechOverrides is { Count: > 0 } overrides
      ? techTreeDefinition.Override(overrides)
      : techTreeDefinition;
    var techTree = new TechTree(definition);
    foreach (var techId in snapshot.ResearchedTechs) {
      if (!techTree.Research(techId))
        throw new ArgumentException($"node {techId} of player {snapshot.Id} isn't in the tech tree", nameof(snapshot));
    }

    var player = new PlayerState(snapshot.Id, snapshot.Tribe, snapshot.Stars, techTree) { Alive = snapshot.Alive };
    player.Score.Restore(snapshot.Score);
    return player;
  }
}
