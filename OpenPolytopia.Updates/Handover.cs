namespace OpenPolytopia.Updates;

using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>What to do with a game that has just been started.</summary>
public enum Arrival {
  /// <summary>Everything is as it should be.</summary>
  Play,
  /// <summary>The files are changing places, or are about to: leave at once. Somebody else starts the game again.</summary>
  Leave,
}

/// <summary>
/// How a version of the game hands over to the next one. There is no other program for this: the new version itself, from where it was put
/// together, waits for the old one to close, takes its place, starts it, and stays to see whether it works.
/// <para>
/// It always happens when somebody wants to play, and never when they stop. A new version that is put in place when nobody is looking has
/// nobody to help it either: if its engine falls over before the first line of the game, it would do so every time, and forever.
/// </para>
/// </summary>
public sealed class Handover {
  /// <summary>What every version of the game has to understand to do its errands: the engine starts without a window.</summary>
  private static readonly string[] _quiet = ["--headless", "--"];
  private static readonly TimeSpan _glance = TimeSpan.FromMilliseconds(100), _second = TimeSpan.FromSeconds(1);
  /// <summary>
  /// On Windows a program inherits the files that its parent has open, and the one that has to replace the game would hold it open
  /// itself. Only the shell starts programs that inherit nothing.
  /// </summary>
  private static readonly bool _isOnItsOwn = OperatingSystem.IsWindows();
  /// <summary>How long somebody who is still playing has to leave, how long whoever was sent has to say hello, and how long the one who has sent them may take to say goodbye.</summary>
  private static readonly TimeSpan _closing = TimeSpan.FromSeconds(60), _greeting = TimeSpan.FromSeconds(30), _goodbye = TimeSpan.FromSeconds(15);
  /// <summary>How long a second click waits to see whether somebody looks after the first one.</summary>
  private static readonly TimeSpan _patience = TimeSpan.FromSeconds(3);
  /// <summary>After so many times that somebody was sent and nothing came of it, it isn't bad luck any more.</summary>
  private const int MOST_TRIES = 2;

  private readonly Installation _game;
  private readonly Workshop _workshop;
  private readonly Installer _installer;
  private readonly Action<string> _log;
  private readonly string? _logFile, _born;
  private IDisposable? _turn, _screen;
  private bool _hasComplained;

  /// <param name="game">The copy of the game that is replaced.</param>
  /// <param name="logFile">Where every version that takes part in this writes down what it does.</param>
  /// <param name="born">Which version this process is, if it knows that from somewhere else than from the note of the package: the note can be a new one already when it's read.</param>
  public Handover(Installation game, string? logFile, string? born = null) {
    (_game, _workshop, _logFile, _born) = (game, new Workshop(game), logFile, born);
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

  /// <summary>
  /// Sends the new version to put itself in place, as soon as this process and all the others like it are gone. Nobody leaves
  /// before it has said hello: something may have happened to it since it was tried.
  /// </summary>
  /// <param name="arguments">What the game is started with afterwards.</param>
  /// <param name="patience">How many seconds the new version has for its first screen.</param>
  private bool Send(IReadOnlyList<string> arguments, int patience) {
    using var sent = TrySend(arguments, patience);
    if (sent == null) return false;
    foreach (var _ in Moments(_greeting)) {
      var isOver = sent.HasExited;
      if (_workshop.TakeHello(sent.Id)) return true;
      if (isOver) break;
    }
    _log("Whoever was sent has never said hello");
    Kill(sent);
    return false;
  }

  /// <param name="arguments">What the game is started with afterwards.</param>
  /// <param name="patience">How many seconds the new version has for its first screen.</param>
  /// <param name="watched">A game that is already running in the new version, if there is nothing left to do but to watch it.</param>
  private Process? TrySend(IReadOnlyList<string> arguments, int patience, int watched = 0) {
    if (RunnerProgram() is not { } runner) return null;
    try { return Start(runner, [.. _quiet, .. new Errand(ErrandKind.Install, _game.Program, watched == 0 ? Environment.ProcessId : 0, watched, patience, _logFile, arguments).Write()]); }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) {
      _log($"Nobody could be sent: {e.Message}");
      return null;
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

  /// <summary>
  /// Looks around every tenth of a second, for so long. Only the time counts in which the computer is awake: whoever has slept for a
  /// night with the lid closed hasn't been waiting.
  /// </summary>
  private static IEnumerable<TimeSpan> Moments(TimeSpan patience) {
    for (var last = Stopwatch.GetTimestamp(); patience > TimeSpan.Zero;) {
      yield return patience;
      Thread.Sleep(_glance);
      var (now, passed) = (Stopwatch.GetTimestamp(), Stopwatch.GetElapsedTime(last));
      (last, patience) = (now, patience - (passed < _second ? passed : _second));
    }
  }

  /// <summary>The game makes room for a new version that is ready. It comes back in the new one, or as it was if that one doesn't work.</summary>
  /// <param name="arguments">How to start it.</param>
  /// <param name="letGo">Lets go of the game, and is told whether to hold it again because it's still needed.</param>
  /// <param name="patience">How many seconds the new version has for its first screen.</param>
  /// <returns>Why not. If there is no trouble the game has to close now.</returns>
  public Trouble MakeRoom(IReadOnlyList<string> arguments, Action<bool> letGo, int patience = Errand.USUAL_PATIENCE) {
    ArgumentNullException.ThrowIfNull(letGo);
    if (_workshop.ReadJournal() is not { Phase: Phase.Ready } journal) return Trouble.Unknown;
    if (journal.Tries >= MOST_TRIES) {
      _log($"{journal.To} should be here since {journal.Tries} times, and isn't");
      _workshop.Write(new Refusal(journal.To, Trouble.Held));
      _workshop.Unmake();
      return Trouble.Held;
    }
    letGo(true);
    try {
      _turn ??= _workshop.TakeTurn();
      if (_turn == null || !IsFree()) return StillHere(Trouble.OpenTwice);
      _workshop.Write(journal with { Tries = journal.Tries + 1 });
      if (Send(arguments, patience)) {
        _workshop.Silent = null;
        return Trouble.None;
      }
      // It isn't all there any more, and whoever puts it together again looks at every piece. If that didn't help the last time, nothing will.
      if (_workshop.Silent == journal.To) {
        _workshop.Write(new Refusal(journal.To, Trouble.DoesNotStart));
        _workshop.Clear();
        return StillHere(Trouble.DoesNotStart);
      }
      _workshop.Silent = journal.To;
      _workshop.Unmake();
      return StillHere(Trouble.Held);
    }
    catch {
      StillHere(Trouble.Unknown);
      throw;
    }

    Trouble StillHere(Trouble trouble) {
      GiveTurnBack();
      letGo(false);
      return trouble;
    }
  }

  private void GiveTurnBack() {
    _turn?.Dispose();
    _turn = null;
  }

  /// <summary>Whether nobody is playing. An antivirus can look like somebody, but it never stays for long.</summary>
  private bool IsFree() => Moments(TimeSpan.FromMilliseconds(OperatingSystem.IsWindows() ? 700 : 50)).Any(_ => _game.IsFree());

  // A game has just been started -------------------------------------------------------------------------------------

  /// <summary>
  /// The first thing that a game does: finds out whether there is a new version that wants its place, or whether it has come in
  /// the middle of something, and finishes what somebody else has left half done.
  /// </summary>
  /// <param name="arguments">How it was started.</param>
  /// <param name="letGo">Lets go of the game, or holds it again: whoever wants to move the files is waiting for it. See <see cref="Installation.Hold"/>.</param>
  /// <param name="patience">How many seconds a new version has for its first screen.</param>
  public Arrival Arrive(IReadOnlyList<string> arguments, Action<bool> letGo, int patience = Errand.USUAL_PATIENCE) {
    ArgumentNullException.ThrowIfNull(letGo);
    try {
      var arrival = LookAround(arguments, letGo, patience);
      if (arrival == Arrival.Leave) letGo(true);
      return arrival;
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or UpdateException or System.ComponentModel.Win32Exception) {
      // Whatever is wrong with the updates, there is a game here that has just started.
      _log($"Something is in the way: {e}");
      GiveTurnBack();
      letGo(false);
      return Arrival.Play;
    }
  }

  private Arrival LookAround(IReadOnlyList<string> arguments, Action<bool> letGo, int patience) {
    if (!_workshop.Exists || !_workshop.HasJournal) return IsReplaced() ? StartAgain(arguments, letGo) : Arrival.Play;
    // First the turn and then everything else: whoever has their turn is the only one who goes on from what is written there.
    if ((_turn = _workshop.TakeTurn()) == null && IsOneTooMany(letGo)) return Arrival.Leave;
    if (IsReplaced()) return StartAgain(arguments, letGo);
    // Somebody can have their turn and never come back, and somebody else wants to play.
    if (_turn == null || _workshop.ReadJournal() is not { } journal) return Play();
    var version = _game.Card?.Version;
    if (version != journal.From && version != journal.To) {
      // Somebody has put another version here by hand, and the journal is about files that aren't there any more.
      if (journal.Phase != Phase.Ready) _workshop.Clear();
      return Play();
    }
    switch (journal.Phase) {
      // One has just left and the other one hasn't got their turn yet: it isn't ours.
      case Phase.Ready or Phase.Swapping or Phase.GoingBack when _workshop.IsSomebodyAtWork:
        GiveTurnBack();
        return Arrival.Leave;
      case Phase.Ready when journal.IsWelcome && version == journal.From:
        return MakeRoom(arguments, letGo, patience) == Trouble.None ? Arrival.Leave : Play();
      case Phase.Swapping or Phase.GoingBack:
        letGo(true);
        return Finish(journal, arguments, letGo, patience);
      // The old program among the files of the new version, because somebody has clicked right before the swap. Whatever it can do says
      // nothing about the new one, and after this nobody would look any more.
      case Phase.OnTrial when version == journal.To && _born == journal.From && journal.From != journal.To: return StartAgain(arguments, letGo);
      case Phase.OnTrial when version == journal.To: return StandTrial(journal, arguments, letGo, patience);
      // The disk has forgotten the last thing that it was told before the power went.
      case Phase.OnTrial when !_workshop.IsSomebodyAtWork:
        letGo(true);
        return Finish(journal with { Phase = Phase.GoingBack, Trouble = Trouble.Unknown }, arguments, letGo, patience);
      default: return Play();
    }

    Arrival Play() {
      GiveTurnBack();
      return Arrival.Play;
    }
  }

  /// <summary>
  /// Somebody else has their turn: this was a second click, because there was nothing to see yet, and one of the two is enough. Whoever
  /// is at work starts the game, or sees to it that somebody does, and to wait in here for long would only be in their way.
  /// </summary>
  /// <returns>Whether somebody plays, or will in a moment. If not it can be our turn by now.</returns>
  private bool IsOneTooMany(Action<bool> letGo) {
    var looks = 0;
    foreach (var _ in Moments(_patience)) {
      if (_workshop.ReadJournal() is not { } now || now is { Phase: Phase.Ready, IsWelcome: false } or { Phase: Phase.Settled }) break;
      // On trial it could be an old version that has just found out that it isn't here any more, and gives its turn back.
      if (now.Phase is Phase.Swapping or Phase.GoingBack || _workshop.IsSomebodyAtWork && (now.Phase == Phase.Ready || ++looks > 5)) return true;
      if ((_turn = _workshop.TakeTurn()) != null) break;
    }
    if (_workshop.ReadJournal() is not (null or { Phase: Phase.Settled })) return false;
    // While we were waiting the other one has shown that it works, and somebody is playing with it.
    letGo(true);
    if (IsPlayed(_glance)) {
      GiveTurnBack();
      return true;
    }
    letGo(false);
    return false;
  }

  /// <summary>
  /// Whether another version has taken the place of this one since it was started. It takes only a moment, but somebody can click
  /// right then: this one belongs to files that aren't here any more, and whatever it thought about them would be wrong. If there is
  /// no note to read, there is no other version either.
  /// </summary>
  private bool IsReplaced() => Installation.Of(_game.Program).Card is { } now && now.Version != _game.Card?.Version;

  /// <summary>Whoever has put the other version here starts it too. If they are gone, and nobody is playing, it's up to us.</summary>
  private Arrival StartAgain(IReadOnlyList<string> arguments, Action<bool> letGo) {
    _log($"{_born ?? _game.Card?.Version} isn't here any more");
    letGo(true);
    var isUpToUs = _turn != null && !_workshop.IsSomebodyAtWork && !IsPlayed(_glance);
    GiveTurnBack();
    if (isUpToUs) Play(arguments).Dispose();
    return Arrival.Leave;
  }

  /// <summary>Whether somebody plays, or does so soon: a game that has just been started takes a while until one can see that.</summary>
  private bool IsPlayed(TimeSpan patience) => Moments(patience).Any(_ => !_game.IsFree());

  /// <summary>This is a new version, and nobody has seen its first screen yet. It keeps its turn until somebody does.</summary>
  private Arrival StandTrial(Journal journal, IReadOnlyList<string> arguments, Action<bool> letGo, int patience) {
    // Whoever has started it is still at work, and watches.
    var isWatched = _workshop.IsSomebodyAtWork;
    if (journal.WasStarted && !isWatched) {
      _log($"{journal.To} has been started before, and nobody has seen its first screen");
      letGo(true);
      return Finish(journal with { Phase = Phase.GoingBack, Trouble = Trouble.DoesNotStart }, arguments, letGo, patience);
    }
    if (!journal.WasStarted) _workshop.Write(journal with { WasStarted = true });
    // Whoever was watching has gone, for example with the whole computer. This one gets somebody else.
    if (!isWatched) TrySend(arguments, patience, watched: Environment.ProcessId)?.Dispose();
    return Arrival.Play;
  }

  /// <summary>
  /// Whoever was doing this isn't there any more. Another one goes on; if nobody can, or nothing comes of it again and again, it's
  /// up to us. And if that doesn't work either, there is something here that has just started, and it's better than nothing.
  /// </summary>
  private Arrival Finish(Journal journal, IReadOnlyList<string> arguments, Action<bool> letGo, int patience) {
    _log($"Somebody has left {journal.To} half done ({journal.Phase})");
    _workshop.Write(journal with { Tries = journal.Tries + 1 });
    if (journal.Tries < MOST_TRIES && Send(arguments, patience)) return Arrival.Leave;
    if (journal.Tries > MOST_TRIES) {
      GiveTurnBack();
      letGo(false);
      return Arrival.Play;
    }
    // Windows doesn't let anybody move the folder that they are in, however long they insist.
    var usual = Disk.Patience;
    if (OperatingSystem.IsWindows()) Disk.Patience = _second;
    try { _installer.GoBack(journal, Trouble.Held); }
    finally { Disk.Patience = usual; }
    GiveTurnBack();
    Play(arguments).Dispose();
    return Arrival.Leave;
  }

  /// <summary>The first screen of the game can be seen: if it was on trial, it has passed.</summary>
  /// <returns>Whether that's written down, or doesn't have to be. If it isn't, because the disk is full or somebody holds the journal, it's worth another try in a while.</returns>
  public bool Pass() {
    if (!_workshop.Exists || !_workshop.HasJournal) return true;
    var journal = _workshop.ReadJournal();
    if (journal != null && (journal.Phase != Phase.OnTrial || _game.Card?.Version != journal.To)) return true;
    // This doesn't need any room, and whoever is watching knows at once.
    _screen ??= _workshop.HoldScreen();
    if (journal == null) return false;
    try { _installer.Settle(journal); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      if (!_hasComplained) _log($"{journal.To} works, and it can't be written down: {e.Message}");
      _hasComplained = true;
      return false;
    }
    _screen?.Dispose();
    _screen = null;
    GiveTurnBack();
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
    foreach (var _ in Moments(_closing)) {
      if (_workshop.TakeKey(isNew: false) is { } key) return key;
      if (!_workshop.Exists) break;
    }
    return null;
  }

  // The new version at work ------------------------------------------------------------------------------------------

  /// <summary>Set when somebody shuts the computer down: whatever isn't finished by then isn't anybody's fault.</summary>
  private volatile bool _isNight;

  /// <summary>What the new version does when it has been sent: it puts itself in place, starts the game, and stays until it has seen that it works.</summary>
  public void Run(Errand errand) {
    ArgumentNullException.ThrowIfNull(errand);
    // Whoever shuts the computer down has a moment for this: it's never longer than a few files take to change their names.
    void Stay(PosixSignalContext context) => _isNight = context.Cancel = true;
    using var end = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stay);
    using var gone = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Stay);
    // Whoever has sent us leaves as soon as they hear the hello, and from then on it has to be plain to see that somebody is at work.
    var play = true;
    using (_workshop.StartWork())
    using (var first = _workshop.TakeKey(isNew: false)) {
      // Whoever comes to watch can be so late that there is nothing left, not even the workshop.
      if (!_workshop.Exists) return;
      _workshop.SayHello();
      using var key = first ?? WaitForKey();
      if (key == null) {
        _log("Somebody else is at it, or has already done it");
        return;
      }
      try { play = Work(errand); }
      catch (Exception e) {
        _log($"It didn't work: {e}");
        // It could write there a moment ago: it's the system that doesn't want this, or somebody has their hands on the files.
        var trouble = UpdateException.TroubleOf(e) is not Trouble.NotWritable and var known ? known : OperatingSystem.IsWindows() ? Trouble.Held : Trouble.Forbidden;
        TryGoBack(trouble);
      }
      finally { GiveTurnBack(); }
    }
    // Only now, when everybody can see that nobody is at work any more. Whoever has come in the meantime has left again, and counts on us.
    if (play) TryPlay(errand.Arguments ?? [])?.Dispose();
  }

  /// <summary>Returns whether somebody still has to start the game.</summary>
  private bool Work(Errand errand) {
    if (_workshop.ReadJournal() is not { Phase: not Phase.Settled } journal) {
      _log("There is nothing to do");
      // Somebody else has done it, and has started the game too.
      return errand.Watched == 0 && !IsPlayed(TimeSpan.FromSeconds(10));
    }
    if (journal.Phase == Phase.OnTrial) {
      using var running = FindProcess(errand.Watched);
      return !Watch(running, errand.Patience) && GiveUp(journal, Trouble.DoesNotStart, running);
    }
    if (journal.Phase == Phase.GoingBack) {
      WaitForTurn(errand.Sender, errand.Patience);
      return GiveUp(journal, Trouble.Unknown);
    }
    // Whoever is still playing has a game already.
    if (!WaitForTurn(errand.Sender, errand.Patience) || !WaitUntilFree()) return !IsPlayed(_glance);
    if (journal.Phase == Phase.Ready && !IsIntact(journal) || _installer.Swap(journal, WaitUntilFree) is not { } swapped) return !IsPlayed(_glance);
    _workshop.AskForScreen();
    // Now it's up to the new version.
    GiveTurnBack();
    using var started = TryPlay(errand.Arguments ?? []);
    return !Watch(started, errand.Patience) && GiveUp(swapped, Trouble.DoesNotStart, started);
  }

  /// <summary>It was complete when it was put together, but that may have been days ago.</summary>
  private bool IsIntact(Journal journal) {
    var index = Disk.TryRead(_workshop.IndexFile);
    var broken = index == null ? ["the list of them"] : Assembler.FindBroken(PackageIndex.Read(index), path => Path.Combine(_workshop.PackageIn(_workshop.Next), path), () => { }, CancellationToken.None);
    if (broken.Count == 0) return true;
    _log($"{broken.Count} files of {journal.To} aren't what they were any more: {string.Join(", ", broken.Take(5))}");
    _workshop.Unmake();
    return false;
  }

  /// <summary>Whoever has sent us has it until they are gone. They have already said goodbye: if they hang on their way out they get a hand.</summary>
  /// <param name="sender">Who has sent us; 0 if nobody has.</param>
  /// <param name="patience">
  /// How many seconds they have at most: whoever has less patience for the new version has no more for the old one.
  /// </param>
  private bool WaitForTurn(int sender = 0, int patience = Errand.USUAL_PATIENCE) {
    var goodbye = TimeSpan.FromSeconds(Math.Min(_goodbye.TotalSeconds, patience));
    bool IsOurs() => (_turn ??= _workshop.TakeTurn()) != null;
    if (Moments(goodbye).Any(_ => IsOurs())) return true;
    using (var hung = FindProcess(sender)) {
      if (hung != null) {
        _log("The old version doesn't find the way out");
        Kill(hung);
      }
    }
    if (Moments(goodbye).Any(_ => IsOurs())) return true;
    _log("Somebody doesn't want to leave");
    return false;
  }

  private bool WaitUntilFree() {
    if (Moments(_closing).Any(_ => _game.IsFree())) return true;
    _log("Somebody is still playing");
    return false;
  }

  /// <summary>Waits for the first screen of the new version.</summary>
  private bool Watch(Process? process, int patience) {
    // Who can't read the journal in this moment doesn't know anything.
    bool HasPassed() => _workshop.IsScreenHeld || _workshop.ReadJournal() is { Phase: Phase.Settled };
    foreach (var _ in Moments(TimeSpan.FromSeconds(patience))) {
      var isOver = process?.HasExited != false;
      if (HasPassed()) return true;
      if (_isNight) break;
      // The one that has its turn may be another one, that somebody has started in the same moment.
      if (isOver && !_workshop.IsTurnTaken) break;
    }
    if (_isNight && _workshop.ReadJournal() is { Phase: Phase.OnTrial } journal) {
      _log("The computer was shut down before there was anything to see");
      _workshop.Write(journal with { WasStarted = false });
      return true;
    }
    if (HasPassed()) return true;
    _log(process?.HasExited == false ? $"Nobody has seen a first screen in {patience} seconds" : "It was gone before its first screen");
    return false;
  }

  /// <summary>Whatever is still running of the new version has to go, also what somebody starts in this moment, and the old one comes back.</summary>
  /// <returns>Whether it's back, and somebody has to start it.</returns>
  private bool GiveUp(Journal journal, Trouble trouble, Process? known = null) {
    if (known != null) Kill(known);
    var isFree = Moments(_closing).Any(_ => {
      foreach (var process in Process.GetProcesses()) using (process) if (process.Id != Environment.ProcessId && IsOurs(process)) Kill(process);
      return (_turn ??= _workshop.TakeTurn()) != null && _game.IsFree();
    });
    if (!isFree) {
      _log("It doesn't want to go. The next time somebody opens the game there is another try");
      return false;
    }
    // Somebody has been faster than us, and has seen that it works after all.
    if (_workshop.ReadJournal() is { Phase: Phase.Settled }) return !IsPlayed(_glance);
    _installer.GoBack(journal, trouble);
    return true;
  }

  /// <summary>Only this one, and not whoever it has started: that can be us.</summary>
  private void Kill(Process process) {
    try { if (!process.HasExited) process.Kill(); }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { _log($"It doesn't want to go: {e.Message}"); }
  }

  private void TryGoBack(Trouble trouble) {
    if (!WaitForTurn() || _workshop.ReadJournal() is not { } journal) return;
    try {
      if (journal.Phase != Phase.Ready) {
        _installer.GoBack(journal, trouble);
        return;
      }
      // Nothing has happened yet, and it would be the same the next time. Tomorrow is another day.
      _workshop.Write(new Refusal(journal.To, trouble));
      _workshop.Clear(keepRunner: true);
    }
    // Whatever it is, somebody still has to start the game. The journal is there for the next one, who tries again.
    catch (Exception e) { _log($"It can't even go back ({trouble}): {e}"); }
  }

  /// <summary>Whether this is a game that was started from this copy, and not from one of the folders next to it.</summary>
  private bool IsOurs(Process process) {
    // macOS has two names for some of its folders.
    static string Plain(string path) => path.StartsWith("/private/", StringComparison.Ordinal) ? path["/private".Length..] : path;
    try { return process.MainModule?.FileName is { } file && Plain(file).Equals(Plain(_game.Program), OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase); }
    catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { return false; }
  }

  /// <summary>A process of this game, if it's still there. The number may belong to somebody else by now.</summary>
  private Process? FindProcess(int id) {
    if (id <= 0 || id == Environment.ProcessId) return null;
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
