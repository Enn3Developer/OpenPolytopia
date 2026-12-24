namespace OpenPolytopia;

using OpenPolytopia.Updates;
using Shouldly;
using UpdateForge;

/// <summary>What the updater does behind the back of who plays, and what it never does without asking.</summary>
public sealed class UpdaterTest : IAsyncLifetime, IDisposable {
  private readonly UpdateTestKit _kit = new();
  private readonly List<Updater> _updaters = [];

  public Task InitializeAsync() {
    UpdateTestKit.Make(_kit.Home, "0.1.0");
    return Task.CompletedTask;
  }

  public async Task DisposeAsync() {
    foreach (var updater in _updaters) await updater.DisposeAsync();
  }

  public void Dispose() => _kit.Dispose();

  private Installation Game => Installation.Of(_kit.Program);
  private Workshop Workshop => new(Game);

  private Updater Open(Habit habit = Habit.OnTheirOwn, string protocol = "1", long? room = null, bool isBlind = true) {
    var courier = new Courier(_kit.Feed, "0.1.0") { Patience = [TimeSpan.FromMilliseconds(5)], Silence = TimeSpan.FromSeconds(1) };
    var updater = new Updater(Game, protocol, _kit.Feed, _kit.Keys, habit, _kit.LogFile, courier) { FirstLook = TimeSpan.Zero, IsBlind = isBlind, RoomIn = _ => room };
    _updaters.Add(updater);
    updater.Start();
    return updater;
  }

  private async Task<UpdateStatus> UntilAsync(Updater updater, Func<UpdateStatus, bool> isDone) {
    for (var end = DateTime.UtcNow.AddSeconds(20); DateTime.UtcNow < end; await Task.Delay(5)) if (updater.Status is var status && isDone(status)) return status;
    throw new TimeoutException($"It's still {updater.Status}\n{_kit.Log}");
  }
  private Task<UpdateStatus> UntilAsync(Updater updater, Stage stage) => UntilAsync(updater, status => status.Stage == stage);

  private bool HasFetched(string what) => _kit.Server.Asked.Any(path => path.Contains(what));

  [Fact]
  public async Task TestEverythingHappensByItself() {
    _kit.Release("0.2.0");
    var updater = Open();
    var status = await UntilAsync(updater, Stage.Ready);
    status.News!.Headlines.ShouldBe(["All about 0.2.0"]);
    status.Total.ShouldBeGreaterThan(0);
    status.Done.ShouldBe(status.Total);
    status.Trouble.ShouldBe(Trouble.None);
    updater.IsWelcome.ShouldBeTrue();
    updater.IsAnotherProtocol.ShouldBeFalse();
    UpdateTestKit.Look(_kit.Home).Keys.ShouldContain($"{UpdateTestKit.DATA}/music.pck", "The game itself hasn't been touched");
    Game.Card!.Version.ShouldBe("0.1.0");
    // Whoever starts the game again finds it ready, also without a connection.
    await updater.DisposeAsync();
    _kit.Server.Feels = (_, _) => new Mood(Status: 503);
    var again = Open();
    await UntilAsync(again, status => status.Stage == Stage.Ready && status.News!.Version == "0.2.0");
    again.IsWelcome.ShouldBeTrue();
  }

  [Fact]
  public async Task TestAnotherProtocolNeedsAYes() {
    _kit.Release("0.2.0", protocol: "2");
    var updater = Open();
    // It's there for when somebody wants it, but nobody puts it in place on their own.
    await UntilAsync(updater, Stage.Ready);
    (updater.IsAnotherProtocol, updater.IsWelcome).ShouldBe((true, false));
    updater.Leave().ShouldBeFalse();
    updater.Agree();
    updater.IsWelcome.ShouldBeTrue();
    // A yes is still a yes tomorrow.
    await updater.DisposeAsync();
    updater = Open();
    await UntilAsync(updater, Stage.Ready);
    updater.IsWelcome.ShouldBeTrue();
  }

  [Fact]
  public async Task TestWhoeverWantsToBeAskedIsAsked() {
    _kit.Release("0.2.0");
    var updater = Open(Habit.AskFirst);
    await UntilAsync(updater, Stage.Found);
    HasFetched("all.pieces").ShouldBeFalse();
    updater.Agree();
    await UntilAsync(updater, Stage.Ready);
    updater.IsWelcome.ShouldBeTrue();
    // Another version would be another question, and this one has been answered.
    _kit.Release("0.3.0");
    var looked = updater.Status.Looked;
    updater.Look();
    (await UntilAsync(updater, status => status.Looked != looked)).News!.Version.ShouldBe("0.2.0");
    updater.IsWelcome.ShouldBeTrue();
  }

  [Fact]
  public async Task TestTheLastVersionIsAlwaysTheLastOne() {
    _kit.Release("0.2.0");
    var updater = Open();
    await UntilAsync(updater, Stage.Ready);
    // Somebody had already forwarded us to the other one.
    var made = _kit.Release("0.3.0");
    updater.Look();
    await UntilAsync(updater, status => status is { Stage: Stage.Ready, News.Version: "0.3.0" });
    UpdateTestKit.Look(Workshop.Next).ShouldBe(UpdateTestKit.Look(made));
    Workshop.ReadJournal()!.To.ShouldBe("0.3.0");
  }

  [Fact]
  public async Task TestNeverMeansNever() {
    _kit.Release("0.2.0");
    var updater = Open(Habit.Never);
    await Task.Delay(150);
    _kit.Server.Asked.ShouldBeEmpty();
    updater.Look();
    await UntilAsync(updater, Stage.Found);
    HasFetched("all.pieces").ShouldBeFalse();
  }

  [Fact]
  public async Task TestSomebodyChangesTheirMindInTheMiddleOfIt() {
    _kit.Release("0.2.0");
    _kit.Server.Feels = (path, from) => path.EndsWith(".pieces") && path.StartsWith("/assets/") ? new Mood(Waits: TimeSpan.FromMilliseconds(700)) : null;
    var updater = Open();
    await UntilAsync(updater, status => status.Stage == Stage.Arriving && status.Total > 0);
    updater.Choose(Habit.Never);
    await UntilAsync(updater, Stage.Resting);
    Directory.Exists(Workshop.Next).ShouldBeFalse("Whoever doesn't want it doesn't want half of it either");
    updater.Choose(Habit.OnTheirOwn);
    await UntilAsync(updater, Stage.Ready);
  }

  [Fact]
  public async Task TestTimeOnlyGoesForward() {
    foreach (var version in (string[])["0.1.0", "0.0.9", "0.1.0-rc.1"]) {
      _kit.Release(version);
      var updater = Open();
      (await UntilAsync(updater, status => status.Looked != null)).Stage.ShouldBe(Stage.Resting, version);
    }
    HasFetched("all.index").ShouldBeFalse();
  }

  [Fact]
  public async Task TestOnlyWhatWasSignedIsUsed() {
    // The news are fine, but somebody has put other files next to them.
    _kit.Release("0.2.0");
    _kit.Release("0.3.0", isLatest: false);
    foreach (var name in (string[])["all.index", "all.pieces"]) File.Copy(Path.Combine(_kit.Releases, "0.3.0", name), Path.Combine(_kit.Releases, "0.2.0", name), overwrite: true);
    var updater = Open();
    await UntilAsync(updater, status => status.Trouble == Trouble.Forged);
    Workshop.ReadJournal().ShouldBeNull();
    // And news that nobody has signed are no news.
    File.WriteAllText(Path.Combine(_kit.Releases, "0.2.0", ReleaseNews.NAME), "{}");
    updater = Open();
    (await UntilAsync(updater, status => status.Trouble == Trouble.Forged)).News.ShouldBeNull();
  }

  [Fact]
  public async Task TestReleasesWithoutNewsAreNotATrouble() {
    _kit.Server.Latest = "0.0.1";
    var updater = Open();
    (await UntilAsync(updater, status => status.Looked != null)).ShouldBe(new UpdateStatus(Stage.Resting, Looked: updater.Status.Looked));
  }

  [Fact]
  public async Task TestWithoutAConnectionItGoesOnLater() {
    var made = _kit.Release("0.2.0");
    _kit.Server.Feels = (_, _) => new Mood(Status: 503);
    var updater = Open();
    (await UntilAsync(updater, status => status.Trouble == Trouble.Offline)).Stage.ShouldBe(Stage.Resting);
    // This time it breaks in the middle.
    _kit.Server.Feels = (path, from) => path.StartsWith("/assets/") && path.EndsWith(".pieces") ? new Mood(CutAfter: 0) : null;
    updater.Look();
    var status = await UntilAsync(updater, status => status is { Trouble: Trouble.Offline, Stage: Stage.Arriving });
    (status.Done, status.Total > 0).ShouldBe((0, true));
    _kit.Server.Feels = (_, _) => null;
    updater.Look();
    await UntilAsync(updater, status => status is { Stage: Stage.Ready, Trouble: Trouble.None });
    UpdateTestKit.Look(Workshop.Next).ShouldBe(UpdateTestKit.Look(made));
  }

  [Fact]
  public async Task TestAFullDiskIsFoundOutBefore() {
    _kit.Release("0.2.0");
    var updater = Open(room: 1000);
    await UntilAsync(updater, status => status.Trouble == Trouble.NoRoom);
    HasFetched("all.pieces").ShouldBeFalse();
  }

  [Fact]
  public async Task TestWhateverHappensThereIsAnAnswer() {
    _kit.Release("0.2.0");
    // Somebody has put a file exactly where the updater wants to work, and then takes the whole game away.
    File.WriteAllText(Workshop.Next[..^"/next".Length], "");
    var updater = Open();
    await UntilAsync(updater, status => status.Trouble != Trouble.None);
    Directory.Delete(_kit.Home, recursive: true);
    updater.Look();
    await Task.Delay(100);
    await UntilAsync(updater, status => status.Trouble != Trouble.None);
    updater.WhatNow.ShouldBe(WhatNow.Leave);
    _kit.Server.Latest = "0.0.1";
    updater.Look();
    // It's still there, and does what one asks it to do.
    await UntilAsync(updater, status => status is { Stage: Stage.Resting, Trouble: Trouble.None, Looked: not null });
  }

  [Fact]
  public async Task TestBrokenPiecesAreCountedAndReplaced() {
    var made = _kit.Release("0.1.0");
    var updater = Open();
    await UntilAsync(updater, status => status.Looked != null);
    updater.CountPieces();
    (await UntilAsync(updater, status => status.Count != null)).Count!.Broken.ShouldBe(0);
    updater.Status.Stage.ShouldBe(Stage.Resting);

    var music = Path.Combine(_kit.Home, UpdateTestKit.DATA, "music.pck");
    File.WriteAllBytes(music, UpdateTestKit.Music("rust"));
    File.Delete(Path.Combine(_kit.Home, UpdateTestKit.DATA, "rules.txt"));
    updater.CountPieces();
    var status = await UntilAsync(updater, Stage.Ready);
    (status.IsRepair, status.Count!.Broken, updater.IsWelcome).ShouldBe((true, 2, true));
    UpdateTestKit.Look(Workshop.Next).ShouldBe(UpdateTestKit.Look(made));
    // Only what is broken has to come again.
    status.Total.ShouldBeLessThan(400_000);
  }

  [Fact]
  public async Task TestTwoCopiesStayOutOfEachOthersWay() {
    _kit.Release("0.2.0");
    using (Workshop.TakeKey()) {
      var updater = Open();
      await UntilAsync(updater, status => status.Trouble == Trouble.OpenTwice);
    }
    var one = Open();
    await UntilAsync(one, Stage.Ready);
    var asked = _kit.Server.Asked.Count(path => path.EndsWith(".index"));
    var other = Open();
    other.Look();
    await UntilAsync(other, Stage.Ready);
    _kit.Server.Asked.Count(path => path.EndsWith(".index")).ShouldBe(asked, "The other one has already done everything");
  }

  [Fact]
  public async Task TestNobodyIsTestedDuringAMatch() {
    _kit.Release("0.2.0");
    var updater = new Updater(Game, "1", _kit.Feed, _kit.Keys, Habit.OnTheirOwn, _kit.LogFile) { FirstLook = TimeSpan.Zero, IsPlaying = true };
    _updaters.Add(updater);
    updater.Start();
    await UntilAsync(updater, Stage.Trying);
    await Task.Delay(200);
    File.Exists(Workshop.WordFile).ShouldBeFalse();
    updater.IsPlaying = false;
    await UntilAsync(updater, Stage.Ready);
    _kit.Log.ShouldContain("0.2.0 starts here");
  }

  [Fact]
  public async Task TestWhoeverHasToDoItByHandHearsAboutItToo() {
    if (OperatingSystem.IsWindows() || Environment.UserName == "root") return;
    _kit.Release("0.2.0");
    File.SetUnixFileMode(_kit.Home, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    try {
      var updater = Open();
      updater.Obstacle.ShouldBe(Obstacle.NotWritable);
      (await UntilAsync(updater, Stage.Found)).News!.Version.ShouldBe("0.2.0");
      updater.Agree();
      updater.CountPieces();
      await Task.Delay(100);
      // Whoever is asked something has another look first, and some computers take their time.
      (await UntilAsync(updater, status => status.Stage != Stage.Looking)).Stage.ShouldBe(Stage.Found);
      updater.Leave().ShouldBeFalse();
      HasFetched("all.index").ShouldBeFalse("Nothing is brought that can't be used");
    }
    finally { File.SetUnixFileMode(_kit.Home, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
  }

  [Fact]
  public void TestACopyThatCantBeReplacedDoesNothing() {
    _kit.Release("0.2.0");
    File.Delete(Path.Combine(_kit.Home, UpdateTestKit.DATA, PackageCard.NAME));
    var updater = Open();
    updater.Obstacle.ShouldBe(Obstacle.NotAPackage);
    updater.Look();
    updater.Agree();
    updater.CountPieces();
    updater.Leave().ShouldBeFalse();
    updater.WhatNow.ShouldBe(WhatNow.Leave);
    _kit.Server.Asked.ShouldBeEmpty();
    // Without a key nobody can be believed, and so nobody is asked.
    UpdateTestKit.Make(_kit.Home, "0.1.0");
    using var nobody = new Keyring();
    new Updater(Game, "1", _kit.Feed, nobody, Habit.OnTheirOwn).Obstacle.ShouldBe(Obstacle.NotAPackage);
  }
}
