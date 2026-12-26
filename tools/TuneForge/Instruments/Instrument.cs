namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>A note as somebody plays it: when, for how long, how high and how hard.</summary>
/// <param name="Start">Seconds from the beginning of the music.</param>
/// <param name="Length">Seconds until the player lets go.</param>
/// <param name="Pitch">Height in semitones, 60 being the C in the middle of a piano.</param>
/// <param name="Force">From 0, barely touched, to 1, as hard as it makes sense.</param>
public readonly record struct Note(double Start, double Length, double Pitch, double Force) {
  /// <summary>Where its height goes, for who can bend a note: seconds from its start, and semitones from its pitch.</summary>
  public IReadOnlyList<(double At, double Semitones)> Bends { get; init; } = [];
}

/// <summary>Something that turns notes into sound.</summary>
public abstract class Instrument {
  /// <summary>Plays a whole part into a buffer of its own.</summary>
  public abstract void Play(IReadOnlyList<Note> notes, float[] buffer, bool loops, Dice dice);

  /// <summary>How many musicians it makes sense to have on the same part.</summary>
  public virtual int MostPlayers => 16;

  /// <summary>The instrument of one of those musicians, counting from the left.</summary>
  public virtual Instrument Seated(int index, int players) => this;
}

/// <summary>An instrument whose notes have nothing to do with each other: each one is struck, and rings.</summary>
public abstract class Struck : Instrument {
  protected abstract float[] Strike(Note note, Dice dice);

  /// <summary>What the body of the instrument does to the sound of all of its notes.</summary>
  protected virtual void Resonate(float[] buffer, bool loops) { }

  public override void Play(IReadOnlyList<Note> notes, float[] buffer, bool loops, Dice dice) {
    var sounds = new float[notes.Count][];
    Parallel.For(0, notes.Count, i => sounds[i] = Strike(notes[i], dice.Branch(i)));
    for (var i = 0; i < notes.Count; i++) Sound.Add(buffer, sounds[i], Sound.Samples(notes[i].Start), 1, loops);
    Resonate(buffer, loops);
  }
}

/// <summary>One of the ways in which a solid thing vibrates.</summary>
/// <param name="Hertz">How fast.</param>
/// <param name="Level">How much it is heard.</param>
/// <param name="Seconds">Time to fade away: to a thousandth of what it was.</param>
public readonly record struct Mode(double Hertz, double Level, double Seconds);

/// <summary>Steel and wood: things that ring at frequencies of their own when something hits them.</summary>
public static class Solid {
  private const double HIGHEST = 17_000;

  /// <summary>
  /// The sound of a solid after a push. The push only decides how sharp the attack is: the level of a mode is the one that
  /// is heard, unless the push is far too slow to wake it up.
  /// </summary>
  public static float[] Ring(IEnumerable<Mode> modes, double[] push) {
    var heard = modes.Where(m => m.Hertz < HIGHEST).ToArray();
    var sound = new double[push.Length + Sound.Samples(heard.Max(m => m.Seconds) * 1.15)];
    foreach (var mode in heard) {
      var w = 2 * Math.PI * mode.Hertz / Sound.RATE;
      var keep = Math.Pow(10, -3 / (mode.Seconds * Sound.RATE));
      var gain = mode.Level * Math.Sin(w) / Math.Max(0.08, Hears(push, w));
      var (back, further) = (2 * keep * Math.Cos(w), -keep * keep);
      var (last, before) = (0.0, 0.0);
      var end = Math.Min(sound.Length, push.Length + Sound.Samples(mode.Seconds * 1.15));
      for (var i = 0; i < end; i++) {
        var value = (i < push.Length ? push[i] * gain : 0) + (back * last) + (further * before);
        (before, last) = (last, value);
        sound[i] += value;
      }
    }
    var result = Array.ConvertAll(sound, x => (float)x);
    Sound.FadeOut(result, 0.02);
    return result;
  }

  /// <summary>How much of a push gets to something that vibrates at a certain speed.</summary>
  private static double Hears(double[] push, double w) {
    var (x, y) = (0.0, 0.0);
    for (var i = 0; i < push.Length; i++) {
      x += push[i] * Math.Cos(w * i);
      y += push[i] * Math.Sin(w * i);
    }
    return Math.Sqrt((x * x) + (y * y));
  }

  /// <summary>A short burst of noise around a frequency: a thumb on steel, a finger on a string.</summary>
  public static float[] Brush(double hertz, double q, double rise, double fall, double level, Dice dice) {
    var sound = new float[Sound.Samples(rise + (fall * 1.2))];
    var band = Filter.Band(hertz, q);
    for (var i = 0; i < sound.Length; i++) {
      var t = (double)i / Sound.RATE;
      var envelope = t < rise ? 0.5 - (0.5 * Math.Cos(Math.PI * t / rise)) : Math.Pow(10, -3 * (t - rise) / fall);
      sound[i] = (float)(band.Next(dice.Spread(1)) * envelope * level);
    }
    Sound.FadeOut(sound, 0.002);
    return sound;
  }

  /// <summary>Puts several sounds together into the longest of them.</summary>
  public static float[] Mix(params ReadOnlySpan<float[]> sounds) {
    var longest = sounds[0];
    foreach (var sound in sounds) {
      if (sound.Length > longest.Length) longest = sound;
    }
    foreach (var sound in sounds) {
      if (sound != longest) Sound.Add(longest, sound, 0, 1, loops: false);
    }
    return longest;
  }
}
