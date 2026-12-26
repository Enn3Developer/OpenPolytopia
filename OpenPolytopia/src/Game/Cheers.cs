namespace OpenPolytopia;

using System.Collections.Generic;
using Common;
using Godot;

/// <summary>The ways in which pieces celebrate, step by step.</summary>
internal static class Cheers {
  /// <summary>A step of a dance: how high it goes, how many turns it takes around itself and over its head, and how far it leans and bends.</summary>
  /// <param name="Leap">How high.</param>
  /// <param name="Seconds">How long it takes; 0 for as long as something that high needs to come down again.</param>
  /// <param name="Spin">Turns around itself.</param>
  /// <param name="Flip">Turns over its own head.</param>
  /// <param name="Lean">How far to the side, in radians.</param>
  /// <param name="Bend">How far forward, in radians.</param>
  /// <param name="Knock">How loud it is when it lands.</param>
  private readonly record struct Step(float Leap, float Seconds = 0f, float Spin = 0f, float Flip = 0f, float Lean = 0f, float Bend = 0f, float Knock = 0f) {
    public float Length => Seconds > 0f ? Seconds : 0.738f * Mathf.Sqrt(Leap);
  }

  private static readonly Dictionary<Cheer, Step[]> _dances = new() {
    [Cheer.Hop] = [new(0.42f, Lean: 0.13f, Knock: 0.30f), new(0.30f, Lean: -0.13f, Knock: 0.18f), new(0.15f, Lean: 0.13f, Knock: 0.11f)],
    [Cheer.Twirl] = [new(0.46f, Spin: 1f, Knock: 0.30f), new(0.34f, Spin: 1f, Knock: 0.18f), new(0.10f, Knock: 0.08f)],
    [Cheer.Wave] = [
      new(0.03f, 0.27f, Lean: 0.30f, Knock: 0.12f), new(0.03f, 0.27f, Lean: -0.30f, Knock: 0.12f), new(0.03f, 0.27f, Lean: 0.30f, Knock: 0.12f), new(0.03f, 0.27f, Lean: -0.30f, Knock: 0.12f),
      new(0.03f, 0.27f, Lean: 0.24f, Knock: 0.08f), new(0.03f, 0.27f, Lean: -0.18f, Knock: 0.06f),
    ],
    [Cheer.Bow] = [new(0f, 0.95f, Bend: 0.62f), new(0f, 0.12f), new(0f, 0.62f, Bend: 0.36f), new(0.16f, Knock: 0.14f)],
    [Cheer.Somersault] = [new(0.08f, Knock: 0.10f), new(0.72f, Flip: -1f, Knock: 0.42f), new(0.12f, Knock: 0.12f)],
    [Cheer.Drum] = [
      .. Drumroll(), new(0.50f, Lean: 0.10f, Knock: 0.40f), new(0.12f, Knock: 0.10f),
    ],
  };

  private static IEnumerable<Step> Drumroll() {
    for (var i = 0; i < 9; i++) yield return new Step(0.022f + (i * 0.003f), 0.082f, Lean: i % 2 == 0 ? 0.05f : -0.05f, Knock: 0.07f + (i * 0.012f));
  }

  public static string NameOf(Cheer cheer) => cheer switch {
    Cheer.Twirl => "Twirl",
    Cheer.Wave => "Sway along",
    Cheer.Bow => "Take a bow",
    Cheer.Somersault => "Somersault",
    Cheer.Drum => "Drumroll",
    _ => "Jump for joy",
  };

  private static Step[] StepsOf(Cheer cheer) => _dances.TryGetValue(cheer, out var steps) ? steps : _dances[Cheer.Hop];

  /// <summary>How long a dance takes.</summary>
  public static float LengthOf(Cheer cheer) {
    var length = 0f;
    foreach (var step in StepsOf(cheer)) length += step.Length;
    return length;
  }

  /// <summary>Where a piece is at a moment of its dance, how many times it has landed, and how loud the last time was; null when it's over.</summary>
  /// <param name="cheer">Which dance.</param>
  /// <param name="time">Seconds since it began.</param>
  /// <param name="height">How much higher than the others it jumps: whatever floats hardly does.</param>
  /// <param name="middle">How far above its foot its middle is.</param>
  public static (Transform3D Pose, int Landings, float Knock)? At(Cheer cheer, float time, float height = 1f, float middle = 0.3f) {
    var (landings, knock) = (0, 0f);
    foreach (var step in StepsOf(cheer)) {
      var length = step.Length;
      if (time >= length) {
        time -= length;
        landings++;
        knock = step.Knock;
        continue;
      }
      var t = time / length;
      var eased = Mathf.SmoothStep(0f, 1f, t);
      // It bends quickly, stays down for a moment, and comes up again.
      var bend = step.Bend * Mathf.SmoothStep(0f, 0.32f, t) * (1f - Mathf.SmoothStep(0.62f, 1f, t));
      var flip = new Basis(Vector3.Right, Mathf.Tau * step.Flip * eased);
      var center = new Vector3(0f, middle, 0f);
      var turn = new Basis(Vector3.Up, Mathf.Tau * step.Spin * eased) * new Basis(Vector3.Right, bend) * new Basis(Vector3.Back, Mathf.Sin(t * Mathf.Pi) * step.Lean) * flip;
      return (new Transform3D(turn, new Vector3(0f, 4f * t * (1f - t) * step.Leap * height, 0f) + (step.Flip != 0f ? center - (flip * center) : Vector3.Zero)), landings, knock);
    }
    return null;
  }

  /// <summary>How often a piece lands all in all.</summary>
  public static int LandingsOf(Cheer cheer) => StepsOf(cheer).Length;
}
