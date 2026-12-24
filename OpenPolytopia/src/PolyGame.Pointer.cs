namespace OpenPolytopia;

using Godot;

/// <summary>What the pointer means when the board slides below it.</summary>
public partial class PolyGame {
  /// <summary>For this long after a click the board stays where it is: whoever clicks twice wants to find the same tile there.</summary>
  private const ulong SECOND_CLICK_MS = 450;
  /// <summary>A hand that rests on the mouse moves it a little.</summary>
  private const float STILL = 6f;

  /// <summary>Where the left button went down the last time, and where it did for the tile that is selected.</summary>
  private Vector2 _pressedFrom, _clickedFrom;
  /// <summary>When the selected tile was clicked, until it's certain that it can be seen. 0 after that, or if somebody has already gone on.</summary>
  private ulong _clickedAt;
  /// <summary>
  /// Whether the board has slid away below a pointer that is still where it clicked. Until it moves it means the tile that it has
  /// clicked, and not whatever has ended up below it: nobody aims at something without moving.
  /// </summary>
  private bool _hasSlid;
  /// <summary>The tile that is really below the pointer.</summary>
  private Vector2I? _pointed;

  private void FollowPointer(InputEvent @event) {
    switch (@event) {
      case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press:
        // A finger doesn't go there first, it just touches something else.
        if (press.Position.DistanceTo(_clickedFrom) > STILL) GoOn();
        _pressedFrom = press.Position;
        break;
      case InputEventMouseMotion motion when motion.Position.DistanceTo(_clickedFrom) <= STILL:
        break;
      case InputEventMouseMotion or InputEventGesture or InputEventMouseButton { Pressed: true }:
        GoOn();
        break;
    }
  }

  /// <summary>The pointer has gone somewhere else, or somebody has moved the board: from now on everything is what it looks like.</summary>
  private void GoOn() {
    _clickedAt = 0;
    if (!_hasSlid) return;
    _hasSlid = false;
    HandleTileHovered(_pointed);
  }

  /// <summary>
  /// The card of a tile can open right over it. Then the board slides a little, unless somebody is already on the way to something
  /// else: what one aims at has to stay where it is.
  /// </summary>
  private void UncoverSelection() {
    if (_clickedAt == 0 || Time.GetTicksMsec() - _clickedAt < SECOND_CLICK_MS) return;
    _clickedAt = 0;
    if (_selectedTile is { } tile) _hasSlid |= _camera.Uncover(tile, [.. _hud.Opened()], [.. _hud.Taken()]);
  }
}
