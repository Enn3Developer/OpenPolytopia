// cspell:ignore libc
namespace OpenPolytopia.Updates;

using System.Runtime.InteropServices;

/// <summary>Why a copy of the game can't replace itself. Better to know it before anything is downloaded.</summary>
public enum Obstacle {
  None,
  /// <summary>Somebody has built it for themselves: there is no release that it comes from.</summary>
  NotAPackage,
  /// <summary>macOS runs it from a place that only pretends to be where the game is, because nobody has moved it since it was downloaded.</summary>
  Translocated,
  /// <summary>It came with a package manager, that wants to do this by itself.</summary>
  SomebodyElses,
  /// <summary>macOS asks before a program does anything in there.</summary>
  PrivateFolder,
  /// <summary>Whoever plays isn't allowed to write there.</summary>
  NotWritable,
}

/// <summary>The copy of the game that is running: where it is, what belongs to it, and whether it can be replaced.</summary>
public sealed partial class Installation {
  /// <summary>The file that is running.</summary>
  public string Program { get; }
  /// <summary>Where the files of the package are: the folder of the program, or the <c>.app</c>.</summary>
  public string Package { get; }
  /// <summary>Where one sees the game. There can be other things in there, that are nobody's business.</summary>
  public string Folder { get; }
  /// <summary>What it is, if it has come out of a release.</summary>
  public PackageCard? Card { get; }
  /// <summary>Whether it's an application of macOS: all of it is a single thing.</summary>
  public bool IsBundle => Package != Folder;

  /// <summary>Where the note of the package is. Every game that is open holds it, see <see cref="Hold"/>.</summary>
  public string? CardFile { get; }

  private Installation(string program, string package, string folder) {
    (Program, Package, Folder) = (program, package, folder);
    if (PackageCard.FindIn(package, Path.GetFileName(program)) is var (file, card)) (CardFile, Card) = (file, card);
  }

  /// <summary>Finds out about a copy of the game.</summary>
  /// <param name="program">The file that is running, or that would be.</param>
  public static Installation Of(string program) {
    program = Path.GetFullPath(program);
    var folder = Path.GetDirectoryName(program)!;
    var package = folder;
    if (folder.EndsWith(".app/Contents/MacOS", StringComparison.OrdinalIgnoreCase)) {
      package = Path.GetDirectoryName(Path.GetDirectoryName(folder))!;
      folder = Path.GetDirectoryName(package)!;
    }
    return new Installation(program, package, folder);
  }

  /// <summary>Where an update is put together: next to the game, so that a new name is enough to put it in place.</summary>
  public string Workshop => Path.Combine(Folder, $".{Path.GetFileName(IsBundle ? Package : Program)}.update");

  /// <summary>How something of the package is called on this disk. The program, or all of an application, may have got another name.</summary>
  public string NameOf(string unit) => IsBundle ? Path.GetFileName(Package) : unit == Card?.Program ? Path.GetFileName(Program) : unit;

  /// <summary>Where a file of the package is on this disk.</summary>
  public string PlaceOf(string path) => path == Card?.Program ? Program : Path.Combine(Package, path.Replace('/', Path.DirectorySeparatorChar));

  /// <summary>
  /// The files of the game, with where they are. Nobody has to look at the others: people have their photos in the same folder, or
  /// all of their downloads.
  /// </summary>
  public IReadOnlyDictionary<string, string> Files() => (IsBundle ? Packer.FilesIn(Package) : Card?.Files ?? []).Distinct().ToDictionary(path => path, PlaceOf);

  /// <summary>
  /// Tells everybody that this copy is being played. As long as somebody holds it nothing is replaced, and it lets go by itself
  /// when the game is gone, however that happens. Null if it's being replaced right now.
  /// </summary>
  public IDisposable? Hold() => CardFile == null ? null : Lock(CardFile, FileShare.Read);

  /// <summary>Whether nobody is playing with this copy.</summary>
  public bool IsFree() {
    // In the middle of a swap it can be somewhere else than a moment ago, or nowhere.
    if (Of(Program).CardFile is not { } card || !File.Exists(card)) return true;
    using var all = Lock(card, FileShare.None);
    return all != null;
  }

  private static FileStream? Lock(string card, FileShare share) {
    try { return new FileStream(card, FileMode.Open, FileAccess.Read, share); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
  }

  /// <summary>Whether this copy can be replaced, and if not why.</summary>
  public Obstacle FindObstacle() {
    if (Card == null) return Obstacle.NotAPackage;
    if (Package.Contains("/AppTranslocation/", StringComparison.Ordinal)) return Obstacle.Translocated;
    if (IsSomebodyElses()) return Obstacle.SomebodyElses;
    if (OperatingSystem.IsMacOS() && IsPrivate(Folder, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))) return Obstacle.PrivateFolder;
    return CanWrite() ? Obstacle.None : Obstacle.NotWritable;
  }

  private bool IsSomebodyElses() =>
    !OperatingSystem.IsWindows() && ((string[])["/usr/", "/opt/homebrew/", "/nix/", "/app/", "/snap/"]).Any(place => Folder.StartsWith(place, StringComparison.Ordinal)) ||
    OperatingSystem.IsWindows() && Folder.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);

  /// <summary>Where macOS asks the player before a program looks around. A game that wants to see the documents of somebody is not a nice sight.</summary>
  internal static bool IsPrivate(string folder, string home) =>
    ((string[])["Desktop", "Documents", "Downloads", "Library/Mobile Documents"]).Select(name => Path.Combine(home, name)).Append("/Volumes")
    .Any(place => folder == place || folder.StartsWith(place + "/", StringComparison.Ordinal));

  /// <summary>Asks the disk itself: there are too many reasons why it could say no.</summary>
  private bool CanWrite() {
    var probe = Path.Combine(Folder, $".openpolytopia-{Guid.NewGuid():N}");
    try {
      Directory.CreateDirectory(probe);
      Directory.Delete(probe);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    // What belongs to somebody else can't be moved away, not even in a folder where everybody can write.
    return OperatingSystem.IsWindows() || Access(Package, WRITE) == 0 && Access(Path.GetDirectoryName(CardFile!)!, WRITE) == 0;
  }

  private const int WRITE = 2;

  [LibraryImport("libc", EntryPoint = "access", StringMarshalling = StringMarshalling.Utf8)]
  private static partial int Access(string path, int how);
}
