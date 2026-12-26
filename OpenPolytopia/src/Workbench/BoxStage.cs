namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>Whether somebody gets into a box.</summary>
internal enum BoxState { Locked, Ready, Open }

/// <summary>
/// The box of a special edition on the turntable. As long as nobody has the key it only rattles. With the key at hand something in there can't wait any
/// more; and when it turns, the lock jumps off, nobody sees where the lid goes, the sides fall open, and there they are. Everybody who was in there comes
/// by once. After that, whoever knocks gets to see the next two.
/// </summary>
internal sealed partial class BoxStage : TinyStage {
  private const float SCALE = 197f, PITCH = -23f, AIM = 0.60f;
  /// <summary>As the box has been built: how high the disc is, where the hinges are, how far the sides are from the middle, and how high they are.</summary>
  private const float DISC_TOP = 0.15f, HINGE = 0.046f, SIDE = 0.436f, HIGH = 0.66f;
  /// <summary>It shows its front, and a bit of its side. Pieces look at the player.</summary>
  private const float YAW = 0.42f, FACING = Mathf.Pi * 0.25f;
  private const float GRAVITY = 15f;
  private const float FRICTION = 2.4f, DRAG = 0.011f;
  /// <summary>Boxes come from where nobody can see them, and leave the same way: from how high, how long it takes, how fast somebody takes one away, and how much later the next one falls.</summary>
  private const float DROP_FROM = 2.5f, DROP = 0.47f, LIFT = 6.5f, GAP = 0.24f;
  /// <summary>What has to be seen of the table, and above it as long as nothing goes further up.</summary>
  private const float ABOVE = 292f, BELOW = 188f, BESIDE = 230f;
  /// <summary>How often something inside knocks.</summary>
  private const float IMPATIENCE = 1.9f;
  /// <summary>How long two of them stay before the next ones come by.</summary>
  private const float NEXT = 1.05f;
  /// <summary>How far whoever is long or wide may reach from where it stands, and how far a ship.</summary>
  private const float ROOM = 0.50f, BERTH = 0.37f;

  /// <summary>Everybody who fits in front. The others stand behind them.</summary>
  private static readonly HashSet<TroopType> _people = [
    TroopType.Warrior, TroopType.Archer, TroopType.Defender, TroopType.Swordsman, TroopType.MindBender, TroopType.Cloak, TroopType.Dagger, TroopType.IceArcher, TroopType.Mooni, TroopType.DragonEgg, TroopType.Amphibian, TroopType.Mermaid,
    TroopType.MermaidArcher, TroopType.MermaidDefender, TroopType.Swordsmaid, TroopType.Scuba, TroopType.Siren, TroopType.MermaidDagger, TroopType.Shaman, TroopType.Kiton, TroopType.Phychi, TroopType.Mantis, TroopType.Moth, TroopType.Larva,
    TroopType.InsectEgg, TroopType.Boomchi,
  ];

  private readonly List<Box> _boxes = [];
  private float _turn, _speed, _dragged;
  private bool _dragging;

  /// <summary>The key has turned, and everybody can see what was in there.</summary>
  public event Action? Opened;
  /// <summary>Somebody has knocked on a box that they have the key for.</summary>
  public event Action? Touched;

  private Box? Current => _boxes.Count > 0 ? _boxes[^1] : null;
  /// <summary>What can be seen of the box that is on the table, or on its way there.</summary>
  internal (TribeType Tribe, BoxState State, bool IsBusy)? Now => Current is { } box ? (box.Tribe, box.State, box.IsBusy) : null;

  public BoxStage() : base(new Room(BESIDE, BESIDE, ABOVE, BELOW), SCALE, PITCH, AIM) {
    CustomMinimumSize = new Vector2(430f, 424f);
    MouseFilter = MouseFilterEnum.Stop;
    MouseDefaultCursorShape = CursorShape.PointingHand;
  }

  private Node3D _disc = null!;

  protected override void Furnish() {
    _disc = Bring("table/turntable", Colors.White);
    foreach (var box in _boxes) box.Build();
    LookUp();
    Wake();
  }

  /// <summary>As long as something is in the air there is more to see: up to the edge of the window.</summary>
  private void LookUp() {
    var above = _boxes.Exists(box => box.IsBusy) ? Mathf.Max(ABOVE, GetGlobalTransformWithCanvas().Origin.Y + (Size.Y * 0.5f)) : ABOVE;
    Reframe(new Room(BESIDE, BESIDE, above, BELOW));
  }

  /// <summary>Puts another box on the table; the one that was there has to go.</summary>
  /// <param name="edition">Whose box it is, and which pieces stand in it at the moment if it's open.</param>
  /// <param name="state">Whether it's locked.</param>
  /// <param name="kit">What else there is to see of a set.</param>
  /// <param name="color">The paint.</param>
  public void Show(Edition edition, BoxState state, Kit kit, Color color) {
    // Whether somebody has the key can't be seen from outside. A box that is open isn't the same any more.
    if (Current is { } now && now.Tribe == edition.Tribe && (now.IsOpening || (now.State == BoxState.Open) == (state == BoxState.Open))) {
      if (!now.IsOpening) now.State = state;
      now.Wear(edition);
      Start();
      return;
    }
    Current?.Leave();
    var next = new Box(this, edition, state, kit, color) { Arrives = _boxes.Count > 0 ? -GAP : null };
    _boxes.Add(next);
    (_turn, _speed) = (0f, _boxes.Count > 1 ? 0f : _speed);
    if (_disc == null) return;
    next.Build();
    LookUp();
    Start();
  }

  /// <summary>Something begins to move. Whatever has just been put there goes to its place, or out of sight, before anybody can see it.</summary>
  private void Start() {
    Wake();
    Arrange();
  }

  /// <summary>Turns the key. If the box is still on its way down, it waits for it next to the lock.</summary>
  /// <returns>Whether there is a lock for it.</returns>
  public bool Open() {
    if (Current is not { State: BoxState.Ready, IsOpening: false } box) return false;
    box.Unlock();
    LookUp();
    Start();
    return true;
  }

  /// <summary>Somebody touches what is on the table.</summary>
  private void Poke() {
    if (Current is not { IsBusy: false } box) return;
    if (box.State == BoxState.Ready) Touched?.Invoke();
    else box.Poke();
    Wake();
  }

  public override void _GuiInput(InputEvent @event) {
    switch (@event) {
      case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
        _dragging = button.Pressed;
        if (button.Pressed) (_speed, _dragged) = (0f, 0f);
        else if (_dragged < 5f) Poke();
        AcceptEvent();
        break;
      case InputEventMouseMotion motion when _dragging:
        _dragged += motion.Relative.Length();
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
    foreach (var box in _boxes.ToList()) {
      moves |= box.Move(delta);
      if (!box.HasLeft) continue;
      box.Remove();
      _boxes.Remove(box);
    }
    if (!_boxes.Exists(box => box.IsBusy)) LookUp();
    return moves;
  }

  protected override void Pose() {
    if (_disc == null) return;
    var table = new Transform3D(new Basis(Vector3.Up, _turn), Vector3.Zero);
    _disc.Transform = table;
    foreach (var box in _boxes) box.Pose(table);
  }

  private Vector3 SocketOf(string model, string socket) => Model(model).Sockets[socket].Origin;

  /// <summary>A place on the disc, for who looks at it: how far to the right, and how far to the front.</summary>
  private static Vector3 Spot(float right, float front) => new Vector3(right + front, 0f, front - right) * 0.7071f;

  /// <summary>A box, open or not, with everything that comes off it.</summary>
  private sealed class Box(BoxStage stage, Edition edition, BoxState state, Kit kit, Color color) {
    /// <summary>
    /// What happens when, from the moment in which somebody takes the key: it's in the lock, it begins to turn, it has turned; the shackle jumps, the
    /// lock is gone; and after some knocking the lid is.
    /// </summary>
    private const float KEY_IN = 0.52f, TURN = 0.64f, TURNED = 0.92f, SHACKLE = 0.97f, LOCK_OFF = 1.10f, RUMBLE = 1.24f, LID_OFF = 1.94f, DONE = 4.2f;
    /// <summary>From the shackle to the keyhole of the lock, and from the ring of the key to its tip.</summary>
    private const float KEYHOLE = 0.162f, KEY = 0.452f;
    private const int CHIPS = 30;

    private readonly Node3D[] _sides = new Node3D[4];
    private readonly float[] _angle = new float[4], _rate = new float[4];
    private readonly List<Figure> _figures = [];
    private readonly List<Chip> _chips = [];
    private Node3D _floor = null!, _lid = null!, _bust = null!, _lock = null!, _shackle = null!, _key = null!;
    private Spring _squash = new(19f, 7f), _rock = new(24f, 6.5f), _swing = new(11f, 3.2f);
    /// <summary>Since when it is being opened.</summary>
    private float? _opening;
    private float _patience = IMPATIENCE * 0.6f, _leaves = -1f;
    /// <summary>How high it was when somebody took it away.</summary>
    private float _height;
    private int _knocks;
    private Vector3 _hang;
    private readonly TroopType[] _front = Cast(edition.Tribe, inFront: true), _back = Cast(edition.Tribe, inFront: false);
    private Edition _look = edition;
    /// <summary>Which two of them are there, and for how long they have been coming by.</summary>
    private int _shown;
    private float? _parade;

    public TribeType Tribe => edition.Tribe;
    public BoxState State { get; set; } = state;
    /// <summary>How far it has come, in seconds; null when it's there.</summary>
    public float? Arrives { get; init; }
    private float? _coming;
    public bool HasLeft => _leaves >= 0f && Height >= DROP_FROM;
    public bool IsOpening => _opening != null;
    public bool IsBusy => IsOpening || _coming != null || _leaves >= 0f;

    /// <summary>Everybody that a tribe can have, in the order in which one gets to know them. A centipede comes without the rest of it.</summary>
    private static TroopType[] Cast(TribeType tribe, bool inFront) {
      var troops = Almanac.Shared.Troops;
      return [.. Enum.GetValues<TroopType>().Where(type => type != TroopType.Segment && _people.Contains(type) == inFront && troops.IsRegistered(type) && troops.BelongsTo(tribe, type)).OrderBy(ModelLibrary.IsNavalUnit)];
    }

    /// <summary>How far above the table it is.</summary>
    private float Height => _leaves >= 0f ? _height + (LIFT * _leaves) : _coming is { } falling ? DROP_FROM * (1f - Mathf.Pow(Mathf.Max(0f, falling) / DROP, 2f)) : 0f;

    /// <summary>Wherever it is, somebody takes it away. If it's still locked it stays locked.</summary>
    public void Leave() {
      (_height, _coming, _leaves) = (Height, null, 0f);
      if (State != BoxState.Open) _opening = null;
    }

    public void Remove() {
      foreach (var node in (Node3D[])[_floor, .. _sides, _lid, _bust, _lock, _shackle, _key]) node.QueueFree();
      foreach (var figure in _figures) figure.Node.QueueFree();
      foreach (var chip in _chips) chip.Node.QueueFree();
    }

    public void Build() {
      _coming = Arrives;
      Node3D Bring(string model) => stage.Bring(model, color);
      (_floor, _lid, _lock, _shackle, _key) = (Bring("table/box_floor"), Bring("table/box_lid"), Bring("table/box_lock"), Bring("table/box_shackle"), Bring("medals/key"));
      for (var i = 0; i < 4; i++) _sides[i] = Bring(i == 0 ? "table/box_front" : "table/box_side");
      _bust = Bring($"heads/{ModelLibrary.TribeFile(Tribe)}");
      _hang = stage.SocketOf("table/box_front", "lock");
      _figures.Add(new Figure(stage, Spot(-0.42f, 0.10f), 0f, 1.12f, (look, _) => models => models[$"cities/{look.File}_hall"].Place(color)));
      _figures.Add(new Figure(stage, Spot(0.01f, -0.22f), FACING, 1f, (look, which) => models => Stand(models, _back[which % _back.Length], look)));
      _figures.Add(new Figure(stage, Spot(0.40f, 0.20f), FACING, 1f, (look, which) => models => Stand(models, _front[which % _front.Length], look)));
      foreach (var figure in _figures) figure.Dress(_look, _shown);
      if (State == BoxState.Open) ShowAll();
    }

    /// <summary>A piece on the disc, a bit smaller if it needs more room than there is. Ships stand on their keel.</summary>
    private Node3D Stand(ModelLibrary models, TroopType type, Edition look) {
      var (piece, box) = (models.PlaceUnit(type, look, color, stand: Crests.StandOf(kit)), models[ModelLibrary.UnitFile(type, look)].Box);
      var reach = Mathf.Max(Mathf.Max(-box.Position.X, box.End.X), Mathf.Max(-box.Position.Z, box.End.Z));
      var size = Mathf.Min(1f, (ModelLibrary.IsNavalUnit(type) ? BERTH : ROOM) / reach);
      piece.Transform = new Transform3D(Basis.FromScale(Vector3.One * size), new Vector3(0f, Mathf.Max(0f, -box.Position.Y) * size, 0f));
      var root = new Node3D();
      root.AddChild(piece);
      return root;
    }

    /// <summary>The next two take their turn in the air.</summary>
    private void Present(int which, float later) {
      _shown = which;
      for (var i = 1; i < _figures.Count; i++) _figures[i].Turn(_look, which, (i - 1) * later);
    }

    /// <summary>Everybody who was in there comes by once, and at the end the first ones are back.</summary>
    private void March(float before, float delta) {
      _parade = before + delta;
      var now = (int)(_parade.Value / NEXT);
      if (now == (int)(before / NEXT)) return;
      var isOver = now >= Math.Max(_front.Length, _back.Length);
      Present(isOver ? 0 : now, NEXT * 0.5f);
      if (isOver) _parade = null;
    }

    /// <summary>It has been open for a long time.</summary>
    private void ShowAll() {
      Array.Fill(_angle, Mathf.Pi * 0.5f);
      foreach (var figure in _figures) figure.IsOut = true;
      foreach (var node in (Node3D[])[_lid, _bust, _lock, _shackle, _key]) node.Visible = false;
    }

    public void Wear(Edition look) {
      if (look == _look) return;
      _look = look;
      // As long as it's closed, nobody sees who changes in there.
      if (State != BoxState.Open) _figures.ForEach(figure => figure.Dress(look, _shown));
      else for (var i = 0; i < _figures.Count; i++) _figures[i].Turn(look, _shown, i * 0.10f);
    }

    /// <summary>Somebody has knocked on it. If it's open the next two come by, and are glad to be out.</summary>
    public void Poke() {
      if (State == BoxState.Open) {
        _parade = null;
        Present(_shown + 1, 0.16f);
        for (var i = 1; i < _figures.Count; i++) _figures[i].Dance(kit.Cheer, Figure.SWAP + 0.20f + (0.16f * (i - 1)));
        return;
      }
      _rock.Speed += 7f;
      _swing.Speed += 9f;
      SoundManager.Instance?.PlayKnock(0.35f, 0.9f);
      SoundManager.Instance?.PlayClink(0.25f, 1.2f);
    }

    public void Unlock() => (_opening, _knocks) = (0f, 0);

    public bool Move(float delta) {
      if (_coming is { } way) {
        _coming = way + delta;
        if (_coming >= DROP) {
          _coming = null;
          _squash.Speed += 13f;
          _swing.Speed += 8f;
          foreach (var figure in _figures) figure.Shake();
          SoundManager.Instance?.PlayKnock(0.6f, 0.8f);
        }
      }
      if (_leaves >= 0f) _leaves += delta;
      if (State == BoxState.Ready && !IsBusy) Fidget(delta);
      if (_opening is { } time && _coming == null) Open(time, time + delta, delta);
      else if (_parade is { } since) March(since, delta);
      _squash.Move(delta);
      _rock.Move(delta);
      _swing.Move(delta);
      var moves = !_squash.Rests() | !_rock.Rests() | !_swing.Rests() | State == BoxState.Ready | IsBusy | _parade != null;
      foreach (var figure in _figures) moves |= figure.Move(delta);
      for (var i = _chips.Count - 1; i >= 0; i--) {
        _chips[i].Fly(delta);
        if (!_chips[i].IsGone) continue;
        _chips[i].Node.QueueFree();
        _chips.RemoveAt(i);
      }
      return moves || _chips.Count > 0;
    }

    /// <summary>Two knocks from inside, and a pause to listen whether somebody is there.</summary>
    private void Fidget(float delta) {
      var before = _patience;
      _patience -= delta;
      foreach (var at in (float[])[0.16f, 0f]) {
        if (before <= at || _patience > at) continue;
        _rock.Speed += at > 0f ? 4.5f : -5.5f;
        _swing.Speed += 5f;
        _squash.Speed += 4f;
        SoundManager.Instance?.PlayKnock(0.16f, 1.25f);
      }
      if (_patience <= 0f) _patience = IMPATIENCE;
    }

    private void Open(float before, float now, float delta) {
      _opening = now;
      bool Passes(float moment) => before < moment && now >= moment;
      var sound = SoundManager.Instance;
      if (Passes(KEY_IN)) {
        sound?.PlayClink(0.5f, 1.5f);
        _swing.Speed += 3f;
      }
      if (Passes(TURNED)) sound?.PlayKnock(0.6f, 1.9f);
      if (Passes(SHACKLE)) {
        sound?.PlayClink(0.8f, 1.1f);
        _rock.Speed += 3f;
      }
      if (Passes(LOCK_OFF + 0.75f)) sound?.PlayTinkle(0.45f, 0.8f);
      // Something in there wants out, harder every time.
      for (var i = 0; i < 4; i++) {
        if (!Passes(RUMBLE + (i * 0.16f))) continue;
        _rock.Speed += (i % 2 == 0 ? 5f : -5f) * (1f + (i * 0.4f));
        _squash.Speed += 6f + (i * 3f);
        sound?.PlayKnock(0.25f + (i * 0.12f), 1f - (i * 0.05f));
      }
      if (Passes(LID_OFF)) {
        sound?.PlayKnock(1f, 0.75f);
        sound?.PlayLevelUp();
        Celebrate();
        State = BoxState.Open;
        stage.Opened?.Invoke();
      }
      // The front goes first, and the back stays up as long as it can.
      for (var i = 0; i < 4; i++) {
        if (now < LID_OFF + 0.03f + (i switch { 0 => 0f, 2 => 0.14f, _ => 0.07f })) continue;
        Fall(i, delta);
      }
      for (var i = 0; i < _figures.Count; i++) if (Passes(LID_OFF + 0.05f + (i * 0.15f))) _figures[i].JumpOut();
      // Wherever it was, that's where the lid comes down.
      foreach (var (late, loud) in ((float, float)[])[(1.25f, 0.34f), (1.44f, 0.22f), (1.53f, 0.12f)]) if (Passes(LID_OFF + late)) sound?.PlayKnock(loud, 0.7f);
      if (now < DONE) return;
      (_opening, _parade) = (null, 0f);
      foreach (var node in (Node3D[])[_lid, _bust, _lock, _shackle, _key]) node.Visible = false;
    }

    /// <summary>A side on its hinge: slowly at first, and then all at once.</summary>
    private void Fall(int side, float delta) {
      const float flat = Mathf.Pi * 0.5f;
      if (_angle[side] >= flat && _rate[side] == 0f) return;
      if (_angle[side] == 0f) _rate[side] = 2.2f;
      _rate[side] += 1.5f * GRAVITY / HIGH * Mathf.Sin(_angle[side]) * delta;
      _angle[side] += _rate[side] * delta;
      if (_angle[side] < flat) return;
      if (_rate[side] > 1.2f) SoundManager.Instance?.PlayKnock(Mathf.Min(0.8f, _rate[side] * 0.075f), 0.85f + (side * 0.06f));
      (_angle[side], _rate[side]) = (flat, _rate[side] > 1.2f ? -_rate[side] * 0.26f : 0f);
    }

    private void Celebrate() {
      Color[] colors = [Color.FromHtml("#F4C548"), Color.FromHtml("#FFF3D6"), color, color.Lightened(0.35f)];
      for (var i = 0; i < CHIPS; i++) {
        var (angle, out_) = (Mathf.Tau * i * 0.618f, 0.35f + (1.5f * Mathf.PosMod(i * 0.377f, 1f)));
        _chips.Add(new Chip(stage.Bring($"fx/confetti_{"abc"[i % 3]}", colors[i % colors.Length]), new Vector3(Mathf.Cos(angle) * 0.18f, DISC_TOP + 0.45f, Mathf.Sin(angle) * 0.18f),
          new Vector3(Mathf.Cos(angle) * out_, 3.1f + (2.3f * Mathf.PosMod(i * 0.529f, 1f)), Mathf.Sin(angle) * out_), i));
      }
    }

    // Where everything is -------------------------------------------------------------------------------------------------------------

    public void Pose(Transform3D table) {
      if (Height > 0f) table = table.Translated(new Vector3(0f, Height, 0f)).RotatedLocal(Vector3.Back, Mathf.Max(0f, _leaves) * 0.5f);
      var (wide, tall) = (1f + (0.05f * _squash.Value), 1f - (0.09f * _squash.Value));
      // It rocks on its lower edges, and never goes through the disc.
      var tilt = _rock.Value * 0.10f;
      var rock = new Transform3D(new Basis(Vector3.Back, tilt), new Vector3(0f, Mathf.Abs(Mathf.Sin(tilt)) * 0.5f, 0f));
      var body = table * new Transform3D(new Basis(Vector3.Up, YAW), new Vector3(0f, DISC_TOP, 0f)) * rock * new Transform3D(Basis.FromScale(new Vector3(wide, tall, wide)), Vector3.Zero);
      _floor.Transform = body;
      for (var i = 0; i < 4; i++) {
        var hinge = new Transform3D(new Basis(Vector3.Up, i * Mathf.Pi * 0.5f), Vector3.Zero) * new Transform3D(new Basis(Vector3.Right, _angle[i]), new Vector3(0f, HINGE, SIDE));
        _sides[i].Transform = body * hinge;
      }
      foreach (var figure in _figures) figure.Pose(table);
      foreach (var chip in _chips) chip.Pose(table);
      if (State != BoxState.Open || _opening != null) PoseLid(body, table);
    }

    private void PoseLid(Transform3D body, Transform3D table) {
      var time = _opening ?? 0f;
      var flight = Mathf.Max(0f, time - LID_OFF);
      var lid = body * new Transform3D(Basis.Identity, new Vector3(0f, HINGE + HIGH - 0.006f, 0f));
      if (flight > 0f) lid = table * new Transform3D(new Basis(new Vector3(0.7f, 0.2f, -0.6f).Normalized(), flight * 5.5f), new Vector3(-0.25f * flight, DISC_TOP + HINGE + HIGH + (7.6f * flight) - (0.5f * GRAVITY * 0.5f * flight * flight), 0.2f * flight)) * new Transform3D(new Basis(Vector3.Up, YAW), Vector3.Zero);
      _lid.Transform = lid;
      _bust.Transform = lid * new Transform3D(new Basis(Vector3.Up, FACING - YAW), new Vector3(0f, 0.098f, 0f));
      _lid.Visible = _bust.Visible = flight < 1.1f;

      // The lock hangs from the front. It can only swing away from it.
      var lean = Mathf.Abs(_swing.Value) * 0.55f;
      var hang = body * new Transform3D(new Basis(Vector3.Right, -lean), new Vector3(0f, HINGE, SIDE) + _hang);
      var fall = Mathf.Max(0f, time - LOCK_OFF);
      if (fall > 0f) hang = new Transform3D(new Basis(new Vector3(0.4f, 0.3f, -0.85f).Normalized(), fall * 8f) * hang.Basis, hang.Origin + (Spot(1.25f, 0.55f) * fall) + new Vector3(0f, (1.9f * fall) - (0.31f * GRAVITY * fall * fall), 0f));
      _lock.Transform = hang;
      var jump = Mathf.Clamp((time - SHACKLE) / 0.06f, 0f, 1f);
      _shackle.Transform = hang * new Transform3D(new Basis(Vector3.Up, jump * 0.9f), new Vector3(0f, jump * 0.046f, 0f));
      _lock.Visible = _shackle.Visible = fall < 1.2f;
      PoseKey(hang, time);
    }

    /// <summary>It waits next to the lock, goes in, and turns.</summary>
    private void PoseKey(Transform3D at, float time) {
      _key.Visible = _opening != null && time < LOCK_OFF + 1.2f;
      if (!_key.Visible) return;
      // Its beard points down, and has to point into the lock.
      var hole = at * new Transform3D(new Basis(Vector3.Right, Mathf.Pi * 0.5f), new Vector3(0f, -KEYHOLE, KEY - 0.010f));
      var turned = Mathf.SmoothStep(TURN, TURNED, time) * Mathf.Pi * 0.5f;
      var inside = hole * new Transform3D(new Basis(Vector3.Up, turned), Vector3.Zero);
      if (time >= KEY_IN) {
        _key.Transform = inside;
        return;
      }
      // In a curve from the lower right, and the last bit straight into the lock.
      var t = Mathf.Clamp(time / KEY_IN, 0f, 1f);
      var (way, push) = (1f - Mathf.Pow(1f - Mathf.Min(1f, t / 0.72f), 3f), Mathf.SmoothStep(0.72f, 1f, t));
      var (outside, from) = (inside.Origin + (at.Basis.Z.Normalized() * 0.42f * (1f - push)), Spot(1.35f, 1.1f) + new Vector3(0f, 0.1f, 0f));
      _key.Transform = new Transform3D(new Basis(Vector3.Up, (1f - way) * 1.4f) * new Basis(Vector3.Right, (1f - way) * 2.2f) * inside.Basis, from.Lerp(outside, way) + new Vector3(0f, 0.35f * 4f * way * (1f - way), 0f));
    }
  }

  /// <summary>A piece that comes out of the box, and what it does afterwards.</summary>
  private sealed class Figure(BoxStage stage, Vector3 place, float yaw, float size, Func<Edition, int, Func<ModelLibrary, Node3D>> make) {
    public const float SWAP = 0.42f;
    private const float JUMP = 0.62f, HIGH_JUMP = 0.62f, CROUCH = 0.07f, SWAP_HEIGHT = 0.30f;
    private Spring _squash = new(19f, 7f);
    /// <summary>In which edition, and the how many-th of those who take turns here.</summary>
    private (Edition Look, int Which) _next;
    private float? _out, _swap, _dance;
    private Cheer _cheer;
    private int _landings;
    private bool _hasChanged;

    public Node3D Node { get; private set; } = null!;
    /// <summary>Whether it's there to be seen.</summary>
    public bool IsOut { get; set; }

    public void Dress(Edition look, int which) {
      Node?.QueueFree();
      _next = (look, which);
      Node = stage.Bring(make(look, which));
    }

    public void JumpOut() => (_out, IsOut) = (0f, true);
    /// <summary>What it stands on has come down.</summary>
    public void Shake() => _squash.Speed += 11f;

    /// <summary>In the air it turns into something else.</summary>
    public void Turn(Edition look, int which, float delay) {
      if ((look, which) == _next) return;
      _next = (look, which);
      // Whoever is still crouching or on the way up takes the newest one along.
      if (_swap is null || _hasChanged) (_swap, _hasChanged) = (-delay, false);
    }

    public void Dance(Cheer cheer, float delay) => (_cheer, _dance, _landings) = (cheer, -delay, 0);

    public bool Move(float delta) {
      if (_out is { } way) {
        _out = way + delta;
        if (_out >= JUMP) {
          _out = null;
          Land(0.42f);
        }
      }
      if (_swap is { } time) {
        _swap = time + delta;
        if (time < 0f && _swap >= 0f) _squash.Speed += 15f;
        if (_swap >= CROUCH + (SWAP * 0.5f) && !_hasChanged) {
          _hasChanged = true;
          Dress(_next.Look, _next.Which);
        }
        if (_swap >= CROUCH + SWAP) {
          _swap = null;
          Land(0.35f);
        }
      }
      if (_dance is { } step) {
        _dance = step + delta;
        if (_dance >= 0f) {
          var now = Cheers.At(_cheer, _dance.Value);
          var landings = now?.Landings ?? Cheers.LandingsOf(_cheer);
          if (landings > _landings) {
            _landings = landings;
            if (now is { Knock: > 0f } landed) SoundManager.Instance?.PlayKnock(landed.Knock);
          }
          if (now == null) _dance = null;
        }
      }
      _squash.Move(delta);
      return !_squash.Rests() || _out != null || _swap != null || _dance != null;
    }

    private void Land(float loud) {
      _squash.Speed += 17f;
      SoundManager.Instance?.PlayKnock(loud);
    }

    public void Pose(Transform3D table) {
      Node.Visible = IsOut;
      if (!IsOut) return;
      var (at, grown, stance) = (place, 1f, Transform3D.Identity);
      if (_out is { } way) {
        var t = way / JUMP;
        (at, grown) = ((place * t) + new Vector3(0f, 4f * t * (1f - t) * HIGH_JUMP, 0f), Mathf.SmoothStep(0f, 0.55f, t + 0.12f));
        stance = new Transform3D(new Basis(Vector3.Up, (1f - t) * -2.4f), Vector3.Zero);
      }
      if (_swap is >= CROUCH and var time) {
        var t = Mathf.Clamp((time - CROUCH) / SWAP, 0f, 1f);
        stance = new Transform3D(new Basis(Vector3.Up, Mathf.SmoothStep(0f, 1f, t) * Mathf.Tau), new Vector3(0f, 4f * t * (1f - t) * SWAP_HEIGHT, 0f));
      }
      else if (_dance is >= 0f and var step) stance = Cheers.At(_cheer, step, middle: 0.34f)?.Pose ?? stance;
      var (wide, tall) = (1f + (0.16f * _squash.Value), 1f - (0.24f * _squash.Value));
      Node.Transform = table * new Transform3D(new Basis(Vector3.Up, yaw), at + new Vector3(0f, DISC_TOP + HINGE, 0f)) * stance * new Transform3D(Basis.FromScale(new Vector3(wide, tall, wide) * size * grown), Vector3.Zero);
    }
  }

  /// <summary>A bit of colored paper in the air.</summary>
  private sealed class Chip(Node3D node, Vector3 at, Vector3 speed, int seed) {
    private float _time;
    public Node3D Node { get; } = node;
    public bool IsGone => at.Y < -0.9f || _time > 3.4f;

    public void Fly(float delta) {
      _time += delta;
      // It's thrown like a stone and falls like a feather.
      var fall = speed.Y < 0f ? 7f : 1.1f;
      speed += new Vector3(-speed.X * 1.5f, -9f - (speed.Y * fall), -speed.Z * 1.5f) * delta;
      at += (speed + (new Vector3(Mathf.Sin((_time * 5f) + seed), 0f, Mathf.Cos((_time * 4f) + (seed * 2f))) * 0.22f)) * delta;
    }

    public void Pose(Transform3D table) => Node.Transform = table * new Transform3D(
      new Basis(new Vector3(Mathf.Sin(seed), 0.3f, Mathf.Cos(seed)).Normalized(), _time * (6f + (seed % 5))) * Basis.FromScale(Vector3.One * 0.62f), at);
  }
}
