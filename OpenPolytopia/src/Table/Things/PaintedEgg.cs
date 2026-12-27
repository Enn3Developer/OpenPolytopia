namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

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
