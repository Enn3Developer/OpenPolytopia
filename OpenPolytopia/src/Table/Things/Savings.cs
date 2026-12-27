namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Some savings in piles. The last coin on the tallest one is there to be flipped.</summary>
internal sealed partial class Savings : TableThing {
  private const float PILE = 0.250f, THICK = 0.026f, FLIP = 1.1f;

  private readonly Track _track = null!, _piles = null!;
  private readonly Node3D _coin = null!, _rest = null!;

  public Savings() { }

  public Savings(ModelLibrary models) {
    _rest = Add(models["table/coins_left"]);
    _coin = Add(models["table/coin"], place: new Vector3(0.006f, PILE + THICK, -0.004f), yaw: 40f);
    (_track, _piles) = (AddTrack(), AddTrack());
  }

  public override void Touch() {
    if (IsMoving) return;
    var (rest, axis, flips) = (_coin.Transform, Right.Rotated(Vector3.Up, Chance(-0.5f, 0.5f)), Random.Shared.Next(2, 4));
    Knock(0.35f);
    _track.Then(TimeOf(FLIP), t => _coin.Transform = new Transform3D(new Basis(axis, Mathf.Tau * flips * t) * rest.Basis, rest.Origin + new Vector3(0f, FLIP * Arc(t), 0f)), 0.8f);
    Wobble(_track, _coin, rest, 0.19f, 16f, 0.7f, 3f, loud => Knock(loud * 0.25f), Chance(0f, Mathf.Tau));
    // The others feel it when it comes back.
    _piles.Wait(TimeOf(FLIP));
    Hop(_piles, _rest, 0.018f, knock: 0.2f);
  }
}
