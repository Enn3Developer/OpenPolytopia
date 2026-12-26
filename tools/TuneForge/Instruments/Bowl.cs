namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>
/// A singing bowl: beaten bronze that nobody ever made perfectly round. Each of its sounds is really two, a hair apart, which
/// drift in and out of step for as long as it rings, and it rings for a long time.
/// </summary>
/// <param name="softness">0 for a wooden stick, 1 for a felt mallet.</param>
public sealed class Bowl(double softness = 0.6) : Struck {
  /// <summary>How high, how loud and how long its sounds are, compared to the lowest of them.</summary>
  private static readonly (double Ratio, double Level, double Seconds)[] _sounds = [(1, 1, 13), (2.76, 0.62, 8.5), (5.15, 0.3, 4.6), (8.12, 0.12, 2.4), (11.6, 0.05, 1.3)];

  protected override float[] Strike(Note note, Dice dice) {
    var hertz = Sound.Hertz(note.Pitch);
    // The larger the bowl, the slower everything in it.
    var size = Math.Pow(220 / hertz, 0.35);
    var modes = new List<Mode>();
    foreach (var (ratio, level, seconds) in _sounds) {
      var bright = Math.Pow(level, 1 + (softness * 0.9) - (note.Force * 0.5));
      var apart = (0.45 + (0.35 * ratio) + dice.Spread(0.12)) / size;
      var share = 0.36 + dice.Spread(0.08);
      modes.Add(new Mode((hertz * ratio) - (apart * share), bright * (1 - share), seconds * size));
      modes.Add(new Mode((hertz * ratio) + (apart * (1 - share)), bright * share, seconds * size * 0.92));
    }
    var bowl = Solid.Ring(modes, Sound.Push(0.002 + (0.007 * softness)));
    var knock = Solid.Brush(900, 0.8, 0.001, 0.05, 0.10 * (1 - (softness * 0.6)), dice);
    return Sound.Scale(Solid.Mix(bowl, knock), 0.5 * note.Force);
  }
}
