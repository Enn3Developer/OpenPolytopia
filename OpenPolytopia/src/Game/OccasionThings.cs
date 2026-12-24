// cspell:ignore Slerp
namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>It shines when it's dark. A push, and the snow comes off its branches.</summary>
internal sealed partial class Fir : TableThing {
  private const int FLAKES = 12;
  private const float TALL = 1.9f, WIDE = 0.62f;
  /// <summary>What its lights do to the cloth around it, and to its own branches.</summary>
  private static readonly Vector3 _light = new(0.50f, 0.42f, 0.30f);
  private static readonly Color _glow = new(1f, 0.85f, 0.45f, 0.045f);

  private readonly RoomLight _room = null!;
  private readonly Node3D _branches = null!;
  private readonly Track _track = null!, _bells = null!;
  private readonly List<(Node3D Flake, Track Track)> _snow = [];

  public Fir() { }

  public Fir(ModelLibrary models, RoomLight room) {
    _room = room;
    _branches = Add(models["occasions/fir"]);
    AddLight(models["occasions/fir_lights"], material: "fairy_lights");
    (_track, _bells) = (AddTrack(), AddTrack());
    for (var i = 0; i < FLAKES; i++) {
      var flake = models["fx/confetti_a"].Place(Colors.White, castShadow: false);
      flake.Visible = false;
      AddChild(flake);
      _snow.Add((flake, AddTrack()));
    }
  }

  public override void _EnterTree() => _room.CandleChanged += Glow;

  public override void _Ready() {
    base._Ready();
    _room.PutLantern(Position, _light);
    Glow();
  }

  public override void _ExitTree() {
    _room.CandleChanged -= Glow;
    _room.PutLantern(Position, Vector3.Zero);
  }

  /// <summary>The candle lights itself when it gets dark, and that's the moment for the fir too.</summary>
  private void Glow() => Shine(_branches, RoomLight.IsDark ? _glow : Colors.Transparent);

  public override void Touch() {
    if (!_track.IsOver) return;
    SoundManager.Instance?.PlayRustle(1f);
    var (rest, axis) = (Whole.Transform, Near.Rotated(Vector3.Up, Chance(-0.7f, 0.7f)));
    _track.Then(1.5f, t => {
      var tired = Mathf.Exp(-3.6f * t) * (1f - t);
      Whole.Transform = new Transform3D(new Basis(axis, 0.10f * tired * Mathf.Sin(t * 27f)) * new Basis(Vector3.Up, 0.16f * tired * Mathf.Sin(t * 34f)) * rest.Basis, rest.Origin);
    });
    // Two baubles that touch, somewhere in there.
    if (_bells.IsOver) for (var i = 0; i < 4; i++) _bells.Wait(Chance(0.06f, 0.17f)).Then(() => SoundManager.Instance?.PlayClink(Chance(0.15f, 0.40f), Chance(1.5f, 2.0f)));
    foreach (var (flake, track) in _snow) if (track.IsOver) Drop(flake, track);
  }

  /// <summary>A flake comes down swaying, lies on the cloth for a moment and melts.</summary>
  private static void Drop(Node3D flake, Track track) {
    var (height, angle, phase) = (Chance(0.45f, TALL), Chance(0f, Mathf.Tau), Chance(0f, Mathf.Tau));
    var way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
    var from = (way * WIDE * (1.05f - (height / TALL * 0.8f))) + new Vector3(0f, height, 0f);
    var to = (from + (way * Chance(0.05f, 0.30f))) with { Y = 0.012f };
    track.Wait(Chance(0f, 0.35f)).Then(() => flake.Visible = true);
    track.Then(0.55f + (height * 0.45f), t => {
      flake.Position = from.Lerp(to, t) + (way.Cross(Vector3.Up) * 0.06f * Mathf.Sin(phase + (t * 9f)) * (1f - t));
      flake.Basis = new Basis(way, (1f - t) * Mathf.Sin(phase + (t * 11f))).Scaled(Vector3.One * 0.9f);
    });
    track.Wait(0.5f).Then(0.7f, t => flake.Scale = Vector3.One * Mathf.Max(0.01f, 0.9f * (1f - t))).Then(() => flake.Visible = false);
  }
}

/// <summary>A box with a lid. It keeps its secret until the day comes; then there is a piece of somebody in it.</summary>
internal sealed partial class Present : TableThing {
  /// <summary>How high the box is without its lid, and the straw in it.</summary>
  private const float TALL = 0.40f, STRAW = 0.27f, SIZE = 0.80f;
  private static readonly string[] _pieces = ["fox", "rabbit", "duck", "cat", "bear", "turtle"];
  private static int _next;

  private readonly Track _track = null!, _lidTrack = null!;
  private readonly Node3D _lid = null!;
  private readonly PieceModel _surprise = null!;
  private readonly Color _paper;
  private Node3D? _piece;

  public bool IsOpen => _piece != null;

  public Present() { }

  public Present(ModelLibrary models, Color paper) {
    Add(models["occasions/gift"], paper);
    _lid = Add(models["occasions/gift_lid"], paper, new Vector3(0f, TALL, 0f));
    (_track, _lidTrack, _paper) = (AddTrack(), AddTrack(), paper);
    _surprise = models["tokens/" + _pieces[_next++ % _pieces.Length]];
  }

  public override void Touch() {
    if (IsMoving) return;
    if (_piece != null) Hop(_track, _piece, 0.30f, 360f, 0.3f);
    else if (Occasions.CanOpenPresents(TableClock.Now)) Open();
    else Shake();
  }

  /// <summary>Not yet. But there is something in it.</summary>
  private void Shake() {
    var (rest, lid, right, near) = (Whole.Transform, _lid.Transform, Right, Near);
    for (var i = 0; i < 3; i++) {
      var (way, height) = (i % 2 == 0 ? 1f : -1f, 0.13f * (1f - (i * 0.25f)));
      _track.Then(TimeOf(height), t => Whole.Transform = new Transform3D(new Basis(near, way * 0.13f * Mathf.Sin(t * Mathf.Pi)) * rest.Basis, rest.Origin + (right * way * 0.035f * Mathf.Sin(t * Mathf.Pi)) + new Vector3(0f, height * Arc(t), 0f)), 0.5f - (i * 0.1f));
      // The lid comes down a little later than the box.
      _lidTrack.Then(TimeOf(height), t => _lid.Transform = lid.Translated(new Vector3(0f, 0.07f * Arc(Mathf.Max(0f, (t - 0.4f) / 0.6f)), 0f)));
    }
    _track.Then(() => Whole.Transform = rest);
  }

  private void Open() {
    SoundManager.Instance?.PlayRustle(1f);
    var (rest, right, near) = (_lid.Transform, Right, Near);
    // The lid flies off and leans on the back of the box.
    var end = new Transform3D(new Basis(right, Mathf.DegToRad(-68f)) * rest.Basis, (near * -0.42f) + new Vector3(0f, 0.375f, 0f));
    var (from, to) = (rest.Basis.GetRotationQuaternion(), end.Basis.GetRotationQuaternion());
    _lidTrack.Then(TimeOf(0.8f), t => _lid.Transform = new Transform3D(new Basis(from.Slerp(to, Mathf.SmoothStep(0f, 1f, t))), rest.Origin.Lerp(end.Origin, t) + new Vector3(0f, 0.8f * Arc(t), 0f)), 0.7f);

    var piece = _piece = _surprise.Place(_paper.Lightened(0.35f));
    Whole.AddChild(piece);
    var place = new Vector3(0f, STRAW + (0.2f * SIZE), 0f);
    var turn = new Basis(right, Vector3.Up, near);
    piece.Transform = new Transform3D(turn.Scaled(Vector3.One * 0.01f), place with { Y = 0.1f });
    // Up over the rim, once around, and down on the straw.
    _track.Wait(0.12f).Then(TimeOf(0.75f), t => {
      var size = SIZE * Mathf.SmoothStep(0f, 0.3f, t);
      piece.Transform = new Transform3D((new Basis(Vector3.Up, Mathf.Tau * t) * turn).Scaled(Vector3.One * Mathf.Max(0.01f, size)), new Vector3(0f, Mathf.Lerp(0.1f, place.Y, t) + (0.75f * Arc(t)), 0f));
    }, 0.4f);
    Hop(_track, piece, 0.07f, knock: 0.15f, from: new Transform3D(turn.Scaled(Vector3.One * SIZE), place));
  }
}

/// <summary>There is a light in it, day and night, until somebody puts it out.</summary>
internal sealed partial class Lantern : TableThing {
  /// <summary>How far in front of it the light falls on the cloth.</summary>
  private const float SPILL = 0.75f;
  private static readonly Vector3 _glow = new(0.62f, 0.40f, 0.25f);

  private readonly RoomLight? _room;
  private readonly Node3D _light = null!;
  private readonly Track _track = null!, _smoking = null!;
  private readonly Wisp _smoke = null!;

  public Lantern() { }

  /// <param name="models">Where it comes from.</param>
  /// <param name="room">The room that it lights, if it's large enough for that.</param>
  public Lantern(ModelLibrary models, RoomLight? room) {
    _room = room;
    Add(models["occasions/pumpkin"]);
    _light = AddLight(models["occasions/pumpkin_light"]);
    _smoke = AddWisp(models["fx/wisp"], "smoke", new Vector3(0f, 0.55f, 0.52f));
    (_track, _smoking) = (AddTrack(), AddTrack());
  }

  public override void _Ready() {
    base._Ready();
    Spill(_light.Visible);
  }

  public override void _ExitTree() => Spill(false);

  private void Spill(bool burns) => _room?.PutLantern(Transform * new Vector3(0f, 0f, SPILL), burns ? _glow : Vector3.Zero);

  public override void Touch() {
    if (!_track.IsOver) return;
    var burns = _light.Visible;
    Rock(_track, Whole, 0.30f, 6f);
    _smoking.Stop();
    _smoke.Show(0f);
    if (burns) {
      SoundManager.Instance?.PlayBreath();
      _smoking.Wait(0.1f).Then(Wisp.LIFE, _smoke.Show);
    }
    else SoundManager.Instance?.PlayRustle(0.35f);
    _light.Visible = !burns;
    Spill(!burns);
  }
}

/// <summary>An alarm clock that tells the right time: who waits for midnight can wait here.</summary>
internal sealed partial class AlarmClock : TableThing {
  /// <summary>The middle of its face.</summary>
  private static readonly Vector3 _axis = new(0f, 0.500f, 0.126f);
  private const float LONG = 0.262f, SHORT = 0.170f, RINGING = 0.80f;

  private readonly Track _track = null!;
  private readonly Node3D _hours = null!, _minutes = null!;

  public AlarmClock() { }

  public AlarmClock(ModelLibrary models) {
    Add(models["occasions/clock"]);
    Node3D Hand(float length, float width, float rise) {
      var hand = Add(models["occasions/clock_hand"], place: _axis + new Vector3(0f, 0f, rise));
      hand.Scale = new Vector3(width, length, 0.35f);
      return hand;
    }
    (_hours, _minutes, _track) = (Hand(SHORT, 0.30f, 0.004f), Hand(LONG, 0.22f, 0.014f), AddTrack());
    Tell(TableClock.Now);
  }

  /// <summary>Puts the hands where they have to be.</summary>
  public void Tell(DateTime now) {
    static void Turn(Node3D hand, double share) => hand.Basis = new Basis(Vector3.Forward, (float)(share * Math.Tau)) * Basis.FromScale(hand.Basis.Scale);
    Turn(_hours, now.TimeOfDay.TotalHours % 12.0 / 12.0);
    Turn(_minutes, now.TimeOfDay.TotalMinutes % 60.0 / 60.0);
  }

  /// <summary>It rings, and dances on its feet because of that.</summary>
  public override void Touch() {
    if (IsMoving) return;
    var (rest, right, near) = (Whole.Transform, Right, Near);
    SoundManager.Instance?.PlayRing();
    _track.Then(RINGING, t => {
      var (shake, tired) = (Mathf.Sin(t * RINGING * Mathf.Tau * 21f), 1f - (t * t));
      Whole.Transform = new Transform3D(new Basis(near, 0.045f * shake * tired) * rest.Basis, rest.Origin + (right * 0.012f * shake * tired) + new Vector3(0f, 0.022f * Mathf.Abs(shake) * tired, 0f));
    }, 0.2f);
  }
}

/// <summary>Three of them, and somebody has just said something nice.</summary>
internal sealed partial class Goblets : TableThing {
  /// <summary>From the middle to each of the two that stand side by side, and their feet.</summary>
  private const float APART = 0.232f, FOOT = 0.16f;

  private readonly List<(Node3D Glass, float Way, Track Track)> _pair = [];

  public Goblets() { }

  public Goblets(ModelLibrary models) {
    foreach (var way in (float[])[-1f, 1f]) _pair.Add((Add(models["occasions/goblet"], place: new Vector3(way * APART, 0f, 0f)), way, AddTrack()));
    Add(models["occasions/goblet"], place: new Vector3(0.05f, 0f, -0.44f));
  }

  /// <summary>Cheers: apart first, then together until they touch, and back on their feet.</summary>
  public override void Touch() {
    if (IsMoving) return;
    foreach (var (glass, way, track) in _pair) {
      var rest = glass.Transform;
      void Lean(float degrees, float height) {
        // Outwards when it's more than nothing, on the edge of the foot that is on that side.
        var side = degrees > 0f ? way : -way;
        glass.Transform = Turned(rest, rest.Origin + new Vector3(side * FOOT, 0f, 0f), Vector3.Back, -side * Mathf.DegToRad(Mathf.Abs(degrees))).Translated(new Vector3(0f, height, 0f));
      }
      track.Then(0.20f, t => Lean(11f * Mathf.Sin(t * Mathf.Pi * 0.5f), 0.05f * t)).Then(0.17f, t => Lean(Mathf.Lerp(11f, -2.6f, t * t), 0.05f));
      if (way > 0f) track.Then(() => SoundManager.Instance?.PlayClink(0.8f, 1.25f));
      track.Then(0.30f, t => Lean(Mathf.Lerp(-2.6f, 0f, t) + (5f * Arc(t)), 0.05f * (1f - t)), 0.22f);
      track.Then(() => glass.Transform = rest);
    }
  }
}

/// <summary>A painted egg that lies on its side. It can't stay still for long.</summary>
internal sealed partial class PaintedEgg : TableThing {
  private const float THICK = 0.155f, TIME = 2.2f;

  private readonly Track _track = null!;
  private readonly Node3D _egg = null!;

  public PaintedEgg() { }

  /// <param name="model">With its middle at the origin and the small end up.</param>
  /// <param name="paint">What it was dipped in.</param>
  /// <param name="roll">Which side of it is up, in degrees.</param>
  public PaintedEgg(PieceModel model, Color paint, float roll) {
    _egg = Add(model, paint);
    _egg.Transform = new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(82f)) * new Basis(Vector3.Up, Mathf.DegToRad(roll)), new Vector3(0f, THICK, 0f));
    Body = _egg.Transform * Body;
    _track = AddTrack();
  }

  /// <summary>It rolls to a side and to the other, and swings around its big end meanwhile.</summary>
  public override void Touch() {
    if (IsMoving) return;
    var (rest, way) = (_egg.Transform, Random.Shared.Next(2) == 0 ? 1f : -1f);
    _track.Then(TIME, t => {
      var swing = Mathf.Exp(-3.2f * t) * (1f - t) * Mathf.Sin(t * 15f) * way;
      var away = 0.17f * swing;
      _egg.Transform = new Transform3D(new Basis(Vector3.Up, 0.55f * swing) * new Basis(Vector3.Back, -away / THICK) * rest.Basis, rest.Origin + new Vector3(away, 0f, 0f));
    });
    Knock(0.2f);
  }
}

/// <summary>It can't fly yet, but it tries.</summary>
internal sealed partial class Chick : TableThing {
  private readonly Track _track = null!;

  public Chick() { }

  public Chick(ModelLibrary models) {
    Add(models["occasions/chick"]);
    _track = AddTrack();
  }

  public override void Touch() {
    if (IsMoving) return;
    // Once around, in three hops.
    var rest = Whole.Transform;
    for (var i = 0; i < 3; i++) Hop(_track, Whole, 0.20f + (i * 0.05f), 120f, 0.25f, new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / 3f) * rest.Basis, rest.Origin));
    _track.Then(() => Whole.Transform = rest);
  }
}
