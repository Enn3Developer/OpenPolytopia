namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Maps;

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
  /// <summary>Whether somebody has a match in front of them, theirs or not.</summary>
  public bool IsWatching(uint connectionId) => _sessions.Values.Any(s => s.PlayerIdOf(connectionId) != 0 || s.IsSpectator(connectionId));
  public IEnumerable<GameSession> FindByAccount(uint accountId) => _sessions.Values.Where(s => s.PlayerIdOfAccount(accountId) != 0);
  public void Disconnect(uint connectionId) {
    foreach (var session in _sessions.Values) {
      session.RemoveConnection(connectionId);
      session.RemoveSpectator(connectionId);
    }
  }

  /// <summary>
  /// Lays out a match that nobody has seen yet. The bigger the map, the longer it takes, and nobody else has anything to do with it.
  /// </summary>
  /// <param name="table">Who plays, and by which rules.</param>
  /// <param name="data">What there is in the game.</param>
  /// <param name="seed">What the land grows from, when the table doesn't say it.</param>
  /// <param name="turns">After how many the match ends, when that is something else than usual.</param>
  /// <param name="day">The day that it's the match of, if it is one of those.</param>
  public static async Task<GameSession> LayAsync(LobbyData table, GameData data, int? seed = null, uint? turns = null, int? day = null) {
    ArgumentNullException.ThrowIfNull(table);
    ArgumentNullException.ThrowIfNull(data);
    var rules = table.Rules with { MaxPlayers = (uint)table.Players.Count };
    if (!rules.IsValid(isAtHome: true)) throw new ArgumentException($"nobody can play a match like this: {rules}", nameof(table));
    if (table.Players.DistinctBy(seat => seat.PlayerId).Count() != table.Players.Count)
      throw new InvalidOperationException("duplicate participant");

    var board = new Board(rules.WorldSize, data);
    Player[] players = [.. table.Players.Select((seat, i) => new Player((TribeType)seat.Tribe, i + 1, seat.TeamId, seat.BotDifficulty))];
    var map = new MapGenerator(board.Grid, board.Cities, data.Tribes, players, seed ?? (rules.MapSeed == 0 ? null : rules.MapSeed)) {
      MapType = rules.Map, Lighthouses = rules.HasFog
    };
    await Task.Run(map.Generate);
    var game = new Game(board, data, players, rules.ToSettings(turns));
    game.Start();

    // Not everybody comes from a lobby where the paints have been handed out.
    Paints.Settle(table.Players);
    var seats = table.Players.Select((seat, i) => (Player: i + 1, Seat: new Seat(seat.PlayerId, seat.Name, seat.Paint, seat.Kit)));
    return new GameSession(table.Id, game, seats.ToDictionary()) {
      Name = table.Name, Day = day, Clock = new TurnClock(rules.Timer, players.Select(player => player.Id))
    };
  }

  /// <summary>Lets everybody sit down in front of a match that has been laid out. Its clock begins to tick.</summary>
  /// <param name="match">The match.</param>
  /// <param name="online">The connections of those who are there, by their accounts.</param>
  /// <param name="now">What time it is.</param>
  public void Open(GameSession match, IReadOnlyDictionary<uint, uint> online, DateTimeOffset now) {
    ArgumentNullException.ThrowIfNull(match);
    if (!_sessions.TryAdd(match.Id, match)) throw new InvalidOperationException("duplicate game");
    match.Clock!.Begin(match.Game.CurrentPlayer, now);
    foreach (var (player, seat) in match.Seats) {
      if (online.TryGetValue(seat.Account, out var connection)) match.Join(player, connection);
      else match.LookAway(player);
    }
    var (people, size) = (match.Game.Players.Count, match.Game.Grid.Size);
    Console.WriteLine($"Created game {match.Id} with {people} players on a {size}x{size} world");
  }
}
