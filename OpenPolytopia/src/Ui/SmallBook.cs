namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// The rulebook, so small that it lies on the corner of a card, across from the coin with the price. It comes up when the
/// pointer is on it.
/// </summary>
internal sealed partial class SmallBook : Button {
  public const float SIDE = 38f;
  /// <summary>How far it sticks out of the card, above and on the right.</summary>
  public const float OUT = 11f;

  private const float LARGER = 1.20f, TILT = -9f, TIME = 0.11f;
  private static readonly Color _dark = new(0.10f, 0.06f, 0.04f, 0.42f);

  private readonly TextureRect _book, _shadow;
  private Tween? _tween;
  private float _height;

  public SmallBook() : this(() => { }) { }

  /// <param name="opened">What happens when it's clicked.</param>
  public SmallBook(Action opened) {
    (FocusMode, MouseDefaultCursorShape, TooltipText) = (FocusModeEnum.None, CursorShape.PointingHand, "Read about it in the rulebook (right click)");
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"]) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    Size = CustomMinimumSize = new Vector2(SIDE, SIDE);
    var picture = PortraitStudio.Token("rulebook");
    foreach (var layer in (TextureRect[])[_shadow = Ui.Picture(picture, SIDE, SIDE), _book = Ui.Picture(picture, SIDE, SIDE)]) {
      AddChild(layer);
      (layer.Size, layer.PivotOffset) = (Size, Size * 0.5f);
    }
    _shadow.Modulate = _dark;
    Lift(0f);
    MouseEntered += () => Go(1f);
    MouseExited += () => Go(0f);
    Pressed += () => {
      SoundManager.Instance?.PlayClick();
      opened();
    };
  }

  private void Go(float height) {
    _tween?.Kill();
    if (!IsInsideTree()) return;
    _tween = CreateTween();
    _tween.TweenMethod(Callable.From<float>(Lift), _height, height, TIME).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
  }

  /// <summary>Between the card and a hand: the higher it is, the larger it looks and the farther its shadow falls.</summary>
  private void Lift(float height) {
    _height = height;
    (_book.Scale, _book.RotationDegrees, _book.Position) = (Vector2.One * Mathf.Lerp(1f, LARGER, height), TILT * height, new Vector2(0f, -2f * height));
    (_shadow.Scale, _shadow.RotationDegrees, _shadow.Position) = (_book.Scale, _book.RotationDegrees, new Vector2(1.5f, 2.5f).Lerp(new Vector2(3.5f, 6f), height));
    _shadow.Modulate = _dark with { A = _dark.A * Mathf.Lerp(1f, 0.62f, height) };
  }
}
