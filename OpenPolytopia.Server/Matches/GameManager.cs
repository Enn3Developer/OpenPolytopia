namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Maps;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// All the matches that are being played. Wherever somebody is looking, or something can happen by itself, there is a whole
/// <see cref="GameSession"/>. The others are asleep: the database has them, and here is only a note for each, see <see cref="Sleeper"/>. A
/// match where everybody has a day for their turn is asleep for most of its life, and to many of them nobody ever comes back.
/// </summary>
public sealed class GameManager {
  /// <summary>How long nobody has to look at a match before it goes to sleep.</summary>
  public static readonly TimeSpan BEDTIME = TimeSpan.FromMinutes(1);
  /// <summary>With more of them than this the ones that have been alone for the longest time don't wait until then.</summary>
  private const int MOST_IDLE = 200;
  /// <summary>How many go to bed at once: everybody else has to wait for that.</summary>
  private const int MOST_AT_ONCE = 200;

  private readonly SavedRows<GameSession> _awake = new();
  private readonly ConcurrentDictionary<ulong, Sleeper> _asleep = new();
  /// <summary>Who plays where, by account, and who is looking at what, by connection.</summary>
  private readonly MatchIndex _players = new(), _viewers = new();
  private readonly ConcurrentDictionary<string, ulong> _names = new();
  /// <summary>Since when there has been nobody at the matches that could go to sleep.</summary>
  private Dictionary<ulong, DateTimeOffset> _idle = [];
  /// <summary>Who was looking at the matches where that may be different now, see <see cref="Begin"/>.</summary>
  private readonly Dictionary<ulong, Audience> _audiences = [];

  /// <summary>Gets a match out of the database, together with its row.</summary>
  internal Func<ulong, (string Row, GameSession Match)?> Fetch { get; init; } = _ => null;

  // Looking for a match ----------------------------------------------------------------------------------------------

  /// <summary>The ones that are awake, to look at them. To change one, take it by its id: otherwise nobody saves it.</summary>
  public IReadOnlyCollection<GameSession> Sessions => _awake.Values;
  /// <summary>Takes a match, to change it or not. If it's asleep it isn't any more.</summary>
  public GameSession? this[ulong id] {
    get {
      Wake(id);
      if (_awake[id] is not { } match) return null;
      _audiences.TryAdd(id, match.Audience);
      return match;
    }
  }

  /// <summary>
  /// Whether there is a match with this number that isn't over yet. It may wake up at this very moment: then it's in both places for a while,
  /// and whoever looked for it among the sleepers last would find it in none.
  /// </summary>
  public bool Knows(ulong id) => IsAsleep(id) || _awake.Look(id) != null;
  public bool IsAsleep(ulong id) => _asleep.ContainsKey(id);
  /// <summary>
  /// A match to look at, if it's awake: at its own table it always is. What isn't saved with it, like who is watching, can change as well.
  /// </summary>
  public GameSession? Look(ulong id) => _awake.Look(id);
  public bool IsNameTaken(string name) => _names.ContainsKey(name);
  /// <summary>How many matches somebody is playing.</summary>
  public int CountOf(uint account) => _players[account].Length;
  /// <summary>Whether somebody has a match in front of them, theirs or not.</summary>
  public bool IsWatching(uint connection) => _viewers.Has(connection);
  /// <summary>How many they have in front of them.</summary>
  public int CountInFrontOf(uint connection) => _viewers[connection].Length;

  /// <summary>What there is to say about the matches that somebody plays in, and the day that each of them is the match of.</summary>
  public IEnumerable<(MyGameInfo About, int? Day)> FindByAccount(uint account) {
    foreach (var id in _players[account]) {
      if (Look(id) is { Game.Over: false } match) yield return (match.Describe(), match.Day);
      else if (_asleep.TryGetValue(id, out var note)) yield return (note.About, note.Day);
    }
  }

  /// <summary>The matches that anybody can watch: first the ones where something is going on.</summary>
  public IEnumerable<ActiveGameInfo> FindForSpectators() => Sessions
    .Where(match => !match.Game.Over && match.Game.Settings.AllowSpectators).OrderByDescending(match => match.IsWatched)
    .Select(match => match.DescribeToSpectators()).Concat(_asleep.Select(note => note.Value.ForSpectators).OfType<ActiveGameInfo>());

  /// <summary>The matches of days that have gone by: whoever hasn't finished one until then never will.</summary>
  public List<ulong> FindFromBefore(int day, int most) => [
    .. Sessions.Where(match => match.Day < day).Select(match => match.Id)
      .Concat(_asleep.Where(note => note.Value.Day < day).Select(note => note.Key)).Take(most)
  ];

  // Coming and going -------------------------------------------------------------------------------------------------

  /// <summary>A match that somebody has found in the database.</summary>
  internal void Restore(GameSession match, string row, bool isAsleep) {
    if (Knows(match.Id)) throw new InvalidDataException("Invalid persisted game id");
    if (isAsleep) _asleep[match.Id] = match.FallAsleep();
    else _awake.Bring(match.Id, match, row);
    Enter(match);
  }

  public void RemoveGame(ulong id) {
    if (Look(id) is { } match) Leave(match);
    _awake.Remove(id);
  }

  /// <summary>Now everybody can find it.</summary>
  private void Enter(GameSession match) {
    match.Viewers = _viewers;
    foreach (var person in PeopleOf(match)) _players.Add(person, match.Id);
    _names.TryAdd(match.Name, match.Id);
  }

  private void Leave(GameSession match) {
    match.ForgetViewers();
    foreach (var person in PeopleOf(match)) _players.Remove(person, match.Id);
    _names.TryRemove(new(match.Name, match.Id));
  }

  private static IEnumerable<uint> PeopleOf(GameSession match) =>
    match.Seats.Values.Select(seat => seat.Account).Where(account => !LobbyManager.IsBotAccountId(account));

  public void Rename(uint accountId, string name) {
    foreach (var id in _players[accountId]) this[id]?.Rename(accountId, name);
  }
  public void Repaint(uint accountId, Kit kit) {
    foreach (var id in _players[accountId]) this[id]?.SetKit(accountId, kit);
  }

  /// <summary>Whoever was at this connection isn't looking at anything any more.</summary>
  public void Disconnect(uint connection) {
    foreach (var id in _viewers[connection]) {
      if (Look(id) is not { } match) continue;
      _audiences.TryAdd(id, match.Audience);
      match.RemoveConnection(connection);
      match.RemoveSpectator(connection);
    }
  }

  // Sleeping ---------------------------------------------------------------------------------------------------------

  /// <summary>Wakes a match, if it's asleep, for somebody who has come to its table.</summary>
  public void Wake(ulong id) {
    if (!_asleep.TryGetValue(id, out var note) || Fetch(id) is not { } found) return;
    var (row, match) = found;
    match.WakeUp(note);
    match.Viewers = _viewers;
    // It's never nowhere: other tables may be asking whether there is one.
    _awake.Bring(id, match, row);
    _asleep.TryRemove(id, out _);
  }

  /// <summary>
  /// Puts the matches to bed that have been alone for a while. Everything that they are has to be in the database by now, and nobody may be
  /// at any of the tables.
  /// </summary>
  /// <param name="canSleep">Whether nothing happens at a match before somebody comes back.</param>
  /// <param name="now">What time it is.</param>
  public void PutToBed(Func<GameSession, bool> canSleep, DateTimeOffset now) {
    _idle = Sessions.Where(canSleep).ToDictionary(match => match.Id, match => _idle.GetValueOrDefault(match.Id, now));
    var tooMany = _idle.Count - MOST_IDLE;
    var tired = _idle.OrderBy(match => match.Value).TakeWhile((match, i) => i < tooMany || now - match.Value >= BEDTIME);
    foreach (var (id, _) in tired.Take(MOST_AT_ONCE).ToList()) {
      _asleep[id] = Look(id)!.FallAsleep();
      _awake.PutAway(id);
      _idle.Remove(id);
    }
  }

  // Saving, and going back -------------------------------------------------------------------------------------------

  /// <summary>From here on everybody can go back to where they are now, see <see cref="Undo(Func{ulong, string, GameSession})"/>.</summary>
  internal void Begin() => _audiences.Clear();

  /// <summary>The matches that somebody has taken, to change them or not.</summary>
  internal IEnumerable<GameSession> Taken => _awake.Taken.Select(match => match.Value);
  internal IEnumerable<ulong> Forgotten(Func<GameSession, string> write) => _awake.Forgotten(write);
  internal Dictionary<ulong, string?> Changes(Func<GameSession, string> write) => _awake.Changes(write);
  /// <summary>What the database says about a match that is awake.</summary>
  internal string? RowOf(ulong id) => _awake.RowOf(id);

  internal void Commit(IReadOnlyDictionary<ulong, string?> changes) => _awake.Commit(changes);
  /// <summary>The same for a single one. Without a row it's over, and goes away.</summary>
  internal void Commit(ulong id, string? row) {
    if (row == null && Look(id) is { } match) Leave(match);
    _awake.Commit(id, row);
  }

  /// <summary>Whatever was taken goes back to what the database says, and everybody to where they were.</summary>
  internal void Undo(Func<ulong, string, GameSession> read) {
    foreach (var match in Taken) Leave(match);
    List<ulong> back = [.. _awake.TakenIds];
    _awake.Undo(read);
    foreach (var id in back) {
      if (Look(id) is { } match) Enter(match);
    }
    foreach (var (id, audience) in _audiences) Look(id)?.Reconnect(audience);
    _audiences.Clear();
  }

  /// <summary>The same for a single one, while the others go on.</summary>
  internal void Undo(ulong id, Func<ulong, string, GameSession> read, Audience audience) {
    Look(id)?.ForgetViewers();
    if (_awake.Undo(id, read) is not { } match) return;
    match.Viewers = _viewers;
    match.Reconnect(audience);
  }

  // The match begins -------------------------------------------------------------------------------------------------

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
    if (Knows(match.Id) || !_awake.TryAdd(match.Id, match)) throw new InvalidOperationException("duplicate game");
    Enter(match);
    match.Clock!.Begin(match.Game.CurrentPlayer, now);
    foreach (var (player, seat) in match.Seats) {
      if (online.TryGetValue(seat.Account, out var connection)) match.Join(player, connection);
      else match.LookAway(player);
    }
    var (people, size) = (match.Game.Players.Count, match.Game.Grid.Size);
    Console.WriteLine($"Created game {match.Id} with {people} players on a {size}x{size} world");
  }
}
