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
  /// <param name="shade">Frequency above which they are kept back: seeds and husks hiss a lot from up close.</param>
  public Voice Hands(double shade = 0) => new(0, 128, new Sampled(font, 0, 128) { IsKit = true, Shade = shade });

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
  /// <summary>Violins alone, where there is hardly any string left, behind a closed window.</summary>
  public Voice HighStrings(double shade = 2600) => new(49, 20, new Sampled(font, 49, 20) { Swell = 0.15, Shade = shade, Slim = 3, Early = 0.16 });
  public Voice Shivers() => new(44, 0, new Sampled(font, 44) { Swell = 0.12, Shade = 3400, Early = 0.08 });

  // From here on, what the tribes brought along.

  /// <summary>A long zither. Whoever plays it pushes the strings behind the bridge, slowly enough to hear them give in.</summary>
  public Voice Koto() => new(107, 0, new Sampled(font, 107) { Glide = 0.2, Sustain = _ => 8, Shade = 4200 });
  /// <summary>
  /// The same zither for who has the whole tune to carry: its strings are of silk. Its recordings last a third of a second at
  /// most, and then repeat a few turns of the string for as long as one likes.
  /// </summary>
  public Voice SilkKoto() => new(107, 0, new Sampled(font, 107) { Glide = 0.2, Sustain = _ => 8, Shade = 4200, Mellow = 1.3, Whim = 0.4, Hush = 0.8 });
  public Voice SilkShamisen() => new(106, 0, new Sampled(font, 106) { Glide = 0.09, Shade = 3600, Mellow = 1, Hush = 0.8 });
  public Voice Shamisen() => new(106, 0, new Sampled(font, 106) { Glide = 0.09, Shade = 5000 });
  /// <summary>
  /// A lute without frets and with double strings: it is a nylon guitar, whose fingers are allowed to slip. Two players on it
  /// are the two strings of a pair, which are never in tune with each other.
  /// </summary>
  public Voice Oud() => new(24, 0, new Sampled(font, 24) { Glide = 0.1, Shade = 3800, Slim = 2 });
  public Voice Ukulele(double shade = 5000) => new(24, 8, new Sampled(font, 24, 8) { Shade = shade });
  public Voice Mandolin() => new(25, 16, new Sampled(font, 25, 16) { Glide = 0.08, Shade = 5500, Sustain = key => Math.Clamp((key - 68) * 1.5, 0, 12) });
  public Voice Dulcimer(double shade = 6000) => new(15, 0, new Sampled(font, 15) { Shade = shade });
  /// <summary>A whole section with their bows on their knees.</summary>
  public Voice Pizzicato() => new(45, 0, new Sampled(font, 45) { Early = 0.03 });
  public Voice Vibraphone() => Recorded(11);
  public Voice MusicBox() => new(10, 0, new Sampled(font, 10) { Sustain = _ => 6 });
  public Voice Glockenspiel(double shade = 5000) => new(9, 0, new Sampled(font, 9) { Shade = shade });
  /// <summary>Wooden bars without the pipes below them: dry, and gone at once.</summary>
  public Voice Xylophone(double shade = 3500) => new(13, 0, new Sampled(font, 13) { Shade = shade });
  public Voice SteelPan() => new(114, 0, new Sampled(font, 114) { Shade = 4200 });
  /// <summary>The marimba again, with its bars under water: they can bend.</summary>
  public Voice Drops() => new(12, 0, new Sampled(font, 12) { Glide = 0.1 });
  public Voice ChurchBell() => new(14, 8, new Sampled(font, 14, 8) { Shade = 2500 });

  // Bows. Each recording of the font goes round and round over a single trembling of somebody's finger, and most of those
  // tremble so much that a long note sounds like a machine: only the calmest ones are used, a bit further from home.
  /// <param name="shade">Frequency above which it is kept back: low for somebody at the end of the room, high for a rough one.</param>
  public Voice Fiddle(double shade = 5200) => new(110, 0, new Sampled(font, 40) {
    Ties = true, Tremble = 0.3, Whim = 1.5, Swell = 0.34, Bloom = 0.6, Early = 0.05, Shade = shade, Glide = 0.11, Slim = 2,
    Borrow = key => key switch { 59 => 58, 60 or 61 => 62, 65 or 66 or 67 => 64, 72 or 73 or 74 => 71, _ => key },
  });
  public Voice Viola(double shade = 4200, double tremble = 0.35) => new(41, 0, new Sampled(font, 41) {
    Ties = true, Tremble = tremble, Whim = 1.6, Swell = 0.42, Bloom = 0.7, Early = 0.08, Shade = shade, Glide = 0.13,
    Borrow = key => key switch { 54 or 55 => 53, 56 => 57, 63 or 64 => 62, >= 65 and < 69 => 69, 78 or 79 or 80 => 77, _ => key },
  });
  /// <summary>The cello again, with a hand that never lifts its fingers from the string.</summary>
  public Voice LowGlide() => new(42, 0, new Sampled(font, 42) {
    Ties = true, Tremble = 0.8, Whim = 1, Swell = 0.25, Bloom = 0.5, Early = 0.07, Shade = 3600, Glide = 0.7, Borrow = key => key is >= 49 and < 56 ? 51 : key,
  });
  public Voice Contrabass(double shade = 1800) => new(43, 0, new Sampled(font, 43) { Ties = true, Whim = 0.8, Swell = 0.2, Bloom = 0.4, Early = 0.08, Shade = shade, Glide = 0.2 });

  // Breath.
  public Voice Shakuhachi() => new(77, 0, new Sampled(font, 77) { Ties = true, Tremble = 1.2, Whim = 1.3, Swell = 0.35, Bloom = 0.5, Early = 0.05, Glide = 0.16 });
  public Voice Recorder() => new(74, 0, new Sampled(font, 74) { Ties = true, Tremble = 0.5, Whim = 0.8, Breath = 0.02, Swell = 0.16, Bloom = 0.3, Early = 0.025, Shade = 5500 });
  public Voice PanFlute() => new(75, 0, new Sampled(font, 75) { Tremble = 0.5, Whim = 1.4, Breath = 0.09, Swell = 0.4, Bloom = 0.65, Early = 0.045, Shade = 5000 });
  public Voice Ocarina() => new(79, 0, new Sampled(font, 79) { Ties = true, Tremble = 0.6, Whim = 1.3, Breath = 0.06, Swell = 0.36, Bloom = 0.55, Early = 0.03, Glide = 0.09 });
  public Voice Whistle() => new(78, 0, new Sampled(font, 78) { Ties = true, Tremble = 0.8, Whim = 1.3, Swell = 0.35, Early = 0.05, Glide = 0.12 });
  public Voice Oboe() => new(68, 0, new Sampled(font, 68) {
    Ties = true, Tremble = 0.7, Whim = 1.4, Breath = 0.02, Swell = 0.4, Bloom = 0.65, Early = 0.03, Shade = 2900,
    // From E5 on it was another reed, and maybe another oboe.
    Borrow = key => key is >= 76 and < 80 ? 74 : key,
  });
  public Voice Clarinet() => new(71, 0, new Sampled(font, 71) { Ties = true, Tremble = 0.3, Whim = 1.1, Breath = 0.015, Swell = 0.25, Bloom = 0.6, Early = 0.02, Shade = 4200, Glide = 0.14 });
  /// <summary>A short pipe with a wide reed and a lot of air: the clarinet again, on its low notes and from behind a scarf.</summary>
  public Voice ReedPipe() => new(71, 0, new Sampled(font, 71) { Ties = true, Tremble = 1.3, Whim = 1.6, Breath = 0.05, Swell = 0.4, Bloom = 0.8, Early = 0.04, Shade = 1900, Glide = 0.17 });
  public Voice Bassoon() => new(70, 0, new Sampled(font, 70) { Ties = true, Tremble = 0.4, Whim = 1, Breath = 0.012, Swell = 0.2, Bloom = 0.5, Early = 0.025, Shade = 3600, Glide = 0.14 });
  public Voice Trumpets(double shade = 2600) => new(56, 0, new Sampled(font, 56) { Ties = true, Tremble = 0.4, Whim = 0.8, Breath = 0.01, Swell = 0.2, Bloom = 0.85, Early = 0.02, Shade = shade });
  public Voice Trombones(double shade = 2200) => new(57, 0, new Sampled(font, 57) { Ties = true, Whim = 0.8, Breath = 0.01, Swell = 0.2, Bloom = 0.85, Early = 0.04, Shade = shade, Glide = 0.24 });
  public Voice Tuba() => new(58, 0, new Sampled(font, 58) { Ties = true, Whim = 0.8, Swell = 0.15, Bloom = 0.6, Early = 0.05, Glide = 0.3 });
  /// <summary>A small organ that somebody pumps with their feet.</summary>
  public Voice ReedOrgan(double shade = 2800) => new(20, 0, new Sampled(font, 20) { Swell = 0.12, Whim = 0.7, Early = 0.02, Shade = shade });

  // Voices. All of them are the same choir, which says "ah": how far their mouths are open is up to the muffler.
  public Voice Choir(double shade = 2600) => new(52, 0, new Sampled(font, 52) { Crowd = 2, Swell = 0.2, Whim = 0.8, Shade = shade, Slim = 3, Early = 0.13, Glide = 0.2 });
  /// <summary>Mouths closed.</summary>
  public Voice Hum() => new(53, 0, new Sampled(font, 52) { Ties = true, Crowd = 3, Swell = 0.25, Whim = 1.2, Muffle = 700, Early = 0.13, Glide = 0.2 });
  /// <summary>Half open: "ooh".</summary>
  public Voice Oohs() => new(53, 0, new Sampled(font, 52) { Ties = true, Crowd = 3, Swell = 0.35, Whim = 1.3, Muffle = 1250, Slim = 1, Early = 0.13, Glide = 0.2 });

  // What comes with the ice. Whoever is cold trembles; the cold itself doesn't. It leans on things instead.
  /// <summary>All the low strings there are, close to the bridge, where there is more edge than body.</summary>
  public Voice LowStrings(double shade = 2200, double lean = 0) => new(48, 50, new Sampled(font, 48, 50) { Swell = 0.1, Lean = lean, Bloom = lean, Air = 2, Slim = 1, Shade = shade, Early = 0.13 });
  public Voice ColdViolins(double shade = 4200) => new(48, 20, new Sampled(font, 48, 20) { Swell = 0.1, Lean = 0.6, Bloom = 0.7, Whim = 0.5, Shade = shade, Slim = 4, Early = 0.13 });
  /// <summary>The horns again, with a lot of breath and all of it for a single note.</summary>
  public Voice ColdHorns() => new(60, 0, new Sampled(font, 60) { Ties = true, Whim = 0.7, Breath = 0.006, Swell = 0.2, Lean = 0.6, Bloom = 0.9, Early = 0.05, Slim = 2 });
  /// <summary>A whole row of brass that pushes something heavy.</summary>
  public Voice Brass(double shade = 1900) => new(61, 0, new Sampled(font, 61) { Ties = true, Whim = 0.6, Swell = 0.15, Lean = 0.8, Bloom = 0.85, Shade = shade, Slim = 1, Early = 0.05 });
  /// <summary>Two bassoons, and the big one that stands on the floor.</summary>
  public Voice LowReeds(double shade = 2200) => new(70, 0, new Sampled(font, 70) { Ties = true, Crowd = 2, Tremble = 0.1, Whim = 1.2, Breath = 0.015, Swell = 0.15, Lean = 0.55, Bloom = 0.6, Early = 0.03, Shade = shade });
  /// <param name="seconds">How long it rings after a blow.</param>
  public Voice Glass(double seconds = 11) => new(92, 0, new Glass(seconds));
  public Voice RubbedGlass() => new(92, 0, new RubbedGlass());

  // Drums, and whatever else makes noise.
  /// <summary>A big drum with a skin as wide as a table, lower or higher as the note is.</summary>
  public Voice BigDrum() => new(116, 8, new Sampled(font, 116, 8));
  public Voice Toms() => Recorded(117);
  /// <summary>The drums of an orchestra: a snare, cymbals, a triangle, castanets.</summary>
  public Voice Orchestra() => new(48, 128, new Sampled(font, 48, 128) { IsKit = true });
  public Voice Castanets() => new(115, 8, new Sampled(font, 115, 8) { Shade = 5000 });
  public Voice Brushes() => new(40, 128, new Sampled(font, 40, 128) { IsKit = true });
  /// <summary>Somebody far away with a drum on their belt.</summary>
  public Voice MarchingSnare() => new(56, 128, new Sampled(font, 56, 128) { IsKit = true });

  private Voice Recorded(int program) => new(program, 0, new Sampled(font, program));
}
