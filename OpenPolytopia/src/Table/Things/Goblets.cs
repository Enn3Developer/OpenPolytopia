namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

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
      if (way > 0f) track.Then(() => SoundManager.Instance?.PlayGlass(0.9f));
      track.Then(0.30f, t => Lean(Mathf.Lerp(-2.6f, 0f, t) + (5f * Arc(t)), 0.05f * (1f - t)), 0.22f);
      track.Then(() => glass.Transform = rest);
    }
  }
}
