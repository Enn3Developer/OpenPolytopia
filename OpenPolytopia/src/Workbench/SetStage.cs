namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// Some pieces of the player on a turntable: two units, the hall of the capital, and the crest next to it. Paint falls on them drop by drop, stands
/// are swapped in the air, and whoever wants to see the other side turns the table with the mouse.
/// </summary>
public sealed partial class SetStage : TinyStage {
  private const float SCALE = 222f, PITCH = -21f, AIM = 0.61f;
  private const float DISC_TOP = 0.15f;
  /// <summary>Units look straight ahead, and have to be turned to the player. Buildings are made to be seen from there.</summary>
  private const float FACING = Mathf.Pi * 0.25f;
  /// <summary>How long a drop falls, how long a piece wobbles after it, and between one piece and the next.</summary>
  private const float FALL = 0.24f, WOBBLE = 0.60f, NEXT = 0.13f;
  /// <summary>How long a piece is in the air when it gets another stand, and how long the crest takes to turn around.</summary>
  private const float SWAP = 0.42f, FLIP = 0.40f;
  private const float DROP_FROM = 1.35f;
  /// <summary>How fast the table turns by itself for a moment when somebody opens the window, and how soon it stops.</summary>
  private const float WELCOME = 2.6f, FRICTION = 2.4f, DRAG = 0.011f;

  /// <summary>What is happening to a piece.</summary>
  private enum Act { None, Paint, Stand, Crest, Cheer }

  private sealed class Actor(Func<ModelLibrary, Kit, Color, Node3D> make, Vector3 place, float yaw, float size, float height, bool dances) {
    public Func<ModelLibrary, Kit, Color, Node3D> Make => make;
    public Vector3 Place => place;
    public float Yaw => yaw;
    public float Size => size;
    public float Height => height;
    public bool Dances => dances;
    public Node3D? Node;
    public Act Act;
    /// <summary>Since when; before 0 it waits for its turn.</summary>
    public float Time;
    public bool HasChanged;
    public int Landings;
    public Node3D? Drop;
  }

  private sealed record Splash(Node3D Node, Vector3 From, Vector3 Speed, float Size) {
    public float Time { get; set; }
  }

  private readonly TribeType _tribe;
  private readonly List<Actor> _actors = [];
  private readonly List<Splash> _splashes = [];
  private Node3D _disc = null!;
  private Kit _kit;
  private Color _color;
  /// <summary>It comes around just as far as it takes to have everybody look at the player in the end.</summary>
  private float _turn = -WELCOME / FRICTION, _speed = WELCOME;
  private bool _dragging;

  public SetStage() : this(TribeType.Imperius, default, Colors.White) { }

  public SetStage(TribeType tribe, Kit kit, Color color) : base(new Room(225f, 225f, 236f, 214f), SCALE, PITCH, AIM) {
    (_tribe, _kit, _color) = (tribe, kit, color);
    CustomMinimumSize = new Vector2(430f, 424f);
    MouseFilter = MouseFilterEnum.Stop;
    MouseDefaultCursorShape = CursorShape.Drag;
  }

  /// <summary>A place on the disc, for who looks at it: how far to the right, and how far to the front.</summary>
  private static Vector3 Spot(float right, float front) => new Vector3(right + front, 0f, front - right) * 0.7071f;

  protected override void Furnish() {
    _disc = Bring("table/turntable", Colors.White);
    var land = ModelLibrary.TribeFile(_tribe);
    _actors.Add(new Actor((models, kit, color) => models.PlaceUnit(TroopType.Warrior, _tribe, color, stand: Crests.StandOf(kit)), Spot(-0.34f, 0.30f), FACING, 1f, 0.72f, dances: true));
    _actors.Add(new Actor((models, kit, color) => models.PlaceUnit(TroopType.Rider, _tribe, color, stand: Crests.StandOf(kit)), Spot(0.30f, 0.36f), FACING, 1f, 0.80f, dances: true));
    _actors.Add(new Actor((models, _, color) => models[$"cities/{land}_hall"].Place(color), Spot(-0.16f, -0.36f), 0f, 1.15f, 0.66f, dances: false));
    _actors.Add(new Actor(Flagpole, Spot(0.42f, -0.30f), 0f, 1.45f, 0.70f, dances: false));
    foreach (var actor in _actors) Rebuild(actor);
    Wake();
  }

  private static Node3D Flagpole(ModelLibrary models, Kit kit, Color color) {
    var pole = models["cities/capital_pole"];
    var root = pole.Place(color);
    var crest = Crests.Build(models, kit, color);
    crest.Transform = Crests.On(pole.Sockets["crest"]);
    root.AddChild(crest);
    return root;
  }

  private void Rebuild(Actor actor) {
    actor.Node?.QueueFree();
    actor.Node = Bring(models => actor.Make(models, _kit, _color));
  }

  // What happens ---------------------------------------------------------------------------------------------------------------------

  /// <summary>Shows what has just been changed.</summary>
  public void Show(Kit kit, Color color) {
    var (before, was) = (_kit, _color);
    (_kit, _color) = (kit, color);
    if (_actors.Count == 0) return;
    var turn = 0;
    foreach (var actor in _actors) {
      var act = color != was ? Act.Paint : !actor.Dances ? before == kit || actor != _actors[^1] ? Act.None : Act.Crest : before.Stand != kit.Stand ? Act.Stand : Act.None;
      // The crest stands on nothing, but its rim is made of the same wood.
      if (act == Act.None) continue;
      Begin(actor, act, act == Act.Crest ? 0f : NEXT * turn++);
    }
    if (before.Cheer != kit.Cheer && color == was) Cheer();
    Wake();
  }

  /// <summary>Lets them celebrate, one a little after the other.</summary>
  public void Cheer() {
    var turn = 0;
    foreach (var actor in _actors.Where(actor => actor.Dances)) Begin(actor, Act.Cheer, 0.16f * turn++);
    Wake();
  }

  private void Begin(Actor actor, Act act, float delay) {
    // Whatever was still on its way counts as done.
    if (actor.Act != Act.None && !actor.HasChanged) Rebuild(actor);
    actor.Drop?.QueueFree();
    (actor.Act, actor.Time, actor.HasChanged, actor.Landings, actor.Drop) = (act, -delay, act == Act.Cheer, 0, null);
  }

  public override void _GuiInput(InputEvent @event) {
    switch (@event) {
      case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
        _dragging = button.Pressed;
        if (button.Pressed) _speed = 0f;
        AcceptEvent();
        break;
      case InputEventMouseMotion motion when _dragging:
        _turn += motion.Relative.X * DRAG;
        _speed = Mathf.Clamp(motion.Velocity.X * DRAG * 0.55f, -7f, 7f);
        Wake();
        break;
    }
  }

  protected override bool Move(float delta) {
    if (!_dragging) {
      _turn += _speed * delta;
      _speed *= Mathf.Exp(-FRICTION * delta);
      if (Mathf.Abs(_speed) < 0.02f) _speed = 0f;
    }
    foreach (var actor in _actors) {
      if (actor.Act == Act.None) continue;
      actor.Time += delta;
      Advance(actor);
    }
    for (var i = _splashes.Count - 1; i >= 0; i--) {
      _splashes[i].Time += delta;
      if (_splashes[i].Time < 0.55f) continue;
      _splashes[i].Node.QueueFree();
      _splashes.RemoveAt(i);
    }
    return _dragging || _speed != 0f || _splashes.Count > 0 || _actors.Exists(actor => actor.Act != Act.None);
  }

  private void Advance(Actor actor) {
    var time = actor.Time;
    if (time < 0f) return;
    switch (actor.Act) {
      case Act.Paint:
        if (time < FALL) actor.Drop ??= Bring("fx/paint_drop", _color);
        else if (!actor.HasChanged) {
          actor.Drop?.QueueFree();
          (actor.Drop, actor.HasChanged) = (null, true);
          Rebuild(actor);
          Splatter(actor);
          SoundManager.Instance?.PlaySplash();
        }
        if (time >= FALL + WOBBLE) actor.Act = Act.None;
        break;
      case Act.Stand:
        if (time >= SWAP * 0.5f && !actor.HasChanged) {
          actor.HasChanged = true;
          Rebuild(actor);
        }
        if (time < SWAP) break;
        SoundManager.Instance?.PlayKnock(0.45f);
        actor.Act = Act.None;
        break;
      case Act.Crest:
        if (time >= FLIP * 0.5f && !actor.HasChanged) {
          actor.HasChanged = true;
          Rebuild(actor);
          SoundManager.Instance?.PlayKnock(0.30f, 1.5f);
        }
        if (time >= FLIP) actor.Act = Act.None;
        break;
      case Act.Cheer: {
        var step = Cheers.At(_kit.Cheer, time);
        var landings = step?.Landings ?? Cheers.LandingsOf(_kit.Cheer);
        if (landings > actor.Landings) {
          actor.Landings = landings;
          if (step is { Knock: > 0f } landed) SoundManager.Instance?.PlayKnock(landed.Knock);
        }
        if (step == null) actor.Act = Act.None;
        break;
      }
    }
  }

  /// <summary>What doesn't stay on the piece.</summary>
  private void Splatter(Actor actor) {
    for (var i = 0; i < 7; i++) {
      var angle = (Mathf.Tau * i / 7f) + (actor.Place.X * 3f);
      var push = 0.55f + (0.25f * Mathf.PosMod(i * 0.618f, 1f));
      _splashes.Add(new Splash(Bring("fx/paint_drop", _color), actor.Place + new Vector3(0f, DISC_TOP + (actor.Height * 0.75f), 0f), new Vector3(Mathf.Cos(angle) * push, 1.5f + (0.5f * Mathf.PosMod(i * 0.37f, 1f)), Mathf.Sin(angle) * push), 0.36f + (0.14f * Mathf.PosMod(i * 0.77f, 1f))));
    }
  }

  // Where everything is ----------------------------------------------------------------------------------------------------------------

  protected override void Pose() {
    if (_disc == null) return;
    var table = new Transform3D(new Basis(Vector3.Up, _turn), Vector3.Zero);
    _disc.Transform = table;
    foreach (var actor in _actors) {
      if (actor.Node is not { } node) continue;
      var foot = new Vector3(0f, DISC_TOP, 0f) + actor.Place;
      // They look at whoever is in front of the table, as long as nobody turns it.
      node.Transform = table * new Transform3D(new Basis(Vector3.Up, actor.Yaw), foot) * PoseOf(actor) * new Transform3D(Basis.FromScale(Vector3.One * actor.Size), Vector3.Zero);
      if (actor.Drop is not { } drop) continue;
      var t = Mathf.Clamp(actor.Time / FALL, 0f, 1f);
      drop.Transform = table * new Transform3D(Basis.FromScale(new Vector3(0.9f, 1.15f, 0.9f)), foot + new Vector3(0f, Mathf.Lerp(DROP_FROM, actor.Height * 0.8f, t * t), 0f));
    }
    foreach (var splash in _splashes) {
      var t = splash.Time;
      splash.Node.Transform = table * new Transform3D(Basis.FromScale(Vector3.One * splash.Size * Mathf.Max(0.01f, 1f - (t / 0.55f))), splash.From + (splash.Speed * t) + new Vector3(0f, -4.6f * t * t, 0f));
    }
  }

  private Transform3D PoseOf(Actor actor) {
    var time = actor.Time;
    if (time < 0f) return Transform3D.Identity;
    switch (actor.Act) {
      case Act.Paint when time >= FALL: {
        var since = time - FALL;
        var swing = Mathf.Cos(since * 19f) * Mathf.Exp(-since * 7f);
        return new Transform3D(Basis.FromScale(new Vector3(1f + (0.16f * swing), 1f - (0.24f * swing), 1f + (0.16f * swing))), Vector3.Zero);
      }
      case Act.Stand: {
        var t = Mathf.Clamp(time / SWAP, 0f, 1f);
        return new Transform3D(new Basis(Vector3.Back, Mathf.Sin(t * Mathf.Pi) * 0.12f), new Vector3(0f, 4f * t * (1f - t) * 0.34f, 0f));
      }
      case Act.Crest: {
        // In the moment in which it can only be seen from the side it's another one.
        var t = Mathf.Clamp(time / FLIP, 0f, 1f);
        return new Transform3D(new Basis(Vector3.Up, Mathf.Pi * (t < 0.5f ? t : t - 1f)), new Vector3(0f, Mathf.Sin(t * Mathf.Pi) * 0.05f, 0f));
      }
      case Act.Cheer:
        return Cheers.At(_kit.Cheer, time, middle: actor.Height * 0.42f)?.Pose ?? Transform3D.Identity;
      default:
        return Transform3D.Identity;
    }
  }
}
