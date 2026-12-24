namespace OpenPolytopia.Updates;

using System.Buffers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

/// <summary>A file of a release: how it's called, how long it is, and what it has to be.</summary>
public sealed record Asset(string Name, long Size, string Sha256);

/// <summary>What a release has for one system.</summary>
/// <param name="Index">See <see cref="PackageIndex"/>.</param>
/// <param name="Pieces">Everything that is in the index, one piece after the other.</param>
public sealed record PackageOffer(Asset Index, Asset Pieces);

/// <summary>
/// The first word about a release: a small file, always at the same address, that is signed. Whatever comes after it is
/// checked against what it says.
/// </summary>
/// <param name="Repository">Whose release it is. A signature is only good for the game that it was made for.</param>
/// <param name="Version">The version of the release.</param>
/// <param name="Protocol">Clients and servers with the same one understand each other.</param>
/// <param name="Date">When it was made.</param>
/// <param name="Headlines">What is new, in a few lines.</param>
/// <param name="Packages">What there is for every system.</param>
public sealed record ReleaseNews(string Repository, string Version, string Protocol, DateOnly Date, IReadOnlyList<string> Headlines, IReadOnlyDictionary<string, PackageOffer> Packages) {
  /// <summary>How the file is called in a release.</summary>
  public const string NAME = "OpenPolytopia-Update.json";
  public const string OUR_REPOSITORY = "Enn3Developer/OpenPolytopia";
  public const int LARGEST = 256 * 1024;
  public const int MOST_HEADLINES = 6, LONGEST_HEADLINE = 90;

  private const string SIGNATURES = "signatures", RELEASE = "release";

  private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web) { AllowDuplicateProperties = false };

  /// <summary>The release and its signatures, one for every key, over exactly the bytes that are in the file.</summary>
  public byte[] Sign(params ECDsa[] keys) {
    var release = JsonSerializer.SerializeToUtf8Bytes(this, _json);
    var file = new ArrayBufferWriter<byte>();
    using (var json = new Utf8JsonWriter(file)) {
      json.WriteStartObject();
      json.WriteStartArray(SIGNATURES);
      foreach (var key in keys) json.WriteBase64StringValue(key.SignData(release, HashAlgorithmName.SHA256));
      json.WriteEndArray();
      json.WritePropertyName(RELEASE);
      json.WriteRawValue(release);
      json.WriteEndObject();
    }
    return file.WrittenSpan.ToArray();
  }

  /// <summary>Reads the first word. If nobody that the game trusts has signed it, it was never said.</summary>
  public static ReleaseNews Read(ReadOnlyMemory<byte> file, Keyring keys) {
    ArgumentNullException.ThrowIfNull(keys);
    if (file.Length > LARGEST) throw Wrong("it's too long");
    try {
      using var json = JsonDocument.Parse(file, new JsonDocumentOptions { AllowDuplicateProperties = false });
      if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty(SIGNATURES, out var signatures) || !json.RootElement.TryGetProperty(RELEASE, out var release)) throw Wrong("something is missing");
      var said = JsonMarshal.GetRawUtf8Value(release);
      var isSigned = false;
      foreach (var signature in signatures.EnumerateArray()) isSigned |= signature.TryGetBytesFromBase64(out var bytes) && keys.HasSigned(said, bytes);
      if (!isSigned) throw Wrong("nobody we know has signed it");
      var news = JsonSerializer.Deserialize<ReleaseNews>(said, _json) ?? throw Wrong("it says nothing");
      news.Check();
      return news;
    }
    catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { throw Wrong("it can't be read", e); }
  }

  private void Check() {
    if (Repository != OUR_REPOSITORY) throw Wrong($"it's about {Repository}");
    if (GameVersion.TryParse(Version) == null || string.IsNullOrWhiteSpace(Protocol) || Headlines == null || Packages == null) throw Wrong("something is missing");
    foreach (var (platform, offer) in Packages) {
      if (!PackagePath.IsSafeName(platform) || offer is not { Index: { } index, Pieces: { } pieces }) throw Wrong("a system without its package");
      foreach (var asset in (Asset[])[index, pieces]) if (!PackagePath.IsSafeName(asset.Name) || asset.Size < 0 || !PackageIndex.IsHash(asset.Sha256)) throw Wrong($"{asset.Name} makes no sense");
      if (index.Size > PackageIndex.LARGEST) throw Wrong($"{index.Name} is too long");
    }
  }

  private static UpdateException Wrong(string why, Exception? inner = null) => new(Trouble.Forged, $"The news of a release are wrong: {why}", inner);
}
