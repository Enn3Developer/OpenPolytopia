namespace TuneForge.Score;

/// <summary>A chord by name: <c>Bm7</c>, <c>Gmaj7</c>, <c>D/F#</c>.</summary>
public sealed class Chord {
  private static readonly Dictionary<string, int[]> _kinds = new() {
    [""] = [0, 4, 7], ["m"] = [0, 3, 7], ["5"] = [0, 7], ["6"] = [0, 4, 7, 9], ["m6"] = [0, 3, 7, 9],
    ["7"] = [0, 4, 7, 10], ["m7"] = [0, 3, 7, 10], ["maj7"] = [0, 4, 7, 11], ["9"] = [0, 4, 7, 10, 2],
    ["m9"] = [0, 3, 7, 10, 2], ["maj9"] = [0, 4, 7, 11, 2], ["add9"] = [0, 4, 7, 2], ["madd9"] = [0, 3, 7, 2],
    ["sus2"] = [0, 2, 7], ["sus4"] = [0, 5, 7], ["7sus4"] = [0, 5, 7, 10], ["9sus4"] = [0, 5, 7, 10, 2],
    ["6/9"] = [0, 4, 7, 9, 2], ["maj7#11"] = [0, 4, 7, 11, 6], ["m11"] = [0, 3, 7, 10, 2, 5], ["m7b5"] = [0, 3, 6, 10],
    ["m7b9"] = [0, 3, 7, 10, 1],
  };

  public string Name { get; }
  public double Beat { get; }
  public double Length { get; }
  public int Bass { get; }
  /// <summary>The notes of the chord, from 0 for C to 11 for B, whatever the octave.</summary>
  public IReadOnlyCollection<int> Tones { get; }

  public Chord(string name, double beat, double length) {
    (Name, Beat, Length) = (name, beat, length);
    var slash = name.EndsWith("6/9", StringComparison.Ordinal) ? -1 : name.IndexOf('/');
    var body = slash < 0 ? name : name[..slash];
    var rootEnds = body.Length > 1 && body[1] is '#' or 'b' ? 2 : 1;
    var root = Notation.Pitch(body[..rootEnds] + "0") % 12;
    if (!_kinds.TryGetValue(body[rootEnds..], out var kind)) throw new FormatException($"There is no chord called {name}");
    Bass = slash < 0 ? root : Notation.Pitch(name[(slash + 1)..] + "0") % 12;
    Tones = [.. kind.Select(step => (root + step) % 12).Append(Bass).Distinct()];
  }

  /// <summary>Reads chords separated by spaces, with the bars separated by <c>|</c>: they share each bar equally.</summary>
  public static IEnumerable<Chord> Read(string line, int beatsPerBar) {
    var bars = line.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    for (var bar = 0; bar < bars.Length; bar++) {
      var names = bars[bar].Split(' ', StringSplitOptions.RemoveEmptyEntries);
      var length = (double)beatsPerBar / names.Length;
      for (var i = 0; i < names.Length; i++) yield return new Chord(names[i], (bar * beatsPerBar) + (i * length), length);
    }
  }
}
