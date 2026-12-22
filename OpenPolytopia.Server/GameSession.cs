namespace OpenPolytopia.Server;

using System.IO.Compression;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

public sealed record ReplayFrame(uint Turn, byte[] PackedTiles, int[] Scores);

/// <summary>Wraps a running <see cref="Game"/> with server-side connection and snapshot bookkeeping.</summary>
public class GameSession {
  private readonly Dictionary<int, uint> _connections;
  private readonly Dictionary<int, uint> _accounts;
  private readonly Dictionary<uint, int> _playerIdByConnection;
  private readonly Dictionary<int, string> _names;
  private readonly ulong[] _tileSnapshot;
  private readonly uint[] _troopSnapshot;
  private readonly byte[] _overlaySnapshot;
  private readonly byte[] _statusSnapshot;
  private readonly byte[] _staticTerrain;
  private readonly List<ReplayFrame> _replayFrames = [];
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
  public IReadOnlyList<ReplayFrame> ReplayFrames => _replayFrames;
  public bool IsSpectatorDelayed => Game.Settings.FogEnabled && Game.Settings.SpectatorDelay && !Game.Over;

  internal GameSession(ulong id, Game game, Dictionary<int, uint> connections, Dictionary<int, string> names) {
    Id = id;
    Game = game;
    _connections = new(connections);
    _accounts = new(connections);
    _names = names;
    _playerIdByConnection = connections.ToDictionary(p => p.Value, p => p.Key);
    (_tileSnapshot, _troopSnapshot, _overlaySnapshot, _statusSnapshot) = SnapshotGrid();
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    _staticTerrain = new byte[cells];
    for (var i = 0u; i < cells; i++) _staticTerrain[i] = (byte)Game.Grid[i].Kind;
    RecordReplayFrame();
    RecordSpectatorSnapshot();
  }

  public void RecordReplayFrame(bool forceReplaceCurrentTurn = false) {
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var packed = new byte[cells];
    for (var i = 0u; i < cells; i++) {
      var tile = Game.Grid[i];
      var owner = Math.Clamp(tile.Owner, 0, 31);
      var cityLevel = tile.Kind == TileKind.Village && tile.City > 0
        ? Math.Min(Game.Cities[(uint)tile.City].Level, 7)
        : 0;
      packed[i] = (byte)(owner | (cityLevel << 5));
    }
    var scores = new int[Game.Players.Count];
    for (var i = 0; i < Game.Players.Count; i++) scores[i] = Game.Players[i].Score.ScoreValue;
    var frame = new ReplayFrame(Game.Turn, packed, scores);
    if (_replayFrames.Count > 0 && _replayFrames[^1].Turn == Game.Turn) {
      if (forceReplaceCurrentTurn) _replayFrames[^1] = frame;
      return;
    }
    _replayFrames.Add(frame);
  }

  internal void RestoreReplayFrames(IEnumerable<ReplayFrame>? frames) {
    if (frames == null) return;
    var list = frames.ToList();
    if (list.Count == 0) return;
    _replayFrames.Clear();
    _replayFrames.AddRange(list);
  }

  public CompletedMatchRecord BuildCompletedMatchRecord(long finishedAtUnixMs) {
    RecordReplayFrame(forceReplaceCurrentTurn: true);
    byte[] compressed;
    using (var ms = new MemoryStream()) {
      using (var gzip = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
      using (var writer = new BinaryWriter(gzip)) {
        writer.Write((uint)_replayFrames.Count);
        foreach (var frame in _replayFrames) {
          writer.Write(frame.Turn);
          writer.Write(frame.PackedTiles);
          foreach (var score in frame.Scores) writer.Write(score);
        }
      }
      compressed = ms.ToArray();
    }
    var players = Game.Players
      .Select(p => new CompletedMatchPlayer(
        p.Id,
        _accounts.GetValueOrDefault(p.Id),
        _names.GetValueOrDefault(p.Id, ""),
        (uint)p.Tribe,
        p.TeamId,
        p.Score.ScoreValue,
        p.BotDifficulty > 0))
      .ToList();
    var winnerTeamId = Game.Winner > 0 && Game[Game.Winner] is { } winner ? winner.TeamId : (byte)0;
    return new CompletedMatchRecord(
      Id,
      (uint)Game.Settings.Mode,
      (uint)Game.Settings.MapType,
      Game.Grid.Size,
      Game.Settings.FogEnabled,
      Game.Turn,
      Game.Winner,
      winnerTeamId,
      finishedAtUnixMs,
      Game.Grid.Size,
      _staticTerrain,
      compressed,
      players);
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
      FogEnabled = Game.Settings.FogEnabled, IsSpectator = true, SpectatorDelayed = true,
      TileOverlays = chosen.TileOverlays, TroopStatuses = chosen.TroopStatuses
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
      var overlay = (byte)Game.GetOverlay(i);
      var status = (byte)Game.GetTroopStatus(i);
      if (tileRaw == _tileSnapshot[i] && troopRaw == _troopSnapshot[i] &&
          overlay == _overlaySnapshot[i] && status == _statusSnapshot[i]) continue;
      update.Tiles.Add(new TileUpdate { Index = i, Tile = tileRaw, Troop = troopRaw, Overlay = overlay, TroopStatus = status });
      _tileSnapshot[i] = tileRaw;
      _troopSnapshot[i] = troopRaw;
      _overlaySnapshot[i] = overlay;
      _statusSnapshot[i] = status;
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
      var hidden = Game.IsTroopHiddenFrom(viewerPlayerId, pos);
      var maskedTroop = hidden ? 0u : tile.Troop;
      var maskedStatus = hidden ? (byte)0 : tile.TroopStatus;
      filtered.Tiles.Add(new TileUpdate {
        Index = tile.Index, Tile = tile.Tile, Troop = maskedTroop, Overlay = tile.Overlay, TroopStatus = maskedStatus
      });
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
        filtered.Tiles.Add(new TileUpdate {
          Index = idx, Tile = Game.Grid[idx].Raw, Troop = troop.Raw,
          Overlay = (byte)Game.GetOverlay(idx), TroopStatus = (byte)Game.GetTroopStatus(idx)
        });
    }

    if (prevRevealed != null) {
      foreach (var prevIdx in prevRevealed) {
        if (nowRevealed != null && nowRevealed.Contains(prevIdx)) continue;
        if (!visible.Contains(prevIdx) || !included.Add(prevIdx)) continue;
        var pos = Game.Grid.IndexToGridPosition(prevIdx);
        if (Game.Troops[prevIdx].IsValid() && Game.IsTroopHiddenFrom(viewerPlayerId, pos))
          filtered.Tiles.Add(new TileUpdate {
            Index = prevIdx, Tile = Game.Grid[prevIdx].Raw, Troop = 0u,
            Overlay = (byte)Game.GetOverlay(prevIdx), TroopStatus = 0
          });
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
    var (tiles, troops, overlays, statuses) = SnapshotGrid();
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = [.. Game.Players.Select(BuildPlayerData)], Tiles = tiles, Troops = troops,
      FogEnabled = Game.Settings.FogEnabled, TileOverlays = overlays, TroopStatuses = statuses
    };
  }

  public GameStatePacket BuildState(int viewerPlayerId) {
    if (Game.Over || Game[viewerPlayerId] is not { }) return BuildState();
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    var overlays = new byte[cells];
    var statuses = new byte[cells];
    var fogMask = new byte[(cells + 7) / 8];
    var visible = Game.GetVisibleTiles(viewerPlayerId);
    HashSet<uint>? revealedHidden = null;
    foreach (var idx in visible) {
      if (idx >= (uint)cells) continue;
      fogMask[idx >> 3] |= (byte)(1 << (int)(idx & 7));
      tiles[idx] = Game.Grid[idx].Raw;
      overlays[idx] = (byte)Game.GetOverlay(idx);
      var pos = Game.Grid.IndexToGridPosition(idx);
      var troop = Game.Troops[idx];
      var hidden = Game.IsTroopHiddenFrom(viewerPlayerId, pos);
      troops[idx] = hidden ? 0u : troop.Raw;
      statuses[idx] = hidden ? (byte)0 : (byte)Game.GetTroopStatus(idx);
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
      FogEnabled = Game.Settings.FogEnabled, IsSpectator = false, SpectatorDelayed = false,
      TileOverlays = overlays, TroopStatuses = statuses
    };
  }

  private (ulong[] Tiles, uint[] Troops, byte[] Overlays, byte[] Statuses) SnapshotGrid() {
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    var overlays = Game.CopyTileOverlays();
    var statuses = Game.CopyTroopStatuses();
    for (var i = 0u; i < cells; i++) {
      tiles[i] = Game.Grid[i].Raw;
      troops[i] = Game.Troops[i].Raw;
    }
    return (tiles, troops, overlays, statuses);
  }

  private GamePlayerData BuildPlayerData(PlayerState p) => new() {
    PlayerId = (uint)p.Id, AccountId = _accounts.GetValueOrDefault(p.Id), Name = _names.GetValueOrDefault(p.Id, ""),
    Tribe = (uint)p.Tribe, Stars = p.Stars, Score = p.Score.ScoreValue, Alive = p.Alive,
    ResearchedTechs = [.. p.TechTree.ResearchedIds()],
    TeamId = p.TeamId,
    Embassies = [.. Game.EmbassiesOf(p.Id)],
    PeaceAllies = [.. Game.PeaceAlliesOf(p.Id)],
    PendingPeaceFrom = [.. Game.PendingPeaceFromOf(p.Id)],
    AttackLockedTargets = [.. Game.AttackLockedTargetsOf(p.Id)],
    IsBot = p.BotDifficulty > 0,
    BotDifficulty = p.BotDifficulty
  };
}
