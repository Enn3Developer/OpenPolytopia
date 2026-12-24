namespace UpdateForge;

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using OpenPolytopia.Updates;

/// <summary>The files of a release that the games ask for.</summary>
internal static class Releases {
  private const string OFFER = ".offer.json";

  /// <summary>Cuts a package into pieces, and writes down what there is to say about them until it's time to sign.</summary>
  public static void Pack(string package, PackageCard card, string output, int quality = Packer.USUAL_QUALITY) {
    Directory.CreateDirectory(output);
    var (clock, name) = (Stopwatch.StartNew(), $"OpenPolytopia-Update-{card.Version}-{card.Platform}");
    var (indexFile, piecesFile) = (Path.Combine(output, name + ".index"), Path.Combine(output, name + ".pieces"));
    PackageIndex index;
    using (var pieces = File.Create(piecesFile)) index = Packer.Pack(package, card.Version, card.Platform, pieces, quality);
    File.WriteAllBytes(indexFile, index.Write());
    // Whatever a game would refuse must not leave this place.
    PackageIndex.Read(File.ReadAllBytes(indexFile));
    var offer = new PackageOffer(Describe(indexFile), Describe(piecesFile));
    File.WriteAllBytes(Path.Combine(output, card.Platform + OFFER), JsonSerializer.SerializeToUtf8Bytes(offer));
    Console.WriteLine($"{card.Platform}: {index.Files.Count} files of {index.Size / 1e6:0.0} MB in {index.Pieces.Count} pieces of {offer.Pieces.Size / 1e6:0.0} MB, index of {offer.Index.Size / 1e3:0} KB, {clock.Elapsed.TotalSeconds:0} s");
  }

  private static Asset Describe(string path) {
    using var file = File.OpenRead(path);
    return new Asset(Path.GetFileName(path), file.Length, Convert.ToHexStringLower(SHA256.HashData(file)));
  }

  /// <summary>Puts together the first word about a release out of everything that was packed for it. Returns where it is.</summary>
  public static string Write(string folder, string version, string protocol, IReadOnlyList<string> headlines, params ECDsa[] keys) {
    Dictionary<string, PackageOffer> packages = [];
    foreach (var file in Directory.EnumerateFiles(folder, "*" + OFFER).Order(StringComparer.Ordinal)) {
      var offer = JsonSerializer.Deserialize<PackageOffer>(File.ReadAllBytes(file))!;
      foreach (var asset in (Asset[])[offer.Index, offer.Pieces]) if (Describe(Path.Combine(folder, asset.Name)) != asset) throw new InvalidOperationException($"{asset.Name} isn't what it was when it was packed");
      if (PackageIndex.Read(File.ReadAllBytes(Path.Combine(folder, offer.Index.Name))).Version != version) throw new InvalidOperationException($"{offer.Index.Name} isn't about {version}");
      packages[Path.GetFileName(file)[..^OFFER.Length]] = offer;
      File.Delete(file);
    }
    if (packages.Count == 0) throw new InvalidOperationException($"Nothing was packed in {folder}");
    var news = Path.Combine(folder, ReleaseNews.NAME);
    File.WriteAllBytes(news, new ReleaseNews(ReleaseNews.OUR_REPOSITORY, version, protocol, DateOnly.FromDateTime(DateTime.UtcNow), headlines, packages).Sign(keys));
    return news;
  }
}
