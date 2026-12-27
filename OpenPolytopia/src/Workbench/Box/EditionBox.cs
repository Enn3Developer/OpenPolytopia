namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>A box, open or not, with everything that comes off it and everybody who was in there.</summary>
internal sealed class EditionBox {
  /// <summary>As the box has been built: where the hinges are, how far the sides are from the middle, and how high they are.</summary>
  private const float HINGE = 0.046f, SIDE = 0.436f, HIGH = 0.66f;
  /// <summary>It shows its front, and a bit of its side. Pieces look at the player.</summary>
  private const float YAW = 0.42f, FACING = Mathf.Pi * 0.25f;
  private const float GRAVITY = 15f, FLAT = Mathf.Pi * 0.5f;
  /// <summary>Boxes come from where nobody can see them, and leave the same way: from how high, how long it takes, and how fast somebody takes one away.</summary>
  private const float DROP_FROM = 2.5f, DROP = 0.47f, LIFT = 6.5f;
  /// <summary>How often something inside knocks.</summary>
  private const float IMPATIENCE = 1.9f;
  /// <summary>How long two of them stay before the next ones come by.</summary>
  private const float NEXT = 1.05f;
  /// <summary>How far whoever is long or wide may reach from where it stands, and how far a ship.</summary>
  private const float ROOM = 0.50f, BERTH = 0.37f;
  /// <summary>
  /// What happens when, from the moment in which somebody takes the key: it's in the lock, it begins to turn, it has turned; the shackle jumps, the
  /// lock is gone; and after some knocking the lid is.
  /// </summary>
  private const float KEY_IN = 0.52f, TURN = 0.64f, TURNED = 0.92f, SHACKLE = 0.97f, LOCK_OFF = 1.10f, RUMBLE = 1.24f, LID_OFF = 1.94f, DONE = 4.2f;
  /// <summary>From the shackle to the keyhole of the lock, and from the ring of the key to its tip.</summary>
  private const float KEYHOLE = 0.162f, KEY = 0.452f;

  /// <summary>Everybody who fits in front. The others stand behind them.</summary>
  private static readonly HashSet<TroopType> _people = [
    TroopType.Warrior, TroopType.Archer, TroopType.Defender, TroopType.Swordsman, TroopType.MindBender, TroopType.Cloak, TroopType.Dagger, TroopType.IceArcher, TroopType.Mooni, TroopType.DragonEgg, TroopType.Amphibian, TroopType.Mermaid,
    TroopType.MermaidArcher, TroopType.MermaidDefender, TroopType.Swordsmaid, TroopType.Scuba, TroopType.Siren, TroopType.MermaidDagger, TroopType.Shaman, TroopType.Kiton, TroopType.Phychi, TroopType.Mantis, TroopType.Moth, TroopType.Larva,
    TroopType.InsectEgg, TroopType.Boomchi,
  ];

  private readonly TinyStage _stage;
  private readonly Kit _kit;
  private readonly Color _color;
  private readonly TroopType[] _front, _back;
  private readonly (float Moment, Action What)[] _script;
  private readonly Node3D[] _sides = new Node3D[4];
  private readonly float[] _angle = new float[4], _rate = new float[4];
  private readonly List<BoxFigure> _figures = [];
  private readonly List<PaperChip> _chips = [];
  private Node3D _floor = null!, _lid = null!, _bust = null!, _lock = null!, _shackle = null!, _key = null!;
  private Vector3 _hang;
  private Spring _squash = new(19f, 7f), _rock = new(24f, 6.5f), _swing = new(11f, 3.2f);
  /// <summary>How long it has been on its way down, being opened, and being taken away.</summary>
  private float? _coming, _opening, _leaving;
  /// <summary>How high it was when somebody took it away.</summary>
  private float _height;
  private float _patience = IMPATIENCE * 0.6f;
  private Edition _look;
  /// <summary>Which two of them are there, and for how long they have been coming by.</summary>
  private int _shown;
  private float? _parade;

  /// <summary>The lid is off.</summary>
  public event Action? Opened;

  public TribeType Tribe { get; }
  public BoxState State { get; set; }
  /// <summary>How far it has come, in seconds; null when it's there.</summary>
  public float? Arrives { get; init; }
  public bool HasLeft => _leaving != null && Height >= DROP_FROM;
  public bool IsOpening => _opening != null;
  public bool IsBusy => IsOpening || _coming != null || _leaving != null;
  internal Node3D Floor => _floor;
  internal IEnumerable<Node3D> Figures => _figures.Select(figure => figure.Node);
  /// <summary>Who stands there now, and whether it's the first ones.</summary>
  internal TroopType[] Standing => [_front[_shown % _front.Length], _back[_shown % _back.Length]];
  internal bool ShowsTheFirst => _shown == 0;

  private static SoundManager? Sounds => SoundManager.Instance;
  /// <summary>What comes off when it opens.</summary>
  private Node3D[] Fittings => [_lid, _bust, _lock, _shackle, _key];

  public EditionBox(TinyStage stage, Edition edition, BoxState state, Kit kit, Color color) {
    (_stage, _look, _kit, _color, Tribe, State) = (stage, edition, kit, color, edition.Tribe, state);
    (_front, _back) = (Cast(edition.Tribe, inFront: true), Cast(edition.Tribe, inFront: false));
    _script = [.. WriteScript()];
  }

  /// <summary>Everybody that a tribe can have, in the order in which one gets to know them. A centipede comes without the rest of it.</summary>
  private static TroopType[] Cast(TribeType tribe, bool inFront) {
    var troops = GameData.Current.Troops;
    return [.. Enum.GetValues<TroopType>().Where(type => type != TroopType.Segment && _people.Contains(type) == inFront && troops.BelongsTo(tribe, type)).OrderBy(type => type.Floats())];
  }

  // Coming and going -------------------------------------------------------------------------------------------------------------------

  public void Build() {
    _coming = Arrives;
    Node3D Bring(string model) => _stage.Bring(model, _color);
    (_floor, _lid, _lock, _shackle, _key) = (Bring("table/box_floor"), Bring("table/box_lid"), Bring("table/box_lock"), Bring("table/box_shackle"), Bring("medals/key"));
    for (var i = 0; i < 4; i++) _sides[i] = Bring(i == 0 ? "table/box_front" : "table/box_side");
    _bust = Bring(ModelFiles.HeadOf(Tribe));
    _hang = _stage.Model("table/box_front").Sockets["lock"].Origin;
    _figures.Add(new BoxFigure(_stage, TinyStage.Spot(-0.42f, 0.10f), 0f, 1.12f, (look, _) => models => models[$"cities/{look.File}_hall"].Place(_color)));
    _figures.Add(new BoxFigure(_stage, TinyStage.Spot(0.01f, -0.22f), FACING, 1f, (look, which) => models => Stand(models, _back[which % _back.Length], look)));
    _figures.Add(new BoxFigure(_stage, TinyStage.Spot(0.40f, 0.20f), FACING, 1f, (look, which) => models => Stand(models, _front[which % _front.Length], look)));
    foreach (var figure in _figures) figure.Dress(_look, _shown);
    if (State != BoxState.Open) return;
    // It has been open for a long time.
    Array.Fill(_angle, FLAT);
    foreach (var figure in _figures) figure.IsOut = true;
    foreach (var fitting in Fittings) fitting.Visible = false;
  }

  /// <summary>A piece on the disc, a bit smaller if it needs more room than there is. Ships stand on their keel.</summary>
  private Node3D Stand(ModelLibrary models, TroopType type, Edition look) {
    var (piece, box) = (models.PlaceUnit(type, look, _color, stand: Crests.StandOf(_kit)), models[ModelFiles.OfUnit(type, look)].Box);
    var reach = Mathf.Max(Mathf.Max(-box.Position.X, box.End.X), Mathf.Max(-box.Position.Z, box.End.Z));
    var size = Mathf.Min(1f, (type.Floats() ? BERTH : ROOM) / reach);
    piece.Transform = new Transform3D(Basis.FromScale(Vector3.One * size), new Vector3(0f, Mathf.Max(0f, -box.Position.Y) * size, 0f));
    var root = new Node3D();
    root.AddChild(piece);
    return root;
  }

  /// <summary>How far above the table it is.</summary>
  private float Height => _leaving is { } gone ? _height + (LIFT * gone) : _coming is { } falling ? DROP_FROM * (1f - Mathf.Pow(Mathf.Max(0f, falling) / DROP, 2f)) : 0f;

  /// <summary>Wherever it is, somebody takes it away. If it's still locked it stays locked.</summary>
  public void Leave() {
    (_height, _coming, _leaving) = (Height, null, 0f);
    if (State != BoxState.Open) _opening = null;
  }

  public void Remove() {
    foreach (var node in (Node3D[])[_floor, .. _sides, .. Fittings, .. Figures]) node.QueueFree();
    foreach (var chip in _chips) chip.Remove();
  }

  // Who was in there -------------------------------------------------------------------------------------------------------------------

  public void Wear(Edition look) {
    if (look == _look) return;
    _look = look;
    // As long as it's closed, nobody sees who changes in there.
    if (State != BoxState.Open) _figures.ForEach(figure => figure.Dress(look, _shown));
    else for (var i = 0; i < _figures.Count; i++) _figures[i].Turn(look, _shown, i * 0.10f);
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

  /// <summary>Somebody has knocked on it. If it's open the next two come by, and are glad to be out.</summary>
  public void Poke() {
    if (State == BoxState.Open) {
      _parade = null;
      Present(_shown + 1, 0.16f);
      for (var i = 1; i < _figures.Count; i++) _figures[i].Dance(_kit.Cheer, BoxFigure.SWAP + 0.20f + (0.16f * (i - 1)));
      return;
    }
    Push(rock: 7f, swing: 9f);
    Sounds?.PlayKnock(0.35f, 0.9f);
    Sounds?.PlayClink(0.25f, 1.2f);
  }

  // What happens to it -----------------------------------------------------------------------------------------------------------------

  private void Push(float rock = 0f, float squash = 0f, float swing = 0f) => (_rock.Speed, _squash.Speed, _swing.Speed) = (_rock.Speed + rock, _squash.Speed + squash, _swing.Speed + swing);

  public void Unlock() => _opening = 0f;

  public bool Move(float delta) {
    if (_coming is { } way && (_coming = way + delta) >= DROP) {
      _coming = null;
      Push(squash: 13f, swing: 8f);
      foreach (var figure in _figures) figure.Shake();
      Sounds?.PlayKnock(0.6f, 0.8f);
    }
    _leaving += delta;
    if (State == BoxState.Ready && !IsBusy) Fidget(delta);
    if (_opening is { } time && _coming == null) Open(time, time + delta, delta);
    else if (_parade is { } since) March(since, delta);
    _squash.Move(delta);
    _rock.Move(delta);
    _swing.Move(delta);
    var moves = !_squash.Rests() | !_rock.Rests() | !_swing.Rests() | State == BoxState.Ready | IsBusy | _parade != null;
    foreach (var figure in _figures) moves |= figure.Move(delta);
    foreach (var chip in _chips) chip.Fly(delta);
    foreach (var chip in _chips.Where(chip => chip.IsGone)) chip.Remove();
    _chips.RemoveAll(chip => chip.IsGone);
    return moves || _chips.Count > 0;
  }

  /// <summary>Two knocks from inside, and a pause to listen whether somebody is there.</summary>
  private void Fidget(float delta) {
    var before = _patience;
    _patience -= delta;
    foreach (var at in (float[])[0.16f, 0f]) {
      if (before <= at || _patience > at) continue;
      Push(rock: at > 0f ? 4.5f : -5.5f, squash: 4f, swing: 5f);
      Sounds?.PlayKnock(0.16f, 1.25f);
    }
    if (_patience <= 0f) _patience = IMPATIENCE;
  }

  /// <summary>Everything that happens at a certain moment after somebody has taken the key.</summary>
  private IEnumerable<(float Moment, Action What)> WriteScript() {
    yield return (KEY_IN, () => {
      Sounds?.PlayClink(0.5f, 1.5f);
      Push(swing: 3f);
    }
    );
    yield return (TURNED, () => Sounds?.PlayKnock(0.6f, 1.9f));
    yield return (SHACKLE, () => {
      Sounds?.PlayClink(0.8f, 1.1f);
      Push(rock: 3f);
    }
    );
    yield return (LOCK_OFF + 0.75f, () => Sounds?.PlayTinkle(0.45f, 0.8f));
    // Something in there wants out, harder every time.
    for (var i = 0; i < 4; i++) {
      var harder = i;
      yield return (RUMBLE + (i * 0.16f), () => {
        Push(rock: (harder % 2 == 0 ? 5f : -5f) * (1f + (harder * 0.4f)), squash: 6f + (harder * 3f));
        Sounds?.PlayKnock(0.25f + (harder * 0.12f), 1f - (harder * 0.05f));
      }
      );
    }
    yield return (LID_OFF, () => {
      Sounds?.PlayKnock(1f, 0.75f);
      Sounds?.PlayLevelUp();
      _chips.AddRange(PaperChip.Handful(_stage, _color, Turntable.DISC_TOP + 0.45f));
      State = BoxState.Open;
      Opened?.Invoke();
    }
    );
    for (var i = 0; i < 3; i++) {
      var who = i;
      yield return (LID_OFF + 0.05f + (i * 0.15f), () => _figures[who].JumpOut());
    }
    // Wherever it was, that's where the lid comes down.
    foreach (var (late, loud) in ((float, float)[])[(1.25f, 0.34f), (1.44f, 0.22f), (1.53f, 0.12f)]) yield return (LID_OFF + late, () => Sounds?.PlayKnock(loud, 0.7f));
    yield return (DONE, () => {
      (_opening, _parade) = (null, 0f);
      foreach (var fitting in Fittings) fitting.Visible = false;
    }
    );
  }

  private void Open(float before, float now, float delta) {
    _opening = now;
    foreach (var (moment, what) in _script) if (before < moment && now >= moment) what();
    // The front goes first, and the back stays up as long as it can.
    for (var i = 0; i < 4; i++) if (now >= LID_OFF + 0.03f + (i switch { 0 => 0f, 2 => 0.14f, _ => 0.07f })) Fall(i, delta);
  }

  /// <summary>A side on its hinge: slowly at first, and then all at once.</summary>
  private void Fall(int side, float delta) {
    if (_angle[side] >= FLAT && _rate[side] == 0f) return;
    if (_angle[side] == 0f) _rate[side] = 2.2f;
    _rate[side] += 1.5f * GRAVITY / HIGH * Mathf.Sin(_angle[side]) * delta;
    _angle[side] += _rate[side] * delta;
    if (_angle[side] < FLAT) return;
    if (_rate[side] > 1.2f) Sounds?.PlayKnock(Mathf.Min(0.8f, _rate[side] * 0.075f), 0.85f + (side * 0.06f));
    (_angle[side], _rate[side]) = (FLAT, _rate[side] > 1.2f ? -_rate[side] * 0.26f : 0f);
  }

  // Where everything is ----------------------------------------------------------------------------------------------------------------

  private static Transform3D Turned(Vector3 axis, float angle, Vector3 place = default) => new(new Basis(axis, angle), place);

  public void Pose(Transform3D table) {
    if (Height > 0f) table = table.Translated(new Vector3(0f, Height, 0f)).RotatedLocal(Vector3.Back, (_leaving ?? 0f) * 0.5f);
    var (wide, tall) = (1f + (0.05f * _squash.Value), 1f - (0.09f * _squash.Value));
    // It rocks on its lower edges, and never goes through the disc.
    var tilt = _rock.Value * 0.10f;
    var rock = Turned(Vector3.Back, tilt, new Vector3(0f, Mathf.Abs(Mathf.Sin(tilt)) * 0.5f, 0f));
    var body = table * Turned(Vector3.Up, YAW, new Vector3(0f, Turntable.DISC_TOP, 0f)) * rock * new Transform3D(Basis.FromScale(new Vector3(wide, tall, wide)), Vector3.Zero);
    _floor.Transform = body;
    for (var i = 0; i < 4; i++) _sides[i].Transform = body * Turned(Vector3.Up, i * Mathf.Pi * 0.5f) * Turned(Vector3.Right, _angle[i], new Vector3(0f, HINGE, SIDE));
    foreach (var figure in _figures) figure.Pose(table.TranslatedLocal(new Vector3(0f, Turntable.DISC_TOP + HINGE, 0f)));
    foreach (var chip in _chips) chip.Pose(table);
    if (State != BoxState.Open || _opening != null) PoseFittings(body, table, _opening ?? 0f);
  }

  private void PoseFittings(Transform3D body, Transform3D table, float time) {
    var flight = Mathf.Max(0f, time - LID_OFF);
    _lid.Transform = flight <= 0f ? body * new Transform3D(Basis.Identity, new Vector3(0f, HINGE + HIGH - 0.006f, 0f))
      : table * Turned(new Vector3(0.7f, 0.2f, -0.6f).Normalized(), flight * 5.5f, new Vector3(-0.25f * flight, Turntable.DISC_TOP + HINGE + HIGH + (7.6f * flight) - (0.5f * GRAVITY * 0.5f * flight * flight), 0.2f * flight)) * Turned(Vector3.Up, YAW);
    _bust.Transform = _lid.Transform * Turned(Vector3.Up, FACING - YAW, new Vector3(0f, 0.098f, 0f));
    _lid.Visible = _bust.Visible = flight < 1.1f;

    // The lock hangs from the front. It can only swing away from it.
    var hang = body * Turned(Vector3.Right, -Mathf.Abs(_swing.Value) * 0.55f, new Vector3(0f, HINGE, SIDE) + _hang);
    var fall = Mathf.Max(0f, time - LOCK_OFF);
    if (fall > 0f) hang = new Transform3D(new Basis(new Vector3(0.4f, 0.3f, -0.85f).Normalized(), fall * 8f) * hang.Basis, hang.Origin + (TinyStage.Spot(1.25f, 0.55f) * fall) + new Vector3(0f, (1.9f * fall) - (0.31f * GRAVITY * fall * fall), 0f));
    _lock.Transform = hang;
    var jump = Mathf.Clamp((time - SHACKLE) / 0.06f, 0f, 1f);
    _shackle.Transform = hang * Turned(Vector3.Up, jump * 0.9f, new Vector3(0f, jump * 0.046f, 0f));
    _lock.Visible = _shackle.Visible = fall < 1.2f;
    PoseKey(hang, time);
  }

  /// <summary>It waits next to the lock, goes in, and turns.</summary>
  private void PoseKey(Transform3D at, float time) {
    _key.Visible = _opening != null && time < LOCK_OFF + 1.2f;
    if (!_key.Visible) return;
    // Its beard points down, and has to point into the lock.
    var inside = at * Turned(Vector3.Right, FLAT, new Vector3(0f, -KEYHOLE, KEY - 0.010f)) * Turned(Vector3.Up, Mathf.SmoothStep(TURN, TURNED, time) * FLAT);
    if (time >= KEY_IN) {
      _key.Transform = inside;
      return;
    }
    // In a curve from the lower right, and the last bit straight into the lock.
    var t = Mathf.Clamp(time / KEY_IN, 0f, 1f);
    var (way, push) = (1f - Mathf.Pow(1f - Mathf.Min(1f, t / 0.72f), 3f), Mathf.SmoothStep(0.72f, 1f, t));
    var (outside, from) = (inside.Origin + (at.Basis.Z.Normalized() * 0.42f * (1f - push)), TinyStage.Spot(1.35f, 1.1f) + new Vector3(0f, 0.1f, 0f));
    _key.Transform = new Transform3D(new Basis(Vector3.Up, (1f - way) * 1.4f) * new Basis(Vector3.Right, (1f - way) * 2.2f) * inside.Basis, from.Lerp(outside, way) + new Vector3(0f, 0.35f * 4f * way * (1f - way), 0f));
  }
}
