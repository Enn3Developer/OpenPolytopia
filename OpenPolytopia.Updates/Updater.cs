namespace OpenPolytopia.Updates;

using System.Diagnostics;

/// <summary>What the player wants from the updates.</summary>
public enum Habit {
  /// <summary>They come and are put in place without anybody having to think about it.</summary>
  OnTheirOwn,
  /// <summary>Nothing is downloaded until the player says so.</summary>
  AskFirst,
  /// <summary>Nobody even looks, unless the player does.</summary>
  Never,
}

/// <summary>How far an update is, for who plays.</summary>
public enum Stage {
  /// <summary>There is nothing new, as far as anybody knows.</summary>
  Resting,
  /// <summary>Somebody is asking.</summary>
  Looking,
  /// <summary>Somebody is comparing the files of the game with what they should be.</summary>
  Counting,
  /// <summary>There is a new version, and it waits for a yes.</summary>
  Found,
  /// <summary>It's being put together, from what is here and from what arrives.</summary>
  Arriving,
  /// <summary>Everything is there, and it's being tried.</summary>
  Trying,
  /// <summary>It can be put in place.</summary>
  Ready,
  /// <summary>It was put in place, didn't work, and the old version is back.</summary>
  Returned,
}

/// <summary>What somebody would do who only wants to see whether updates work, and presses every button as soon as it's there.</summary>
public enum WhatNow {
  Wait,
  /// <summary>There is a new version, and it can be put in place.</summary>
  Restart,
  /// <summary>There is nothing new, or it doesn't work.</summary>
  Leave,
}

/// <summary>How the files of the game are, after somebody has counted them.</summary>
/// <param name="Files">How many there have to be.</param>
/// <param name="Broken">How many are missing, or aren't what they should be.</param>
public sealed record PieceCount(int Files, int Broken);

/// <summary>Everything that there is to say about the updates at this moment.</summary>
/// <param name="Stage">How far it is.</param>
/// <param name="News">The version that it's about.</param>
/// <param name="Done">How many bytes have arrived.</param>
/// <param name="Total">How many there are in all; 0 as long as nobody knows.</param>
/// <param name="Trouble">What is in the way right now. Whatever has arrived stays.</param>
/// <param name="Looked">When somebody has got an answer for the last time.</param>
/// <param name="Count">What came out when the pieces were counted.</param>
/// <param name="IsRepair">Whether it's the version that is already here, because something in it was broken.</param>
/// <param name="IsOldNews">Whether the player already knows that this version doesn't work here.</param>
public sealed record UpdateStatus(Stage Stage, ReleaseNews? News = null, long Done = 0, long Total = 0, Trouble Trouble = Trouble.None, DateTime? Looked = null, PieceCount? Count = null, bool IsRepair = false, bool IsOldNews = false);

/// <summary>
/// Looks for new versions, brings them and gets them ready, all behind the back of who plays. It never touches the game that is
/// running: that is up to the <see cref="Handover"/>, the next time that somebody starts it.
/// </summary>
public sealed class Updater : IAsyncDisposable {
  /// <summary>How long after the start somebody looks for the first time, and how often after that.</summary>
  private static readonly TimeSpan _first = TimeSpan.FromSeconds(4), _often = TimeSpan.FromHours(4);
  /// <summary>Without a connection it's worth trying again a little earlier.</summary>
  private static readonly TimeSpan _soon = TimeSpan.FromMinutes(5);
  /// <summary>Some megabytes for everything else that happens on a disk meanwhile.</summary>
  private const long ELBOW_ROOM = 64L * 1024 * 1024;

  private readonly Installation _game;
  private readonly Workshop _workshop;
  private readonly Handover _handover;
  private readonly Feed _feed;
  private readonly Keyring _keys;
  private readonly Courier _courier;
  private readonly string _protocol, _version;
  private readonly Action<string> _log;
  private readonly CancellationTokenSource _end = new();
  private readonly SemaphoreSlim _bell = new(0, 1);
  private readonly Stopwatch _work = Stopwatch.StartNew();
  private readonly Lock _counting = new();
  private volatile CancellationTokenSource? _round;
  private Task _day = Task.CompletedTask;
  private volatile UpdateStatus _status = new(Stage.Resting);
  private volatile bool _isAsked, _isCounting;
  private int _isOver;

  /// <summary>How long after the start somebody looks for the first time. Tests are in a hurry.</summary>
  public TimeSpan FirstLook { get; init; } = _first;
  /// <summary>Doesn't try the new version before it's put in place, for tests of what happens when it doesn't work.</summary>
  public bool IsBlind { get; init; }
  /// <summary>How much room there is in a folder. Tests don't fill the disk to find out.</summary>
  internal Func<string, long?> RoomIn { get; init; } = Disk.RoomIn;

  /// <summary>Why this copy of the game can't replace itself.</summary>
  public Obstacle Obstacle { get; }
  /// <summary>Whether there is a point in asking: also whoever has to do it by hand wants to know that there is something new.</summary>
  private bool CanLook => Obstacle is not (Obstacle.NotAPackage or Obstacle.SomebodyElses);
  /// <summary>Everything that there is to say. Another one takes its place whenever something changes.</summary>
  public UpdateStatus Status => _status;
  /// <summary>What the player has chosen.</summary>
  public Habit Habit { get; private set; }
  /// <summary>Whether somebody is in the middle of a match: then nothing here is in a hurry.</summary>
  public bool IsPlaying { get; set; }

  /// <param name="game">The copy of the game that is running.</param>
  /// <param name="protocol">What it speaks with the servers.</param>
  /// <param name="feed">Where the releases are.</param>
  /// <param name="keys">Whom to believe.</param>
  /// <param name="habit">What the player has chosen.</param>
  /// <param name="logFile">Where everything is written down.</param>
  /// <param name="courier">Who brings the files, if it isn't the usual one.</param>
  public Updater(Installation game, string protocol, Feed feed, Keyring keys, Habit habit, string? logFile = null, Courier? courier = null) {
    (_game, _protocol, _feed, _keys, Habit) = (game, protocol, feed, keys, habit);
    (_workshop, _handover, _version) = (new Workshop(game), new Handover(game, logFile), game.Card?.Version ?? "0.0.0");
    _courier = courier ?? new Courier(feed, _version);
    _log = line => Handover.Write(logFile, line);
    Obstacle = game.FindObstacle() is not Obstacle.None and var obstacle ? obstacle : keys.IsEmpty ? Obstacle.NotAPackage : Obstacle.None;
  }

  public void Start() {
    if (CanLook) _day = Task.Run(SpendTheDayAsync);
  }

  /// <summary>Whoever is waiting for a file stops waiting. What has arrived is on the disk.</summary>
  public async ValueTask DisposeAsync() {
    if (Interlocked.Exchange(ref _isOver, 1) == 1) return;
    await _end.CancelAsync();
    await _day.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    _courier.Dispose();
    _end.Dispose();
    _bell.Dispose();
  }

  // What the player says ----------------------------------------------------------------------------------------------

  /// <summary>Whether the new version and this one can't play together.</summary>
  public bool IsAnotherProtocol => _status.News is { } news && news.Protocol != _protocol;

  /// <summary>Whether the new version is put in place the next time that somebody starts the game. One that can't play with the others any more needs a yes.</summary>
  public bool IsWelcome => _status is { Stage: Stage.Ready, News: { } news } && IsWanted(news, _status.IsRepair);

  private bool IsWanted(ReleaseNews news, bool isRepair) => isRepair || Habit == Habit.OnTheirOwn && news.Protocol == _protocol || _workshop.Agreed == news.Version;

  /// <summary>Whoever starts the game finds out what the player wants before anybody could ask them: it has to be written down.</summary>
  private void WriteDownWhetherItIsWelcome() => Try(() => {
    if (_status.Stage != Stage.Ready) return;
    using var key = _workshop.TakeKey();
    if (key != null && _workshop.ReadJournal() is { Phase: Phase.Ready } journal && journal.IsWelcome != IsWelcome) _workshop.Write(journal with { IsWelcome = IsWelcome });
  });

  public void Choose(Habit habit) {
    if (habit == Habit) return;
    Habit = habit;
    // Whoever doesn't want it any more doesn't want the rest of it either.
    if (habit != Habit.OnTheirOwn && _status is { IsRepair: false, News: { } news } && _workshop.Agreed != news.Version) {
      try { _round?.Cancel(); }
      catch (ObjectDisposedException) { /* It has just come to its end by itself. */ }
    }
    WriteDownWhetherItIsWelcome();
    Ring();
  }

  /// <summary>Somebody wants to know right now whether there is something new.</summary>
  public void Look() {
    _isAsked = true;
    Ring();
  }

  /// <summary>The player wants the version that is there: also one that has already failed here.</summary>
  public void Agree() {
    if (_status.News is not { } news || Obstacle != Obstacle.None) return;
    _workshop.Open();
    _workshop.Agreed = news.Version;
    if (_status.Stage == Stage.Returned) _workshop.Forget();
    if (_status.Stage != Stage.Ready) Look();
    else WriteDownWhetherItIsWelcome();
  }

  /// <summary>The player knows that a version has come back. There is no need to say it again.</summary>
  public void Acknowledge() {
    if (_status is not { Stage: Stage.Returned, IsOldNews: false, News: { } news }) return;
    var refusal = new Refusal(news.Version, _status.Trouble, IsTold: true);
    _workshop.Write(refusal);
    Say(_status with { IsOldNews = true });
    if (!refusal.IsFinal) Ring();
  }

  /// <summary>The new version, complete and checked, for players who have to put it in place by hand because their system doesn't let the game do it.</summary>
  public string? ByHand => _status is { Stage: Stage.Returned, Trouble: Trouble.Forbidden } && _workshop.PackageIn(_workshop.Runner) is var package && Directory.Exists(package) ? package : null;

  /// <summary>Compares every file of the game with what it should be, and gets the broken ones again.</summary>
  public void CountPieces() {
    _isCounting = Obstacle == Obstacle.None;
    Ring();
  }

  private void Ring() {
    if (!CanLook) return;
    try { _bell.Release(); }
    catch (SemaphoreFullException) { }
  }

  /// <summary>The game is closing. Nothing else happens now, and nothing goes on afterwards.</summary>
  /// <returns>Whether it starts in the new version the next time.</returns>
  public bool Leave() {
    WriteDownWhetherItIsWelcome();
    return IsWelcome;
  }

  /// <summary>The game closes and starts again in the new version.</summary>
  /// <param name="arguments">How to start it.</param>
  /// <param name="letGo">Lets go of the game, and is told whether to hold it again because it's still needed.</param>
  /// <param name="patience">How many seconds the new version has for its first screen.</param>
  /// <returns>Whether the game can close now. If not, <see cref="Status"/> says why.</returns>
  public bool Restart(IReadOnlyList<string> arguments, Action<bool> letGo, int patience = Errand.USUAL_PATIENCE) {
    ArgumentNullException.ThrowIfNull(letGo);
    if (_status is not { Stage: Stage.Ready, News: { } news }) return false;
    var trouble = Trouble.Unknown;
    // On a Mac somebody can put the game somewhere else while it's open.
    if (File.Exists(_game.Program)) Try(() => trouble = _handover.MakeRoom(arguments, letGo, patience));
    if (trouble == Trouble.None) {
      _log($"Off to {news.Version}");
      return true;
    }
    Say(_status with { Stage = trouble switch { Trouble.Held => Stage.Found, Trouble.DoesNotStart => Stage.Returned, _ => Stage.Ready }, Trouble = trouble });
    // Something is missing in what was ready: it's put together again.
    if (trouble == Trouble.Held) Look();
    return false;
  }

  /// <summary>For rehearsals, where nobody is there to look at the screen.</summary>
  public WhatNow WhatNow => _status switch {
    _ when Obstacle != Obstacle.None && !(CanLook && _status.Looked == null) => WhatNow.Leave,
    { Stage: Stage.Ready, Trouble: Trouble.None } => WhatNow.Restart,
    { Stage: Stage.Returned or Stage.Resting, Looked: not null } or { Trouble: not (Trouble.None or Trouble.DoesNotStart) } => WhatNow.Leave,
    _ => WhatNow.Wait,
  };

  // The day of an updater ---------------------------------------------------------------------------------------------

  private void Say(UpdateStatus status) => _status = status;

  private async Task SpendTheDayAsync() {
    try {
      if (Obstacle == Obstacle.None) Try(() => {
        _handover.TidyUp();
        Remember();
      });
      await _bell.WaitAsync(FirstLook, _end.Token);
      while (true) {
        using (var round = CancellationTokenSource.CreateLinkedTokenSource(_end.Token)) {
          _round = round;
          try { await SpendAWhileAsync(round.Token); }
          catch (OperationCanceledException) when (!_end.IsCancellationRequested) { Try(PutAway); }
          catch (Exception e) when (!_end.IsCancellationRequested) { Complain(e); }
          _round = null;
        }
        await _bell.WaitAsync(_status.Trouble == Trouble.Offline ? _soon : _often, _end.Token);
      }
    }
    catch (OperationCanceledException) { }
  }

  private async Task SpendAWhileAsync(CancellationToken stop) {
    var (isAsked, isCounting) = (_isAsked, _isCounting);
    (_isAsked, _isCounting) = (false, false);
    if (isCounting) await CountAsync(stop);
    if (isAsked || !isCounting && (Habit != Habit.Never || _workshop.Agreed != null)) await LookAsync(stop);
  }

  /// <summary>The player has changed their mind in the middle of it.</summary>
  private void PutAway() {
    _workshop.Clear();
    Say(new UpdateStatus(Habit == Habit.Never ? Stage.Resting : Stage.Found, _status.News, Looked: _status.Looked, Count: _status.Count));
  }

  /// <summary>Something went wrong. Whatever has arrived stays, and the next time it goes on from there.</summary>
  private void Complain(Exception problem) {
    _log(problem is UpdateException known ? $"{known.Trouble}: {known.Message}" : problem.ToString());
    var (trouble, stage) = (UpdateException.TroubleOf(problem), _status.Stage);
    if (stage is Stage.Looking or Stage.Counting) stage = _status.News == null ? Stage.Resting : Stage.Found;
    // What doesn't start here today won't start tomorrow either.
    if (trouble == Trouble.DoesNotStart && _status.News is { } news) {
      Try(() => {
        _workshop.Clear();
        _workshop.Write(new Refusal(news.Version, trouble));
      });
      stage = Stage.Returned;
    }
    Say(_status with { Stage = stage, Trouble = trouble });
  }

  /// <summary>Something that isn't worth the whole day if it goes wrong: tomorrow there is another one.</summary>
  private void Try(Action work) {
    try { work(); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log(e.ToString()); }
  }

  /// <summary>What is left from the last time: a version that is ready, or one that has come back.</summary>
  private void Remember() {
    if (!_workshop.Exists) return;
    if (_workshop.ReadRefusal() is { } refusal && TryReadNews() is { } refused && refused.Version == refusal.Version) Say(new UpdateStatus(Stage.Returned, refused, Trouble: refusal.Trouble, IsOldNews: refusal.IsTold));
    if (_workshop.ReadJournal() is not { Phase: Phase.Ready } journal) return;
    if (journal.From == _version && TryReadNews() is { } news && news.Version == journal.To) Say(new UpdateStatus(Stage.Ready, news, IsRepair: journal.From == journal.To));
    // The player has got another version from somewhere else in the meantime.
    else _workshop.Clear();
  }

  private ReleaseNews? TryReadNews() {
    try { return Disk.TryRead(_workshop.NewsFile) is { } file ? ReleaseNews.Read(file, _keys) : null; }
    catch (UpdateException) { return null; }
  }

  private async Task LookAsync(CancellationToken stop) {
    // One thing at a time: first the player has to know what has happened to the last one.
    if (_status is { Stage: Stage.Returned, IsOldNews: false, Trouble: not Trouble.DoesNotStart }) return;
    if (_status.Stage is Stage.Resting or Stage.Found) Say(_status with { Stage = Stage.Looking, Trouble = Trouble.None });
    byte[] file;
    try { file = await _courier.FetchAsync(_feed.News, ReleaseNews.LARGEST, stop); }
    catch (UpdateException e) when (e.Trouble == Trouble.Missing) {
      // The last release has nothing to say about updates: as far as anybody knows, there is nothing new.
      _log(e.Message);
      Say(new UpdateStatus(Stage.Resting, Looked: DateTime.Now, Count: _status.Count));
      return;
    }
    var news = ReleaseNews.Read(file, _keys);
    if (GameVersion.Parse(news.Version) <= GameVersion.Parse(_version) || !news.Packages.TryGetValue(_game.Card!.Platform, out var offer)) {
      if (!_status.IsRepair) Say(new UpdateStatus(Stage.Resting, Looked: DateTime.Now, Count: _status.Count));
      return;
    }
    var isWelcome = Habit == Habit.OnTheirOwn && news.Protocol == _protocol;
    // What the player has said yes to isn't taken away again by another question. The next one can wait until tomorrow.
    if (_status is { Stage: Stage.Ready, News: { } ready } && (GameVersion.Parse(ready.Version) >= GameVersion.Parse(news.Version) || IsWelcome && !isWelcome)) {
      Say(_status with { Looked = DateTime.Now, Trouble = Trouble.None });
      return;
    }
    if (_workshop.ReadRefusal() is { IsFinal: true } refusal && refusal.Version == news.Version && _workshop.Agreed != news.Version) {
      Say(new UpdateStatus(Stage.Returned, news, Trouble: refusal.Trouble, Looked: DateTime.Now, IsOldNews: refusal.IsTold));
      return;
    }
    Say(new UpdateStatus(Stage.Found, news, Looked: DateTime.Now, Count: _status.Count));
    if (Obstacle != Obstacle.None || Habit != Habit.OnTheirOwn && _workshop.Agreed != news.Version) return;
    await PrepareAsync(news, offer, file, isRepair: false, stop);
  }

  private async Task CountAsync(CancellationToken stop) {
    var before = _status;
    if (before.Stage is Stage.Resting or Stage.Found) Say(before with { Stage = Stage.Counting, Count = null, Trouble = Trouble.None });
    var file = await _courier.FetchAsync(_feed.NewsOf(_version), ReleaseNews.LARGEST, stop);
    var news = ReleaseNews.Read(file, _keys);
    if (news.Version != _version || !news.Packages.TryGetValue(_game.Card!.Platform, out var offer)) throw new UpdateException(Trouble.Missing, $"The release of {_version} is about something else");
    var index = await FetchIndexAsync(news, offer, stop);
    var broken = Assembler.FindBroken(index, _game.PlaceOf, Breathe, stop);
    _log($"{index.Files.Count} files counted, {broken.Count} broken: {string.Join(", ", broken.Take(5))}");
    Say(_status with { Stage = before.Stage, Count = new PieceCount(index.Files.Count, broken.Count), Trouble = Trouble.None });
    // A new version that is on its way brings new ones for all of them.
    if (broken.Count > 0 && _status.Stage is Stage.Resting or Stage.Found) await PrepareAsync(news, offer, file, isRepair: true, stop);
  }

  private async Task<PackageIndex> FetchIndexAsync(ReleaseNews news, PackageOffer offer, CancellationToken stop) {
    var file = await _courier.FetchAsync(_feed.FileOf(news.Version, offer.Index.Name), (int)offer.Index.Size, stop);
    if (PackageIndex.HashOf(file) != offer.Index.Sha256) throw new UpdateException(Trouble.Forged, $"{offer.Index.Name} isn't the one that was signed");
    var index = PackageIndex.Read(file);
    if (index.Version != news.Version || index.Platform != _game.Card!.Platform) throw new UpdateException(Trouble.Forged, $"{offer.Index.Name} is about something else");
    return index;
  }

  // A new version is put together --------------------------------------------------------------------------------------

  private async Task PrepareAsync(ReleaseNews news, PackageOffer offer, byte[] file, bool isRepair, CancellationToken stop) {
    // On a Mac one can give the game another place while it's open. Next to where it was there is nothing to do.
    if (!File.Exists(_game.Program)) throw new UpdateException(Trouble.Unknown, $"{_game.Program} isn't there any more");
    using var key = _workshop.TakeKey() ?? throw new UpdateException(Trouble.OpenTwice, "Another copy of the game is already at it");
    // The other copy may have been faster.
    if (!isRepair && _workshop.ReadJournal() is { Phase: Phase.Ready } journal && (journal.From, journal.To) == (_version, news.Version)) {
      Say(new UpdateStatus(Stage.Ready, news, Looked: _status.Looked, Count: _status.Count));
      return;
    }
    Say(new UpdateStatus(Stage.Arriving, news, Looked: _status.Looked, Count: _status.Count, IsRepair: isRepair));
    var index = await FetchIndexAsync(news, offer, stop);
    var next = _workshop.PackageIn(_workshop.Next);
    // As long as something is missing there must be nobody who believes that it's complete.
    _workshop.Unmake();
    MakeRoomFor(index);
    using (var assembler = new Assembler(index, next) { Breathe = Breathe }) {
      var clock = Stopwatch.StartNew();
      // A whole copy is left over when the new version couldn't be put in place: then nothing has to come again.
      var runner = _workshop.PackageIn(_workshop.Runner);
      assembler.TakeWhatIsHere(_game.Files().Concat(Directory.Exists(runner) ? Packer.FilesIn(runner).Select(path => KeyValuePair.Create(path, Path.Combine(runner, path))) : []), stop);
      var parts = assembler.Missing();
      var (done, total) = (0L, parts.Sum(part => (long)part.Length));
      _log($"{news.Version}: {parts.Count} pieces of {index.Pieces.Count} are missing, {total:N0} bytes; the rest is here ({clock.Elapsed.TotalSeconds:0.0} s)");
      Say(_status with { Total = total });
      await _courier.FetchAsync(_feed.FileOf(news.Version, offer.Pieces.Name), parts, (piece, data) => {
        if (!assembler.Receive(piece, data)) return false;
        lock (_counting) Say(_status with { Done = done += data.Length, Trouble = Trouble.None });
        return true;
      }, stop);
      assembler.Finish(stop);
    }
    Disk.Write(_workshop.IndexFile, index.Write());
    Disk.Write(_workshop.NewsFile, file);
    Say(_status with { Stage = Stage.Trying, Done = _status.Total });
    var units = new Installer(_game, _workshop, _log).Units(CardOf(next));
    Disk.TryDelete(_workshop.Runner);
    Disk.Copy(_workshop.Next, _workshop.Runner);
    if (!IsBlind) {
      while (IsPlaying) await Task.Delay(TimeSpan.FromSeconds(1), stop);
      await _handover.TryAsync(news.Version, stop);
    }
    _workshop.Write(new Journal(_version, news.Version, Phase.Ready, units, IsWanted(news, isRepair)));
    Say(_status with { Stage = Stage.Ready });
  }

  private static PackageCard CardOf(string package) =>
    PackageCard.FindIn(package) is var (_, card) && File.Exists(Path.Combine(package, card.Program)) ? card : throw new UpdateException(Trouble.Forged, "The new version doesn't say what it is");

  private void MakeRoomFor(PackageIndex index) {
    // On the disks of macOS, and with the second names of Linux, the copy that puts the other one in place is free.
    var needed = index.Size * (OperatingSystem.IsWindows() ? 2 : 1) + ELBOW_ROOM;
    if (Directory.Exists(_workshop.Next)) needed -= Directory.EnumerateFiles(_workshop.Next, "*", SearchOption.AllDirectories).Sum(path => new FileInfo(path).Length);
    if (RoomIn(_game.Folder) is { } room && room < needed) throw new UpdateException(Trouble.NoRoom, $"{needed:N0} bytes are needed, and there are {room:N0}");
  }

  /// <summary>As long as somebody is playing, half of the time is theirs.</summary>
  private void Breathe() {
    if (_work.ElapsedMilliseconds < 4) return;
    if (IsPlaying) Thread.Sleep((int)Math.Min(_work.ElapsedMilliseconds, 50));
    _work.Restart();
  }
}
