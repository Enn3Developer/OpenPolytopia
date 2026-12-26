namespace TuneForge.Score;

using System.Globalization;

/// <summary>A note as it is written: everything in beats, nothing about who plays it yet.</summary>
/// <param name="Beat">Where it starts, counting from the beginning of the tune.</param>
/// <param name="Length">How long it is held.</param>
/// <param name="Pitch">Height in semitones, 60 being the C in the middle of a piano.</param>
/// <param name="Force">How hard compared to the other notes of its line, around 1.</param>
public readonly record struct Written(double Beat, double Length, int Pitch, double Force) {
  /// <summary>Quick notes right before this one, which leans on them: they are over as soon as they are heard.</summary>
  public IReadOnlyList<int> Graces { get; init; } = [];
  /// <summary>
  /// Where its height goes while it lasts, for strings that are pushed and breath that bends: beats from its start, and
  /// semitones from its pitch.
  /// </summary>
  public IReadOnlyList<(double Beat, double Semitones)> Bends { get; init; } = [];
  /// <summary>Whether its chord is strummed the other way round, from the highest note down.</summary>
  public bool IsUpstroke { get; init; }
}

/// <summary>
/// Reads music written as text. A line is made of bars, separated by <c>|</c>, and each bar of notes:
/// <code>F#4 A4/2 B4/2 E5 | D5*2 - | [D3 A3 F#4]*3</code>
/// A note lasts one beat, <c>*</c> and <c>/</c> make it longer or shorter, <c>-</c> is a rest, <c>_</c> holds the last note
/// some more, square brackets make a chord, a final <c>!</c> or <c>?</c> makes a note stronger or softer. A bar with the
/// wrong number of beats is a mistake, and the reader says so.
/// <para>
/// Hands can do more than that. <c>(A4 B4)C5*2</c> has two quick notes before a long one. <c>B4&gt;C5*2</c> starts on a note
/// and slides at once into another, <c>C5*1.5&gt;B4/2</c> stays on the first for a while. <c>C5*2%8</c> is struck again and
/// again, eight times in every beat; the notes of a chord take turns, which makes a trill. <c>[C4 E4 A4]^</c> is strummed
/// from the highest string to the lowest. <c>G3..G5*2</c> runs through all the notes between two that belong to a scale.
/// </para>
/// </summary>
public static class Notation {
  private const string LETTERS = "C D EF G A B";

  /// <param name="line">The bars.</param>
  /// <param name="firstBar">Number of the first of them, from 1.</param>
  /// <param name="beatsPerBar">Beats in every bar.</param>
  /// <param name="scale">Letters of the notes that a run goes through.</param>
  public static List<Written> Read(string line, int firstBar, int beatsPerBar, string scale = "") {
    var notes = new List<Written>();
    var bars = line.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    for (var bar = 0; bar < bars.Length; bar++) {
      var start = (double)(firstBar - 1 + bar) * beatsPerBar;
      var beat = 0.0;
      foreach (var text in Words(bars[bar])) {
        var word = new Word(text);
        if (word.What == "_") {
          for (var i = notes.Count - 1; i >= 0 && Math.Abs(notes[i].Beat + notes[i].Length - start - beat) < 1e-6; i--)
            notes[i] = notes[i] with { Length = notes[i].Length + word.Length };
        }
        else if (word.What != "-") notes.AddRange(word.Write(start + beat, scale));
        beat += word.Length;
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
      if (bar[i] is '[' or ']' or '(' or ')') inside = bar[i] is '[' or '(';
    }
  }

  /// <summary>A word of a line, taken apart.</summary>
  private sealed class Word {
    private readonly double _force = 1;
    private readonly int _strokes;
    private readonly bool _isUpstroke;
    private readonly int[] _graces = [];
    // One step, or as many as the notes it slides through.
    private readonly (string What, double Length)[] _steps;

    public string What => _steps[^1].What;
    public double Length => _steps.Sum(s => s.Length);

    public Word(string text) {
      for (; text[^1] is '!' or '?' or '^'; text = text[..^1]) {
        if (text[^1] == '^') _isUpstroke = true;
        else _force = text[^1] == '!' ? 1.22 : 0.74;
      }
      if (text.IndexOf('%') is > 0 and var sign) (_strokes, text) = (int.Parse(text[(sign + 1)..], CultureInfo.InvariantCulture), text[..sign]);
      if (text[0] == '(') (_graces, text) = ([.. Names(text[1..text.IndexOf(')')]).Select(Pitch)], text[(text.IndexOf(')') + 1)..]);
      var steps = text.Split('>');
      _steps = [.. steps.Select((step, i) => Measure(step, i == steps.Length - 1 ? 1 : 0))];
    }

    public IEnumerable<Written> Write(double beat, string scale) {
      if (What.Contains("..")) return Run(beat, scale);
      if (_steps.Length > 1) return [Slide(beat)];
      var pitches = Names(What.Trim('[', ']')).Select(Pitch).ToArray();
      Written[] chord = [.. pitches.Select((pitch, i) => new Written(beat, Length, pitch, _force) {
        IsUpstroke = _isUpstroke, Graces = i == pitches.Length - 1 ? _graces : [],
      })];
      return _strokes > 0 ? Repeat(chord) : chord;
    }

    private IEnumerable<Written> Repeat(Written[] chord) {
      var count = (int)Math.Round(Length * _strokes);
      for (var i = 0; i < count; i++) {
        var note = chord[i % chord.Length];
        // After the first stroke it starts from almost nothing and grows. One hand is weaker than the other, and both of them
        // hurry and wait: counted with a ruler, a roll is a machine gun.
        var along = (double)i / count;
        var weight = i == 0 ? 1 : (0.6 + (0.3 * Math.Sin(Math.PI * Math.Min(1, along * 1.15)))) * (i % 2 == 0 ? 1 : 0.8) * (1 + (0.09 * Math.Sin(i * 2.4)));
        var late = i == 0 ? 0 : (0.13 * Math.Sin(i * 1.9)) + (0.35 * Math.Sin(Math.PI * along));
        yield return note with { Beat = note.Beat + ((i + late) / _strokes), Length = 1.0 / _strokes, Force = note.Force * weight, Graces = i == 0 ? _graces : [] };
      }
    }

    /// <summary>A single stroke that changes height on its way. It counts as the note where it stays the longest.</summary>
    private Written Slide(double beat) {
      var heights = _steps.Select(s => Pitch(s.What)).ToArray();
      var main = heights[Array.FindLastIndex(_steps, s => s.Length >= _steps.Max(other => other.Length))];
      var bends = _steps.Select((_, i) => (_steps.Take(i).Sum(s => s.Length), (double)(heights[i] - main))).ToArray();
      return new Written(beat, Length, main, _force) { Graces = _graces, Bends = bends };
    }

    /// <summary>A hand that sweeps over the strings, faster and stronger on its way: all of them ring until it's over.</summary>
    private IEnumerable<Written> Run(double beat, string scale) {
      var (from, to) = What.Split("..") is [var first, var last] ? (Pitch(first), Pitch(last)) : throw new FormatException($"{What} runs nowhere");
      var tones = Names(scale).Select(name => Pitch(name + "0") % 12).ToArray();
      var pitches = Enumerable.Range(Math.Min(from, to), Math.Abs(to - from) + 1).Where(p => p == from || p == to || tones.Contains(p % 12)).ToArray();
      if (to < from) Array.Reverse(pitches);
      for (var i = 0; i < pitches.Length; i++) {
        var at = Length * Math.Pow((double)i / pitches.Length, 0.85);
        yield return new Written(beat + at, Length - at, pitches[i], _force * (0.72 + (0.28 * i / pitches.Length)));
      }
    }

    private static string[] Names(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static (string What, double Length) Measure(string text, double usual) {
      var sign = text.LastIndexOfAny(['*', '/']);
      if (sign < 0) return (text, usual);
      var number = double.Parse(text[(sign + 1)..], CultureInfo.InvariantCulture);
      return (text[..sign], text[sign] == '*' ? number : 1 / number);
    }
  }
}
