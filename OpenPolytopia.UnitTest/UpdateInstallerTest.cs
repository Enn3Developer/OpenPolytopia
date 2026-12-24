// cspell:ignore gioco linuxbsd
namespace OpenPolytopia;

using System.Text;
using OpenPolytopia.Updates;
using Shouldly;

/// <summary>
/// The new version takes the place of the old one, and the computer dies in the middle of it: before every single step, and then
/// again while somebody is putting things in order. In the end there is always one of the two, all of it.
/// </summary>
public sealed class UpdateInstallerTest : IDisposable {
  private sealed class PowerCutException : Exception;

  private const string OURS = "data_Game/";
  private readonly string _root = Directory.CreateTempSubdirectory("openpolytopia-installer-").FullName;
  private int _count;

  public void Dispose() => Directory.Delete(_root, recursive: true);

  /// <summary>What the old and the new version have, and what somebody else has put next to them.</summary>
  private static readonly Dictionary<string, string> _old = new() { ["Game.exe"] = "old program", ["Game.console.exe"] = "not needed any more", ["License.txt"] = "the same", [OURS + "Game.dll"] = "old library", [OURS + "old/gone.dll"] = "gone", ["data_Extra/x"] = "a folder that goes away" };
  private static readonly Dictionary<string, string> _new = new() { ["Game.exe"] = "new program", ["License.txt"] = "the same", ["Thanks.txt"] = "new", [OURS + "Game.dll"] = "new library", [OURS + "new/more.dll"] = "more", ["fonts/a.ttf"] = "a new folder" };
  private static readonly Dictionary<string, string> _strangers = new() { ["holiday.jpg"] = "not ours", ["music/song.mp3"] = "not ours", [OURS + "my mod/readme.txt"] = "not ours either" };

  /// <summary>A copy of the game with a new version next to it, ready to be put in place.</summary>
  private sealed record Scene(Installation Game, Workshop Workshop, string Folder) {
    public Installer Installer(Action<string>? before = null) => new(Game, Workshop, _ => { }) { BeforeStep = before ?? (_ => { }) };
    public SortedDictionary<string, string> Look() => new(Packer.FilesIn(Folder).Where(path => !path.StartsWith('.')).ToDictionary(path => path, path => File.ReadAllText(Path.Combine(Folder, path))), StringComparer.Ordinal);
  }

  private static string Card(string version, string program, IEnumerable<string> files) => Encoding.UTF8.GetString(new PackageCard(version, "test-x64", program, [.. files]).Write());

  private static void Write(string folder, IEnumerable<KeyValuePair<string, string>> files) {
    foreach (var (path, text) in files) {
      Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, path))!);
      File.WriteAllText(Path.Combine(folder, path), text);
    }
  }

  private static Dictionary<string, string> Package(Dictionary<string, string> files, string version, bool isBundle) {
    if (!isBundle) return new(files) { [OURS + PackageCard.NAME] = Card(version, "Game.exe", files.Keys.Append(OURS + PackageCard.NAME)) };
    Dictionary<string, string> bundle = new() { ["Contents/MacOS/Game"] = files["Game.exe"], ["Contents/Info.plist"] = version, ["Contents/_CodeSignature/CodeResources"] = $"signature of {version}" };
    return new(bundle) { ["Contents/Resources/" + PackageCard.NAME] = Card(version, "Contents/MacOS/Game", bundle.Keys) };
  }

  private Scene Set(bool isBundle) {
    var folder = Path.Combine(_root, $"{_count++}");
    // Players call things as they like.
    var (package, program) = isBundle ? (Path.Combine(folder, "Il mio gioco è.app"), "Contents/MacOS/Game") : (folder, "My game.exe");
    var old = Package(_old, "0.1.0", isBundle);
    if (!isBundle) {
      old["My game.exe"] = old["Game.exe"];
      old.Remove("Game.exe");
    }
    Write(package, old);
    Write(folder, isBundle ? _strangers.Where(file => !file.Key.StartsWith(OURS)) : _strangers);
    var game = Installation.Of(Path.Combine(package, program));
    var workshop = new Workshop(game);
    workshop.Open();
    Write(workshop.PackageIn(workshop.Next), Package(_new, "0.2.0", isBundle));
    var scene = new Scene(game, workshop, folder);
    var next = PackageCard.TryRead(Path.Combine(workshop.PackageIn(workshop.Next), isBundle ? "Contents/Resources" : OURS, PackageCard.NAME))!;
    workshop.Write(new Journal("0.1.0", "0.2.0", Phase.Ready, scene.Installer().Units(next)));
    return scene;
  }

  private SortedDictionary<string, string> Expected(string version, bool isBundle, bool withStrangers = true) {
    var folder = Path.Combine(_root, $"expected{_count++}");
    var files = Package(version == "0.1.0" ? _old : _new, version, isBundle);
    if (!isBundle) {
      files["My game.exe"] = files["Game.exe"];
      files.Remove("Game.exe");
    }
    Write(isBundle ? Path.Combine(folder, "Il mio gioco è.app") : folder, files);
    if (withStrangers) Write(folder, isBundle ? _strangers.Where(file => !file.Key.StartsWith(OURS)) : _strangers);
    return new Scene(Installation.Of("/x/y"), null!, folder).Look();
  }

  /// <summary>Does something until the power goes, before the step with this number. Returns whether it got to the end.</summary>
  private static bool Until(int step, Func<Action<string>, Action> work) {
    var steps = 0;
    try {
      work(_ => {
        if (steps++ == step) throw new PowerCutException();
      })();
      return true;
    }
    catch (PowerCutException) { return false; }
  }

  /// <summary>Whether it's an application of macOS, and whether the disk knows how to let two things change places. Windows has never heard of the first ones.</summary>
  public static TheoryData<bool, bool> Disks => OperatingSystem.IsWindows() ? new() { { false, false }, { false, true } } : new() { { false, false }, { false, true }, { true, false }, { true, true } };

  [Theory]
  [MemberData(nameof(Disks))]
  public void TestThePowerGoesAtEveryStepOfTheWay(bool isBundle, bool isOldFashioned) {
    var (before, after) = (Expected("0.1.0", isBundle), Expected("0.2.0", isBundle));
    Disk.IsOldFashioned = isOldFashioned;
    try {
      var steps = 0;
      for (var isDone = false; !isDone; steps++) {
        // Whoever finds it goes on.
        var scene = Set(isBundle);
        isDone = Until(steps, step => () => scene.Installer(step).Swap(scene.Workshop.ReadJournal()!, () => true)!.Phase.ShouldBe(Phase.OnTrial));
        if (!isOldFashioned) File.Exists(scene.Game.Program).ShouldBeTrue($"There has to be a game to start at every moment, also before step {steps}");
        if (scene.Workshop.ReadJournal()!.Phase != Phase.OnTrial) scene.Installer().Swap(scene.Workshop.ReadJournal()!, () => true);
        scene.Workshop.ReadJournal()!.Phase.ShouldBe(Phase.OnTrial);
        scene.Installer().Settle(scene.Workshop.ReadJournal()!);
        scene.Installer().CleanUp(scene.Workshop.ReadJournal()!, scene.Game.Card);
        scene.Workshop.Leave();
        scene.Look().ShouldBe(after, $"after step {steps}");
        scene.Workshop.Exists.ShouldBeFalse("Nothing of it is left");

        // Or it goes back, and the power goes once more.
        for (var (more, isBack) = (0, false); !isBack; more++) {
          scene = Set(isBundle);
          Until(steps, step => () => scene.Installer(step).Swap(scene.Workshop.ReadJournal()!, () => true));
          if (scene.Workshop.ReadJournal()!.Phase == Phase.Ready) break;
          isBack = Until(more, step => () => scene.Installer(step).GoBack(scene.Workshop.ReadJournal()!, Trouble.DoesNotStart));
          if (!isOldFashioned) File.Exists(scene.Game.Program).ShouldBeTrue($"There has to be a game to start at every moment, also before step {more} of the way back");
          // Whoever goes on doesn't know why any more, but it's written down.
          if (scene.Workshop.ReadJournal() is { } journal) scene.Installer().GoBack(journal, journal.Phase == Phase.GoingBack ? Trouble.Unknown : Trouble.DoesNotStart);
          scene.Look().Where(file => !file.Key.StartsWith("Thanks") && !file.Key.StartsWith("fonts")).ShouldBe(before, $"after step {steps}, and {more} on the way back");
          scene.Look().ShouldBe(before, "Nothing new is left");
          scene.Workshop.ReadRefusal().ShouldBe(new Refusal("0.2.0", Trouble.DoesNotStart));
          scene.Workshop.HasLeftovers.ShouldBeFalse();
        }
      }
      steps.ShouldBeGreaterThan(isBundle ? 3 : 10);
    }
    finally { Disk.IsOldFashioned = false; }
  }

  /// <summary>
  /// It goes back because something is wrong with the new version, and that is when its folders aren't what they were: an antivirus has
  /// taken a library away, the Finder has left something of its own, or the disk has written a new date on what was moved.
  /// </summary>
  [Theory]
  [MemberData(nameof(Disks))]
  public void TestTheWayBackDoesNotDependOnTheNewVersion(bool isBundle, bool isOldFashioned) {
    var before = Expected("0.1.0", isBundle);
    Disk.IsOldFashioned = isOldFashioned;
    try {
      var data = isBundle ? "Il mio gioco è.app/Contents/Resources" : OURS.TrimEnd('/');
      foreach (var harm in (Action<string>[])[
        folder => File.Delete(Directory.EnumerateFiles(Path.Combine(folder, data)).Order().First()),
        folder => File.WriteAllText(Path.Combine(folder, data.Split('/')[0], ".DS_Store"), ""),
        folder => Directory.SetLastWriteTimeUtc(Path.Combine(folder, data.Split('/')[0]), DateTime.UtcNow.AddMinutes(1)),
        folder => Directory.Delete(Path.Combine(folder, data), recursive: true),
      ]) {
        var scene = Set(isBundle);
        scene.Installer().Swap(scene.Workshop.ReadJournal()!, () => true).ShouldNotBeNull();
        harm(scene.Folder);
        scene.Installer().GoBack(scene.Workshop.ReadJournal()!, Trouble.DoesNotStart);
        // What somebody has put into a folder of the new version goes with it.
        scene.Look().ShouldBe(before);
        scene.Workshop.ReadJournal().ShouldBeNull();
      }
    }
    finally { Disk.IsOldFashioned = false; }
  }

  /// <summary>Everything has just been looked at, and that is exactly what makes an antivirus look too.</summary>
  [Theory]
  [InlineData("Game.exe", false), InlineData("data_Game", false), InlineData("License.txt", false), InlineData("Game.exe", true), InlineData("data_Game", true)]
  public void TestNothingGivesItsPlaceToNothing(string gone, bool isOldFashioned) {
    var before = Expected("0.1.0", isBundle: false);
    Disk.IsOldFashioned = isOldFashioned;
    try {
      var scene = Set(isBundle: false);
      var next = Path.Combine(scene.Workshop.Next, gone);
      var installer = scene.Installer(what => {
        if (what != "The journal is written") return;
        if (File.Exists(next)) File.Delete(next);
        else Directory.Delete(next, recursive: true);
      });
      Should.Throw<UpdateException>(() => installer.Swap(scene.Workshop.ReadJournal()!, () => true)).Trouble.ShouldBe(Trouble.Held);
      File.Exists(scene.Game.Program).ShouldBeTrue();
      scene.Installer().GoBack(scene.Workshop.ReadJournal()!, Trouble.Held);
      scene.Look().ShouldBe(before);
    }
    finally { Disk.IsOldFashioned = false; }
  }

  /// <summary>The power goes on the way, then again while somebody goes on, and once more on the way back.</summary>
  [Theory]
  [InlineData(false), InlineData(true)]
  public void TestThePowerGoesThreeTimes(bool isOldFashioned) {
    // What others have put into the folders of the old version is still with it, until the new one has shown that it works.
    var (before, after) = (Expected("0.1.0", isBundle: false), Expected("0.2.0", isBundle: false).Where(file => !file.Key.Contains("my mod")).ToList());
    Disk.IsOldFashioned = isOldFashioned;
    try {
      for (var (first, isFirstOver) = (1, false); !isFirstOver; first += 2) {
        for (var (second, isSecondOver) = (0, false); !isSecondOver; second += 3) {
          for (var (third, isThirdOver) = (0, false); !isThirdOver; third += 3) {
            var scene = Set(isBundle: false);
            isFirstOver = isSecondOver = Until(first, step => () => scene.Installer(step).Swap(scene.Workshop.ReadJournal()!, () => true));
            if (!isFirstOver) isSecondOver = Until(second, step => () => scene.Installer(step).Swap(scene.Workshop.ReadJournal()!, () => true));
            if (isSecondOver) scene.Look().ToList().ShouldBe(after, $"{first} {second}");
            isThirdOver = Until(third, step => () => scene.Installer(step).GoBack(scene.Workshop.ReadJournal()!, Trouble.DoesNotStart));
            if (scene.Workshop.ReadJournal() is { } journal) scene.Installer().GoBack(journal, Trouble.DoesNotStart);
            scene.Look().ShouldBe(before, $"{first} {second} {third}");
            Directory.Delete(scene.Folder, recursive: true);
          }
        }
      }
    }
    finally { Disk.IsOldFashioned = false; }
  }

  [Fact]
  public void TestNothingHappensWhileSomebodyIsPlaying() {
    var scene = Set(isBundle: false);
    var before = scene.Look();
    using (scene.Game.Hold()) {
      scene.Game.IsFree().ShouldBeFalse();
      scene.Installer().Swap(scene.Workshop.ReadJournal()!, scene.Game.IsFree).ShouldBeNull();
    }
    scene.Look().ShouldBe(before);
    scene.Workshop.ReadJournal()!.Phase.ShouldBe(Phase.Ready);
    scene.Game.IsFree().ShouldBeTrue();
    scene.Installer().Swap(scene.Workshop.ReadJournal()!, scene.Game.IsFree).ShouldNotBeNull();
  }

  [Fact]
  public void TestWhatIsOfSomebodyElseIsNeverReplaced() {
    var scene = Set(isBundle: false);
    File.WriteAllText(Path.Combine(scene.Folder, "Thanks.txt"), "a letter to grandma");
    var next = PackageCard.TryRead(Path.Combine(scene.Workshop.Next, OURS, PackageCard.NAME))!;
    Should.Throw<UpdateException>(() => scene.Installer().Units(next)).Trouble.ShouldBe(Trouble.InTheWay);
    File.Delete(Path.Combine(scene.Folder, "Thanks.txt"));
    scene.Installer().Units(next).Count.ShouldBe(7);
    // Nobody knows how to go back from a folder to a file without a moment with neither of them.
    File.Delete(Path.Combine(scene.Folder, "License.txt"));
    Directory.CreateDirectory(Path.Combine(scene.Folder, "License.txt"));
    Should.Throw<UpdateException>(() => scene.Installer().Units(next)).Trouble.ShouldBe(Trouble.InTheWay);
  }

  [Fact]
  public void TestANameInOtherLettersIsNotSomebodyElses() {
    var scene = Set(isBundle: false);
    var next = PackageCard.TryRead(Path.Combine(scene.Workshop.Next, OURS, PackageCard.NAME))!;
    var units = scene.Installer().Units(next with { Files = [.. next.Files.Select(file => file == "License.txt" ? "LICENSE.txt" : file)] });
    units.Count(unit => unit.Name.Equals("license.txt", StringComparison.OrdinalIgnoreCase)).ShouldBe(1);
  }

  [Fact]
  public void TestTheJournalIsNotAWayOutOfTheFolder() {
    var scene = Set(isBundle: false);
    foreach (var unit in (Unit[])[new("../x", "x", true, true), new("x", "../x", true, true), new("x", "/etc", true, true), new("x", "..", true, true)]) {
      scene.Workshop.Write(new Journal("0.1.0", "0.2.0", Phase.Swapping, [unit]));
      scene.Workshop.ReadJournal().ShouldBeNull();
    }
  }

  /// <summary>Two downloads in the same folder, for example on a stick for two computers.</summary>
  [Fact]
  public void TestEveryGameFindsItsOwnNote() {
    foreach (var (platform, program, data) in ((string, string, string)[])[("linux-x64", "Game.x86_64", "data_Game_linuxbsd/"), ("win-x64", "Game.exe", "data_Game_windows/")]) {
      Write(_root, new Dictionary<string, string> { [program] = "", [data + PackageCard.NAME] = Encoding.UTF8.GetString(new PackageCard("0.4.0", platform, program, [program, data + PackageCard.NAME]).Write()) });
    }
    Installation.Of(Path.Combine(_root, "Game.x86_64")).Card!.Platform.ShouldBe("linux-x64");
    Installation.Of(Path.Combine(_root, "Game.exe")).Card!.Platform.ShouldBe("win-x64");
    // With another name nobody can tell which of the two it is, and guessing would put the wrong files in its place.
    Installation.Of(Path.Combine(_root, "My game.exe")).FindObstacle().ShouldBe(Obstacle.NotAPackage);
    File.Delete(Path.Combine(_root, "data_Game_linuxbsd", PackageCard.NAME));
    Installation.Of(Path.Combine(_root, "My game.exe")).Card!.Platform.ShouldBe("win-x64");
  }

  // Where a copy of the game can't replace itself ----------------------------------------------------------------------

  [Fact]
  public void TestACopyKnowsWhetherItCanBeReplaced() {
    var scene = Set(isBundle: false);
    scene.Game.FindObstacle().ShouldBe(Obstacle.None);
    Installation.Of(Path.Combine(_root, "somewhere", "Game.exe")).FindObstacle().ShouldBe(Obstacle.NotAPackage);
    if (OperatingSystem.IsWindows()) return;

    Set(isBundle: true).Game.FindObstacle().ShouldBe(Obstacle.None);
    var moved = Path.Combine(_root, "AppTranslocation", "1234", "d");
    Directory.CreateDirectory(Path.GetDirectoryName(moved)!);
    Directory.Move(Set(isBundle: true).Folder, moved);
    Installation.Of(Path.Combine(moved, "Il mio gioco è.app/Contents/MacOS/Game")).FindObstacle().ShouldBe(Obstacle.Translocated);

    if (Environment.UserName == "root") return;
    File.SetUnixFileMode(scene.Folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    try { scene.Game.FindObstacle().ShouldBe(Obstacle.NotWritable); }
    finally { File.SetUnixFileMode(scene.Folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
  }

  [Theory]
  [InlineData("/Users/zoe/Downloads", true), InlineData("/Users/zoe/Documents/Games", true), InlineData("/Users/zoe/Desktop", true), InlineData("/Volumes/STICK", true),
   InlineData("/Applications", false), InlineData("/Users/zoe/Applications", false), InlineData("/Users/zoe/Downloads of mine", false), InlineData("/Users/zoe/Games", false)]
  public void TestSomeFoldersArePrivateOnAMac(string folder, bool isPrivate) {
    // Windows writes the names of folders in its own way.
    if (!OperatingSystem.IsWindows()) Installation.IsPrivate(folder, "/Users/zoe").ShouldBe(isPrivate);
  }
}
