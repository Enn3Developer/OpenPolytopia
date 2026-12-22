namespace TuneForge.Score;

using System.Globalization;

/// <summary>A note as it is written: everything in beats, nothing about who plays it yet.</summary>
/// <param name="Beat">Where it starts, counting from the beginning of the tune.</param>
/// <param name="Length">How long it is held.</param>
/// <param name="Pitch">Height in semitones, 60 being the C in the middle of a piano.</param>
/// <param name="Force">How hard compared to the other notes of its line, around 1.</param>
public readonly record struct Written(double Beat, double Length, int Pitch, double Force);

/// <summary>
/// Reads music written as text. A line is made of bars, separated by <c>|</c>, and each bar of notes:
/// <code>F#4 A4/2 B4/2 E5 | D5*2 - | [D3 A3 F#4]*3</code>
/// A note lasts one beat, <c>*</c> and <c>/</c> make it longer or shorter, <c>-</c> is a rest, <c>_</c> holds the last note
/// some more, square brackets make a chord, a final <c>!</c> or <c>?</c> makes a note stronger or softer. A bar with the
/// wrong number of beats is a mistake, and the reader says so.
/// </summary>
public static class Notation {
  private const string LETTERS = "C D EF G A B";

  public static List<Written> Read(string line, int firstBar, int beatsPerBar) {
    var notes = new List<Written>();
    var bars = line.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    for (var bar = 0; bar < bars.Length; bar++) {
      var start = (double)(firstBar - 1 + bar) * beatsPerBar;
      var beat = 0.0;
      foreach (var word in Words(bars[bar])) {
        var (what, length, force) = Split(word);
        if (what == "_") {
          for (var i = notes.Count - 1; i >= 0 && Math.Abs(notes[i].Beat + notes[i].Length - start - beat) < 1e-6; i--)
            notes[i] = notes[i] with { Length = notes[i].Length + length };
        }
        else if (what != "-") {
          foreach (var name in what.Trim('[', ']').Split(' ', StringSplitOptions.RemoveEmptyEntries))
            notes.Add(new Written(start + beat, length, Pitch(name), force));
        }
        beat += length;
      }
      if (Math.Abs(beat - beatsPerBar) > 1e-6)
        throw new FormatException($"Bar {firstBar + bar} has {beat} beats instead of {beatsPerBar}: {bars[bar]}");
    }
    return notes;
  }

  /// <summary>Height of a note from its name: a letter, maybe a sharp or a flat, and the octave.</summary>
  public static int Pitch(string name) {
    var step = LETTERS.IndexOf(name[0]);
    if (step < 0) throw new FormatException($"There is no note called {name}");
    var bend = name.Skip(1).Sum(c => c == '#' ? 1 : c == 'b' ? -1 : 0);
    var octave = int.Parse(name.TrimStart(name[0]).TrimStart('#', 'b'), CultureInfo.InvariantCulture);
    return ((octave + 1) * 12) + step + bend;
  }

  private static IEnumerable<string> Words(string bar) {
    var start = -1;
    var inside = false;
    for (var i = 0; i <= bar.Length; i++) {
      var ends = i == bar.Length || (bar[i] == ' ' && !inside);
      if (ends && start >= 0) {
        yield return bar[start..i];
        start = -1;
      }
      if (i == bar.Length || (ends && start < 0)) continue;
      if (start < 0) start = i;
      if (bar[i] is '[' or ']') inside = bar[i] == '[';
    }
  }

  private static (string What, double Length, double Force) Split(string word) {
    var force = word.EndsWith('!') ? 1.22 : word.EndsWith('?') ? 0.74 : 1;
    word = word.TrimEnd('!', '?');
    var sign = word.LastIndexOfAny(['*', '/']);
    if (sign < 0) return (word, 1, force);
    var number = double.Parse(word[(sign + 1)..], CultureInfo.InvariantCulture);
    return word[sign] == '*' ? (word[..sign], number, force) : (word[..sign], 1 / number, force);
  }
}
