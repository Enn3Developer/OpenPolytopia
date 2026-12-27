namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Everything that is there for a moment: chips, drops, dust, stars, pins and numbers. And the tweens that move it.</summary>
internal sealed class Effects(BoardRenderer board, Node3D root) : BoardPart(board) {
  public static readonly Color DAMAGE = Color.FromHtml("#FF6B5E");

  /// <summary>Numbers that nobody needs right now: a fight takes a handful of them every second.</summary>
  private readonly Stack<Label3D> _numbers = [];
  private const int SPARE_NUMBERS = 64;
  private static readonly Color _outline = Color.FromHtml("#2B2024");

  /// <summary>Whether something is still going on all over the board: a fight, for example.</summary>
  internal bool IsBusy => _running.Exists(tween => tween.IsRunning());

  /// <summary>Where all of it is.</summary>
  public Node3D Root => root;

  /// <summary>What goes on all over the board: nobody takes it away together with a piece.</summary>
  private readonly List<Tween> _running = [];

  /// <summary>Moves something at the pace of the board. It ends when that thing goes away.</summary>
  public Tween Animate(Node node) {
    var tween = node.CreateTween();
    tween.SetSpeedScale(Board.Pace);
    return tween;
  }

  /// <summary>The same for what goes on all over the board: nobody takes it away together with a piece.</summary>
  public Tween Animate() {
    var tween = Animate(Board);
    _running.RemoveAll(old => !old.IsValid());
    _running.Add(tween);
    return tween;
  }

  /// <summary>Takes away whatever is still in the air, with everything it was about to do: the board that is laid next is from another moment.</summary>
  public void Sweep() {
    foreach (var tween in _running) tween.Kill();
    _running.Clear();
    foreach (var thing in root.GetChildren()) {
      if (thing is Label3D label) {
        PutBack(label);
        continue;
      }
      root.RemoveChild(thing);
      thing.QueueFree();
    }
  }

  /// <summary>Golden bursts throw stars, the others chips of painted wood.</summary>
  public void Burst(Vector2I tile, Color color, int count = 8) {
    var golden = color is { R: > 0.9f, G: > 0.7f, B: < 0.55f };
    var place = Sight.StandingPlace(State, tile) + new Vector3(0f, golden ? 0.55f : 0.28f, 0f);
    if (golden) Throw("fx/star", place, Math.Clamp(count, 1, 24), 1.15f, [Colors.White]);
    else Chips(place, color, Math.Clamp(count, 1, 24), 1f);
  }

  public void Chips(Vector3 place, Color color, int count, float force) =>
    Throw("fx/chip", place, count, force, [color, color.Lightened(0.35f), Color.FromHtml("#D9B98A")]);

  public void Splash(Vector3 place, int count, float force) => Throw("fx/drop", place, count, force, [Colors.White], 1.1f, gravity: 3.0f, lift: 1.6f);

  /// <summary>Drops all over a tile, when water comes or goes.</summary>
  public void Drench(Vector2I tile, int count = 12) {
    Splash(Sight.StandingPlace(State, tile) + new Vector3(0f, 0.06f, 0f), count, 1.1f);
  }

  /// <summary>Something has been cut down, torn down, or taken away.</summary>
  public void TearDown(Vector2I tile) {
    var place = Sight.StandingPlace(State, tile) with { X = tile.X, Z = tile.Y } + new Vector3(0f, 0.08f, 0f);
    Throw("fx/shaving", place, 12, 0.95f, [Colors.White], 1.25f, gravity: 2.4f, lift: 1.7f);
    Throw("fx/dust", place, 10, 0.85f, [Colors.White], 0.70f, gravity: 0.35f, lift: 0.30f);
  }

  public void Puff(Vector3 place, int count, float force) => Throw("fx/puff", place, count, force, [Colors.White], 0.42f, gravity: 0.2f, lift: 0.25f);

  public void Throw(string model, Vector3 place, int count, float force, Color[] colors, float size = 1f, float gravity = 2.7f, float lift = 1.45f) {
    if (Board.IsTooFast) return;
    var root = new Node3D { Position = place };
    Root.AddChild(root);
    var bits = new (Node3D Node, Vector3 Speed, Vector3 Spin)[count];
    for (var i = 0; i < count; i++) {
      var hash = HashTile(i * 13, (int)(place.X * 31f) + (int)(place.Z * 17f) + i);
      var angle = (Mathf.Tau * i / count) + (Chance(hash, 1) * 0.5f);
      var push = force * (0.55f + (0.6f * Chance(hash, 2)));
      var node = Models[model].Place(colors[i % colors.Length], castShadow: false);
      root.AddChild(node);
      bits[i] = (node, new Vector3(Mathf.Cos(angle) * push, lift * force * (0.8f + (0.5f * Chance(hash, 3))), Mathf.Sin(angle) * push), new Vector3(9f * (Chance(hash, 4) - 0.5f), 9f * (Chance(hash, 5) - 0.5f), 0f));
    }

    var tween = Animate(root);
    tween.TweenMethod(Callable.From<float>(t => {
      var scale = Vector3.One * Mathf.Max(0.001f, size * (1f - (t * t)));
      foreach (var (node, speed, spin) in bits) {
        node.Position = (speed * t) + new Vector3(0f, -gravity * t * t, 0f);
        node.Rotation = spin * t;
        node.Scale = scale;
      }
    }), 0f, 1f, 0.52f);
    tween.TweenCallback(Callable.From(root.QueueFree));
  }

  public void Write(Vector2I tile, string text, Color color) {
    if (Board.IsTooFast) return;
    var height = State != null ? Pieces.TopOf(State, tile) + 0.52f : 1.0f;
    var start = Sight.StandingPlace(State, tile) + new Vector3(0f, height, 0f);
    var label = Take(text, color.Lerp(UiTheme.Cream, 0.42f));
    label.Position = start;
    label.Scale = Vector3.One * 0.4f;
    root.AddChild(label);

    var tween = Effects.Animate().SetParallel();
    tween.TweenProperty(label, "scale", Vector3.One, 0.16f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    tween.TweenProperty(label, "position", start + new Vector3(0f, 0.72f, 0f), 1.05f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    tween.TweenProperty(label, "modulate:a", 0f, 0.35f).SetDelay(0.70f);
    tween.TweenProperty(label, "outline_modulate:a", 0f, 0.35f).SetDelay(0.70f);
    tween.Chain().TweenCallback(Callable.From(() => PutBack(label)));
  }

  /// <summary>A pin stuck in the map by a team mate; ping kind 1 is a warning.</summary>
  public void Ping(Vector2I tile, Color color, uint pingKind) {
    Sight.TryGetSurface(tile, out var topY);
    var root = new Node3D { Position = TileOrigin(tile) + new Vector3(0f, topY, 0f) };
    Root.AddChild(root);

    var pin = Models[pingKind == 1 ? "markers/pin_alert" : "markers/pin"].Place(color, material: Materials.Marker("still"));
    pin.Scale = Vector3.One * 1.35f;
    root.AddChild(pin);
    var waves = new Node3D[2];
    for (var i = 0; i < waves.Length; i++) {
      waves[i] = Models["markers/ring"].Place(color, material: Materials.Marker("still"), castShadow: false);
      root.AddChild(waves[i]);
    }

    var tween = Animate(root);
    tween.TweenMethod(Callable.From<float>(seconds => {
      var fall = Mathf.Clamp(seconds / 0.22f, 0f, 1f);
      var leave = Mathf.Clamp((2.6f - seconds) / 0.25f, 0.001f, 1f);
      var bounce = seconds < 0.22f ? 0f : Mathf.Abs(Mathf.Sin((seconds - 0.22f) * 6f)) * 0.20f * Mathf.Exp(-(seconds - 0.22f) * 1.1f);
      pin.Position = new Vector3(0f, (1.8f * (1f - (fall * fall))) + bounce, 0f);
      pin.Scale = Vector3.One * 1.35f * leave;
      for (var i = 0; i < waves.Length; i++) {
        var wave = Mathf.PosMod(((seconds - 0.22f) * 0.85f) + (i * 0.5f), 1f);
        var size = seconds < 0.22f ? 0.001f : Mathf.Lerp(0.25f, 2.0f, wave) * leave;
        waves[i].Scale = new Vector3(size, Mathf.Max(0.001f, 1f - wave), size);
      }
    }), 0f, 2.6f, 2.6f);
    tween.TweenCallback(Callable.From(root.QueueFree));
  }

  // Numbers ------------------------------------------------------------------------------------------------------------------------------

  private Label3D Take(string text, Color color) {
    Label3D? label = null;
    while (label == null && _numbers.TryPop(out var spare)) label = IsInstanceValid(spare) ? spare : null;
    label ??= new Label3D {
      Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = ThemeDB.GetProjectTheme()?.DefaultFont ?? ThemeDB.FallbackFont,
      FontSize = 32, OutlineSize = 10, PixelSize = 0.0085f, NoDepthTest = true, RenderPriority = 20, OutlineRenderPriority = 19,
    };
    (label.Text, label.Modulate, label.OutlineModulate) = (text, color, _outline);
    return label;
  }

  private void PutBack(Label3D label) {
    if (!IsInstanceValid(label)) return;
    label.GetParent()?.RemoveChild(label);
    if (Board.IsInsideTree() && _numbers.Count < SPARE_NUMBERS) _numbers.Push(label);
    else label.QueueFree();
  }

  /// <summary>Throws the spare numbers away.</summary>
  public void Empty() {
    while (_numbers.TryPop(out var label)) if (IsInstanceValid(label)) label.QueueFree();
  }
}
