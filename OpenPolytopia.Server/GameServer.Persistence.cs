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
    /// <summary>Whether somebody has taken that match to change it.</summary>
    public bool IsTaken { get; set; }
    public List<Action> Outbox { get; } = [];
    public Dictionary<uint, string> Renames { get; } = [];
    public Dictionary<uint, (Kit Kit, long ChangedAt)> Kits { get; } = [];
  }

  /// <summary>Longer than this nothing should ever take.</summary>
  private static readonly TimeSpan SLOW = TimeSpan.FromMilliseconds(250);
  /// <summary>
  /// Where people look things up that don't change any match: one after the other, but nobody at a table has to wait for them. No match has this
  /// number.
  /// </summary>
  private const ulong READING_CORNER = 0;

  private readonly ServerStore _store;
  /// <summary>The only thing that doesn't belong to a lobby or to a match, as the database has it.</summary>
  private string? _savedServer;
  /// <summary>Several things can happen at the same time, at different tables: each has its own.</summary>
  private readonly AsyncLocal<DeedInProgress?> _deed = new();
  private readonly Room _room = new();
  /// <summary>One thing at a time at every table.</summary>
  private readonly ConcurrentDictionary<ulong, SemaphoreSlim> _tables = new();

  private DeedInProgress Deed => _deed.Value ?? throw new InvalidOperationException("Nothing is happening");
  internal int TablesInUse => _tables.Count;

  /// <summary>
  /// Gets told about lobbies and matches that have changed without anybody saving them. Looking for them costs as much as saving everything
  /// at every move, so nobody looks unless somebody wants to know: the tests do.
  /// </summary>
  public Action<string>? OnForgotten { get; init; }

  private static string Write(GameSession match) => Row.Write(SavedSession.Of(match));
  private static string Write(LobbyData lobby) => Row.Write(lobby);

  // When the server starts -------------------------------------------------------------------------------------------

  private void RestoreState() {
    var stored = _store.LoadState();
    if (stored.Server == null) return;
    var server = Row.Read<SavedServer>(stored.Server);
    if (server.Version is not (1 or 2)) throw new InvalidDataException("Unsupported server state version");
    if (server.Box != 0) _box = server.Box;
    _lobbyManager.Restore(server.NextLobbyId, stored.Lobbies.Values.Select(Row.Read<LobbyData>));
    foreach (var (id, row) in stored.Games) {
      try { _gameManager.Restore(Modernize(Row.Read<SavedSession>(row), hasClocks: server.Version > 1).Restore(_gameData)); }
      // One match that can't be read must not keep everybody else out. It stays where it is, as it is: nobody writes over it.
      catch (Exception e) { Console.Error.WriteLine($"Match {id} can't be read, and nobody can play it for now: {e}"); }
    }
    _savedServer = stored.Server;
    _lobbyManager.Rows.Load(stored.Lobbies);
    _gameManager.Rows.Load(stored.Games);
  }

  /// <summary>Gives the matches of old servers what they didn't have yet: a name, and somebody who looks at the clock.</summary>
  private SavedSession Modernize(SavedSession match, bool hasClocks) {
    match = match with { Name = match.Name ?? _lobbyManager.NewName() };
    if (hasClocks || match.Clock != null || match.Game.Over) return match;
    var clock = new TurnClock(TurnTimerMode.Daily, match.Game.Players.Select(player => player.Id));
    clock.Begin(match.Game.CurrentPlayer, Now);
    return match with { Clock = clock.ToSnapshot() };
  }

  /// <summary>This version may tell the same things in other words than the one before.</summary>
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
    var over = _gameManager.Sessions.Where(match => match.Game.Over).ToArray();
    foreach (var match in over) _gameManager.RemoveGame(match.Id);
    if (OnForgotten != null) {
      foreach (var id in _lobbyManager.Rows.Forgotten(Write)) OnForgotten($"lobby {id}");
      foreach (var id in _gameManager.Rows.Forgotten(Write)) OnForgotten($"game {id}");
    }

    var server = Row.Write(new SavedServer(2, _lobbyManager.LastId, _box));
    var changes = Archive(over) with {
      Server = server == _savedServer ? null : server,
      Lobbies = _lobbyManager.Rows.Changes(Write),
      Games = _gameManager.Rows.Changes(Write),
      Renames = Deed.Renames,
      Kits = Deed.Kits
    };
    if (!changes.IsEmpty) await _store.SaveStateAsync(changes);
    _savedServer = server;
    _lobbyManager.Rows.Commit(changes.Lobbies);
    _gameManager.Rows.Commit(changes.Games);
  }

  /// <summary>The same for a single match, while the others go on.</summary>
  private async Task SaveTableAsync(ulong id) {
    if (_gameManager.Look(id) is not { } match || (!Deed.IsTaken && OnForgotten == null)) return;
    var row = match.Game.Over ? null : Write(match);
    if (row == _gameManager.Rows.RowOf(id)) return;
    if (!Deed.IsTaken) {
      OnForgotten!($"game {id}");
      return;
    }
    await _store.SaveStateAsync((row == null ? Archive(match) : Archive()) with { Games = new() { [id] = row } });
    _gameManager.Rows.Commit(id, row);
  }

  /// <summary>What is left of matches that are over. The recording has a place of its own.</summary>
  private StateChanges Archive(params GameSession[] over) {
    var finishedAt = over.Length == 0 ? 0 : Now.ToUnixTimeMilliseconds();
    static ArchivedGame Keep(GameSession match) =>
      new(match.Id, Row.Write(SavedSession.Of(match) with { Recording = null }), [.. match.Seats.Values.Select(seat => seat.Account)]);
    return new StateChanges {
      CompletedGames = [.. over.Select(Keep)], CompletedMatches = [.. over.Select(match => Epilogue.Of(match, finishedAt))]
    };
  }

  /// <summary>Forgets whatever has happened since the last time that everything was saved.</summary>
  private void Undo() {
    _lobbyManager.Undo(Row.Read<SavedServer>(_savedServer!).NextLobbyId, Row.Read<LobbyData>);
    _gameManager.Rows.Undo(Restore);
  }

  private GameSession Restore(string row) => Row.Read<SavedSession>(row).Restore(_gameData);

  // Taking a match ---------------------------------------------------------------------------------------------------

  /// <summary>Takes a match, to change it or not. At its own table that is the only one that there is.</summary>
  internal GameSession? Take(ulong id) {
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
    var match = Restore(row);
    return match.Game.Over ? match : throw new InvalidDataException("Archived game is still active");
  }

  // Doing something --------------------------------------------------------------------------------------------------

  /// <summary>
  /// Something that happens in a match, and doesn't touch anything else: the other matches go on in the meantime. At the same table it's one thing
  /// at a time. What it changes is saved, and only then anybody hears about it; if something goes wrong, nothing has happened.
  /// </summary>
  private async Task AtTableAsync(ulong id, string what, Func<Task> action) {
    if (IsStopping) return;
    var asked = Stopwatch.GetTimestamp();
    await _room.EnterAsync();
    try {
      // Nobody opens a table for a match that isn't there: whoever asks for one only looks it up.
      var table = _tables.GetOrAdd(_gameManager.Look(id) == null ? READING_CORNER : id, _ => new SemaphoreSlim(1, 1));
      await table.WaitAsync();
      var begun = Stopwatch.GetTimestamp();
      try { await ActAsync(id, action); }
      finally {
        table.Release();
        Complain(what, asked, begun);
      }
    }
    finally { _room.Leave(); }
  }

  /// <inheritdoc cref="AtTableAsync(ulong, string, Func{Task})"/>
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
      try {
        var match = deed.IsTaken ? _gameManager.Rows.Undo(id, Restore) : _gameManager.Look(id);
        match?.Reconnect(audience ?? Audience.Nobody);
      }
      catch { Stop(); throw; }
      throw;
    }
    foreach (var send in deed.Outbox) send();
  }

  /// <summary>
  /// Something that concerns everybody: who is there, and which tables there are. It happens alone, when nobody is busy at any of them. What it
  /// changes is saved, and only then anybody hears about it; if something goes wrong, nothing has happened.
  /// </summary>
  private async Task WithStateAsync(string what, Func<Task> action) {
    if (IsStopping) return;
    var asked = Stopwatch.GetTimestamp();
    await _room.EnterAloneAsync();
    var begun = Stopwatch.GetTimestamp();
    try {
      if (IsStopping) return;
      var deed = _deed.Value = new DeedInProgress();
      var guests = _guests.Remember();
      var audiences = _gameManager.Sessions.Where(match => match.IsWatched).ToDictionary(match => match.Id, match => match.Audience);
      try {
        EvictStrangers(Now);
        await action();
        var now = Now;
        foreach (var match in _gameManager.Sessions) SynchronizeClock(match, now);
        await SaveAsync();
      }
      catch {
        try { Undo(); }
        catch { Stop(); throw; }
        _guests.Restore(guests);
        foreach (var match in _gameManager.Sessions) match.Reconnect(audiences.GetValueOrDefault(match.Id, Audience.Nobody));
        throw;
      }
      // Nobody is sitting at the ones that are over, and nobody is waiting to.
      foreach (var id in _tables.Keys.Where(id => id != READING_CORNER && !_gameManager.Rows.Contains(id))) _tables.TryRemove(id, out _);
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
