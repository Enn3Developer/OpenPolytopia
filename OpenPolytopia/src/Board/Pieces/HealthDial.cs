namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>
/// How well a piece is: a band of ivory around the front of its stand, like the dials of miniatures. It never covers anything, however many of
/// them there are. Numbers stay away from the board: they are on the card of a unit, in the note next to the pointer, and in the forecast of a fight.
/// </summary>
internal sealed class HealthDial(Node3D node, List<GeometryInstance3D> bands, float health) {
  private static readonly StringName _health = "health", _before = "before";

  public Node3D Node => node;
  /// <summary>What it says now, from 0 to 1. While it changes it's somewhere in between.</summary>
  public float Health { get; private set; } = health;
  /// <summary>What it is going to say.</summary>
  public float Goal { get; set; } = health;
  public Tween? Change { get; set; }
  /// <summary>Whether the blow has still to land.</summary>
  public bool Waits { get; set; }

  public void Show(float health, float before) {
    Health = health;
    foreach (var band in bands) {
      band.SetInstanceShaderParameter(_health, health);
      band.SetInstanceShaderParameter(_before, before);
    }
  }
}
