namespace OpenPolytopia;

using System;
using Common.Network.Packets;
using Godot;

/// <summary>How much time is left, as the server has said it. It only has something to say when another second has gone by.</summary>
internal sealed class MatchClock {
  private const uint DAILY = 1;

  private GameClockPacket? _told;
  private ulong _toldAt;
  private (bool IsRunning, long Second, bool IsOverdue) _shown;

  /// <summary>What there is to see on it.</summary>
  /// <param name="Mode">How much time everybody has.</param>
  /// <param name="Left">Milliseconds.</param>
  /// <param name="IsRunning">Whether there is a clock at all.</param>
  /// <param name="IsOverdue">Whether somebody has let a whole day go by, and the others don't have to wait any longer.</param>
  public readonly record struct Reading(uint Mode, long Left, bool IsRunning, bool IsOverdue);

  public void Set(GameClockPacket clock) => (_told, _toldAt, _shown) = (clock, Time.GetTicksMsec(), (true, -1, false));
  public void Stop() => _told = null;

  /// <returns>What to show, if it isn't what it said the last time.</returns>
  public Reading? Look(ClientGameState state) {
    var left = _told == null ? 0L : _told.DeadlineUnixMilliseconds - _told.ServerUnixMilliseconds - (long)(Time.GetTicksMsec() - _toldAt);
    var isOverdue = _told is { TimerMode: DAILY } && left <= 0 && state is { Over: false, MyPlayer.Alive: true } && state.CurrentPlayerId != state.MyPlayerId;
    var now = (_told != null, Math.Max(0L, (left + 999) / 1000), isOverdue);
    if (now == _shown) return null;
    _shown = now;
    return new Reading(_told?.TimerMode ?? 0, left, _told != null, isOverdue);
  }
}
