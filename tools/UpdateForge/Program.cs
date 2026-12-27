using System.Security.Cryptography;
using System.Text.Json;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Updates;
using UpdateForge;

// Prepares a release for the games that update themselves. In the order in which the workflow of the release needs it:
//
//   check --version V                                     whether there is a key, whether the games will trust it, and what is new
//   inspect <folder>                                      whether our own code in there is as fast as it can be
//   card <package> --version V --platform P --program F   inspects it, and writes the note that it has inside, before it's signed
//   pack <package> --out D                                cuts it into pieces: an index, the pieces, and what to say about them
//   sign <D> --version V                                  the first word about the release, signed. The last thing to upload
//
// And for tests: rehearse <package> [--headless or --window], see Rehearsing.cs.
const string KEY = "UPDATE_SIGNING_KEY";
const string HOW = "The updates of the game have to be signed, and there is no key for it. Run tools/UpdateForge/make-key.sh once: it makes one, "
  + "keeps the private half as the secret " + KEY + " of the repository, and writes the public one into OpenPolytopia.Updates/Keys. Commit that, and try again.";

try {
  switch (args.FirstOrDefault()) {
    case "check": Check(Option("--version")); break;
    case "inspect": Inspect(Need(1)); break;
    case "card": WriteCard(Need(1), Option("--version"), Option("--platform"), Option("--program")); break;
    case "pack": Pack(Need(1), Option("--out")); break;
    case "sign": Sign(Need(1), Option("--version")); break;
    case "rehearse": return await Rehearsing.RunAsync(Need(1), args.Contains("--headless") ? ["--headless", "--"] : args.Contains("--window") ? ["--"] : []);
    default: throw new ArgumentException("check, inspect, card, pack, sign or rehearse?");
  }
  return 0;
}
catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or UpdateException or CryptographicException) {
  // The first words are for the summary of the workflow.
  Console.Error.WriteLine($"::error::{e.Message.ReplaceLineEndings(" ")}");
  return 1;
}

string Need(int place) => args.ElementAtOrDefault(place) is { } value && !value.StartsWith("--", StringComparison.Ordinal) ? value : throw new ArgumentException($"{args[0]} what?");
string Option(string name) => Array.IndexOf(args, name) is >= 0 and var at && at + 1 < args.Length ? args[at + 1] : throw new ArgumentException($"{args[0]} needs {name}");

// While a key is being changed there are two of them, and a release is signed with both.
static ECDsa[] PrivateKeys() {
  if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(KEY))) throw new InvalidOperationException(HOW);
  return [.. new[] { KEY, KEY + "_NEXT" }.Where(name => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))).Select(name => {
    var key = ECDsa.Create();
    try { key.ImportFromPem(Environment.GetEnvironmentVariable(name)); }
    catch (Exception e) when (e is ArgumentException or CryptographicException) { throw new InvalidOperationException($"The secret {name} is not a key in a PEM file. Run tools/UpdateForge/make-key.sh again.", e); }
    return key;
  })];
}

// Before anything is built: a release that the games don't believe isn't worth the wait.
static void Check(string version) {
  using var keys = Keyring.OfTheGame();
  var word = RandomNumberGenerator.GetBytes(32);
  foreach (var key in PrivateKeys()) {
    if (keys.IsEmpty) throw new InvalidOperationException($"There is a secret {KEY}, but no public key in OpenPolytopia.Updates/Keys. Commit the one that tools/UpdateForge/make-key.sh has written there.");
    if (!keys.HasSigned(word, key.SignData(word, HashAlgorithmName.SHA256))) throw new InvalidOperationException($"One of the secrets {KEY} and {KEY}_NEXT doesn't belong to any of the keys in OpenPolytopia.Updates/Keys: the games out there wouldn't believe this release.");
  }
  Console.WriteLine($"The games trust the key. Clients and servers have to agree on {NetworkConstants.VERSION}. What is new in {version}:");
  foreach (var line in Headlines.Of(version)) Console.WriteLine($"- {line}");
}

static void Inspect(string folder) {
  foreach (var file in Workmanship.Inspect(folder)) Console.WriteLine($"{Path.GetRelativePath(folder, file)} is optimized");
}

static void WriteCard(string package, string version, string platform, string program) {
  if (!File.Exists(Path.Combine(package, program))) throw new InvalidOperationException($"There is no {program} in {package}");
  Inspect(package);
  var place = PackageCard.PlaceIn(package);
  File.Delete(Path.Combine(package, place));
  // macOS signs afterwards, and what it adds isn't here: a signature can't be in a note that is signed.
  var card = new PackageCard(GameVersion.Parse(version).Text, platform, program, [.. Packer.FilesIn(package).Where(path => !path.StartsWith("Contents/_CodeSignature/", StringComparison.Ordinal)).Append(place).Order(StringComparer.Ordinal)]);
  File.WriteAllBytes(Path.Combine(package, place), card.Write());
  if (PackageCard.FindIn(package)?.Card.Version != version) throw new InvalidOperationException($"The note in {place} can't be read back");
  Console.WriteLine($"{place}: {version} for {platform}, {card.Files.Count} files");
}

static void Pack(string package, string output) {
  if (PackageCard.FindIn(package) is not var (_, card)) throw new InvalidOperationException($"{package} has no note inside: make it first");
  Releases.Pack(package, card, output);
}

static void Sign(string folder, string version) {
  using var keys = Keyring.OfTheGame();
  var news = Releases.Write(folder, version, NetworkConstants.VERSION, Headlines.Of(version), PrivateKeys());
  ReleaseNews.Read(File.ReadAllBytes(news), keys);
  Console.WriteLine($"{Path.GetFileName(news)}: {File.ReadAllText(news)}");
}
