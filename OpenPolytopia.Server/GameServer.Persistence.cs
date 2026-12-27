namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

public partial class GameServer {
  private readonly ServerStore _store;
  private static readonly JsonSerializerOptions _json = new() { IncludeFields = true };
  /// <summary>The only thing that doesn't belong to a lobby or to a match, as the database has it.</summary>
  private string? _savedServer;

  /// <summary>
  /// Something that happens on the server: who hears about it, and what has to be written down before they do. When anything goes wrong it has
  /// never happened.
  /// </summary>
  private sealed class Deed {
    /// <summary>The match that it's about, if it isn't about anything else.</summary>
    public ulong? Table { get; init; }
    /// <summary>Whether somebody has taken that match to change it.</summary>
    public bool IsTaken { get; set; }
    public List<Action> Outbox { get; } = [];
    public Dictionary<uint, string> Renames { get; } = [];
    public Dictionary<uint, (Kit Kit, long ChangedAt)> Kits { get; } = [];
  }

  /// <summary>Several things can happen at the same time, at different tables: each has its own.</summary>
  private readonly AsyncLocal<Deed?> _deed = new();
  private Deed Now => _deed.Value ?? throw new InvalidOperationException("Nothing is happening");

  /// <summary>Longer than this nothing should ever take.</summary>
  private static readonly TimeSpan SLOW = TimeSpan.FromMilliseconds(250);

  private readonly Room _room = new();
  /// <summary>One thing at a time at every table.</summary>
  private readonly ConcurrentDictionary<ulong, SemaphoreSlim> _tables = new();
  internal int TablesInUse => _tables.Count;
  /// <summary>
  /// Where people look things up that don't change any match: one after the other, but nobody at a table has to wait for them. No match has this
  /// number.
  /// </summary>
  private const ulong READING_CORNER = 0;

  private sealed record SavedSession(ulong Id, GameSnapshot Game, Dictionary<int, uint> Accounts,
    Dictionary<int, string> Names, TurnClockState? Clock, List<OldReplayFrame>? ReplayFrames = null,
    byte[]? Recording = null, string? Name = null, int? Day = null, Dictionary<int, byte>? Paints = null, Dictionary<int, Kit>? Kits = null,
    Dictionary<uint, string>? CityNames = null);
  private sealed record SavedServer(int Version, ulong NextLobbyId, int Box = 0);

  /// <summary>
  /// Gets told about lobbies and matches that have changed without anybody saving them. Looking for them costs as much as
  /// saving everything at every move, so nobody looks unless somebody wants to know: the tests do.
  /// </summary>
  public Action<string>? OnForgotten { get; init; }

  private static SavedSession SaveSession(GameSession s) => new(s.Id, s.Game.ToSnapshot(), new(s.Accounts), new(s.Names),
    s.Clock?.ToSnapshot(), Recording: s.Recording, Name: s.Name, Day: s.Day, Paints: new(s.Paints), Kits: new(s.Kits), CityNames: new(s.CityNames));
  private static string Write(GameSession session) => JsonSerializer.Serialize(SaveSession(session), _json);
  private static string Write(LobbyData lobby) => JsonSerializer.Serialize(lobby, _json);
  private static T Read<T>(string row) => JsonSerializer.Deserialize<T>(row, _json) ?? throw new InvalidDataException("Empty saved state");

  private void RestoreState() {
    var stored = _store.LoadState();
    if (stored.Server == null) return;
    var server = Read<SavedServer>(stored.Server);
    if (server.Version is not (1 or 2)) throw new InvalidDataException("Unsupported server state version");
    if (server.Box != 0) _box = server.Box;
    _lobbyManager.Restore(server.NextLobbyId, stored.Lobbies.Values.Select(Read<LobbyData>));
    foreach (var (id, row) in stored.Games) {
      try {
        var saved = Read<SavedSession>(row);
        // The ones of 0.3 don't have a name yet.
        _gameManager.Restore(RestoreSession(saved with { Name = saved.Name ?? _lobbyManager.NewName() }, server.Version == 1));
      }
      // One match that can't be read must not keep everybody else out. It stays where it is, as it is: nobody writes over it.
      catch (Exception e) {
        Console.Error.WriteLine($"Match {id} can't be read, and nobody can play it for now: {e}");
      }
    }
    _savedServer = stored.Server;
    _lobbyManager.Rows.Load(stored.Lobbies);
    _gameManager.Rows.Load(stored.Games);
  }

  /// <summary>
  /// Writes whatever is different from what the database says, and nothing else. It goes in all together: if the server dies
  /// half way through, it's as if the last action had never been.
  /// </summary>
  private async Task SaveAsync() {
    var over = _gameManager.Sessions.Where(s => s.Game.Over).ToArray();
    foreach (var session in over) _gameManager.RemoveGame(session.Id);
    if (OnForgotten != null) {
      foreach (var id in _lobbyManager.Rows.Forgotten(Write)) OnForgotten($"lobby {id}");
      foreach (var id in _gameManager.Rows.Forgotten(Write)) OnForgotten($"game {id}");
    }

    var server = JsonSerializer.Serialize(new SavedServer(2, _lobbyManager.LastId, _box), _json);
    var changes = Archive(over) with {
      Server = server == _savedServer ? null : server,
      Lobbies = _lobbyManager.Rows.Changes(Write),
      Games = _gameManager.Rows.Changes(Write),
      Renames = Now.Renames,
      Kits = Now.Kits
    };
    if (!changes.IsEmpty) await _store.SaveStateAsync(changes);
    _savedServer = server;
    _lobbyManager.Rows.Commit(changes.Lobbies);
    _gameManager.Rows.Commit(changes.Games);
  }

  /// <summary>This version may tell the same things in other words than the one before.</summary>
  private async Task WriteBackAsync() {
    _deed.Value = new Deed();
    await SaveAsync();
  }

  /// <summary>The same for a single match, while the others go on.</summary>
  private async Task SaveTableAsync(ulong id) {
    if (_gameManager.Look(id) is not { } session || (!Now.IsTaken && OnForgotten == null)) return;
    var row = session.Game.Over ? null : Write(session);
    if (row == _gameManager.Rows.RowOf(id)) return;
    if (!Now.IsTaken) {
      OnForgotten!($"game {id}");
      return;
    }
    await _store.SaveStateAsync(Archive(row == null ? [session] : []) with { Games = new() { [id] = row } });
    _gameManager.Rows.Commit(id, row);
  }

  /// <summary>What is left of matches that are over. The recording has a place of its own.</summary>
  private StateChanges Archive(IReadOnlyCollection<GameSession> over) {
    var finishedAt = over.Count == 0 ? 0 : _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
    return new StateChanges {
      CompletedGames = [.. over.Select(s => new ArchivedGame(s.Id, JsonSerializer.Serialize(SaveSession(s) with { Recording = null }, _json), [.. s.Accounts.Values]))],
      CompletedMatches = [.. over.Select(s => s.BuildCompletedMatchRecord(finishedAt))]
    };
  }

  /// <summary>Forgets whatever has happened since the last time that everything was saved.</summary>
  private void Undo() {
    _lobbyManager.Undo(Read<SavedServer>(_savedServer!).NextLobbyId, Read<LobbyData>);
    _gameManager.Rows.Undo(Restore);
  }

  private GameSession RestoreSession(SavedSession saved, bool legacy = false) {
    var troops = new TroopManager(saved.Game.GridSize);
    troops.RegisterTroops(_gameData.TroopsSerializedData);
    var game = Game.Restore(saved.Game, troops, _gameData.Tribes, _gameData.Buildings, _gameData.TechTreeDefinition);
    var session = new GameSession(saved.Id, game, saved.Accounts, saved.Names, saved.Paints, saved.Kits, saved.CityNames) { Name = saved.Name ?? "", Day = saved.Day };
    session.ResumeRecording(saved.Recording, saved.ReplayFrames);
    if (saved.Clock != null) session.Clock = TurnClock.FromSnapshot(saved.Clock);
    else if (!game.Over) {
      if (!legacy) throw new InvalidDataException("Missing saved turn clock");
      session.Clock = new TurnClock(TurnTimerMode.Daily, game.Players.Select(p => p.Id));
      session.Clock.Begin(game.CurrentPlayer, _timeProvider.GetUtcNow());
    }
    foreach (var id in session.ConnectionIds.ToArray()) session.RemoveConnection(id);
    return session;
  }

  /// <summary>Takes a match, to change it or not. At its own table that is the only one that there is.</summary>
  private GameSession? Take(ulong id) {
    if (Now.Table is not { } table) return _gameManager[id];
    if (table != id) throw new InvalidOperationException($"Somebody at table {table} has tried to change match {id}");
    Now.IsTaken = true;
    return _gameManager.Look(id);
  }

  /// <summary>
  /// The match that somebody is talking about. Only whoever plays in it takes it: what was taken goes back to its row when something goes wrong,
  /// and nobody else may do that to a match.
  /// </summary>
  private GameSession? FindSession(ulong id, uint accountId) {
    if (_gameManager.Look(id) is { } active) return active.PlayerIdOfAccount(accountId) == 0 ? active : Take(id);
    if (_store.LoadCompletedGame(id, accountId) is not { } json) return null;
    var session = RestoreSession(Read<SavedSession>(json));
    return session.Game.Over ? session : throw new InvalidDataException("Archived game is still active");
  }

  /// <summary>
  /// Something that happens in a match, and doesn't touch anything else: the other matches go on in the meantime. At the same table it's one thing
  /// at a time. What it changes is saved, and only then anybody hears about it; if something goes wrong, nothing has happened.
  /// </summary>
  private async Task AtTableAsync(ulong id, string what, Func<Task> action) {
    if (_cts.IsCancellationRequested) return;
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

  /// <summary>Whoever looks for the reason why a match was slow finds out here whether it was the server, and what it was doing.</summary>
  private static void Complain(string what, long asked, long begun) {
    var (all, waited) = (Stopwatch.GetElapsedTime(asked), Stopwatch.GetElapsedTime(asked, begun));
    if (all > SLOW) Console.WriteLine($"Slow: {what} took {all.TotalMilliseconds:F0} ms, and {waited.TotalMilliseconds:F0} of them were waiting for somebody else");
  }

  private async Task ActAsync(ulong id, Func<Task> action) {
    if (_cts.IsCancellationRequested) return;
    var deed = _deed.Value = new Deed { Table = id };
    var before = _gameManager.Look(id);
    var (players, spectators) = (before?.Connections.ToArray() ?? [], before?.SpectatorConnections.ToArray() ?? []);
    try {
      var now = _timeProvider.GetUtcNow();
      if (before != null) ProcessTimer(before, now);
      await action();
      now = _timeProvider.GetUtcNow();
      if (_gameManager.Look(id) is { } after) SynchronizeClock(after, now);
      await SaveTableAsync(id);
    }
    catch {
      try {
        var match = deed.IsTaken ? _gameManager.Rows.Undo(id, Restore) : _gameManager.Look(id);
        match?.Reconnect(players, spectators);
      }
      catch { Stop(); throw; }
      throw;
    }
    foreach (var send in deed.Outbox) send();
  }

  private GameSession Restore(string row) => RestoreSession(Read<SavedSession>(row));

  /// <summary>
  /// Something that concerns everybody: who is there, and which tables there are. It happens alone, when nobody is busy at any of them. What it
  /// changes is saved, and only then anybody hears about it; if something goes wrong, nothing has happened.
  /// </summary>
  private async Task WithStateAsync(string what, Func<Task> action) {
    if (_cts.IsCancellationRequested) return;
    var asked = Stopwatch.GetTimestamp();
    await _room.EnterAloneAsync();
    var begun = Stopwatch.GetTimestamp();
    try {
      if (_cts.IsCancellationRequested) return;
      var deed = _deed.Value = new Deed();
      var names = new Dictionary<uint, string>(_playerNames);
      var accounts = new Dictionary<uint, uint>(_authenticated);
      var tokens = new Dictionary<uint, string>(_sessionTokens);
      var unauthenticated = new Dictionary<uint, DateTimeOffset>(_unauthenticatedSince);
      var attachments = _gameManager.Sessions.Where(s => s.Connections.Count != 0)
        .ToDictionary(s => s.Id, s => s.Connections.ToArray());
      var spectators = _gameManager.Sessions.Where(s => s.SpectatorConnections.Count != 0)
        .ToDictionary(s => s.Id, s => s.SpectatorConnections.ToArray());
      try {
        var now = _timeProvider.GetUtcNow();
        EvictUnauthenticated(now);
        await action();
        now = _timeProvider.GetUtcNow();
        foreach (var session in _gameManager.Sessions) SynchronizeClock(session, now);
        await SaveAsync();
      }
      catch {
        try { Undo(); }
        catch { Stop(); throw; }
        RestoreDict(_authenticated, accounts);
        RestoreDict(_sessionTokens, tokens);
        RestoreDict(_playerNames, names);
        RestoreDict(_unauthenticatedSince, unauthenticated);
        foreach (var session in _gameManager.Sessions)
          session.Reconnect(attachments.GetValueOrDefault(session.Id, []), spectators.GetValueOrDefault(session.Id, []));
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

  private static void RestoreDict<TKey, TVal>(Dictionary<TKey, TVal> target, Dictionary<TKey, TVal> snapshot)
    where TKey : notnull {
    target.Clear();
    foreach (var (k, v) in snapshot) target[k] = v;
  }
  private void Kick(uint connection) => Now.Outbox.Add(() => _server.Kick(connection));
  private void Broadcast(IPacket packet) => BroadcastTo(_authenticated.Keys, packet);
  private void SendTo(uint connection, IPacket packet) => BroadcastTo([connection], packet);
  private void SendFrame(uint connection, byte[] frame) => Now.Outbox.Add(() => _server.SendTo(connection, frame));
  private void BroadcastTo(IEnumerable<uint> connections, IPacket packet) {
    var recipients = connections.ToArray();
    var frame = PacketProtocol.FramePacket(packet);
    Now.Outbox.Add(() => { foreach (var recipient in recipients) _server.SendTo(recipient, frame); });
  }
}
