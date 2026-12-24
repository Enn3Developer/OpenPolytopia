namespace OpenPolytopia.Updates;

/// <summary>
/// Puts the new version in the place of the old one, and back again if it has to. After every step there is enough on the disk
/// to know what comes next: whoever finds a journal can go on from there, as many times as it takes.
/// </summary>
public sealed class Installer(Installation game, Workshop workshop, Action<string> log) {
  /// <summary>Somebody who wants to break things, for the tests: it's called before every step.</summary>
  internal Action<string> BeforeStep { get; init; } = _ => { };

  private string PlaceOf(Unit unit) => Path.Combine(game.Folder, unit.Place);
  private string NextOf(Unit unit) => Path.Combine(workshop.Next, unit.Name);
  private string BeforeOf(Unit unit) => Path.Combine(workshop.Before, unit.Name);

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

  /// <summary>Puts the new version in place.</summary>
  /// <param name="journal">How far it is.</param>
  /// <param name="isFree">Asked when everybody can already read that the files are moving: whether nobody is playing. Whoever comes later knows that they have to wait.</param>
  /// <returns>Whether it's in place. If somebody is playing nothing has happened.</returns>
  public bool Swap(Journal journal, Func<bool> isFree) {
    ArgumentNullException.ThrowIfNull(journal);
    ArgumentNullException.ThrowIfNull(isFree);
    if (journal.Phase == Phase.Ready) {
      if (Directory.Exists(workshop.Before)) Directory.Delete(workshop.Before, recursive: true);
      Directory.CreateDirectory(workshop.Before);
      var ready = journal;
      journal = journal with { Phase = Phase.Swapping, Units = [.. journal.Units.Select(Stamped)] };
      Step("The journal is written", () => workshop.Write(journal));
      if (!isFree()) {
        Step("Somebody is still playing", () => workshop.Write(ready));
        return false;
      }
    }
    foreach (var unit in journal.Units) PutInPlace(unit);
    Step($"{journal.To} is in place", () => workshop.Write(journal with { Phase = Phase.OnTrial }));
    return true;
  }

  /// <summary>
  /// Two folders that have changed places look the same as before, for who only looks at the names. The time of the last change
  /// stays with the folder, and nobody else has exactly this one.
  /// </summary>
  private Unit Stamped(Unit unit) {
    var next = NextOf(unit);
    if (!Directory.Exists(next)) return unit;
    Directory.SetLastWriteTimeUtc(next, new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(Random.Shared.Next(4000)).AddSeconds(Random.Shared.Next(43200) * 2));
    return unit with { Stamp = Directory.GetLastWriteTimeUtc(next).Ticks };
  }

  private static bool IsNew(string folder, Unit unit) => Directory.Exists(folder) && Directory.GetLastWriteTimeUtc(folder).Ticks == unit.Stamp;

  private void PutInPlace(Unit unit) {
    var (place, next, before) = (PlaceOf(unit), NextOf(unit), BeforeOf(unit));
    if (unit.HadOld && !Disk.Exists(before)) {
      if (!unit.HasNew) Step($"{unit.Place} isn't needed any more", () => Disk.Move(place, before));
      // The old program keeps its name until the new one takes it: there is no moment without a game.
      else if (File.Exists(next)) Step($"{unit.Place} is kept", () => Disk.Double(place, before));
      else {
        var hasChanged = IsNew(place, unit);
        if (!hasChanged) Step($"{unit.Place} changes place", () => hasChanged = Disk.TryExchange(place, next));
        if (hasChanged) {
          Step($"{unit.Place} is new, and the old one is kept", () => Disk.Move(next, before));
          return;
        }
        Step($"{unit.Place} is kept", () => Disk.Move(place, before));
      }
    }
    if (unit.HasNew && Disk.Exists(next)) Step($"{unit.Place} is new", () => Disk.Move(next, place));
  }

  /// <summary>Puts everything back as it was before. Nobody may be playing.</summary>
  /// <param name="journal">How far it had got.</param>
  /// <param name="trouble">Why. If it isn't the fault of the new version, a whole copy of it stays.</param>
  public void GoBack(Journal journal, Trouble trouble = Trouble.DoesNotStart) {
    ArgumentNullException.ThrowIfNull(journal);
    if (journal.Phase != Phase.GoingBack) Step("It has to go back", () => workshop.Write(journal with { Phase = Phase.GoingBack }));
    foreach (var unit in journal.Units.Reverse()) PutBack(unit);
    Step($"{journal.From} is back", () => workshop.Write(new Refusal(journal.To, trouble)));
    Step("Everything else goes away", () => workshop.Clear(keepRunner: trouble != Trouble.DoesNotStart));
  }

  private void PutBack(Unit unit) {
    var (place, next, before) = (PlaceOf(unit), NextOf(unit), BeforeOf(unit));
    if (!unit.HadOld) {
      if (!Disk.Exists(next) && Disk.Exists(place)) Step($"{unit.Place} goes away again", () => Disk.Move(place, next));
      return;
    }
    if (!Disk.Exists(before) && IsNew(place, unit)) Step($"{unit.Place} was only half done", () => Disk.Move(next, before));
    if (!Disk.Exists(before)) return;
    if (Directory.Exists(before) && Directory.Exists(place)) {
      if (!IsNew(place, unit)) return;
      var isBack = false;
      Step($"{unit.Place} changes place again", () => isBack = Disk.TryExchange(place, before));
      if (isBack) return;
      Step($"{unit.Place} goes away", () => Disk.Move(place, next));
    }
    Step($"{unit.Place} is the old one", () => Disk.Move(before, place));
  }

  /// <summary>The new version works: the old one isn't needed any more.</summary>
  public void Settle(Journal journal) {
    ArgumentNullException.ThrowIfNull(journal);
    if (journal.Phase == Phase.Settled) return;
    Step($"{journal.To} works", () => workshop.Write(journal with { Phase = Phase.Settled }));
    // They still have the date that told them from the old ones, and one can see it.
    foreach (var unit in journal.Units) if (IsNew(PlaceOf(unit), unit)) Directory.SetLastWriteTimeUtc(PlaceOf(unit), DateTime.UtcNow);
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
