namespace OpenPolytopia;

using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Shouldly;

/// <summary>
/// What has to stay as it is to the last byte is written down in <c>Fixtures</c>, a line for each thing: its name, and a hash of all the
/// rest. Whoever changes something on purpose runs the tests once with <c>ACCEPT_GOLDEN=1</c>, looks at which lines are different now, and
/// says why in the commit.
/// </summary>
internal static class Golden {
  private static readonly bool _isAccepting = Environment.GetEnvironmentVariable("ACCEPT_GOLDEN") == "1";

  /// <summary>A short name for some bytes.</summary>
  public static string HashOf(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes))[..16];

  /// <param name="file">One of the fixtures.</param>
  /// <param name="name">What it is, the first word of its line.</param>
  /// <param name="now">How it is now.</param>
  /// <param name="why">What it means if it isn't the same any more.</param>
  /// <param name="here">Where the test is.</param>
  public static void ShouldBeAsBefore(string file, string name, string now, string why, [CallerFilePath] string here = "") {
    if (_isAccepting) Write(Path.Combine(Path.GetDirectoryName(here)!, "Fixtures", file), name, now);
    else Read(file).GetValueOrDefault(name, "").ShouldBe(now, $"{name}: {why}");
  }

  /// <summary>Nothing has been lost, and nothing is there that nobody has written down yet.</summary>
  public static void ShouldNameEverything(string file, IReadOnlyCollection<string> names) {
    if (!_isAccepting) Read(file).Keys.ShouldBe(names, ignoreOrder: true);
  }

  private static Dictionary<string, string> Read(string file) {
    using var stream = typeof(Golden).Assembly.GetManifestResourceStream(file).ShouldNotBeNull($"There is no {file} among the fixtures");
    using var reader = new StreamReader(stream);
    return Parse(reader.ReadToEnd().Split('\n'));
  }

  private static Dictionary<string, string> Parse(IEnumerable<string> lines) =>
    lines.Select(line => line.Trim().Split(' ', 2)).Where(line => line.Length == 2).ToDictionary(line => line[0], line => line[1]);

  private static void Write(string path, string name, string now) {
    var lines = File.Exists(path) ? Parse(File.ReadAllLines(path)) : [];
    lines[name] = now;
    var inOrder = lines.OrderBy(line => line.Key, StringComparer.Ordinal).Select(line => $"{line.Key} {line.Value}\n");
    File.WriteAllText(path, string.Concat(inOrder));
  }
}
