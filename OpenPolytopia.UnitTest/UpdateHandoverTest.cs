namespace OpenPolytopia;

using System.Diagnostics;
using OpenPolytopia.Updates;
using Shouldly;
using UpdateForge;

/// <summary>
/// One version hands over to the next one, with real programs that start each other. The one that plays the part of the game is in
/// <c>tools/UpdateForge/StandIn</c>.
/// </summary>
public abstract class UpdateHandoverTests : IDisposable {
  private protected const string MANNERS = $"{UpdateTestKit.DATA}/{Rehearsal.MANNERS}";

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

  private protected SortedDictionary<string, string> Home => new(UpdateTestKit.Look(_kit.Home).Where(file => !file.Key.StartsWith('.')).ToDictionary(), StringComparer.Ordinal);
  private protected Workshop Workshop => new(Installation.Of(_kit.Program));
  private protected static byte[] Bytes(string text) => System.Text.Encoding.UTF8.GetBytes(text);

  /// <summary>Somebody starts the game.</summary>
  /// <param name="isNow">Whether it restarts by itself as soon as there is something new. Without this it's put in place on the way out.</param>
  /// <param name="patience">How many seconds a new version has for its first screen.</param>
  /// <param name="stay">How many milliseconds they play.</param>
  private protected Process Start(bool isNow = false, int patience = 20, int stay = 0) =>
    Process.Start(new ProcessStartInfo(_kit.Program, [.. Rehearsal.Write(_kit.Server.Address, _kit.Key, _kit.LogFile, isNow, patience: patience), $"--stay={stay}"]))!;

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
  public void TestTheNewVersionTakesOverWhenTheGameIsClosed() {
    var made = _kit.Release("0.2.0", more: ("fonts/new.ttf", Bytes("new")));
    Start().WaitForExit();
    UntilLog("0.2.0 is in place");
    ShouldBe(made);
    // It isn't started by anybody: that is up to who plays, and it's still on trial.
    _kit.Log.ShouldNotContain("PLAYING 0.2.0");
    Workshop.ReadJournal()!.Phase.ShouldBe(Phase.OnTrial);
    Start();
    UntilLog("PASSED 0.2.0");
    UntilTidy();
    ShouldBe(made);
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
    using var game = Start(stay: 700);
    UntilLog("DONE 0.1.0 Ready 0.2.0");
    // An antivirus has taken something away while nobody was looking.
    File.Delete(Path.Combine(Workshop.Next, "StandIn.dll"));
    UntilLog("aren't what they were any more");
    Home.ShouldBe(_old);
    _kit.Log.ShouldNotContain("The journal is written");
    // The next time it's put together again, and this time it gets in.
    Start(isNow: true);
    UntilLog("CLOSED 0.2.0");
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
  [InlineData("crash", true), InlineData("crash", false), InlineData("hang", true)]
  public void TestAVersionThatDoesNotWorkComesBack(string manners, bool isNow) {
    _kit.Release("0.2.0", more: (MANNERS, Bytes(manners)));
    // The stand-in only fails with its first screen, and not when it's tried: like a game on a computer with a strange graphics card.
    using var old = Start(isNow, patience: 1);
    if (!isNow) {
      UntilLog("0.2.0 is in place");
      Start(patience: 1);
    }
    // The old one starts by itself, and knows what has happened. It doesn't try that version again.
    UntilLog("PLAYING 0.2.0");
    UntilLog("DONE 0.1.0 Returned 0.2.0 DoesNotStart");
    Home.ShouldBe(_old);
    Workshop.ReadRefusal()!.Version.ShouldBe("0.2.0");
    UntilLog("CLOSED 0.1.0", isNow ? 1 : 2);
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
    using var game = Start(stay: 700);
    UntilLog("DONE 0.1.0 Ready 0.2.0");
    // From one moment to the next nobody may change anything there, like when macOS protects its applications.
    const UnixFileMode reading = UnixFileMode.UserRead | UnixFileMode.UserExecute;
    File.SetUnixFileMode(_kit.Home, reading);
    try {
      UntilLog("It didn't work");
      UntilLog("Everything else goes away");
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

/// <summary>Somebody else is there, or was there before and has left things half done.</summary>
public sealed class UpdateCrowdTest : UpdateHandoverTests {
  [Fact]
  public void TestNothingMovesUntilTheLastCopyIsClosed() {
    // The first one has looked before there was anything, and is still open.
    using var other = Start(stay: 2000);
    UntilLog("DONE 0.1.0 Resting");
    var made = _kit.Release("0.2.0");
    // The one who wants to restart finds out while there is still a window to say it in.
    Start(isNow: true).WaitForExit();
    _kit.Log.ShouldContain("DONE 0.1.0 Ready 0.2.0 OpenTwice");
    Home.ShouldBe(_old);
    // It's put in place on the way out all the same, but only when the other one is gone too.
    UntilLog("0.2.0 is in place");
    other.HasExited.ShouldBeTrue();
    ShouldBe(made);
  }

  [Fact]
  public void TestWhoeverComesInTheMiddleOfItWaitsOutside() {
    var workshop = Workshop;
    workshop.Open();
    using (workshop.TakeKey()) {
      workshop.Write(new Journal("0.1.0", "0.2.0", Phase.Swapping, []));
      using var early = Start();
      Until(() => workshop.IsWished, () => "Nobody wants to play");
      // Nobody holds the game while they wait, and it isn't played either.
      Installation.Of(_kit.Program).IsFree().ShouldBeTrue();
      workshop.TakeWish().ShouldBeTrue();
      early.WaitForExit(5000).ShouldBeTrue();
      _kit.Log.ShouldNotContain("PLAYING");
      // This time they leave without having seen that somebody was there.
      using var late = Start();
      Until(() => workshop.IsWished, () => "Nobody wants to play");
      workshop.Clear();
      workshop.TryWish();
    }
    UntilLog("CLOSED 0.1.0");
  }

  [Fact]
  public void TestSomebodyFinishesWhatWasLeftHalfDone() {
    var made = _kit.Release("0.2.0");
    Start().WaitForExit();
    UntilLog("0.2.0 is in place");
    Until(() => Workshop.TakeKey() is { } key && LetGo(key), () => "Somebody is still there");
    // As if the power had gone in the middle: the program is still the old one, everything else is new.
    var journal = Workshop.ReadJournal()!;
    var program = journal.Units[^1];
    File.Move(_kit.Program, Path.Combine(Workshop.Next, program.Name));
    File.Copy(Path.Combine(Workshop.Before, program.Name), _kit.Program);
    Workshop.Write(journal with { Phase = Phase.Swapping });
    using var next = Start();
    UntilLog("PASSED 0.2.0");
    UntilTidy();
    ShouldBe(made);
  }

  [Fact]
  public void TestACopyThatWasReplacedByHandHasNoMemories() {
    _kit.Release("0.2.0");
    Start().WaitForExit();
    UntilLog("0.2.0 is in place");
    UpdateTestKit.Make(_kit.Home, "0.9.0");
    Start().WaitForExit();
    _kit.Log.ShouldContain("PLAYING 0.9.0");
    UntilTidy();
  }

  [Fact]
  public void TestWhoeverIsSentMayNotComeBack() {
    _kit.Release("0.2.0");
    Start().WaitForExit();
    UntilLog("0.2.0 is in place");
    Until(() => Workshop.TakeKey() is { } key && LetGo(key), () => "Somebody is still there");
    // The power went, and after that the one who should finish it doesn't work any more either.
    Workshop.Write(Workshop.ReadJournal()! with { Phase = Phase.Swapping });
    // On Linux it's a second name for the file of the game itself: only this one is gone.
    var eaten = Path.Combine(Workshop.Runner, "StandIn.dll");
    File.Delete(eaten);
    File.WriteAllText(eaten, "eaten by mice");
    Start().WaitForExit();
    _kit.Log.ShouldNotContain("PLAYING 0.2.0");
    // The first time somebody else was asked. The second time there is no waiting for them.
    Start().WaitForExit();
    UntilLog("CLOSED 0.1.0", 2);
    Home.ShouldBe(_old);
  }

  private static bool LetGo(IDisposable key) {
    key.Dispose();
    return true;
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
