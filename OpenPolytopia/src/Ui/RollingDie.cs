namespace OpenPolytopia;

using System;
using Godot;

/// <summary>The wooden die, thrown with a click, see <see cref="DieThrow"/>.</summary>
public partial class RollingDie : TinyStage {
  private const float HALF = DieThrow.HALF;

  private readonly Button _button;
  private readonly TextureRect _shadow = new() { MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, ZIndex = 1 };
  private readonly DieThrow _die;
  private Node3D? _body;
  private Tween? _hover;

  /// <summary>It touches the wood for the first time.</summary>
  public event Action? Landed {
    add => _die.Landed += value;
    remove => _die.Landed -= value;
  }

  /// <summary>How many pips are up, or will be when it stops.</summary>
  public int Pips => _die.Pips;
  public bool IsRolling => _die.IsRolling;
  /// <summary>From the click until it touches the wood.</summary>
  public bool IsInTheAir => _die.IsInTheAir;
  /// <summary>Where the model is right now, around its own middle.</summary>
  internal Transform3D Body => _body!.Transform;

  public RollingDie() : this(() => { }, "") { }

  public RollingDie(Action thrown, string tooltip) : base(new Room(30f, 92f, 88f, 30f), 70f, -30f, HALF) {
    CustomMinimumSize = new Vector2(32f, 0f);
    _die = new DieThrow(View);
    _button = Ui.Button("", "", () => {
      if (IsInTheAir) return;
      Throw();
      thrown();
    }, tooltip: tooltip);
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed", "focus", "disabled"]) _button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    _button.MouseEntered += () => Raise(3f);
    _button.MouseExited += () => Raise(0f);
  }

  protected override void Furnish() {
    _body = Bring("table/die", Colors.White);
    // It turns around its own middle.
    foreach (var part in _body.GetChildren()) ((Node3D)part).Position += new Vector3(0f, -HALF, 0f);
    var dark = new Gradient { Colors = [new Color(0f, 0f, 0f, 0.62f), new Color(0f, 0f, 0f, 0.42f), new Color(0f, 0f, 0f, 0f)], Offsets = [0f, 0.45f, 1f] };
    _shadow.Texture = new GradientTexture2D { Gradient = dark, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 64, Height = 64 };
    AddChild(_shadow);
    AddChild(_button);
    _button.SetAnchorsPreset(LayoutPreset.Center);
    (_button.OffsetLeft, _button.OffsetRight, _button.OffsetTop, _button.OffsetBottom) = (-20f, 20f, -20f, 20f);
  }

  public void Throw() {
    _die.Throw();
    Wake();
  }

  protected override bool Move(float delta) {
    _die.Advance(delta);
    return IsRolling;
  }

  protected override void Pose() {
    _body!.Transform = _die.Body;
    // The higher it is, the larger and the lighter its shadow.
    var spread = new Vector2(1f, 0.5f) * Pixels(HALF * 3.1f) * (1f + (_die.Height * 0.7f));
    (_shadow.Position, _shadow.Size) = ((Size * 0.5f) + OnScreen(_die.Place) - (spread * 0.5f), spread);
    _shadow.Modulate = new Color(1f, 1f, 1f, 1f / (1f + (_die.Height * 4f)));
  }

  /// <summary>It comes up a little under the mouse, ready to be taken.</summary>
  private void Raise(float to) {
    _hover?.Kill();
    _hover = CreateTween();
    _hover.TweenMethod(Callable.From<float>(lift => {
      Lift = lift;
      Arrange();
    }), Lift, to, 0.12);
  }
}
