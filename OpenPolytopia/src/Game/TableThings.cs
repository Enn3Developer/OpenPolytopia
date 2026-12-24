// cspell:ignore Slerp
namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What the things that do nothing special do when somebody pushes them.</summary>
internal enum Push {
  /// <summary>Heavy ones lean on an edge of their foot and come back.</summary>
  Rocks,
  /// <summary>Light ones leap on the spot.</summary>
  Hops,
  /// <summary>Flat round ones go around on their rim.</summary>
  Rattles,
  /// <summary>Long ones that lie on their side turn on the cloth.</summary>
  Spins,
  /// <summary>Paper on the cloth: there is nothing to push.</summary>
  Stays,
}

/// <summary>Something that has nothing to say, but doesn't like to be ignored.</summary>
internal sealed partial class Trinket : TableThing {
  private readonly Track _track = null!;
  private readonly Push _push;
  private readonly bool _rustles;
  private readonly float _foot;

  public Trinket() { }

  /// <param name="model">What it is.</param>
  /// <param name="tint">Its color, if it comes in more than one.</param>
  /// <param name="push">What it does when it's touched.</param>
  /// <param name="rustles">Whether there is paper or straw in it.</param>
  /// <param name="foot">From the middle of its foot to the edge, when it's narrower than the rest.</param>
  public Trinket(PieceModel model, Color? tint = null, Push push = Push.Rocks, bool rustles = false, float foot = 0f) {
    Add(model, tint);
    (_track, _push, _rustles) = (AddTrack(), push, rustles);
    _foot = foot > 0f ? foot : Mathf.Min(Body.Size.X, Body.Size.Z) * 0.45f;
  }

  public override bool CanBeTouched => _push != Push.Stays;

  public override void Touch() {
    if (IsMoving) return;
    if (_rustles) SoundManager.Instance?.PlayRustle(0.8f);
    switch (_push) {
      case Push.Rocks: Rock(_track, Whole, _foot, 8f); break;
      case Push.Hops: Hop(_track, Whole, 0.22f, Chance(-50f, 50f), _rustles ? 0.15f : 0.35f); break;
      case Push.Rattles: Wobble(_track, Whole, Whole.Transform, _foot, 8f, 1.3f, 1.6f, loud => SoundManager.Instance?.PlayClink(loud * 0.35f, 0.8f), Chance(0f, Mathf.Tau)); break;
      case Push.Spins:
        var (rest, angle) = (Whole.Transform, Mathf.DegToRad(Chance(300f, 460f)) * (Random.Shared.Next(2) == 0 ? 1f : -1f));
        var middle = Body.GetCenter() with { Y = 0f };
        Knock(0.35f);
        // Friction slows it down evenly until it stops.
        _track.Then(1.15f, t => Whole.Transform = Turned(rest, rest * middle, Vector3.Up, angle * (1f - ((1f - t) * (1f - t)))));
        break;
    }
  }
}

/// <summary>One of the dice, see <see cref="DieThrow"/>. Who takes one takes both.</summary>
internal sealed partial class Die : TableThing {
  /// <summary>There is more room here than on a sign.</summary>
  private const float STRENGTH = 1.35f;

  private readonly DieThrow _throw = null!;
  private readonly Track _hand = null!;
  private Transform3D _yaw = Transform3D.Identity;

  /// <summary>The other one.</summary>
  public Die? Twin { get; set; }
  public int Pips => _throw.Pips;

  public Die() { }

  public Die(ModelLibrary models) {
    var die = Add(models["table/die"]);
    die.Position = new Vector3(0f, -DieThrow.HALF, 0f);
    Body = new Aabb(new Vector3(-DieThrow.HALF, 0f, -DieThrow.HALF), Vector3.One * DieThrow.HALF * 2f);
    (_throw, _hand) = (new DieThrow(IsometricCamera.View, STRENGTH), AddTrack());
  }

  public override bool IsMoving => base.IsMoving || _throw.IsRolling;

  public override void _Ready() {
    // The way of a throw is the same however the die was put down.
    _yaw = new Transform3D(Basis.Inverse(), Vector3.Zero);
    Whole.Transform = _yaw * _throw.Body;
    base._Ready();
  }

  public override void Touch() {
    if (IsMoving && _throw.IsInTheAir) return;
    _throw.Throw();
    Twin?.Follow();
  }

  /// <summary>The second one leaves the hand a moment later.</summary>
  private void Follow() {
    if (_throw.IsInTheAir) return;
    _hand.Stop();
    _hand.Wait(0.07f).Then(_throw.Throw);
    Wake();
  }

  public override void Advance(float delta) {
    if (_throw.IsRolling) {
      _throw.Advance(delta);
      Whole.Transform = _yaw * _throw.Body;
    }
    base.Advance(delta);
  }
}

/// <summary>A wooden coin: a star for heads, a crown for tails.</summary>
internal sealed partial class Coin : TableThing {
  private const float RADIUS = 0.19f, THICK = 0.033f;

  private readonly Track _track = null!;
  private readonly Node3D _coin = null!;

  public bool IsHeads { get; private set; } = true;

  public Coin() { }

  public Coin(ModelLibrary models) {
    (_coin, _track) = (Add(models["table/coin"]), AddTrack());
    _coin.Transform = Lying(heads: true);
    Body = _coin.Transform * Body;
  }

  private static Transform3D Lying(bool heads) => new(new Basis(Vector3.Right, heads ? 0f : Mathf.Pi), new Vector3(0f, THICK, 0f));

  /// <summary>It's flicked up on its edge, spins there until it's tired, and goes down round and round.</summary>
  public override void Touch() {
    if (IsMoving) return;
    var heads = Random.Shared.Next(2) == 0;
    var (start, face, first) = (_coin.Transform, new Basis(Vector3.Right, heads ? 0f : Mathf.Pi), Chance(0f, Mathf.Tau));
    const float up = 0.55f, spin = 1.25f, turns = 5.5f, last = 2.6f;
    IsHeads = heads;
    Knock(0.3f);

    // On its edge, turned by some angle.
    Transform3D Standing(float angle, float height) => new(new Basis(Vector3.Up, angle) * new Basis(Vector3.Right, Mathf.Pi * 0.5f) * face, new Vector3(0f, RADIUS + height, 0f));
    var begin = start.Basis.GetRotationQuaternion();
    var landing = first - (Mathf.Tau * 1.5f);
    _track.Then(TimeOf(up), t => {
      var goal = Standing(landing + (Mathf.Tau * 1.5f * t), 0f);
      _coin.Transform = new Transform3D(new Basis(begin.Slerp(goal.Basis.GetRotationQuaternion(), Mathf.SmoothStep(0f, 0.7f, t))), start.Origin.Lerp(goal.Origin, t) + new Vector3(0f, up * Arc(t), 0f));
    }, 0.7f);
    _track.Then(TimeOf(0.07f), t => _coin.Transform = Standing(first + (turns * Mathf.Tau * TimeOf(0.07f) * t), 0.07f * Arc(t)), 0.3f);
    // It loses speed until it's as fast as it will be when it starts to fall.
    var from = first + (turns * Mathf.Tau * TimeOf(0.07f));
    float Way(float t) => from + (Mathf.Tau * spin * ((turns * t) - ((turns - last) * t * t * 0.5f)));
    _track.Then(spin, t => _coin.Transform = Standing(Way(t), 0f));
    Wobble(_track, _coin, new Transform3D(face, new Vector3(0f, THICK, 0f)), RADIUS, 89f, 1.5f, last, loud => Knock(loud * 0.32f), Way(1f), isSpinning: true);
    _track.Then(() => Knock(0.22f));
  }
}

/// <summary>Some savings in piles. The last coin on the tallest one is there to be flipped.</summary>
internal sealed partial class Savings : TableThing {
  private const float PILE = 0.250f, THICK = 0.026f, FLIP = 1.1f;

  private readonly Track _track = null!, _piles = null!;
  private readonly Node3D _coin = null!, _rest = null!;

  public Savings() { }

  public Savings(ModelLibrary models) {
    _rest = Add(models["table/coins_left"]);
    _coin = Add(models["table/coin"], place: new Vector3(0.006f, PILE + THICK, -0.004f), yaw: 40f);
    (_track, _piles) = (AddTrack(), AddTrack());
  }

  public override void Touch() {
    if (IsMoving) return;
    var (rest, axis, flips) = (_coin.Transform, Right.Rotated(Vector3.Up, Chance(-0.5f, 0.5f)), Random.Shared.Next(2, 4));
    Knock(0.35f);
    _track.Then(TimeOf(FLIP), t => _coin.Transform = new Transform3D(new Basis(axis, Mathf.Tau * flips * t) * rest.Basis, rest.Origin + new Vector3(0f, FLIP * Arc(t), 0f)), 0.8f);
    Wobble(_track, _coin, rest, 0.19f, 16f, 0.7f, 3f, loud => Knock(loud * 0.25f), Chance(0f, Mathf.Tau));
    // The others feel it when it comes back.
    _piles.Wait(TimeOf(FLIP));
    Hop(_piles, _rest, 0.018f, knock: 0.2f);
  }
}

/// <summary>Three of them: two are talking, and the third has fallen asleep. On some days they wear a hat.</summary>
internal sealed partial class Meeples : TableThing {
  private const float HEAD = 0.336f, THICK = 0.055f, LEAP_HEIGHT = 0.36f, LATER = 0.16f;
  /// <summary>How much who has just woken up turns, to look at who is there.</summary>
  private const float LOOK = -76f;

  /// <summary>Where each of them is, which way it looks, and its color.</summary>
  private static readonly (Vector3 Place, float Yaw, bool Sleeps, Color Paint)[] _group = [
    (Vector3.Zero, 35f, false, Color.FromHtml("#C13A40")), (new Vector3(0.42f, 0f, -0.12f), 62f, false, Color.FromHtml("#3DA3BC")), (new Vector3(0.22f, 0f, 0.42f), 120f, true, Color.FromHtml("#DBA63A")),
  ];

  private readonly List<(Node3D Body, Node3D? Hat, Track Track)> _meeples = [];
  /// <summary>How much the brim of a hat is wider than a head: it slips over the face of who lies down.</summary>
  private readonly float _brim;
  private bool _isAwake;

  public Meeples() { }

  /// <param name="models">Where they come from.</param>
  /// <param name="hat">The model of what they have on their heads.</param>
  /// <param name="hats">Its colors.</param>
  public Meeples(ModelLibrary models, string? hat = null, params Color[] hats) {
    if (hat != null) foreach (var part in models[hat].Parts) _brim = Mathf.Max(_brim, (part.Transform * part.Mesh.GetAabb()).End.Z - THICK);
    foreach (var (place, yaw, sleeps, paint) in _group) {
      var meeple = Add(models["table/meeple"], paint);
      meeple.Transform = Pose(place, yaw, sleeps ? 1f : 0f);
      Node3D? piece = null;
      if (hat != null) {
        piece = models[hat].Place(hats.Length > 0 ? hats[_meeples.Count % hats.Length] : Colors.White);
        piece.Position = HatAt(sleeps ? 1f : 0f);
        meeple.AddChild(piece);
      }
      _meeples.Add((meeple, piece, AddTrack()));
    }
    Body = new Aabb(new Vector3(-0.22f, 0f, -0.32f), new Vector3(0.86f, 0.42f, 0.96f));
  }

  private Vector3 HatAt(float down, float height = 0f) => new(0f, HEAD + height, _brim * down);

  /// <summary>Standing, or lying on its back when <paramref name="down"/> is 1.</summary>
  private static Transform3D Pose(Vector3 place, float yaw, float down, float height = 0f, float lean = 0f) => new(
    new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Basis(Vector3.Right, (-Mathf.Pi * 0.5f * down) + lean), place + new Vector3(0f, (THICK * down) + height, 0f));

  /// <summary>They hop one after the other, and the one that sleeps wakes up, or goes back to it.</summary>
  public override void Touch() {
    if (IsMoving) return;
    _isAwake = !_isAwake;
    for (var i = 0; i < _meeples.Count; i++) {
      var ((body, hat, track), (place, yaw, sleeps, _)) = (_meeples[i], _group[i]);
      var (from, to) = sleeps ? (_isAwake ? 1f : 0f, _isAwake ? 0f : 1f) : (0f, 0f);
      var height = LEAP_HEIGHT * (sleeps ? 1.25f : 1f);
      float YawOf(float down) => sleeps ? yaw + (LOOK * (1f - down)) : yaw;
      track.Wait(i * LATER);
      track.Then(TimeOf(height), t => {
        var down = Mathf.Lerp(from, to, Mathf.SmoothStep(0.05f, 0.95f, t));
        body.Transform = Pose(place, YawOf(down), down, height * Arc(t), Mathf.Sin(t * Mathf.Tau) * 0.14f);
        // Hats are always a little late.
        if (hat != null) hat.Position = HatAt(down, 0.11f * Arc(Mathf.Max(0f, (t - 0.3f) / 0.7f)));
      }, 0.5f);
      track.Then(TimeOf(height * BOUNCE * 0.5f), t => body.Transform = Pose(place, YawOf(to), to, height * BOUNCE * 0.5f * Arc(t)), 0.15f);
    }
  }
}

/// <summary>There is still something hot in it.</summary>
internal sealed partial class Mug : TableThing {
  private const float FOOT = 0.30f, RIM = 0.52f;

  private readonly Track _track = null!;
  private readonly List<(Wisp Steam, Track Track)> _steam = [];

  public Mug() { }

  /// <param name="models">Where it comes from.</param>
  /// <param name="model">The mug as it is today.</param>
  /// <param name="lid">What somebody has put on it to keep it warm.</param>
  public Mug(ModelLibrary models, string model, string? lid = null) {
    Add(models[model]);
    if (lid != null) {
      var hat = Add(models[lid], place: new Vector3(0f, 0.575f, 0f), yaw: 70f);
      hat.Basis = hat.Basis.Scaled(Vector3.One * 2.6f) * new Basis(Vector3.Right, 0.10f);
    }
    _track = AddTrack();
    foreach (var (x, z) in ((float, float)[])[(-0.10f, 0.02f), (0.08f, 0.09f), (0.04f, -0.10f)]) _steam.Add((AddWisp(models["fx/wisp"], "steam", new Vector3(x, lid == null ? RIM : RIM + 0.10f, z)), AddTrack()));
  }

  public override void Touch() {
    if (!_track.IsOver) return;
    SoundManager.Instance?.PlayClink(0.9f);
    Wobble(_track, Whole, Whole.Transform, FOOT, 9f, 1.1f, 1.7f, loud => SoundManager.Instance?.PlayClink(loud * 0.30f, 0.9f), Chance(0f, Mathf.Tau));
    foreach (var (steam, track) in _steam) {
      if (track.IsOver) track.Wait(Chance(0f, 0.7f)).Then(Wisp.LIFE, steam.Show);
    }
  }
}

/// <summary>Its needle knows where the north is, even if it has to think about it.</summary>
internal sealed partial class CompassThing : TableThing {
  private const float HEIGHT = 0.182f, NORTH = 28f, TIME = 4.6f;

  private readonly Track _track = null!, _case = null!;
  private readonly Node3D _needle = null!;

  public CompassThing() { }

  public CompassThing(ModelLibrary models) {
    Add(models["table/compass_case"]);
    _needle = Add(models["table/compass_needle"], place: new Vector3(0f, HEIGHT, 0f), yaw: NORTH);
    (_track, _case) = (AddTrack(), AddTrack());
  }

  public override void Touch() {
    // Whoever pushes it again while it swings pushes it from where it is.
    _track.Stop();
    var (start, push) = (Mathf.AngleDifference(Mathf.DegToRad(NORTH), _needle.Rotation.Y), Chance(2.4f, 3.0f) * (Random.Shared.Next(2) == 0 ? 1f : -1f));
    _track.Then(TIME, t => {
      var time = t * TIME;
      var swing = Mathf.Exp(-0.95f * time) * ((start * Mathf.Cos(5.4f * time)) + (push * Mathf.Sin(5.4f * time)));
      _needle.Rotation = new Vector3(0f, Mathf.DegToRad(NORTH) + (t >= 1f ? 0f : swing), 0f);
    });
    if (_case.IsOver) Hop(_case, Whole, 0.05f, knock: 0.4f);
  }
}

/// <summary>It has six sides, and rolls as far as its last one lets it.</summary>
internal sealed partial class Pencil : TableThing {
  private const float SIDE = 0.075f;
  private const int SIDES = 6;

  private readonly Track _track = null!;
  private readonly Node3D _pencil = null!;
  private readonly Aabb _body;
  private float _place, _angle;
  private bool _isAway;

  public Pencil() { }

  public Pencil(ModelLibrary models) {
    (_pencil, _track) = (Add(models["table/pencil"]), AddTrack());
    _body = Body;
  }

  /// <summary>A pencil on one of its sides, or on the edge between two, while it turns by <paramref name="degrees"/>.</summary>
  private void Lie(float place, float angle, float degrees, float way) {
    // It turns around the edge that touches the cloth: its middle goes up on it and comes down on the other side.
    var lean = Mathf.DegToRad(30f - degrees);
    var (x, y) = (place + (way * ((SIDE * 0.5f) - (SIDE * Mathf.Sin(lean)))), SIDE * Mathf.Cos(lean));
    var middle = new Vector3(0f, SIDE * Mathf.Cos(Mathf.Pi / 6f), 0f);
    var turn = new Basis(Vector3.Forward, way * Mathf.DegToRad(angle + degrees));
    _pencil.Transform = new Transform3D(turn, new Vector3(x, y, 0f) - (turn * middle));
  }

  /// <summary>Towards the tray, and back the next time.</summary>
  public override void Touch() {
    if (IsMoving) return;
    var way = _isAway ? -1f : 1f;
    _isAway = !_isAway;
    for (var i = 0; i < SIDES; i++) {
      var (place, angle, tired) = (_place + (way * SIDE * i), (way * _angle) + (60f * i), i / (float)SIDES);
      // The slower it goes, the longer it hesitates on the edge.
      float Fall(float t) => Mathf.Lerp(t, 0.5f + (4f * (t - 0.5f) * (t - 0.5f) * (t - 0.5f)), tired * tired);
      _track.Then(0.075f + (0.19f * tired * tired), t => Lie(place, angle, 60f * Fall(t), way), 0.16f + (0.12f * (1f - tired)));
    }
    var (end, last) = (_place + (way * SIDE * SIDES), (way * _angle) + (60f * SIDES));
    // One more side is too much, and it comes back.
    _track.Then(0.34f, t => Lie(end, last, 15f * Arc(t), way), 0.08f);
    _track.Then(() => {
      (_place, _angle) = (end, way * last);
      Body = new Aabb(_body.Position + new Vector3(_place, 0f, 0f), _body.Size);
    });
  }
}

/// <summary>It burns when it's dark, unless somebody has blown it out.</summary>
internal sealed partial class Candle : TableThing {
  private static readonly StringName _flash = "flash";
  /// <summary>Where the flame starts.</summary>
  private static readonly Vector3 _wick = new(0.018f, 0.955f, 0.006f);
  /// <summary>The flame shines through the wax and on the brass below it.</summary>
  private static readonly Color _glow = new(1f, 0.66f, 0.30f, 0.30f);

  private readonly RoomLight _room = null!;
  private readonly Node3D _stick = null!, _flame = null!;
  private readonly Wisp _smoke = null!;
  private readonly Track _fire = null!, _smoking = null!;
  private bool _burns;

  public Candle() { }

  public Candle(ModelLibrary models, RoomLight room) {
    _room = room;
    _stick = Add(models["table/candle"]);
    _flame = AddLight(models["table/flame"], _wick);
    _smoke = AddWisp(models["fx/wisp"], "smoke", _wick + new Vector3(0f, 0.03f, 0f));
    (_fire, _smoking) = (AddTrack(), AddTrack());
    _burns = RoomLight.IsCandleLit;
    Glow(_burns ? 1f : 0f);
  }

  public override void _EnterTree() => _room.CandleChanged += Burn;
  public override void _ExitTree() => _room.CandleChanged -= Burn;

  private void Glow(float flame) {
    _flame.Visible = flame > 0f;
    _flame.Scale = new Vector3(0.5f + (0.5f * flame), Mathf.Max(0.01f, flame), 0.5f + (0.5f * flame));
    foreach (var child in _stick.GetChildren())
      (child as GeometryInstance3D)?.SetInstanceShaderParameter(_flash, RoomLight.IsDark ? _glow with { A = _glow.A * Mathf.Min(1f, flame) } : Colors.Transparent);
  }

  private void Burn() {
    if (RoomLight.IsCandleLit == _burns) {
      Glow(_burns ? 1f : 0f);
      return;
    }
    _burns = !_burns;
    foreach (var track in (Track[])[_fire, _smoking]) track.Stop();
    _smoke.Show(0f);
    if (_burns) {
      // It takes, flares up, and calms down.
      _fire.Then(0.16f, t => Glow(1.35f * t)).Then(0.30f, t => Glow(Mathf.Lerp(1.35f, 1f, Mathf.SmoothStep(0f, 1f, t))));
      SoundManager.Instance?.PlayRustle(0.35f);
    }
    else {
      SoundManager.Instance?.PlayBreath();
      _fire.Then(0.14f, t => Glow(1f - t));
      _smoking.Wait(0.10f).Then(Wisp.LIFE, _smoke.Show);
    }
    Wake();
  }

  public override void Touch() => _room.TouchCandle();
}

/// <summary>What has happened so far is written in there.</summary>
internal sealed partial class Notebook : TableThing {
  /// <summary>Where the cover turns, and how far: it lies on the cloth, and its spine is a little higher.</summary>
  private static readonly Vector3 _spine = new(-0.540f, 0.097f, 0f);
  private const float OPEN = 183.5f;

  private readonly Track _track = null!;
  private readonly Node3D _cover = null!;
  private readonly Aabb _shut;
  private float _angle;

  /// <summary>
  /// Tells that somebody wants to read it, or has read enough. Whoever answers yes will open and close it; otherwise it does it
  /// on its own.
  /// </summary>
  public Func<bool>? Asked { get; set; }
  public bool IsOpen { get; private set; }

  public Notebook() { }

  public Notebook(ModelLibrary models) {
    Add(models["table/notebook_pages"]);
    _cover = Add(models["table/notebook_cover"], place: _spine);
    (_track, _shut) = (AddTrack(), Body);
  }

  public override void Touch() {
    if (Asked?.Invoke() != true) Show(!IsOpen);
  }

  public void Show(bool open) {
    if (open == IsOpen) return;
    IsOpen = open;
    _track.Stop();
    SoundManager.Instance?.PlayRustle(0.9f);
    var (from, to) = (_angle, open ? OPEN : 0f);
    void Turn(float degrees) {
      _angle = degrees;
      _cover.Basis = new Basis(Vector3.Back, Mathf.DegToRad(degrees));
    }
    // A finger lifts it to the top, and it falls on the other side.
    _track.Then(0.24f, t => Turn(Mathf.Lerp(from, 92f, Mathf.Sin(t * Mathf.Pi * 0.5f)))).Then(0.24f, t => Turn(Mathf.Lerp(92f, to, t * t)), 0.55f);
    _track.Then(0.16f, t => Turn(to + ((open ? -5f : 5f) * Arc(t))), 0.15f);
    Body = open ? _shut.Merge(new Aabb(new Vector3(-1.62f, 0f, -0.39f), new Vector3(1f, 0.04f, 0.78f))) : _shut;
    Wake();
  }
}

/// <summary>An old map. Whoever pulls it wants to see where everything is.</summary>
internal sealed partial class Scroll : TableThing {
  private readonly Track _track = null!;

  public event Action? Asked;

  public Scroll() { }
  public Scroll(ModelLibrary models) {
    Add(models["table/scroll"]);
    _track = AddTrack();
  }

  public override void Touch() {
    Asked?.Invoke();
    if (IsMoving) return;
    SoundManager.Instance?.PlayRustle(1f);
    Hop(_track, Whole, 0.09f, knock: 0.25f);
  }
}

/// <summary>A deck of cards that have something to say. One of them is turned over at every touch.</summary>
internal sealed partial class CardDeck : TableThing {
  private const float THICK = 0.008f, TOP = 0.1485f + 0.018f, LIFT = 0.62f;
  /// <summary>Where the cards that have been read are.</summary>
  private static readonly Transform3D _read = new(new Basis(Vector3.Up, Mathf.DegToRad(38f)), new Vector3(0.62f, THICK, 0.30f));

  private static readonly StringName _tint = "tint";
  private static readonly Color[] _paints = [Color.FromHtml("#3DA3BC"), Color.FromHtml("#6CA04B"), Color.FromHtml("#B2503A"), Color.FromHtml("#7A57A5"), Color.FromHtml("#DF8338"), Color.FromHtml("#2D8989")];

  private readonly Track _track = null!;
  private readonly Node3D _card = null!, _last = null!;
  private int _paint;

  /// <summary>A card has been turned, and can be read. It comes with the color of its picture.</summary>
  public event Action<Color>? Turned;

  public CardDeck() { }

  public CardDeck(ModelLibrary models) {
    Add(models["table/deck"]);
    _last = Add(models["table/card"], _paints[0]);
    _last.Transform = _read;
    _card = Add(models["table/card"], _paints[1]);
    _card.Visible = false;
    Body = new Aabb(new Vector3(-0.40f, 0f, -0.55f), new Vector3(1.42f, 0.20f, 1.40f));
    _track = AddTrack();
  }

  private static void Paint(Node3D card, Color paint) {
    foreach (var child in card.GetChildren()) (child as GeometryInstance3D)?.SetInstanceShaderParameter(_tint, paint);
  }

  /// <summary>The top one comes up, turns over on its way and falls on the ones that have been read.</summary>
  public override void Touch() {
    if (IsMoving) return;
    _paint = (_paint + Random.Shared.Next(1, _paints.Length)) % _paints.Length;
    Paint(_card, _paints[_paint]);
    // Face down on the deck; the axis that it turns around goes with it.
    var from = new Vector3(0f, TOP, 0f);
    var to = _read.Origin + new Vector3(0f, THICK * 2f, 0f);
    void At(float t) {
      var (over, along) = (Mathf.SmoothStep(0.12f, 0.80f, t), Mathf.SmoothStep(0.05f, 0.95f, t));
      var turn = new Basis(Vector3.Up, Mathf.DegToRad(38f * along)) * new Basis(Vector3.Back, Mathf.Pi * (1f - over));
      _card.Transform = new Transform3D(turn, from.Lerp(to, along) + new Vector3(0f, LIFT * Mathf.Pow(Mathf.Sin(t * Mathf.Pi), 0.8f), 0f));
    }
    At(0f);
    _card.Visible = true;
    SoundManager.Instance?.PlayRustle(0.55f);
    _track.Then(0.30f, t => At(0.5f * t)).Then(() => Turned?.Invoke(_paints[_paint])).Then(0.30f, t => At(0.5f + (0.5f * t)), 0.18f);
    _track.Then(() => {
      Paint(_last, _paints[_paint]);
      _card.Visible = false;
    });
  }
}
