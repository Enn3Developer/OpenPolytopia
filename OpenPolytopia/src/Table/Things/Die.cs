namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>One of the dice, see <see cref="DieThrow"/>. Who takes one takes both.</summary>
internal sealed partial class Die : TableThing {
  /// <summary>There is more room here than on a sign.</summary>
  private const float STRENGTH = 1.35f;

  private readonly DieThrow _throw = null!;
  private readonly Track _hand = null!;
  private Transform3D _yaw = Transform3D.Identity;

  /// <summary>The other one.</summary>
  public Die? Twin { get; set; }
  public int Pips => _throw.Pips;

  public Die() { }

  public Die(ModelLibrary models) {
    var die = Add(models["table/die"]);
    die.Position = new Vector3(0f, -DieThrow.HALF, 0f);
    Body = new Aabb(new Vector3(-DieThrow.HALF, 0f, -DieThrow.HALF), Vector3.One * DieThrow.HALF * 2f);
    (_throw, _hand) = (new DieThrow(IsometricCamera.View, STRENGTH), AddTrack());
  }

  public override bool IsMoving => base.IsMoving || _throw.IsRolling;

  public override void _Ready() {
    // The way of a throw is the same however the die was put down.
    _yaw = new Transform3D(Basis.Inverse(), Vector3.Zero);
    Whole.Transform = _yaw * _throw.Body;
    base._Ready();
  }

  public override void Touch() {
    if (IsMoving && _throw.IsInTheAir) return;
    _throw.Throw();
    Twin?.Follow();
  }

  /// <summary>The second one leaves the hand a moment later.</summary>
  private void Follow() {
    if (_throw.IsInTheAir) return;
    _hand.Stop();
    _hand.Wait(0.07f).Then(_throw.Throw);
    Wake();
  }

  public override void Advance(float delta) {
    if (_throw.IsRolling) {
      _throw.Advance(delta);
      Whole.Transform = _yaw * _throw.Body;
    }
    base.Advance(delta);
  }
}
