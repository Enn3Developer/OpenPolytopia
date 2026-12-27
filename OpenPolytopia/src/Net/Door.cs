namespace OpenPolytopia;

using System;
using Common.Network.Packets;
using Godot;

/// <summary>
/// How somebody gets in: with a password, with the token that the server has given them the last time, or at home with nothing but a name.
/// Before that nobody can say anything else.
/// </summary>
internal sealed class Door(Line line) {
  /// <summary>How long to wait before the token is shown again to a server that was busy, in milliseconds.</summary>
  private const ulong BUSY_MS = 3000;

  /// <summary>Whether the server is still thinking about the last thing that somebody has tried.</summary>
  private bool _isAsking;
  private bool _isLeaving, _isComingBack;
  /// <summary>What has been tried so far to get in at home, where nobody has to know a password.</summary>
  private int _knocks;
  private ulong _comeBackAt = ulong.MaxValue;
  /// <summary>Username of whoever is logging in with a password.</summary>
  private string? _username;
  /// <summary>What somebody has said before anybody was there to hear it.</summary>
  private IPacket? _waiting;

  /// <summary>Who is playing, or on the way to. Nobody while the player is choosing, or writing the name of a new one.</summary>
  public Profile? Profile { get; set; }
  public bool IsIn { get; private set; }
  /// <summary>Whether the server was only busy, and may say something else the next time.</summary>
  public bool MayRetry { get; private set; }

  public void Login(string username, string password) => Ask(username, new LoginPacket { Username = username, Password = password });
  public void Register(string username, string password) => Ask(username, new RegisterAccountPacket { Username = username, Password = password });

  public void Logout() {
    Send(new LogoutPacket());
    LoseToken();
    // Nobody says goodbye back when nobody has heard it.
    (IsIn, _isLeaving, _isAsking, _comeBackAt) = (false, line.IsOpen, false, ulong.MaxValue);
  }

  /// <summary>Says something to the server, if this is the moment for it.</summary>
  public void Send(IPacket packet) {
    var isKey = packet is RegisterAccountPacket or LoginPacket;
    if (!line.IsOpen) {
      if (isKey && line.IsReaching) _waiting = packet;
      else if (IsAboutTheDoor(packet)) _isAsking = false;
      return;
    }
    if (IsIn || IsAboutTheDoor(packet)) line.Send(packet);
  }

  /// <summary>Whoever is known already can say it right behind the greeting.</summary>
  public IPacket? Introduce() {
    if (_isAsking || _waiting != null || Profile is not { NeedsPassword: false } profile) return null;
    _isComingBack = _isAsking = true;
    return new ResumeSessionPacket { Token = profile.Token };
  }

  /// <summary>Somebody has opened.</summary>
  public void Open() {
    if (_waiting is { } waiting) {
      _waiting = null;
      Send(waiting);
    }
    // The token may be on its way already.
    else if (_isComingBack) return;
    else if (Profile is { NeedsPassword: false }) ShowToken();
    else if (line.Server.IsHere) Knock();
  }

  /// <summary>Shows the token again when the server has had some time to breathe.</summary>
  public void ComeBack() {
    if (!line.IsOpen || IsIn || _isAsking || Profile is not { NeedsPassword: false } || Time.GetTicksMsec() < _comeBackAt) return;
    _comeBackAt = ulong.MaxValue;
    ShowToken();
  }

  /// <summary>The server has made up its mind.</summary>
  /// <returns>Whether somebody is in now; null if that isn't an answer yet.</returns>
  public bool? Hear(AuthenticationPacket answer) {
    (_isAsking, MayRetry) = (false, answer.Retryable);
    if (_isLeaving && !answer.Ok) {
      _isLeaving = false;
      return null;
    }
    var wasComingBack = _isComingBack;
    _isComingBack = false;
    if (answer.Ok) {
      (IsIn, _knocks) = (true, 0);
      Profiles.Keep(Profile = new Profile(line.Server, _username ?? (Profile?.Name is { Length: > 0 } known ? known : answer.Name), answer.Token));
      return true;
    }
    if (wasComingBack && !answer.Retryable) LoseToken();
    if (!answer.Retryable && Knock()) return null;
    if (wasComingBack && answer.Retryable) _comeBackAt = Time.GetTicksMsec() + BUSY_MS;
    IsIn = false;
    return false;
  }

  /// <summary>The line has gone. Whoever comes in next isn't the one who was logging in before.</summary>
  public void Close() {
    (IsIn, _isAsking, _isLeaving, _isComingBack) = (false, false, false, false);
    (_knocks, _comeBackAt, _waiting, _username) = (0, ulong.MaxValue, null, null);
  }

  private void Ask(string username, IPacket packet) {
    if (_isAsking) return;
    (_isAsking, _isComingBack, _comeBackAt, _username) = (true, false, ulong.MaxValue, username);
    Send(packet);
  }

  private void ShowToken() {
    _isComingBack = true;
    Send(new ResumeSessionPacket { Token = Profile!.Token });
  }

  /// <summary>At home the name is enough. If nobody has used it yet, it's a new account.</summary>
  private bool Knock() {
    if (Profile is not { Server.IsHere: true } me || _knocks++ >= 2) return false;
    if (_knocks == 1) Login(me.Name, HomeServer.PASSWORD);
    else Register(me.Name, HomeServer.PASSWORD);
    return true;
  }

  /// <summary>Whoever is playing will need the password next time.</summary>
  private void LoseToken() {
    if (Profile is { } profile) Profiles.Keep(Profile = profile with { Token = "" });
  }

  private static bool IsAboutTheDoor(IPacket packet) => packet is RegisterAccountPacket or LoginPacket or ResumeSessionPacket or LogoutPacket;
}
