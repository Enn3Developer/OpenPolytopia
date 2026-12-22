namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>
/// The thumb piano: steel tines on a wooden box. A tine sings almost a pure note, with a couple of glassy overtones far
/// above it that are gone in an instant; the box answers every pluck with a knock, and the other tines hum along.
/// </summary>
/// <param name="warmth">From 0, bright, to 1, plucked with the pad of the thumb.</param>
/// <param name="tines">The notes the instrument has, which are those that hum along.</param>
public sealed class Kalimba(double warmth = 0.5, IReadOnlyList<int>? tines = null) : Struck {
  private static readonly Body _box = new(31, [
    (172, 9, 1.0), (268, 12, 0.8), (354, 14, 0.9), (497, 15, 0.7), (640, 16, 0.6),
  ], from: 720, gap: 95, turn: 1500, slope: 0.9, sharpness: 15);
  private const double BARE = 0.8;

  protected override float[] Strike(Note note, Dice dice) {
    var hertz = Sound.Hertz(note.Pitch + dice.Bell(0.018));
    var ring = Math.Clamp(2.4 * Math.Pow(440 / hertz, 0.55), 0.9, 4) * (1 + dice.Spread(0.12));
    // Harder plucks shine more; the highest tines are too short to do it.
    var shine = (0.30 + (0.70 * note.Force)) * (1.35 - (0.9 * warmth)) * Math.Min(1, Math.Sqrt(620 / hertz)) * Math.Exp(dice.Bell(0.25));
    // Every tine is cut and bent by hand: its overtones are its own.
    var tine = new Dice((uint)note.Pitch * 97);
    var (first, second) = (5.43 + tine.Spread(0.35), 14.9 + tine.Spread(1.2));
    Mode[] steel = [
      new(hertz, 1, ring),
      // The tine also moves sideways, at almost the same speed: that is the slow shimmer of a long note.
      new(hertz + 0.7 + tine.Spread(0.35), 0.34, ring * 1.3),
      new(hertz * 2.003, 0.10 + (0.15 * note.Force), ring * 0.42),
      new(hertz * 3.01, 0.04 * (1 + (1.5 * note.Force)), ring * 0.22),
      new(hertz * first, 0.26 * shine, 0.24 * Math.Pow(440 / hertz, 0.35)),
      new(hertz * (first * 1.07), 0.10 * shine, 0.11),
      new(hertz * second, 0.10 * shine, 0.055),
    ];
    var sound = Solid.Mix(
      Solid.Ring(steel, Sound.Push(0.00018 + (0.00026 * warmth) + (0.00014 * (1 - note.Force)))),
      // The thumb slides off the end of the tine, and the tine slaps the bridge.
      Solid.Brush(3100, 0.5, 0.002, 0.012, 0.16 * (1.2 - warmth) * Math.Exp(dice.Bell(0.3)), dice),
      Solid.Brush(260, 0.6, 0.0015, 0.042, 0.95 * Math.Exp(dice.Bell(0.2)), dice),
      Solid.Brush(640, 0.5, 0.0012, 0.018, 0.40 * Math.Exp(dice.Bell(0.3)), dice));
    return Sound.Scale(sound, Math.Pow(note.Force, 1.25) * Math.Pow(_box.Favor(hertz, 1, BARE), -0.75));
  }

  protected override void Resonate(float[] buffer, bool loops) {
    var bare = (float[])buffer.Clone();
    _box.Resonate(buffer, loops, BARE);
    if (tines is null) return;
    var others = tines.Select(pitch => Filter.Band(Sound.Hertz(pitch) * 1.0006, 420)).ToArray();
    Sound.Pass(bare, loops, x => others.Sum(tine => tine.Next(x)));
    Sound.Add(buffer, bare, 0, 0.16, loops: false);
  }
}
