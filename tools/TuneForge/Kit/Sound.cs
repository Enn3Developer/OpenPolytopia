namespace TuneForge.Kit;

/// <summary>Helpers for buffers of sound: plain arrays of samples, one for each channel.</summary>
public static class Sound {
  public const int RATE = 44100;

  public static int Samples(double seconds) => (int)Math.Round(seconds * RATE);
  public static double FromDecibels(double decibels) => Math.Pow(10, decibels / 20);
  public static double ToDecibels(double gain) => 20 * Math.Log10(Math.Max(gain, 1e-12));
  public static double Hertz(double pitch) => 440 * Math.Pow(2, (pitch - 69) / 12);

  /// <summary>
  /// Adds a sound to a buffer. In a loop whatever rings past the end goes on at the beginning, just as it will sound
  /// when the music starts over.
  /// </summary>
  public static void Add(float[] target, ReadOnlySpan<float> sound, int at, double gain, bool loops) {
    var length = target.Length;
    for (var i = 0; i < sound.Length; i++) {
      var index = at + i;
      if (loops) index = ((index % length) + length) % length;
      else if (index < 0) continue;
      else if (index >= length) return;
      target[index] += (float)(sound[i] * gain);
    }
  }

  /// <summary>
  /// Runs a buffer through something that remembers the past: a filter, an echo. A loop goes through twice, and only
  /// the second time counts, so that its beginning already remembers its end.
  /// </summary>
  public static void Pass(float[] buffer, bool loops, Func<double, double> next) {
    if (loops) {
      foreach (var sample in buffer) next(sample);
    }
    for (var i = 0; i < buffer.Length; i++) buffer[i] = (float)next(buffer[i]);
  }

  /// <summary>A push that starts and ends gently: what a mallet or a thumb does to a bar.</summary>
  public static double[] Push(double seconds) {
    var push = new double[Math.Max(3, Samples(seconds))];
    var area = 0.0;
    for (var i = 0; i < push.Length; i++) {
      push[i] = 0.5 - (0.5 * Math.Cos(2 * Math.PI * (i + 0.5) / push.Length));
      area += push[i];
    }
    for (var i = 0; i < push.Length; i++) push[i] /= area;
    return push;
  }

  public static float[] Scale(float[] sound, double gain) {
    for (var i = 0; i < sound.Length; i++) sound[i] *= (float)gain;
    return sound;
  }

  /// <summary>Fades the last moments of a sound, so that it can stop without a click.</summary>
  public static void FadeOut(Span<float> sound, double seconds) {
    var length = Math.Min(sound.Length, Samples(seconds));
    for (var i = 0; i < length; i++) {
      var left = (double)i / length;
      sound[^(i + 1)] *= (float)(left * left * (3 - (2 * left)));
    }
  }
}
