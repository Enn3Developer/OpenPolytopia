namespace TuneForge.Sounds;

using TuneForge.Kit;

/// <summary>
/// The cat that sleeps next to the board. It wouldn't hold still in front of a microphone, so its purr is worked out from the inside: two
/// folds in a throat that open and close, and everything warm that is around them.
/// </summary>
public static class Cat {
  // What a purr goes through before it's outside: a chest, a throat, a nose, and a lot of fur.
  private static readonly (double Hertz, double Q, double Level)[] _chest = [
    (96, 1.5, 1), (172, 2.2, 0.9), (290, 2.8, 0.62), (465, 3.2, 0.40), (760, 3.4, 0.22), (1250, 2.8, 0.12), (2300, 1.8, 0.055),
  ];

  /// <summary>
  /// One breath of a purr, in or out. The throat lets the air through in portions, some twenty-five in a second and no two of
  /// them alike: that is the difference between a cat and an engine.
  /// </summary>
  /// <param name="seconds">How long the breath is.</param>
  /// <param name="from">Portions in a second at the beginning.</param>
  /// <param name="to">Portions in a second at the end, when there is little air left.</param>
  /// <param name="color">1 for a cat that breathes out; more is a bit higher and brighter, as when it breathes in.</param>
  /// <param name="breath">How much of the air itself is heard.</param>
  /// <param name="top">When it breathes hardest: 0 is the beginning, 1 the end.</param>
  /// <param name="dice">Chance.</param>
  public static float[] Purr(double seconds, double from, double to, double color, double breath, double top, Dice dice) {
    // How hard a sleeping cat breathes, from the beginning of a breath to its end.
    double Lungs(double now) => now is <= 0 or >= 1 ? 0 : now < top ? 0.35 + (0.65 * Math.Sin(Math.PI * 0.5 * now / top)) : Math.Pow(Math.Cos(Math.PI * 0.5 * (now - top) / (1 - top)), 0.75);

    var (folds, air) = (new float[Sound.Samples(seconds + 0.12)], new float[Sound.Samples(seconds + 0.12)]);
    var mood = 0.0;
    for (var t = 0.004; t < seconds;) {
      var now = t / seconds;
      // It drifts a little, as whoever is asleep does.
      mood = (mood * 0.6) + dice.Bell(0.06);
      var force = Lungs(now) * Math.Max(0.35, 1 + mood + dice.Bell(0.20));
      // The folds come apart slowly and fall shut, and the air rushes through in between.
      var (opens, at, fade) = (Sound.Samples(0.0062 * (1 + dice.Spread(0.13))), Sound.Samples(t), 0.0085 * Math.Exp(dice.Bell(0.18)));
      for (var i = 0; i < opens && at + i < folds.Length; i++) {
        var gap = (double)i / opens;
        folds[at + i] += (float)(force * (gap < 0.68 ? 0.5 - (0.5 * Math.Cos(Math.PI * gap / 0.68)) : Math.Cos(Math.PI * 0.5 * (gap - 0.68) / 0.32)));
      }
      for (var i = 0; i < Sound.Samples(fade * 6) && at + i < air.Length; i++) {
        var past = (double)i / Sound.RATE;
        air[at + i] += (float)(force * Math.Min(1, past / 0.003) * Math.Exp(-past / fade) * dice.Spread(1));
      }
      t += Math.Max(0.6, 1 + dice.Bell(0.055)) / (from + ((to - from) * now));
    }

    var (soft, hiss) = (Filter.LowPass(2400 * color), Filter.HighPass(420));
    var before = 0f;
    for (var i = 0; i < folds.Length; i++) {
      // Only the change is heard: a cat that holds its breath is silent.
      (before, var change) = (folds[i], (folds[i] - before) * 26);
      folds[i] = (float)(change + (soft.Next(hiss.Next(air[i])) * 0.55));
    }
    var sound = Foley.Air(seconds + 0.12, 0.9, dice, t => (0.3 + Lungs(t / seconds)) * breath * 0.05, t => (900 + (500 * Math.Sin(Math.PI * Math.Min(1, t / seconds)))) * color, 0.35);
    foreach (var (hertz, q, level) in _chest) {
      var through = Filter.Band(hertz * color * Math.Exp(dice.Bell(0.03)), q);
      var much = level * Math.Pow(color, hertz / 600);
      for (var i = 0; i < sound.Length; i++) sound[i] += (float)(through.Next(folds[i]) * much);
    }
    Sound.FadeOut(sound, 0.12);
    return sound;
  }
}
