namespace OpenPolytopia.Server;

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

  public ulong Id { get; }
  public Game Game { get; }
  public TurnClock? Clock { get; internal set; }
  public IReadOnlyDictionary<int, uint> Connections => _connections;
  public IEnumerable<uint> ConnectionIds => _connections.Values;
  public IReadOnlyDictionary<int, uint> Accounts => _accounts;
  public IReadOnlyDictionary<int, string> Names => _names;

  internal GameSession(ulong id, Game game, Dictionary<int, uint> connections, Dictionary<int, string> names) {
    Id = id;
    Game = game;
    _connections = new(connections);
    _accounts = new(connections);
    _names = names;
    _playerIdByConnection = connections.ToDictionary(p => p.Value, p => p.Key);
    (_tileSnapshot, _troopSnapshot) = SnapshotGrid();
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
    if (Game[viewerPlayerId] is not { } viewer) return new GameUpdate { Players = fullUpdate.Players };
    var filtered = new GameUpdate { Players = fullUpdate.Players };
    foreach (var tile in fullUpdate.Tiles)
      if (viewer.ExploredTiles.Contains(tile.Index)) filtered.Tiles.Add(tile);
    return filtered;
  }

  public bool HasExplored(int viewerPlayerId, Godot.Vector2I position) =>
    Game[viewerPlayerId] is { } viewer &&
    (uint)position.X < Game.Grid.Size && (uint)position.Y < Game.Grid.Size &&
    viewer.ExploredTiles.Contains(Game.Grid.GridPositionToIndex(position));

  public GameStatePacket BuildState() {
    var (tiles, troops) = SnapshotGrid();
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = [.. Game.Players.Select(BuildPlayerData)], Tiles = tiles, Troops = troops
    };
  }

  public GameStatePacket BuildState(int viewerPlayerId) {
    if (Game.Over || Game[viewerPlayerId] is not { } viewer) return BuildState();
    var cells = (int)(Game.Grid.Size * Game.Grid.Size);
    var tiles = new ulong[cells];
    var troops = new uint[cells];
    var fogMask = new byte[(cells + 7) / 8];
    foreach (var idx in viewer.ExploredTiles) {
      if (idx >= (uint)cells) continue;
      fogMask[idx >> 3] |= (byte)(1 << (int)(idx & 7));
      tiles[idx] = Game.Grid[idx].Raw;
      troops[idx] = Game.Troops[idx].Raw;
    }
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = [.. Game.Players.Select(BuildPlayerData)], Tiles = tiles, Troops = troops, FogMask = fogMask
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
    ResearchedTechs = [.. p.TechTree.ResearchedIds()]
  };
}
