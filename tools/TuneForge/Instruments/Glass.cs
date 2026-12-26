namespace TuneForge.Instruments;

using TuneForge.Kit;
using TuneForge.Sounds;

/// <summary>
/// A glass that somebody left outside for some thousand years. The blow is a real one (<c>Recordings/glass_1</c>), and its
/// sounds are as far from each other as those of that glass; but it has become much thicker since, and takes its time to stop.
/// </summary>
/// <param name="seconds">Time for the lowest of its sounds to fade away. The others are gone long before.</param>
public sealed class Glass(double seconds = 11) : Struck {
  // How high the real one is, and where the blow is on its recording.
  private const double HERTZ = 1645, FROM = 0.090, TO = 0.32;
  /// <summary>Time for it to stop when somebody lays a finger on it.</summary>
  private const double DAMPED = 1.1;
  /// <summary>How high, how loud and how long its sounds are, compared to the lowest of them.</summary>
  private static readonly (double Ratio, double Level, double Lasts)[] _sounds = [(1, 1, 1), (1.632, 0.20, 0.40), (2.903, 0.15, 0.22), (4.01, 0.06, 0.12), (4.55, 0.05, 0.08)];

  protected override float[] Strike(Note note, Dice dice) {
    var hertz = Sound.Hertz(note.Pitch);
    var blow = Resize(Recordings.Open("glass_1", FROM, TO), hertz / HERTZ);
    Sound.Pass(blow, false, Filter.HighPass(hertz * 0.8).Next);
    Sound.FadeOut(blow, 0.12);
    var modes = new List<Mode>();
    foreach (var (ratio, level, lasts) in _sounds) {
      // No glass is perfectly round: each of its sounds is really two, which drift in and out of step.
      var apart = (0.25 + (0.22 * ratio)) * (1 + dice.Spread(0.15));
      var heard = level * Math.Pow(0.55 + (0.75 * note.Force), ratio - 1);
      modes.Add(new Mode((hertz * ratio) - (apart * 0.3), heard, seconds * lasts));
      modes.Add(new Mode((hertz * ratio) + (apart * 0.7), heard * 0.28, seconds * lasts * 0.9));
    }
    var ring = Solid.Ring(modes, Sound.Push(0.0007));
    for (var i = Sound.Samples(note.Length); i < ring.Length; i++) ring[i] *= (float)Math.Pow(10, -3.0 * (i - Sound.Samples(note.Length)) / Sound.Samples(DAMPED));
    return Sound.Scale(Solid.Mix(ring, Sound.Scale(blow, 0.22 * note.Force)), 0.5 * note.Force);
  }

  /// <summary>The same blow on a larger or a smaller glass.</summary>
  private static float[] Resize(float[] sound, double speed) {
    var result = new float[(int)((sound.Length - 1) / speed)];
    for (var i = 0; i < result.Length; i++) {
      var at = i * speed;
      var whole = Math.Min((int)at, sound.Length - 2);
      result[i] = (float)(sound[whole] + ((sound[whole + 1] - sound[whole]) * (at - whole)));
    }
    return result;
  }
}
