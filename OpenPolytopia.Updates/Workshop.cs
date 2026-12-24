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
/// <param name="Stamp">For folders, the time that was written on the new one: it's how to tell it from the old one.</param>
public sealed record Unit(string Name, string Place, bool HadOld, bool HasNew, long Stamp = 0);

/// <summary>What has to be known to go on with an update after a crash. It's on the disk before anything that it talks about happens.</summary>
/// <param name="From">The version that was there.</param>
/// <param name="To">The new one.</param>
/// <param name="Phase">How far it is.</param>
/// <param name="Units">What changes places, in this order.</param>
/// <param name="Starter">The process of the new version that is trying to show its first screen; 0 if nobody has started it yet.</param>
/// <param name="Rescues">How many times somebody was sent to finish what was left half done.</param>
public sealed record Journal(string From, string To, Phase Phase, IReadOnlyList<Unit> Units, int Starter = 0, int Rescues = 0);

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
  private string WishFile => Path.Combine(_folder, "wanted");
  private string AgreementFile => Path.Combine(_folder, "agreed");
  private string KeyFile => Path.Combine(_folder, "key");

  public bool Exists => Directory.Exists(_folder);

  public void Open() {
    if (Exists) return;
    var folder = Directory.CreateDirectory(_folder);
    if (OperatingSystem.IsWindows()) folder.Attributes |= FileAttributes.Hidden;
  }

  /// <summary>Whoever puts something together or in place has the key, and there is only one. Null if somebody else has it.</summary>
  public IDisposable? TakeKey() {
    try {
      Open();
      return new FileStream(KeyFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
  }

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

  /// <summary>Somebody has started the game while it was being replaced, and is waiting for it.</summary>
  public bool TryWish() {
    try {
      File.WriteAllText(WishFile, "");
      return true;
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
  }
  public bool TakeWish() {
    if (!File.Exists(WishFile)) return false;
    Disk.TryDelete(WishFile);
    return true;
  }
  public bool IsWished => File.Exists(WishFile);

  /// <summary>The version that the player has said yes to. It's still a yes when the game is started again.</summary>
  public string? Agreed {
    get => Disk.TryRead(AgreementFile) is { } version ? System.Text.Encoding.UTF8.GetString(version) : null;
    set {
      if (value == null) Disk.TryDelete(AgreementFile);
      else Disk.Write(AgreementFile, System.Text.Encoding.UTF8.GetBytes(value));
    }
  }

  /// <summary>What was put together isn't good any more, but most of its pieces are.</summary>
  public void Unmake() => Disk.TryDelete(JournalFile);

  /// <summary>Throws away an update. Only which one it was is worth remembering, in case it didn't work here.</summary>
  /// <param name="keepRunner">Leaves a whole copy of the new version there, because it isn't its fault.</param>
  public void Clear(bool keepRunner = false) {
    // As long as the journal is there somebody could believe that the rest is there too.
    if (!Disk.TryDelete(JournalFile)) return;
    foreach (var item in (string[])[Next, Before, IndexFile, WordFile, WishFile]) Disk.TryDelete(item);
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
    Disk.TryDelete(_folder);
  }
}
