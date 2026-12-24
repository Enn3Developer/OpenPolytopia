namespace TuneForge.Sounds;

using TuneForge.Instruments;
using TuneForge.Kit;

/// <summary>
/// What is only a color in a sound that is made of something else: the air a piece moves, a stone that is dragged, a nail that rings.
/// Nobody would believe them on their own. What has to be recognized is a real recording, see <see cref="Recordings"/>.
/// </summary>
public static class Foley {
  /// <summary>
  /// Paper that bends. It gives way in hundreds of places, one after the other, and every time it's a tiny crack that the
  /// sheet around it colors in its own way: many small ones, a few large.
  /// </summary>
  /// <param name="seconds">How long it is moved.</param>
  /// <param name="cracks">How many cracks in a second, when it's moved with all the force.</param>
  /// <param name="hertz">The middle of its color: thin paper is higher than cardboard.</param>
  /// <param name="crisp">How different its cracks are: near 0 it only whispers, at 1 it is crumpled.</param>
  /// <param name="dice">Chance.</param>
  /// <param name="force">How hard it is moved at a certain time, from 0 to 1.</param>
  public static float[] Paper(double seconds, double cracks, double hertz, double crisp, Dice dice, Func<double, double> force) {
    var sound = new float[Sound.Samples(seconds)];
    for (var i = 0; i < sound.Length; i++) {
      var now = force((double)i / Sound.RATE);
      if (dice.Next() * Sound.RATE >= cracks * now) continue;
      var size = Math.Min(9, Math.Pow(1 - (dice.Next() * 0.999), -0.62 * crisp)) * (0.3 + (0.7 * now)) * (dice.Next() < 0.5 ? -1 : 1);
      // Larger cracks move more paper, which is lower and rings for longer.
      var color = hertz * Math.Exp(dice.Bell(0.45)) * Math.Pow(Math.Abs(size), -0.12);
      Crack(sound, i, size, color, 0.0003 + (0.0011 * dice.Next()), dice);
    }
    return sound;
  }

  private static void Crack(float[] sound, int at, double size, double hertz, double fade, Dice dice) {
    (double W, double Phase, double Level)[] colors = [.. Enumerable.Range(0, 3).Select(k =>
      (2 * Math.PI * Math.Min(16_000, hertz * (1 + (k * (0.55 + (0.5 * dice.Next()))))) / Sound.RATE, dice.Next() * 6.28, 1 / (1.0 + k)))];
    var length = Math.Min(sound.Length - at, Sound.Samples(fade * 6));
    for (var i = 0; i < length; i++) {
      var level = size * Math.Exp(-i / (fade * Sound.RATE)) * Math.Min(1, (i + 1) / 4.0);
      foreach (var color in colors) sound[at + i] += (float)(level * color.Level * Math.Sin((color.W * i) + color.Phase));
    }
  }

  /// <summary>Air that goes through a gap: lips, or the space under a sheet that comes down.</summary>
  /// <param name="seconds">How long it blows.</param>
  /// <param name="narrow">How narrow the gap is: the more, the closer it gets to a whistle.</param>
  /// <param name="dice">Chance.</param>
  /// <param name="force">How much air at a certain time, from 0 to 1.</param>
  /// <param name="hertz">The color of the gap at a certain time.</param>
  /// <param name="flutter">How much it trembles.</param>
  public static float[] Air(double seconds, double narrow, Dice dice, Func<double, double> force, Func<double, double> hertz, double flutter = 0) {
    var sound = new float[Sound.Samples(seconds)];
    var (low, band) = (0.0, 0.0);
    var (slow, quick) = (new Smoother(9), new Smoother(38));
    for (var i = 0; i < sound.Length; i++) {
      var t = (double)i / Sound.RATE;
      var g = Math.Tan(Math.PI * Math.Clamp(hertz(t), 40, 18_000) / Sound.RATE);
      var k = 1 / narrow;
      var middle = (band + (g * (dice.Spread(1) - low))) / (1 + (g * (g + k)));
      var bottom = low + (g * middle);
      (band, low) = ((2 * middle) - band, (2 * bottom) - low);
      var tremble = 1 + (flutter * ((slow.Next(dice.Spread(1)) * 26) + (quick.Next(dice.Spread(1)) * 14)));
      sound[i] = (float)(middle * k * force(t) * Math.Max(0, tremble));
    }
    return sound;
  }

  // A bell the size of an egg, made of steel.
  private static readonly (double Ratio, double Level, double Seconds)[] _bell = [
    (1, 0.8, 1.1), (1.006, 0.5, 0.9), (2.27, 0.75, 0.7), (2.29, 0.4, 0.6), (3.96, 0.5, 0.42), (5.83, 0.3, 0.26), (7.9, 0.16, 0.15),
  ];

  /// <summary>A small bell of steel, hit by a hammer that comes back at once.</summary>
  /// <param name="hertz">The lowest of its notes.</param>
  /// <param name="dice">Chance.</param>
  public static float[] Bell(double hertz, Dice dice) =>
    Solid.Mix(
      Solid.Ring(_bell.Select(n => new Mode(hertz * n.Ratio, n.Level * Math.Exp(dice.Bell(0.18)), n.Seconds)), Sound.Push(0.00022)),
      Solid.Brush(3600, 0.5, 0.0003, 0.008, 0.9, dice));
}
