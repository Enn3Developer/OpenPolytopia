namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Godot;

/// <summary>
/// How somebody gets from one tile to the next. The wooden ones hop, as if somebody had picked them up; whoever has come out of the box of a special
/// edition walks by themselves, and everybody has another way of doing that.
/// </summary>
internal sealed record Gait {
  /// <summary>Everybody who only gets moved.</summary>
  public static Gait Hop { get; } = new();

  /// <summary>How many times it puts a foot down from one tile to the next.</summary>
  public int Steps { get; init; } = 1;
  /// <summary>How much longer than a hop it takes.</summary>
  public float Slowness { get; init; } = 1f;
  /// <summary>How high every step is, compared with a hop.</summary>
  public float Height { get; init; } = 1f;
  /// <summary>Forwards and back again with every step, in radians like everything that follows.</summary>
  public float Nod { get; init; } = 0.10f;
  /// <summary>Forwards, for as long as it's on its way.</summary>
  public float Lean { get; init; }
  /// <summary>To the side, over the foot that stands on the ground.</summary>
  public float Sway { get; init; }
  /// <summary>Around itself, one shoulder first and then the other one.</summary>
  public float Twist { get; init; }
  /// <summary>How much longer it gets in the air, and how much shorter on the ground.</summary>
  public float Spring { get; init; }
  /// <summary>The part of every step in which nothing happens.</summary>
  public float Pause { get; init; }
  /// <summary>Whoever floats puts no foot down at all.</summary>
  public bool Floats { get; init; }
  /// <summary>The ground notices every step.</summary>
  public bool IsHeavy { get; init; }

  private const float AFLOAT = 0.58f, SWELL = 0.14f;
  /// <summary>From the middle of a stand to its edge: whoever sways stands on that, and not in the ground.</summary>
  private const float EDGE = 0.75f;
  /// <summary>A long way doesn't become longer than it has to be.</summary>
  private const float PATIENCE = 4f;

  private static readonly Gait _trot = new() { Steps = 2, Slowness = 1.35f, Height = 0.40f, Nod = 0.09f };
  private static readonly Gait _cart = new() { Steps = 3, Slowness = 1.35f, Height = 0.05f, Nod = 0.022f, Sway = 0.014f };

  private static readonly Dictionary<TribeType, Gait> _gaits = new() {
    // Geese: from one foot to the other, chin up.
    [TribeType.Imperius] = new() { Steps = 2, Slowness = 1.60f, Height = 0.20f, Nod = 0.03f, Sway = 0.23f, Twist = 0.14f },
    // Trolls: one step. That was one step.
    [TribeType.Bardur] = new() { Slowness = 1.60f, Height = 0.60f, Nod = 0.07f, Sway = 0.17f, IsHeavy = true },
    // Genies: one never sees them put a foot down, because there isn't any.
    [TribeType.Oumaji] = new() { Slowness = 1.55f, Lean = 0.26f, Nod = 0f, Sway = 0.06f, Floats = true },
    // Stones: first one edge, then the other. That's how it was done, whatever one reads about ropes.
    [TribeType.Kickoo] = new() { Steps = 2, Slowness = 1.75f, Height = 0f, Nod = 0f, Sway = 0.13f, Twist = 0.42f, IsHeavy = true },
    // Nobody: it comes closer, and one hears nothing.
    [TribeType.Vengir] = new() { Slowness = 1.65f, Lean = 0.05f, Nod = 0f, Sway = 0.05f, Floats = true },
    // Stars: they hardly weigh anything.
    [TribeType.Elyrion] = new() { Slowness = 1.70f, Height = 1.55f, Nod = 0.05f },
    // Lions: to a drum that only they can hear.
    [TribeType.XinXi] = new() { Steps = 2, Slowness = 1.55f, Height = 0.52f, Nod = 0.08f, Sway = 0.08f, Twist = 0.26f },
    [TribeType.Zebasi] = _trot,
    // Masks: on tiptoe, and now and then one has to listen.
    [TribeType.Hoodrick] = new() { Steps = 3, Slowness = 1.85f, Height = 0.18f, Nod = 0f, Lean = 0.09f, Sway = 0.05f, Pause = 0.40f },
    // Clockwork: tick, tick, tick, tick.
    [TribeType.Luxidoor] = new() { Steps = 4, Slowness = 1.80f, Height = 0.05f, Nod = 0f, Twist = 0.07f, Pause = 0.55f },
    // Sloths: a step, and a nap.
    [TribeType.AiMo] = new() { Slowness = 2.10f, Height = 0.34f, Nod = 0.05f, Sway = 0.17f, Pause = 0.35f },
    // Dinosaurs: the cup on the table trembles.
    [TribeType.Quetzali] = new() { Slowness = 1.40f, Height = 0.62f, Nod = 0.16f, IsHeavy = true },
    // Hamsters: lots of very small feet.
    [TribeType.Yadakk] = new() { Steps = 3, Slowness = 1.60f, Height = 0.17f, Nod = 0.03f, Sway = 0.10f, Twist = 0.13f },
    // The ice age has time.
    [TribeType.Polaris] = new() { Steps = 2, Slowness = 1.75f, Height = 0.28f, Nod = 0.06f, Sway = 0.12f, IsHeavy = true },
    // Whoever has only ever swum does it on land too.
    [TribeType.Aquarion] = new() { Slowness = 1.55f, Height = 0f, Nod = 0f, Sway = 0.07f, Twist = 0.42f },
    // Mushrooms are springy.
    [TribeType.Cymanti] = new() { Slowness = 1.30f, Height = 0.90f, Nod = 0.04f, Spring = 0.15f },
  };

  /// <summary>How a piece walks. Somebody else's people keep hopping, even under the head of a special edition.</summary>
  public static Gait Of(TroopType type, Edition edition) {
    if (!edition.IsSpecial || ModelLibrary.UnitFile(type, edition) == ModelLibrary.UnitFile(type)) return Hop;
    var gait = OfTribe(edition.Tribe);
    return type switch {
      // One of these machines has legs.
      TroopType.Catapult when edition.Tribe != TribeType.Quetzali => _cart,
      TroopType.BattleSled or TroopType.IceFortress => _cart,
      // Their mounts have never heard of any legend.
      TroopType.Rider or TroopType.Knight when edition.Tribe is TribeType.Imperius or TribeType.Bardur or TribeType.Kickoo or TribeType.Hoodrick or TribeType.Luxidoor => _trot,
      TroopType.Knight when edition.Tribe == TribeType.Oumaji => _trot,
      TroopType.Giant => gait with { Slowness = gait.Slowness * 1.12f, IsHeavy = !gait.Floats },
      _ => gait,
    };
  }

  public static Gait OfExplorer(Edition edition) => edition.IsSpecial ? OfTribe(edition.Tribe) : Hop;

  private static Gait OfTribe(TribeType tribe) => _gaits.GetValueOrDefault(tribe, Hop);

  /// <summary>How much longer than hopping a way of so many hops takes.</summary>
  public float Over(float hops) => 1f + ((Slowness - 1f) * Mathf.Min(1f, PATIENCE / Mathf.Max(1f, hops)));

  /// <summary>How somebody is at a moment of their way.</summary>
  /// <param name="Along">The part of the way to the next tile that's behind them.</param>
  /// <param name="Height">Over the ground, in hops.</param>
  /// <param name="Turn">How they lean and turn.</param>
  /// <param name="Shape">Longer or shorter than usual.</param>
  public readonly record struct Pose(float Along, float Height, Vector3 Turn, Vector3 Shape);

  /// <summary>Which foot is on its way, counted from the beginning.</summary>
  public int Foot(float way, int tiles) => Math.Min((int)(way * Steps), (tiles * Steps) - 1);

  /// <summary>Everybody begins and ends standing straight; what happens in between is their own business.</summary>
  /// <param name="way">How many tiles are behind them, with the part of the one on which they are.</param>
  /// <param name="tiles">How many it will be in the end.</param>
  public Pose At(float way, int tiles) {
    var foot = Foot(way, tiles);
    var step = (way * Steps) - foot;
    var moved = Pause > 0f ? Mathf.SmoothStep(Pause * 0.5f, 1f - (Pause * 0.5f), step) : step;
    var side = foot % 2 == 0 ? 1f : -1f;
    var going = Mathf.SmoothStep(0f, 1f, 2f * Mathf.Min(way, tiles - way) * Mathf.Min(Steps, 2));
    var turn = new Vector3(
      (Mathf.Sin(moved * Mathf.Tau) * Nod) + (Lean * going),
      Mathf.Cos(moved * Mathf.Pi) * side * Twist * going,
      Mathf.Sin(moved * Mathf.Pi) * side * Sway);
    var height = Floats ? (AFLOAT + (Mathf.Sin(way * Mathf.Pi) * SWELL)) * going : (4f * moved * (1f - moved) * Height) + (Mathf.Abs(turn.Z) * EDGE);
    var stretch = 1f - (Mathf.Cos(moved * Mathf.Tau) * Spring * going);
    var thin = 1f / Mathf.Sqrt(stretch);
    return new Pose(((foot % Steps) + moved) / Steps, height, turn, new Vector3(thin, stretch, thin));
  }
}
