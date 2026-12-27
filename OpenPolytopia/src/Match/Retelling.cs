namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common.Gameplay;
using Common.Network.Packets;

/// <summary>
/// What happened while the player was away is played out on the board, from how they left it, before the match goes on.
/// Whatever comes in the meantime waits for its turn.
/// </summary>
/// <param name="match">The match that it's about.</param>
/// <param name="tell">Tells one piece of news, and whether to do it without a sound.</param>
internal sealed class Retelling(OpenMatch match, Action<IPacket, bool> tell) {
  private const double FIRST_NEWS_DELAY = 0.8;
  /// <summary>However much there is to see, it doesn't take longer than this; less when the clock is ticking.</summary>
  private const double LONGEST_STORY = 24.0, LONGEST_STORY_LIVE = 5.0;
  /// <summary>When there is so much to tell in so little time, all the noises together would only be noise.</summary>
  private const double TOO_FAST = 0.3;

  /// <summary>News that still have to be told, if the match on screen is not at the present yet.</summary>
  private Queue<IPacket>? _untold;
  private double _untilNext;

  public bool IsGoingOn => _untold != null;
  /// <summary>How much of its usual time everything gets.</summary>
  internal double Pace { get; set; } = 1.0;

  /// <summary>Raised when everything has been told: from here on it's the present.</summary>
  public event Action? Ended;

  /// <param name="news">Everything that the player has missed, up to how the match is now.</param>
  /// <param name="isLive">Whether the clock is ticking for them in the meantime.</param>
  public void Begin(IEnumerable<IPacket> news, bool isLive) {
    // There may be more, if this comes while another story is being told.
    _untold = new Queue<IPacket>([.. news, .. _untold ?? Enumerable.Empty<IPacket>()]);
    Pace = Math.Min(1.0, (isLive ? LONGEST_STORY_LIVE : LONGEST_STORY) / _untold.Sum(TimeFor));
    _untilNext = FIRST_NEWS_DELAY;
  }

  /// <summary>Tells something now, or as soon as it's its turn.</summary>
  public void Hear(IPacket news) {
    if (_untold != null) _untold.Enqueue(news);
    else tell(news, false);
  }

  /// <summary>How long it takes to understand what has happened.</summary>
  private static double TimeFor(IPacket news) => news switch {
    CityCapturedPacket or PlayerEliminatedPacket => 1.3,
    ChatMessagePacket or ReactionPacket => 1.1,
    CombatPacket => 0.95,
    TurnStartedPacket or LandChangedPacket => 0.3,
    GameStatePacket or GameClockPacket => 0.0,
    _ => 0.55,
  };

  public void Tick(double delta) {
    if (_untold == null) return;
    _untilNext -= delta;
    while (_untilNext <= 0.0 && _untold.TryDequeue(out var news)) {
      tell(news, Pace < TOO_FAST);
      _untilNext += TimeFor(news) * Pace;
    }
    if (_untold.Count == 0 && _untilNext <= 0.0) End();
  }

  /// <summary>Goes straight to the match as it is now: that comes last, and knows everything about the rest.</summary>
  public void Skip() {
    if (_untold == null) return;
    var rest = _untold.ToList();
    _untold = null;
    var last = Math.Max(0, rest.FindLastIndex(news => news is GameStatePacket));
    // The connection may have been lost in the meantime, and what came back with it is another story to skip.
    if (rest.ElementAtOrDefault(last) is GameStatePacket now) match.TakeMissed(now);
    foreach (var news in rest.Skip(last)) tell(news, true);
    End();
  }

  private void End() {
    _untold = null;
    Ended?.Invoke();
  }
}
