namespace TuneForge.Score;

using TuneForge.Instruments;
using TuneForge.Kit;

/// <summary>What a musician is there for: who carries the tune takes more liberties than who keeps the time.</summary>
public enum Role { Melody, Harmony, Bass, Beat }

/// <summary>
/// Plays a written part the way a person would. On paper every note is exact and just like the others; hands come in a few
/// thousandths of a second early or late, lean on the strong beats, grow towards the middle of a phrase and breathe at its
/// end. Chance decides the details, always in the same way for the same tune.
/// </summary>
public sealed class Performer(Part part, Tune tune, Clock clock, Dice dice) {
  private const double REST = 0.45;
  private const double SAME = 0.05;

  private readonly double _human = tune.Human;

  // Seconds of difference between the beat and the hand, and how far behind the beat the hand likes to stay.
  private readonly (double Loose, double Lag) _hand = part.Role switch {
    Role.Melody => (0.011, 0.012),
    Role.Harmony => (0.009, 0.002),
    Role.Bass => (0.006, 0.005),
    _ => (0.0045, 0),
  };

  /// <summary>Everything that is struck at once.</summary>
  private sealed record Stroke(double Beat, double End, Written[] Notes) {
    public double Pitch { get; } = Notes.Average(n => n.Pitch);
  }

  public List<Note> Play() {
    var strokes = (part.Holds ? Tie(part.Notes) : part.Notes).GroupBy(n => Math.Round(n.Beat, 4)).OrderBy(g => g.Key)
      .Select(g => new Stroke(g.Key, g.Max(n => n.Beat + n.Length), [.. g.OrderBy(n => n.Pitch)])).ToArray();
    var played = new List<Note>(part.Notes.Count);
    foreach (var phrase in Phrases(strokes)) PlayPhrase(phrase, played);
    return played;
  }

  private void PlayPhrase(Stroke[] phrase, List<Note> played) {
    var starts = phrase.Select((stroke, i) => StartOf(stroke) + Rubato(phrase, i)).ToArray();
    // Whatever comes before a note takes its time from the one that is ending.
    var leads = phrase.Select((stroke, i) => starts[i] - (part.Grace * stroke.Notes.Max(n => n.Graces.Count))).ToArray();
    var stops = Stops(starts);
    var (first, last) = (phrase[0].Beat, phrase[^1].Beat);
    var height = phrase.Average(s => s.Pitch);
    var arch = (part.Role == Role.Melody ? 0.17 : 0.09) * part.Freedom;
    // Not every phrase has its top in the same place.
    var top = 0.62 + dice.Spread(0.12);
    for (var i = 0; i < phrase.Length; i++) {
      var stroke = phrase[i];
      var along = last > first ? (stroke.Beat - first) / (last - first) : top;
      var bow = along < top ? Math.Sin(Math.PI / 2 * along / top) : Math.Cos(Math.PI / 2 * (along - top) / (1 - top));
      var lean = Math.Clamp((stroke.Pitch - height) * 0.012, -0.08, 0.10);
      var touch = 1 + (_human * ((arch * (bow - 0.6)) + lean + Math.Clamp(dice.Bell(0.085), -0.17, 0.17)));
      var roll = RollOf(stroke.Notes.Length);
      for (var n = 0; n < stroke.Notes.Length; n++) {
        var note = stroke.Notes[n];
        var force = note.Force * (n < stroke.Notes.Length - 1 ? part.Under : 1) * (part.Holds ? 0.7 : part.SwellAt(note.Beat)) * Accent(note.Beat) * touch * (1 + (_human * dice.Bell(0.035)));
        var start = starts[i] + (roll * (note.IsUpstroke ? stroke.Notes.Length - 1 - n : n));
        var end = EndOf(phrase, starts, leads, i, note);
        if (stops[i]) end = Math.Min(end, leads[i + 1] - Math.Min(0.13 + (0.06 * dice.Next()), (leads[i + 1] - starts[i]) * 0.35));
        for (var g = 0; g < note.Graces.Count; g++) {
          var early = part.Grace * (note.Graces.Count - g + dice.Spread(0.12 * _human));
          played.Add(new Note(start - early, part.Grace * 1.1, note.Graces[g], Math.Clamp(force * (0.7 + dice.Spread(0.06 * _human)), 0.03, 1)));
        }
        played.Add(new Note(start, Math.Max(0.05, end - start), note.Pitch, Math.Clamp(NeverTheSame(note.Pitch, force), 0.03, 1)) {
          Bends = [.. note.Bends.Select(b => (clock.Seconds(note.Beat + b.Beat) - clock.Seconds(note.Beat), b.Semitones))],
        });
      }
    }
  }

  private double _drift;

  private double StartOf(Stroke stroke) {
    // The hand wanders a little around the beat, and is back on it when a loop starts over.
    _drift = (_drift * 0.86) + dice.Bell(_hand.Loose * part.Freedom * 0.45);
    var edge = tune.Loops ? Math.Clamp(Math.Min(stroke.Beat, tune.Beats - stroke.Beat) / tune.BeatsPerBar, 0, 1) : 1;
    var off = (Math.Clamp(dice.Bell(_hand.Loose * 0.8), -0.016, 0.016) * part.Freedom) + (_drift * edge) + (_hand.Lag * part.Freedom);
    return clock.Seconds(stroke.Beat) + (_human * off);
  }

  /// <summary>
  /// Who plays freely runs towards the middle of a phrase and takes the time back at its end, and waits a moment before the
  /// notes that matter.
  /// </summary>
  private double Rubato(Stroke[] phrase, int i) {
    if (part.Freedom <= 1) return 0;
    var along = phrase.Length < 2 ? 0 : (phrase[i].Beat - phrase[0].Beat) / (phrase[^1].Beat - phrase[0].Beat);
    var wait = phrase[i].Notes.Max(n => n.Force) > 1.1 ? 0.016 : 0;
    return _human * (part.Freedom - 1) * ((0.030 * along * along * along) - (0.022 * Math.Sin(Math.PI * along)) + wait);
  }

  /// <summary>After which notes of a phrase there is no air left.</summary>
  private bool[] Stops(double[] starts) {
    const double brief = 0.4;
    var stops = new bool[starts.Length];
    var since = starts[0];
    for (var i = 0; part.Breath > 0 && i < starts.Length - 1; i++) {
      var (used, length) = (starts[i + 1] - since, starts[i + 1] - starts[i]);
      // Waiting for a good moment only works for a while.
      stops[i] = length >= brief && used > part.Breath * (length >= brief * 2 ? 0.75 : 1.2);
      if (stops[i]) since = starts[i + 1];
    }
    return stops;
  }

  /// <summary>Seconds between a note of a chord and the next, from the lowest one up.</summary>
  private double RollOf(int notes) =>
    notes < 2 ? 0 : _human * (0.008 + (0.017 * dice.Next())) * part.Roll * (notes < 4 ? 1.0 / (notes - 1) : 0.5);

  private double EndOf(Stroke[] phrase, double[] starts, double[] leads, int i, Written note) {
    var end = clock.Seconds(note.Beat + note.Length);
    // Nobody hurries away from the last chord.
    if (!tune.Loops && note.Beat + note.Length > tune.Beats - 0.6) return end + tune.Fermata;
    if (_human == 0) return end;
    if (part.Pedal > 0) return LiftOf(phrase, starts, i, note, end);
    if (part.Role != Role.Melody) return end + ((end - starts[i]) * Math.Clamp(dice.Bell(0.035), -0.08, 0.08) * _human);
    // The last note of a phrase leaves room for a breath.
    if (i == phrase.Length - 1) return end - (Math.Min(end - starts[i], 1.2) * (0.05 + (0.07 * dice.Next())));
    if (note.Beat + note.Length < phrase[i + 1].Beat - 1e-6) return end - (0.03 * dice.Next());
    // Inside of it the notes hold hands, except when the same one comes twice.
    var isRepeated = phrase[i + 1].Notes.Any(n => n.Pitch == note.Pitch);
    return leads[i + 1] + (isRepeated ? -(0.055 + (0.03 * dice.Next())) : 0.004 + (0.02 * dice.Next()));
  }

  /// <summary>
  /// When a foot lets go of a note: when the chord changes, or as soon as one of its neighbors is played. Leaps ring, steps
  /// would smear.
  /// </summary>
  private double LiftOf(Stroke[] phrase, double[] starts, int i, Written note, double end) {
    var lift = Math.Max(end, clock.Seconds(Math.Min(note.Beat + note.Length + part.Pedal, ChordEnd(note.Beat))));
    for (var next = i + 1; next < phrase.Length && starts[next] < lift; next++) {
      if (phrase[next].Notes.Any(n => Math.Abs(n.Pitch - note.Pitch) is 1 or 2)) return Math.Max(starts[i] + 0.05, starts[next] + 0.02);
    }
    return lift;
  }

  private double ChordEnd(double beat) => tune.Harmony.FirstOrDefault(c => c.Beat + c.Length > beat + 1e-6) is { } chord ? chord.Beat + chord.Length : tune.Beats;

  /// <summary>Joins the notes that go on from a chord to the next.</summary>
  private List<Written> Tie(IReadOnlyList<Written> notes) {
    var tied = new List<Written>();
    foreach (var note in notes.OrderBy(n => n.Beat)) {
      var last = tied.FindLastIndex(n => n.Pitch == note.Pitch);
      // Bows are not endless either: after four bars they start again.
      if (last >= 0 && Math.Abs(tied[last].Beat + tied[last].Length - note.Beat) < 1e-6 && tied[last].Length < tune.BeatsPerBar * 4)
        tied[last] = tied[last] with { Length = tied[last].Length + note.Length };
      else tied.Add(note);
    }
    return tied;
  }

  private readonly Dictionary<int, double> _before = [];

  private double NeverTheSame(int pitch, double force) {
    if (_human > 0 && _before.TryGetValue(pitch, out var before) && Math.Abs(force - before) < before * SAME)
      force = before * (force < before ? 1 - SAME - (0.04 * dice.Next()) : 1 + SAME + (0.04 * dice.Next()));
    return _before[pitch] = force;
  }

  private double Accent(double beat) {
    var inBar = beat % tune.BeatsPerBar;
    var isOnBeat = Math.Abs(inBar - Math.Round(inBar)) < 1e-6;
    var isHeavy = tune.Groups.Count > 0 ? tune.StartsGroup(inBar) : tune.BeatsPerBar == 4 && Math.Abs(inBar - 2) < 1e-6;
    var weight = inBar < 1e-6 ? 1 : !isOnBeat ? -1 : isHeavy ? 0.45 : -0.1;
    return 1 + (part.Pulse * weight);
  }

  /// <summary>
  /// A melody ends a phrase where it stops to breathe. Who accompanies thinks in groups of four bars instead.
  /// </summary>
  private IEnumerable<Stroke[]> Phrases(Stroke[] strokes) {
    var phrase = new List<Stroke>();
    foreach (var stroke in strokes) {
      if (phrase.Count > 0) {
        var isOver = part.Role == Role.Melody
          ? stroke.Beat - phrase[^1].End > REST || stroke.Beat - phrase[0].Beat >= tune.BeatsPerBar * 4
          : (int)(stroke.Beat / tune.BeatsPerBar / 4) != (int)(phrase[0].Beat / tune.BeatsPerBar / 4);
        if (isOver) {
          yield return [.. phrase];
          phrase.Clear();
        }
      }
      phrase.Add(stroke);
    }
    if (phrase.Count > 0) yield return [.. phrase];
  }
}
