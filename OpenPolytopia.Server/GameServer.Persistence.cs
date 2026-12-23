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
  private string? _savedState;
  private readonly Dictionary<uint, string> _pendingRenames = new();

  private sealed record SavedSession(ulong Id, GameSnapshot Game, Dictionary<int, uint> Accounts,
    Dictionary<int, string> Names, TurnClockState? Clock, List<OldReplayFrame>? ReplayFrames = null,
    byte[]? Recording = null);
  private sealed record SavedServer(int Version, ulong NextLobbyId, List<LobbyData> Lobbies, List<SavedSession> Games);

  private static SavedSession SaveSession(GameSession s) => new(s.Id, s.Game.ToSnapshot(), new(s.Accounts), new(s.Names),
    s.Clock?.ToSnapshot(), Recording: s.Recording);
  private string CaptureState(bool includeCompleted = true) => JsonSerializer.Serialize(new SavedServer(2,
    _lobbyManager.LastId, [.. _lobbyManager.Lobbies],
    [.. _gameManager.Sessions.Where(s => includeCompleted || !s.Game.Over).Select(SaveSession)]), _json);

  private void RestoreState(string? json) {
    if (json == null) return;
    var state = JsonSerializer.Deserialize<SavedServer>(json, _json) ?? throw new InvalidDataException("Empty server state");
    if (state.Version is not (1 or 2)) throw new InvalidDataException("Unsupported server state version");
    var nextLobbies = new LobbyManager();
    nextLobbies.Restore(state.NextLobbyId, state.Lobbies);
    var nextGames = new GameManager();
    foreach (var saved in state.Games) nextGames.Restore(RestoreSession(saved, state.Version == 1));
    _lobbyManager = nextLobbies;
    _gameManager = nextGames;
    _savedState = state.Version == 1 ? CaptureState() : json;
  }

  private GameSession RestoreSession(SavedSession saved, bool legacy = false) {
    var troops = new TroopManager(saved.Game.GridSize);
    troops.RegisterTroops(_gameData.TroopsSerializedData);
    var game = Game.Restore(saved.Game, troops, _gameData.Tribes, _gameData.Buildings, _gameData.TechTreeDefinition);
    var session = new GameSession(saved.Id, game, saved.Accounts, saved.Names);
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

  private GameSession? FindSession(ulong id, uint accountId) {
    if (_gameManager[id] is { } active) return active;
    if (_store.LoadCompletedGame(id, accountId) is not { } json) return null;
    var saved = JsonSerializer.Deserialize<SavedSession>(json, _json) ?? throw new InvalidDataException("Empty completed game");
    var session = RestoreSession(saved);
    return session.Game.Over ? session : throw new InvalidDataException("Archived game is still active");
  }

  private async Task WithStateAsync(Func<Task> action, bool stateMayChange = true) {
    if (_cts.IsCancellationRequested) return;
    await _stateLock.WaitAsync();
    if (_cts.IsCancellationRequested) { _stateLock.Release(); return; }
    string? before = null;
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
      before = _savedState ??= CaptureState();
      var now = _timeProvider.GetUtcNow();
      var changes = stateMayChange || _lobbyManager.Lobbies.Any(l => l.Starting) ||
        _gameManager.Sessions.Any(s => !s.Game.Over && s.Clock?.Mode == TurnTimerMode.Live && s.Clock.IsExpired(now));
      EvictUnauthenticated(now);
      ProcessTimers(now);
      await action();
      SynchronizeClocks(_timeProvider.GetUtcNow());
      var finishedAt = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
      var completedSessions = _gameManager.Sessions.Where(s => s.Game.Over).ToArray();
      var completed = completedSessions.Select(s =>
        // The recording of a finished match has a place of its own.
        new ArchivedGame(s.Id, JsonSerializer.Serialize(SaveSession(s) with { Recording = null }, _json),
          s.Accounts.Values.ToArray())).ToArray();
      var completedMatches = completedSessions.Select(s => s.BuildCompletedMatchRecord(finishedAt)).ToArray();
      var after = changes || completed.Length != 0 ? CaptureState(false) : before;
      if (after != before || _pendingRenames.Count != 0 || completed.Length != 0)
        _store.SaveState(after, _pendingRenames, completed, completedMatches);
      _savedState = after;
      committed = true;
      foreach (var game in completed) _gameManager.RemoveGame(game.Id);
      foreach (var send in _outbox) send();
    }
    catch {
      if (committed) throw;
      try { RestoreState(before); }
      catch { Stop(); throw; }
      RestoreDict(_authenticated, accounts);
      RestoreDict(_sessionTokens, tokens);
      RestoreDict(_playerNames, names);
      RestoreDict(_unauthenticatedSince, unauthenticated);
      foreach (var (id, connections) in attachments)
        foreach (var (playerId, connectionId) in connections)
          _gameManager[id]!.Join(_gameManager[id]!.Accounts[playerId], connectionId);
      foreach (var (id, connIds) in spectators)
        if (_gameManager[id] is { } restored)
          foreach (var connId in connIds) restored.AddSpectator(connId);
      throw;
    }
    finally {
      _outbox.Clear();
      _pendingRenames.Clear();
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
  private void BroadcastTo(IEnumerable<uint> connections, IPacket packet) {
    var recipients = connections.ToArray();
    var frame = PacketProtocol.FramePacket(packet);
    _outbox.Add(() => { foreach (var recipient in recipients) _server.SendTo(recipient, frame); });
  }
}
