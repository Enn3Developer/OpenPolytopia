namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// Two handfuls of painted chips of wood that somebody at the table throws over the board. They fly up, flutter down, lie there
/// for a while and are swept away.
/// </summary>
internal sealed class Confetti {
  private const int HANDFUL = 60, HANDS = 2;
  /// <summary>Seconds between a hand and the other, that the slowest chip is in the air, and that all of them stay on the table.</summary>
  private const float NEXT = 0.28f, LONGEST = 2.7f, STAY = 5f, SWEEP = 0.45f;
  /// <summary>The view that the chips are as big as their models for.</summary>
  private const float USUAL_VIEW = 9f;

  private readonly record struct Chip(PieceModel Model, Color Dye, Vector3 From, Vector3 To, float Start, float Time, float Height, Vector3 Axis, float Spin, float Sway, float Yaw, float Size, float Leaves);

  private readonly Chip[] _chips = new Chip[HANDFUL * HANDS];
  private readonly ModelBatcher _batcher;
  private readonly Aabb _bounds;
  private readonly float _landed, _leaving;
  private float _time;
  private bool _isStill;

  public bool IsOver { get; private set; }

  /// <param name="root">Where they go.</param>
  /// <param name="models">Where the models are.</param>
  /// <param name="paint">What they are painted with.</param>
  /// <param name="light">Which way the light goes.</param>
  /// <param name="view">What can be seen of the table: its middle, and how far it goes to the right and up from there.</param>
  /// <param name="ground">How high the table is somewhere.</param>
  /// <param name="colors">What color they are.</param>
  public Confetti(Node3D root, ModelLibrary models, Material paint, Vector3 light, (Vector3 Middle, Vector3 Right, Vector3 Up) view, Func<Vector3, float> ground, Color[] colors) {
    _batcher = new ModelBatcher(root, paint, IsometricCamera.View, light);
    PieceModel[] shapes = [models["fx/confetti_a"], models["fx/confetti_b"], models["fx/confetti_c"]];
    var tall = view.Up.Length();
    var size = 1.7f * Mathf.Pow(Mathf.Max(1f, tall / USUAL_VIEW), 0.85f);
    for (var i = 0; i < _chips.Length; i++) {
      var hand = i / HANDFUL;
      // From below the screen, a little to one side and then to the other.
      var from = view.Middle - (view.Up * Chance(1.10f, 1.25f)) + (view.Right * ((hand == 0 ? -0.45f : 0.45f) + Chance(-0.10f, 0.10f)));
      var to = view.Middle + (view.Right * ((Chance(-0.95f, 0.95f) + Chance(-0.95f, 0.95f)) * 0.62f)) + (view.Up * Chance(-0.85f, 0.85f));
      to.Y = ground(to) + Chance(0.006f, 0.022f);
      from.Y = tall * 0.12f;
      var (start, time) = ((hand * NEXT) + Chance(0f, 0.16f), Chance(1.5f, LONGEST - 0.16f));
      _chips[i] = new Chip(
        shapes[i % shapes.Length], ModelBatcher.Dye(colors[Random.Shared.Next(colors.Length)], Random.Shared.NextSingle()), from, to, start, time, tall * Chance(0.35f, 0.70f),
        new Vector3(Chance(-1f, 1f), Chance(-0.4f, 0.4f), Chance(-1f, 1f)).Normalized(), Chance(5f, 11f), Chance(0f, Mathf.Tau), Chance(0f, Mathf.Tau), size * Chance(0.85f, 1.15f), 0f);
      _landed = Mathf.Max(_landed, start + time);
    }
    _leaving = _landed + STAY;
    for (var i = 0; i < _chips.Length; i++) _chips[i] = _chips[i] with { Leaves = _leaving + Chance(0f, 0.6f) };
    _bounds = new Aabb(view.Middle, Vector3.Zero).Grow((view.Right.Length() + tall) * 1.6f);
    Lay();
  }

  private static float Chance(float from, float to) => Mathf.Lerp(from, to, Random.Shared.NextSingle());

  public void Advance(float delta) {
    if (IsOver) return;
    _time += delta;
    // While all of them lie there, nothing has to be done.
    var isStill = _time >= _landed && _time < _leaving;
    if (!isStill || !_isStill) Lay();
    _isStill = isStill;
    IsOver = _time > _leaving + 0.6f + SWEEP;
  }

  private void Lay() {
    _batcher.Begin();
    foreach (var chip in _chips) {
      var share = (_time - chip.Start) / chip.Time;
      if (share <= 0f || _time >= chip.Leaves + SWEEP) continue;
      _batcher.Add(chip.Model, PlaceOf(chip, Mathf.Min(share, 1f)), chip.Dye);
    }
    _batcher.Commit(_bounds);
  }

  /// <summary>The air stops them soon after they have left the hand, and from there they come down turning over.</summary>
  private Transform3D PlaceOf(in Chip chip, float share) {
    var (across, left) = (1f - Mathf.Pow(1f - share, 2.4f), 1f - share);
    var place = chip.From.Lerp(chip.To, across);
    place.Y = Mathf.Lerp(chip.From.Y, chip.To.Y, Mathf.SmoothStep(0f, 1f, share)) + (chip.Height * 1.95f * Mathf.Pow(share, 0.45f) * left);
    // They drift from a side to the other, and lie flat in the end.
    var sway = chip.Size * 0.22f * Mathf.Min(1f, left * 5f);
    place += new Vector3(Mathf.Sin(chip.Sway + (share * 13f)), 0f, Mathf.Cos(chip.Sway + (share * 11f))) * sway;
    var flat = new Basis(Vector3.Up, chip.Yaw);
    var spin = chip.Spin * chip.Time * left;
    var turn = new Basis(chip.Axis, spin) * flat;
    var size = chip.Size * Mathf.Clamp(1f - ((_time - chip.Leaves) / SWEEP), 0.01f, 1f);
    return new Transform3D(turn.Scaled(Vector3.One * size), place);
  }
}
