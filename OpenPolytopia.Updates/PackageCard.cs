namespace OpenPolytopia.Updates;

using System.Text.Json;

/// <summary>
/// The note that every package has inside: what it is, and which files are its own. Whatever isn't on it belongs to somebody
/// else. A game without this note was built by somebody for themselves, and never replaces itself.
/// </summary>
/// <param name="Version">The version of the game.</param>
/// <param name="Platform">The system it's for, by the name that the releases use.</param>
/// <param name="Program">The file that starts the game. On the disk it may have got another name.</param>
/// <param name="Files">Every file of the package, this one too. What macOS adds when it signs isn't here: nobody needs it.</param>
public sealed record PackageCard(string Version, string Platform, string Program, IReadOnlyList<string> Files) {
  public const string NAME = "package.json";

  private const string RESOURCES = "Contents/Resources/", DATA = "data_*";

  /// <summary>
  /// Where the note of a package goes: with the libraries of the game, or in the resources of an application of macOS. In plain
  /// sight it would be in the way of people, and of others with the same idea for a name.
  /// </summary>
  public static string PlaceIn(string package) =>
    Directory.Exists(Path.Combine(package, RESOURCES)) ? RESOURCES + NAME : $"{Path.GetFileName(Directory.EnumerateDirectories(package, DATA).Single())}/{NAME}";

  /// <summary>
  /// Finds the note of a package, and says where it is. There can be other games in the same folder, or the same one for two
  /// systems: then it's the one of the program that somebody is asking about. If nobody can tell, it's none of them.
  /// </summary>
  /// <param name="package">Where the package is.</param>
  /// <param name="program">What the program is called on this disk, if it's known. Players can give it another name.</param>
  public static (string File, PackageCard Card)? FindIn(string package, string? program = null) {
    if (!Directory.Exists(package)) return null;
    if (TryRead(Path.Combine(package, RESOURCES, NAME)) is { } resource) return (Path.Combine(package, RESOURCES, NAME), resource);
    List<(string File, PackageCard Card)> found = [];
    foreach (var data in Directory.EnumerateDirectories(package, DATA).Order(StringComparer.Ordinal)) {
      var file = Path.Combine(data, NAME);
      if (TryRead(file) is { } card && card.Files.Contains($"{Path.GetFileName(data)}/{NAME}")) found.Add((file, card));
    }
    var exact = found.FindIndex(note => note.Card.Program == program);
    return exact >= 0 ? found[exact] : found.Count == 1 ? found[0] : null;
  }

  private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

  public byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(this, _json);

  /// <summary>Null if there is no such note, or if nobody can make sense of it.</summary>
  public static PackageCard? TryRead(string path) {
    try {
      if (!File.Exists(path)) return null;
      var card = JsonSerializer.Deserialize<PackageCard>(File.ReadAllBytes(path), _json);
      return card is { Files: { } files } && GameVersion.TryParse(card.Version) != null && PackagePath.IsSafeName(card.Platform) && PackagePath.IsSafe(card.Program) && files.All(PackagePath.IsSafe) ? card : null;
    }
    catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return null; }
  }
}
