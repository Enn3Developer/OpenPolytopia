namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common.Gameplay;
using Common.Network.Packets;

/// <summary>
/// The match that the player has opened, as the server has told it: how it was then, its clock, and what they have missed since they left it.
/// What happens afterwards is up to whoever shows it.
/// </summary>
public sealed class OpenMatch {
  /// <summary>Matches that are being closed. The server may still say a word about them.</summary>
  private readonly HashSet<ulong> _closing = [];
  /// <summary>What the player has missed: while it comes, and until somebody shows it.</summary>
  private MissedNews? _gathering, _missed;

  public GameStatePacket? State { get; private set; }
  public GameClockPacket? Clock { get; private set; }
  /// <summary>Its number, or 0.</summary>
  public ulong Id => State?.GameId ?? 0;

  /// <summary>
  /// What the player has missed of a match up to that moment, only once. If the connection comes and goes there can be another
  /// moment still to come, with a story of its own.
  /// </summary>
  public MissedNews? TakeMissed(GameStatePacket now) {
    ArgumentNullException.ThrowIfNull(now);
    if (_missed is not { Then: not null } news || news.GameId != now.GameId || (news.Now ?? now) != now) return null;
    _missed = null;
    return news;
  }

  /// <summary>Puts it away.</summary>
  public void Clear() => (State, Clock) = (null, null);

  /// <summary>Somebody doesn't want to see it any more. It goes away when the server says so.</summary>
  internal void Close(ulong gameId) => _closing.Add(gameId);

  /// <summary>Whether something is a part of what the player has missed. Nobody else hears about it now.</summary>
  internal bool Gather(IPacket packet) => _gathering?.Take(packet) == true;

  internal void Hear(IPacket packet) {
    switch (packet) {
      case MissedPacket missed: _gathering = new MissedNews(missed.GameId, missed.Count); break;
      case GameStatePacket { Result: GameActionResult.Ok } state:
        if (Clock?.GameId != state.GameId) Clock = null;
        State = state;
        if (_gathering != null) _gathering.Now = state;
        (_missed, _gathering) = (_gathering, null);
        break;
      case GameClockPacket clock when Id == 0 || clock.GameId == Id: Clock = clock; break;
      case MembershipResultPacket left:
        var isClosed = _closing.Remove(left.GameId) && left.Result == GameActionResult.Ok;
        if (isClosed && left.GameId == Id) Clear();
        break;
    }
  }

  /// <summary>The line has gone, or somebody else is playing.</summary>
  internal void Forget() {
    Clear();
    _closing.Clear();
    (_gathering, _missed) = (null, null);
  }
}
