namespace OpenPolytopia.Updates;

using System.Security.Cryptography;

/// <summary>
/// The keys that the game trusts. There can be more than one: to change them, a release has to come out that knows the new one
/// and is still signed with the old one.
/// </summary>
public sealed class Keyring : IDisposable {
  private const string FOLDER = "OpenPolytopia.Updates.Keys.";
  private const int BITS = 256;

  private readonly List<ECDsa> _keys = [];

  /// <summary>The keys in <c>Keys/</c>. There are none until somebody has made the first one, see <c>tools/UpdateForge/make-key.sh</c>.</summary>
  public static Keyring OfTheGame() {
    var (ring, library) = (new Keyring(), typeof(Keyring).Assembly);
    foreach (var name in library.GetManifestResourceNames().Where(name => name.StartsWith(FOLDER, StringComparison.Ordinal))) {
      using var text = new StreamReader(library.GetManifestResourceStream(name)!);
      ring.Add(text.ReadToEnd());
    }
    return ring;
  }

  /// <summary>Only this one, for tests.</summary>
  /// <param name="key">The public half, as it's in a PEM file or just what is between its first and its last line.</param>
  public static Keyring Of(string key) {
    var ring = new Keyring();
    ring.Add(key);
    return ring;
  }

  public bool IsEmpty => _keys.Count == 0;

  private void Add(string key) {
    var one = ECDsa.Create();
    if (key.Contains("-----", StringComparison.Ordinal)) one.ImportFromPem(key);
    else one.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
    if (one.KeySize != BITS) throw new CryptographicException("The updates are signed with P-256 keys");
    _keys.Add(one);
  }

  public bool HasSigned(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature) {
    foreach (var key in _keys) if (key.VerifyData(data, signature, HashAlgorithmName.SHA256)) return true;
    return false;
  }

  public void Dispose() => _keys.ForEach(key => key.Dispose());
}
