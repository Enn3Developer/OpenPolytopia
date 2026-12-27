namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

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
