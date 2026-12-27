namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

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
