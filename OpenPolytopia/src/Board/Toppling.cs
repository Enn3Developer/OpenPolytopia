namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>
/// What there is to know about the shape of a piece to lay it on its side: the edge of its stand and the widest ones above
/// it. A sword that ends up below the board bothers nobody; a piece that floats over it does.
/// </summary>
internal sealed class Silhouette {
  /// <summary>An ellipse that lies flat, and how far it goes on both sides.</summary>
  private readonly record struct Ring(Vector3 Middle, float X, float Z);

  /// <summary>The stands of the pieces: round, or longer than wide.</summary>
  private static readonly Vector2 _round = new(0.215f, 0.215f), _long = new(0.200f, 0.295f);

  private readonly List<Ring> _rings = [];

  /// <summary>How far from its middle it touches the ground, to the side that it falls to.</summary>
  public float Foot { get; }
  /// <summary>How high its weight is.</summary>
  public float Weight { get; }
  /// <summary>How high it is.</summary>
  public float Height { get; }

  /// <param name="models">Where its model is.</param>
  /// <param name="type">Which unit.</param>
  /// <param name="edition">Whose head it wears, and whose body it has.</param>
  /// <param name="size">How big the model is on the board.</param>
  public Silhouette(ModelLibrary models, TroopType type, Edition edition, float size) {
    var body = models[ModelLibrary.UnitFile(type, edition)];
    var box = BoxOf(body, Transform3D.Identity);
    var (stand, half) = (ModelLibrary.IsLongUnit(type) ? _long : _round, box.Size * 0.5f);
    var foot = ModelLibrary.IsNavalUnit(type) ? new Vector2(half.X * 0.7f, half.Z * 0.7f) : stand;
    void Add(float y, float x, float z, Vector3 middle = default) => _rings.Add(new Ring(new Vector3(middle.X, y, middle.Z) * size, x * size, z * size));

    Add(box.Position.Y, foot.X, foot.Y);
    if (body.Sockets.TryGetValue("head", out var neck)) {
      var head = BoxOf(models["heads/" + edition.File], neck);
      var (middle, wide) = (head.GetCenter(), head.Size * 0.5f);
      Add(neck.Origin.Y * 0.8f, 0.16f, 0.16f);
      Add(middle.Y, wide.X * 0.88f, wide.Z * 0.88f, middle);
      Add(middle.Y + (wide.Y * 0.6f), wide.X * 0.6f, wide.Z * 0.6f, middle);
    }
    else {
      Add(box.Position.Y + (box.Size.Y * 0.5f), half.X * 0.8f, half.Z * 0.8f);
      Add(box.Position.Y + (box.Size.Y * 0.9f), half.X * 0.4f, half.Z * 0.4f);
    }
    Height = models.UnitHeight(type, edition) * size;
    (Foot, Weight) = (foot.X * size, Height * 0.4f);
  }

  private static Aabb BoxOf(PieceModel model, Transform3D at) {
    var box = new Aabb();
    foreach (var part in model.Parts) {
      var each = at * part.Transform * part.Mesh.GetAabb();
      box = box.HasVolume() ? box.Merge(each) : each;
    }
    return box;
  }

  /// <summary>How low it goes when it's turned like this.</summary>
  public float Lowest(Basis turn) {
    var up = turn.Transposed() * Vector3.Up;
    var lowest = float.MaxValue;
    foreach (var (middle, x, z) in _rings) lowest = Mathf.Min(lowest, up.Dot(middle) - new Vector2(x * up.X, z * up.Z).Length());
    return lowest;
  }
}

/// <summary>
/// How a piece goes down, like the king of who gives up: it sways, falls over the edge of its stand, bounces, rolls a little
/// and lies there until somebody picks it up. It always touches the ground, and never goes through it.
/// </summary>
internal sealed class Toppling {
  private const float SWAY = 0.14f, FALL = 0.42f, ROLL = 0.70f, SETTLE = 0.35f;
  /// <summary>Seconds until it hits the ground, until it does again after that, and until it lies still.</summary>
  public const float HIT = SWAY + FALL, BOUNCE = 0.18f, LENGTH = HIT + ROLL + SETTLE;
  /// <summary>How high it goes while somebody takes it away.</summary>
  private const float LIFT = 1.25f;
  private const int SAMPLES = 8;

  private readonly Silhouette _shape;
  private readonly Basis _yaw;
  private readonly Vector3 _way, _axis;
  private readonly float _roll, _slope, _standing;
  /// <summary>How far it leans when it lies, at some moments while it rolls.</summary>
  private readonly float[] _lying = new float[SAMPLES + 1];

  /// <param name="shape">What it looks like.</param>
  /// <param name="yaw">Which way it looks.</param>
  /// <param name="way">Where it falls.</param>
  /// <param name="roll">How far around itself it rolls once it's down.</param>
  /// <param name="drop">How much lower than its foot the ground in front of it is.</param>
  public Toppling(Silhouette shape, float yaw, Vector3 way, float roll, float drop = 0f) {
    (_shape, _yaw, _way, _roll) = (shape, new Basis(Vector3.Up, yaw), way, roll);
    _axis = Vector3.Up.Cross(way).Normalized();
    _slope = Mathf.Asin(Mathf.Clamp(drop / shape.Height, 0f, 0.6f));
    _standing = LowestAt(Basis.Identity);
    for (var i = 0; i <= SAMPLES; i++) _lying[i] = FindRest(roll * i / SAMPLES);
  }

  private Basis Turn(float lean, float roll) => new Basis(_axis, lean) * new Basis(Vector3.Up, roll);
  private float LowestAt(Basis turn) => _shape.Lowest(turn * _yaw);

  /// <summary>On its side its weight goes as low as it can.</summary>
  private float FindRest(float roll) {
    var (best, lowest) = (Mathf.Pi * 0.5f, float.MaxValue);
    for (var degrees = 70f; degrees <= 125f; degrees += 1f) {
      var lean = Mathf.DegToRad(degrees);
      var turn = Turn(lean, roll);
      var height = (turn * new Vector3(0f, _shape.Weight, 0f)).Y - LowestAt(turn);
      if (height < lowest) (best, lowest) = (lean, height);
    }
    return best;
  }

  private float RestAt(float roll) {
    if (Mathf.IsZeroApprox(_roll)) return _lying[0];
    var at = Mathf.Clamp(roll / _roll, 0f, 1f) * SAMPLES;
    var i = Math.Min((int)at, SAMPLES - 1);
    return Mathf.Lerp(_lying[i], _lying[i + 1], at - i);
  }

  /// <summary>Where it is at some moment, seen from the place where it stood. It still looks where it looked.</summary>
  public Transform3D At(float time) {
    if (time < SWAY) return Pose(-0.075f * Mathf.Sin(time / SWAY * Mathf.Pi), 0f);
    // The more it leans, the faster it falls.
    if (time < HIT) return Pose(_lying[0] * Mathf.Sinh(3.2f * (time - SWAY) / FALL) / Mathf.Sinh(3.2f), 0f);
    var down = time - HIT;
    var slowing = 1f - Mathf.Clamp(down / ROLL, 0f, 1f);
    var roll = _roll * (1f - (slowing * slowing));
    // Its arms stop it, and it rocks on them.
    if (down > ROLL) roll += 0.11f * Mathf.Sign(_roll) * Mathf.Exp(-9f * (down - ROLL)) * Mathf.Sin(18f * (down - ROLL)) * Mathf.Max(0f, 1f - ((down - ROLL) / SETTLE));
    var up = down < BOUNCE ? 0.17f * Arc(down / BOUNCE) : down < BOUNCE * 1.6f ? 0.045f * Arc((down - BOUNCE) / (BOUNCE * 0.6f)) : 0f;
    return Pose(RestAt(roll) - up, roll);
  }

  /// <summary>Somebody picks it up by the head: its foot hangs down again while it goes, from 0 to 1.</summary>
  public Transform3D Taken(float share) {
    var pose = Pose(Mathf.Lerp(RestAt(_roll), 0.12f, Mathf.SmoothStep(0f, 0.75f, share)), _roll);
    pose.Origin += new Vector3(0f, LIFT * share * share, 0f);
    return pose.ScaledLocal(Vector3.One * Mathf.Max(0.01f, 1f - Mathf.SmoothStep(0.70f, 1f, share)));
  }

  private static float Arc(float t) => 4f * t * (1f - t);

  private Transform3D Pose(float lean, float roll) {
    var turn = Turn(lean, roll);
    var edge = _way * _shape.Foot * Mathf.Sign(lean);
    // The edge of its stand stays where it is while it falls, and rolls to the side afterwards.
    var place = (edge * (1f - Mathf.Cos(lean))) + (_way.Cross(Vector3.Up) * _shape.Foot * roll) + new Vector3(0f, _standing - LowestAt(turn), 0f);
    // Its head is a little thinner than its stand: it goes around it.
    var pose = new Transform3D(new Basis(Vector3.Up, roll * 0.06f) * turn, place);
    if (_slope <= 0f) return pose;
    var steep = new Basis(_axis, _slope * Mathf.SmoothStep(0.9f, 1.5f, lean));
    return new Transform3D(steep, edge - (steep * edge)) * pose;
  }
}
