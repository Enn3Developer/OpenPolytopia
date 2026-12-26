namespace TuneForge.Instruments;

using TuneForge.Kit;

/// <summary>
/// An instrument that somebody recorded, played from a <see cref="SoundFont"/>: every note is one of its recordings, or
/// more than one together, at the right height and with the right touch.
/// </summary>
/// <param name="font">Where the recordings are.</param>
/// <param name="program">Which instrument, by its General MIDI number.</param>
/// <param name="bank">128 for the drums, where every note is a different one.</param>
public sealed class Sampled(SoundFont font, int program, int bank = 0) : Instrument {
  private const int BLOCK = 16;
  private const double SILENT = 96;

  /// <summary>Whether notes that touch are played in one breath or in one bow, without starting each of them again.</summary>
  public bool Ties { get; init; }
  /// <summary>
  /// How much long notes tremble after a while, 1 being a quiet player: a little in height, more in strength and color.
  /// </summary>
  public double Tremble { get; init; }
  /// <summary>
  /// How much the height, the trembling and the strength of a note wander while it lasts, 1 being somebody who has other things
  /// on their mind. The recordings go round and round, and without it one hears that they do.
  /// </summary>
  public double Whim { get; init; }
  /// <summary>How much of the air that goes through it is heard as air, for whatever is blown.</summary>
  public double Breath { get; init; }
  /// <summary>
  /// How many people play or sing every note, each a bit early or late, a bit high or low, and in a voice of their own. A few
  /// of them hide what a single recording can't: that it is always the same one.
  /// </summary>
  public int Crowd { get; init; } = 1;
  /// <summary>How much long notes swell and ease off.</summary>
  public double Swell { get; init; }
  /// <summary>
  /// How much a note leans forward: it starts held back, is the strongest when it's almost over, and lets go. At 1 it becomes
  /// three times as strong on the way, and with <see cref="Bloom"/> as much brighter.
  /// </summary>
  public double Lean { get; init; }
  /// <summary>How much brighter strong notes are than soft ones, from 0 to 1, as when more air goes through a flute.</summary>
  public double Bloom { get; init; }
  /// <summary>Seconds that a note starts ahead of its time, for instruments that take a while to be heard.</summary>
  public double Early { get; init; }
  /// <summary>Seconds that it takes to slide from a height to another: a finger that slips, or a string that is pushed on purpose.</summary>
  public double Glide { get; init; } = 0.12;
  /// <summary>Whether every note is a different drum, instead of a different height.</summary>
  public bool IsKit { get; init; }
  /// <summary>
  /// Which note's recordings to use for a note. Those of a font come from different days and players: some don't sound like
  /// their neighbors at all, and it is better to stretch a good one a bit further.
  /// </summary>
  public Func<int, int>? Borrow { get; init; }
  /// <summary>Frequency above which the sound is rounded off, in hertz; 0 to leave it as it was recorded.</summary>
  public double Shade { get; init; }
  /// <summary>Frequency above which hardly anything gets through, in hertz: a closed mouth, a hand over a bell; 0 for nothing.</summary>
  public double Muffle { get; init; }
  /// <summary>Decibels added above 2000 Hz: what one hears of an instrument from up close.</summary>
  public double Air { get; init; }
  /// <summary>Decibels taken away from the low middle, around 280 Hz, where everybody plays and long chords turn into wool.</summary>
  public double Slim { get; init; }
  /// <summary>
  /// How much the sound is pushed until it bends, which gives low notes some overtones: small speakers can't play the notes
  /// themselves, and the ear works them out from those.
  /// </summary>
  public double Push { get; init; }
  /// <summary>
  /// Decibels that a note gets back while it dies, for those that were recorded in a dry room and run out of breath before
  /// their time.
  /// </summary>
  public Func<int, double>? Sustain { get; init; }
  /// <summary>
  /// How much sooner the overtones of a string die than the string itself, 1 being silk. Some recordings are over in a moment and
  /// go on as a few turns of the string, always the same ones: without this, all that is left of a long note is a buzzer.
  /// </summary>
  public double Mellow { get; init; }
  /// <summary>
  /// Seconds after which a string that somebody puts a finger on is silent, when the recording takes its time instead; 0 to leave
  /// it at that. A string is also stopped by whoever plucks it again, or pushes it a tone up or down from there.
  /// </summary>
  public double Hush { get; init; }
  /// <summary>Which of two microphones to listen to, for what was recorded with a pair: -1 the left one, 1 the right one.</summary>
  public int Side { get; init; } = -1;

  /// <summary>Two musicians are enough: the recordings have as many as they need.</summary>
  public override int MostPlayers => 2;

  public override Instrument Seated(int index, int players) =>
    new Sampled(font, program, bank) {
      Ties = Ties, Tremble = Tremble, Swell = Swell, Lean = Lean, Bloom = Bloom, Early = Early, IsKit = IsKit, Borrow = Borrow, Shade = Shade, Slim = Slim,
      Push = Push, Air = Air, Sustain = Sustain, Glide = Glide, Whim = Whim, Breath = Breath, Crowd = Crowd, Muffle = Muffle, Mellow = Mellow, Hush = Hush, Side = index * 2 < players ? -1 : 1,
    };

  public override void Play(IReadOnlyList<Note> notes, float[] buffer, bool loops, Dice dice) {
    var regions = font.Find(bank, program);
    var ordered = notes.OrderBy(n => n.Start).ToArray();
    if (Hush > 0) ordered = Hushed(ordered);
    var repeats = new Dictionary<int, int>();
    var levels = Levels(regions, ordered);
    var voices = new List<(Region Region, Note Note, int Key, int Force, bool IsTied, double Leaves, double Level, Dice Dice)>();
    for (var i = 0; i < ordered.Length; i++) {
      var note = ordered[i];
      var key = (int)Math.Round(note.Pitch);
      var force = Math.Clamp((int)Math.Round(22 + (100 * note.Force)), 1, 127);
      var isTied = Ties && i > 0 && note.Start - (ordered[i - 1].Start + ordered[i - 1].Length) < 0.05;
      var isLeft = Ties && i + 1 < ordered.Length && ordered[i + 1].Start - (note.Start + note.Length) < 0.05;
      // The same note over and over would be the same recording over and over: every now and then its neighbor lends its own.
      var again = repeats[key] = repeats.GetValueOrDefault(key) + 1;
      var asked = Borrow?.Invoke(key) ?? key;
      if (!IsKit && Borrow == null && again % 3 == 2) asked += dice.Next() < 0.5 ? 1 : -1;
      if (!regions.Any(r => r.Suits(asked, force))) asked = Closest(regions, key);
      if (!isTied) note = note with { Start = note.Start - Early, Length = note.Length + Early };
      foreach (var region in regions.Where(r => r.Suits(asked, force) && IsHeard(r)))
        voices.Add((region, note, key, force, isTied, isLeft ? 0.09 : 0, levels.GetValueOrDefault(key, 1), dice.Branch(voices.Count)));
      for (var other = 1; other < Crowd; other++) {
        // They are used to each other, but not that much.
        var (late, high, own) = (dice.Bell(0.03), dice.Bell(0.075), asked + ((other + 1) / 2 * (other % 2 == 0 ? 1 : -1)));
        if (!regions.Any(r => r.Suits(own, force))) own = asked;
        foreach (var region in regions.Where(r => r.Suits(own, force) && IsHeard(r)))
          voices.Add((region, note with { Start = note.Start + late, Pitch = note.Pitch + high }, key, force, isTied, isLeft ? 0.09 : 0, levels.GetValueOrDefault(key, 1), dice.Branch(voices.Count)));
      }
    }
    var sounds = new float[voices.Count][];
    Parallel.For(0, voices.Count, i => {
      var v = voices[i];
      sounds[i] = Sing(v.Region, v.Note, v.Key, v.Force, v.IsTied, v.Leaves, v.Dice);
    });
    for (var i = 0; i < voices.Count; i++) Sound.Add(buffer, sounds[i], Sound.Samples(voices[i].Note.Start), voices[i].Level, loops);
    if (Shade > 0) Sound.Pass(buffer, loops, Filter.HighShelf(Shade, -10).Next);
    if (Muffle > 0) Sound.Pass(buffer, loops, Filter.LowPass(Muffle, 0.6).Next);
    if (Air > 0) Sound.Pass(buffer, loops, Filter.HighShelf(2000, Air).Next);
    if (Slim > 0) Sound.Pass(buffer, loops, Filter.Peak(280, 0.7, -Slim).Next);
    if (Push > 0) Bend(buffer, loops);
  }

  /// <summary>Lets every note go as soon as its string is needed again, by itself or by a neighbor.</summary>
  private static Note[] Hushed(Note[] notes) => [.. notes.Select((note, i) => {
    const double together = 0.03;
    var end = note.Start + note.Length;
    var next = Array.FindIndex(notes, i + 1, n => n.Start < end && n.Start > note.Start + together && Math.Abs(n.Pitch - note.Pitch) < 2.5);
    return next < 0 ? note : note with { Length = Math.Max(0.05, notes[next].Start + 0.01 - note.Start) };
  })];

  /// <summary>
  /// The recordings of a font are not equally loud, and a player who hits one string twice as hard as the next sounds like a
  /// machine. This listens to every note that is needed and works out how much to correct it.
  /// </summary>
  private Dictionary<int, double> Levels(IReadOnlyList<Region> regions, Note[] notes) {
    const int touch = 82;
    if (IsKit) return [];
    var keys = notes.Select(n => (int)Math.Round(n.Pitch)).Distinct().ToArray();
    var heard = keys.AsParallel().Select(key => {
      var asked = Borrow?.Invoke(key) ?? key;
      if (!regions.Any(r => r.Suits(asked, touch))) asked = Closest(regions, key);
      var sound = new float[Sound.Samples(0.7)];
      foreach (var region in regions.Where(r => r.Suits(asked, touch) && IsHeard(r)))
        Sound.Add(sound, Sing(region, new Note(0, 0.7, key, 0.6), key, touch, false, 0, new Dice(1)), 0, 1, loops: false);
      return (Key: key, Level: Loudness.Measure(false, sound, sound));
    }).ToArray();
    var usual = heard.Average(h => h.Level);
    return heard.ToDictionary(h => h.Key, h => Sound.FromDecibels(Math.Clamp((usual - h.Level) * 0.8, -8, 8)));
  }

  private void Bend(float[] buffer, bool loops) {
    // The loudest notes reach about 1, wherever the recordings were leveled.
    var tall = 1 / Math.Max(1e-6, buffer.Where((_, i) => i % 7 == 0).Select(Math.Abs).Order().ElementAt((int)(buffer.Length / 7 * 0.995)));
    var (deep, settle, high) = (Filter.HighPass(52, 0.75), Filter.HighPass(70), Filter.LowPass(2500));
    var (wood, finger) = (Filter.Peak(230, 0.7, 3.5), Filter.Peak(850, 0.6, 9));
    Sound.Pass(buffer, loops, x => {
      x = deep.Next(x) * tall;
      var bent = Math.Tanh((x * 1.7) + 0.6) - Math.Tanh(0.6);
      return finger.Next(wood.Next(x + (Push * high.Next(settle.Next(bent - x)))));
    });
  }

  private bool IsHeard(Region region) => region.Values[Region.PAN] is var pan && (Math.Abs(pan) < 250 || Math.Sign(pan) == Side);

  private static int Closest(IReadOnlyList<Region> regions, int key) {
    var region = regions.MinBy(r => key < r.LowKey ? r.LowKey - key : key > r.HighKey ? key - r.HighKey : 0)!;
    return Math.Clamp(key, region.LowKey, region.HighKey);
  }

  private float[] Sing(Region region, Note note, int key, int force, bool isTied, double leaves, Dice dice) {
    var settings = region.For(key, force);
    if (Hush > 0) settings[Region.VOLUME + 5] = Math.Min(settings[Region.VOLUME + 5], (int)(1200 * Math.Log2(Hush)));
    var sound = region.Sound;
    var (start, end) = (settings[Region.START] + (settings[Region.START_FAR] << 15), sound.Wave.Length + settings[Region.END] + (settings[Region.END_FAR] << 15));
    var loopStart = sound.LoopStart + settings[Region.LOOP_START] + (settings[Region.LOOP_START_FAR] << 15);
    var loopEnd = sound.LoopEnd + settings[Region.LOOP_END] + (settings[Region.LOOP_END_FAR] << 15);
    end = Math.Clamp(end, 1, sound.Wave.Length);
    var mode = settings[Region.LOOPS] & 3;
    var repeats = mode is 1 or 3 && loopEnd - loopStart > 8 && loopStart >= 0 && loopEnd <= sound.Wave.Length;

    var root = settings[Region.ROOT] >= 0 ? settings[Region.ROOT] : sound.Pitch;
    var played = settings[Region.FIXED_KEY] >= 0 ? settings[Region.FIXED_KEY] : key;
    var cents = ((played - root) * settings[Region.SCALE]) + (settings[Region.COARSE_TUNE] * 100) + settings[Region.FINE_TUNE] + sound.Cents
      + ((note.Pitch - key) * 100) + dice.Bell(2.5);
    var speed = (double)sound.Rate / Sound.RATE;

    var volume = new Shape(settings, Region.VOLUME, key, note.Length);
    var shape = new Shape(settings, Region.SHAPE, key, note.Length);
    var (wobble, vibrato) = (new Wave(settings, Region.WOBBLE_DELAY), new Wave(settings, Region.VIBRATO_DELAY));
    var (tremor, turn, pace, depth) = (new Smoother(2.5), dice.Next(), 4.7 + dice.Spread(0.4), Tremble * (0.7 + (0.6 * dice.Next())));
    var (calm, dull) = (0.35 + dice.Spread(0.12), 0.0);
    var (height, temper) = (new Drift(1.3, dice), new Drift(0.7, dice));
    var air = Breath > 0 ? Filter.Band(Math.Clamp(Sound.Hertz(note.Pitch) * 4, 1400, 3600), 0.5) : null;

    var release = leaves > 0 ? leaves : Math.Min(volume.Release, 6);
    var length = Sound.Samples(note.Length + release + 0.01);
    var result = new float[length];
    // A tied note comes in when its recording has already got over its first moments.
    var skip = isTied ? Math.Min(0.075 * sound.Rate, repeats ? loopStart * 0.8 : end * 0.1) : 0;
    var at = start + skip;
    var isOpen = settings[Region.CUTOFF] >= 13500 && settings[Region.SHAPE_TO_CUTOFF] >= 0 && settings[Region.WOBBLE_TO_CUTOFF] == 0
      && settings[Region.RESONANCE] <= 0;
    var filter = new Dimmer();
    var kept = Sustain?.Invoke(key) ?? 0;
    var loudness = Math.Pow(10, -Math.Max(0, settings[Region.ATTENUATION]) / 200.0);
    var (gain, ratio) = (0.0, 1.0);
    // What is lost grows with the time and with the square of the frequency, as in a real string; high strings are thinner.
    var (silk, near, far) = (Mellow > 0 ? 1400 / Mellow * Math.Pow(Sound.Hertz(note.Pitch) / 440, 0.4) : 0, 0.0, 0.0);
    for (var i = 0; i < length; i += BLOCK) {
      var t = (double)i / Sound.RATE;
      var (level, move) = (volume.Decibels(t), shape.Height(t));
      if (t > note.Length && level >= SILENT) return result[..i];
      var (slow, fast) = (wobble.At(t), vibrato.At(t));
      var settled = Math.Clamp((t - calm) / 0.8, 0, 1) * Math.Clamp((note.Length - 0.5) / 0.7, 0, 1);
      var (up, much) = Whim > 0 ? (height.Next() * Whim, temper.Next() * Whim) : (0, 0);
      turn += (pace + (0.8 * settled)) * (1 + (0.09 * much)) * BLOCK / Sound.RATE;
      var shake = depth * settled * Math.Max(0, 1 + (0.45 * much)) * Math.Sin(2 * Math.PI * turn);
      var bend = cents + (slow * settings[Region.WOBBLE_TO_PITCH]) + (fast * settings[Region.VIBRATO_TO_PITCH])
        + (move * settings[Region.SHAPE_TO_PITCH]) + (shake * 4.5) + (100 * SlidAt(note, t)) + (3.5 * up);
      ratio = speed * Math.Pow(2, bend / 1200);
      if (!isOpen) filter.Turn(settings[Region.CUTOFF] + (move * settings[Region.SHAPE_TO_CUTOFF]) + (slow * settings[Region.WOBBLE_TO_CUTOFF]),
        settings[Region.RESONANCE] / 10.0);

      var along = Math.Clamp(t / Math.Max(note.Length, 0.05), 0, 1);
      var breath = 1 + (Swell * settled * ((Math.Sin(Math.PI * Math.Min(1, along * 1.1)) * 0.8) - 0.4)) + (Swell * tremor.Next(dice.Spread(1)) * 6)
        + (shake * 0.10) + (0.06 * (up + much));
      if (Lean > 0) breath *= 1 + (Lean * Math.Clamp((note.Length - 0.25) / 0.6, 0, 1) * LeaningAt(along));
      var target = loudness * Math.Pow(10, -(level + (slow * settings[Region.WOBBLE_TO_VOLUME] / 10.0)) / 20) * breath;
      if (kept > 0 && Math.Clamp((t - 0.2) / 0.9, 0, 1) is var back) target *= Sound.FromDecibels(kept * back * back * (3 - (2 * back)));
      if (level >= SILENT) target = 0;
      if (isTied) target *= t < 0.045 ? 0.5 - (0.5 * Math.Cos(Math.PI * t / 0.045)) : 1;
      if (leaves > 0 && t > note.Length) target *= Math.Max(0, 0.5 + (0.5 * Math.Cos(Math.PI * Math.Min(1, (t - note.Length) / leaves))));
      if (i == 0 && level < SILENT && !isTied) gain = target;
      // The more air, or the more bow, the further the color opens.
      var strength = Math.Clamp(note.Force * breath * Math.Min(1, t / 0.12), 0, 1.2);
      var open = 1 - Math.Exp(-2 * Math.PI * (700 + (6500 * Math.Pow(strength, 1.6))) / Sound.RATE);

      var passes = Mellow > 0 ? 1 - Math.Exp(-2 * Math.PI * Math.Min(16000, silk / Math.Sqrt(Math.Max(t, 1e-4))) / Sound.RATE) : 1;

      if (repeats && mode == 3 && t >= note.Length) {
        // Some recordings go round only while the key is down, and end the way they really did.
        repeats = false;
        if (at >= loopEnd) at = loopStart + ((at - loopStart) % (loopEnd - loopStart));
      }
      for (var k = 0; k < BLOCK && i + k < length; k++) {
        if (!repeats && at >= end) return Ended(result[..(i + k)]);
        var value = Interpolator.Read(sound.Wave, at, ratio, loopStart, repeats ? loopEnd : 0);
        if (!isOpen) value = filter.Next(value);
        if (air != null) value += air.Next(dice.Spread(1)) * Breath * (0.5 + Math.Max(0, 0.4 - t));
        if (Mellow > 0) {
          near += (value - near) * passes;
          far += (near - far) * passes;
          value = far;
        }
        dull += (value - dull) * open;
        result[i + k] = (float)((value + ((dull - value) * Bloom)) * (gain + ((target - gain) * (k + 1) / BLOCK)));
        at += ratio;
      }
      gain = target;
    }
    return Ended(result);

    static float[] Ended(float[] sound) {
      Sound.FadeOut(sound, 0.01);
      return sound;
    }
  }

  /// <summary>From minus a half to a half and most of the way back.</summary>
  private static double LeaningAt(double along) {
    const double top = 0.72;
    var part = along < top ? along / top : (along - top) / (1 - top);
    var smooth = part * part * (3 - (2 * part));
    return along < top ? smooth - 0.5 : 0.5 - (0.75 * smooth);
  }

  /// <summary>How many semitones away from its pitch a note is after some time.</summary>
  private double SlidAt(Note note, double t) {
    if (note.Bends.Count == 0) return 0;
    var height = note.Bends[0].Semitones;
    foreach (var (at, to) in note.Bends.Skip(1)) {
      var along = Math.Clamp((t - at) / Glide, 0, 1);
      height += (to - height) * along * along * (3 - (2 * along));
    }
    return height;
  }

  private static double Seconds(int timecents) => timecents <= -12000 ? 0 : Math.Pow(2, timecents / 1200.0);

  /// <summary>The way a note starts, settles and dies: wait, rise, hold, fall to a level, and leave when the key does.</summary>
  private sealed class Shape {
    private readonly double _wait, _rise, _hold, _fall, _sustain, _end;
    public double Release { get; }

    public Shape(int[] settings, int first, int key, double end) {
      _wait = Seconds(settings[first]);
      _rise = Seconds(settings[first + 1]);
      _hold = Seconds(settings[first + 2]) * Math.Pow(2, (60 - key) * settings[first + 6] / 1200.0);
      _fall = Seconds(settings[first + 3]) * Math.Pow(2, (60 - key) * settings[first + 7] / 1200.0);
      _sustain = settings[first + 4] / 10.0;
      // Fonts like to stop some of their sounds at once, which is heard as a click.
      Release = Math.Max(0.06, Seconds(settings[first + 5]));
      _end = end;
    }

    /// <summary>For the volume: how many decibels are missing.</summary>
    public double Decibels(double t) {
      var level = Held(Math.Min(t, _end));
      return t <= _end ? level : level + ((t - _end) / Release * SILENT);

      double Held(double at) {
        at -= _wait;
        if (at < 0) return SILENT;
        if (at < _rise) return -20 * Math.Log10(Math.Max(at / _rise, 1e-5));
        at -= _rise + _hold;
        return at < 0 ? 0 : Math.Min(Math.Clamp(_sustain, 0, SILENT), _fall <= 0 ? SILENT : at / _fall * SILENT);
      }
    }

    /// <summary>For everything else: from 0 to 1.</summary>
    public double Height(double t) {
      var height = Held(Math.Min(t, _end));
      return t <= _end ? height : Math.Max(0, height - ((t - _end) / Release));

      double Held(double at) {
        at -= _wait;
        if (at < 0) return 0;
        // It rises quickly at first, then takes its time.
        if (at < _rise) return Math.Clamp(1 + (40.0 / 96 * Math.Log10(Math.Max(at / _rise, 1e-4))), 0, 1);
        at -= _rise + _hold;
        var floor = 1 - Math.Clamp(_sustain / 100, 0, 1);
        return at < 0 ? 1 : Math.Max(floor, _fall <= 0 ? floor : 1 - (at / _fall));
      }
    }
  }

  /// <summary>Wanders around zero, never far from it and never twice the same way.</summary>
  private sealed class Drift(double hertz, Dice dice) {
    private readonly double _keep = Math.Exp(-2 * Math.PI * hertz * BLOCK / Sound.RATE);
    private double _value = double.NaN;

    public double Next() {
      if (double.IsNaN(_value)) _value = dice.Bell(1);
      return _value = (_value * _keep) + (dice.Bell(1) * Math.Sqrt(1 - (_keep * _keep)));
    }
  }

  /// <summary>Goes up and down in straight lines, after a while.</summary>
  private sealed class Wave(int[] settings, int first) {
    private readonly double _wait = Seconds(settings[first]);
    private readonly double _hertz = 8.176 * Math.Pow(2, settings[first + 1] / 1200.0);

    public double At(double t) {
      if (t < _wait) return 0;
      var turn = (((t - _wait) * _hertz) + 0.25) % 1;
      return turn < 0.5 ? (4 * turn) - 1 : 3 - (4 * turn);
    }
  }

  /// <summary>The filter of the format: it takes brightness away, and can ring a bit at its edge.</summary>
  private sealed class Dimmer {
    private double _b0 = 1, _b1, _b2, _a1, _a2, _z1, _z2;
    private double _cutoff = double.NaN, _edge = double.NaN;

    public void Turn(double cutoff, double edge) {
      cutoff = Math.Clamp(cutoff, 1500, 13500);
      if (Math.Abs(cutoff - _cutoff) < 1 && edge == _edge) return;
      (_cutoff, _edge) = (cutoff, edge);
      var hertz = 8.176 * Math.Pow(2, cutoff / 1200);
      var q = Math.Pow(10, (Math.Clamp(edge, 0, 96) - 3.01) / 20);
      var w = 2 * Math.PI * Math.Min(hertz, Sound.RATE * 0.47) / Sound.RATE;
      var (sin, cos) = Math.SinCos(w);
      var alpha = sin / (2 * q);
      var scale = 1 / ((1 + alpha) * Math.Sqrt(Math.Max(1, q / 0.7071)));
      (_b0, _b1, _b2) = ((1 - cos) / 2 * scale, (1 - cos) * scale, (1 - cos) / 2 * scale);
      (_a1, _a2) = (-2 * cos / (1 + alpha), (1 - alpha) / (1 + alpha));
    }

    public double Next(double x) {
      var y = (_b0 * x) + _z1;
      _z1 = (_b1 * x) - (_a1 * y) + _z2;
      _z2 = (_b2 * x) - (_a2 * y);
      return y;
    }
  }

  /// <summary>Reads a recording between its samples, without inventing anything that was not there.</summary>
  private static class Interpolator {
    private const int REACH = 12;
    private const int FINE = 512;
    private static readonly float[] _bell = [.. Enumerable.Range(0, (REACH * FINE) + 2).Select(i => {
      var x = (double)i / FINE;
      if (x == 0) return 1f;
      if (x >= REACH) return 0f;
      var window = 0.42 + (0.5 * Math.Cos(Math.PI * x / REACH)) + (0.08 * Math.Cos(2 * Math.PI * x / REACH));
      return (float)(Math.Sin(Math.PI * x) / (Math.PI * x) * window);
    })];

    /// <param name="wave">The recording.</param>
    /// <param name="at">Where to read it; past the end of the loop, as if the loop was written down again and again.</param>
    /// <param name="ratio">How fast it goes by: above 1, what would become too high to be heard is left out.</param>
    /// <param name="loopStart">Where the loop starts.</param>
    /// <param name="loopEnd">Where it ends, or 0 if there is none.</param>
    public static double Read(float[] wave, double at, double ratio, int loopStart, int loopEnd) {
      var narrow = ratio > 1 ? 1 / ratio : 1;
      var reach = REACH / narrow;
      var (first, last) = ((int)Math.Ceiling(at - reach), (int)Math.Floor(at + reach));
      var sum = 0.0;
      for (var i = first; i <= last; i++) {
        var index = loopEnd > 0 && i >= loopEnd ? loopStart + ((i - loopStart) % (loopEnd - loopStart)) : i;
        if ((uint)index >= wave.Length) continue;
        var x = Math.Abs(at - i) * narrow * FINE;
        var whole = (int)x;
        if (whole >= REACH * FINE) continue;
        sum += wave[index] * (_bell[whole] + ((_bell[whole + 1] - _bell[whole]) * (x - whole)));
      }
      return sum * narrow;
    }
  }
}
