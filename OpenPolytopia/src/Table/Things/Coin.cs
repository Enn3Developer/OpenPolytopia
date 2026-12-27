// cspell:ignore Slerp
namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>A wooden coin: a star for heads, a crown for tails.</summary>
internal sealed partial class Coin : TableThing {
  private const float RADIUS = 0.19f, THICK = 0.033f;

  private readonly Track _track = null!;
  private readonly Node3D _coin = null!;

  public bool IsHeads { get; private set; } = true;

  public Coin() { }

  public Coin(ModelLibrary models) {
    (_coin, _track) = (Add(models["table/coin"]), AddTrack());
    _coin.Transform = Lying(heads: true);
    Body = _coin.Transform * Body;
  }

  private static Transform3D Lying(bool heads) => new(new Basis(Vector3.Right, heads ? 0f : Mathf.Pi), new Vector3(0f, THICK, 0f));

  /// <summary>It's flicked up on its edge, spins there until it's tired, and goes down round and round.</summary>
  public override void Touch() {
    if (IsMoving) return;
    var heads = Random.Shared.Next(2) == 0;
    var (start, face, first) = (_coin.Transform, new Basis(Vector3.Right, heads ? 0f : Mathf.Pi), Chance(0f, Mathf.Tau));
    const float up = 0.55f, spin = 1.25f, turns = 5.5f, last = 2.6f;
    IsHeads = heads;
    Knock(0.3f);

    // On its edge, turned by some angle.
    Transform3D Standing(float angle, float height) => new(new Basis(Vector3.Up, angle) * new Basis(Vector3.Right, Mathf.Pi * 0.5f) * face, new Vector3(0f, RADIUS + height, 0f));
    var begin = start.Basis.GetRotationQuaternion();
    var landing = first - (Mathf.Tau * 1.5f);
    _track.Then(TimeOf(up), t => {
      var goal = Standing(landing + (Mathf.Tau * 1.5f * t), 0f);
      _coin.Transform = new Transform3D(new Basis(begin.Slerp(goal.Basis.GetRotationQuaternion(), Mathf.SmoothStep(0f, 0.7f, t))), start.Origin.Lerp(goal.Origin, t) + new Vector3(0f, up * Arc(t), 0f));
    }, 0.7f);
    _track.Then(TimeOf(0.07f), t => _coin.Transform = Standing(first + (turns * Mathf.Tau * TimeOf(0.07f) * t), 0.07f * Arc(t)), 0.3f);
    // It loses speed until it's as fast as it will be when it starts to fall.
    var from = first + (turns * Mathf.Tau * TimeOf(0.07f));
    float Way(float t) => from + (Mathf.Tau * spin * ((turns * t) - ((turns - last) * t * t * 0.5f)));
    _track.Then(spin, t => _coin.Transform = Standing(Way(t), 0f));
    Wobble(_track, _coin, new Transform3D(face, new Vector3(0f, THICK, 0f)), RADIUS, 89f, 1.5f, last, loud => Knock(loud * 0.32f), Way(1f), isSpinning: true);
    _track.Then(() => Knock(0.22f));
  }
}
