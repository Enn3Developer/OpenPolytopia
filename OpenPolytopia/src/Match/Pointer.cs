namespace OpenPolytopia;

using System;
using Godot;

/// <summary>What happens after a click on a tile, as long as another one may be on its way.</summary>
internal sealed class Pointer(IsometricCamera camera, GameHud hud) {
  /// <summary>
  /// For this long after a click the next one is for the same tile: the board stays where it is, and what has opened below the
  /// pointer doesn't take it.
  /// </summary>
  private const ulong SECOND_CLICK_MS = 600;
  /// <summary>
  /// How long a click on the board is no order when a unit has been selected in another way: with a key, or because somebody at the
  /// table has given advice. That click was already on its way, for whatever was selected before.
  /// </summary>
  public const ulong AFTER_KEY_MS = 120, AFTER_ADVICE_MS = 400;

  /// <summary>When the selected tile was clicked. 0 when nobody is waiting for another click.</summary>
  private ulong _clickedAt;
  /// <summary>Until when a click on the board isn't an order.</summary>
  private ulong _noOrdersUntil;

  /// <summary>Whether a click now was aimed at what is there: an order can't be taken back.</summary>
  public bool CanAim => !camera.HasJustSlid && Time.GetTicksMsec() >= _noOrdersUntil;

  public void HoldOrders(ulong milliseconds) => _noOrdersUntil = Time.GetTicksMsec() + milliseconds;

  public void WaitForAnotherClick(Vector2I tile) {
    _clickedAt = Math.Max(1, Time.GetTicksMsec());
    camera.Grip.Hold(tile);
    hud.Dozes = true;
  }

  public void StopWaiting() => (_clickedAt, hud.Dozes) = (0, false);

  /// <summary>
  /// The card of a tile can open right over it. Then the board slides a little, unless somebody is already on the way to something
  /// else: what one aims at has to stay where it is.
  /// </summary>
  public void Uncover(Vector2I? selected) {
    if (_clickedAt == 0 || Time.GetTicksMsec() - _clickedAt < SECOND_CLICK_MS) return;
    StopWaiting();
    if (selected is { } tile) camera.Uncover(tile, [.. hud.Opened()], [.. hud.Taken()]);
  }
}
