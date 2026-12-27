namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Creates and owns every running <see cref="GameSession"/> on the server.</summary>
public class GameManager {
  private readonly SavedRows<GameSession> _sessions = new();

  public SavedRows<GameSession> Rows => _sessions;
  /// <summary>All the matches, to look at them. To change one, take it by its id: otherwise nobody saves it.</summary>
  public IReadOnlyCollection<GameSession> Sessions => _sessions.Values;
  public GameSession? this[ulong id] => _sessions[id];
  /// <summary>A match to look at. What isn't saved with it, like who is watching, can change as well.</summary>
  public GameSession? Look(ulong id) => _sessions.Look(id);
  internal void Restore(GameSession session) {
    if (!_sessions.TryAdd(session.Id, session)) throw new InvalidDataException("Invalid persisted game id");
  }
  public void RemoveGame(ulong id) => _sessions.Remove(id);
  public void Rename(uint accountId, string name) {
    foreach (var session in _sessions.Take(s => s.PlayerIdOfAccount(accountId) != 0)) session.Rename(accountId, name);
  }
  public void Repaint(uint accountId, Kit kit) {
    foreach (var session in _sessions.Take(s => s.PlayerIdOfAccount(accountId) != 0)) session.SetKit(accountId, kit);
  }
  public GameSession? FindByConnection(uint connectionId) => _sessions.Values.FirstOrDefault(s => s.PlayerIdOf(connectionId) != 0);
  /// <summary>Whether somebody has a match in front of them, theirs or not.</summary>
  public bool IsWatching(uint connectionId) => _sessions.Values.Any(s => s.PlayerIdOf(connectionId) != 0 || s.IsSpectator(connectionId));
  public IEnumerable<GameSession> FindByAccount(uint accountId) => _sessions.Values.Where(s => s.PlayerIdOfAccount(accountId) != 0);
  public void Disconnect(uint connectionId) {
    foreach (var session in _sessions.Values) {
      session.RemoveConnection(connectionId);
      session.RemoveSpectator(connectionId);
    }
  }

  public GameSession? RemovePlayer(uint connectionId, out int playerId) {
    var session = FindByConnection(connectionId);
    playerId = session?.RemoveConnection(connectionId) ?? 0;
    return session;
  }

  public async Task<GameSession> CreateGameAsync(LobbyData lobby, GameData data, int? seed = null,
    IReadOnlyDictionary<uint, uint>? onlineConnections = null, DateTimeOffset? startedAt = null, uint? turns = null, int? day = null) {
    var session = await LayAsync(lobby, data, seed, turns, day);
    Open(session, onlineConnections, startedAt);
    return session;
  }

  /// <summary>Lays out a match that nobody has seen yet. The bigger the map, the longer it takes, and nobody else has anything to do with it.</summary>
  public static async Task<GameSession> LayAsync(LobbyData lobby, GameData data, int? seed = null, uint? turns = null, int? day = null) {
    ArgumentNullException.ThrowIfNull(lobby);
    ArgumentNullException.ThrowIfNull(data);
    if (lobby.Players.Count is < 2 or > 16)
      throw new ArgumentException($"a game needs 2 to 16 players, got {lobby.Players.Count}", nameof(lobby));
    if (lobby.GameMode > 2)
      throw new ArgumentException($"invalid game mode: {lobby.GameMode}", nameof(lobby));
    if (!Enum.IsDefined((MapType)lobby.MapType))
      throw new ArgumentException($"invalid map type: {lobby.MapType}", nameof(lobby));
    if (lobby.TribeDraftMode > 2)
      throw new ArgumentException($"invalid tribe draft mode: {lobby.TribeDraftMode}", nameof(lobby));
    if (lobby.Players.Select(p => p.PlayerId).Distinct().Count() != lobby.Players.Count) throw new InvalidOperationException("duplicate participant");

    var grid = new Grid(lobby.WorldSize);
    var cityManager = new CityManager(grid);
    var troopManager = new TroopManager(lobby.WorldSize);
    troopManager.RegisterTroops(data.TroopsSerializedData);

    var players = new Player[lobby.Players.Count];
    var connections = new Dictionary<int, uint>(lobby.Players.Count);
    var names = new Dictionary<int, string>(lobby.Players.Count);
    for (var i = 0; i < lobby.Players.Count; i++) {
      var lp = lobby.Players[i];
      var playerId = i + 1;
      players[i] = new Player((TribeType)lp.Tribe, playerId, lp.TeamId, lp.BotDifficulty);
      connections[playerId] = lp.PlayerId;
      names[playerId] = lp.Name;
    }

    var gameMode = (GameMode)lobby.GameMode;
    var mapType = (MapType)lobby.MapType;
    var effectiveSeed = seed ?? (lobby.MapSeed == 0 ? null : lobby.MapSeed);
    await new TerrainGeneration(grid, cityManager, data.Tribes, players, effectiveSeed) {
      MapType = mapType, Lighthouses = lobby.FogEnabled
    }.GenerateMapAsync();
    var settings = new GameSettings {
      Mode = gameMode,
      MapType = mapType,
      MaxTurns = turns ?? (gameMode == GameMode.Perfection ? GameSettings.DEFAULT_PERFECTION_TURNS : 0u),
      MapSeed = lobby.MapSeed,
      TribeDraftMode = lobby.TribeDraftMode,
      FogEnabled = lobby.FogEnabled,
      AllowSpectators = lobby.AllowSpectators,
      SpectatorDelay = lobby.SpectatorDelay,
      House = lobby.House
    };
    var game = new Game(grid, cityManager, troopManager, data.Tribes, data.Buildings, data.TechTreeDefinition, players, settings);
    game.Start();

    // Not everybody comes from a lobby where the paints have been handed out.
    Paints.Settle(lobby.Players);
    var paints = lobby.Players.Select((player, i) => (Id: i + 1, player.Paint)).ToDictionary(seat => seat.Id, seat => seat.Paint);
    var kits = lobby.Players.Select((player, i) => (Id: i + 1, player.Kit)).ToDictionary(seat => seat.Id, seat => seat.Kit);
    return new GameSession(lobby.Id, game, connections, names, paints, kits) {
      Name = lobby.Name, Day = day,
      Clock = new TurnClock((TurnTimerMode)lobby.TimerMode, game.Players.Select(p => p.Id))
    };
  }

  /// <summary>Lets everybody sit down in front of a match that has been laid out. Its clock begins to tick.</summary>
  public void Open(GameSession session, IReadOnlyDictionary<uint, uint>? onlineConnections = null, DateTimeOffset? startedAt = null) {
    ArgumentNullException.ThrowIfNull(session);
    if (_sessions.Contains(session.Id)) throw new InvalidOperationException("duplicate game");
    session.Clock!.Begin(session.Game.CurrentPlayer, startedAt ?? DateTimeOffset.UtcNow);
    if (onlineConnections != null) {
      foreach (var id in session.ConnectionIds.ToArray()) session.RemoveConnection(id);
      foreach (var accountId in session.Accounts.Values)
        if (onlineConnections.TryGetValue(accountId, out var connId)) session.Join(accountId, connId);
    }
    _sessions.TryAdd(session.Id, session);
    Console.WriteLine($"Created game {session.Id} with {session.Game.Players.Count} players on a {session.Game.Grid.Size}x{session.Game.Grid.Size} world");
  }
}
