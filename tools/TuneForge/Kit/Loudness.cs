namespace TuneForge.Kit;

/// <summary>How loud music is for a person, measured as in the standard BS.1770 (the "LUFS" of streaming services).</summary>
public static class Loudness {
  private const double SILENCE = -70;
  private const double QUIET_PASSAGES = -10;

  public static double Measure(bool loops, params float[][] channels) {
    var step = Sound.RATE / 10;
    var length = channels[0].Length;
    var steps = length / step;
    var energy = new double[steps];
    foreach (var channel in channels) {
      var ear = Filter.Ear();
      if (loops) {
        foreach (var sample in channel.AsSpan(Math.Max(0, length - Sound.RATE))) ear[1].Next(ear[0].Next(sample));
      }
      for (var i = 0; i < steps * step; i++) {
        var heard = ear[1].Next(ear[0].Next(channel[i]));
        energy[i / step] += heard * heard / step;
      }
    }

    // Blocks of 400 ms, one every 100: silence doesn't count, and neither do passages much softer than the rest.
    var blocks = new List<double>();
    for (var i = 0; i + 4 <= steps; i++) blocks.Add((energy[i] + energy[i + 1] + energy[i + 2] + energy[i + 3]) / 4);
    var audible = blocks.Where(b => Level(b) > SILENCE).ToList();
    if (audible.Count == 0) return SILENCE;
    var gate = Level(audible.Average()) + QUIET_PASSAGES;
    return Level(audible.Where(b => Level(b) > gate).Average());
  }

  /// <summary>
  /// How loud the loudest moment of a sound is. It has the same unit as <see cref="Measure"/>, which can't say anything about
  /// what is over in less than half a second.
  /// </summary>
  public static double Loudest(float[] sound, double seconds) {
    var ear = Filter.Ear();
    var window = Sound.Samples(seconds);
    var heard = new double[sound.Length];
    var (sum, top) = (0.0, 0.0);
    for (var i = 0; i < sound.Length; i++) {
      heard[i] = Math.Pow(ear[1].Next(ear[0].Next(sound[i])), 2);
      sum += heard[i] - (i >= window ? heard[i - window] : 0);
      top = Math.Max(top, sum);
    }
    return Level(top / window);
  }

  /// <summary>The highest point of the wave between the samples too, which is where a player would clip it.</summary>
  public static double Peak(params float[][] channels) {
    const int reach = 12;
    var peak = 0.0;
    var taps = new double[4, reach * 2];
    for (var phase = 0; phase < 4; phase++) {
      for (var i = 0; i < reach * 2; i++) {
        var x = i - reach + 1 - (phase / 4.0);
        var window = 0.5 + (0.5 * Math.Cos(Math.PI * x / (reach + 1)));
        taps[phase, i] = x == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x) * window;
      }
    }
    foreach (var channel in channels) {
      for (var i = 0; i < channel.Length; i++) {
        // Only the neighborhood of tall samples can hide a taller peak.
        if (Math.Abs(channel[i]) < peak * 0.6) continue;
        for (var phase = 0; phase < 4; phase++) {
          var value = 0.0;
          for (var t = 0; t < reach * 2; t++) {
            var at = i + t - reach + 1;
            if ((uint)at < channel.Length) value += channel[at] * taps[phase, t];
          }
          peak = Math.Max(peak, Math.Abs(value));
        }
      }
    }
    return peak;
  }

  private static double Level(double energy) => -0.691 + (10 * Math.Log10(Math.Max(energy, 1e-20)));
}
