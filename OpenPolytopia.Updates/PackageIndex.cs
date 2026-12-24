namespace OpenPolytopia.Updates;

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>A piece of one or more files.</summary>
/// <param name="Sha256">Its name: what it has to be, in hexadecimal.</param>
/// <param name="Size">How long it is.</param>
/// <param name="Packed">How long it is in the file of the pieces. If it's as long as before, it wasn't worth packing.</param>
public sealed record Piece(string Sha256, int Size, int Packed);

/// <summary>A file of the game.</summary>
/// <param name="Path">Where it is in the package, see <see cref="PackagePath"/>.</param>
/// <param name="Size">How long it is.</param>
/// <param name="Runs">Whether it can be started, where files have to say so.</param>
/// <param name="Sha256">What it has to be as a whole.</param>
/// <param name="Pieces">What it's made of, one after the other: places in <see cref="PackageIndex.Pieces"/>.</param>
public sealed record PackedFile(string Path, long Size, bool Runs, string Sha256, IReadOnlyList<int> Pieces);

/// <summary>
/// Everything that is in a version of the game for one system, file by file and piece by piece. The pieces are one after the
/// other in a file of their own, in the order in which they are here.
/// </summary>
public sealed record PackageIndex(string Version, string Platform, IReadOnlyList<PackedFile> Files, IReadOnlyList<Piece> Pieces) {
  /// <summary>More than the game will ever need, and little enough for any computer.</summary>
  public const int LARGEST = 32 * 1024 * 1024;
  private const long LARGEST_PACKAGE = 4L * 1024 * 1024 * 1024;
  private const int MOST_FILES = 20_000, MOST_PIECES = 400_000;

  private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { AllowDuplicateProperties = false };

  /// <summary>How long everything is together, when it's in its place.</summary>
  [JsonIgnore] public long Size => Files.Sum(file => file.Size);

  /// <summary>Where every piece begins in the file of the pieces.</summary>
  public long[] Offsets() {
    var offsets = new long[Pieces.Count];
    for (var i = 1; i < offsets.Length; i++) offsets[i] = offsets[i - 1] + Pieces[i - 1].Packed;
    return offsets;
  }

  public byte[] Write() {
    using var packed = new MemoryStream();
    using (var brotli = new BrotliStream(packed, CompressionLevel.SmallestSize)) JsonSerializer.Serialize(brotli, this, _json);
    return packed.ToArray();
  }

  /// <summary>Reads what the internet says is an index, and believes nothing before it has been checked.</summary>
  public static PackageIndex Read(ReadOnlySpan<byte> packed) {
    PackageIndex? index;
    try {
      using var brotli = new BrotliStream(new MemoryStream(packed.ToArray()), CompressionMode.Decompress);
      using var plain = new MemoryStream();
      var buffer = new byte[64 * 1024];
      while (brotli.Read(buffer) is > 0 and var read) {
        plain.Write(buffer, 0, read);
        if (plain.Length > LARGEST) throw Wrong("it's too long");
      }
      index = JsonSerializer.Deserialize<PackageIndex>(plain.GetBuffer().AsSpan(0, (int)plain.Length), _json);
    }
    catch (Exception e) when (e is JsonException or InvalidDataException or InvalidOperationException) { throw Wrong("it can't be read", e); }
    index?.Check();
    return index ?? throw Wrong("it's empty");
  }

  private void Check() {
    if (Files is not { Count: > 0 and <= MOST_FILES } || Pieces is not { Count: <= MOST_PIECES }) throw Wrong("nothing in it, or too much");
    if (GameVersion.TryParse(Version) == null || !PackagePath.IsSafeName(Platform)) throw Wrong("it doesn't say what it's for");
    foreach (var piece in Pieces) if (piece == null || !IsHash(piece.Sha256) || piece.Size is <= 0 or > Cutter.MOST || piece.Packed <= 0 || piece.Packed > piece.Size) throw Wrong("a piece makes no sense");
    if (Files.Any(file => file?.Path == null || file.Pieces == null) || !PackagePath.AreSafe([.. Files.Select(file => file.Path)])) throw Wrong("a path leads somewhere else");
    var total = 0L;
    foreach (var file in Files) {
      var size = 0L;
      foreach (var piece in file.Pieces) {
        if (piece < 0 || piece >= Pieces.Count) throw Wrong($"{file.Path} needs a piece that isn't there");
        size += Pieces[piece].Size;
      }
      if (size != file.Size || !IsHash(file.Sha256) || (total += size) > LARGEST_PACKAGE) throw Wrong($"{file.Path} isn't as long as its pieces");
    }
  }

  private static UpdateException Wrong(string why, Exception? inner = null) => new(Trouble.Forged, $"The index of a package is wrong: {why}", inner);

  internal static bool IsHash(string? text) => text is { Length: 64 } && text.All(letter => letter is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

  /// <summary>The name of some bytes.</summary>
  public static string HashOf(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data));
}
