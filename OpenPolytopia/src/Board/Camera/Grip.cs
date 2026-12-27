namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// The tile that somebody has clicked. As long as the pointer stays there it means this tile, and not whatever is below it now: nobody aims at
/// something else without moving. A hand can slip over the edge of a tile, and the board can move without anybody wanting it: it slides out from below
/// a card, at the beginning of a match the camera is on its way for a while, and so it is when fingers rest on a trackpad.
/// </summary>
internal sealed class Grip {
  /// <summary>Two clicks in the same place that are closer to each other than this are a double click.</summary>
  private const ulong DOUBLE_CLICK_MS = 400;

  private (Vector2I Tile, Vector2 At)? _held;
  /// <summary>Where and when the last click was that has given an order.</summary>
  private (Vector2 At, ulong When)? _counted;

  /// <summary>Where the pointer is, also when there is something between it and the board.</summary>
  public Vector2 Pointer { get; private set; }

  public Vector2I? Tile => _held?.Tile;

  /// <summary>Raised when the pointer doesn't mean that tile any more.</summary>
  public event Action? Lost;

  /// <summary>Whether a click now would be the other half of the one that has just given an order.</summary>
  public bool IsSameClick => _counted is { } counted && Time.GetTicksMsec() - counted.When < DOUBLE_CLICK_MS;

  /// <summary>From now on the pointer means this tile, until it moves.</summary>
  public void Hold(Vector2I tile) => _held = (tile, Pointer);

  /// <summary>The click that has just been made was an order.</summary>
  public void CountClick() => _counted = (Pointer, Math.Max(1, Time.GetTicksMsec()));

  public void LetGo() {
    if (_held == null) return;
    _held = null;
    Lost?.Invoke();
  }

  /// <summary>Whether a place on the screen still means that tile.</summary>
  /// <param name="place">Where.</param>
  /// <param name="still">How far a hand may move that rests.</param>
  public bool Covers(Vector2 place, float still) => _held is { } held && place.DistanceTo(held.At) <= still;

  /// <summary>The pointer has moved.</summary>
  public void Move(Vector2 pointer, float still) {
    Pointer = pointer;
    LetGoFromAfar(still);
  }

  /// <summary>Somebody has moved the board below the pointer: that far they have aimed at something else, too.</summary>
  public void Slip(Vector2 way, float still) {
    if (_held is { } held) _held = held with { At = held.At - way };
    LetGoFromAfar(still);
  }

  /// <summary>The board has moved by itself: the pointer still means the same.</summary>
  public void Follow() {
    if (_held is { } held) _held = held with { At = Pointer };
  }

  private void LetGoFromAfar(float still) {
    if (_counted is { } counted && Pointer.DistanceTo(counted.At) > still) _counted = null;
    if (_held is { } held && Pointer.DistanceTo(held.At) > still) LetGo();
  }
}
