namespace OpenPolytopia.Updates;

using System.IO.Compression;
using System.Security.Cryptography;

/// <summary>Turns a folder with the game in it into an index and a file with all its pieces, for a release.</summary>
public static class Packer {
  /// <summary>How hard brotli tries. The highest ones take many times longer, and save a few percent.</summary>
  public const int USUAL_QUALITY = 9;
  /// <summary>The logarithm of the longest piece: brotli never has to look further back.</summary>
  private const int WINDOW = 18;

  /// <param name="folder">The game as it goes to the players; for macOS, the <c>.app</c> itself.</param>
  /// <param name="version">Its version.</param>
  /// <param name="platform">The system it's for.</param>
  /// <param name="pieces">Where the pieces are written, one after the other.</param>
  /// <param name="quality">How hard brotli tries, up to 11.</param>
  public static PackageIndex Pack(string folder, string version, string platform, Stream pieces, int quality = USUAL_QUALITY) {
    ArgumentNullException.ThrowIfNull(pieces);
    var (known, all, files) = (new Dictionary<string, int>(), new List<Piece>(), new List<PackedFile>());
    var waiting = new List<(string Name, byte[] Data)>();
    void Write() {
      var packed = new byte[waiting.Count][];
      Parallel.For(0, waiting.Count, i => packed[i] = Compress(waiting[i].Data, quality));
      for (var i = 0; i < packed.Length; i++) {
        pieces.Write(packed[i]);
        all.Add(new Piece(waiting[i].Name, waiting[i].Data.Length, packed[i].Length));
      }
      waiting.Clear();
    }

    foreach (var path in FilesIn(folder)) {
      var file = new FileInfo(Path.Combine(folder, path));
      if (file.LinkTarget != null) throw new InvalidOperationException($"{path} is a link, and the updates only know files");
      List<int> needs = [];
      using (var stream = file.OpenRead()) Cutter.Cut(stream, (_, data) => {
        var name = PackageIndex.HashOf(data);
        if (!known.TryGetValue(name, out var piece)) {
          known[name] = piece = known.Count;
          waiting.Add((name, data.ToArray()));
        }
        needs.Add(piece);
        if (waiting.Count == 512) Write();
      });
      using var again = file.OpenRead();
      var runs = !OperatingSystem.IsWindows() && file.UnixFileMode.HasFlag(UnixFileMode.UserExecute);
      files.Add(new PackedFile(path, file.Length, runs, Convert.ToHexStringLower(SHA256.HashData(again)), needs));
    }
    Write();
    return new PackageIndex(version, platform, files, all);
  }

  /// <summary>Every file of a package, always in the same order, with <c>/</c> between the folders.</summary>
  public static IReadOnlyList<string> FilesIn(string folder) =>
    [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/')).Where(path => !path.EndsWith(".DS_Store", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

  /// <summary>As short as it gets. What doesn't get shorter stays as it is.</summary>
  private static byte[] Compress(byte[] data, int quality) {
    var packed = new byte[data.Length];
    return BrotliEncoder.TryCompress(data, packed, out var length, quality, WINDOW) && length < data.Length ? packed[..length] : data;
  }
}
