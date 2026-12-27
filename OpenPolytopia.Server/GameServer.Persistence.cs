namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using System.Diagnostics;
using OpenPolytopia.Common;

/// <summary>What happens on the server is written down before anybody hears about it, or else it hasn't happened.</summary>
public sealed partial class GameServer {
  /// <summary>
  /// Something that happens on the server: who hears about it, and what has to be written down before they do. When anything goes wrong it has
  /// never happened.
  /// </summary>
  private sealed class DeedInProgress {
    /// <summary>The match that it's about, if it isn't about anything else.</summary>
    public ulong? Table { get; init; }
    /// <summary>Whether it's about the tables that still need people, and nothing else.</summary>
    public bool IsInHall { get; init; }
    /// <summary>Whether somebody has taken that match to change it.</summary>
    public bool IsTaken { get; set; }
    public List<Action> Outbox { get; } = [];
    public Dictionary<uint, string> Renames { get; } = [];
    public Dictionary<uint, (Kit Kit, long ChangedAt)> Kits { get; } = [];
  }

  /// <summary>Where something happens, and who has to wait for it.</summary>
  /// <param name="Table">The match, if it's one.</param>
  /// <param name="Kind">What else it may be.</param>
  private readonly record struct Place(ulong Table, Place.Of Kind) {
    public enum Of : byte { Table, Hall, Room }

    /// <summary>Everybody else has to stop: it's about who is there, or about more than one match.</summary>
    public static readonly Place Room = new(0, Of.Room);
    /// <summary>Where the tables are that still need people. One thing at a time, but whoever plays doesn't notice anything.</summary>
    public static readonly Place Hall = new(0, Of.Hall);
    /// <inheritdoc cref="READING_CORNER"/>
    public static readonly Place Corner = At(READING_CORNER);
    /// <summary>A match, where it's one thing at a time as well.</summary>
    public static Place At(ulong match) => new(match, Of.Table);
  }

  /// <summary>Longer than this nothing should ever take.</summary>
  private static readonly TimeSpan SLOW = TimeSpan.FromMilliseconds(250);
  /// <summary>
  /// Where people look things up that don't change any match: one after the other, but nobody at a table has to wait for them. No match has this
  /// number.
  /// </summary>
  private const ulong READING_CORNER = 0;
  /// <summary>How many matches are written back together when the server starts.</summary>
  private const int MOST_AT_ONCE = 100;

  private readonly ServerStore _store;
  /// <summary>The only thing that doesn't belong to a lobby or to a match, as the database has it.</summary>
  private string? _savedServer;
  /// <summary>Several things can happen at the same time, at different tables: each has its own.</summary>
  private readonly AsyncLocal<DeedInProgress?> _deed = new();
  private readonly Room _room = new();
  /// <summary>One thing at a time in the hall, too, and in the corner.</summary>
  private readonly SemaphoreSlim _hall = new(1, 1), _corner = new(1, 1);
  /// <summary>One thing at a time at every table.</summary>
  private readonly ConcurrentDictionary<ulong, SemaphoreSlim> _tables = new();

  private DeedInProgress Deed => _deed.Value ?? throw new InvalidOperationException("Nothing is happening");
  internal int TablesInUse => _tables.Count;
  internal int MatchesAwake => _gameManager.Sessions.Count;
  internal int MatchesTaken => _gameManager.Taken.Count();

  /// <summary>
  /// Gets told about lobbies and matches that have changed without anybody saving them. Looking for them costs as much as saving everything
  /// at every move, so nobody looks unless somebody wants to know: the tests do.
  /// </summary>
  public Action<string>? OnForgotten { get; init; }

  private static string Write(GameSession match) => Row.Write(SavedSession.Of(match));
  private static string Write(LobbyData lobby) => Row.Write(lobby);

  // When the server starts -------------------------------------------------------------------------------------------

  private void RestoreState() {
    if (_store.State.LoadServer() is not { } saved) return;
    var server = Row.Read<SavedServer>(saved);
    if (server.Version is not (1 or 2)) throw new InvalidDataException("Unsupported server state version");
    if (server.Box != 0) _box = server.Box;
    var lobbies = _store.State.LoadLobbies();
    _lobbyManager.Restore(server.NextLobbyId, lobbies.Values.Select(Row.Read<LobbyData>));
    (_savedServer, var news) = (saved, new StateChanges());
    // One after the other: there may be thousands of them, and most of them go right back to sleep.
    foreach (var id in _store.State.LoadMatchIds()) {
      try { Restore(id, hasClocks: server.Version > 1, news); }
      // One match that can't be read must not keep everybody else out. It stays where it is, as it is: nobody writes over it.
      catch (Exception e) { Console.Error.WriteLine($"Match {id} can't be read, and nobody can play it for now: {e}"); }
      if (news.Games.Count < MOST_AT_ONCE) continue;
      _store.SaveState(news);
      news = new StateChanges();
    }
    _store.SaveState(news);
    _lobbyManager.Rows.Load(lobbies);
  }

  /// <summary>Gets a match ready for whoever comes back to it. This version may tell the same things in other words than the one before.</summary>
  private void Restore(ulong id, bool hasClocks, StateChanges news) {
    var row = _store.State.LoadMatch(id)!;
    var match = Modernize(Row.Read<SavedSession>(row), hasClocks).Restore(_gameData, _store.State.LoadRecording(id));
    var now = Write(match);
    if (now != row) news.Games[id] = now;
    if (match.TakePages() is { Count: > 0 } pages) news.Pages[id] = pages;
    _gameManager.Restore(match, now, isAsleep: CanSleep(match));
  }

  /// <summary>Gets a match that was asleep, with its row.</summary>
  private (string Row, GameSession Match)? Fetch(ulong id) => _store.State.LoadMatch(id) is { } row ? (row, Restore(id, row)) : null;

  /// <summary>Whether nothing happens at a match before somebody comes back. Whoever watches with a delay would see too much after that.</summary>
  private static bool CanSleep(GameSession match) => match is { IsWatched: false, IsSpectatorDelayed: false, Game.Over: false } &&
    match.Clock is not { Mode: TurnTimerMode.Live } && match.Game[match.Game.CurrentPlayer] is { BotDifficulty: 0 };

  /// <summary>Gives the matches of old servers what they didn't have yet: a name, and somebody who looks at the clock.</summary>
  private SavedSession Modernize(SavedSession match, bool hasClocks) {
    match = match with { Name = match.Name ?? _lobbyManager.NewName() };
    if (hasClocks || match.Clock != null || match.Game.Over) return match;
    var clock = new TurnClock(TurnTimerMode.Daily, match.Game.Players.Select(player => player.Id));
    clock.Begin(match.Game.CurrentPlayer, Now);
    return match with { Clock = clock.ToSnapshot() };
  }

  /// <summary>The same for the tables, and for what belongs to nobody in particular.</summary>
  private async Task WriteBackAsync() {
    _deed.Value = new DeedInProgress();
    await SaveAsync();
  }

  // Saving, and going back -------------------------------------------------------------------------------------------

  /// <summary>
  /// Writes whatever is different from what the database says, and nothing else. It goes in all together: if the server dies half way
  /// through, it's as if the last action had never been.
  /// </summary>
  private async Task SaveAsync() {
    var over = _gameManager.Taken.Where(match => match.Game.Over).ToArray();
    foreach (var match in over) _gameManager.RemoveGame(match.Id);
    if (OnForgotten != null) {
      foreach (var id in _gameManager.Forgotten(Write)) OnForgotten($"game {id}");
    }
    var pages = _gameManager.Taken.Select(match => (match.Id, Pages: match.TakePages())).Where(match => match.Pages.Count > 0);
    var games = _gameManager.Changes(Write);
    await SaveTablesAsync(Archive(over) with { Games = games, Pages = pages.ToDictionary(), Renames = Deed.Renames, Kits = Deed.Kits });
    _gameManager.Commit(games);
  }

  /// <summary>The same when nothing has happened but in the hall.</summary>
  /// <param name="besides">What else there is to write.</param>
  private async Task SaveTablesAsync(StateChanges besides) {
    if (OnForgotten != null) {
      foreach (var id in _lobbyManager.Rows.Forgotten(Write)) OnForgotten($"lobby {id}");
    }
    var server = Row.Write(new SavedServer(2, _lobbyManager.LastId, _box));
    var changes = besides with { Server = server == _savedServer ? null : server, Lobbies = _lobbyManager.Rows.Changes(Write) };
    if (!changes.IsEmpty) await _store.SaveStateAsync(changes);
    _savedServer = server;
    _lobbyManager.Rows.Commit(changes.Lobbies);
  }

  /// <summary>The same for a single match, while the others go on.</summary>
  private async Task SaveTableAsync(ulong id) {
    if (_gameManager.Look(id) is not { } match || (!Deed.IsTaken && OnForgotten == null)) return;
    var row = match.Game.Over ? null : Write(match);
    if (row == _gameManager.RowOf(id)) return;
    if (!Deed.IsTaken) {
      OnForgotten!($"game {id}");
      return;
    }
    await _store.SaveStateAsync(row == null
      ? Archive(match) with { Games = new() { [id] = null } }
      : new StateChanges { Games = new() { [id] = row }, Pages = new() { [id] = match.TakePages() } });
    _gameManager.Commit(id, row);
  }

  /// <summary>What is left of matches that are over. The recording has a place of its own.</summary>
  private StateChanges Archive(params GameSession[] over) {
    var finishedAt = over.Length == 0 ? 0 : Now.ToUnixTimeMilliseconds();
    static ArchivedGame Keep(GameSession match) =>
      new(match.Id, Write(match), [.. match.Seats.Values.Select(seat => seat.Account)]);
    return new StateChanges {
      CompletedGames = [.. over.Select(Keep)], CompletedMatches = [.. over.Select(match => Epilogue.Of(match, finishedAt))]
    };
  }

  /// <summary>Forgets whatever has happened since the last time that everything was saved.</summary>
  private void Undo() {
    UndoTables();
    _guests.Undo();
    _gameManager.Undo(RestoreAnyhow);
  }

  private void UndoTables() => _lobbyManager.Undo(Row.Read<SavedServer>(_savedServer!).NextLobbyId, Row.Read<LobbyData>);
  private GameSession Restore(ulong id, string row) => Row.Read<SavedSession>(row).Restore(_gameData, _store.State.LoadRecording(id));

  /// <summary>The same when there has to be a match in the end. It's worth more than its replay, which begins anew if nobody can read it.</summary>
  private GameSession RestoreAnyhow(ulong id, string row) {
    try { return Restore(id, row); }
    catch (Exception e) {
      Console.Error.WriteLine($"The recording of match {id} can't be read, and begins anew: {e.Message}");
      return Row.Read<SavedSession>(row).Restore(_gameData);
    }
  }

  // Taking a match ---------------------------------------------------------------------------------------------------

  /// <summary>Takes a match, to change it or not. At its own table that is the only one that there is.</summary>
  internal GameSession? Take(ulong id) {
    if (Deed.IsInHall) throw new InvalidOperationException($"Somebody in the hall has tried to change match {id}");
    if (Deed.Table is not { } table) return _gameManager[id];
    if (table != id) throw new InvalidOperationException($"Somebody at table {table} has tried to change match {id}");
    Deed.IsTaken = true;
    return _gameManager.Look(id);
  }

  /// <summary>
  /// The match that somebody is talking about. Only whoever plays in it takes it: what was taken goes back to its row when something goes wrong,
  /// and nobody else may do that to a match.
  /// </summary>
  private GameSession? FindSession(ulong id, uint account) {
    if (_gameManager.Look(id) is { } active) return active.PlayerIdOfAccount(account) == 0 ? active : Take(id);
    if (_store.Archive.Load(id, account) is not { } row) return null;
    var match = Row.Read<SavedSession>(row).Restore(_gameData);
    return match.Game.Over ? match : throw new InvalidDataException("Archived game is still active");
  }

  // Doing something --------------------------------------------------------------------------------------------------

  /// <summary>
  /// Something that happens in a match, and doesn't touch anything else: the other matches go on in the meantime. At the same table it's one thing
  /// at a time. What it changes is saved, and only then anybody hears about it; if something goes wrong, nothing has happened.
  /// </summary>
  /// <param name="id">The match.</param>
  /// <param name="what">What to call it when it was slow.</param>
  /// <param name="action">What happens.</param>
  /// <param name="mayWake">Whether the match wakes up for that if it's asleep. It does when nobody says anything.</param>
  private async Task AtTableAsync(ulong id, string what, Func<Task> action, Func<bool>? mayWake = null) {
    if (IsStopping) return;
    var asked = Stopwatch.GetTimestamp();
    await _room.EnterAsync();
    try {
      // Nobody opens a table for a match that isn't there: whoever asks for one only looks it up.
      var table = _tables.GetOrAdd(_gameManager.Knows(id) ? id : READING_CORNER, _ => new SemaphoreSlim(1, 1));
      await table.WaitAsync();
      var begun = Stopwatch.GetTimestamp();
      try {
        if (_gameManager.IsAsleep(id) && mayWake?.Invoke() != false) _gameManager.Wake(id);
        await ActAsync(id, action);
      }
      finally {
        table.Release();
        Complain(what, asked, begun);
      }
    }
    finally { _room.Leave(); }
  }

  /// <inheritdoc cref="AtTableAsync(ulong, string, Func{Task}, Func{bool})"/>
  internal Task AtTableAsync(ulong id, string what, Action action) => AtTableAsync(id, what, () => {
    action();
    return Task.CompletedTask;
  });

  private async Task ActAsync(ulong id, Func<Task> action) {
    if (IsStopping) return;
    var deed = _deed.Value = new DeedInProgress { Table = id };
    var before = _gameManager.Look(id);
    var audience = before?.Audience;
    try {
      if (before != null) ProcessTimer(before, Now);
      await action();
      if (_gameManager.Look(id) is { } after) SynchronizeClock(after, Now);
      await SaveTableAsync(id);
    }
    catch {
      TakeBack(() => {
        if (deed.IsTaken) _gameManager.Undo(id, RestoreAnyhow, audience ?? Audience.Nobody);
        else _gameManager.Look(id)?.Reconnect(audience ?? Audience.Nobody);
      });
      throw;
    }
    foreach (var send in deed.Outbox) send();
  }

  /// <summary>Makes something undone that has gone wrong. When not even that works there is no way to go on.</summary>
  private void TakeBack(Action undo) {
    try { undo(); }
    catch (Exception e) {
      GiveUp(e);
      throw;
    }
  }

  /// <summary>
  /// One after the other, while all the matches go on. The line is outside of the room: with all of them in there, whoever has to be alone would
  /// wait until the last one has had their turn, and everybody who plays would stand behind them.
  /// </summary>
  private async Task InLineAsync(SemaphoreSlim line, string what, Func<Task> act) {
    if (IsStopping) return;
    var asked = Stopwatch.GetTimestamp();
    var begun = asked;
    await line.WaitAsync();
    try {
      await _room.EnterAsync();
      begun = Stopwatch.GetTimestamp();
      try { await act(); }
      finally { _room.Leave(); }
    }
    finally {
      line.Release();
      Complain(what, asked, begun);
    }
  }

  /// <summary>Somebody only wants to look something up, see <see cref="READING_CORNER"/>.</summary>
  private Task InTheCornerAsync(string what, Func<Task> action) => InLineAsync(_corner, what, () => ActAsync(READING_CORNER, action));

  /// <summary>
  /// Something about the tables that still need people. What it changes is saved, and only then anybody hears about it; if something goes wrong,
  /// nothing has happened.
  /// </summary>
  internal Task InTheHallAsync(string what, Func<Task> action) => InLineAsync(_hall, what, async () => {
    if (IsStopping) return;
    var deed = _deed.Value = new DeedInProgress { IsInHall = true };
    try {
      await action();
      await SaveTablesAsync(new StateChanges());
    }
    catch {
      TakeBack(UndoTables);
      throw;
    }
    foreach (var send in deed.Outbox) send();
  });

  /// <inheritdoc cref="InTheHallAsync(string, Func{Task})"/>
  private Task InTheHallAsync(string what, Action action) => InTheHallAsync(what, () => {
    action();
    return Task.CompletedTask;
  });

  /// <summary>
  /// Something that concerns everybody: who is there, or more than one match. It happens alone, when nobody is busy anywhere. What it changes
  /// is saved, and only then anybody hears about it; if something goes wrong, nothing has happened.
  /// </summary>
  private async Task WithStateAsync(string what, Func<Task> action) {
    if (IsStopping) return;
    var asked = Stopwatch.GetTimestamp();
    await _room.EnterAloneAsync();
    var begun = Stopwatch.GetTimestamp();
    try {
      if (IsStopping) return;
      var deed = _deed.Value = new DeedInProgress();
      _guests.Begin();
      _gameManager.Begin();
      try {
        EvictStrangers(Now);
        await action();
        var now = Now;
        foreach (var match in _gameManager.Taken.ToList()) SynchronizeClock(match, now);
        await SaveAsync();
      }
      catch {
        TakeBack(Undo);
        throw;
      }
      foreach (var send in deed.Outbox) send();
    }
    finally {
      _room.LeaveAlone();
      Complain(what, asked, begun);
    }
  }

  /// <inheritdoc cref="WithStateAsync(string, Func{Task})"/>
  private Task WithStateAsync(string what, Action action) => WithStateAsync(what, () => {
    action();
    return Task.CompletedTask;
  });

  /// <summary>Whoever looks for the reason why a match was slow finds out here whether it was the server, and what it was doing.</summary>
  private static void Complain(string what, long asked, long begun) {
    var (all, waited) = (Stopwatch.GetElapsedTime(asked), Stopwatch.GetElapsedTime(asked, begun));
    if (all <= SLOW) return;
    var (total, wait) = (all.TotalMilliseconds, waited.TotalMilliseconds);
    Console.WriteLine($"Slow: {what} took {total:F0} ms, and {wait:F0} of them were waiting for somebody else");
  }
}
