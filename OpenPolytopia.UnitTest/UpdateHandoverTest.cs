namespace OpenPolytopia;

using System.Diagnostics;
using OpenPolytopia.Updates;
using Shouldly;

/// <summary>
/// One version hands over to the next one, with real programs that start each other. The one that plays the part of the game is in
/// <c>tools/UpdateForge/StandIn</c>.
/// </summary>
public abstract class UpdateHandoverTests : IDisposable {
  private protected const string MANNERS = $"{UpdateTestKit.DATA}/{Rehearsal.MANNERS}";
  /// <summary>Instead of a time: they play until somebody calls them, see <see cref="Call"/>. No computer is too slow for that.</summary>
  private protected const int UNTIL_CALLED = -1;

  private protected readonly UpdateTestKit _kit = new();
  private protected readonly SortedDictionary<string, string> _old;

  protected UpdateHandoverTests() {
    UpdateTestKit.Make(_kit.Home, "0.1.0", ("old.txt", "0.2.0 doesn't have this any more"u8.ToArray()));
    File.WriteAllText(Path.Combine(_kit.Home, "holiday.jpg"), "not ours");
    _old = UpdateTestKit.Look(_kit.Home);
  }

  public void Dispose() {
    _kit.Dispose();
    GC.SuppressFinalize(this);
  }

  private protected SortedDictionary<string, string> Home => UpdateTestKit.Look(_kit.Home, isHiddenToo: false);
  private protected Workshop Workshop => new(Installation.Of(_kit.Program));
  private protected static byte[] Bytes(string text) => System.Text.Encoding.UTF8.GetBytes(text);

  /// <summary>Somebody starts the game.</summary>
  /// <param name="isNow">Whether it restarts by itself as soon as there is something new. Without this it waits for the next time.</param>
  /// <param name="patience">How many seconds a new version has for its first screen.</param>
  /// <param name="stay">How many milliseconds they play, or <see cref="UNTIL_CALLED"/>.</param>
  /// <param name="late">How many milliseconds go by between the moment when it finds out what it is and the one when it looks around.</param>
  private protected Process Start(bool isNow = false, int patience = 20, int stay = 0, int late = 0) =>
    Process.Start(new ProcessStartInfo(_kit.Program, [
      .. Rehearsal.Write(_kit.Server.Address, _kit.Key, _kit.LogFile, isNow, patience: patience),
      $"--stay={(stay == UNTIL_CALLED ? "called" : stay)}", $"--late={late}"
    ]))!;

  /// <summary>Everybody who is waiting for it can go on.</summary>
  private protected void Call() => File.WriteAllText($"{_kit.LogFile}.called", "");

  /// <summary>Gives the old version some manners.</summary>
  private protected void Behave(string manners) {
    File.Delete(Path.Combine(_kit.Home, "holiday.jpg"));
    UpdateTestKit.Make(_kit.Home, "0.1.0", (MANNERS, Bytes(manners)));
    File.WriteAllText(Path.Combine(_kit.Home, "holiday.jpg"), "not ours");
  }

  /// <summary>Somebody plays for a while, and the new version is ready when they leave.</summary>
  private protected void PlayUntilReady(string version) {
    Start().WaitForExit();
    Workshop.ReadJournal().ShouldNotBeNull(_kit.Log);
    (Workshop.ReadJournal()!.Phase, Workshop.ReadJournal()!.To).ShouldBe((Phase.Ready, version));
  }

  /// <summary>Puts the new version in place without starting it, as if the power had gone in that moment.</summary>
  private protected Journal PutInPlace(string version) {
    PlayUntilReady(version);
    return new Installer(Installation.Of(_kit.Program), Workshop, line => Handover.Write(_kit.LogFile, line)).Swap(Workshop.ReadJournal()!, () => true)!;
  }

  /// <summary>Something happens to one file. On Linux it can be a second name for another one, and that one is still as it was.</summary>
  private protected static void Break(string file) {
    File.Delete(file);
    File.WriteAllText(file, "eaten by mice");
  }

  /// <summary>Everybody who is still there and has to do with this copy of the game.</summary>
  private protected List<Process> Crowd() => [.. Process.GetProcessesByName("StandIn").Where(process => {
    try { return process.MainModule?.FileName.Contains(Path.GetFileName(Path.GetDirectoryName(_kit.Home)!), StringComparison.Ordinal) == true; }
    catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
  })];
  private protected bool Nobody() {
    for (var end = DateTime.UtcNow.AddSeconds(8); DateTime.UtcNow < end; Thread.Sleep(50)) if (Crowd().Count == 0) return true;
    return false;
  }
  private protected void Tell(string signal) {
    foreach (var process in Crowd()) using (process) Process.Start("/bin/kill", [signal, $"{process.Id}"]).WaitForExit();
  }

  private protected static void Until(Func<bool> isDone, Func<string> otherwise) {
    for (var end = DateTime.UtcNow.AddSeconds(25); DateTime.UtcNow < end; Thread.Sleep(20)) if (isDone()) return;
    throw new TimeoutException(otherwise());
  }

  private protected void UntilLog(string line, int times = 1) => Until(() => _kit.Log.Split('\n').Count(said => said.Contains(line)) >= times, () => $"'{line}' never came:\n{_kit.Log}");
  private protected void UntilTidy() => Until(() => !Workshop.Exists, () => $"The workshop is still there: {string.Join(", ", Directory.EnumerateFileSystemEntries(Installation.Of(_kit.Program).Workshop))}\n{_kit.Log}");

  private protected void ShouldBe(string made) {
    var now = Home;
    now.Remove("holiday.jpg").ShouldBeTrue("It wasn't ours");
    now.ShouldBe(UpdateTestKit.Look(made));
  }
}

/// <summary>Everything goes as it should.</summary>
public sealed class UpdateHandoverTest : UpdateHandoverTests {
  [Fact]
  public void TestTheNewVersionIsThereTheNextTime() {
    var made = _kit.Release("0.2.0", more: ("fonts/new.ttf", Bytes("new")));
    PlayUntilReady("0.2.0");
    // Whoever stops playing has nothing to do with it any more: nobody is left behind, and nothing has changed.
    Workshop.ReadJournal()!.IsWelcome.ShouldBeTrue();
    Installation.Of(_kit.Program).IsFree().ShouldBeTrue();
    Workshop.IsSomebodyAtWork.ShouldBeFalse();
    Home.ShouldBe(_old);
    // The old one is what they start, and the new one is what they get.
    Start().WaitForExit(15000).ShouldBeTrue();
    UntilLog("0.2.0 works");
    UntilTidy();
    ShouldBe(made);
    _kit.Log.Split('\n').Count(line => line.Contains("PLAYING 0.1.0")).ShouldBe(1);
    _kit.Log.Split('\n').Count(line => line.Contains("PLAYING 0.2.0")).ShouldBe(1);
    _kit.Log.ShouldNotContain("It didn't work");
  }

  [Fact]
  public void TestRestartNow() {
    var made = _kit.Release("0.2.0");
    using var old = Start(isNow: true);
    UntilLog("DONE 0.2.0 Resting");
    UntilLog("CLOSED 0.2.0");
    UntilTidy();
    ShouldBe(made);
    old.HasExited.ShouldBeTrue();
    // And again, from there to the next one.
    made = _kit.Release("0.3.0");
    using var again = Start(isNow: true);
    UntilLog("CLOSED 0.3.0");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestWhatIsPutInPlaceIsLookedAtOnceMore() {
    var made = _kit.Release("0.2.0");
    PlayUntilReady("0.2.0");
    // An antivirus has taken something away while nobody was looking.
    File.Delete(Path.Combine(Workshop.Next, "StandIn.dll"));
    Start();
    UntilLog("aren't what they were any more");
    _kit.Log.ShouldNotContain("The journal is written");
    // They play with what they have. Meanwhile it's put together again, and this time it gets in.
    UntilLog("CLOSED 0.1.0", 2);
    Home.ShouldBe(_old);
    Start();
    UntilLog("0.2.0 works");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestTheLogDoesNotGrowForever() {
    File.WriteAllText(_kit.LogFile, new string('x', 600_000));
    Handover.Write(_kit.LogFile, "short again");
    new FileInfo(_kit.LogFile).Length.ShouldBeLessThan(200);
    Handover.Write(null, "nobody reads this");
    Handover.Write(_kit.Home, "a folder isn't a log");
  }
}

/// <summary>The new version is no good, or nobody lets it in.</summary>
public sealed class UpdateComebackTest : UpdateHandoverTests {
  [Theory]
  [InlineData("crash", true), InlineData("crash", false), InlineData("hang", true), InlineData("falls", false), InlineData("stuck", false)]
  public void TestAVersionThatDoesNotWorkComesBack(string manners, bool isNow) {
    _kit.Release("0.2.0", more: (MANNERS, Bytes(manners)));
    // The stand-in only fails with its first screen, or long before its first line, and not when it's tried: like a game on a
    // computer with a strange graphics card.
    if (!isNow) PlayUntilReady("0.2.0");
    using var old = Start(isNow, patience: 1);
    // The old one starts by itself, and knows what has happened. It doesn't try that version again.
    UntilLog("0.2.0 is in place");
    UntilLog("DONE 0.1.0 Returned 0.2.0 DoesNotStart");
    Home.ShouldBe(_old);
    Workshop.ReadRefusal()!.Version.ShouldBe("0.2.0");
    UntilLog("CLOSED 0.1.0", isNow ? 1 : 2);
    // Whatever was hanging isn't left behind.
    Nobody().ShouldBeTrue(_kit.Log);
    Start(isNow: true).WaitForExit();
    Home.ShouldBe(_old);
    // The next one is another story.
    var made = _kit.Release("0.2.1");
    using var next = Start(isNow: true);
    UntilLog("CLOSED 0.2.1");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestAnAntivirusDoesNotTakeTheOldVersionToo() {
    _kit.Release("0.2.0", more: (MANNERS, Bytes("hang")));
    PlayUntilReady("0.2.0");
    Start(patience: 2);
    // It takes something out of the folder that has just changed places, and that is how one could tell it from the old one.
    UntilLog("PLAYING 0.2.0");
    File.Delete(Path.Combine(_kit.Home, UpdateTestKit.DATA, "rules.txt"));
    UntilLog("DONE 0.1.0 Returned 0.2.0 DoesNotStart");
    Home.ShouldBe(_old);
  }

  [Fact]
  public void TestSomebodyNoticesThatWhoeverIsSentIsGone() {
    var made = _kit.Release("0.2.0");
    PlayUntilReady("0.2.0");
    // Only the copy that does the work: programs in hidden folders look suspicious. On Linux its files are the ones of the other copy too.
    Break(Path.Combine(Workshop.Runner, "StandIn.dll"));
    Start().WaitForExit();
    // Nobody waits in front of an empty screen, and the next time there is another one.
    _kit.Log.ShouldContain("Whoever was sent has never said hello");
    _kit.Log.ShouldContain("CLOSED 0.1.0");
    Home.ShouldBe(_old);
    Start();
    UntilLog("0.2.0 works");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestWhoeverNeverSaysHelloGetsASecondChanceButNotAThirdOne() {
    _kit.Release("0.2.0", more: (MANNERS, Bytes("lost")));
    PlayUntilReady("0.2.0");
    // The first time it's put together again. The second time the player gets to know it, and nobody asks any more.
    Start().WaitForExit();
    Workshop.ReadJournal()!.Phase.ShouldBe(Phase.Ready);
    Workshop.ReadRefusal().ShouldBeNull();
    Start().WaitForExit();
    _kit.Log.ShouldContain("DONE 0.1.0 Returned 0.2.0 DoesNotStart");
    Start().WaitForExit();
    _kit.Log.Split('\n').Count(line => line.Contains("has never said hello")).ShouldBe(2);
    UntilLog("CLOSED 0.1.0", 4);
    Home.ShouldBe(_old);
  }

  [Fact]
  public void TestAfterSomeTriesItIsLeftAlone() {
    _kit.Release("0.2.0");
    PlayUntilReady("0.2.0");
    // Somebody was sent twice, said hello, and was never seen again.
    Workshop.Write(Workshop.ReadJournal()! with { Tries = 2 });
    using var game = Start(stay: 1000);
    UntilLog("DONE 0.1.0 Returned 0.2.0 Held");
    // They go on with what they have, and nobody else has to wait for them.
    (Workshop.IsTurnTaken, game.HasExited).ShouldBe((false, false));
    Home.ShouldBe(_old);
  }

  [Fact]
  public void TestAComputerMaySleep() {
    if (OperatingSystem.IsWindows()) return;
    var made = _kit.Release("0.2.0", more: (MANNERS, Bytes("screen=700")));
    PlayUntilReady("0.2.0");
    Start(patience: 2);
    UntilLog("PLAYING 0.2.0");
    // Somebody closes the lid in this moment, and opens it much later.
    Tell("-STOP");
    Thread.Sleep(2500);
    Tell("-CONT");
    UntilLog("0.2.0 works");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestNobodyIsThrownOutOfAGameThatWorks() {
    if (OperatingSystem.IsWindows() || Environment.UserName == "root") return;
    var made = _kit.Release("0.2.0", more: (MANNERS, Bytes("screen=300")));
    PlayUntilReady("0.2.0");
    Start(patience: 1, stay: 3000);
    UntilLog("PLAYING 0.2.0");
    // The first screen is there, and it can't be written down: here because nobody may write, but a full disk does the same.
    var workshop = Installation.Of(_kit.Program).Workshop;
    const UnixFileMode reading = UnixFileMode.UserRead | UnixFileMode.UserExecute;
    File.SetUnixFileMode(workshop, reading);
    try {
      UntilLog("0.2.0 works, and it can't be written down");
      Thread.Sleep(1500);
    }
    finally { File.SetUnixFileMode(workshop, reading | UnixFileMode.UserWrite); }
    // As soon as it can be written down it is.
    UntilLog("0.2.0 works", 2);
    UntilLog("CLOSED 0.2.0");
    _kit.Log.ShouldNotContain("Nobody has seen a first screen");
    ShouldBe(made);
  }

  [Fact]
  public void TestAVersionThatDoesNotSayAWordIsNeverPutInPlace() {
    _kit.Release("0.2.0", more: (MANNERS, Bytes("mute")));
    Start(isNow: true).WaitForExit();
    _kit.Log.ShouldContain("DONE 0.1.0 Returned 0.2.0 DoesNotStart");
    _kit.Log.ShouldNotContain("The journal is written");
    Home.ShouldBe(_old);
    Workshop.HasLeftovers.ShouldBeFalse();
  }

  [Fact]
  public void TestWhenTheSystemSaysNoNothingIsLost() {
    if (OperatingSystem.IsWindows() || Environment.UserName == "root") return;
    _kit.Release("0.2.0");
    PlayUntilReady("0.2.0");
    // From one moment to the next nobody may change anything there, like when macOS protects its applications.
    const UnixFileMode reading = UnixFileMode.UserRead | UnixFileMode.UserExecute;
    File.SetUnixFileMode(_kit.Home, reading);
    try {
      Start();
      UntilLog("It didn't work");
      UntilLog("CLOSED 0.1.0", 2);
      Home.ShouldBe(_old);
      Workshop.ReadRefusal().ShouldBe(new Refusal("0.2.0", Trouble.Forbidden));
      // The new version is still there for whoever wants to put it in place by hand, and it isn't thrown away either.
      Packer.FilesIn(Workshop.Runner).ShouldNotBeEmpty();
    }
    finally { File.SetUnixFileMode(_kit.Home, reading | UnixFileMode.UserWrite); }
    Start().WaitForExit();
    _kit.Log.ShouldContain("DONE 0.1.0 Returned 0.2.0 Forbidden");
    Packer.FilesIn(Workshop.Runner).ShouldNotBeEmpty();
    // Whoever has done it by hand doesn't need it any more.
    UpdateTestKit.Make(_kit.Home, "0.2.0");
    Start().WaitForExit();
    UntilTidy();
  }
}

/// <summary>Somebody else is there, and has no business there any more.</summary>
public sealed class UpdateCrowdTest : UpdateHandoverTests {
  [Fact]
  public void TestNothingMovesUntilTheLastCopyIsClosed() {
    // The first one has looked before there was anything, and is still open.
    using var other = Start(stay: UNTIL_CALLED);
    UntilLog("DONE 0.1.0 Resting");
    var made = _kit.Release("0.2.0");
    // The one who wants to restart finds out while there is still a window to say it in.
    Start(isNow: true).WaitForExit();
    _kit.Log.ShouldContain("DONE 0.1.0 Ready 0.2.0 OpenTwice");
    // Whoever starts another copy while the first one is open only wants to play, and gets the same version.
    Start().WaitForExit();
    UntilLog("CLOSED 0.1.0", 2);
    other.HasExited.ShouldBeFalse();
    Home.ShouldBe(_old);
    Call();
    other.WaitForExit();
    Start();
    UntilLog("0.2.0 works");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestWhoeverClicksTwiceGetsOneGame() {
    var made = _kit.Release("0.2.0", more: (MANNERS, Bytes("engine=400 screen=called")));
    PlayUntilReady("0.2.0");
    // Everything is slow the first time, because an antivirus looks at all of it, and nobody knows whether the first click was heard.
    var clicks = new List<Process> { Start() };
    Until(() => Workshop.IsTurnTaken || Workshop.ReadJournal() is not { Phase: Phase.Ready }, () => _kit.Log);
    foreach (var pause in (int[])[0, 100, 200, 300]) {
      Thread.Sleep(pause);
      clicks.Add(Start());
    }
    // As long as there is nothing to see, whoever comes finds out that somebody is at it, and leaves again.
    UntilLog("PLAYING 0.2.0");
    foreach (var click in clicks.Where(click => !_kit.Log.Contains($"[{click.Id}] PLAYING")))
      click.WaitForExit(15000).ShouldBeTrue(_kit.Log);
    Call();
    UntilLog("CLOSED 0.2.0");
    foreach (var click in clicks) using (click) click.WaitForExit(15000).ShouldBeTrue();
    UntilTidy();
    ShouldBe(made);
    _kit.Log.Split('\n').Count(line => line.Contains("PLAYING")).ShouldBe(2, $"The first time, and once more now\n{_kit.Log}");
  }

  [Fact]
  public void TestWhoeverHangsOnTheWayOutDoesNotKeepEverybodyOut() {
    Behave("leave=600000");
    var made = _kit.Release("0.2.0");
    PlayUntilReady("0.2.0");
    // It has said goodbye, and never closes.
    using var hung = Start(patience: 5);
    UntilLog("The old version doesn't find the way out");
    UntilLog("0.2.0 works");
    UntilTidy();
    ShouldBe(made);
    hung.HasExited.ShouldBeTrue();
  }

  [Fact]
  public void TestSomebodyWhoIsNeverComingBackDoesNotKeepEverybodyOut() {
    _kit.Release("0.2.0");
    PlayUntilReady("0.2.0");
    // Somebody has their turn, and nobody looks after them.
    using (Workshop.TakeTurn()) {
      Start().WaitForExit(15000).ShouldBeTrue();
      UntilLog("CLOSED 0.1.0", 2);
    }
    Start();
    UntilLog("0.2.0 works");
  }

  [Fact]
  public void TestWhoeverComesInTheMiddleOfItIsNotForgotten() {
    var workshop = Workshop;
    workshop.Open();
    using (workshop.StartWork())
    using (workshop.TakeKey())
    using (workshop.TakeTurn()) {
      workshop.Write(new Journal("0.1.0", "0.2.0", Phase.Swapping, []));
      // They don't wait in there, where they would be in the way, and it isn't played either.
      Start().WaitForExit(10000).ShouldBeTrue();
      _kit.Log.ShouldNotContain("PLAYING");
    }
    // Whoever was at it has nothing to put in place, and goes back. Then they start the game, once for everybody.
    new Handover(Installation.Of(_kit.Program), _kit.LogFile).Run(new Errand(ErrandKind.Install, _kit.Program, Arguments: [.. Rehearsal.Write(_kit.Server.Address, _kit.Key, _kit.LogFile, isNow: false)]));
    UntilLog("CLOSED 0.1.0");
    _kit.Log.Split('\n').Count(line => line.Contains("PLAYING")).ShouldBe(1);
  }
}

/// <summary>Somebody starts the game in the very moment in which it changes.</summary>
public sealed class UpdateRaceTest : UpdateHandoverTests {
  /// <summary>
  /// The new version falls over in its engine, and that is what somebody watches for. A second click right before the swap has started
  /// the old program, that finds the files of the new version and works very well with them: it must not pass in the name of the other one.
  /// </summary>
  [Theory]
  [InlineData(100), InlineData(250), InlineData(350), InlineData(450), InlineData(600)]
  public void TestOnlyTheNewVersionCanPassItsTrial(int pause) {
    // On Windows nobody can replace a program that is running, and it waits for them.
    if (OperatingSystem.IsWindows()) return;
    Behave("engine=400");
    var old = Home;
    _kit.Release("0.2.0", more: (MANNERS, Bytes("engine=100 falls")));
    PlayUntilReady("0.2.0");
    using var first = Start();
    Thread.Sleep(pause);
    using var second = Start();
    UntilLog("0.2.0 is in place");
    UntilLog("DONE 0.1.0 Returned 0.2.0 DoesNotStart");
    Home.ShouldBe(old);
    _kit.Log.ShouldNotContain("when it was started");
  }

  /// <summary>
  /// Somebody clicks in the very moment in which the files change places: they get the old program, and it wakes up among the files of the
  /// new one.
  /// </summary>
  [Theory]
  [InlineData(300), InlineData(700), InlineData(1100), InlineData(2500)]
  public void TestAnOldVersionThatWakesUpInANewOneDoesNoHarm(int late) {
    // On Windows nobody can replace a program that is running, and it waits for them.
    if (OperatingSystem.IsWindows()) return;
    var made = _kit.Release("0.2.0", more: (MANNERS, Bytes("engine=300 screen=300")));
    PlayUntilReady("0.2.0");
    // It knows what it is, and hasn't told anybody yet that it's there: as far as the others can see nobody plays.
    using var sleepy = Start(late: late);
    Thread.Sleep(200);
    using var game = Start(stay: UNTIL_CALLED);
    UntilLog("PLAYING 0.2.0");
    sleepy.WaitForExit(15000).ShouldBeTrue();
    Call();
    UntilLog("CLOSED 0.2.0");
    UntilTidy();
    ShouldBe(made);
    _kit.Log.Split('\n').Count(line => line.Contains("PLAYING")).ShouldBe(2, $"The first time, and once more now\n{_kit.Log}");
  }
}

/// <summary>The power went, or something like that, and somebody has to find out where things were left.</summary>
public sealed class UpdatePowerCutTest : UpdateHandoverTests {
  [Fact]
  public void TestSomebodyFinishesWhatWasLeftHalfDone() {
    var made = _kit.Release("0.2.0");
    // The power goes in the middle of it: the program is still the old one, everything else is new.
    var journal = PutInPlace("0.2.0");
    var program = journal.Units[^1];
    File.Move(_kit.Program, Path.Combine(Workshop.Next, program.Name));
    File.Copy(Path.Combine(Workshop.Before, program.Name), _kit.Program);
    Workshop.Write(journal with { Phase = Phase.Swapping });
    Start();
    UntilLog("0.2.0 works");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestANewVersionThatNobodyWatchesGetsSomebody() {
    var made = _kit.Release("0.2.0");
    // It's in place, and then the power goes before anybody has started it.
    PutInPlace("0.2.0");
    Start(stay: 300);
    UntilLog("0.2.0 works");
    UntilLog("CLOSED 0.2.0");
    UntilTidy();
    ShouldBe(made);
    _kit.Log.Split('\n').Count(line => line.Contains("PLAYING 0.2.0")).ShouldBe(1, "Whoever watches doesn't start another one");
  }

  [Fact]
  public void TestWhoeverWatchesCanEndTheGameThatHasSentThem() {
    _kit.Release("0.2.0", more: (MANNERS, Bytes("hang")));
    // The power goes after the swap, and the next day it hangs. The one who watches is its own child.
    PutInPlace("0.2.0");
    using var hung = Start(patience: 1);
    UntilLog("DONE 0.1.0 Returned 0.2.0 DoesNotStart");
    hung.HasExited.ShouldBeTrue();
    Home.ShouldBe(_old);
  }

  [Fact]
  public void TestTheDiskMayForgetTheLastThingItWasTold() {
    _kit.Release("0.2.0");
    // The journal has arrived on the disk, and the new names of the files haven't.
    PlayUntilReady("0.2.0");
    Workshop.Write(Workshop.ReadJournal()! with { Phase = Phase.OnTrial });
    Start();
    UntilLog("CLOSED 0.1.0", 2);
    Home.ShouldBe(_old);
  }

  [Fact]
  public void TestACopyThatWasReplacedByHandHasNoMemories() {
    _kit.Release("0.2.0");
    PutInPlace("0.2.0");
    UpdateTestKit.Make(_kit.Home, "0.9.0");
    Start().WaitForExit();
    _kit.Log.ShouldContain("PLAYING 0.9.0");
    UntilTidy();
  }

  [Fact]
  public void TestWhoeverIsSentMayNotComeBack() {
    _kit.Release("0.2.0");
    // The power went, and after that the one who should finish it doesn't work any more either.
    Workshop.Write(PutInPlace("0.2.0") with { Phase = Phase.Swapping });
    Break(Path.Combine(Workshop.Runner, "StandIn.dll"));
    // Windows doesn't let anybody move the folder that they are in: there it's played as it is.
    if (OperatingSystem.IsWindows()) return;
    Start().WaitForExit();
    _kit.Log.ShouldNotContain("PLAYING 0.2.0");
    UntilLog("CLOSED 0.1.0", 2);
    Home.ShouldBe(_old);
  }

  [Fact]
  public void TestWithBadLuckThereIsStillAGame() {
    var workshop = Workshop;
    workshop.Open();
    // The journal says that somebody was at it, and there is nobody left who could go on, nor anything to go on with.
    workshop.Write(new Journal("0.1.0", "0.2.0", Phase.Swapping, [new Unit("StandIn.dll", "StandIn.dll", true, true)]));
    Start();
    UntilLog("CLOSED 0.1.0");
    Home.ShouldBe(_old);
    // And a journal that nobody can read is no journal.
    workshop.Open();
    File.WriteAllText(Path.Combine(Installation.Of(_kit.Program).Workshop, "journal.json"), "{\"from\":");
    Start().WaitForExit();
    UntilLog("CLOSED 0.1.0", 2);
  }
}
