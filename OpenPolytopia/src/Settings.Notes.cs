namespace OpenPolytopia;

/// <summary>Who plays here for the first time gets a few notes, see <see cref="StepNotes"/>.</summary>
public partial class Settings {
  private const string NOTES = "notes";

  /// <summary>
  /// Whether there are notes for a beginner. They end with the first match; whoever wants them again starts from the first
  /// one.
  /// </summary>
  public bool Notes {
    get => _file.GetValue(NOTES, "shown", true).AsBool();
    set {
      if (value) _file.SetValue(NOTES, "done", 0);
      Keep(NOTES, "shown", value);
    }
  }

  /// <summary>The notes that aren't needed any more.</summary>
  internal Steps NotesDone {
    get => (Steps)_file.GetValue(NOTES, "done", 0).AsInt32() & Steps.All;
    set => Keep(NOTES, "done", (int)value);
  }

  /// <summary>
  /// Whoever has just arrived wants to know how it goes, and nothing is news to them. Whoever has had an older version of the game
  /// knows how it goes, and gets the gazette.
  /// </summary>
  internal void Greet(bool areNew) {
    if (areNew) LastIssue = Gazette.ISSUE;
    if (!_file.HasSection(NOTES)) _file.SetValue(NOTES, "shown", areNew);
  }
}
