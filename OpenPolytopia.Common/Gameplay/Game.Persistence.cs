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
    _carriedTypes = new byte[grid.Size * grid.Size];
    _tileOverlays = new byte[grid.Size * grid.Size];
    _troopStatuses = new byte[grid.Size * grid.Size];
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
        Score = p.Score.ScoreValue,
        Alive = p.Alive,
        ResearchedTechs = [.. p.TechTree.ResearchedIds()],
        ExploredTiles = [.. p.ExploredTiles.OrderBy(i => i)],
        MetPlayers = [.. p.MetPlayers.OrderBy(id => id)],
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
      Turn = Turn,
      CurrentPlayer = CurrentPlayer,
      Started = Started,
      Over = Over,
      Winner = Winner,
      CarriedTypes = [.. _carriedTypes],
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
      IceBankTiles = _iceBankTiles.Count > 0 ? [.. _iceBankTiles.OrderBy(i => i)] : null,
      OutpostTiles = _outpostTiles.Count > 0 ? [.. _outpostTiles.OrderBy(i => i)] : null,
      FungiTiles = _fungiTiles.Count > 0 ? [.. _fungiTiles.OrderBy(i => i)] : null,
    };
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
      Array.Copy(carried, game._carriedTypes, cells);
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
          game.RevealAround(player, pos, radius: 2, awardDiscoveryScore: false, checkFirstContact: false);
        }
        foreach (var cityId in game.CityIdsOf(player.Id).Where(id => !game.Cities[id].Capital)) {
          var pos = game.Grid.IndexToGridPosition(game.Cities.GetIndex(cityId));
          game.RevealAround(player, pos, radius: 1, awardDiscoveryScore: false, checkFirstContact: false);
        }
        foreach (var (index, _) in game.Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id)) {
          var pos = game.Grid.IndexToGridPosition(index);
          game.RevealAround(player, pos, radius: 1, awardDiscoveryScore: false, checkFirstContact: false);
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
      foreach (var (headIdx, segments) in chains) {
        if (headIdx >= cells || segments is not { Length: > 0 }) continue;
        var list = new List<uint>(segments.Length);
        foreach (var segIdx in segments) {
          if (segIdx < cells) list.Add(segIdx);
        }
        if (list.Count > 0) game._centipedeChains[headIdx] = list;
      }
    }

    if (snapshot.IceBankTiles is { Length: > 0 } iceBankTiles) {
      foreach (var idx in iceBankTiles) {
        if (idx < cells) game._iceBankTiles.Add(idx);
      }
    }

    if (snapshot.OutpostTiles is { Length: > 0 } outpostTiles) {
      foreach (var idx in outpostTiles) {
        if (idx < cells) game._outpostTiles.Add(idx);
      }
    }

    if (snapshot.FungiTiles is { Length: > 0 } fungiTiles) {
      foreach (var idx in fungiTiles) {
        if (idx < cells) game._fungiTiles.Add(idx);
      }
    }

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

    var player = new PlayerState(snapshot.Id, snapshot.Tribe, snapshot.Stars, techTree, snapshot.TeamId,
      snapshot.BotDifficulty) {
      Alive = snapshot.Alive,
    };
    player.Score.Restore(snapshot.Score);
    return player;
  }
}
