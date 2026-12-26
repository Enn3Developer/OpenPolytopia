namespace TuneForge.Score;

/// <summary>
/// Reads a score looking for slips of the pen: notes that rub against the harmony or against another part long enough to
/// sound like a mistake.
/// </summary>
public static class Proof {
  private const double LONG = 0.95;
  /// <summary>Beats in a minute above which one of them is too short to rub against anything.</summary>
  private const double FAST = 150;
  private static readonly string[] _names = ["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"];

  public static IEnumerable<string> Read(Tune tune) {
    var tooLong = LONG * Math.Max(1, tune.Tempo / FAST);
    foreach (var part in tune.Parts.Where(p => p.IsPitched)) {
      foreach (var note in part.Notes.Where(n => n.Length >= tooLong)) {
        if (tune.Harmony.LastOrDefault(c => c.Beat <= note.Beat + 1e-6) is not { } chord) continue;
        var tone = note.Pitch % 12;
        if (chord.Tones.Contains(tone)) continue;
        // A semitone above a note of the chord is the sour one: the ninths and sixths that make a chord softer are not.
        var under = chord.Tones.FirstOrDefault(t => (t + 1) % 12 == tone, -1);
        if (under >= 0) yield return $"{Where(tune, note.Beat)}: {part.Name} holds {Name(note.Pitch)} over {chord.Name}";
      }
    }

    var all = tune.Parts.Where(p => p.IsPitched)
      .SelectMany(p => p.Notes.Select(n => (Part: p, Note: n))).OrderBy(n => n.Note.Beat).ToList();
    for (var i = 0; i < all.Count; i++) {
      for (var j = i + 1; j < all.Count && all[j].Note.Beat < all[i].Note.Beat + all[i].Note.Length; j++) {
        var (a, b) = (all[i], all[j]);
        if (a.Part == b.Part) continue;
        var together = Math.Min(a.Note.Beat + a.Note.Length, b.Note.Beat + b.Note.Length) - b.Note.Beat;
        var distance = Math.Abs(a.Note.Pitch - b.Note.Pitch);
        if (together >= tooLong && distance is 1 or 13)
          yield return $"{Where(tune, b.Note.Beat)}: {a.Part.Name} {Name(a.Note.Pitch)} against {b.Part.Name} {Name(b.Note.Pitch)} for {together:0.##} beats";
      }
    }
  }

  public static string Name(int pitch) => $"{_names[pitch % 12]}{(pitch / 12) - 1}";

  private static string Where(Tune tune, double beat) =>
    $"bar {(int)(beat / tune.BeatsPerBar) + 1}, beat {(beat % tune.BeatsPerBar) + 1:0.##}";
}
