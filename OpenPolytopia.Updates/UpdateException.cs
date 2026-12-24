// cspell:ignore EACCES EBUSY EDQUOT ENOSPC EPERM ETXTBSY
namespace OpenPolytopia.Updates;

/// <summary>What went wrong, as far as whoever plays is concerned. The game has a sentence for each of them.</summary>
public enum Trouble {
  None,
  /// <summary>There is no connection, or it's too bad to get anything through it.</summary>
  Offline,
  /// <summary>The release isn't there, or isn't complete.</summary>
  Missing,
  /// <summary>What has arrived isn't what was signed. Nothing of it is used.</summary>
  Forged,
  /// <summary>The disk is full.</summary>
  NoRoom,
  /// <summary>The game can't write where it is.</summary>
  NotWritable,
  /// <summary>Something holds the files of the game, for example an antivirus.</summary>
  Held,
  /// <summary>The operating system doesn't let the game touch its own files.</summary>
  Forbidden,
  /// <summary>Something that isn't of the game is where a new file of it should go.</summary>
  InTheWay,
  /// <summary>The new version doesn't start on this computer.</summary>
  DoesNotStart,
  /// <summary>The game is open more than once.</summary>
  OpenTwice,
  /// <summary>Nobody has thought of this one: it's in the log.</summary>
  Unknown,
}

/// <summary>Something that stops an update. The message is for the log, never for the screen.</summary>
public sealed class UpdateException(Trouble trouble, string message, Exception? inner = null) : Exception(message, inner) {
  public Trouble Trouble { get; } = trouble;

  /// <summary>Finds out what a problem means.</summary>
  public static Trouble TroubleOf(Exception problem) => problem switch {
    UpdateException known => known.Trouble,
    HttpRequestException => Trouble.Offline,
    UnauthorizedAccessException => Trouble.NotWritable,
    IOException io when IsFull(io) => Trouble.NoRoom,
    IOException io when IsHeld(io) => Trouble.Held,
    // Folders have their own way to say it.
    IOException io when IsDenied(io) => Trouble.NotWritable,
    _ => Trouble.Unknown,
  };

  /// <summary>ERROR_DISK_FULL and ERROR_HANDLE_DISK_FULL on Windows, ENOSPC and EDQUOT elsewhere.</summary>
  private static bool IsFull(IOException problem) => OperatingSystem.IsWindows() ? (problem.HResult & 0xFFFF) is 0x70 or 0x27 : problem.HResult is 28 or 69 or 122;
  /// <summary>ERROR_ACCESS_DENIED on Windows, EPERM and EACCES elsewhere.</summary>
  private static bool IsDenied(IOException problem) => OperatingSystem.IsWindows() ? (problem.HResult & 0xFFFF) == 0x05 : problem.HResult is 1 or 13;
  /// <summary>ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION on Windows, EBUSY and ETXTBSY elsewhere.</summary>
  private static bool IsHeld(IOException problem) => OperatingSystem.IsWindows() ? (problem.HResult & 0xFFFF) is 0x20 or 0x21 : problem.HResult is 16 or 26;
}
