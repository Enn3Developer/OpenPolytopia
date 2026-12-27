// cspell:ignore xattr
namespace OpenPolytopia;

using System.Diagnostics;
using OpenPolytopia.Updates;
using Shouldly;
using UpdateForge;

/// <summary>A new version is put together from what is here and from what arrives, over connections that have better things to do.</summary>
public sealed class UpdateCourierTest : IDisposable {
  private static readonly TimeSpan[] _hurry = [.. Enumerable.Repeat(TimeSpan.FromMilliseconds(5), 4)];

  private static readonly Dictionary<string, string> _nothing = [];

  private readonly UpdateTestKit _kit = new();
  private readonly string _new;
  private readonly PackageIndex _index;
  private readonly List<Courier.Part> _all;

  public UpdateCourierTest() {
    UpdateTestKit.Make(_kit.Home, "0.1.0");
    _new = _kit.Release("0.2.0");
    _index = PackageIndex.Read(File.ReadAllBytes(Path.Combine(_kit.Releases, "0.2.0", "all.index")));
    using var nothing = new Assembler(_index, Next);
    _all = [.. nothing.Missing()];
  }

  public void Dispose() => _kit.Dispose();

  private string Next => Path.Combine(_kit.Home, "next");
  private Uri Pieces => _kit.Feed.FileOf("0.2.0", "all.pieces");
  private Courier NewCourier() => new(_kit.Feed, "0.1.0") { Patience = _hurry, Silence = TimeSpan.FromMilliseconds(400) };

  /// <summary>Puts the new version together. Returns how much had to come from the server.</summary>
  private async Task<long> AssembleAsync(Installation? from = null) {
    using var courier = NewCourier();
    using var assembler = new Assembler(_index, Next);
    assembler.TakeWhatIsHere(from?.Files() ?? _nothing, default);
    var parts = assembler.Missing();
    await courier.FetchAsync(Pieces, parts, assembler.Receive, default);
    assembler.Finish(default);
    UpdateTestKit.Look(Next).ShouldBe(UpdateTestKit.Look(_new));
    if (!OperatingSystem.IsWindows()) File.GetUnixFileMode(Path.Combine(Next, _index.Files.Single(file => file.Runs).Path)).HasFlag(UnixFileMode.UserExecute).ShouldBeTrue();
    return parts.Sum(part => (long)part.Length);
  }

  [Fact]
  public async Task TestOnlyWhatIsNewIsDownloaded() {
    var everything = await AssembleAsync();
    everything.ShouldBe(_index.Pieces.Sum(piece => (long)piece.Packed));
    Directory.Delete(Next, recursive: true);
    // Two versions in a row differ in a few words, in the middle of a big file.
    var update = await AssembleAsync(Installation.Of(_kit.Program));
    update.ShouldBeInRange(1, everything / 4);
    // And what is already in its place is nobody's business any more, also with something of another time next to it.
    File.WriteAllText(Path.Combine(Next, "old.txt"), "");
    (await AssembleAsync()).ShouldBe(0);
  }

  [Fact]
  public void TestNobodyLooksAtTheFilesOfOthers() {
    File.WriteAllText(Path.Combine(_kit.Home, "diary.txt"), "private");
    var renamed = Path.Combine(_kit.Home, "My game");
    File.Move(_kit.Program, renamed);
    var files = Installation.Of(renamed).Files();
    files.Values.ShouldNotContain(path => path.EndsWith("diary.txt"));
    files.Values.ShouldContain(renamed);
    files.Values.ShouldAllBe(path => File.Exists(path));
  }

  [Fact]
  public async Task TestABrokenConnectionLosesNothing() {
    // Every answer ends after some bytes. It gets there all the same, and hardly anything comes twice.
    _kit.Server.Feels = (path, _) => path.StartsWith("/assets/") ? new Mood(CutAfter: 150_000) : null;
    var size = await AssembleAsync();
    _kit.Server.Sent.ShouldBeLessThan(size * 2);
    _kit.Server.Asked.Count(path => path.StartsWith("/assets/")).ShouldBeGreaterThan(5);
  }

  [Fact]
  public async Task TestAnotherDayGoesOnFromThere() {
    using (var courier = NewCourier()) {
      using (var assembler = new Assembler(_index, Next)) {
        assembler.TakeWhatIsHere(_nothing, default);
        await courier.FetchAsync(Pieces, [.. _all.Take(_all.Count / 2)], assembler.Receive, default);
        // The computer dies here: nothing is written down anywhere.
      }
    }
    (await AssembleAsync()).ShouldBe(_all.Skip(_all.Count / 2).Sum(part => (long)part.Length));
  }

  [Fact]
  public async Task TestServersThatAreNotNice() {
    var size = _all.Sum(part => (long)part.Length);
    async Task Try(Func<string, long, Mood?> feels) {
      if (Directory.Exists(Next)) Directory.Delete(Next, recursive: true);
      _kit.Server.Feels = feels;
      (await AssembleAsync()).ShouldBe(size);
    }
    // Somebody on the way doesn't know that a file can be sent in parts: then it's sent once, and not once for every part.
    var before = _kit.Server.Sent;
    await Try((_, _) => new Mood(IgnoresRange: true));
    (_kit.Server.Sent - before).ShouldBeLessThan(size * 3);
    // It lies, says nothing or has too much to do, but not always.
    foreach (var mood in (Mood[])[new Mood(Lies: true), new Mood(Waits: TimeSpan.FromSeconds(2)), new Mood(Status: 503), new Mood(Status: 429), new Mood(CutAfter: 0)]) {
      var times = 0;
      await Try((path, _) => path.StartsWith("/assets/") && Interlocked.Increment(ref times) <= 2 ? mood : null);
    }
  }

  [Fact]
  public async Task TestTheWholeHasToBeRightToo() {
    // Every piece is fine, but together they aren't the file that somebody has promised.
    var liar = _index with { Files = [.. _index.Files.Select((file, i) => i == 0 ? file with { Sha256 = new string('a', 64) } : file)] };
    using var courier = NewCourier();
    using var assembler = new Assembler(liar, Next);
    assembler.TakeWhatIsHere(_nothing, default);
    Should.Throw<InvalidOperationException>(() => assembler.Finish(default), "Nothing has arrived yet");
    await courier.FetchAsync(Pieces, assembler.Missing(), assembler.Receive, default);
    Should.Throw<UpdateException>(() => assembler.Finish(default)).Trouble.ShouldBe(Trouble.Forged);
  }

  [Theory]
  [InlineData(404, false, Trouble.Missing), InlineData(503, false, Trouble.Offline), InlineData(0, true, Trouble.Forged)]
  public async Task TestSomeServersAreHopeless(int status, bool lies, Trouble trouble) {
    _kit.Server.Feels = (path, _) => path.StartsWith("/assets/") ? new Mood(Status: status, Lies: lies) : null;
    var clock = Stopwatch.StartNew();
    (await Should.ThrowAsync<UpdateException>(() => AssembleAsync())).Trouble.ShouldBe(trouble);
    clock.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    _kit.Server.Feels = (_, _) => null;
    await AssembleAsync();
  }

  [Fact]
  public async Task TestNobodyFollowsARedirectToSomewhereElse() {
    using var courier = NewCourier();
    foreach (var elsewhere in (string[])["https://example.org/x", "http://192.168.1.1/x", "https://github.com/x", "file:///etc/passwd", "/releases/latest/download/again"]) {
      _kit.Server.Feels = (path, _) => new Mood(Location: elsewhere);
      (await Should.ThrowAsync<UpdateException>(() => courier.FetchAsync(_kit.Feed.News, 1000, default))).Trouble.ShouldBeOneOf(Trouble.Forged, Trouble.Missing);
    }
  }

  [Fact]
  public async Task TestSmallFilesAreAsLongAsTheySay() {
    using var courier = NewCourier();
    var file = await courier.FetchAsync(_kit.Feed.News, ReleaseNews.LARGEST, default);
    file.ShouldBe(File.ReadAllBytes(Path.Combine(_kit.Releases, "0.2.0", ReleaseNews.NAME)));
    (await Should.ThrowAsync<UpdateException>(() => courier.FetchAsync(_kit.Feed.News, file.Length - 1, default))).Trouble.ShouldBe(Trouble.Forged);
    // Whoever has seen it once doesn't forget it because the connection breaks after that.
    var times = 0;
    _kit.Server.Feels = (path, _) => path.StartsWith("/assets/") && Interlocked.Increment(ref times) > 1 ? new Mood(Status: 503) : null;
    (await Should.ThrowAsync<UpdateException>(() => courier.FetchAsync(_kit.Feed.News, file.Length - 1, default))).Trouble.ShouldBe(Trouble.Forged);
    times.ShouldBeGreaterThan(1);
    _kit.Server.Feels = (path, _) => path.StartsWith("/assets/") ? new Mood(CutAfter: 100) : null;
    (await Should.ThrowAsync<UpdateException>(() => courier.FetchAsync(_kit.Feed.News, ReleaseNews.LARGEST, default))).Trouble.ShouldBe(Trouble.Offline);
    _kit.Server.Dispose();
    (await Should.ThrowAsync<UpdateException>(() => courier.FetchAsync(_kit.Feed.News, ReleaseNews.LARGEST, default))).Trouble.ShouldBe(Trouble.Offline);
  }

  [Fact]
  public async Task TestWhoeverStopsWaitingIsNotKept() {
    _kit.Server.Feels = (_, _) => new Mood(Waits: TimeSpan.FromSeconds(20));
    using var courier = new Courier(_kit.Feed, "0.1.0");
    using var stop = new CancellationTokenSource(50);
    await Should.ThrowAsync<OperationCanceledException>(() => courier.FetchAsync(Pieces, _all, (_, _) => true, stop.Token));
  }

  /// <summary>Whoever has downloaded the game has already said that they trust it. macOS must not ask again for every version.</summary>
  [Fact]
  public async Task TestTheMarkOfTheBrowserStaysBehind() {
    if (!OperatingSystem.IsMacOS()) return;
    var rules = Path.Combine(UpdateTestKit.DATA, "rules.txt");
    Process.Start("/usr/bin/xattr", ["-w", "com.apple.quarantine", "0081;00000000;Safari;", Path.Combine(_kit.Home, rules)]).WaitForExit();
    await AssembleAsync(Installation.Of(_kit.Program));
    string Marks(string folder) {
      using var process = Process.Start(new ProcessStartInfo("/usr/bin/xattr", [Path.Combine(folder, rules)]) { RedirectStandardOutput = true })!;
      return process.StandardOutput.ReadToEnd();
    }
    Marks(_kit.Home).ShouldContain("com.apple.quarantine");
    Marks(Next).ShouldNotContain("com.apple.quarantine");
  }

  [Fact]
  public void TestBrokenFilesAreFound() {
    Assembler.FindBroken(_index, path => Path.Combine(_new, path), () => { }, default).ShouldBeEmpty();
    File.Delete(Path.Combine(_new, "StandIn.dll"));
    using (var music = File.OpenWrite(Path.Combine(_new, UpdateTestKit.DATA, "music.pck"))) {
      music.Position = 700_000;
      music.WriteByte(1);
      music.WriteByte(2);
    }
    Assembler.FindBroken(_index, path => Path.Combine(_new, path), () => { }, default).ShouldBe(["StandIn.dll", $"{UpdateTestKit.DATA}/music.pck"]);
  }
}
