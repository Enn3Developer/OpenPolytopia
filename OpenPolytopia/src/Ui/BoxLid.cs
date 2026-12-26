namespace OpenPolytopia;

using System;
using Common;
using Godot;

/// <summary>
/// The lid of the box. When the computer goes from one player to the next it falls on the table, so that nobody sees what
/// isn't theirs, and whoever has to play takes it away.
/// </summary>
public sealed partial class BoxLid : Control {
  private const int PLANKS = 6;
  private const double FALL = 0.36, HOP = 0.20, LIFT = 0.44, PEEK = 0.35;
  /// <summary>Whoever has just passed the turn may still be pressing keys: for a moment nobody can sit down, not even by mistake.</summary>
  private const double BREATH = 0.4;
  private const float HOP_HEIGHT = 16f;

  private readonly Control _wood = new() { MouseFilter = MouseFilterEnum.Stop };
  private readonly Medallion _head = new(190f, UiTheme.PaperShade);
  private readonly Label _name = Ui.Text("", "Display", align: HorizontalAlignment.Center).Sized(60);
  private readonly Label _words = Ui.Text("", "Strong", align: HorizontalAlignment.Center).Sized(20);
  private readonly Button _ready, _leave;
  private Action? _taken;
  private Tween? _move;

  /// <summary>Whether it's on the table, or on its way there.</summary>
  public bool IsDown { get; private set; }

  /// <summary>Nobody wants to go on now.</summary>
  public event Action? OnLeft;

  public BoxLid() {
    (MouseFilter, Visible) = (MouseFilterEnum.Ignore, false);
    var planks = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
    planks.AddThemeConstantOverride("separation", 0);
    for (var i = 0; i < PLANKS; i++) {
      var plank = new Panel { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
      var wood = UiTheme.Walnut.Darkened(i % 2 == 0 ? 0.06f : 0.16f);
      plank.AddThemeStyleboxOverride("panel", new CarvedBox { Face = wood, Light = wood.Lightened(0.13f), Side = wood.Darkened(0.55f), Grain = wood.Darkened(0.24f), Cut = 5f, Bevel = 2f, Depth = 5f });
      planks.AddChild(plank);
    }
    _wood.AddChild(planks);
    planks.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    // The ends of the planks are out of sight.
    (planks.OffsetLeft, planks.OffsetRight, planks.OffsetBottom) = (-12f, 12f, 8f);

    _ready = Ui.Button("", "PrimaryButton", Take);
    _ready.CustomMinimumSize = new Vector2(230f, 56f);
    _leave = Ui.Button("Back to the lobby", "QuietButton", () => OnLeft?.Invoke());
    var label = Ui.Panel("Modal", Ui.Column(14,
      Ui.Overhang(_head, new Vector2(190f, 84f), new Vector2(0f, -106f)).Centered(), Ui.Column(-4, _name, _words), _ready.Centered(), _leave.Centered()));
    label.CustomMinimumSize = new Vector2(520f, 0f);
    var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
    center.AddChild(label);
    _wood.AddChild(center);
    center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    center.OffsetTop = 70f;
    AddChild(_wood);
    _wood.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  /// <summary>Asks for a player, who takes the lid away when nobody else is looking.</summary>
  /// <param name="name">Who has to play.</param>
  /// <param name="edition">Their tribe, and which pieces it has.</param>
  /// <param name="color">Their color.</param>
  /// <param name="turn">The turn of the match.</param>
  /// <param name="taken">Called when they are there.</param>
  /// <param name="falls">Whether everybody sees it fall, or it's already there.</param>
  public void Ask(string name, Edition edition, Color color, uint turn, Action taken, bool falls) {
    (_head.Disc, _head.Portrait) = (color, PortraitStudio.Head(edition, color));
    (_name.Text, _words.Text) = (name, $"Turn {turn} is yours. Everybody else looks away!");
    (_ready.Text, _ready.Disabled, _leave.Disabled, _taken) = ($"I'm {name}", true, false, taken);
    _ready.TooltipText = "Enter";
    (IsDown, Visible) = (true, true);
    _move?.Kill();
    _move = CreateTween();
    SetHeight(falls ? 1f : 0f);
    if (falls) {
      // Wood on wood: it falls, hops once and stays.
      _move.TweenMethod(Callable.From<float>(SetHeight), 1f, 0f, FALL).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
      _move.TweenCallback(Callable.From(() => SoundManager.Instance?.PlayKnock(1f)));
      _move.TweenMethod(Callable.From<float>(t => _wood.Position = new Vector2(0f, -4f * HOP_HEIGHT * t * (1f - t))), 0f, 1f, HOP);
      _move.TweenCallback(Callable.From(() => SoundManager.Instance?.PlayKnock(0.4f)));
    }
    _move.TweenInterval(BREATH);
    _move.TweenCallback(Callable.From(() => _ready.Disabled = false));
  }

  /// <summary>Takes it away.</summary>
  public void Open() {
    if (!IsDown) return;
    IsDown = false;
    _move?.Kill();
    _move = CreateTween();
    _move.TweenInterval(PEEK);
    _move.TweenMethod(Callable.From<float>(SetHeight), 0f, 1f, LIFT).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
    _move.TweenCallback(Callable.From(() => Visible = false));
  }

  /// <summary>From 0, on the table, to 1, out of sight.</summary>
  private void SetHeight(float height) => _wood.Position = new Vector2(0f, -height * (Size.Y + 40f));

  private void Take() {
    if (!IsDown || _ready.Disabled) return;
    (_ready.Disabled, _leave.Disabled) = (true, true);
    _taken?.Invoke();
  }

  public override void _Input(InputEvent @event) {
    if (!IsDown || @event is not InputEventKey { Pressed: true } key) return;
    if (key is { Echo: false, Keycode: Key.Enter or Key.KpEnter or Key.Space }) Take();
    // Whatever is below has nothing to do with who is there now.
    GetViewport().SetInputAsHandled();
  }
}
