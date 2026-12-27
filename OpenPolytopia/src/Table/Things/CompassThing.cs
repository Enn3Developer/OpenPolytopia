namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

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
