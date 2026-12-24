namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>An instrument, along with its place in the General MIDI list: the one every music program knows.</summary>
/// <param name="Program">Its number, from 0.</param>
/// <param name="Bank">0, or 128 for the drums.</param>
/// <param name="Instrument">The instrument itself.</param>
public sealed record Voice(int Program, int Bank, Instrument Instrument);

/// <summary>
/// The instruments on the table. Most of them are recordings of real ones, which come from a soundfont. The kalimba, the
/// guitar and the shaker are built in this program: heard one after the other without knowing which was which, they were
/// the warmer ones.
/// </summary>
public sealed class Band(SoundFont font) {
  public Voice Kalimba(double warmth = 0.45, IReadOnlyList<int>? tines = null) => new(108, 0, new Kalimba(warmth, tines));
  public Voice Guitar(double softness = 0.5) => new(24, 0, new Guitar(softness));
  public Voice Shaker() => new(0, 128, new Shaker());

  /// <summary>
  /// A grand piano with its lid almost closed. It was recorded with two microphones, and its high notes die much sooner than
  /// they should.
  /// </summary>
  public Voice Piano() => new(0, 8, new Sampled(font, 0, 8) { Air = 5, Sustain = key => Math.Clamp((key - 56) * 1.2, 0, 16) });
  public Voice Celesta() => Recorded(8);
  public Voice Marimba() => Recorded(12);
  public Voice Harp() => Recorded(46);
  public Voice Bass() => new(32, 0, new Sampled(font, 32) { Push = 0.55 });
  public Voice Taiko() => Recorded(116);
  public Voice Timpani() => Recorded(47);
  /// <summary>Five hollow blocks of wood, from 58, the largest, to 62.</summary>
  public Voice Blocks() => new(115, 1, new Sampled(font, 115, 1) { IsKit = true });
  /// <summary>Congas, bongos and whatever else is played with bare hands: every note is a different one.</summary>
  public Voice Hands() => new(0, 128, new Sampled(font, 0, 128) { IsKit = true });

  // From G5 to A5 the flute of the font has an octave on top that is louder than the note itself, and around D5 it sounds
  // like a clarinet: the recordings of B4 and F#5 take their place.
  public Voice Flute() => new(73, 0, new Sampled(font, 73) {
    Ties = true, Tremble = 1, Swell = 0.30, Bloom = 0.6, Early = 0.02,
    Borrow = key => key switch { < 63 => 61, < 68 => 67, < 74 => 71, < 82 => 78, _ => 84 },
  });
  public Voice Cello() => new(42, 0, new Sampled(font, 42) {
    Ties = true, Tremble = 1, Swell = 0.30, Bloom = 0.5, Early = 0.07, Shade = 6500,
    Borrow = key => key switch { >= 49 and < 56 => 51, >= 56 and < 67 => 64, _ => key },
  });
  public Voice Horns() => new(60, 0, new Sampled(font, 60) { Ties = true, Swell = 0.25, Bloom = 0.8, Early = 0.05, Slim = 3 });
  /// <param name="shade">Frequency above which the strings are kept back: the lower, the further away they seem.</param>
  public Voice Strings(double shade = 3800) => new(49, 0, new Sampled(font, 49) { Swell = 0.15, Shade = shade, Slim = 4, Early = 0.14 });
  public Voice Shivers() => new(44, 0, new Sampled(font, 44) { Swell = 0.12, Shade = 3400, Early = 0.08 });

  private Voice Recorded(int program) => new(program, 0, new Sampled(font, program));
}
