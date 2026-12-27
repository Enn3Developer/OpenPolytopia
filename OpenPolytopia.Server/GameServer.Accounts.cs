namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

public partial class GameServer {
  private readonly Dictionary<uint, uint> _authenticated = new();
  private readonly Dictionary<uint, string> _sessionTokens = new();
  private readonly Dictionary<string, Queue<DateTimeOffset>> _loginAttempts = new();
  private readonly object _loginLock = new();
  private readonly SemaphoreSlim _passwordWorkers = new(2, 2);

  private async Task<(AuthResult? Result, bool Retryable)> CheckCredentialsAsync(NetworkConnection c, IPacket packet) {
    await _room.EnterAsync(_cts.Token);
    try {
      if (_authenticated.TryGetValue(c.Id, out var id))
        return (new AuthResult(new Account { Id = id, Username = "", DisplayName = _playerNames[c.Id] },
          _sessionTokens[c.Id]), false);
    }
    finally { _room.Leave(); }
    if (!TryAllowLogin(c.RemoteAddress)) return (null, true);
    if (packet is ResumeSessionPacket resume)
      return (_store.Resume(resume.Token) is { } account ? new AuthResult(account, resume.Token) : null, false);
    if (!await _passwordWorkers.WaitAsync(0)) return (null, true);
    try {
      return (await Task.Run(() => packet switch {
        RegisterAccountPacket r => _store.Register(r.Username, r.Password),
        LoginPacket l => _store.Login(l.Username, l.Password),
        _ => null
      }), false);
    }
    catch (ArgumentException) { return (null, false); }
    finally { _passwordWorkers.Release(); }
  }

  private bool TryAllowLogin(string peer) {
    var now = DateTimeOffset.UtcNow;
    lock (_loginLock) {
      foreach (var key in _loginAttempts.Keys.ToArray()) {
        var queue = _loginAttempts[key];
        while (queue.TryPeek(out var time) && now - time >= TimeSpan.FromMinutes(1)) queue.Dequeue();
        if (queue.Count == 0) _loginAttempts.Remove(key);
      }
      if (!_loginAttempts.TryGetValue(peer, out var attempts)) {
        // Whoever comes from everywhere at once must not keep the others out: the one that hasn't tried for the longest time is forgotten.
        if (_loginAttempts.Count >= 4096) _loginAttempts.Remove(_loginAttempts.MinBy(other => other.Value.Peek()).Key);
        _loginAttempts[peer] = attempts = new();
      }
      if (attempts.Count >= 60) return false;
      attempts.Enqueue(now);
      return true;
    }
  }

  private uint AccountId(NetworkConnection connection) => _authenticated.GetValueOrDefault(connection.Id);
  private void SendAuthOk(uint connId, uint playerId, string name, string token) {
    var (kit, changedAt) = KitOf(playerId);
    SendTo(connId, new AuthenticationPacket { Ok = true, PlayerId = playerId, Name = name, Token = token, Kit = kit, KitChangedAt = changedAt });
  }

  /// <summary>What the pieces of somebody look like. Those who have just been painted aren't in the database yet.</summary>
  private (Kit Kit, long ChangedAt) KitOf(uint accountId) => Now.Kits.TryGetValue(accountId, out var painted) ? painted : _store.GetKit(accountId);

  /// <summary>Somebody has painted their pieces: at the tables where they sit and in the matches that they play, everybody sees it.</summary>
  private void ManageSetKit(NetworkConnection c, SetKitPacket p) {
    var accountId = AccountId(c);
    var known = KitOf(accountId);
    // An older set, from a computer that hasn't been here for a while, or something that nobody can paint.
    if (!p.Kit.IsValid || p.ChangedAt <= known.ChangedAt || p.ChangedAt > _timeProvider.GetUtcNow().AddDays(1).ToUnixTimeMilliseconds()) return;
    var kit = _store.WithoutLocked(accountId, p.Kit);
    // Whoever plays with what was in a box has opened it, even if the line was down when they did.
    foreach (var tribe in Enum.GetValues<TribeType>()) if (kit.IsSpecial(tribe) && !known.Kit.IsSpecial(tribe)) _store.OpenBox(accountId, tribe);
    Now.Kits[accountId] = (kit, p.ChangedAt);
    foreach (var lobby in _lobbyManager.Repaint(accountId, kit)) BroadcastLobby(lobby);
    // In a match the others hear about it with the next thing that happens there.
    _gameManager.Repaint(accountId, kit);
  }
  private void DetachConnection(uint connectionId) {
    _unauthenticatedSince.Remove(connectionId);
    _thrown.TryRemove(connectionId, out _);
    _owners.Remove(connectionId);
    _advised.TryRemove(connectionId, out _);
    var known = _authenticated.Remove(connectionId, out var accountId);
    _playerNames.Remove(connectionId);
    _sessionTokens.Remove(connectionId);
    _gameManager.Disconnect(connectionId);
    if (known) BroadcastPresence(accountId);
  }
  private GameActionResult ResolveMember(NetworkConnection c, ulong gameId, out GameSession? session, out int playerId) {
    session = FindSession(gameId, AccountId(c));
    playerId = session?.PlayerIdOfAccount(AccountId(c)) ?? 0;
    return session == null ? GameActionResult.GameNotFound
      : playerId == 0 ? GameActionResult.NotInGame : GameActionResult.Ok;
  }

  private void RegisterAccountHandlers() {
    _dispatcher.Register<SetKitPacket>(ManageSetKit);
    _dispatcher.Register<LogoutPacket>((c, _) => {
      if (_sessionTokens.Remove(c.Id, out var token)) _store.Logout(token);
      DetachConnection(c.Id);
      if (c.Connected) _unauthenticatedSince[c.Id] = _timeProvider.GetUtcNow();
      SendTo(c.Id, new AuthenticationPacket());
    });
    _dispatcher.Register<GetMyGamesPacket>((c, _) => SendTo(c.Id, new MyGamesPacket {
      GameIds = [.. _gameManager.FindByAccount(AccountId(c)).Select(s => s.Id)
        .Concat(_store.CompletedGameIds(AccountId(c))).Distinct()],
      Games = [.. _gameManager.FindByAccount(AccountId(c)).Where(s => !s.Game.Over).Select(Describe)],
      ServerUnixMilliseconds = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds(),
    }));
    AtTable<LeaveGamePacket>(p => p.GameId, (c, p) => {
      var result = ResolveMember(c, p.GameId, out var session, out _);
      if (result == GameActionResult.Ok) session!.RemoveConnection(c.Id);
      SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
    });
  }

  private void Authenticate(NetworkConnection c, Func<AuthResult?> authenticate, bool retryable = false) {
    if (!c.Connected) return;
    if (_authenticated.TryGetValue(c.Id, out var existing)) {
      SendAuthOk(c.Id, existing, _playerNames[c.Id], _sessionTokens[c.Id]);
      return;
    }
    AuthResult? result = null;
    try { result = authenticate(); }
    catch (ArgumentException) { }
    if (!c.Connected) return;
    if (result == null) SendTo(c.Id, new AuthenticationPacket { Retryable = retryable });
    else {
      foreach (var prev in _authenticated.Where(p => p.Value == result.Account.Id).Select(p => p.Key).ToArray()) {
        SendTo(prev, new ElsewherePacket());
        DetachConnection(prev);
        Kick(prev);
      }
      _unauthenticatedSince.Remove(c.Id);
      _authenticated[c.Id] = result.Account.Id;
      _playerNames[c.Id] = result.Account.DisplayName;
      _sessionTokens[c.Id] = result.Token;
      SendAuthOk(c.Id, result.Account.Id, result.Account.DisplayName, result.Token);
      BroadcastPresence(result.Account.Id);
    }
  }

  private static MyGameInfo Describe(GameSession session) => new() {
    GameId = session.Id,
    Name = session.Name,
    Turn = session.Game.Turn,
    WorldSize = session.Game.Grid.Size,
    GameMode = (uint)session.Game.Settings.Mode,
    MapType = (uint)session.Game.Settings.MapType,
    TimerMode = (uint)(session.Clock?.Mode ?? TurnTimerMode.Daily),
    CurrentPlayer = (uint)session.Game.CurrentPlayer,
    DeadlineUnixMilliseconds = session.Clock?.DeadlineUtc?.ToUnixTimeMilliseconds() ?? 0,
    Players = [.. session.Game.Players.Select(player => new GamePlayerInfo {
      PlayerId = (uint)player.Id,
      AccountId = session.Accounts.GetValueOrDefault(player.Id),
      Name = session.Names.GetValueOrDefault(player.Id, ""),
      Tribe = (uint)player.Tribe,
      TeamId = player.TeamId,
      Alive = player.Alive,
      IsBot = player.BotDifficulty > 0,
      Paint = session.Paints.GetValueOrDefault(player.Id),
      Kit = session.Kits.GetValueOrDefault(player.Id),
    })],
  };
}
