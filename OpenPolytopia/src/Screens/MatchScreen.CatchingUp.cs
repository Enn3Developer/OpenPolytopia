namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// What happened while the player was away is played out on the board, from how they left it, before the match goes on.
/// Whatever comes in the meantime waits for its turn.
/// </summary>
public partial class MatchScreen {
  private const double FIRST_NEWS_DELAY = 0.8;
  /// <summary>However much there is to see, it doesn't take longer than this; less when the clock is ticking.</summary>
  private const double LONGEST_STORY = 24.0, LONGEST_STORY_LIVE = 5.0;
  /// <summary>When there is so much to tell in so little time, all the noises together would only be noise.</summary>
  private const double TOO_FAST = 0.3;

  private readonly Dictionary<Type, Action<IPacket>> _handlers = [];
  /// <summary>News that still have to be told, if the match on screen is not at the present yet.</summary>
  private Queue<IPacket>? _untold;
  private double _untilNext, _pace = 1.0;

  private bool IsCatchingUp => _untold != null;

  /// <summary>Listens to one kind of news from the server.</summary>
  private void Hear<T>(Action<Action<T>> subscribe, Action<Action<T>> unsubscribe, Action<T> handler) where T : IPacket {
    _handlers[typeof(T)] = packet => handler((T)packet);
    void Heard(T packet) {
      if (_untold != null) _untold.Enqueue(packet);
      else Tell(packet);
    }
    Sub(() => subscribe(Heard), () => unsubscribe(Heard));
  }

  private void Tell(IPacket news) => Tell(news, isQuiet: IsCatchingUp && _pace < TOO_FAST);

  private void Tell(IPacket news, bool isQuiet) {
    if (!_handlers.TryGetValue(news.GetType(), out var handler)) return;
    if (!isQuiet) SoundManager.Instance?.Hear(news);
    TellAnswer(news, handler);
  }

  /// <summary>Opens a match where the player left it, and goes on from there.</summary>
  private void CatchUp(MissedNews missed, GameStatePacket now) {
    ApplyFullState(missed.Then!);
    // There may be more, if this comes while another story is being told.
    _untold = new Queue<IPacket>([.. missed.News, now, .. _untold ?? Enumerable.Empty<IPacket>()]);
    var length = _untold.Sum(TimeFor);
    _pace = Math.Min(1.0, (_network.ActiveGameClock is { TimerMode: 0 } ? LONGEST_STORY_LIVE : LONGEST_STORY) / length);
    _untilNext = FIRST_NEWS_DELAY;
    _hud.SetCatchingUp(true);
  }

  /// <summary>How long it takes to understand what has happened.</summary>
  private static double TimeFor(IPacket news) => news switch {
    CityCapturedPacket or PlayerEliminatedPacket => 1.3,
    ChatMessagePacket or ReactionPacket => 1.1,
    CombatPacket => 0.95,
    TurnStartedPacket or LandChangedPacket => 0.3,
    GameStatePacket or GameClockPacket => 0.0,
    _ => 0.55
  };

  private void TellNews(double delta) {
    // Nobody is looking yet.
    if (_untold == null || _lid.IsDown) return;
    _untilNext -= delta;
    while (_untilNext <= 0.0 && _untold.TryDequeue(out var news)) {
      Tell(news);
      _untilNext += TimeFor(news) * _pace;
    }
    if (_untold.Count == 0 && _untilNext <= 0.0) BackToThePresent();
  }

  /// <summary>Goes straight to the match as it is now: that comes last, and knows everything about the rest.</summary>
  private void SkipNews() {
    if (_untold == null) return;
    var rest = _untold.ToList();
    _untold = null;
    var last = Math.Max(0, rest.FindLastIndex(news => news is GameStatePacket));
    // The connection may have been lost in the meantime, and what came back with it is another story to skip.
    if (rest.ElementAtOrDefault(last) is GameStatePacket now) _network.TakeMissed(now);
    foreach (var news in rest.Skip(last)) Tell(news, isQuiet: true);
    BackToThePresent();
  }

  private void BackToThePresent() {
    _untold = null;
    _hud.SetCatchingUp(false);
    RecomputeSelectionAndRefresh();
    EndTheTurnAfterAll();
    if (_state.IsMyTurn && _state.FindMyCapital() is { } home) OfferReward(home);
    MaybePassTheComputer();
  }
}
