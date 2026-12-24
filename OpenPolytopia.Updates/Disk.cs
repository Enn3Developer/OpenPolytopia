// cspell:ignore FDCWD libc removexattr renameat renamex
namespace OpenPolytopia.Updates;

using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>
/// What an update does with files and folders. An antivirus or an indexer likes to look at a file that has just been written,
/// and holds it while it does: here nothing fails before it has been tried for a while.
/// </summary>
internal static partial class Disk {
  /// <summary>How long to wait for whoever is holding a file. Tests are in a hurry.</summary>
  public static TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(20);

  /// <summary>Only what every disk can do: no exchanges and no second names. It's for tests, in one thread at a time.</summary>
  [ThreadStatic] internal static bool IsOldFashioned;

  public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

  /// <summary>Gives something another place on the same disk. If there is a file already it's replaced: at every moment there is one or the other.</summary>
  /// <param name="from">Where it is.</param>
  /// <param name="to">Where it goes.</param>
  /// <param name="patience">How long to wait for whoever is holding it, if it isn't as long as usual.</param>
  public static void Move(string from, string to, TimeSpan? patience = null) => Insist(() => {
    if (Directory.Exists(from)) {
      Directory.Move(from, to);
      return;
    }
    File.Move(from, to, overwrite: true);
    // If both are names of the same file, most systems find that there is nothing to do.
    File.Delete(from);
  }, patience);

  /// <summary>Whether this system knows how to let two things change places at once. The disk may still say no.</summary>
  public static bool CanExchange => !IsOldFashioned && !OperatingSystem.IsWindows();

  /// <summary>Two things take each other's place at once, so that there is always one of them. Not every disk and not every system can do it.</summary>
  public static bool TryExchange(string one, string other) {
    if (!CanExchange) return false;
    try {
      if (OperatingSystem.IsMacOS()) return RenameMac(one, other, EXCHANGE) == 0;
      return OperatingSystem.IsLinux() && RenameLinux(HERE, one, HERE, other, EXCHANGE) == 0;
    }
    catch (EntryPointNotFoundException) { return false; }
  }

  /// <summary>Gives a file a second name, or makes a copy where that isn't possible. The copy only has its name when it's complete.</summary>
  public static void Double(string file, string copy) => Insist(() => {
    if (TryLink(file, copy)) return;
    File.Copy(file, copy + "~", overwrite: true);
    File.Move(copy + "~", copy, overwrite: true);
  });

  private static bool TryLink(string file, string link) {
    if (IsOldFashioned) return false;
    try { return OperatingSystem.IsWindows() ? LinkWindows(link, file, 0) : Link(file, link) == 0; }
    catch (EntryPointNotFoundException) { return false; }
  }

  /// <summary>
  /// Copies a file or everything in a folder. On the disks of macOS it takes no room, and on Linux a second name for the same
  /// file does. Windows is particular about files that are running under another name.
  /// </summary>
  public static void Copy(string from, string to) {
    if (!Directory.Exists(from)) {
      Directory.CreateDirectory(Path.GetDirectoryName(to)!);
      if (!OperatingSystem.IsLinux() || !TryLink(from, to)) Insist(() => File.Copy(from, to, overwrite: true));
      return;
    }
    Directory.CreateDirectory(to);
    foreach (var item in Directory.EnumerateFileSystemEntries(from)) Copy(item, Path.Combine(to, Path.GetFileName(item)));
  }

  /// <summary>How much room there is where a folder is. Null if nobody knows, for example on a disk of the network.</summary>
  public static long? RoomIn(string folder) {
    try { return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(folder)! : folder).AvailableFreeSpace; }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
  }

  /// <summary>Lets a file be started, or not. On Windows its name already says so.</summary>
  public static void SetRuns(string path, bool runs) {
    if (OperatingSystem.IsWindows()) return;
    const UnixFileMode reading = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    File.SetUnixFileMode(path, runs ? reading | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute : reading);
  }

  /// <summary>
  /// A copy of a file that a browser has brought is still marked as such, and the system would ask again whether to trust it. By
  /// now we know better than the browser what it is.
  /// </summary>
  public static void Release(string path) {
    if (OperatingSystem.IsMacOS()) _ = RemoveMark(path, "com.apple.quarantine", 0);
    if (!OperatingSystem.IsWindows()) return;
    File.SetAttributes(path, FileAttributes.Normal);
    // Only the disks of Windows itself have room for such a mark: on a stick there isn't even a name for it.
    TryDelete(path + ":Zone.Identifier");
  }

  /// <summary>Throws something away. If it doesn't work there is always a next time.</summary>
  public static bool TryDelete(string path) {
    try {
      if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
      else File.Delete(path);
      return true;
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
  }

  /// <summary>Writes a small file so that whoever reads it finds the old one or the new one, also after a power cut.</summary>
  public static void Write(string path, ReadOnlySpan<byte> data) {
    var draft = $"{path}~{Environment.ProcessId}";
    using (var file = new FileStream(draft, FileMode.Create, FileAccess.Write)) {
      file.Write(data);
      file.Flush(flushToDisk: true);
    }
    Move(draft, path);
  }

  /// <summary>Reads a small file without getting in the way of who writes it. Null if it isn't there.</summary>
  public static byte[]? TryRead(string path) {
    try {
      using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      using var data = new MemoryStream();
      file.CopyTo(data);
      return data.ToArray();
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
  }

  private static void Insist(Action work, TimeSpan? patience = null) {
    if (patience == null || patience > Patience) patience = Patience;
    var hasFailed = false;
    for (var (start, wait) = (Stopwatch.GetTimestamp(), 20); ; wait = Math.Min(wait * 2, 500)) {
      try {
        work();
        return;
      }
      // Outside of Windows nobody minds that somebody else is looking at a file, and there is nothing to wait for. But the first time
      // that something fails the number of the error isn't always the right one, and it's the number that says what is wrong.
      catch (Exception e) when (e is IOException and not (FileNotFoundException or DirectoryNotFoundException) or UnauthorizedAccessException
        && (OperatingSystem.IsWindows() ? Stopwatch.GetElapsedTime(start) < patience : !hasFailed)) {
        hasFailed = true;
        if (OperatingSystem.IsWindows()) Thread.Sleep(wait);
      }
    }
  }

  // What .NET has no words for ------------------------------------------------------------------------------------

  /// <summary>RENAME_SWAP on macOS, RENAME_EXCHANGE on Linux: it's the same number.</summary>
  private const uint EXCHANGE = 2;
  /// <summary>AT_FDCWD: the paths don't start from a folder in particular.</summary>
  private const int HERE = -100;

  [LibraryImport("libSystem.dylib", EntryPoint = "renamex_np", StringMarshalling = StringMarshalling.Utf8)]
  private static partial int RenameMac(string one, string other, uint how);

  [LibraryImport("libSystem.dylib", EntryPoint = "removexattr", StringMarshalling = StringMarshalling.Utf8)]
  private static partial int RemoveMark(string path, string name, int options);

  [LibraryImport("libc", EntryPoint = "renameat2", StringMarshalling = StringMarshalling.Utf8)]
  private static partial int RenameLinux(int oneFolder, string one, int otherFolder, string other, uint how);

  [LibraryImport("libc", EntryPoint = "link", StringMarshalling = StringMarshalling.Utf8)]
  private static partial int Link(string file, string link);

  [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", StringMarshalling = StringMarshalling.Utf16)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool LinkWindows(string link, string file, nint security);
}
