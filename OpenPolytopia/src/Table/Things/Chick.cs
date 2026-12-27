namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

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
