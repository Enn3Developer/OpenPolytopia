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

  public GameStatePacket BuildState() {
    var (tiles, troops) = SnapshotGrid();
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = Id, WorldSize = Game.Grid.Size, Turn = Game.Turn,
      CurrentPlayer = (uint)Game.CurrentPlayer, MaxTurns = Game.Settings.MaxTurns,
      Over = Game.Over, Winner = (uint)Game.Winner,
      Players = [.. Game.Players.Select(BuildPlayerData)], Tiles = tiles, Troops = troops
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
