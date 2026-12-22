namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>
/// A plucked string: a wave that runs up and down inside a delay as long as the note, a little duller at every trip.
/// </summary>
internal static class PluckedString {
  // How much of the string is under the finger, and how much of the nail is heard.
  private const double FINGER = 0.28;
  private const double NAIL = 0.11;

  /// <param name="hertz">The note.</param>
  /// <param name="held">Seconds before a finger stops the string.</param>
  /// <param name="ring">Seconds for the note to fade away by itself.</param>
  /// <param name="ringHigh">Seconds for what is around 3000 Hz to fade away.</param>
  /// <param name="softness">Frequency above which the finger that plucks lets nothing through.</param>
  /// <param name="position">Where the string is plucked, as a part of its length.</param>
  /// <param name="dice">Chance.</param>
  public static float[] Pluck(double hertz, double held, double ring, double ringHigh, double softness, double position,
    Dice dice) {
    var period = Sound.RATE / hertz;
    var damp = DampFor(hertz, ring, ringHigh);
    var w = 2 * Math.PI * hertz / Sound.RATE;
    var through = Math.Sqrt(1 + (damp * damp) - (2 * damp * Math.Cos(w))) / (1 - damp);
    var keep = Math.Pow(10, -3 * period / (ring * Sound.RATE)) * through;
    var keepStopped = keep * Math.Pow(10, -3 * period / (0.16 * Sound.RATE));

    // The filter holds the wave back a little as well: the delay is shorter by as much.
    var lag = Math.Atan2(damp * Math.Sin(w), 1 - (damp * Math.Cos(w))) / w;
    var whole = (int)Math.Floor(period - lag - 0.35);
    var part = period - lag - whole;
    var all = (1 - part) / (1 + part);

    var pluck = Pull(period, softness, position, dice);
    var length = Sound.Samples(Math.Min(held + 0.22, ring * 1.1));
    var stop = Sound.Samples(held);
    var line = new double[whole];
    var sound = new float[length];
    var (head, smooth, lastIn, lastOut) = (0, 0.0, 0.0, 0.0);
    for (var i = 0; i < length; i++) {
      var wave = line[head];
      var value = (all * wave) + lastIn - (all * lastOut);
      (lastIn, lastOut) = (wave, value);
      smooth = (value * (1 - damp)) + (smooth * damp);
      line[head] = (smooth * (i < stop ? keep : keepStopped)) + (i < pluck.Length ? pluck[i] : 0);
      head = head + 1 == whole ? 0 : head + 1;
      sound[i] = (float)value;
    }
    Sound.FadeOut(sound, 0.02);
    return sound;
  }

  /// <summary>
  /// The shape a finger leaves on the string: a kink with round edges and some skin on it, and its reflection from the
  /// near end, which takes away some overtones.
  /// </summary>
  private static double[] Pull(double period, double softness, double position, Dice dice) {
    var length = (int)Math.Round(period);
    var pull = new double[length + (int)(period * position) + 1];
    var (one, two, nail) = (new Smoother(softness), new Smoother(softness * 1.8), new Smoother(5200));
    var kink = Math.Max(4, length * FINGER);
    var shape = new double[length];
    for (var round = 0; round < 2; round++) {
      for (var i = 0; i < length; i++) {
        var skin = i < kink ? 0.5 - (0.5 * Math.Cos(2 * Math.PI * i / kink)) : 0;
        // Skin gives almost all of the sound; a trace of nail, sharp and uneven, makes the string speak.
        var edge = (i < 3 ? 1.6 : 0) + (dice.Spread(1) * Math.Exp(-9.0 * i / length));
        shape[i] = two.Next(one.Next(skin)) + (nail.Next(round == 0 ? 0 : edge) * NAIL);
      }
    }
    var mean = shape.Average();
    var back = (int)(period * position);
    for (var i = 0; i < length; i++) {
      pull[i] += shape[i] - mean;
      pull[i + back] -= shape[i] - mean;
    }
    return pull;
  }

  /// <summary>Finds how much to smooth at every trip so that high overtones last as long as they should.</summary>
  private static double DampFor(double hertz, double ring, double ringHigh) {
    const double high = 3000;
    if (hertz > high * 0.7) return 0.02;
    var target = Math.Pow(10, -3 / hertz * ((1 / ringHigh) - (1 / ring)));
    double Through(double damp, double at) =>
      (1 - damp) / Math.Sqrt(1 + (damp * damp) - (2 * damp * Math.Cos(2 * Math.PI * at / Sound.RATE)));
    var (low, top) = (0.0, 0.95);
    for (var i = 0; i < 40; i++) {
      var damp = (low + top) / 2;
      if (Through(damp, high) / Through(damp, hertz) > target) low = damp;
      else top = damp;
    }
    return low;
  }
}

/// <summary>A classical guitar with nylon strings, played with the fingers close to the hole.</summary>
/// <param name="softness">From 0, near the bridge with some nail, to 1, over the neck with the thumb.</param>
public sealed class Guitar(double softness = 0.5) : Struck {
  // How the box of a guitar answers: the air inside it first, then the top, then smaller and smaller parts of it.
  private static readonly Body _box = new(12, [
    (99, 9, 0.9), (196, 11, 0.9), (228, 14, 0.45), (284, 16, 0.3), (388, 17, 0.42), (436, 19, 0.28), (518, 19, 0.34),
  ], from: 590, gap: 46, turn: 800, slope: 1.25, sharpness: 22);
  private const double BARE = 0.34;

  protected override float[] Strike(Note note, Dice dice) {
    var hertz = Sound.Hertz(note.Pitch + dice.Bell(0.016));
    var ring = Math.Clamp(4.2 * Math.Pow(110 / hertz, 0.52), 1.0, 5) * (1 + dice.Spread(0.1));
    var ringHigh = Math.Clamp(0.36 * Math.Pow(220 / hertz, 0.35), 0.2, 0.5) * (1 + dice.Spread(0.15));
    var cutoff = (380 + (1.1 * hertz) + (1500 * note.Force * note.Force)) * (1.2 - (0.55 * softness)) * (1 + dice.Spread(0.15));
    var place = 0.19 + (0.14 * softness) + dice.Spread(0.04);
    // The string swings up and down and from side to side, and the two motions don't fade together.
    var up = PluckedString.Pluck(hertz, note.Length, ring * 0.5, ringHigh, cutoff, place, dice);
    var across = PluckedString.Pluck(hertz * (1.0005 + dice.Spread(0.0003)), note.Length, ring, ringHigh * 1.25, cutoff, place, dice);
    var finger = Solid.Mix(
      Solid.Brush(230, 0.5, 0.003, 0.030, 0.10 + (0.12 * note.Force), dice),
      Solid.Brush(2100, 0.5, 0.004, 0.014, 0.05 * note.Force, dice));
    var even = Math.Pow(_box.Favor(hertz, 4, BARE), -0.75);
    return Sound.Scale(Solid.Mix(up, Sound.Scale(across, 0.6), finger), Math.Pow(note.Force, 1.15) * even);
  }

  protected override void Resonate(float[] buffer, bool loops) {
    _box.Resonate(buffer, loops, BARE);
    var rumble = Filter.HighPass(58);
    Sound.Pass(buffer, loops, rumble.Next);
  }
}
