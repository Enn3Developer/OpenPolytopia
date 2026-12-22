namespace ModelForge.Kit;

/// <summary>Double precision vector, so model definitions stay free of float suffixes.</summary>
public readonly record struct V3(double X, double Y, double Z) {
  public static readonly V3 Zero = new(0, 0, 0);
  public static readonly V3 Up = new(0, 1, 0);

  public static implicit operator V3((double X, double Y, double Z) t) => new(t.X, t.Y, t.Z);

  public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
  public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
  public static V3 operator -(V3 a) => new(-a.X, -a.Y, -a.Z);
  public static V3 operator *(V3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
  public static V3 operator *(double k, V3 a) => a * k;
  public static V3 operator /(V3 a, double k) => a * (1 / k);

  public double Length => Math.Sqrt(Dot(this));
  public V3 Unit => Length < 1e-12 ? Up : this / Length;

  public double Dot(V3 b) => (X * b.X) + (Y * b.Y) + (Z * b.Z);
  public V3 Cross(V3 b) => new((Y * b.Z) - (Z * b.Y), (Z * b.X) - (X * b.Z), (X * b.Y) - (Y * b.X));
  public static V3 Lerp(V3 a, V3 b, double t) => a + ((b - a) * t);

  /// <summary>Rotates around an axis through the origin, right-handed, in degrees.</summary>
  public V3 Rotate(V3 axis, double degrees) {
    var k = axis.Unit;
    var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
    return (this * cos) + (k.Cross(this) * sin) + (k * (k.Dot(this) * (1 - cos)));
  }
}

/// <summary>Small deterministic generator: the same seed always carves the same model.</summary>
public sealed class Dice(int seed) {
  private ulong _state = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) + 0xD1B54A32D192ED03UL;

  public double Next() {
    _state += 0x9E3779B97F4A7C15UL;
    var z = _state;
    z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
    z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
    return ((z ^ (z >> 31)) >> 11) / (double)(1UL << 53);
  }

  public double Range(double from, double to) => from + ((to - from) * Next());

  /// <summary>Symmetric jitter in [-amount, amount].</summary>
  public double Jitter(double amount) => Range(-amount, amount);

  public V3 Direction() {
    var y = Range(-1, 1);
    var a = Range(0, Math.Tau);
    var r = Math.Sqrt(1 - (y * y));
    return new V3(r * Math.Cos(a), y, r * Math.Sin(a));
  }
}
