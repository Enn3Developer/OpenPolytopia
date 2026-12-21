namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Wraps a running <see cref="Game"/> with server-side connection and snapshot bookkeeping.</summary>
public class GameSession {
  private readonly Dictionary<int, uint> _connections;
  private readonly Dictionary<int, uint> _accounts;
  private readonly Dictionary<uint, int> _playerIdByConnection;
  private readonly Dictionary<int, string> _names;
  private readonly ulong[] _tileSnapshot;
  private readonly uint[] _troopSnapshot;
  private readonly HashSet<uint> _spectatorConnections = [];
  private readonly List<GameStatePacket> _spectatorSnapshots = [];
  private readonly Dictionary<int, HashSet<uint>> _visibleHiddenTroops = new();

  public ulong Id { get; }
  public Game Game { get; }
  public TurnClock? Clock { get; internal set; }
  public IReadOnlyDictionary<int, uint> Connections => _connections;
  public IEnumerable<uint> ConnectionIds => _connections.Values;
  public IReadOnlyDictionary<int, uint> Accounts => _accounts;
  public IReadOnlyDictionary<int, string> Names => _names;
  public IReadOnlyCollection<uint> SpectatorConnections => _spectatorConnections;
  public bool IsSpectatorDelayed => Game.Settings.FogEnabled && Game.Settings.SpectatorDelay && !Game.Over;

  internal GameSession(ulong id, Game game, Dictionary<int, uint> connections, Dictionary<int, string> names) {
    Id = id;
    Game = game;
    _connections = new(connections);
    _accounts = new(connections);
    _names = names;
    _playerIdByConnection = connections.ToDictionary(p => p.Value, p => p.Key);
    (_tileSnapshot, _troopSnapshot) = SnapshotGrid();
    RecordSpectatorSnapshot();
  }

  public bool AddSpectator(uint connectionId) => _spectatorConnections.Add(connectionId);
  public bool RemoveSpectator(uint connectionId) => _spectatorConnections.Remove(connectionId);
  public bool IsSpectator(uint connectionId) => _spectatorConnections.Contains(connectionId);

  public bool RecordSpectatorSnapshot() {
    if (!Game.Settings.FogEnabled || !Game.Settings.SpectatorDelay) return false;
    if (_spectatorSnapshots.Any(s => s.Turn == Game.Turn)) return false;
    _spectatorSnapshots.Add(BuildState());
    _spectatorSnapshots.Sort((a, b) => a.Turn.CompareTo(b.Turn));
    while (_spectatorSnapshots.Count > 4) _spectatorSnapshots.RemoveAt(0);
    return true;
  }

  public GameStatePacket BuildSpectatorState() {
    if (!IsSpectatorDelayed) {
      var live = BuildState();
      live.IsSpectator = true;
      live.SpectatorDelayed = false;
      live.FogEnabled = Game.Settings.FogEnabled;
      return live;
    }
    GameStatePacket? chosen = null;
    for (var i = _spectatorSnapshots.Count - 1; i >= 0; i--) {
      if (_spectatorSnapshots[i].Turn + 2 <= Game.Turn) {
        chosen = _spectatorSnapshots[i];
        break;
      }
    }
    chosen ??= _spectatorSnapshots.FirstOrDefault() ?? BuildState();
    return new GameStatePacket {
      Result = chosen.Result, GameId = chosen.GameId, WorldSize = chosen.WorldSize,
      Turn = chosen.Turn, CurrentPlayer = chosen.CurrentPlayer, MaxTurns = chosen.MaxTurns,
      Over = chosen.Over, Winner = chosen.Winner,
      Players = chosen.Players, Tiles = chosen.Tiles, Troops = chosen.Troops, FogMask = chosen.FogMask,
      FogEnabled = Game.Settings.FogEnabled, IsSpectator = true, SpectatorDelayed = true
    };
  }

  public int PlayerIdOf(uint connectionId) => _playerIdByConnection.GetValueOrDefault(connectionId);
  public int PlayerIdOfAccount(uint accountId) => _accounts.FirstOrDefault(p => p.Value == accountId).Key;
  internal void Rename(uint accountId, string name) => _names[PlayerIdOfAccount(accountId)] = name;

  internal int RemoveConnection(uint connectionId) {
    if (!_playerIdByConnection.Remove(connectionId, out var playerId)) return 0;
    _connections.Remove(playerId);
    return playerId;
  }

  public bool Join(uint accountId, uint connectionId) {
    var playerId = PlayerIdOfAccount(accountId);
    if (playerId == 0) return false;
    RemoveConnection(connectionId);
    if (_connections.TryGetValue(playerId, out var old)) RemoveConnection(old);
    _connections[playerId] = connectionId;
    _playerIdByConnection[connectionId] = playerId;
    return true;
  }

  public GameUpdate TakeUpdate() {
    var update = new GameUpdate();
    for (var i = 0u; i < _tileSnapshot.Length; i++) {
      var tileRaw = Game.Grid[i].Raw;
      var troopRaw = Game.Troops[i].Raw;
      if (tileRaw == _tileSnapshot[i] && troopRaw == _troopSnapshot[i]) continue;
      update.Tiles.Add(new TileUpdate { Index = i, Tile = tileRaw, Troop = troopRaw });
      _tileSnapshot[i] = tileRaw;
      _troopSnapshot[i] = troopRaw;
    }
    foreach (var player in Game.Players) update.Players.Add(BuildPlayerData(player));
    return update;
  }

  public GameUpdate FilterUpdateFor(int viewerPlayerId, GameUpdate fullUpdate) {
    if (Game[viewerPlayerId] is not { }) return new GameUpdate { Players = fullUpdate.Players };
    var visible = Game.GetVisibleTiles(viewerPlayerId);
    var filtered = new GameUpdate { Players = fullUpdate.Players };
    HashSet<uint> included = [];
    foreach (var tile in fullUpdate.Tiles) {
      if (!visible.Contains(tile.Index)) continue;
      var pos = Game.Grid.IndexToGridPosition(tile.Index);
      var maskedTroop = Game.IsTroopHiddenFrom(viewerPlayerId, pos) ? 0u : tile.Troop;
      filtered.Tiles.Add(new TileUpdate { Index = tile.Index, Tile = tile.Tile, Troop = maskedTroop });
      included.Add(tile.Index);
    }

    _visibleHiddenTroops.TryGetValue(viewerPlayerId, out var prevRevealed);
    HashSet<uint>? nowRevealed = null;

    foreach (var (idx, troop) in Game.Troops.Troops()) {
      if (!troop.IsValid()) continue;
      var ownerId = (int)troop.Player;
      if (ownerId == viewerPlayerId || Game.AreTeammates(viewerPlayerId, ownerId)) continue;
      if (!Game.Troops[troop.Type].Skills.HasSkill(Skill.Hide)) continue;
      if (!visible.Contains(idx)) continue;

      var pos = Game.Grid.IndexToGridPosition(idx);
      if (Game.IsTroopHiddenFrom(viewerPlayerId, pos)) continue;

      nowRevealed ??= [];
      nowRevealed.Add(idx);
      if ((prevRevealed == null || !prevRevealed.Contains(idx)) && included.Add(idx))
        filtered.Tiles.Add(new TileUpdate { Index = idx, Tile = Game.Grid[idx].Raw, Troop = troop.Raw });
    }

    if (prevRevealed != null) {
      foreach (var prevIdx in prevRevealed) {
        if (nowRevealed != null && nowRevealed.Contains(prevIdx)) continue;
        if (!visible.Contains(prevIdx) || !included.Add(prevIdx)) continue;
        var pos = Game.Grid.IndexToGridPosition(prevIdx);
        if (Game.Troops[prevIdx].IsValid() && Game.IsTroopHiddenFrom(viewerPlayerId, pos))
          filtered.Tiles.Add(new TileUpdate { Index = prevIdx, Tile = Game.Grid[prevIdx].Raw, Troop = 0u });
      }
    }

    if (nowRevealed != null) _visibleHiddenTroops[viewerPlayerId] = nowRevealed;
    else _visibleHiddenTroops.Remove(viewerPlayerId);

    return filtered;
  }

  public bool HasExplored(int viewerPlayerId, Godot.Vector2I position) =>
    Game[viewerPlayerId] is not null &&
    (uint)position.X < Game.Grid.Size && (uint)position.Y < Game.Grid.Size &&
    Game.GetVisibleTiles(viewerPlayerId).Contains(Game.Grid.GridPositionToIndex(position));

  public GameStatePacket BuildState() {
    var (tiles, troops) = SnapshotGrid();
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = [.. Game.Players.Select(BuildPlayerData)], Tiles = tiles, Troops = troops,
      FogEnabled = Game.Settings.FogEnabled
    };
  }

  public GameStatePacket BuildState(int viewerPlayerId) {
    if (Game.Over || Game[viewerPlayerId] is not { }) return BuildState();
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    var fogMask = new byte[(cells + 7) / 8];
    var visible = Game.GetVisibleTiles(viewerPlayerId);
    HashSet<uint>? revealedHidden = null;
    foreach (var idx in visible) {
      if (idx >= (uint)cells) continue;
      fogMask[idx >> 3] |= (byte)(1 << (int)(idx & 7));
      tiles[idx] = Game.Grid[idx].Raw;
      var pos = Game.Grid.IndexToGridPosition(idx);
      var troop = Game.Troops[idx];
      var hidden = Game.IsTroopHiddenFrom(viewerPlayerId, pos);
      troops[idx] = hidden ? 0u : troop.Raw;
      if (!hidden && troop.IsValid() && (int)troop.Player != viewerPlayerId &&
          !Game.AreTeammates(viewerPlayerId, (int)troop.Player) &&
          Game.Troops[troop.Type].Skills.HasSkill(Skill.Hide)) {
        revealedHidden ??= [];
        revealedHidden.Add(idx);
      }
    }
    if (revealedHidden != null) _visibleHiddenTroops[viewerPlayerId] = revealedHidden;
    else _visibleHiddenTroops.Remove(viewerPlayerId);
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = [.. Game.Players.Select(BuildPlayerData)], Tiles = tiles, Troops = troops, FogMask = fogMask,
      FogEnabled = Game.Settings.FogEnabled, IsSpectator = false, SpectatorDelayed = false
    };
  }

  private (ulong[] Tiles, uint[] Troops) SnapshotGrid() {
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    for (var i = 0u; i < cells; i++) {
      tiles[i] = Game.Grid[i].Raw;
      troops[i] = Game.Troops[i].Raw;
    }
    return (tiles, troops);
  }

  private GamePlayerData BuildPlayerData(PlayerState p) => new() {
    PlayerId = (uint)p.Id, AccountId = _accounts.GetValueOrDefault(p.Id), Name = _names.GetValueOrDefault(p.Id, ""),
    Tribe = (uint)p.Tribe, Stars = p.Stars, Score = p.Score.ScoreValue, Alive = p.Alive,
    ResearchedTechs = [.. p.TechTree.ResearchedIds()],
    TeamId = p.TeamId,
    Embassies = [.. Game.EmbassiesOf(p.Id)],
    PeaceAllies = [.. Game.PeaceAlliesOf(p.Id)],
    PendingPeaceFrom = [.. Game.PendingPeaceFromOf(p.Id)],
    AttackLockedTargets = [.. Game.AttackLockedTargetsOf(p.Id)]
  };
}
