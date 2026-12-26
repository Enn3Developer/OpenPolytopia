namespace TuneForge.Score;

using TuneForge.Instruments;
using TuneForge.Kit;

/// <summary>What one musician plays, and from where.</summary>
/// <param name="name">Who it is, for people who read the score.</param>
/// <param name="voice">What it is played on.</param>
/// <param name="beatsPerBar">Beats in every bar.</param>
/// <param name="seat">Where the musician sits.</param>
/// <param name="level">How loud the part is while it plays, in LUFS. The whole tune is leveled again at the end.</param>
/// <param name="echo">How much of it goes to the room: 1 is as much as the instrument itself.</param>
public sealed class Part(string name, Voice voice, int beatsPerBar, Seat seat, double level, double echo) {
  private readonly List<Written> _notes = [];
  private readonly List<(double Beat, double Force)> _swell = [];

  public string Name => name;
  public Voice Voice => voice;
  public Seat Seat => seat;
  public double Level => level;
  public double Echo => echo;
  public IReadOnlyList<Written> Notes => _notes;

  public Role Role { get; init; } = Role.Harmony;
  /// <summary>How slowly chords are rolled, from the lowest note up: 1 is a hand that closes, 3 a thumb across the strings.</summary>
  public double Roll { get; init; } = 1;
  /// <summary>How much the first beats of a bar stand out.</summary>
  public double Pulse { get; init; } = 0.12;
  /// <summary>How many musicians play the same thing, each a little in their own way, sitting from one side to the other.</summary>
  public int Players { get; init; } = 1;
  /// <summary>
  /// Whether it holds long chords, like bows do: a note that two chords have in common isn't played again, and the sound
  /// swells while it lasts instead of from one note to the next.
  /// </summary>
  public bool Holds { get; init; }
  /// <summary>Whether its players are the two microphones of a single one: a piano is wider than whoever plays it.</summary>
  public bool IsWide { get; init; }
  /// <summary>How freely it plays, 1 being somebody who has the others to follow: from there on it takes its time, see <see cref="Performer"/>.</summary>
  public double Freedom { get; init; } = 1;
  /// <summary>How strong the notes of a chord are under the one on top, which is the one that sings.</summary>
  public double Under { get; init; } = 1;
  /// <summary>
  /// Beats for which notes ring on after their time, as under the pedal of a piano: never into the next chord, and never
  /// over one of their neighbors.
  /// </summary>
  public double Pedal { get; init; }
  /// <summary>Seconds that each of the quick notes before another one takes: less is a cut, more is a sigh.</summary>
  public double Grace { get; init; } = 0.07;
  /// <summary>
  /// Seconds that go by before whoever blows or bows has to start again, which happens after the first long note from there
  /// on; 0 for those who never have to, because they pluck or strike.
  /// </summary>
  public double Breath { get; init; }
  /// <summary>Whether its notes are part of the harmony; those of a drum are not.</summary>
  public bool IsPitched => Role != Role.Beat;

  /// <summary>
  /// Writes a line of music that starts on a bar, as described in <see cref="Notation"/>. The scale is only there for the runs.
  /// </summary>
  public Part Play(int bar, string line, double force = 1, string scale = "") {
    _notes.AddRange(Notation.Read(line, bar, beatsPerBar, scale).Select(n => n with { Force = n.Force * force }));
    return this;
  }

  /// <summary>
  /// Breaks chords into single notes. A pattern such as <c>1 3 4 5 4 3</c> says which note of the chord comes at each step,
  /// counting from the lowest; <c>.</c> is a rest and several digits are played together, from the lowest up or, after a
  /// <c>^</c>, from the highest down. Notes ring until their string is needed again or the chord changes, or for one more bar
  /// after a <c>~</c>. With more than one pattern, separated by <c>|</c>, they take turns.
  /// </summary>
  public Part Pick(int bar, int stepsPerBeat, string patterns, string chords, double force = 1) {
    var turns = patterns.Split('|', StringSplitOptions.TrimEntries)
      .Select(p => p.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray();
    var beat = (double)(bar - 1) * beatsPerBar;
    var count = 0;
    foreach (var chord in chords.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
      var strings = chord.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Notation.Pitch).ToArray();
      var steps = turns[count++ % turns.Length];
      for (var i = 0; i < steps.Length; i++) {
        var strength = steps[i].Contains('!') ? 1.2 : steps[i].Contains('?') ? 0.75 : 1;
        foreach (var digit in steps[i].Where(char.IsDigit)) {
          var next = Array.FindIndex(steps, i + 1, s => s.Contains(digit));
          var length = (next < 0 ? steps.Length - i : next - i) / (double)stepsPerBeat;
          if (steps[i].Contains('~')) length += beatsPerBar;
          // The thumb is stronger than the fingers, and the last of them brings out the top of the chord.
          var finger = digit == '1' ? 1.06 : digit - '0' == strings.Length ? 0.95 : 0.84;
          var pitch = strings[Math.Min(digit - '1', strings.Length - 1)];
          _notes.Add(new Written(beat + ((double)i / stepsPerBeat), length, pitch, force * strength * finger) { IsUpstroke = steps[i].Contains('^') });
        }
      }
      beat += (double)steps.Length / stepsPerBeat;
    }
    return this;
  }

  /// <summary>
  /// Repeats a rhythm: every character of the pattern is a step, and those that have a stroke of their own are played.
  /// </summary>
  public Part Tap(int bar, int bars, int stepsPerBeat, string pattern, params (char Key, int Pitch, double Force)[] strokes) {
    var steps = pattern.Where(c => c is not (' ' or '|')).ToArray();
    for (var i = 0; i < bars * beatsPerBar * stepsPerBeat; i++) {
      foreach (var (key, pitch, force) in strokes) {
        if (steps[i % steps.Length] != key) continue;
        _notes.Add(new Written(((bar - 1) * beatsPerBar) + ((double)i / stepsPerBeat), 1.0 / stepsPerBeat, pitch, force));
      }
    }
    return this;
  }

  /// <summary>Writes how strong the part plays along the tune: from one bar to the next it changes little by little.</summary>
  public Part Swell(params (double Bar, double Force)[] points) {
    _swell.AddRange(points.Select(p => ((p.Bar - 1) * beatsPerBar, p.Force)));
    return this;
  }

  public double SwellAt(double beat) {
    if (_swell.Count == 0) return 0.7;
    if (beat <= _swell[0].Beat) return _swell[0].Force;
    for (var i = 1; i < _swell.Count; i++) {
      var (from, to) = (_swell[i - 1], _swell[i]);
      if (beat > to.Beat) continue;
      return from.Force + ((to.Force - from.Force) * (beat - from.Beat) / Math.Max(1e-6, to.Beat - from.Beat));
    }
    return _swell[^1].Force;
  }
}
