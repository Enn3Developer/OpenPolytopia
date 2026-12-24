namespace OpenPolytopia;

using System;
using Godot;

/// <summary>What happens after a click on a tile, as long as another one may be on its way.</summary>
public partial class PolyGame {
  /// <summary>
  /// For this long after a click the next one is for the same tile: the board stays where it is, and what has opened below the
  /// pointer doesn't take it.
  /// </summary>
  private const ulong SECOND_CLICK_MS = 600;

  /// <summary>When the selected tile was clicked. 0 when nobody is waiting for another click.</summary>
  private ulong _clickedAt;

  private void WaitForAnotherClick(Vector2I tile) {
    _clickedAt = Math.Max(1, Time.GetTicksMsec());
    _camera.Hold(tile);
    _hud.Dozes = true;
  }

  private void StopWaiting() => (_clickedAt, _hud.Dozes) = (0, false);

  /// <summary>
  /// The card of a tile can open right over it. Then the board slides a little, unless somebody is already on the way to something
  /// else: what one aims at has to stay where it is.
  /// </summary>
  private void UncoverSelection() {
    if (_clickedAt == 0 || Time.GetTicksMsec() - _clickedAt < SECOND_CLICK_MS) return;
    StopWaiting();
    if (_selectedTile is { } tile) _camera.Uncover(tile, [.. _hud.Opened()], [.. _hud.Taken()]);
  }
}
