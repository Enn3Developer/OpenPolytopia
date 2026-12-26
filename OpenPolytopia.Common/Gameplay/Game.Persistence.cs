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
    foreach (var player in players) player.TechTree.IsCheap = settings.House.Has(HouseRules.CheapLessons);
    Players = players;
    _playersById = players.ToDictionary(p => p.Id);
    _turnIndexById = players.Select((p, i) => (p.Id, i)).ToDictionary(e => e.Id, e => e.i);
    _troopNotes = new TroopNote[grid.Size * grid.Size];
    _tileOverlays = new byte[grid.Size * grid.Size];
    _troopStatuses = new byte[grid.Size * grid.Size];
    _builtTurns = new uint[grid.Size * grid.Size];
    _movement = new TroopMovement(troopManager, grid);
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
        TeamId = p.TeamId,
        BotDifficulty = p.BotDifficulty,
        Stars = p.Stars,
        Score = p.Score,
        Alive = p.Alive,
        ResearchedTechs = [.. p.TechTree.ResearchedIds()],
        ExploredTiles = [.. p.ExploredTiles.OrderBy(i => i)],
        MetPlayers = [.. p.MetPlayers.OrderBy(id => id)],
        Capital = _capitalIdByPlayer.GetValueOrDefault(p.Id),
        Kills = p.Kills,
        PeacefulTurns = p.PeacefulTurns,
        Converts = p.Converts,
        Veterans = p.Veterans,
        LastAttackTurn = p.LastAttackTurn,
        Lighthouses = p.Lighthouses,
        MonumentsReady = p.MonumentsReady,
        MonumentsBuilt = p.MonumentsBuilt,
      })],
      MaxTurns = Settings.MaxTurns,
      Mode = Settings.Mode,
      MapType = Settings.MapType,
      GloryScoreTarget = Settings.GloryScoreTarget,
      MapSeed = Settings.MapSeed,
      TribeDraftMode = Settings.TribeDraftMode,
      FogEnabled = Settings.FogEnabled,
      AllowSpectators = Settings.AllowSpectators,
      SpectatorDelay = Settings.SpectatorDelay,
      House = Settings.House,
      Turn = Turn,
      CurrentPlayer = CurrentPlayer,
      Started = Started,
      Over = Over,
      Winner = Winner,
      TroopNotes = Sparse(_troopNotes.Select(note => note.Raw)),
      BuiltTurns = Sparse(_builtTurns),
      PendingRewards = _pendingRewardQueues.Count > 0
        ? _pendingRewardQueues.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray())
        : null,
      DiplomacyPairs = CaptureDiplomacyPairs(),
      Embassies = _embassies.Count > 0
        ? [.. _embassies.OrderBy(e => e.From).ThenBy(e => e.To).Select(e => new EmbassySnapshot(e.From, e.To))]
        : null,
      AttackLocks = CaptureAttackLocks(),
      TileOverlays = [.. _tileOverlays],
      TroopStatuses = [.. _troopStatuses],
      CentipedeChains = _centipedeChains.Count > 0
        ? _centipedeChains.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray())
        : null,
    };
  }

  /// <summary>Keeps only the tiles that have something to say.</summary>
  private static Dictionary<uint, uint>? Sparse(IEnumerable<uint> values) {
    var result = values.Select((value, index) => (Index: (uint)index, Value: value))
      .Where(e => e.Value != 0)
      .ToDictionary(e => e.Index, e => e.Value);
    return result.Count > 0 ? result : null;
  }

  private List<DiplomacyPairSnapshot>? CaptureDiplomacyPairs() {
    var keys = new HashSet<(int A, int B)>(_diplomacyStates.Keys);
    keys.UnionWith(_peaceOffers.Keys);
    keys.UnionWith(_warBrokenTurns.Keys);
    if (keys.Count == 0) return null;

    var result = new List<DiplomacyPairSnapshot>(keys.Count);
    foreach (var key in keys.OrderBy(k => k.A).ThenBy(k => k.B)) {
      var state = _diplomacyStates.GetValueOrDefault(key, DiplomacyState.Neutral);
      var (offererId, offeredTurn) = _peaceOffers.GetValueOrDefault(key, (0, 0u));
      var brokenTurn = _warBrokenTurns.GetValueOrDefault(key, 0u);
      result.Add(new DiplomacyPairSnapshot(key.A, key.B, state, offererId, offeredTurn, brokenTurn));
    }
    return result;
  }

  private Dictionary<int, int[]>? CaptureAttackLocks() {
    Dictionary<int, int[]>? result = null;
    foreach (var (attackerId, targets) in _attackLocks) {
      if (targets.Count == 0) continue;
      result ??= [];
      result[attackerId] = [.. targets.OrderBy(id => id)];
    }
    return result;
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

    if (snapshot.Version is < GameSnapshot.OLDEST_VERSION or > GameSnapshot.CURRENT_VERSION)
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
      players.Add(RestorePlayer(ps, tribe, techTreeDefinition, snapshot.Version));
    }

    var game = new Game(grid, cityManager, troopManager, buildingManager,
      new GameSettings {
        MaxTurns = snapshot.MaxTurns,
        Mode = snapshot.Mode,
        MapType = snapshot.MapType,
        GloryScoreTarget = snapshot.GloryScoreTarget > 0
          ? snapshot.GloryScoreTarget
          : GameSettings.DEFAULT_GLORY_SCORE_TARGET,
        MapSeed = snapshot.MapSeed,
        TribeDraftMode = snapshot.TribeDraftMode,
        FogEnabled = snapshot.FogEnabled ?? true,
        AllowSpectators = snapshot.AllowSpectators ?? true,
        SpectatorDelay = snapshot.SpectatorDelay,
        House = snapshot.House,
      }, players) {
      Turn = snapshot.Turn,
      CurrentPlayer = snapshot.CurrentPlayer,
      Started = snapshot.Started,
      Over = snapshot.Over,
      Winner = snapshot.Winner,
    };

    if (game is { Started: true, Over: false } && !game._turnIndexById.ContainsKey(game.CurrentPlayer))
      throw new ArgumentException($"player {snapshot.CurrentPlayer} holds the turn but isn't in the game",
        nameof(snapshot));

    if (snapshot.CarriedTypes is { Length: > 0 } carried) {
      if (carried.Length != cells)
        throw new ArgumentException(
          $"a {snapshot.GridSize}x{snapshot.GridSize} grid has {cells} cells, the snapshot has {carried.Length} carried type slots",
          nameof(snapshot));
      for (var i = 0; i < carried.Length; i++) {
        if (carried[i] != 0) game._troopNotes[i].Carried = (TroopType)(carried[i] - 1);
      }
    }
    if (snapshot.TroopNotes != null) {
      foreach (var (index, note) in snapshot.TroopNotes) {
        if (index < cells) game._troopNotes[index] = new TroopNote { Raw = note };
      }
    }
    if (snapshot.BuiltTurns != null) {
      foreach (var (index, turn) in snapshot.BuiltTurns) {
        if (index < cells) game._builtTurns[index] = turn;
      }
    }
    else if (snapshot.Version < 2) {
      // Older matches didn't write it down: what already stands starts aging now.
      for (var index = 0u; index < cells; index++) {
        if (grid[index].Kind != TileKind.Village && grid[index].Building != 0)
          game._builtTurns[index] = Math.Max(1, snapshot.Turn);
      }
    }

    if (snapshot.PendingRewards is { Count: > 0 } pending) {
      foreach (var (cityId, levels) in pending) {
        if (cityId < 1 || cityId > game.Cities.Cities.Count || levels is not { Length: > 0 }) continue;
        Queue<int>? queue = null;
        foreach (var level in levels) {
          if (level is < 2 or > 5) continue;
          queue ??= new Queue<int>();
          queue.Enqueue(level);
        }
        if (queue is { Count: > 0 }) game._pendingRewardQueues[cityId] = queue;
      }
    }

    for (var i = 0; i < snapshot.Players.Count; i++) {
      var ps = snapshot.Players[i];
      var player = game.Players[i];

      // Older matches only know the capitals that are still in the right hands.
      var capital = ps.Capital > 0
        ? ps.Capital
        : game.CityIdsOf(player.Id).FirstOrDefault(id => game.Cities[id].Capital);
      if (capital > 0 && capital <= game.Cities.Cities.Count) game._capitalIdByPlayer[player.Id] = capital;

      if (ps.ExploredTiles != null) {
        foreach (var tileIndex in ps.ExploredTiles) {
          if (tileIndex >= cells)
            throw new ArgumentException(
              $"explored tile index {tileIndex} of player {ps.Id} is outside a {snapshot.GridSize}x{snapshot.GridSize} grid",
              nameof(snapshot));
          player.ExploredTiles.Add(tileIndex);
        }
      }
      else {
        foreach (var cityId in game.CityIdsOf(player.Id).Where(id => game.Cities[id].Capital)) {
          var pos = game.Grid.IndexToGridPosition(game.Cities.GetIndex(cityId));
          game.RevealAround(player, pos, radius: 2, isStart: true);
        }
        foreach (var cityId in game.CityIdsOf(player.Id).Where(id => !game.Cities[id].Capital)) {
          var pos = game.Grid.IndexToGridPosition(game.Cities.GetIndex(cityId));
          game.RevealAround(player, pos, radius: 1, isStart: true);
        }
        foreach (var (index, _) in game.Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id)) {
          var pos = game.Grid.IndexToGridPosition(index);
          game.RevealAround(player, pos, radius: 1, isStart: true);
        }
      }

      if (ps.MetPlayers != null) {
        foreach (var metId in ps.MetPlayers) {
          if (metId != player.Id && seenIds.Contains(metId)) player.MetPlayers.Add(metId);
        }
      }
    }

    if (snapshot.DiplomacyPairs is { Count: > 0 } pairs) {
      foreach (var pair in pairs) {
        if (pair.PlayerA == pair.PlayerB || !seenIds.Contains(pair.PlayerA) || !seenIds.Contains(pair.PlayerB))
          continue;
        var key = PairKey(pair.PlayerA, pair.PlayerB);
        if (pair.State != DiplomacyState.Neutral) game._diplomacyStates[key] = pair.State;
        if (pair.State == DiplomacyState.PeacePending &&
            (pair.PeaceOffererId == key.A || pair.PeaceOffererId == key.B))
          game._peaceOffers[key] = (pair.PeaceOffererId, pair.PeaceOfferedTurn);
        if (pair.WarBrokenTurn > 0) game._warBrokenTurns[key] = pair.WarBrokenTurn;
      }
    }

    if (snapshot.Embassies is { Count: > 0 } embassies) {
      foreach (var embassy in embassies) {
        if (embassy.FromPlayerId == embassy.ToPlayerId ||
            !seenIds.Contains(embassy.FromPlayerId) ||
            !seenIds.Contains(embassy.ToPlayerId))
          continue;
        game._embassies.Add((embassy.FromPlayerId, embassy.ToPlayerId));
      }
    }

    if (snapshot.AttackLocks is { Count: > 0 } locks) {
      foreach (var (attackerId, targets) in locks) {
        if (!seenIds.Contains(attackerId) || targets is not { Length: > 0 }) continue;
        var set = new HashSet<int>();
        foreach (var targetId in targets) {
          if (targetId != attackerId && seenIds.Contains(targetId)) set.Add(targetId);
        }
        if (set.Count > 0) game._attackLocks[attackerId] = set;
      }
    }

    if (snapshot.TileOverlays is { Length: > 0 } overlays) {
      if (overlays.Length != cells)
        throw new ArgumentException(
          $"a {snapshot.GridSize}x{snapshot.GridSize} grid has {cells} cells, the snapshot has {overlays.Length} tile overlay slots",
          nameof(snapshot));
      Array.Copy(overlays, game._tileOverlays, cells);
    }

    if (snapshot.TroopStatuses is { Length: > 0 } statuses) {
      if (statuses.Length != cells)
        throw new ArgumentException(
          $"a {snapshot.GridSize}x{snapshot.GridSize} grid has {cells} cells, the snapshot has {statuses.Length} troop status slots",
          nameof(snapshot));
      Array.Copy(statuses, game._troopStatuses, cells);
    }

    if (snapshot.CentipedeChains is { Count: > 0 } chains) {
      foreach (var (head, segments) in chains) game.RestoreCentipede(head, segments);
    }

    if (snapshot.Version < EVERY_TRIBE_ITS_OWN) game.BringLandUpToDate();
    if (snapshot.Version < LAND_GOES_WITH_ITS_CITY && game is { Started: true, Over: false }) game.HandLandOver();
    game.RecallAchievements(snapshot);
    return game;
  }

  /// <summary>
  /// Puts a centipede back together. Older matches could lose the head on a ship, or a piece along the way: whatever is
  /// still in one piece goes on.
  /// </summary>
  private void RestoreCentipede(uint head, uint[]? segments) {
    bool IsPart(uint index, TroopType type) =>
      index < Grid.Size * Grid.Size && Troops[index].IsValid() && Troops[index].Type == type;

    var tail = (segments ?? []).Where(index => IsPart(index, TroopType.Segment)).ToList();
    if (tail.Count == 0) return;
    var isWhole = IsPart(head, TroopType.Centipede);
    if (!isWhole) head = tail[0];
    tail = [.. tail.TakeWhile(index => Troops[index].Player == Troops[head].Player)];
    if (!isWhole) GrowHead(tail);
    else if (tail.Count > 0) _centipedeChains[head] = tail;
    LineUp(Grid.IndexToGridPosition(head));
  }

  /// <summary>
  /// Older matches never counted achievements: whatever still shows on the board is given back. The ones after them kept
  /// a lighthouse from the team mates of whoever found it.
  /// </summary>
  private void RecallAchievements(GameSnapshot snapshot) {
    for (var i = 0; i < snapshot.Players.Count; i++) {
      var player = Players[i];
      if (snapshot.Players[i].Lighthouses is { } lighthouses) {
        player.Lighthouses = lighthouses;
        continue;
      }
      foreach (var index in player.ExploredTiles)
        player.Lighthouses |= Monuments.LighthouseAt(this, Grid.IndexToGridPosition(index));
    }
    if (!Started || Over) return;
    foreach (var player in Players) {
      for (var corner = 0; corner < 4; corner++) {
        if ((player.Lighthouses & (1u << corner)) != 0) FindLighthouse(player, 1u << corner);
      }
    }
    Settle();
  }

  private static PlayerState RestorePlayer(PlayerSnapshot snapshot, Tribe tribe,
    TechTreeDefinition techTreeDefinition, int version) {
    var techTree = new TechTree(techTreeDefinition.ForTribe(tribe));
    foreach (var techId in snapshot.ResearchedTechs) {
      // Since the match was saved, the tribe may have got something of its own in the place of that technology.
      if (!techTree.Research(techTree.Definition.Resolve(TechNow(version, snapshot.Tribe, techId))))
        throw new ArgumentException($"node {techId} of player {snapshot.Id} isn't in the tech tree", nameof(snapshot));
    }

    var player = new PlayerState(snapshot.Id, snapshot.Tribe, snapshot.Stars, techTree, snapshot.TeamId,
      snapshot.BotDifficulty) {
      Alive = snapshot.Alive,
      Kills = snapshot.Kills,
      PeacefulTurns = snapshot.PeacefulTurns,
      Converts = snapshot.Converts,
      Veterans = snapshot.Veterans,
      LastAttackTurn = snapshot.LastAttackTurn,
      MonumentsReady = snapshot.MonumentsReady,
      MonumentsBuilt = snapshot.MonumentsBuilt,
      Score = snapshot.Score,
    };
    return player;
  }
}
