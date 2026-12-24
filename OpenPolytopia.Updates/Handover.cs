namespace OpenPolytopia.Updates;

using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>What to do with a game that has just been started.</summary>
public enum Arrival {
  /// <summary>Everything is as it should be.</summary>
  Play,
  /// <summary>The files are changing places: leave at once. Somebody else starts the game again.</summary>
  Leave,
}

/// <summary>
/// How a version of the game hands over to the next one. There is no other program for this: the new version itself, from where it was put
/// together, waits for the old one to close, takes its place, and stays to see whether it works.
/// </summary>
public sealed class Handover {
  /// <summary>What every version of the game has to understand to do its errands: the engine starts without a window.</summary>
  private static readonly string[] _quiet = ["--headless", "--"];
  private static readonly TimeSpan _glance = TimeSpan.FromMilliseconds(100);
  /// <summary>
  /// On Windows a program inherits the files that its parent has open, and the one that has to replace the game would hold it open
  /// itself. Only the shell starts programs that inherit nothing.
  /// </summary>
  private static readonly bool _isOnItsOwn = OperatingSystem.IsWindows();
  /// <summary>How long somebody who is still playing has to leave.</summary>
  private static readonly TimeSpan _closing = TimeSpan.FromSeconds(60);

  private readonly Installation _game;
  private readonly Workshop _workshop;
  private readonly Installer _installer;
  private readonly Action<string> _log;
  private readonly string? _logFile;

  /// <param name="game">The copy of the game that is replaced.</param>
  /// <param name="logFile">Where every version that takes part in this writes down what it does.</param>
  public Handover(Installation game, string? logFile) {
    (_game, _workshop, _logFile) = (game, new Workshop(game), logFile);
    _log = line => Write(logFile, line);
    _installer = new Installer(game, _workshop, _log);
  }

  /// <summary>One line in the log. Two versions write in it at the same time, and each has to wait for its turn. If it can't be written there is nothing to do about it.</summary>
  public static void Write(string? logFile, string line) {
    if (logFile == null) return;
    const int longest = 512 * 1024, patience = 50;
    for (var tries = 0; tries < patience; tries++) {
      try {
        using var file = new FileStream(logFile, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        if (file.Length > longest) file.SetLength(0);
        file.Seek(0, SeekOrigin.End);
        file.Write(System.Text.Encoding.UTF8.GetBytes($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{Environment.ProcessId}] {line}\n"));
        return;
      }
      catch (Exception e) when (e is DirectoryNotFoundException or UnauthorizedAccessException) { return; }
      catch (IOException) { Thread.Sleep(10); }
    }
  }

  /// <summary>Everything that is in the log, without getting in the way of whoever writes in it.</summary>
  public static string ReadLog(string logFile) => Disk.TryRead(logFile) is { } text ? System.Text.Encoding.UTF8.GetString(text) : "";

  // The new version is tried -----------------------------------------------------------------------------------------

  /// <summary>Starts the new version where it was put together, without a window, and waits for its word.</summary>
  public async Task TryAsync(string version, CancellationToken stop) {
    Disk.TryDelete(_workshop.WordFile);
    using var process = Start(RunnerProgram() ?? throw new UpdateException(Trouble.DoesNotStart, "There is nothing to start in the new version"), [.. _quiet, .. new Errand(ErrandKind.Try, _workshop.WordFile).Write()], isGentle: true);
    using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
    patience.CancelAfter(TimeSpan.FromSeconds(Errand.USUAL_PATIENCE));
    try { await process.WaitForExitAsync(patience.Token); }
    catch (OperationCanceledException) {
      process.Kill(entireProcessTree: true);
      stop.ThrowIfCancellationRequested();
    }
    var word = Disk.TryRead(_workshop.WordFile) is { } said ? System.Text.Encoding.UTF8.GetString(said) : null;
    if (word != version) throw new UpdateException(Trouble.DoesNotStart, $"{version} was tried, and has only said '{word}'");
    _log($"{version} starts here");
  }

  /// <summary>The word that a new version says when it's tried, as late as it can.</summary>
  public static void Say(Errand errand, string version) => Disk.Write(errand.Target, System.Text.Encoding.UTF8.GetBytes(version));

  private string? RunnerProgram() {
    var package = _workshop.PackageIn(_workshop.Runner);
    return PackageCard.FindIn(package) is var (_, card) && Path.Combine(package, card.Program) is var program && File.Exists(program) ? program : null;
  }

  // The old version leaves -------------------------------------------------------------------------------------------

  /// <summary>Sends the new version to put itself in place, as soon as this process and all the others like it are gone.</summary>
  /// <param name="play">Whether the game has to start again.</param>
  /// <param name="arguments">With what.</param>
  /// <param name="watched">A game that is already running in the new version, if there is nothing left to do but to watch it.</param>
  /// <param name="patience">How many seconds the new version has for its first screen.</param>
  public bool Send(bool play, IReadOnlyList<string> arguments, int watched = 0, int patience = Errand.USUAL_PATIENCE) {
    if (RunnerProgram() is not { } runner) return false;
    try {
      using var process = Start(runner, [.. _quiet, .. new Errand(ErrandKind.Install, _game.Program, play, watched, patience, _logFile, arguments).Write()]);
      return true;
    }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) {
      _log($"Nobody could be sent: {e.Message}");
      return false;
    }
  }

  private static Process Start(string program, IReadOnlyList<string> arguments, bool isGentle = false) {
    // Whoever works in a folder is in the way of who wants to move it.
    var process = Process.Start(new ProcessStartInfo(program, arguments) { WorkingDirectory = Path.GetTempPath(), CreateNoWindow = true, UseShellExecute = _isOnItsOwn })!;
    if (!isGentle) return process;
    try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
    return process;
  }

  // A game has just been started -------------------------------------------------------------------------------------

  /// <summary>
  /// The first thing that a game does: finds out whether it has come in the middle of something, and finishes what somebody else
  /// has left half done. Whoever leaves must let go of the game first, see <see cref="Installation.Hold"/>.
  /// </summary>
  /// <param name="arguments">How it was started.</param>
  /// <param name="letGo">Lets go of the game: whoever wants to move the files is waiting for it.</param>
  /// <param name="patience">How many seconds this version has for its first screen.</param>
  public Arrival Arrive(IReadOnlyList<string> arguments, Action letGo, int patience = Errand.USUAL_PATIENCE) {
    ArgumentNullException.ThrowIfNull(letGo);
    try { return LookAround(arguments, letGo, patience); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) {
      // Whatever is wrong with the updates, there is a game here that has just started.
      _log($"Something is in the way: {e}");
      return Arrival.Play;
    }
  }

  private Arrival LookAround(IReadOnlyList<string> arguments, Action letGo, int patience) {
    if (!_workshop.Exists || _workshop.ReadJournal() is not { } journal) return Arrival.Play;
    if (_game.Card?.Version is not { } version || version != journal.From && version != journal.To) {
      // Somebody has put another version here by hand, and the journal is about files that aren't there any more.
      if (journal.Phase != Phase.Ready) _workshop.Clear();
      return Arrival.Play;
    }
    bool isAlone;
    using (var key = _workshop.TakeKey()) isAlone = key != null;
    switch (journal.Phase) {
      case Phase.Swapping or Phase.GoingBack:
        letGo();
        if (isAlone) return Finish(journal, arguments);
        WaitForThem(arguments);
        return Arrival.Leave;
      case Phase.OnTrial when version == journal.To:
        if (isAlone && journal.Starter != 0) {
          _log($"{journal.To} has been started before, and nobody has seen its first screen");
          letGo();
          return Finish(journal with { Phase = Phase.GoingBack }, arguments);
        }
        _workshop.Write(journal with { Starter = Environment.ProcessId });
        if (isAlone) Send(play: true, arguments, Environment.ProcessId, patience);
        return Arrival.Play;
      default: return Arrival.Play;
    }
  }

  /// <summary>
  /// Whoever was doing this isn't there any more. Another one goes on; if nobody can, or the last one who was sent hasn't done
  /// anything either, it's up to us.
  /// </summary>
  private Arrival Finish(Journal journal, IReadOnlyList<string> arguments) {
    _log($"Somebody has left {journal.To} half done ({journal.Phase})");
    _workshop.Write(journal with { Rescues = journal.Rescues + 1 });
    if (journal.Rescues == 0 && Send(play: true, arguments)) return Arrival.Leave;
    _installer.GoBack(journal);
    Play(arguments).Dispose();
    return Arrival.Leave;
  }

  /// <summary>Tells whoever is moving the files that there is somebody who wants to play.</summary>
  private void WaitForThem(IReadOnlyList<string> arguments) {
    if (!_workshop.TryWish()) {
      // They are done already, and have cleaned up behind them.
      Play(arguments).Dispose();
      return;
    }
    for (var end = DateTime.UtcNow + _closing; DateTime.UtcNow < end; Thread.Sleep(_glance)) {
      if (!_workshop.IsWished) return;
      using var key = _workshop.TakeKey();
      if (key == null) continue;
      // They have left without seeing it.
      if (_workshop.TakeWish()) Play(arguments).Dispose();
      return;
    }
  }

  /// <summary>The first screen of the game can be seen: if it was on trial, it has passed.</summary>
  /// <returns>Whether it was.</returns>
  public bool Pass() {
    if (!_workshop.Exists || _workshop.ReadJournal() is not { Phase: Phase.OnTrial } journal || _game.Card?.Version != journal.To) return false;
    _installer.Settle(journal);
    return true;
  }

  /// <summary>Throws away what isn't needed any more, once whoever has put this version in place is gone too. It can take a while.</summary>
  public void TidyUp() {
    if (!_workshop.Exists) return;
    var settled = _workshop.ReadJournal() is { Phase: Phase.Settled } journal ? journal : null;
    using (var key = settled == null ? _workshop.TakeKey() : WaitForKey()) {
      if (key == null) return;
      if (settled != null) _installer.CleanUp(settled, PackageCard.FindIn(_workshop.PackageIn(_workshop.Before))?.Card);
      // Somebody has put that version, or a newer one, in place by hand.
      if (_workshop.ReadRefusal() is { } refusal && _game.Card is { } card && GameVersion.TryParse(refusal.Version) is { } version && version <= GameVersion.Parse(card.Version)) _workshop.Forget();
      // Windows takes a moment to let go of a program that has just ended.
      for (var tries = 0; tries < 50 && _workshop.HasLeftovers; tries++) {
        if (tries > 0) Thread.Sleep(_glance);
        _workshop.DropLeftovers();
      }
    }
    _workshop.Leave();
  }

  private IDisposable? WaitForKey() {
    for (var end = DateTime.UtcNow + _closing; DateTime.UtcNow < end; Thread.Sleep(_glance)) if (_workshop.TakeKey() is { } key) return key;
    return null;
  }

  // The new version at work ------------------------------------------------------------------------------------------

  /// <summary>What the new version does when it has been sent: it puts itself in place, and stays until it has seen that it works.</summary>
  public void Run(Errand errand) {
    ArgumentNullException.ThrowIfNull(errand);
    // Whoever shuts the computer down has a moment for this: it's never longer than a few files take to change their names.
    using var end = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context => context.Cancel = true);
    using var gone = PosixSignalRegistration.Create(PosixSignal.SIGHUP, context => context.Cancel = true);
    using var key = WaitForKey();
    if (key == null) {
      _log("Somebody else is at it");
      return;
    }
    var play = errand.Play;
    try { play = Work(errand); }
    catch (Exception e) {
      _log($"It didn't work: {e}");
      // It could write there a moment ago: it's the system that doesn't want this, or somebody has their hands on the files.
      var trouble = UpdateException.TroubleOf(e) is not Trouble.NotWritable and var known ? known : OperatingSystem.IsWindows() ? Trouble.Held : Trouble.Forbidden;
      TryGoBack(trouble);
    }
    // Somebody may have come while we were busy, and they are still waiting.
    if (play || _workshop.TakeWish()) TryPlay(errand.Arguments ?? [])?.Dispose();
  }

  /// <summary>Returns whether somebody still has to start the game.</summary>
  private bool Work(Errand errand) {
    if (_workshop.ReadJournal() is not { } journal) {
      _log("There is nothing to do");
      return errand.Play;
    }
    if (journal.Phase == Phase.OnTrial && errand.Watched > 0) {
      using var running = FindProcess(errand.Watched);
      if (Watch(running, errand.Patience)) return false;
    }
    else {
      if (journal.Phase is Phase.Ready or Phase.Swapping && !WaitUntilFree() || journal.Phase == Phase.Ready && !IsIntact(journal)) return errand.Play;
      if (journal.Phase is Phase.Ready or Phase.Swapping && !_installer.Swap(journal, WaitUntilFree)) return errand.Play;
      if (journal.Phase != Phase.GoingBack) {
        if (!errand.Play && !_workshop.TakeWish()) return false;
        using var started = TryPlay(errand.Arguments ?? []);
        if (started != null && Watch(started, errand.Patience)) return false;
      }
    }
    GiveUp();
    return true;
  }

  /// <summary>It was complete when it was put together, but that may have been days ago.</summary>
  private bool IsIntact(Journal journal) {
    if (Disk.TryRead(_workshop.IndexFile) is not { } index) return false;
    var broken = Assembler.FindBroken(PackageIndex.Read(index), path => Path.Combine(_workshop.PackageIn(_workshop.Next), path), () => { }, CancellationToken.None);
    if (broken.Count == 0) return true;
    _log($"{broken.Count} files of {journal.To} aren't what they were any more: {string.Join(", ", broken.Take(5))}");
    _workshop.Unmake();
    return false;
  }

  private bool WaitUntilFree() {
    for (var end = DateTime.UtcNow + _closing; DateTime.UtcNow < end; Thread.Sleep(_glance)) if (_game.IsFree()) return true;
    _log("Somebody is still playing");
    return false;
  }

  /// <summary>Waits for the first screen of the new version.</summary>
  private bool Watch(Process? process, int patience) {
    bool HasPassed() => _workshop.ReadJournal() is not { Phase: Phase.OnTrial };
    for (var end = DateTime.UtcNow + TimeSpan.FromSeconds(patience); DateTime.UtcNow < end; Thread.Sleep(_glance)) {
      if (HasPassed()) return true;
      if (process?.HasExited != false) break;
    }
    if (HasPassed()) return true;
    _log(process?.HasExited == false ? $"Nobody has seen a first screen in {patience} seconds" : "It was gone before its first screen");
    return false;
  }

  /// <summary>Whatever is still running of the new version has to go, and the old one comes back.</summary>
  private void GiveUp() {
    if (_workshop.ReadJournal() is not { } journal) return;
    using (var hung = FindProcess(journal.Starter)) if (hung is { HasExited: false }) {
      try { hung.Kill(); }
      catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { _log($"It doesn't want to go: {e.Message}"); }
    }
    WaitUntilFree();
    _installer.GoBack(journal);
  }

  private void TryGoBack(Trouble trouble) {
    if (_workshop.ReadJournal() is not { Phase: not Phase.Ready } journal) return;
    try { _installer.GoBack(journal, trouble); }
    // The journal is still there: the next one who starts the game tries again.
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log($"It can't even go back ({trouble}): {e}"); }
  }

  /// <summary>A process of this game, if it's still there. The number may belong to somebody else by now.</summary>
  private Process? FindProcess(int id) {
    if (id <= 0) return null;
    try {
      var process = Process.GetProcessById(id);
      if (process.MainModule?.FileName is { } file && Path.GetFileName(file) == Path.GetFileName(_game.Program)) return process;
      process.Dispose();
    }
    catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    return null;
  }

  /// <summary>Null if the system doesn't even want to start it.</summary>
  private Process? TryPlay(IReadOnlyList<string> arguments) {
    try { return Play(arguments); }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) {
      _log($"The game doesn't start: {e.Message}");
      return null;
    }
  }

  /// <summary>Starts the game from its place, like a player would.</summary>
  public Process Play(IReadOnlyList<string> arguments) {
    _log("The game starts");
    if (_game.IsBundle) {
      // Otherwise macOS would take it for a part of whoever has started it. This one stays as long as the game does.
      var open = Process.Start(new ProcessStartInfo("/usr/bin/open", ["-n", "-W", _game.Package, "--args", .. arguments]))!;
      if (!open.WaitForExit(TimeSpan.FromSeconds(2)) || open.ExitCode == 0) return open;
      _log($"macOS doesn't open it ({open.ExitCode})");
      open.Dispose();
    }
    return Process.Start(new ProcessStartInfo(_game.Program, arguments) { WorkingDirectory = _game.Folder, UseShellExecute = _isOnItsOwn })!;
  }
}
