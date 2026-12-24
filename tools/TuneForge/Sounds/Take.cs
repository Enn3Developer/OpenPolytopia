namespace TuneForge.Sounds;

using TuneForge.Instruments;
using TuneForge.Kit;

/// <summary>Something to hit, to shake or to rub, among the many that were recorded for the drums of a soundfont.</summary>
/// <param name="Kit">The set it belongs to.</param>
/// <param name="Key">Which one it is.</param>
/// <param name="Force">How hard, from 0 to 1. Many were recorded once for every touch, so this also chooses the recording.</param>
/// <param name="Bank">128 for the drums, less for the few that are kept among the instruments.</param>
public readonly record struct Thing(int Kit, int Key, double Force = 0.6, int Bank = 128);

/// <summary>
/// What happens in front of the microphone while an effect is recorded: things are hit, instruments are played, and all of it
/// ends up on the same tape.
/// </summary>
public sealed class Take(SoundFont font, double seconds, Dice dice) {
  // Many of these sounds are over in an instant: their loudness is measured for as long as this.
  private const double MOMENT = 0.05;
  private const double USUAL = -20;

  /// <summary>
  /// The table. Whatever falls on it shakes all of it, and it answers with a voice of its own: that of a thick board under a
  /// cloth, which is low, has no clear note and is over soon.
  /// </summary>
  private static readonly Body _table = new(2026, [
    (68, 4, 0.8), (104, 5, 1.0), (151, 6, 0.85), (207, 7, 0.55), (283, 8, 0.45), (361, 8, 0.40),
  ], from: 430, gap: 47, turn: 620, slope: 1.2, sharpness: 8);

  private readonly float[] _tape = new float[Sound.Samples(seconds)];
  private int _count;

  public SoundFont Font => font;
  public Dice Dice => dice;
  public float[] Tape => _tape;

  /// <summary>Hits something.</summary>
  /// <param name="thing">What.</param>
  /// <param name="at">When, in seconds.</param>
  /// <param name="loud">How loud, in decibels: at 0 all things are as loud as each other, however they were recorded.</param>
  /// <param name="speed">1 for the thing as it is; less makes it larger and lower, more makes it smaller and higher.</param>
  /// <param name="lasts">Seconds after which nothing is left of it, for what has to be kept dry; 0 to let it ring.</param>
  /// <param name="above">Hertz below which it isn't heard.</param>
  /// <param name="below">Hertz above which it is rounded off.</param>
  /// <param name="force">How much of it is let through at a certain time, from 0 to 1; everything, if nobody says it.</param>
  public Take Hit(Thing thing, double at, double loud = 0, double speed = 1, double lasts = 0, double above = 0, double below = 0,
    Func<double, double>? force = null) {
    var sound = new float[Sound.Samples(3)];
    new Sampled(font, thing.Kit, thing.Bank) { IsKit = true }.Play([new Note(0, 2.4, thing.Key, thing.Force)], sound, false, dice.Branch(_count++));
    sound = Resize(Trim(sound), speed);
    if (force != null) {
      for (var i = 0; i < sound.Length; i++) sound[i] *= (float)force((double)i / Sound.RATE);
    }
    return Add(sound, at, loud, lasts, above, below);
  }

  /// <summary>Plays some notes on an instrument.</summary>
  public Take Play(Instrument instrument, double loud, params Note[] notes) {
    var sound = new float[_tape.Length];
    instrument.Play(notes, sound, false, dice.Branch(_count++));
    return Add(sound, 0, loud);
  }

  /// <summary>Lays a piece of a real recording on the tape.</summary>
  /// <param name="name">Which one, see <see cref="Recordings"/>.</param>
  /// <param name="from">Where the piece begins, in seconds of the recording.</param>
  /// <param name="to">Where it ends.</param>
  /// <param name="at">When it's heard, in seconds.</param>
  /// <param name="loud">How loud, as in <see cref="Hit"/>.</param>
  /// <param name="speed">As in <see cref="Hit"/>.</param>
  /// <param name="fade">How long before its end it starts to fade: the room where it was recorded can't just stop.</param>
  /// <param name="above">Hertz below which it isn't heard: nobody needs the trucks that went by outside.</param>
  /// <param name="below">Hertz above which it is rounded off.</param>
  /// <param name="rise">How long it takes to be there, when the piece begins in the middle of something.</param>
  public Take Roll(string name, double from, double to, double at = 0, double loud = 0, double speed = 1, double fade = 0.08, double above = 120, double below = 0, double rise = 0) {
    var sound = Resize(Recordings.Open(name, from, to), speed);
    Sound.FadeOut(sound, fade / speed);
    for (var i = 0; i < Math.Min(sound.Length, Sound.Samples(rise)); i++) sound[i] *= (float)Math.Sin(Math.PI * 0.5 * i / Sound.Samples(rise));
    return Add(sound, at, loud, above: above, below: below);
  }

  /// <summary>Has the table answer to everything that has touched it so far, which is everything on the tape.</summary>
  /// <param name="loud">How loud it is, in decibels.</param>
  public Take Shake(double loud) => Add(Fourier.Convolve(_tape, _table.Answer, loops: false), 0, loud);

  /// <summary>Puts any other sound on the tape, with the same knobs as <see cref="Hit"/>.</summary>
  public Take Add(float[] sound, double at, double loud, double lasts = 0, double above = 0, double below = 0) {
    if (above > 0) Sound.Pass(sound, false, Filter.HighPass(above).Next);
    if (below > 0) Sound.Pass(sound, false, Filter.LowPass(below).Next);
    if (lasts > 0) {
      for (var i = 0; i < sound.Length; i++) sound[i] *= (float)Math.Pow(10, -3.0 * i / Sound.Samples(lasts));
    }
    var gain = Sound.FromDecibels(USUAL + loud - Loudness.Loudest(sound, MOMENT));
    Sound.Add(_tape, sound, Sound.Samples(at), gain, loops: false);
    return this;
  }

  /// <summary>Cuts what comes before the sound: some recordings take a moment to begin.</summary>
  private static float[] Trim(float[] sound) {
    var threshold = sound.Max(Math.Abs) * 0.03f;
    var start = Math.Max(0, Array.FindIndex(sound, x => Math.Abs(x) > threshold) - Sound.Samples(0.0005));
    return sound[start..];
  }

  /// <summary>Lets a recording run faster or slower, which also makes it higher or lower.</summary>
  private static float[] Resize(float[] sound, double speed) {
    if (speed == 1) return sound;
    const int reach = 16;
    var narrow = Math.Min(1, 1 / speed);
    var result = new float[(int)(sound.Length / speed)];
    for (var i = 0; i < result.Length; i++) {
      var at = i * speed;
      var sum = 0.0;
      for (var j = Math.Max(0, (int)Math.Ceiling(at - (reach / narrow))); j <= Math.Min(sound.Length - 1, at + (reach / narrow)); j++) {
        var x = (at - j) * narrow;
        var wave = Math.Abs(x) < 1e-9 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
        sum += sound[j] * wave * (0.5 + (0.5 * Math.Cos(Math.PI * x / reach)));
      }
      result[i] = (float)(sum * narrow);
    }
    return result;
  }
}
