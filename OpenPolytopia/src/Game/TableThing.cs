namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Something on the table that isn't part of the board. When it's touched it works out its whole movement, one step after the
/// other, and does nothing at all before and after it.
/// </summary>
internal abstract partial class TableThing : Node3D {
  /// <summary>A piece of a movement: how long it takes, where things are from 0 to 1 of it, and how hard they knock at the end.</summary>
  private readonly record struct Step(float Time, Action<float> At, float Knock);

  private const string FLAME_MATERIAL = "res://assets/materials/flame.tres";

  private readonly Queue<Step> _steps = [];
  private float _elapsed;

  /// <summary>What has to be hit to touch it, seen from its own place.</summary>
  public Aabb Body { get; protected set; }
  public bool IsMoving => _steps.Count > 0;

  /// <summary>Somebody has put a finger on it.</summary>
  public abstract void Touch();

  /// <param name="time">Seconds.</param>
  /// <param name="at">Puts everything in its place at a moment of the step, from 0 to 1.</param>
  /// <param name="knock">How loud it is when it ends, from 0 to 1.</param>
  protected void Then(float time, Action<float> at, float knock = 0f) => _steps.Enqueue(new Step(time, at, knock));

  /// <summary>Forgets what was still to come.</summary>
  protected void Stop() {
    _steps.Clear();
    _elapsed = 0f;
  }

  public void Advance(float delta) {
    _elapsed += delta;
    while (_steps.TryPeek(out var step) && _elapsed >= step.Time) {
      _elapsed -= step.Time;
      _steps.Dequeue();
      step.At(1f);
      if (step.Knock > 0f) SoundManager.Instance?.PlayKnock(step.Knock);
    }
    if (_steps.TryPeek(out var now)) now.At(_elapsed / now.Time);
    else _elapsed = 0f;
  }

  /// <summary>Adds a model to it, and makes what can be touched large enough for it.</summary>
  protected Node3D Add(PieceModel model, Color? tint = null, Vector3 place = default, float yaw = 0f, Material? material = null, bool castShadow = true) {
    var node = model.Place(tint ?? Colors.White, material: material, castShadow: castShadow);
    node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), place);
    AddChild(node);
    foreach (var part in model.Parts) {
      var box = node.Transform * part.Transform * part.Mesh.GetAabb();
      Body = Body.HasVolume() ? Body.Merge(box) : box;
    }
    return node;
  }

  /// <summary>Adds something that burns: it makes light, and has no shadow.</summary>
  protected Node3D AddLight(PieceModel model, Vector3 place) {
    var light = model.Place(Colors.White, material: GD.Load<Material>(FLAME_MATERIAL), castShadow: false);
    light.Position = place;
    AddChild(light);
    return light;
  }
}
