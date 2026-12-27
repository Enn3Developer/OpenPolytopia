namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common.Gameplay;
using Godot;

/// <summary>Something that the player wants to have done.</summary>
/// <param name="About">What it's about. A second one about the same thing is the same finger twice, and not another wish.</param>
/// <param name="Send">Tells the server.</param>
internal sealed record Order(string About, Action Send) {
  /// <summary>The unit that has to do it, if there is one. In the meantime nobody can ask it for anything else.</summary>
  public Vector2I? Unit { get; init; }
  /// <summary>Where the unit goes, or whom it hits.</summary>
  public Vector2I? Target { get; init; }
  /// <summary>Whether it still makes sense after everything that was done before it, and if not, why.</summary>
  public Func<GameActionResult> Check { get; init; } = () => GameActionResult.Ok;
}

/// <summary>
/// What the player has asked for, one thing after the other. The server takes a moment for each of them, and nobody should have to wait
/// for it before the next click: what comes in the meantime goes out as soon as everything before it is done.
/// </summary>
internal sealed class Orders {
  private readonly Queue<Order> _waiting = [];
  private bool _isAccepted;

  /// <summary>One that had to wait doesn't make sense any more, and nobody has told the server about it.</summary>
  public event Action<Order, GameActionResult>? OnPointless;

  /// <summary>When the server has heard about the last one.</summary>
  internal ulong SentAt { get; set; }
  /// <summary>The one that the server knows about.</summary>
  public Order? Now { get; private set; }
  public IEnumerable<Order> All => Now is { } now ? _waiting.Prepend(now) : _waiting;
  public bool IsBusy => Now != null || _waiting.Count > 0;
  /// <summary>For how many milliseconds the server hasn't said a word.</summary>
  public ulong Silence => Now == null ? 0 : Time.GetTicksMsec() - SentAt;

  public bool Has(string about) => All.Any(order => order.About == about);
  public bool Has(Vector2I unit) => All.Any(order => order.Unit == unit);

  /// <returns>Whether it has been taken: not if it's there already.</returns>
  public bool Give(Order order) {
    if (Has(order.About)) return false;
    if (IsBusy) _waiting.Enqueue(order);
    else Send(order);
    return true;
  }

  /// <summary>
  /// The server has said yes or no. After a yes what has happened is still to come. A no takes away everything that was asked for later:
  /// whoever did that was counting on this one.
  /// </summary>
  public void Answer(bool isAccepted) {
    if (isAccepted) _isAccepted = Now != null;
    else Forget();
  }

  /// <summary>Something has happened in the match. The first thing after a yes is what was asked for.</summary>
  /// <returns>Whether that was it. Then it's time to <see cref="GoOn"/>, as soon as everybody has seen it.</returns>
  public bool Finish() {
    if (!_isAccepted) return false;
    (Now, _isAccepted) = (null, false);
    return true;
  }

  /// <summary>Sends the next one that still makes sense.</summary>
  /// <returns>Whether some of them don't.</returns>
  public bool GoOn() {
    var isShorter = false;
    while (Now == null && _waiting.TryDequeue(out var next)) {
      var result = next.Check();
      if (result == GameActionResult.Ok) Send(next);
      else OnPointless?.Invoke(next, result);
      isShorter |= result != GameActionResult.Ok;
    }
    return isShorter;
  }

  public void Forget() {
    (Now, _isAccepted) = (null, false);
    _waiting.Clear();
  }

  private void Send(Order order) {
    (Now, _isAccepted, SentAt) = (order, false, Time.GetTicksMsec());
    order.Send();
  }
}
