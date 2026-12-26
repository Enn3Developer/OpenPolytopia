namespace TuneForge.Kit;

/// <summary>Where a musician sits, in meters: the listener is at the origin and looks ahead.</summary>
public readonly record struct Seat(double Side, double Ahead);

/// <summary>
/// The room where the music is played: a small one, with a wooden floor, a carpet and shelves full of games. The walls
/// close to the musicians are worked out one by one, what comes later is a cloud of echoes.
/// </summary>
public static class Room {
  private const double SPEED = 343;
  private const double WIDTH = 5.2;
  private const double DEPTH = 6.4;
  private const double HEIGHT = 2.7;
  private const double EAR_HEIGHT = 1.2;
  private const double BEHIND = 2.4;
  private const double EAR_GAP = 0.085;
  private const double EAR_ANGLE = 55 * Math.PI / 180;

  private readonly record struct Path(double Left, double Right, int LeftDelay, int RightDelay);

  /// <summary>Puts a single line of sound in its seat, heard by a pair of microphones along with its first echoes.</summary>
  public static (float[] Left, float[] Right) Place(float[] mono, Seat seat, bool loops) {
    var direct = Hear(seat.Side, seat.Ahead, 0, 1);
    var distance = Math.Sqrt((seat.Side * seat.Side) + (seat.Ahead * seat.Ahead));
    List<Path> walls = [
      Hear(-WIDTH - seat.Side, seat.Ahead, 0, 0.52),
      Hear(WIDTH - seat.Side, seat.Ahead, 0, 0.52),
      Hear(seat.Side, (2 * (DEPTH - BEHIND)) - seat.Ahead, 0, 0.45),
      Hear(seat.Side, (-2 * BEHIND) - seat.Ahead, 0, 0.40),
      Hear(seat.Side, seat.Ahead, -2 * EAR_HEIGHT, 0.34),
      Hear(seat.Side, seat.Ahead, 2 * (HEIGHT - EAR_HEIGHT), 0.44),
      Hear(-WIDTH - seat.Side, (2 * (DEPTH - BEHIND)) - seat.Ahead, 0, 0.26),
      Hear(WIDTH - seat.Side, (2 * (DEPTH - BEHIND)) - seat.Ahead, 0, 0.26),
    ];

    // Whatever bounces off a wall comes back duller.
    var dull = (float[])mono.Clone();
    var smoother = new Smoother(3400);
    Sound.Pass(dull, loops, x => smoother.Next(x));

    var (left, right) = (new float[mono.Length], new float[mono.Length]);
    var first = Math.Min(direct.LeftDelay, direct.RightDelay);
    Sound.Add(left, mono, direct.LeftDelay - first, direct.Left * distance, loops);
    Sound.Add(right, mono, direct.RightDelay - first, direct.Right * distance, loops);
    foreach (var wall in walls) {
      Sound.Add(left, dull, wall.LeftDelay - first, wall.Left * distance, loops);
      Sound.Add(right, dull, wall.RightDelay - first, wall.Right * distance, loops);
    }
    return (left, right);
  }

  /// <summary>How a sound that comes from a point gets to the two microphones, which look half left and half right.</summary>
  private static Path Hear(double side, double ahead, double up, double strength) {
    (double Gain, int Delay) Ear(double at, double angle) {
      var x = side - at;
      var distance = Math.Sqrt((x * x) + (ahead * ahead) + (up * up));
      var facing = ((x * Math.Sin(angle)) + (ahead * Math.Cos(angle))) / distance;
      return (strength * (0.5 + (0.5 * facing)) / distance, Sound.Samples(distance / SPEED));
    }
    var (left, leftDelay) = Ear(-EAR_GAP, -EAR_ANGLE);
    var (right, rightDelay) = Ear(EAR_GAP, EAR_ANGLE);
    return new Path(left, right, leftDelay, rightDelay);
  }

  /// <summary>
  /// The late echoes: sixteen delays that feed each other, each a bit duller at every turn. Returns only the echoes.
  /// </summary>
  /// <param name="left">What the left half of the band plays into the room.</param>
  /// <param name="right">What the right half of the band plays into the room.</param>
  /// <param name="seconds">Time for the echoes to fade away.</param>
  /// <param name="loops">Whether the end of the music goes on into its beginning.</param>
  public static (float[] Left, float[] Right) Echo(float[] left, float[] right, double seconds, bool loops) {
    var length = left.Length;
    var (wetLeft, wetRight) = (new float[length], new float[length]);
    var cloud = new Cloud(seconds, length);
    for (var round = loops ? 0 : 1; round < 2; round++) {
      for (var i = 0; i < length; i++) {
        var (l, r) = cloud.Next(left[i], right[i], i);
        if (round == 0) continue;
        wetLeft[i] = (float)l;
        wetRight[i] = (float)r;
      }
    }
    return (wetLeft, wetRight);
  }

  private sealed class Cloud {
    private const int LINES = 16;
    private const int PREDELAY = 620;
    private const double SWAY = 7;
    private static readonly int[] _lengths = [
      1049, 1163, 1289, 1429, 1567, 1721, 1871, 2039, 2213, 2389, 2579, 2777, 2999, 3221, 3463, 3727,
    ];
    private static readonly int[] _smears = [149, 211, 331, 467];

    private readonly double[][] _lines = new double[LINES][];
    private readonly int[] _heads = new int[LINES];
    private readonly double[] _keep = new double[LINES];
    private readonly double[] _damp = new double[LINES];
    private readonly double[] _memory = new double[LINES];
    private readonly double[] _low = new double[LINES];
    private readonly double[] _out = new double[LINES];
    private readonly double[] _swayTurns = new double[LINES];
    private readonly Diffuser[] _diffusers;
    private readonly Filter[] _entrance = [Filter.HighPass(190), Filter.HighPass(190), Filter.LowPass(9500), Filter.LowPass(9500)];
    private readonly double[][] _wait = [new double[PREDELAY], new double[PREDELAY]];
    private int _waitHead;
    private readonly int _loop;

    public Cloud(double seconds, int loop) {
      _loop = loop;
      for (var i = 0; i < LINES; i++) {
        _lines[i] = new double[_lengths[i] + 18];
        // The high notes die sooner than the others, as they do among curtains and carpets.
        var keep = Math.Pow(10, -3.0 * _lengths[i] / (seconds * Sound.RATE));
        var keepHigh = Math.Pow(10, -3.0 * _lengths[i] / (seconds * 0.52 * Sound.RATE));
        _keep[i] = keep;
        _damp[i] = DampingFor(keepHigh / keep, 5200);
        // Delays that sway a little never ring like metal. The sway comes full circle when the music does.
        _swayTurns[i] = Math.Round((0.31 + (0.053 * i)) * loop / Sound.RATE);
      }
      _diffusers = [.. _smears.Select(s => new Diffuser(s, 0.62)), .. _smears.Select(s => new Diffuser(s + 23, 0.62))];
    }

    public (double Left, double Right) Next(double left, double right, int at) {
      var (l, r) = (_wait[0][_waitHead], _wait[1][_waitHead]);
      _wait[0][_waitHead] = _entrance[2].Next(_entrance[0].Next(left));
      _wait[1][_waitHead] = _entrance[3].Next(_entrance[1].Next(right));
      _waitHead = (_waitHead + 1) % PREDELAY;
      for (var i = 0; i < _smears.Length; i++) {
        l = _diffusers[i].Next(l);
        r = _diffusers[i + _smears.Length].Next(r);
      }

      var sum = 0.0;
      for (var i = 0; i < LINES; i++) {
        var line = _lines[i];
        var sway = SWAY * (1 + Math.Sin(2 * Math.PI * ((_swayTurns[i] * at / _loop) + (i * 0.137))));
        var back = _heads[i] - _lengths[i] - 1 + sway;
        if (back < 0) back += line.Length;
        // A hair below zero becomes exactly the length of the line, which is one step too far.
        if (back >= line.Length) back = 0;
        var whole = (int)back;
        var next = whole + 1 == line.Length ? 0 : whole + 1;
        var value = line[whole] + ((line[next] - line[whole]) * (back - whole));
        _memory[i] = (value * (1 - _damp[i])) + (_memory[i] * _damp[i]);
        value = _memory[i] * _keep[i];
        // Rooms don't boom: the deepest notes leave through the walls.
        _low[i] += (value - _low[i]) * 0.012;
        _out[i] = value - (_low[i] * 0.22);
        sum += _out[i];
      }

      var (wetLeft, wetRight) = (0.0, 0.0);
      for (var i = 0; i < LINES; i++) {
        var line = _lines[i];
        var feed = (i & 1) == 0 ? l : r;
        line[_heads[i]] = _out[(i + 1) % LINES] - (sum * 2 / LINES) + feed;
        _heads[i] = _heads[i] + 1 == line.Length ? 0 : _heads[i] + 1;
        wetLeft += _out[i] * ((i & 2) == 0 ? 1 : -1) * ((i & 1) == 0 ? 1 : 0.45);
        wetRight += _out[i] * ((i & 4) == 0 ? 1 : -1) * ((i & 1) == 0 ? 0.45 : 1);
      }
      return (wetLeft * 0.25, wetRight * 0.25);
    }

    /// <summary>Strength of a smoother that lets through only a part of a certain high note.</summary>
    private static double DampingFor(double ratio, double hertz) {
      var cos = Math.Cos(2 * Math.PI * hertz / Sound.RATE);
      var (low, high) = (0.0, 0.98);
      for (var i = 0; i < 40; i++) {
        var damp = (low + high) / 2;
        var through = (1 - damp) / Math.Sqrt(1 - (2 * damp * cos) + (damp * damp));
        if (through > ratio) low = damp;
        else high = damp;
      }
      return low;
    }
  }

  /// <summary>Turns a click into a puff, without changing how loud any note is.</summary>
  private sealed class Diffuser(int length, double strength) {
    private readonly double[] _line = new double[length];
    private int _head;

    public double Next(double x) {
      var late = _line[_head];
      var y = late - (x * strength);
      _line[_head] = x + (y * strength);
      _head = _head + 1 == length ? 0 : _head + 1;
      return y;
    }
  }
}
