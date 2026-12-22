namespace TuneForge.Kit;

/// <summary>Second order filter with the usual shapes.</summary>
public sealed class Filter {
  private readonly double _b0, _b1, _b2, _a1, _a2;
  private double _z1, _z2;

  private Filter(double b0, double b1, double b2, double a0, double a1, double a2) =>
    (_b0, _b1, _b2, _a1, _a2) = (b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0);

  public double Next(double x) {
    var y = (_b0 * x) + _z1;
    _z1 = (_b1 * x) - (_a1 * y) + _z2;
    _z2 = (_b2 * x) - (_a2 * y);
    return y;
  }

  public static Filter LowPass(double hertz, double q = 0.7071) {
    var (cos, alpha) = Corner(hertz, q);
    return new((1 - cos) / 2, 1 - cos, (1 - cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
  }

  public static Filter HighPass(double hertz, double q = 0.7071) {
    var (cos, alpha) = Corner(hertz, q);
    return new((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
  }

  /// <summary>Lets a single region through, at full level in its middle.</summary>
  public static Filter Band(double hertz, double q) {
    var (cos, alpha) = Corner(hertz, q);
    return new(alpha, 0, -alpha, 1 + alpha, -2 * cos, 1 - alpha);
  }

  public static Filter Peak(double hertz, double q, double decibels) {
    var (cos, alpha) = Corner(hertz, q);
    var a = Math.Pow(10, decibels / 40);
    return new(1 + (alpha * a), -2 * cos, 1 - (alpha * a), 1 + (alpha / a), -2 * cos, 1 - (alpha / a));
  }

  public static Filter HighShelf(double hertz, double decibels) {
    var (cos, alpha) = Corner(hertz, 0.7071);
    var a = Math.Pow(10, decibels / 40);
    var root = 2 * Math.Sqrt(a) * alpha;
    return new(
      a * (a + 1 + ((a - 1) * cos) + root), -2 * a * (a - 1 + ((a + 1) * cos)), a * (a + 1 + ((a - 1) * cos) - root),
      a + 1 - ((a - 1) * cos) + root, 2 * (a - 1 - ((a + 1) * cos)), a + 1 - ((a - 1) * cos) - root);
  }

  /// <summary>The two filters that weigh sound the way ears do, from the loudness standard BS.1770.</summary>
  public static Filter[] Ear() {
    var k = Math.Tan(Math.PI * 1681.974450955533 / Sound.RATE);
    const double q = 0.7071752369554196;
    var high = Math.Pow(10, 3.999843853973347 / 20);
    var band = Math.Pow(high, 0.4996667741545416);
    var shelf = new Filter(high + (band * k / q) + (k * k), 2 * ((k * k) - high), high - (band * k / q) + (k * k),
      1 + (k / q) + (k * k), 2 * ((k * k) - 1), 1 - (k / q) + (k * k));

    k = Math.Tan(Math.PI * 38.13547087602444 / Sound.RATE);
    const double p = 0.5003270373238773;
    var a0 = 1 + (k / p) + (k * k);
    return [shelf, new Filter(a0, -2 * a0, a0, a0, 2 * ((k * k) - 1), 1 - (k / p) + (k * k))];
  }

  private static (double Cos, double Alpha) Corner(double hertz, double q) {
    var w = 2 * Math.PI * Math.Min(hertz, Sound.RATE * 0.49) / Sound.RATE;
    return (Math.Cos(w), Math.Sin(w) / (2 * q));
  }
}

/// <summary>The simplest filter there is: it rounds off whatever is faster than its corner.</summary>
public struct Smoother(double hertz) {
  private readonly double _keep = Math.Exp(-2 * Math.PI * hertz / Sound.RATE);
  private double _value;

  public double Next(double x) => _value = (x * (1 - _keep)) + (_value * _keep);
}
