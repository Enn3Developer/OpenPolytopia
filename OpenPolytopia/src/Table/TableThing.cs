namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Something on the table that isn't part of the board. When it's touched it works out its whole movement, one step after the
/// other, and does nothing at all before and after it.
/// </summary>
internal abstract partial class TableThing : Node3D {
  private const string MATERIALS = "res://assets/materials/";

  private static readonly StringName _flash = "flash", _share = "share";

  /// <summary>Everything falls as fast as the die: how long a leap of one takes.</summary>
  protected const float LEAP = 0.738f;
  /// <summary>How much of its height a piece of wood gets back when it bounces.</summary>
  protected const float BOUNCE = 0.2f;

  /// <summary>One movement after the other. A thing made of more parts has more of these, to move them at the same time.</summary>
  protected sealed class Track {
    /// <summary>A piece of a movement: how long it takes, where things are from 0 to 1 of it, and how hard they knock at the end.</summary>
    private readonly record struct Step(float Time, Action<float> At, float Knock);

    private readonly Queue<Step> _steps = [];
    private float _elapsed;

    public bool IsOver => _steps.Count == 0;

    /// <param name="time">Seconds.</param>
    /// <param name="at">Puts everything in its place at a moment of the step, from 0 to 1.</param>
    /// <param name="knock">How loud it is when it ends, from 0 to 1.</param>
    public Track Then(float time, Action<float> at, float knock = 0f) {
      _steps.Enqueue(new Step(time, at, knock));
      return this;
    }

    public Track Then(Action done) => Then(0f, _ => done());
    public Track Wait(float time) => Then(time, _ => { });

    public void Stop() {
      _steps.Clear();
      _elapsed = 0f;
    }

    public void Advance(float delta) {
      _elapsed += delta;
      while (_steps.TryPeek(out var step) && _elapsed >= step.Time) {
        _elapsed -= step.Time;
        _steps.Dequeue();
        step.At(1f);
        if (step.Knock > 0f) Knock(step.Knock);
      }
      if (_steps.TryPeek(out var now)) now.At(_elapsed / now.Time);
      else _elapsed = 0f;
    }
  }

  private readonly List<Track> _tracks = [];
  private Track? _startled;
  /// <summary>Everything it's made of, to move it all together.</summary>
  protected Node3D Whole { get; } = new();

  /// <summary>How high something can leap until there is nothing left of the dark around its feet, and how low feet are.</summary>
  private const float SHADE_HEIGHT = 0.55f, FEET = 0.05f;
  private static readonly PlaneMesh _pane = new() { Size = Vector2.One };
  private readonly List<(Node3D Piece, PieceModel Model, ContactShade Shade, MeshInstance3D Pane, float Low)> _shades = [];
  private readonly List<(Node3D Piece, PieceModel Model)> _pieces = [];

  protected TableThing() => AddChild(Whole);

  /// <summary>What has to be hit to touch it, seen from its own place.</summary>
  public Aabb Body { get; protected set; }
  public virtual bool IsMoving => _tracks.Exists(track => !track.IsOver);

  /// <summary>Whether something happens when it's touched.</summary>
  public virtual bool CanBeTouched => true;

  /// <summary>The right of the screen and the way to who sits at the table, seen from this thing.</summary>
  protected Vector3 Right => (Basis.Inverse() * IsometricCamera.View.X).Normalized();
  protected Vector3 Near => Right.Cross(Vector3.Up);

  /// <summary>Somebody has put a finger on it.</summary>
  public abstract void Touch();

  /// <summary>Somebody has put a finger on it, and it has to start moving.</summary>
  public void Poke() {
    Touch();
    Wake();
  }

  /// <summary>From now on it moves, until everything is over.</summary>
  protected void Wake() => SetProcess(IsMoving);

  public override void _Ready() {
    LayShades();
    Wake();
  }

  public override void _Process(double delta) {
    Advance((float)Math.Min(delta, 0.05));
    MoveShades();
  }

  public virtual void Advance(float delta) {
    foreach (var track in _tracks) track.Advance(delta);
    if (!IsMoving) SetProcess(false);
  }

  /// <summary>Something heavy has fallen on the table, and everything on it leaps a little.</summary>
  /// <param name="height">How high.</param>
  public virtual void Startle(float height) {
    if (IsMoving || !CanBeTouched) return;
    _startled ??= AddTrack();
    Hop(_startled, Whole, height, knock: 0f);
    Wake();
  }

  /// <summary>Somebody has just brought it: it comes from above, and is put down where it belongs.</summary>
  public void Arrive() {
    var (rest, height, track) = (Whole.Transform, 0.85f, _startled ??= AddTrack());
    void At(float up) => Whole.Transform = rest with { Origin = rest.Origin + new Vector3(0f, up, 0f) };
    At(height);
    MoveShades();
    track.Then(0.34f, t => At(height * (1f - (t * t))), 0.5f).Then(TimeOf(0.05f), t => At(0.05f * Arc(t)), 0.15f);
    Wake();
  }

  // Where it stands ---------------------------------------------------------------------------------------------

  /// <summary>Darkens the cloth around every piece that touches it.</summary>
  private void LayShades() {
    foreach (var (piece, model) in _pieces) {
      var low = (Whole.Transform * piece.Transform * model.Box).Position.Y;
      if (low > FEET) continue;
      var shade = ContactShade.Of(model);
      var pane = new MeshInstance3D { Mesh = _pane, MaterialOverride = shade.Paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
      AddChild(pane);
      _shades.Add((piece, model, shade, pane, low));
    }
    _pieces.Clear();
    MoveShades();
  }

  /// <summary>Where a piece stands: the middle of its foot, as high as the lowest part of it is. A die has six feet, and any of them will do.</summary>
  private Vector3 FootOf(Node3D piece, PieceModel model) {
    var place = Whole.Transform * piece.Transform;
    var box = place * model.Box;
    return (place.Basis.Y.Normalized().Y > 0.9f ? place * ContactShade.Of(model).Middle : box.GetCenter()) with { Y = box.Position.Y };
  }

  /// <summary>The shades go where the pieces go, but they stay on the cloth: the higher something is, the less there is to see of it.</summary>
  private void MoveShades() {
    foreach (var (piece, model, shade, pane, low) in _shades) {
      var place = Whole.Transform * piece.Transform;
      var (middle, ahead) = (FootOf(piece, model), place.Basis.X with { Y = 0f });
      if (ahead.LengthSquared() < 0.25f) ahead = (place.Basis.Z with { Y = 0f }).Rotated(Vector3.Up, Mathf.Pi * 0.5f);
      pane.Transform = new Transform3D(new Basis(Vector3.Up, -Mathf.Atan2(ahead.Z, ahead.X)) * Basis.FromScale(new Vector3(shade.Size.X, 1f, shade.Size.Y)), new Vector3(middle.X, 0.004f, middle.Z));
      pane.SetInstanceShaderParameter(_share, piece.IsVisibleInTree() || !IsInsideTree() ? 1f - Mathf.SmoothStep(0f, SHADE_HEIGHT, middle.Y - low) : 0f);
    }
  }

  // What it's made of -------------------------------------------------------------------------------------------

  /// <summary>Adds a model to it, and makes what can be touched large enough for it.</summary>
  protected Node3D Add(PieceModel model, Color? tint = null, Vector3 place = default, float yaw = 0f) {
    var node = model.Place(tint ?? Colors.White);
    node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), place);
    Whole.AddChild(node);
    _pieces.Add((node, model));
    foreach (var part in model.Parts) {
      var box = node.Transform * part.Transform * part.Mesh.GetAabb();
      Body = Body.HasVolume() ? Body.Merge(box) : box;
    }
    return node;
  }

  /// <summary>Adds something that burns: it makes light, and has no shadow.</summary>
  protected Node3D AddLight(PieceModel model, Vector3 place = default, string material = "flame") {
    var light = model.Place(Colors.White, material: GD.Load<Material>($"{MATERIALS}{material}.tres"), castShadow: false);
    light.Position = place;
    Whole.AddChild(light);
    return light;
  }

  /// <summary>Adds a place where smoke or steam comes out when somebody wants it to.</summary>
  protected Wisp AddWisp(PieceModel model, string kind, Vector3 place) {
    var wisp = new Wisp(model, kind, place);
    AddChild(wisp);
    return wisp;
  }

  /// <summary>Lets something shine by itself, for what has a light in it or on it.</summary>
  protected static void Shine(Node3D node, Color glow) {
    foreach (var child in node.GetChildren()) (child as GeometryInstance3D)?.SetInstanceShaderParameter(_flash, glow);
  }

  protected Track AddTrack() {
    var track = new Track();
    _tracks.Add(track);
    return track;
  }

  // How things move ----------------------------------------------------------------------------------------------

  protected static void Knock(float strength) => SoundManager.Instance?.PlayKnock(strength);

  protected static float Chance(float from, float to) => Mathf.Lerp(from, to, Random.Shared.NextSingle());

  /// <summary>The way of something that is thrown up and falls: 0 at both ends, 1 in the middle.</summary>
  protected static float Arc(float t) => 4f * t * (1f - t);

  /// <summary>How long something that goes this high is in the air.</summary>
  protected static float TimeOf(float height) => LEAP * Mathf.Sqrt(height);

  /// <summary>Turns a transform around an axis that goes through a point.</summary>
  protected static Transform3D Turned(Transform3D rest, Vector3 point, Vector3 axis, float angle) {
    var turn = new Basis(axis, angle);
    return new Transform3D(turn, point - (turn * point)) * rest;
  }

  /// <summary>Something heavy that has been pushed: up on an edge of its foot, back, on the other one, and every time less.</summary>
  /// <param name="track">The movement to add it to.</param>
  /// <param name="piece">What moves.</param>
  /// <param name="foot">From the middle of its foot to the edge.</param>
  /// <param name="degrees">How far it leans the first time.</param>
  protected void Rock(Track track, Node3D piece, float foot, float degrees) {
    var (rest, side) = (piece.Transform, Random.Shared.Next(2) == 0 ? 1f : -1f);
    for (var i = 0; i < 4; i++) {
      var (angle, way) = (Mathf.DegToRad(degrees) * Mathf.Pow(0.42f, i), i % 2 == 0 ? side : -side);
      // Up on the right edge, it leans to the right.
      var (edge, axis) = (rest.Origin + (Right * foot * way), Near * -way);
      track.Then(0.40f * Mathf.Pow(0.72f, i), t => piece.Transform = Turned(rest, edge, axis, angle * Arc(t)), 0.42f * Mathf.Pow(0.5f, i));
    }
  }

  /// <summary>Something light that leaps on the spot, and once more as it lands.</summary>
  /// <param name="track">The movement to add it to.</param>
  /// <param name="piece">What moves.</param>
  /// <param name="height">How high it goes.</param>
  /// <param name="turn">How much it has turned around itself in the end, in degrees.</param>
  /// <param name="knock">How loud it is.</param>
  /// <param name="from">Where it will be when it starts, if it isn't there yet.</param>
  protected void Hop(Track track, Node3D piece, float height, float turn = 0f, float knock = 0.4f, Transform3D? from = null) {
    // It can't lean more than there is room for below its edge.
    var room = height / (Mathf.Max(Body.Size.X, Body.Size.Z) * 0.5f);
    var (rest, lean) = (from ?? piece.Transform, Near * Chance(-1f, 1f) * Mathf.Min(0.16f, room));
    Transform3D At(float up, float tilt, float round) {
      var basis = new Basis(Vector3.Up, Mathf.DegToRad(round));
      if (lean.LengthSquared() > 0.0001f) basis = new Basis(lean.Normalized(), lean.Length() * tilt) * basis;
      return new Transform3D(basis * rest.Basis, rest.Origin + new Vector3(0f, up, 0f));
    }
    track.Then(TimeOf(height), t => piece.Transform = At(height * Arc(t), Mathf.Sin(t * Mathf.Pi), turn * t), knock);
    track.Then(TimeOf(height * BOUNCE), t => piece.Transform = At(height * BOUNCE * Arc(t), 0f, turn), knock * 0.35f);
  }

  /// <summary>
  /// Something round that comes to rest on its rim, like a plate or a coin: the flatter it lies, the faster it goes around.
  /// It ends as it was.
  /// </summary>
  /// <param name="track">The movement to add it to.</param>
  /// <param name="piece">What moves.</param>
  /// <param name="rest">How it lies in the end.</param>
  /// <param name="radius">From the middle of its foot to the rim.</param>
  /// <param name="degrees">How much it leans at the beginning.</param>
  /// <param name="time">Seconds.</param>
  /// <param name="speed">How fast it goes around at the beginning, in turns every second.</param>
  /// <param name="noise">What it sounds like, with how loud it is.</param>
  /// <param name="start">Which way it leans at the beginning.</param>
  /// <param name="isSpinning">Whether it was already going around, like a coin on its edge, and hasn't just been pushed.</param>
  protected static void Wobble(Track track, Node3D piece, Transform3D rest, float radius, float degrees, float time, float speed, Action<float> noise, float start, bool isSpinning = false) {
    // How far around it has gone at every moment, and how far it has rolled along its own rim meanwhile.
    const int moments = 64;
    var (around, rolled) = (new float[moments + 1], new float[moments + 1]);
    const float push = 0.12f;
    float Lean(float t) => Mathf.DegToRad(degrees) * Mathf.Pow(1f - t, 0.6f) * (isSpinning ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Min(t / push, 1f)));
    var first = Mathf.Sqrt(Mathf.Sin(Mathf.DegToRad(degrees)));
    // What has just been pushed looks where it looked before.
    (around[0], rolled[0]) = (start, isSpinning ? 0f : -start);
    for (var i = 1; i <= moments; i++) {
      var lean = Lean(Mathf.Max((i - 0.5f) / moments, push));
      var step = speed * Mathf.Tau * Mathf.Min(first / Mathf.Sqrt(Mathf.Sin(lean)), 5f) * time / moments;
      (around[i], rolled[i]) = (around[i - 1] + step, rolled[i - 1] - (step * Mathf.Cos(lean)));
    }
    var (drift, rounds) = (around[^1] + rolled[^1], 0);
    track.Then(time, t => {
      var at = Mathf.Min((int)(t * moments), moments - 1);
      var (share, lean) = ((t * moments) - at, Lean(t));
      var (yaw, roll) = (Mathf.Lerp(around[at], around[at + 1], share), Mathf.Lerp(rolled[at], rolled[at + 1], share) - (drift * t));
      var turn = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, lean) * new Basis(Vector3.Up, roll);
      piece.Transform = new Transform3D(turn * rest.Basis, rest.Origin + new Vector3(0f, radius * Mathf.Sin(lean), 0f));
      // It can be heard every time the rim comes down on the same side.
      var round = (int)((yaw - start) / Mathf.Pi);
      if (round == rounds || t >= 1f) return;
      rounds = round;
      noise(1f - (t * 0.75f));
    });
  }
}

/// <summary>A thread of smoke, or of steam, that goes up and is gone.</summary>
internal sealed partial class Wisp : Node3D {
  /// <summary>Seconds, the same as in <c>wisp.gdshader</c>.</summary>
  public const float LIFE = 2.6f;

  private static readonly StringName _age = "age", _seed = "seed";
  private readonly List<GeometryInstance3D> _meshes = [];

  public Wisp() { }

  /// <param name="model">The model that the shader bends.</param>
  /// <param name="kind">Its paint: <c>smoke</c> or <c>steam</c>.</param>
  /// <param name="place">Where it comes out.</param>
  public Wisp(PieceModel model, string kind, Vector3 place) {
    var thread = model.Place(Colors.White, material: GD.Load<Material>($"res://assets/materials/{kind}.tres"), castShadow: false);
    foreach (var child in thread.GetChildren()) {
      if (child is GeometryInstance3D mesh) {
        // The shader takes it far from where the engine thinks it is.
        mesh.ExtraCullMargin = 2f;
        mesh.SetInstanceShaderParameter(_seed, Random.Shared.NextSingle());
        _meshes.Add(mesh);
      }
    }
    AddChild(thread);
    (Position, Visible) = (place, false);
  }

  /// <summary>How far it is in its short life, from 0 to 1.</summary>
  public void Show(float age) {
    Visible = age is > 0f and < 1f;
    foreach (var mesh in _meshes) mesh.SetInstanceShaderParameter(_age, age);
  }
}
