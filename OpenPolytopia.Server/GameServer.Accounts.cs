namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Who somebody is, what they are called, and what their pieces look like.</summary>
public sealed partial class GameServer {
  /// <summary>How long somebody stands in line before they hear that the server is busy.</summary>
  private static readonly TimeSpan LONGEST_WAIT = TimeSpan.FromSeconds(15);
  /// <summary>How often somebody in line hears that nobody has forgotten them. With nobody at the other end they would hang up.</summary>
  private static readonly TimeSpan BETWEEN_NODS = TimeSpan.FromSeconds(2);

  private readonly Doorman _doorman = new();
  /// <summary>Working out a password keeps a whole processor busy for a moment. Whoever plays needs some of them, too.</summary>
  private readonly SemaphoreSlim _passwordWorkers = new(Math.Clamp(Environment.ProcessorCount / 2, 2, 8));

  private void RegisterAccountHandlers() {
    _dispatcher.Register<LogoutPacket>(ManageLogout);
    _dispatcher.Register<SetNamePacket>(ManageSetName);
    _dispatcher.Register<SetKitPacket>(ManageSetKit);
  }

  // Coming and going -------------------------------------------------------------------------------------------------

  /// <summary>Looks up who somebody says that they are. Without an answer they may try again right away, or with something else.</summary>
  private async Task<(AuthResult? Result, bool IsRetryable)> CheckCredentialsAsync(NetworkConnection c, IPacket packet) {
    await _room.EnterAsync(_cts.Token);
    // Somebody new would have an account by the time that they hear that there is no room, and their name would be gone.
    var (isKnown, isTooMany) = (_guests[c.Id].IsKnown, packet is RegisterAccountPacket && IsFull);
    _room.Leave();
    if (isKnown) return default;
    if (isTooMany || !_doorman.MayTry(c.RemoteAddress, Now)) return (null, true);
    if (packet is ResumeSessionPacket resume)
      return (_store.Accounts.Resume(resume.Token) is { } account ? new AuthResult(account, resume.Token) : null, false);
    if (!await StandInLineAsync(c.Id)) return (null, true);
    try {
      return (await Task.Run(() => packet switch {
        RegisterAccountPacket r => _store.Accounts.Register(r.Username, r.Password),
        LoginPacket l => _store.Accounts.Login(l.Username, l.Password),
        _ => null
      }), false);
    }
    catch (ArgumentException) { return default; }
    finally { _passwordWorkers.Release(); }
  }

  /// <summary>
  /// Waits until somebody has the time to look at a password. When a new version is out everybody comes at the same time, and nobody should
  /// have to press the button again and again. Returns whether it's their turn now.
  /// </summary>
  private async Task<bool> StandInLineAsync(uint connection) {
    var turn = _passwordWorkers.WaitAsync(LONGEST_WAIT, _cts.Token);
    while (await Task.WhenAny(turn, Task.Delay(BETWEEN_NODS)) != turn) _server.SendTo(connection, new KeepAlivePacket());
    return await turn;
  }

  private bool IsFull => _guests.People >= MostPeople;
  /// <summary>
  /// Whether somebody isn't one more: their line has gone, and nobody has noticed yet, or their clock is ticking in a match.
  /// </summary>
  private bool HasAChair(uint account) =>
    _guests.IsHere(account) || _gameManager.FindByAccount(account).Any(match => match.About.TimerMode == (uint)TurnTimerMode.Live);

  private void LetIn(NetworkConnection c, AuthResult? result, bool isRetryable) {
    if (!c.Connected) return;
    if (_guests[c.Id].IsKnown) Welcome(c.Id);
    else if (result == null || (IsFull && !HasAChair(result.Account.Id)))
      SendTo(c.Id, new AuthenticationPacket { Retryable = isRetryable || result != null });
    else {
      var account = result.Account;
      // Nobody can be in two places.
      foreach (var elsewhere in _guests.ConnectionsOf(account.Id).ToList()) {
        SendTo(elsewhere, new ElsewherePacket());
        Leave(elsewhere);
        Kick(elsewhere);
      }
      _guests.Know(c.Id, new Guest { Account = account.Id, Name = account.DisplayName, Token = result.Token });
      Welcome(c.Id);
      BroadcastPresence(account.Id);
    }
  }

  private void Welcome(uint connection) {
    var guest = _guests[connection];
    var (kit, changedAt) = KitOf(guest.Account);
    SendTo(connection, new AuthenticationPacket {
      Ok = true, PlayerId = guest.Account, Name = guest.Name, Token = guest.Token, Kit = kit, KitChangedAt = changedAt
    });
  }

  private void ManageLogout(NetworkConnection c, LogoutPacket _) {
    _store.Accounts.Logout(_guests[c.Id].Token);
    Leave(c.Id);
    if (c.Connected) _guests.Arrive(c.Id, Now);
    SendTo(c.Id, new AuthenticationPacket());
  }

  /// <summary>Somebody has gone, or doesn't want to be anybody any more.</summary>
  private void Leave(uint connection) {
    var guest = _guests.Leave(connection);
    _gameManager.Disconnect(connection);
    if (guest.IsKnown) BroadcastPresence(guest.Account);
  }

  private Task SeeOffAsync(NetworkConnection c) {
    _manners.TryRemove(c.Id, out _);
    return WithStateAsync("somebody leaving", () => Leave(c.Id));
  }

  /// <summary>Whoever stands in the hall for too long without saying a word has to go.</summary>
  private void EvictStrangers(DateTimeOffset now) {
    foreach (var connection in _guests.WaitingSince(now - _unauthenticatedTimeout)) {
      _guests.Leave(connection);
      ShowOut(connection);
    }
  }

  // What they are called, and what they play with --------------------------------------------------------------------

  private void ManageSetName(NetworkConnection c, SetNamePacket p) {
    // Some spaces around a name are no reason to say no, but nobody reads a whole book to find that out.
    var name = p.Name.Length <= AccountRules.MAX_USERNAME_LENGTH * 4 ? p.Name.Trim() : "";
    var ok = AccountRules.IsDisplayName(name);
    if (ok) {
      var guest = _guests[c.Id];
      Deed.Renames[guest.Account] = name;
      _guests.Know(c.Id, guest with { Name = name });
      _gameManager.Rename(guest.Account, name);
      foreach (var table in _lobbyManager.Rename(guest.Account, name)) BroadcastTable(table);
    }
    SendTo(c.Id, new SetNameResponsePacket { Ok = ok });
  }

  /// <summary>What the pieces of somebody look like. Those who have just been painted aren't in the database yet.</summary>
  private (Kit Kit, long ChangedAt) KitOf(uint account) =>
    Deed.Kits.TryGetValue(account, out var painted) ? painted : _store.Accounts.KitOf(account);

  /// <summary>
  /// Somebody has painted their pieces: at the tables where they sit and in the matches that they play, everybody sees it.
  /// </summary>
  private void ManageSetKit(NetworkConnection c, SetKitPacket p) {
    var account = AccountOf(c);
    var known = KitOf(account);
    // An older set, from a computer that hasn't been here for a while, or something that nobody can paint.
    if (!p.Kit.IsValid || p.ChangedAt <= known.ChangedAt || p.ChangedAt > Now.AddDays(1).ToUnixTimeMilliseconds()) return;
    var kit = _store.Medals.WithoutLocked(account, p.Kit);
    // Whoever plays with what was in a box has opened it, even if the line was down when they did.
    foreach (var tribe in _gameData.Tribes.Types.Where(tribe => kit.IsSpecial(tribe) && !known.Kit.IsSpecial(tribe)))
      _store.Medals.OpenBox(account, tribe);
    Deed.Kits[account] = (kit, p.ChangedAt);
    foreach (var table in _lobbyManager.Repaint(account, kit)) BroadcastTable(table);
    // In a match the others hear about it with the next thing that happens there.
    _gameManager.Repaint(account, kit);
  }
}
