namespace OpenPolytopia.Updates;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>How far an update is.</summary>
public enum Phase {
  /// <summary>Everything is there, has been checked, and has said a word. Only the swap is missing.</summary>
  Ready,
  /// <summary>The files are changing places.</summary>
  Swapping,
  /// <summary>The new version is in place, and has to show that it works. The old one waits next to it.</summary>
  OnTrial,
  /// <summary>It doesn't work: the files are going back to where they were.</summary>
  GoingBack,
  /// <summary>It works. What is left can be thrown away.</summary>
  Settled,
}

/// <summary>A file or a folder of the game, as one sees them in its folder: these are what changes places.</summary>
/// <param name="Name">Its name in the package.</param>
/// <param name="Place">Its name on this disk.</param>
/// <param name="HadOld">Whether it was there before.</param>
/// <param name="HasNew">Whether the new version has it too.</param>
public sealed record Unit(string Name, string Place, bool HadOld, bool HasNew);

/// <summary>What has to be known to go on with an update after a crash. It's on the disk before anything that it talks about happens.</summary>
/// <param name="From">The version that was there.</param>
/// <param name="To">The new one.</param>
/// <param name="Phase">How far it is.</param>
/// <param name="Units">What changes places, in this order.</param>
/// <param name="IsWelcome">Whether the player wants it: then it's put in place the next time that somebody starts the game.</param>
/// <param name="WasStarted">Whether the new version has already been started once, and has got as far as its first line.</param>
/// <param name="Tries">How many times somebody was sent to go on from here. As soon as they do, it's another phase and they count from the beginning.</param>
/// <param name="Trouble">Why it's going back.</param>
public sealed record Journal(string From, string To, Phase Phase, IReadOnlyList<Unit> Units, bool IsWelcome = false, bool WasStarted = false, int Tries = 0, Trouble Trouble = Trouble.None);

/// <summary>A version that was going to be put in place, and isn't.</summary>
/// <param name="Version">Which one.</param>
/// <param name="Trouble">Why not.</param>
/// <param name="IsTold">Whether the player knows.</param>
public sealed record Refusal(string Version, Trouble Trouble, bool IsTold = false) {
  /// <summary>Whether it would be the same story tomorrow. Everything else was only a bad moment, and is worth another try.</summary>
  [JsonIgnore] public bool IsFinal => Trouble is Trouble.DoesNotStart or Trouble.Forbidden;
}

/// <summary>
/// The folder next to the game where an update is put together, and where everything that is known about it is written down.
/// It's hidden, and as soon as the update is done it's gone.
/// </summary>
public sealed class Workshop {
  private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

  private readonly Installation _game;
  private readonly string _folder;

  public Workshop(Installation game) {
    ArgumentNullException.ThrowIfNull(game);
    (_game, _folder) = (game, game.Workshop);
  }

  /// <summary>The new version, as it's put together. It has the names of the package.</summary>
  public string Next => Path.Combine(_folder, "next");
  /// <summary>A copy of it that never moves, for the one who moves everything else.</summary>
  public string Runner => Path.Combine(_folder, "runner");
  /// <summary>The old version, until the new one has shown that it works.</summary>
  public string Before => Path.Combine(_folder, "before");

  /// <summary>Where the files of a package are in one of these folders: an application of macOS is in a folder of its own.</summary>
  public string PackageIn(string folder) => _game.IsBundle ? Path.Combine(folder, BUNDLE) : folder;
  /// <summary>All applications have the same name in here, whatever the player calls theirs.</summary>
  public const string BUNDLE = "OpenPolytopia.app";

  /// <summary>What was downloaded about the new version, to go on without asking again.</summary>
  public string IndexFile => Path.Combine(_folder, "index");
  public string NewsFile => Path.Combine(_folder, "news.json");
  /// <summary>Where the new version says its word when it's tried.</summary>
  public string WordFile => Path.Combine(_folder, "word");
  private string JournalFile => Path.Combine(_folder, "journal.json");
  private string RefusalFile => Path.Combine(_folder, "refused.json");
  private string SeenFile => Path.Combine(_folder, "seen");
  private string TurnFile => Path.Combine(_folder, "turn");
  private string WorkFile => Path.Combine(_folder, "work");
  private string SilentFile => Path.Combine(_folder, "silent");
  private string HelloFile(int process) => Path.Combine(_folder, $"here-{process}");
  private string AgreementFile => Path.Combine(_folder, "agreed");
  private string KeyFile => Path.Combine(_folder, "key");

  public bool Exists => Directory.Exists(_folder);

  public void Open() {
    if (Exists) return;
    var folder = Directory.CreateDirectory(_folder);
    if (OperatingSystem.IsWindows()) folder.Attributes |= FileAttributes.Hidden;
  }

  /// <summary>Whoever puts something together or in place has the key, and there is only one. Null if somebody else has it.</summary>
  /// <param name="isNew">Whether to open the workshop if there is none. Whoever comes to finish something has nothing to do in an empty one.</param>
  public IDisposable? TakeKey(bool isNew = true) {
    try {
      if (isNew) Open();
      return new FileStream(KeyFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
  }

  /// <summary>
  /// Whoever moves the files, or waits for the first screen, is at work until they are done, and whoever comes in that time counts on
  /// them. The key isn't enough to know it: somebody who only puts a new version together has it too.
  /// </summary>
  public IDisposable? StartWork() {
    try { return new FileStream(WorkFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
  }
  public bool IsSomebodyAtWork => IsHeld(WorkFile);

  /// <summary>
  /// Only one game at a time has its turn: the old one that makes room, or the new one that has to show its first screen. Whoever
  /// else comes in that moment was only a second click. It's free again as soon as that game is gone, however that happens.
  /// </summary>
  /// <returns>Null if somebody else has it.</returns>
  public IDisposable? TakeTurn() {
    for (var tries = 0; ; tries++) {
      try { return new FileStream(TurnFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
      catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        // The whole workshop may be gone by now, because somebody else is done.
        if (!Exists || IsHeld(TurnFile)) return null;
        if (tries == 20) throw;
        Thread.Sleep(50);
      }
    }
  }
  public bool IsTurnTaken => IsHeld(TurnFile);

  /// <summary>Whether one of us holds a file, and not only an antivirus that wants to see what is in it: they let others look too.</summary>
  private static bool IsHeld(string path) {
    if (!File.Exists(path)) return false;
    try {
      using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      return false;
    }
    catch (IOException) { return File.Exists(path); }
    catch (UnauthorizedAccessException) { return false; }
  }

  public bool HasJournal => File.Exists(JournalFile);
  public Journal? ReadJournal() => Read<Journal>(JournalFile) is { From: not null, To: not null, Units: { } units } journal && units.All(unit => PackagePath.IsSafeName(unit.Name) && Path.GetFileName(unit.Place) == unit.Place && unit.Place is not ("" or "." or "..")) ? journal : null;
  public void Write(Journal journal) => Disk.Write(JournalFile, JsonSerializer.SerializeToUtf8Bytes(journal, _json));

  public Refusal? ReadRefusal() => Read<Refusal>(RefusalFile);
  public void Write(Refusal refusal) => Disk.Write(RefusalFile, JsonSerializer.SerializeToUtf8Bytes(refusal, _json));
  /// <summary>Gives a version another chance.</summary>
  public void Forget() {
    Disk.TryDelete(RefusalFile);
    Disk.TryDelete(NewsFile);
  }

  private static T? Read<T>(string path) where T : class {
    try { return Disk.TryRead(path) is { Length: > 0 } data ? JsonSerializer.Deserialize<T>(data, _json) : null; }
    catch (JsonException) { return null; }
  }

  /// <summary>Whoever was sent says that they are there, and the one who has sent them can leave.</summary>
  public void SayHello() => File.WriteAllText(HelloFile(Environment.ProcessId), "");
  public bool TakeHello(int process) => TakeFile(HelloFile(process));

  /// <summary>
  /// The first screen of a new version is something that one also has to be able to say when there is no room on the disk for a
  /// single word more: whoever plays holds a file that is there already.
  /// </summary>
  public void AskForScreen() => File.WriteAllText(SeenFile, "");
  public IDisposable? HoldScreen() {
    try { return new FileStream(SeenFile, FileMode.Open, FileAccess.Read, FileShare.None); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
  }
  /// <summary>Whether somebody is playing, and has seen the first screen.</summary>
  public bool IsScreenHeld => IsHeld(SeenFile);

  private static bool TakeFile(string path) {
    if (!File.Exists(path)) return false;
    Disk.TryDelete(path);
    return true;
  }

  /// <summary>The version that the player has said yes to. It's still a yes when the game is started again.</summary>
  public string? Agreed {
    get => ReadVersion(AgreementFile);
    set => WriteVersion(AgreementFile, value);
  }

  /// <summary>The version that was sent once and has never said hello. It gets a second chance, all new, but not a third one.</summary>
  public string? Silent {
    get => ReadVersion(SilentFile);
    set => WriteVersion(SilentFile, value);
  }

  private static string? ReadVersion(string path) => Disk.TryRead(path) is { } version ? System.Text.Encoding.UTF8.GetString(version) : null;
  private static void WriteVersion(string path, string? version) {
    if (version == null) Disk.TryDelete(path);
    else Disk.Write(path, System.Text.Encoding.UTF8.GetBytes(version));
  }

  /// <summary>What was put together isn't good any more, but most of its pieces are.</summary>
  public void Unmake() => Disk.TryDelete(JournalFile);

  /// <summary>Throws away an update. Only which one it was is worth remembering, in case it didn't work here.</summary>
  /// <param name="keepRunner">Leaves a whole copy of the new version there, because it isn't its fault.</param>
  public void Clear(bool keepRunner = false) {
    // As long as the journal is there somebody could believe that the rest is there too.
    if (!Disk.TryDelete(JournalFile)) return;
    foreach (var item in (string[])[Next, Before, IndexFile, WordFile, SeenFile, SilentFile, .. Directory.Exists(_folder) ? Directory.GetFiles(_folder, "here-*") : []]) Disk.TryDelete(item);
    if (!keepRunner) foreach (var item in (string[])[Runner, AgreementFile]) Disk.TryDelete(item);
  }

  /// <summary>Whether there is still a whole copy of the game in here, that nobody needs.</summary>
  public bool HasLeftovers => !File.Exists(JournalFile) && ReadRefusal() is null or { Trouble: Trouble.DoesNotStart } && (Directory.Exists(Before) || Directory.Exists(Runner));
  public void DropLeftovers() {
    foreach (var copy in (string[])[Before, Runner]) if (HasLeftovers) Disk.TryDelete(copy);
  }

  /// <summary>Closes it for good, unless there is something in it that is worth keeping: an update, half of one, or a bad memory.</summary>
  public void Leave() {
    if (!Exists || File.Exists(JournalFile) || File.Exists(RefusalFile) || Directory.Exists(Next)) return;
    // Somebody may be looking in at the door in this very moment.
    for (var tries = 0; tries < 3 && !Disk.TryDelete(_folder); tries++) Thread.Sleep(50);
  }
}
