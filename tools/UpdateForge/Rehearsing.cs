// cspell:ignore codesign generale Giochi gioco Prova
namespace UpdateForge;

using System.Diagnostics;
using System.Security.Cryptography;
using OpenPolytopia.Updates;

/// <summary>
/// Lets a package of the game update itself for real, from a small server on the same computer: at once to a version with something
/// changed, something new and something gone, to another one that gets in the next time that somebody plays, and to one that never
/// shows its first screen and has to come back.
/// </summary>
internal sealed class Rehearsing : IDisposable {
  private const string OLD = "0.0.1", NEW = "99.0.0", NEXT = "99.0.1", BROKEN = "99.1.0";
  private static readonly TimeSpan _patience = TimeSpan.FromMinutes(4);

  // People have spaces and accents in their folders.
  private readonly string _root = Directory.CreateTempSubdirectory("Prova generale è ").FullName;
  private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
  private readonly ReleaseServer _server;
  private readonly string _made;
  private readonly bool _isBundle;
  private readonly string[] _engine, _entitlements;

  private Rehearsing(string made, string[] engine) {
    (_made, _engine, _isBundle) = (Path.TrimEndingDirectorySeparator(Path.GetFullPath(made)), engine, made.TrimEnd('/').EndsWith(".app", StringComparison.Ordinal));
    _server = new ReleaseServer(Releases);
    _entitlements = _isBundle ? EntitlementsOf(_made) : [];
  }

  private string Releases => Path.Combine(_root, "releases");
  private string LogFile => Path.Combine(_root, "log.txt");
  private string Home => Path.Combine(_root, "Giochi");
  /// <summary>Where the game is in a folder. Players give it other names.</summary>
  private string PackageIn(string folder) => _isBundle ? Path.Combine(folder, "Il mio gioco.app") : folder;

  public void Dispose() {
    _server.Dispose();
    _key.Dispose();
    try { Directory.Delete(_root, recursive: true); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.WriteLine($"{_root} stays there: {e.Message}"); }
  }

  /// <param name="made">The package: a folder, or an application of macOS. It isn't touched.</param>
  /// <param name="engine">What the engine of the game has to be told before the rest. Nothing if there is no engine.</param>
  public static async Task<int> RunAsync(string made, string[] engine) {
    using var rehearsal = new Rehearsing(made, engine);
    try {
      await rehearsal.RunAsync();
      Console.WriteLine("REHEARSAL PASSED");
      return 0;
    }
    catch (Exception e) {
      Console.Error.WriteLine($"::error::The rehearsal of the updates failed: {e.Message}\n{e}\n\nThis is what everybody has written down:\n{rehearsal.Log}");
      return 1;
    }
  }

  private async Task RunAsync() {
    // The oldest version has something that the others don't have any more, and the newer ones have something of their own.
    var installed = PackageIn(Home);
    Make(installed, OLD, ("rehearsal/gone.txt", "Nobody needs this any more"), ("rehearsal/changed.txt", "How it was"));
    var next = Release(NEW, ("rehearsal/new.txt", "This is new"), ("rehearsal/changed.txt", "How it is now"));
    if (!_isBundle) File.WriteAllText(Path.Combine(Home, "holiday.jpg"), "This has nothing to do with the game");

    var clock = Stopwatch.StartNew();
    await PlayAsync(installed, $"DONE {NEW} Resting");
    Compare(installed, next);
    Console.WriteLine($"[ok] {OLD} has become {NEW}: {_server.Sent / 1e6:0.0} MB in {_server.Asked.Count} requests, {clock.Elapsed.TotalSeconds:0} s");

    // Somebody plays, and closes the game when they have had enough. The next day the new version is what they get.
    next = Release(NEXT, ("rehearsal/changed.txt", "How it is the day after"));
    clock.Restart();
    await PlayAsync(installed, $"DONE {NEW} Ready {NEXT}", isNow: false);
    if (Log.Contains($"{NEXT} is in place", StringComparison.Ordinal)) throw new InvalidOperationException($"{NEXT} didn't wait for the next time");
    await PlayAsync(installed, $"DONE {NEXT} Resting", isNow: false);
    Compare(installed, next);
    Console.WriteLine($"[ok] The next time {NEXT} was there, {clock.Elapsed.TotalSeconds:0} s");

    // It would never get as far as this if it was tried first, and that is what we want to see.
    Release(BROKEN, ("rehearsal/changed.txt", "How it never will be"), (Rehearsal.MANNERS, "crash"));
    clock.Restart();
    await PlayAsync(installed, $"DONE {NEXT} Returned {BROKEN}", isBlind: true);
    if (!Log.Contains($"{BROKEN} is in place", StringComparison.Ordinal)) throw new InvalidOperationException($"{BROKEN} was never even tried");
    Compare(installed, next, isRefused: true);
    Console.WriteLine($"[ok] {BROKEN} doesn't work, and {NEXT} has come back by itself, {clock.Elapsed.TotalSeconds:0} s");
  }

  /// <summary>Somebody starts the game and does nothing. In the end the log has to say this, and nobody may still be there.</summary>
  private async Task PlayAsync(string installed, string verdict, bool isNow = true, bool isBlind = false) {
    var program = Path.Combine(installed, PackageCard.FindIn(installed)!.Value.Card.Program);
    var asked = Rehearsal.Write(_server.Address, Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo()), LogFile, isNow, isBlind);
    // The real server has nothing to do with this: the game finds nobody at the other end, and goes on.
    new Handover(Installation.Of(program), LogFile).Play([.. _engine, "--server-host=127.0.0.1", "--server-port=9", .. asked]).Dispose();
    for (var end = DateTime.UtcNow + _patience; !Log.Contains(verdict, StringComparison.Ordinal); await Task.Delay(100)) if (DateTime.UtcNow > end) throw new TimeoutException($"Nobody has said '{verdict}'");
    for (var end = DateTime.UtcNow + _patience; !Installation.Of(program).IsFree(); await Task.Delay(100)) if (DateTime.UtcNow > end) throw new TimeoutException("The game never closes");
  }

  private string Log => Handover.ReadLog(LogFile);

  /// <summary>Whether two packages are the same, file by file, and nothing has been left around.</summary>
  private void Compare(string installed, string wanted, bool isRefused = false) {
    var (here, there) = (Look(installed), Look(wanted));
    foreach (var path in here.Keys.Union(there.Keys)) if (here.GetValueOrDefault(path) != there.GetValueOrDefault(path)) throw new InvalidOperationException($"{path} is {here.GetValueOrDefault(path, "missing")} and has to be {there.GetValueOrDefault(path, "missing")}");
    if (_isBundle) Run("codesign", "--verify", "--deep", "--strict", installed);
    else if (!File.Exists(Path.Combine(installed, "holiday.jpg"))) throw new InvalidOperationException("Something is gone that has nothing to do with the game");
    var program = Path.Combine(installed, PackageCard.FindIn(installed)!.Value.Card.Program);
    var workshop = new DirectoryInfo(Installation.Of(program).Workshop);
    // All that may be left is the memory of a version that doesn't work here.
    if (workshop.Exists && (!isRefused || workshop.EnumerateDirectories().Any())) throw new InvalidOperationException($"There is still something in {workshop}: {string.Join(", ", workshop.EnumerateFileSystemInfos().Select(item => item.Name))}");
  }

  private static Dictionary<string, string> Look(string package) =>
    Packer.FilesIn(package).Where(path => !path.StartsWith('.') && path != "holiday.jpg").ToDictionary(path => path, path => $"{(!OperatingSystem.IsWindows() && File.GetUnixFileMode(Path.Combine(package, path)).HasFlag(UnixFileMode.UserExecute) ? "a program" : "a file")} {PackageIndex.HashOf(File.ReadAllBytes(Path.Combine(package, path)))}", StringComparer.Ordinal);

  /// <summary>Another version of the same game: the note inside says which one, and what is special about it is next to the note.</summary>
  private void Make(string package, string version, params (string Path, string Text)[] more) {
    CopyFolder(_made, package);
    var (file, card) = PackageCard.FindIn(package) ?? throw new InvalidOperationException($"{_made} has no note inside: make it first");
    foreach (var (path, text) in more) {
      var place = Path.Combine(Path.GetDirectoryName(file)!, path);
      Directory.CreateDirectory(Path.GetDirectoryName(place)!);
      File.WriteAllText(place, text);
    }
    File.WriteAllBytes(file, (card with { Version = version, Files = [.. Packer.FilesIn(package).Where(path => !path.StartsWith("Contents/_CodeSignature/", StringComparison.Ordinal))] }).Write());
    // Whoever changes something in an application has to sign it again, or it doesn't even start.
    if (_isBundle) Run("codesign", ["--force", "--sign", "-", .. _entitlements, package]);
  }

  private string Release(string version, params (string Path, string Text)[] more) {
    var package = PackageIn(Path.Combine(_root, "made", version));
    Make(package, version, more);
    var folder = Path.Combine(Releases, version);
    // Nobody has to wait for the last percent here.
    UpdateForge.Releases.Pack(package, PackageCard.FindIn(package)!.Value.Card, folder, quality: 2);
    // In a rehearsal everybody speaks the same language, whichever it is.
    UpdateForge.Releases.Write(folder, version, OpenPolytopia.Common.Network.NetworkConstants.VERSION, ["A rehearsal"], _key);
    _server.Latest = version;
    return package;
  }

  private string[] EntitlementsOf(string package) {
    var file = Path.Combine(_root, "entitlements.plist");
    Run("codesign", "-d", "--entitlements", file, "--xml", package);
    return new FileInfo(file) is { Exists: true, Length: > 0 } ? ["--entitlements", file] : [];
  }

  private static void Run(string program, params string[] arguments) {
    using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardError = true })!;
    var said = process.StandardError.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0) throw new InvalidOperationException($"{program} {string.Join(' ', arguments)}: {said}");
  }

  private static void CopyFolder(string from, string to) {
    foreach (var path in Packer.FilesIn(from)) {
      Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(to, path))!);
      File.Copy(Path.Combine(from, path), Path.Combine(to, path));
    }
  }
}
