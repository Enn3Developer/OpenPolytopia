namespace TuneForge.Score;

using TuneForge.Kit;

/// <summary>A finished piece.</summary>
public sealed record Recording(float[] Left, float[] Right, double Loudness, double Peak) {
  public double Seconds => (double)Left.Length / Sound.RATE;
}

/// <summary>Has every part played, puts the musicians in their room and levels the result.</summary>
public static class Studio {
  private const double CEILING = -2.5;
  private const double ECHO = 1.35;

  public static Recording Record(Tune tune) {
    var clock = new Clock(tune);
    var length = Sound.Samples(clock.Length + (tune.Loops ? 0 : tune.Tail));
    var mix = new Mix(length);
    var gate = new Lock();
    Parallel.ForEach(tune.Parts, (part, _, index) => {
      var dice = new Dice((tune.Seed * 7919) + (uint)index);
      var players = Math.Min(part.Players, part.Voice.Instrument.MostPlayers);
      for (var player = 0; player < players; player++) {
        var along = players == 1 ? 1 : (2.0 * player / (players - 1)) - 1;
        var seat = part.Seat with { Side = part.Seat.Side * along };
        var stem = new float[length];
        var notes = new Performer(part, tune, clock, dice.Branch(1)).Play();
        part.Voice.Instrument.Seated(player, players).Play(notes, stem, tune.Loops, dice.Branch(2));
        if (!part.IsWide) dice = dice.Branch(3);
        if (part.Holds) Fade(stem, part, tune, clock);
        var share = 10 * Math.Log10(players);
        var gain = (float)Sound.FromDecibels(part.Level - share - Loudness.Measure(tune.Loops, stem, stem));
        for (var i = 0; i < stem.Length; i++) stem[i] *= gain;
        var (near, far) = Room.Place(stem, seat, tune.Loops);
        lock (gate) mix.Add(near, far, stem, seat, part.Echo * ECHO);
      }
    });

    var (left, right) = (mix.Left, mix.Right);
    var (wetLeft, wetRight) = Room.Echo(mix.SendLeft, mix.SendRight, tune.Echo, tune.Loops);
    Sound.Add(left, wetLeft, 0, 1, loops: false);
    Sound.Add(right, wetRight, 0, 1, loops: false);
    return Finish(left, right, tune);
  }

  /// <summary>Follows the swell of a part while its notes last, like a hand on a fader.</summary>
  private static void Fade(float[] stem, Part part, Tune tune, Clock clock) {
    const double step = 0.25;
    for (var beat = 0.0; beat < tune.Beats; beat += step) {
      var (from, to) = (Sound.Samples(clock.Seconds(beat)), Sound.Samples(clock.Seconds(beat + step)));
      var (now, next) = (Level(beat), Level(beat + step));
      if (beat + step >= tune.Beats) to = stem.Length;
      for (var i = from; i < Math.Min(to, stem.Length); i++) stem[i] *= (float)(now + ((next - now) * Math.Min(1, (double)(i - from) / (to - from))));
    }

    double Level(double beat) => Math.Pow(part.SwellAt(beat) / 0.7, 1.4);
  }

  private static Recording Finish(float[] left, float[] right, Tune tune) {
    foreach (var channel in (float[][])[left, right]) {
      // Less wool in the low middle, more air on top.
      Filter[] tone = [Filter.HighPass(38), Filter.Peak(290, 0.7, -3), Filter.HighShelf(3000, 1.5), Filter.HighShelf(6500, 6)];
      Sound.Pass(channel, tune.Loops, x => tone[3].Next(tone[2].Next(tone[1].Next(tone[0].Next(x)))));
      if (tune.Light != 0) Sound.Pass(channel, tune.Loops, Filter.HighShelf(1000, tune.Light).Next);
      if (!tune.Loops) Sound.FadeOut(channel, tune.Tail * 0.5);
    }
    if (tune.Even > 0) Ride(left, right, tune.Even);
    var gain = (float)Sound.FromDecibels(tune.Level - Loudness.Measure(tune.Loops, left, right));
    for (var i = 0; i < left.Length; i++) (left[i], right[i]) = (left[i] * gain, right[i] * gain);
    Limit(left, right, Sound.FromDecibels(CEILING), tune.Loops);
    return new Recording(left, right, Loudness.Measure(tune.Loops, left, right), Loudness.Peak(left, right));
  }

  /// <summary>
  /// Follows the music with a hand on the main fader, a few seconds at a time: slowly enough that nobody hears it move. It
  /// leaves the silence around the music alone.
  /// </summary>
  private static void Ride(float[] left, float[] right, double amount) {
    const double step = 0.25, reach = 2.5, up = 3, down = 6;
    var size = Sound.Samples(step);
    var energy = new double[(left.Length / size) + 1];
    for (var i = 0; i < left.Length; i++) energy[i / size] += ((left[i] * left[i]) + (right[i] * right[i])) / size;
    var heard = energy.Where(e => e > 1e-7).DefaultIfEmpty(1).Average();
    var around = (int)Math.Round(reach / step);
    var gains = Enumerable.Range(0, energy.Length).Select(i => {
      var (sum, weights) = (0.0, 0.0);
      for (var j = Math.Max(0, i - around); j <= Math.Min(energy.Length - 1, i + around); j++) {
        var weight = 1 + Math.Cos(Math.PI * (j - i) / (around + 1));
        (sum, weights) = (sum + (energy[j] * weight), weights + weight);
      }
      return Sound.FromDecibels(Math.Clamp(-amount * 10 * Math.Log10(Math.Max(sum / weights, 1e-9) / heard), -down, up));
    }).ToArray();
    for (var i = 0; i < left.Length; i++) {
      var at = Math.Max(0, ((double)i / size) - 0.5);
      var whole = Math.Min((int)at, gains.Length - 2);
      var gain = (float)(gains[whole] + ((gains[whole + 1] - gains[whole]) * Math.Min(1, at - whole)));
      (left[i], right[i]) = (left[i] * gain, right[i] * gain);
    }
  }

  /// <summary>
  /// Leans on the volume for a few thousandths of a second around the peaks that would be too tall, on both sides at once.
  /// </summary>
  private static void Limit(float[] left, float[] right, double ceiling, bool loops) {
    var reach = Sound.Samples(0.004);
    var length = left.Length;
    var gain = new float[length];
    Array.Fill(gain, 1f);
    var isNeeded = false;
    for (var i = 0; i < length; i++) {
      var peak = Math.Max(Math.Abs(left[i]), Math.Abs(right[i]));
      if (peak <= ceiling) continue;
      isNeeded = true;
      for (var j = -reach; j <= reach; j++) {
        var at = i + j;
        if (loops) at = (at + length) % length;
        else if ((uint)at >= length) continue;
        gain[at] = Math.Min(gain[at], (float)(ceiling / peak));
      }
    }
    if (!isNeeded) return;

    var bell = Sound.Push(0.004);
    var smooth = new float[length];
    for (var i = 0; i < length; i++) {
      var value = 0.0;
      for (var j = 0; j < bell.Length; j++) {
        var at = i + j - (bell.Length / 2);
        value += bell[j] * gain[loops ? (at + length) % length : Math.Clamp(at, 0, length - 1)];
      }
      smooth[i] = (float)value;
    }
    for (var i = 0; i < length; i++) (left[i], right[i]) = (left[i] * smooth[i], right[i] * smooth[i]);
  }

  /// <summary>
  /// Where all the parts come together, in the order in which they are ready. The sums are made with whole numbers, which
  /// give the same result in any order: the same score always becomes exactly the same file.
  /// </summary>
  private sealed class Mix(int length) {
    private const double SCALE = 1L << 40;
    private readonly long[] _left = new long[length];
    private readonly long[] _right = new long[length];
    private readonly long[] _sendLeft = new long[length];
    private readonly long[] _sendRight = new long[length];

    public float[] Left => Total(_left);
    public float[] Right => Total(_right);
    public float[] SendLeft => Total(_sendLeft);
    public float[] SendRight => Total(_sendRight);

    public void Add(float[] left, float[] right, float[] stem, Seat seat, double echo) {
      var side = Math.Clamp(seat.Side / 2.5, -1, 1) * 0.5;
      Sum(_left, left, 1);
      Sum(_right, right, 1);
      Sum(_sendLeft, stem, echo * (1 - side));
      Sum(_sendRight, stem, echo * (1 + side));
    }

    private static void Sum(long[] target, float[] sound, double gain) {
      for (var i = 0; i < sound.Length; i++) target[i] += (long)(sound[i] * gain * SCALE);
    }

    private static float[] Total(long[] sums) => Array.ConvertAll(sums, x => (float)(x / SCALE));
  }
}
