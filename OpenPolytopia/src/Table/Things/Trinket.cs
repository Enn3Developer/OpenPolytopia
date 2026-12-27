namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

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
