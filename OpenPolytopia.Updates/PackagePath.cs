namespace OpenPolytopia.Updates;

/// <summary>
/// The names of the files in a package. They come from the internet, and they are where things get written: nothing may point
/// outside the package, or be something else on another system. The rules are the ones of all the systems together.
/// </summary>
public static class PackagePath {
  private const int LONGEST = 200;
  private const string FORBIDDEN = "\\:*?\"<>|";

  private static readonly HashSet<string> _devices = new(StringComparer.OrdinalIgnoreCase) {
    "CON", "PRN", "AUX", "NUL", "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
    "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
  };

  /// <summary>Whether a path stays in the package, wherever that is: relative, with <c>/</c> between the folders, without surprises.</summary>
  public static bool IsSafe(string? path) => path is { Length: > 0 and <= LONGEST } && path.Split('/').All(IsSafeName);

  /// <summary>Whether something is the name of one file or folder, and nothing more.</summary>
  public static bool IsSafeName(string? name) =>
    name is { Length: > 0 and <= LONGEST } && name is not ("." or "..") && !name.Contains('/') &&
    name.All(letter => letter is >= ' ' and <= '~' && !FORBIDDEN.Contains(letter)) &&
    name[0] != ' ' && name[^1] is not (' ' or '.') && !_devices.Contains(name.Split('.')[0].TrimEnd());

  /// <summary>
  /// Whether all of them can be together on every disk: no two with the same name, not even in upper and lower case, and no
  /// file where another one needs a folder.
  /// </summary>
  public static bool AreSafe(IReadOnlyCollection<string> paths) {
    var (files, folders) = (new HashSet<string>(StringComparer.OrdinalIgnoreCase), new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    foreach (var path in paths) {
      if (!IsSafe(path) || !files.Add(path)) return false;
      for (var end = path.LastIndexOf('/'); end > 0; end = path.LastIndexOf('/', end - 1)) folders.Add(path[..end]);
    }
    return !files.Overlaps(folders);
  }

  /// <summary>The first part of a path: what one sees in the folder of the game.</summary>
  public static string UnitOf(string path) => path.IndexOf('/') is >= 0 and var end ? path[..end] : path;
}
