namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>
/// The wooden part of an instrument. Strings and tines alone are hardly heard: they shake a box, and the box answers with
/// hundreds of little resonances of its own. The first ones, big and few, are written down; the others are too many to
/// matter one by one, and every box has different ones.
/// </summary>
/// <param name="seed">Which box it is, among all those with the same shape.</param>
/// <param name="first">The large resonances: frequency, sharpness and strength.</param>
/// <param name="from">Frequency where the small resonances begin.</param>
/// <param name="gap">Average distance between one of them and the next, in hertz.</param>
/// <param name="turn">Frequency above which they get weaker and weaker.</param>
/// <param name="slope">How quickly they do, 1 being half the strength at twice the frequency.</param>
/// <param name="sharpness">How long they ring: how many turns, more or less.</param>
public sealed class Body(uint seed, (double Hertz, double Q, double Level)[] first, double from, double gap, double turn,
  double slope, double sharpness) {
  private const double HIGHEST = 9000;
  private const int FOURIER = 32768;
  private readonly Lazy<float[]> _answer = new(() => Build(seed, first, from, gap, turn, slope, sharpness));
  private (double[] Likes, double Typical)? _likes;

  /// <summary>What comes out of the box after a single tap.</summary>
  public float[] Answer => _answer.Value;

  /// <summary>
  /// How much more than others the box likes a note, with its first overtones. Players learn it, and hold back on those.
  /// </summary>
  /// <param name="hertz">The note.</param>
  /// <param name="overtones">How many overtones the note has, each a bit weaker than the one before.</param>
  /// <param name="bare">How much of the note is heard without the box.</param>
  public double Favor(double hertz, int overtones, double bare) {
    var (likes, typical) = _likes ??= Listen(Answer);
    double Like(double at) {
      var bin = at * FOURIER / Sound.RATE;
      var whole = Math.Min((int)bin, likes.Length - 2);
      return likes[whole] + ((likes[whole + 1] - likes[whole]) * (bin - whole));
    }
    var (sum, weights) = (0.0, 0.0);
    for (var n = 1; n <= overtones; n++) {
      var weight = 1.0 / (n * n);
      sum += Math.Pow(Like(hertz * n) + bare, 2) * weight;
      weights += weight;
    }
    return Math.Sqrt(sum / weights) / (typical + bare);
  }

  /// <summary>Plays a sound through the box, on top of a part of the sound as it is.</summary>
  public void Resonate(float[] buffer, bool loops, double bare) {
    var inside = Fourier.Convolve(buffer, Answer, loops);
    for (var i = 0; i < buffer.Length; i++) buffer[i] = (float)((buffer[i] * bare) + inside[i]);
  }

  private static (double[] Likes, double Typical) Listen(float[] answer) {
    var (real, imaginary) = (new double[FOURIER], new double[FOURIER]);
    for (var i = 0; i < answer.Length; i++) real[i] = answer[i];
    new Fourier(FOURIER).Transform(real, imaginary);
    var likes = new double[FOURIER / 2];
    for (var i = 0; i < likes.Length; i++) likes[i] = Math.Sqrt((real[i] * real[i]) + (imaginary[i] * imaginary[i]));
    var (sum, count) = (0.0, 0);
    for (var hertz = 80.0; hertz < 1200; hertz *= 1.01, count++) sum += likes[(int)(hertz * FOURIER / Sound.RATE)];
    return (likes, sum / count);
  }

  private static float[] Build(uint seed, (double Hertz, double Q, double Level)[] first, double from, double gap,
    double turn, double slope, double sharpness) {
    var dice = new Dice(seed);
    var modes = first.ToList();
    for (var hertz = from; hertz < HIGHEST; hertz += gap * (0.35 + (1.3 * dice.Next())) * Math.Max(1, Math.Sqrt(hertz / 900))) {
      var level = Math.Exp(dice.Bell(0.55)) / Math.Pow(1 + Math.Pow(hertz / turn, 2), slope / 2);
      modes.Add((hertz, sharpness * (0.7 + (0.6 * dice.Next())), level * 0.42));
    }

    var answer = new double[Sound.Samples(0.36)];
    foreach (var (hertz, q, level) in modes) {
      var w = 2 * Math.PI * hertz / Sound.RATE;
      var fade = w / (2 * q);
      var gain = level * 2 * fade * (dice.Next() < 0.5 ? -1 : 1);
      for (var i = 0; i < answer.Length; i++) {
        var size = Math.Exp(-fade * i);
        if (size < 1e-4) break;
        answer[i] += gain * size * Math.Sin(w * (i + 1));
      }
    }
    var result = Array.ConvertAll(answer, x => (float)x);
    Sound.FadeOut(result, 0.05);
    return result;
  }
}
