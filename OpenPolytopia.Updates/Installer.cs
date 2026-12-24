namespace OpenPolytopia.Updates;

/// <summary>
/// Puts the new version in the place of the old one, and back again if it has to. After every step there is enough on the disk
/// to know what comes next: whoever finds a journal can go on from there, as many times as it takes.
/// </summary>
public sealed class Installer(Installation game, Workshop workshop, Action<string> log) {
  /// <summary>
  /// Two folders that have changed places look the same as before, for who only looks at their names. An empty file with this name
  /// is in the new one for as long as that matters. Nothing else could tell them apart whatever happens: some disks write a new date
  /// on what is moved, and an antivirus takes files away.
  /// </summary>
  internal const string MARK = ".new-version";

  /// <summary>How long there may be no game at all, where two folders can't change places at once. If it takes longer the old one comes back first.</summary>
  private static readonly TimeSpan _breath = TimeSpan.FromSeconds(3);

  /// <summary>Somebody who wants to break things, for the tests: it's called before every step.</summary>
  internal Action<string> BeforeStep { get; init; } = _ => { };

  private string PlaceOf(Unit unit) => Path.Combine(game.Folder, unit.Place);
  private string NextOf(Unit unit) => Path.Combine(workshop.Next, unit.Name);
  private string BeforeOf(Unit unit) => Path.Combine(workshop.Before, unit.Name);

  private static string MarkOf(string folder) => Path.Combine(folder, MARK);
  private static bool IsMarked(string folder) => File.Exists(MarkOf(folder));

  private void Step(string what, Action work) {
    BeforeStep(what);
    work();
    log(what);
  }

  /// <summary>Finds out what has to change places. The folder with the libraries comes first and the program last: until then it's the old one that starts.</summary>
  public IReadOnlyList<Unit> Units(PackageCard next) {
    ArgumentNullException.ThrowIfNull(next);
    if (game.IsBundle) return [new Unit(Workshop.BUNDLE, game.NameOf(Workshop.BUNDLE), true, true)];
    // On most disks a name in other letters is the same name.
    var (old, now) = (game.Card!.Files.Select(PackagePath.UnitOf).ToHashSet(StringComparer.OrdinalIgnoreCase), next.Files.Select(PackagePath.UnitOf).ToHashSet(StringComparer.OrdinalIgnoreCase));
    // The program of the new version takes the place of the one that is running, whatever they are called.
    var program = Path.GetFileName(game.Program);
    string NameOf(string unit) => unit == next.Program || unit == game.Card.Program ? program : unit;
    var units = now.Select(unit => (Unit: unit, HasNew: true)).Concat(old.Where(unit => !now.Contains(unit) && NameOf(unit) != program).Select(unit => (Unit: unit, HasNew: false)))
      .Select(unit => new Unit(unit.Unit, NameOf(unit.Unit), Disk.Exists(Path.Combine(game.Folder, NameOf(unit.Unit))), unit.HasNew))
      .Where(unit => unit.HasNew || unit.HadOld).ToList();
    foreach (var unit in units.Where(unit => unit.HadOld && unit.HasNew)) {
      if (!old.Contains(unit.Name) && unit.Name != next.Program) throw new UpdateException(Trouble.InTheWay, $"{unit.Place} isn't of the game, and the new version has one too");
      if (File.Exists(NextOf(unit)) != File.Exists(PlaceOf(unit))) throw new UpdateException(Trouble.InTheWay, $"{unit.Place} is a file in one version and a folder in the other");
    }
    return [.. units.OrderBy(unit => unit.Name == next.Program).ThenBy(unit => !unit.HasNew).ThenBy(unit => File.Exists(NextOf(unit))).ThenBy(unit => unit.Name, StringComparer.Ordinal)];
  }

  // There ------------------------------------------------------------------------------------------------------------

  /// <summary>Puts the new version in place.</summary>
  /// <param name="journal">How far it is.</param>
  /// <param name="isFree">Asked when everybody can already read that the files are moving: whether nobody is playing. Whoever comes later knows that they have to wait.</param>
  /// <returns>What is in the journal when it's in place. Null if somebody is playing, and nothing has happened.</returns>
  public Journal? Swap(Journal journal, Func<bool> isFree) {
    ArgumentNullException.ThrowIfNull(journal);
    ArgumentNullException.ThrowIfNull(isFree);
    if (journal.Phase == Phase.Ready) {
      // It may have been ready for days, and somebody has put something of their own there in the meantime.
      var units = Units(PackageCard.FindIn(workshop.PackageIn(workshop.Next))?.Card ?? throw new UpdateException(Trouble.Held, $"The note of {journal.To} is gone"));
      if (Directory.Exists(workshop.Before)) Directory.Delete(workshop.Before, recursive: true);
      Directory.CreateDirectory(workshop.Before);
      foreach (var unit in units.Where(unit => IsMarked(PlaceOf(unit)))) File.Delete(MarkOf(PlaceOf(unit)));
      var ready = journal;
      journal = journal with { Phase = Phase.Swapping, Units = units, WasStarted = false, Tries = 0 };
      Step("The journal is written", () => workshop.Write(journal));
      if (!isFree()) {
        Step("Somebody is still playing", () => workshop.Write(ready));
        return null;
      }
    }
    foreach (var unit in journal.Units) PutInPlace(unit);
    foreach (var unit in journal.Units.Where(unit => IsMarked(PlaceOf(unit)))) Step($"{unit.Place} can be told from the old one", () => File.Delete(MarkOf(PlaceOf(unit))));
    if (WhatIsMissing(journal.To) is { } missing) throw new UpdateException(Trouble.Held, $"{missing} was there a moment ago");
    journal = journal with { Phase = Phase.OnTrial, WasStarted = false, Tries = 0 };
    Step($"{journal.To} is in place", () => workshop.Write(journal));
    return journal;
  }

  /// <summary>What isn't where it should be, of a version that should be all there. Null if everything is.</summary>
  private string? WhatIsMissing(string version) {
    var now = Installation.Of(game.Program);
    return now.Card?.Version != version ? $"The note of {version}" : !File.Exists(now.Program) ? now.Card.Program : now.Card.Files.FirstOrDefault(path => !File.Exists(now.PlaceOf(path)));
  }

  private void PutInPlace(Unit unit) {
    var (place, next, before) = (PlaceOf(unit), NextOf(unit), BeforeOf(unit));
    if (unit.HadOld && !Disk.Exists(before)) {
      if (!unit.HasNew) {
        Step($"{unit.Place} isn't needed any more", () => Disk.Move(place, before));
        return;
      }
      // An antivirus also likes to take things away that have just been looked at.
      if (!Disk.Exists(next)) throw new UpdateException(Trouble.Held, $"{unit.Name} isn't there any more, and nothing gives its place to nothing");
      // The old program keeps its name until the new one takes it: there is no moment without a game.
      if (File.Exists(next)) Step($"{unit.Place} is kept", () => Disk.Double(place, before));
      else if (IsMarked(place) || HaveChanged(unit, place, next, next)) {
        Step($"{unit.Place} is new, and the old one is kept", () => Disk.Move(next, before));
        return;
      }
      else Step($"{unit.Place} is kept", () => Disk.Move(place, before));
    }
    // Somebody may have clicked on the old program a moment ago, and it takes a while until they see that they have to leave.
    var isGone = unit.HadOld && !Disk.Exists(place);
    if (unit.HasNew && Disk.Exists(next)) Step($"{unit.Place} is new", () => Disk.Move(next, place, isGone ? _breath : null));
  }

  /// <summary>Lets two folders change places at once, if this disk can do it.</summary>
  /// <param name="unit">What they are.</param>
  /// <param name="one">One of them.</param>
  /// <param name="other">The other one.</param>
  /// <param name="fresh">Which of the two is the new version, before they change places.</param>
  private bool HaveChanged(Unit unit, string one, string other, string fresh) {
    var hasChanged = false;
    if (Disk.CanExchange && !IsMarked(fresh)) Step($"{unit.Place} gets a mark", () => WriteIfThereIsRoom(() => File.WriteAllBytes(MarkOf(fresh), [])));
    if (IsMarked(fresh)) Step($"{unit.Place} changes place", () => hasChanged = Disk.TryExchange(one, other));
    return hasChanged;
  }

  // And back again ----------------------------------------------------------------------------------------------------

  /// <summary>Puts everything back as it was before. Nobody may be playing.</summary>
  /// <param name="journal">How far it had got.</param>
  /// <param name="trouble">Why. If it isn't the fault of the new version, a whole copy of it stays.</param>
  public void GoBack(Journal journal, Trouble trouble) {
    ArgumentNullException.ThrowIfNull(journal);
    if (journal.Phase == Phase.GoingBack && journal.Trouble != Trouble.None) trouble = journal.Trouble;
    else Step("It has to go back", () => WriteIfThereIsRoom(() => workshop.Write(journal with { Phase = Phase.GoingBack, WasStarted = false, Tries = 0, Trouble = trouble })));
    foreach (var unit in journal.Units.Reverse()) PutBack(unit);
    // Whatever is thrown away now is gone for good: better to look twice.
    if (journal.Units.FirstOrDefault(unit => unit.HadOld && Disk.Exists(BeforeOf(unit))) is { } left) throw new IOException($"{left.Place} is still in {workshop.Before}");
    if (WhatIsMissing(journal.From) is { } missing) log($"{missing} is missing, and nobody has it");
    Step($"{journal.From} is back", () => WriteIfThereIsRoom(() => workshop.Write(new Refusal(journal.To, trouble))));
    Step("Everything else goes away", () => workshop.Clear(keepRunner: trouble != Trouble.DoesNotStart));
  }

  private void PutBack(Unit unit) {
    var (place, next, before) = (PlaceOf(unit), NextOf(unit), BeforeOf(unit));
    if (!unit.HadOld) {
      if (!Disk.Exists(next) && Disk.Exists(place)) Step($"{unit.Place} goes away again", () => Disk.Move(place, next));
      return;
    }
    if (!Disk.Exists(before)) {
      // Nothing has happened to this one, or the two have changed places and nobody has got any further.
      if (!IsMarked(place)) return;
      Step($"{unit.Place} was only half done", () => Disk.Move(next, before));
    }
    // What is kept here was the old one, until they have changed places again.
    if (!IsMarked(before)) {
      if (!Directory.Exists(place) || !Directory.Exists(before)) {
        Step($"{unit.Place} is the old one", () => Disk.Move(before, place));
        return;
      }
      if (!HaveChanged(unit, place, before, place)) {
        Step($"{unit.Place} goes away", () => GiveAway(place, next));
        Step($"{unit.Place} is the old one", () => Disk.Move(before, place));
        return;
      }
    }
    Step($"{unit.Place} is the old one again", () => GiveAway(before, next));
  }

  /// <summary>On a full disk one can't write anything any more, but things can still change their names: the way back is always open.</summary>
  private void WriteIfThereIsRoom(Action write) {
    try { write(); }
    catch (IOException e) when (UpdateException.TroubleOf(e) == Trouble.NoRoom) { log($"There is no room to write it down: {e.Message}"); }
  }

  /// <summary>Puts something of the new version where it came from. If there is something already, this is all that is left of it.</summary>
  private static void GiveAway(string what, string next) {
    if (Disk.Exists(next)) Disk.TryDelete(next);
    Disk.Move(what, Disk.Exists(next) ? $"{next}~{Guid.NewGuid():N}" : next);
  }

  // It works ----------------------------------------------------------------------------------------------------------

  /// <summary>The new version works: the old one isn't needed any more.</summary>
  public void Settle(Journal journal) {
    ArgumentNullException.ThrowIfNull(journal);
    if (journal.Phase != Phase.Settled) Step($"{journal.To} works", () => workshop.Write(journal with { Phase = Phase.Settled }));
  }

  /// <summary>Throws the old version away. If somebody has put something of their own in its folders, that stays where it was.</summary>
  public void CleanUp(Journal journal, PackageCard? old) {
    ArgumentNullException.ThrowIfNull(journal);
    if (!game.IsBundle && old != null) {
      var known = old.Files.ToHashSet();
      foreach (var path in Packer.FilesIn(workshop.Before).Where(path => path.Contains('/') && !known.Contains(path))) {
        var place = Path.Combine(game.Folder, path);
        if (Disk.Exists(place)) continue;
        Directory.CreateDirectory(Path.GetDirectoryName(place)!);
        Step($"{path} isn't ours", () => Disk.Move(Path.Combine(workshop.Before, path), place));
      }
    }
    Step("The old version goes away", () => {
      workshop.Clear();
      workshop.Forget();
    });
  }
}
