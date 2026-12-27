namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Everything that decides how a piece looks; the piece is replaced only when this changes.</summary>
internal readonly record struct PieceLook(
  ulong Raw, TroopType Type, uint Player, Edition Edition, byte TeamId, bool Spent, bool Ready, TroopStatusFlags Status, Vector3 Place, float Yaw, bool Afloat, bool Wades, bool IsTail, float Cover, StandWood Stand);

/// <summary>
/// A piece on the board: <c>Root</c> goes from tile to tile, <c>Pivot</c> turns, <c>Figure</c> hops and tilts on the spot.
/// </summary>
internal sealed record Piece(Node3D Root, Node3D Pivot, Node3D Figure, PieceLook Look) {
  /// <summary>The way that it's still on.</summary>
  public Journey? Journey { get; set; }
  /// <summary>Whether it's between two tiles.</summary>
  public bool IsTraveling => Journey != null;
  /// <summary>The ring in the water around it. It doesn't come along when the piece jumps.</summary>
  public Node3D? Foam { get; init; }
  /// <summary>How much of it is left, unless it has never been hurt.</summary>
  public HealthDial? Dial { get; init; }
  /// <summary>What protects it where it stands. It isn't there before the piece is.</summary>
  public Node3D? Cover { get; init; }
}

/// <summary>A way that a piece is on: if it has to be replaced in the middle of it, the next one goes on from there.</summary>
/// <param name="Stops">Where it comes down, both ends included.</param>
/// <param name="Ways">Where it looks from each stop to the next one.</param>
/// <param name="Yaw">Where it looked before.</param>
/// <param name="Time">How long it takes.</param>
internal sealed record Journey(IReadOnlyList<Vector3> Stops, IReadOnlyList<float> Ways, float Yaw, float Time) {
  /// <summary>How much of the time has passed, and where that has taken it.</summary>
  public (float Time, Vector3 Place) Now { get; set; } = (0f, Stops[0]);
  /// <summary>How many times faster than usual.</summary>
  public float Haste { get; set; } = 1f;
  public Tween? Tween { get; set; }
}
