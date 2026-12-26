namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// Some pieces of the player on a turntable: two units, the hall of the capital, and the crest next to it. Paint falls on them drop by drop, stands
/// are swapped in the air, the crest turns around its pole, and whoever wants to see the other side turns the table with the mouse. However fast
/// somebody goes through the drawers, nothing changes before something has happened to it, and nothing starts over: it goes on from where it is.
/// </summary>
public sealed partial class SetStage : TinyStage {
  private const float SCALE = 222f, PITCH = -21f, AIM = 0.61f;
  private const float DISC_TOP = 0.15f;
  /// <summary>Units look straight ahead, and have to be turned to the player. Buildings are made to be seen from there.</summary>
  private const float FACING = Mathf.Pi * 0.25f;
  /// <summary>How much later each piece gets its turn than the one before it.</summary>
  private const float NEXT = 0.13f;
  /// <summary>Paint comes from where nobody can see it, as fast as everything else falls on this table.</summary>
  private const float DROP_FROM = 2.05f, GRAVITY = 21f;
  /// <summary>How fast the table turns by itself for a moment when somebody opens the window, and how soon it stops.</summary>
  private const float WELCOME = 2.6f, FRICTION = 2.4f, DRAG = 0.011f;

  /// <summary>How a piece looks.</summary>
  internal readonly record struct Look(Kit Kit, Color Color);

  private sealed record Splash(Node3D Node, Vector3 From, Vector3 Speed, float Size) {
    public float Time { get; set; }
  }

  private readonly TribeType _tribe;
  private readonly List<Actor> _actors = [];
  private readonly List<Splash> _splashes = [];
  private Node3D _disc = null!;
  /// <summary>How all of them are going to look in the end.</summary>
  private Look _look;
  /// <summary>It comes around just as far as it takes to have everybody look at the player in the end.</summary>
  private float _turn = -WELCOME / FRICTION, _speed = WELCOME;
  private bool _dragging;

  public SetStage() : this(TribeType.Imperius, default, Colors.White) { }

  public SetStage(TribeType tribe, Kit kit, Color color) : base(new Room(225f, 225f, 264f, 214f), SCALE, PITCH, AIM) {
    (_tribe, _look) = (tribe, new Look(kit, color));
    CustomMinimumSize = new Vector2(430f, 424f);
    MouseFilter = MouseFilterEnum.Stop;
    MouseDefaultCursorShape = CursorShape.Drag;
  }

  /// <summary>Everything on the table, and how it looks at the moment.</summary>
  internal IEnumerable<(Node3D Node, Look Look)> Pieces => _actors.Select(actor => (actor.Node, actor.Now));

  /// <summary>A place on the disc, for who looks at it: how far to the right, and how far to the front.</summary>
  private static Vector3 Spot(float right, float front) => new Vector3(right + front, 0f, front - right) * 0.7071f;

  protected override void Furnish() {
    _disc = Bring("table/turntable", Colors.White);
    _actors.Add(new Dancer(this, TroopType.Warrior, Spot(-0.34f, 0.30f), 0.72f));
    _actors.Add(new Dancer(this, TroopType.Rider, Spot(0.30f, 0.36f), 0.80f));
    _actors.Add(new Hall(this, Spot(-0.16f, -0.36f)));
    _actors.Add(new Sign(this, Spot(0.36f, -0.36f)));
    foreach (var actor in _actors) actor.Wear(_look);
    Wake();
  }

  // What happens ---------------------------------------------------------------------------------------------------------------------

  /// <summary>Shows what has just been changed.</summary>
  public void Show(Kit kit, Color color) {
    var before = _look;
    _look = new Look(kit, color);
    if (_actors.Count == 0) return;
    var turn = 0;
    foreach (var actor in _actors.Where(actor => actor.HasToChange && !actor.IsBusy)) actor.Wait = NEXT * turn++;
    if (before.Kit.Cheer != kit.Cheer && color == before.Color) Cheer();
    Wake();
  }

  /// <summary>Lets them celebrate, one a little after the other.</summary>
  public void Cheer() {
    var turn = 0;
    foreach (var dancer in _actors.OfType<Dancer>()) dancer.Dance(_look.Kit.Cheer, 0.16f * turn++);
    Wake();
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
    var moves = _dragging || _speed != 0f;
    foreach (var actor in _actors) moves |= actor.Move(delta);
    for (var i = _splashes.Count - 1; i >= 0; i--) {
      _splashes[i].Time += delta;
      if (_splashes[i].Time < 0.55f) continue;
      _splashes[i].Node.QueueFree();
      _splashes.RemoveAt(i);
    }
    return moves || _splashes.Count > 0;
  }

  protected override void Pose() {
    if (_disc == null) return;
    var table = new Transform3D(new Basis(Vector3.Up, _turn), Vector3.Zero);
    _disc.Transform = table;
    // They look at whoever is in front of the table, as long as nobody turns it.
    foreach (var actor in _actors) actor.Pose(table);
    foreach (var splash in _splashes) {
      var t = splash.Time;
      splash.Node.Transform = table * new Transform3D(Basis.FromScale(Vector3.One * splash.Size * Mathf.Max(0.01f, 1f - (t / 0.55f))), splash.From + (splash.Speed * t) + new Vector3(0f, -4.6f * t * t, 0f));
    }
  }

  /// <summary>What doesn't stay on the piece.</summary>
  /// <param name="place">Where it has hit something.</param>
  /// <param name="color">The paint.</param>
  /// <param name="away">Where most of it goes.</param>
  private void Splatter(Vector3 place, Color color, Vector3 away) {
    for (var i = 0; i < 7; i++) {
      var angle = (Mathf.Tau * i / 7f) + (place.X * 3f);
      var push = 0.55f + (0.25f * Mathf.PosMod(i * 0.618f, 1f));
      _splashes.Add(new Splash(Bring("fx/paint_drop", color), place, away + new Vector3(Mathf.Cos(angle) * push, 1.5f + (0.5f * Mathf.PosMod(i * 0.37f, 1f)), Mathf.Sin(angle) * push), 0.36f + (0.14f * Mathf.PosMod(i * 0.77f, 1f))));
    }
  }

  // Who is on the table --------------------------------------------------------------------------------------------------------------

  /// <summary>Something that swings around the place where it wants to be, until it comes to rest there. It's the same however often one looks.</summary>
  /// <param name="pace">How fast it swings.</param>
  /// <param name="loss">How soon it stops.</param>
  private struct Spring(float pace, float loss) {
    public float Value, Speed;

    public void Move(float delta, float goal = 0f) {
      var way = Value - goal;
      var (sin, cos) = (Mathf.Sin(pace * delta), Mathf.Cos(pace * delta));
      var (left, swing) = (Mathf.Exp(-loss * delta), (Speed + (loss * way)) / pace);
      (Value, Speed) = (goal + (left * ((way * cos) + (swing * sin))), left * ((Speed * cos) - (((loss * swing) + (pace * way)) * sin)));
    }

    /// <summary>Whether nobody could see it move any more. Then it doesn't.</summary>
    public bool Rests(float goal = 0f) {
      if (Mathf.Abs(Value - goal) > 0.002f || Mathf.Abs(Speed) > 0.03f) return false;
      (Value, Speed) = (goal, 0f);
      return true;
    }
  }

  /// <summary>A piece. It looks the way it does until something happens to it.</summary>
  private abstract class Actor(SetStage stage, Vector3 place, float yaw, float size) {
    private Node3D? _drop;
    private Color _paint;
    private float _falling;
    protected Spring Squash = new(19f, 7f);

    protected SetStage Stage => stage;
    public Node3D Node { get; private set; } = null!;
    public Look Now { get; private set; }
    /// <summary>How long it still waits for its turn.</summary>
    public float Wait { get; set; }

    /// <summary>What can be seen of a set on this piece, apart from the paint.</summary>
    protected virtual Kit Part(Kit kit) => default;
    protected abstract Node3D Make(ModelLibrary models, Look look);
    /// <summary>Where a drop lands, seen from its foot.</summary>
    protected abstract Vector3 Mark { get; }
    /// <summary>Where most of a drop goes when it lands.</summary>
    protected virtual Vector3 Away => Vector3.Zero;
    /// <summary>What happens to it so that it can look different. It's asked as long as it doesn't.</summary>
    protected virtual void Change() { }
    protected virtual void Hit() => Squash.Speed += 31f;
    protected virtual Transform3D Stance => Transform3D.Identity;

    private bool HasToBePainted => Now.Color != stage._look.Color;
    private bool HasToTurnInto => Part(Now.Kit) != Part(stage._look.Kit);
    public bool HasToChange => HasToBePainted || HasToTurnInto;
    /// <summary>Whether something is already on its way to it: then it sees for itself what is still to do after that.</summary>
    public virtual bool IsBusy => Wait > 0f || _drop != null;

    public void Wear(Look look) {
      Node?.QueueFree();
      Now = look;
      Node = stage.Bring(models => Make(models, look));
    }

    /// <summary>Goes on for a while. Returns whether there is still something to see.</summary>
    public virtual bool Move(float delta) {
      if (Wait > 0f) Wait -= delta;
      else if (_drop != null) Fall(delta);
      else if (HasToBePainted) (_paint, _falling, _drop) = (stage._look.Color, 0f, stage.Bring("fx/paint_drop", stage._look.Color));
      else if (HasToTurnInto) Change();
      Squash.Move(delta);
      return !Squash.Rests() || Wait > 0f || _drop != null || HasToChange;
    }

    private void Fall(float delta) {
      _falling += delta;
      if (Height > 0f) return;
      _drop!.QueueFree();
      _drop = null;
      Wear(Now with { Color = _paint });
      stage.Splatter(place + Mark + new Vector3(0f, DISC_TOP, 0f), _paint, Away);
      Hit();
      SoundManager.Instance?.PlaySplash();
    }

    /// <summary>How far above its mark the drop is.</summary>
    private float Height => DROP_FROM - DISC_TOP - Mark.Y - (0.5f * GRAVITY * _falling * _falling);

    public void Pose(Transform3D table) {
      var foot = new Vector3(0f, DISC_TOP, 0f) + place;
      var (wide, tall) = (1f + (0.16f * Squash.Value), 1f - (0.24f * Squash.Value));
      Node.Transform = table * new Transform3D(new Basis(Vector3.Up, yaw), foot) * Stance * new Transform3D(Basis.FromScale(new Vector3(wide, tall, wide) * size), Vector3.Zero);
      if (_drop != null) _drop.Transform = table * new Transform3D(Basis.FromScale(new Vector3(0.9f, 1.15f, 0.9f)), foot + Mark + new Vector3(0f, Mathf.Max(0f, Height), 0f));
    }
  }

  private sealed class Hall(SetStage stage, Vector3 place) : Actor(stage, place, 0f, 1.15f) {
    protected override Vector3 Mark => new(0f, 0.53f, 0f);
    protected override Node3D Make(ModelLibrary models, Look look) => models[$"cities/{ModelLibrary.TribeFile(Stage._tribe)}_hall"].Place(look.Color);
  }

  /// <summary>A unit. It jumps to get another stand, and dances when somebody wants to see that.</summary>
  private sealed class Dancer(SetStage stage, TroopType type, Vector3 place, float height) : Actor(stage, place, FACING, 1f) {
    /// <summary>How long it bends its knees, how long it's in the air, how high it gets, and how soon it's done with whatever it did before.</summary>
    private const float CROUCH = 0.07f, JUMP = 0.42f, HIGH = 0.34f, BLEND = 0.12f;
    private bool _jumps, _hasChanged;
    private Cheer? _dance;
    /// <summary>Since when; before 0 it waits for its turn.</summary>
    private float _time;
    /// <summary>For how long, and where it was when it began.</summary>
    private float _since = BLEND;
    private Transform3D _from = Transform3D.Identity;
    private int _landings;

    protected override Vector3 Mark => new(0f, height * 0.8f, 0f);
    protected override Kit Part(Kit kit) => new() { Stand = kit.Stand };
    protected override Node3D Make(ModelLibrary models, Look look) => models.PlaceUnit(type, Stage._tribe, look.Color, stand: Crests.StandOf(look.Kit));
    public override bool IsBusy => base.IsBusy || _jumps;

    protected override void Change() {
      if (_jumps) return;
      Begin(null, 0f);
      (_jumps, _hasChanged) = (true, false);
      Squash.Speed += 15f;
    }

    public void Dance(Cheer cheer, float delay) => Begin(cheer, -delay);

    private void Begin(Cheer? dance, float time) => (_from, _since, _dance, _time, _landings, _jumps) = (Stance, 0f, dance, time, 0, false);

    public override bool Move(float delta) {
      (_time, _since) = (_time + delta, _since + delta);
      if (_jumps) Jump();
      else if (_dance is { } dance && _time >= 0f) Dance(dance);
      return base.Move(delta) || _jumps || _dance != null || _since < BLEND;
    }

    private void Jump() {
      if (_time >= CROUCH + (JUMP * 0.5f) && !_hasChanged) {
        _hasChanged = true;
        Wear(Now with { Kit = Stage._look.Kit });
      }
      if (_time < CROUCH + JUMP) return;
      _jumps = false;
      Squash.Speed += 17f;
      SoundManager.Instance?.PlayKnock(0.45f);
    }

    private void Dance(Cheer dance) {
      var step = Cheers.At(dance, _time);
      var landings = step?.Landings ?? Cheers.LandingsOf(dance);
      if (landings > _landings) {
        _landings = landings;
        if (step is { Knock: > 0f } landed) SoundManager.Instance?.PlayKnock(landed.Knock);
      }
      if (step == null) _dance = null;
    }

    protected override Transform3D Stance {
      get {
        var stance = Transform3D.Identity;
        if (_jumps) {
          var t = Mathf.Clamp((_time - CROUCH) / JUMP, 0f, 1f);
          stance = new Transform3D(new Basis(Vector3.Back, Mathf.Sin(t * Mathf.Pi) * 0.12f), new Vector3(0f, 4f * t * (1f - t) * HIGH, 0f));
        }
        else if (_dance is { } dance && _time >= 0f) stance = Cheers.At(dance, _time, middle: height * 0.42f)?.Pose ?? stance;
        return _since < BLEND ? _from.InterpolateWith(stance, Mathf.SmoothStep(0f, BLEND, _since)) : stance;
      }
    }
  }

  /// <summary>
  /// The crest on its pole. For another one the pole turns around itself, and the new one comes around on the other side. The plaque hangs on two
  /// cords and leans against a peg: it flies out as long as the pole turns, and knocks against the wood when it falls back.
  /// </summary>
  private sealed class Sign(SetStage stage, Vector3 place) : Actor(stage, place, 0f, SIZE) {
    private const float SIZE = 1.64f, MIDDLE = 0.465f;
    /// <summary>How far above the middle of the plaque its cords are, and how far the peg behind it lets it look up, in radians.</summary>
    private const float CORDS = 0.36f, LEAN = 0.36f;
    private Spring _turn = new(7f, 4.6f), _swing = new(12f, 4.0f);
    /// <summary>How many times it has to turn halfway around, and how often its other side has come to the front already.</summary>
    private int _turns, _sides;
    private Node3D _plaque = null!;
    private Transform3D _rest;

    protected override Vector3 Mark => new Vector3(0.045f, MIDDLE, 0.045f) * SIZE;
    protected override Vector3 Away => new(0.45f, -0.5f, 0.45f);
    protected override Kit Part(Kit kit) => kit with { Paint = 0, Cheer = default };

    protected override Node3D Make(ModelLibrary models, Look look) {
      var pole = models["table/crest_pole"];
      var root = pole.Place(look.Color);
      _plaque = Crests.Build(models, look.Kit, look.Color);
      _rest = Crests.On(pole.Sockets["crest"], lean: 0f);
      root.AddChild(_plaque);
      Hang();
      return root;
    }

    /// <summary>If another side is still to come, that's where the newest crest is going to be.</summary>
    protected override void Change() {
      if (_turns == _sides) _turns++;
    }

    protected override void Hit() {
      _swing.Speed += 5.5f;
      Squash.Speed += 9f;
    }

    public override bool Move(float delta) {
      var moves = base.Move(delta);
      _turn.Move(delta, Mathf.Pi * _turns);
      if (_turn.Value > (_sides + 0.5f) * Mathf.Pi) {
        // In the moment in which it can only be seen from the side it's another one.
        _sides++;
        Wear(Now with { Kit = Stage._look.Kit });
      }
      var (goal, before) = (0.0007f * _turn.Speed * _turn.Speed, _swing.Value);
      _swing.Move(delta, goal);
      if (before * _swing.Value < 0f && Mathf.Abs(_swing.Speed) > 0.5f) SoundManager.Instance?.PlayKnock(Mathf.Min(0.35f, Mathf.Abs(_swing.Speed) * 0.09f), 1.5f);
      Hang();
      return !_turn.Rests(Mathf.Pi * _turns) | !_swing.Rests(goal) || moves;
    }

    /// <summary>It can't swing through the peg.</summary>
    private void Hang() {
      var cords = new Vector3(0f, CORDS, 0f);
      var swing = new Basis(Vector3.Right, -LEAN - Mathf.Abs(_swing.Value));
      _plaque.Transform = _rest * new Transform3D(swing, cords - (swing * cords));
    }

    protected override Transform3D Stance => new(new Basis(Vector3.Up, _turn.Value - (Mathf.Pi * _sides)), Vector3.Zero);
  }
}
