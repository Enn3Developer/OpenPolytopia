namespace TuneForge.Score;

using TuneForge.Kit;

/// <summary>A piece of music: who plays what, and how fast.</summary>
/// <param name="title">What it is called.</param>
/// <param name="tempo">Beats in a minute.</param>
/// <param name="beatsPerBar">Beats in every bar.</param>
/// <param name="bars">Length of the piece.</param>
public sealed class Tune(string title, double tempo, int beatsPerBar, int bars) {
  private readonly List<Part> _parts = [];
  private readonly List<(double Beat, double Amount)> _breaths = [];
  private readonly List<(double Beat, double Speed)> _pace = [];
  private (double Beat, double Amount) _ending;

  public string Title => title;
  /// <summary>Name of its file: the title in lower case, with an underscore for every space and nothing else but letters.</summary>
  public string Name { get; } = string.Concat(title.ToLowerInvariant().Replace(' ', '_').Where(c => c == '_' || char.IsAsciiLetterOrDigit(c)));
  public double Tempo => tempo;
  public int BeatsPerBar => beatsPerBar;
  public int Bars => bars;
  public double Beats => bars * beatsPerBar;
  public IReadOnlyList<Part> Parts => _parts;
  public IReadOnlyList<(double Beat, double Amount)> Breaths => _breaths;
  public (double Beat, double Amount) Ending => _ending;

  /// <summary>Whether the end leads back to the beginning; if not, the music rings out for <see cref="Tail"/> seconds.</summary>
  public bool Loops { get; init; } = true;
  public double Tail { get; init; } = 3;
  /// <summary>Seconds that the last chord is held after its time is over, when the music doesn't loop.</summary>
  public double Fermata { get; init; } = 1;
  /// <summary>Seconds for the echoes of the room to fade away.</summary>
  public double Echo { get; init; } = 1.7;
  /// <summary>Loudness of the finished piece, in LUFS.</summary>
  public double Level { get; init; } = -20;
  /// <summary>Decibels added above 1000 Hz to a tune that would sound dull after the others, because it is played on low notes.</summary>
  public double Light { get; init; }
  /// <summary>
  /// How much a hand on the main fader evens out the whole: 0 leaves it as it was played, at 1 nothing would be louder than
  /// anything else. What stays behind a game for a whole evening can neither whisper nor shout.
  /// </summary>
  public double Even { get; init; }
  /// <summary>How late the notes between two beats come, as a part of a beat: a little of it makes the music sway.</summary>
  public double Lilt { get; init; } = 0.025;
  /// <summary>
  /// How the beats of a bar go together, when they aren't counted in twos: 2, 2, 3. The first of each group weighs a bit more.
  /// </summary>
  public IReadOnlyList<int> Groups { get; init; } = [];
  /// <summary>
  /// How late the second beat of every group of three comes, as a part of a beat: long, short, and one to land on. It's what
  /// makes a jig hop.
  /// </summary>
  public double Hop { get; init; }
  /// <summary>How much the tempo wanders by itself, going faster and slower without anybody noticing.</summary>
  public double Sway { get; init; } = 0.018;
  /// <summary>How human the performance is: 1 for people, 0 for a machine that plays what is written and nothing else.</summary>
  public double Human { get; set; } = 1;
  public uint Seed { get; init; } = 1;
  /// <summary>The chords behind the notes, for who reads the score and for <see cref="Proof"/>.</summary>
  public IReadOnlyList<Chord> Harmony { get; private set; } = [];

  public Part Add(Part part) {
    _parts.Add(part);
    return part;
  }

  public Tune Harmonize(string chords) {
    Harmony = [.. Chord.Read(chords, beatsPerBar)];
    if (Math.Abs(Harmony.Sum(c => c.Length) - Beats) > 1e-6)
      throw new FormatException($"{title} has {bars} bars, but its chords are {Harmony.Sum(c => c.Length) / beatsPerBar} bars long");
    return this;
  }

  /// <summary>Takes a breath: the music slows down a little just before a bar, and then goes on.</summary>
  public Tune Breathe(double amount, params int[] beforeBars) {
    _breaths.AddRange(beforeBars.Select(bar => ((double)(bar - 1) * beatsPerBar, amount)));
    return this;
  }

  /// <summary>Changes the speed along the tune, 1 being the one it is written in: from one bar to the next it goes there little by little.</summary>
  public Tune Hurry(params (double Bar, double Speed)[] points) {
    _pace.AddRange(points.Select(p => ((p.Bar - 1) * beatsPerBar, p.Speed)));
    return this;
  }

  public double SpeedAt(double beat) {
    if (_pace.Count == 0) return 1;
    var next = _pace.FindIndex(p => p.Beat > beat);
    if (next <= 0) return next < 0 ? _pace[^1].Speed : _pace[0].Speed;
    var (from, to) = (_pace[next - 1], _pace[next]);
    return from.Speed + ((to.Speed - from.Speed) * (beat - from.Beat) / (to.Beat - from.Beat));
  }

  /// <summary>Whether a group of beats starts here, counting from the beginning of the bar.</summary>
  public bool StartsGroup(double inBar) {
    var start = 0;
    foreach (var group in Groups) {
      if (Math.Abs(inBar - start) < 1e-6) return true;
      start += group;
    }
    return false;
  }

  /// <summary>Slows down from a bar to the end, as music does when it has said what it had to say.</summary>
  public Tune Settle(int fromBar, double amount) {
    _ending = ((double)(fromBar - 1) * beatsPerBar, amount);
    return this;
  }
}

/// <summary>Turns beats into seconds, following a tempo that breathes.</summary>
public sealed class Clock {
  private const int STEPS = 32;
  // Slow bows start before the beat: music that doesn't come from its own end needs a moment of silence for them.
  private const double SILENCE = 0.16;
  private readonly double[] _seconds;
  private readonly double _beats;
  private readonly double _beat;
  private readonly double _lilt;
  private readonly double _hop;
  private readonly double _lead;

  public double Length => _lead + _seconds[^1];

  public Clock(Tune tune) {
    _beats = tune.Beats;
    _beat = 60 / tune.Tempo;
    _lilt = tune.Lilt * tune.Human;
    _hop = tune.Hop * tune.Human;
    _lead = tune.Loops ? 0 : SILENCE;
    // The tempo wanders in three slow waves. They all start from zero and make whole turns, so that a loop ends exactly at
    // the speed it starts with.
    var dice = new Dice(tune.Seed + 5);
    (double Turns, double Size)[] waves = [
      (Math.Round(tune.Bars / 9.0) + 1, 0.5 + dice.Spread(0.1)), (Math.Round(tune.Bars / 4.6) + 1, 0.35 + dice.Spread(0.1)),
      (Math.Round(tune.Bars / 2.3) + 1, dice.Next() < 0.5 ? 0.2 : -0.2),
    ];
    _seconds = new double[((int)Math.Ceiling(_beats) * STEPS) + 1];
    for (var i = 1; i < _seconds.Length; i++) {
      var beat = (i - 0.5) / STEPS;
      var slower = tune.Human * tune.Sway * waves.Sum(w => w.Size * Math.Sin(2 * Math.PI * w.Turns * beat / _beats));
      foreach (var (at, amount) in tune.Breaths) {
        // The longest moment is right before the bar; the bar itself starts almost in time.
        var before = at - beat;
        if (tune.Loops && before < -_beats / 2) before += _beats;
        if (before > -0.8 && before < 6) slower += amount * tune.Human * (before >= 0 ? Math.Exp(-before / 1.3) : 1 + (before / 0.8));
      }
      var (end, much) = tune.Ending;
      if (much > 0 && beat > end) slower += much * tune.Human * Math.Pow((beat - end) / (_beats - end), 1.4);
      _seconds[i] = _seconds[i - 1] + (_beat * (1 + slower) / STEPS / tune.SpeedAt(beat));
    }
  }

  public double Seconds(double beat) {
    var part = beat - Math.Floor(beat);
    var ofThree = beat % 3;
    beat += _lilt * (part < 0.5 ? part * 2 : (1 - part) * 2);
    if (_hop > 0) beat += _hop * (ofThree < 1 ? ofThree : ofThree < 2 ? 1 - ((ofThree - 1) * 0.6) : 0.4 * (3 - ofThree));
    if (beat >= _beats) return Length + ((beat - _beats) * _beat);
    var at = Math.Max(0, beat) * STEPS;
    var whole = Math.Min((int)at, _seconds.Length - 2);
    return _lead + _seconds[whole] + ((_seconds[whole + 1] - _seconds[whole]) * (at - whole));
  }
}
