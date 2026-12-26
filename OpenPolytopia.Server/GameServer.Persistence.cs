namespace OpenPolytopia.Server;

using System.Text.Json;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

public partial class GameServer {
  private readonly ServerStore _store;
  private static readonly JsonSerializerOptions _json = new() { IncludeFields = true };
  private readonly List<Action> _outbox = [];
  /// <summary>The only thing that doesn't belong to a lobby or to a match, as the database has it.</summary>
  private string? _savedServer;
  private readonly Dictionary<uint, string> _pendingRenames = new();
  private readonly Dictionary<uint, (Kit Kit, long ChangedAt)> _pendingKits = new();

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
  private void Save() {
    var finishedAt = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
    var over = _gameManager.Sessions.Where(s => s.Game.Over).ToArray();
    foreach (var session in over) _gameManager.RemoveGame(session.Id);
    if (OnForgotten != null) {
      foreach (var id in _lobbyManager.Rows.Forgotten(Write)) OnForgotten($"lobby {id}");
      foreach (var id in _gameManager.Rows.Forgotten(Write)) OnForgotten($"game {id}");
    }

    var server = JsonSerializer.Serialize(new SavedServer(2, _lobbyManager.LastId, _box), _json);
    var changes = new StateChanges {
      Server = server == _savedServer ? null : server,
      Lobbies = _lobbyManager.Rows.Changes(Write),
      Games = _gameManager.Rows.Changes(Write),
      Renames = _pendingRenames,
      Kits = _pendingKits,
      // The recording of a finished match has a place of its own.
      CompletedGames = [.. over.Select(s => new ArchivedGame(s.Id,
        JsonSerializer.Serialize(SaveSession(s) with { Recording = null }, _json), [.. s.Accounts.Values]))],
      CompletedMatches = [.. over.Select(s => s.BuildCompletedMatchRecord(finishedAt))]
    };
    if (!changes.IsEmpty) _store.SaveState(changes);
    _savedServer = server;
    _lobbyManager.Rows.Commit(changes.Lobbies);
    _gameManager.Rows.Commit(changes.Games);
  }

  /// <summary>Forgets whatever has happened since the last time that everything was saved.</summary>
  private void Undo() {
    _lobbyManager.Undo(Read<SavedServer>(_savedServer!).NextLobbyId, Read<LobbyData>);
    _gameManager.Rows.Undo(row => RestoreSession(Read<SavedSession>(row)));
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

  /// <summary>
  /// The match that somebody is talking about. Only whoever plays in it takes it: what was taken goes back to its row when something goes wrong,
  /// and nobody else may do that to a match.
  /// </summary>
  private GameSession? FindSession(ulong id, uint accountId) {
    if (_gameManager.Look(id) is { } active) return active.PlayerIdOfAccount(accountId) == 0 ? active : _gameManager[id];
    if (_store.LoadCompletedGame(id, accountId) is not { } json) return null;
    var session = RestoreSession(Read<SavedSession>(json));
    return session.Game.Over ? session : throw new InvalidDataException("Archived game is still active");
  }

  /// <summary>
  /// Everything that happens on the server goes through here, one thing at a time: what it changes is saved, and only then
  /// anybody hears about it. If something goes wrong, nothing has happened.
  /// </summary>
  private async Task WithStateAsync(Func<Task> action) {
    if (_cts.IsCancellationRequested) return;
    await _stateLock.WaitAsync();
    if (_cts.IsCancellationRequested) { _stateLock.Release(); return; }
    var committed = false;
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
      ProcessTimers(now);
      await action();
      SynchronizeClocks(_timeProvider.GetUtcNow());
      Save();
      committed = true;
      foreach (var send in _outbox) send();
    }
    catch {
      if (committed) throw;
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
    finally {
      _outbox.Clear();
      _pendingRenames.Clear();
      _pendingKits.Clear();
      _stateLock.Release();
    }
  }

  private static void RestoreDict<TKey, TVal>(Dictionary<TKey, TVal> target, Dictionary<TKey, TVal> snapshot)
    where TKey : notnull {
    target.Clear();
    foreach (var (k, v) in snapshot) target[k] = v;
  }
  private void Kick(uint connection) => _outbox.Add(() => _server.Kick(connection));
  private void Broadcast(IPacket packet) => BroadcastTo(_authenticated.Keys, packet);
  private void SendTo(uint connection, IPacket packet) => BroadcastTo([connection], packet);
  private void SendFrame(uint connection, byte[] frame) => _outbox.Add(() => _server.SendTo(connection, frame));
  private void BroadcastTo(IEnumerable<uint> connections, IPacket packet) {
    var recipients = connections.ToArray();
    var frame = PacketProtocol.FramePacket(packet);
    _outbox.Add(() => { foreach (var recipient in recipients) _server.SendTo(recipient, frame); });
  }
}
