namespace TuneForge.Sounds;

using TuneForge.Instruments;
using TuneForge.Kit;

/// <summary>
/// What nobody has ever recorded for a soundfont: paper, water, breath and china. Each is worked out the way it happens, one
/// crack, one bubble and one ripple at a time, because that is what the ear recognizes them by.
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

  /// <summary>
  /// Water that closes over something: the slap, the large bubble that was dragged under, and the small ones of all the drops
  /// that fall back. A bubble sings a note that depends on its size alone, and rises as it gets to the surface.
  /// </summary>
  /// <param name="seconds">How long until the last drop.</param>
  /// <param name="size">1 for a pebble, more for what is larger.</param>
  /// <param name="drops">How many drops fall back.</param>
  /// <param name="dice">Chance.</param>
  public static float[] Water(double seconds, double size, int drops, Dice dice) {
    var sound = new float[Sound.Samples(seconds)];
    Bubble(sound, 0.030, 0.0058 * size, 0.55, 0.05, dice);
    Bubble(sound, 0.078 + (0.020 * dice.Next()), 0.0041 * size, 0.40, 0.06, dice);
    Bubble(sound, 0.150 + (0.040 * dice.Next()), 0.0031 * size, 0.30, 0.07, dice);
    for (var i = 0; i < drops; i++) {
      // Most of them fall right away.
      var at = 0.012 - (Math.Log(1 - (dice.Next() * 0.985)) * seconds * 0.19);
      var radius = 0.0005 + (0.0019 * Math.Pow(dice.Next(), 1.7));
      Bubble(sound, at, radius, 1.5 * Math.Pow(dice.Next(), 1.3), 0.03 + (0.09 * dice.Next()), dice);
    }
    // The last ones are late, and alone.
    for (var i = 0; i < 4; i++) Bubble(sound, seconds * (0.50 + (0.12 * i) + (0.07 * dice.Next())), 0.0008 + (0.0010 * dice.Next()), 0.9 - (0.15 * i), 0.08, dice);
    return sound;
  }

  /// <param name="sound">Where it goes.</param>
  /// <param name="at">When it closes.</param>
  /// <param name="radius">Its size, in meters.</param>
  /// <param name="level">How strong it is, 1 being a large bubble just under the surface.</param>
  /// <param name="rise">How fast its note climbs.</param>
  /// <param name="dice">Chance.</param>
  private static void Bubble(float[] sound, double at, double radius, double level, double rise, Dice dice) {
    var hertz = 3 / radius;
    var fade = (0.13 / radius) + (0.0072 * Math.Pow(radius, -1.5));
    var gain = level * Math.Pow(radius / 0.004, 1.1);
    var (start, phase) = (Sound.Samples(at), dice.Next() * 0.6);
    for (var i = 0; i < Sound.Samples(7 / fade) && start + i < sound.Length; i++) {
      var t = (double)i / Sound.RATE;
      sound[start + i] += (float)(gain * Math.Exp(-fade * t) * Math.Min(1, t / 0.0012) * Math.Sin(phase));
      phase += 2 * Math.PI * hertz * (1 + (rise * fade * t)) / Sound.RATE;
    }
  }

  // The notes of a cup, each with how loud it is and how long it lasts. They come in pairs, because the handle is in the way
  // of one of the two.
  private static readonly (double Ratio, double Level, double Seconds)[] _cup = [
    (1, 0.72, 0.42), (1.038, 0.50, 0.36), (1.52, 0.26, 0.26), (1.63, 0.62, 0.30), (2.21, 0.58, 0.24), (2.34, 0.42, 0.21), (2.97, 0.48, 0.17),
    (3.42, 0.36, 0.14), (3.90, 0.30, 0.11), (4.61, 0.24, 0.08), (5.48, 0.18, 0.06), (6.3, 0.12, 0.05),
  ];

  /// <summary>Glazed china that is touched by something hard.</summary>
  /// <param name="hertz">The lowest of its notes.</param>
  /// <param name="dry">How soon it stops ringing: 1 for an empty cup, more when a hand or a drink is in the way.</param>
  /// <param name="dice">Chance.</param>
  public static float[] China(double hertz, double dry, Dice dice) =>
    Solid.Mix(
      Solid.Ring(_cup.Select(n => new Mode(hertz * n.Ratio * (1 + dice.Bell(0.004)), n.Level * Math.Exp(dice.Bell(0.35)), n.Seconds / dry)), Sound.Push(0.00016)),
      Solid.Brush(4300, 0.6, 0.0003, 0.007, 1.3, dice),
      Solid.Brush(1500, 0.6, 0.0004, 0.012, 0.7, dice));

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
