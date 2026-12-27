// cspell:ignore Giochi runtimeconfig
namespace OpenPolytopia;

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using OpenPolytopia.Updates;
using UpdateForge;

/// <summary>
/// Everything that the tests of the updates need: a folder that goes away, versions of a game that doesn't exist, and a server that
/// has them. The name of the folder is one that people would use, spaces and accents included.
/// </summary>
internal sealed class UpdateTestKit : IDisposable {
  public const string PLATFORM = "test-x64", DATA = "data_StandIn";
  /// <summary>The files of the program that plays the part of the game. They are next to the tests.</summary>
  private static readonly string[] _program = [OperatingSystem.IsWindows() ? "StandIn.exe" : "StandIn", "StandIn.dll", "StandIn.deps.json", "StandIn.runtimeconfig.json", "OpenPolytopia.Updates.dll"];

  private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
  private readonly string _root = Directory.CreateTempSubdirectory("openpolytopia-update-").FullName;

  public ReleaseServer Server { get; }
  public string Key => Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo());
  public string Releases => Path.Combine(_root, "releases");
  /// <summary>Where the game is installed.</summary>
  public string Home => Path.Combine(_root, "Giochi di Zoë");
  public string Program => Path.Combine(Home, _program[0]);
  public string LogFile => Path.Combine(_root, "log.txt");
  public string Log => Handover.ReadLog(LogFile);
  public Feed Feed => Feed.ForTest(Server.Address)!;
  public Keyring Keys => Keyring.Of(Key);

  static UpdateTestKit() {
    // The programs that the tests start need the same .NET as the tests, wherever it is.
    var runtime = new DirectoryInfo(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory());
    Environment.SetEnvironmentVariable("DOTNET_ROOT", runtime.Parent!.Parent!.Parent!.FullName);
  }

  public UpdateTestKit() {
    Directory.CreateDirectory(Releases);
    Server = new ReleaseServer(Releases);
  }

  public void Dispose() {
    Server.Dispose();
    _key.Dispose();
    // Whoever is still doing something in there has nothing to do any more.
    foreach (var process in Process.GetProcessesByName("StandIn")) {
      using (process) {
        try { if (process.MainModule?.FileName.Contains(Path.GetFileName(_root), StringComparison.Ordinal) == true) process.Kill(); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
      }
    }
    for (var tries = 0; tries < 20 && Directory.Exists(_root); tries++) {
      try { Directory.Delete(_root, recursive: true); }
      catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
    }
  }

  /// <summary>A lot of something that looks like music, with some words in the middle: what is in the big file of a game.</summary>
  public static byte[] Music(string words = "", int length = 1_500_000) {
    var data = new byte[length];
    new Random(1).NextBytes(data);
    return [.. data[..(length / 2)], .. Encoding.UTF8.GetBytes(words), .. data[(length / 2)..]];
  }

  /// <summary>Makes a version of the game in a folder. It can be started, if somebody wants to.</summary>
  /// <param name="folder">Where.</param>
  /// <param name="version">Which one.</param>
  /// <param name="more">What is special about it: files, with what is in them. A null takes one away.</param>
  public static PackageCard Make(string folder, string version, params (string Path, byte[]? Data)[] more) {
    Directory.CreateDirectory(Path.Combine(folder, DATA));
    foreach (var name in _program) File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(folder, name), overwrite: true);
    foreach (var (path, data) in (((string, byte[]?)[])[($"{DATA}/music.pck", Music(version)), ($"{DATA}/rules.txt", "The same in all of them"u8.ToArray())]).Concat(more)) {
      var file = Path.Combine(folder, path);
      if (data == null) File.Delete(file);
      else {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, data);
      }
    }
    var card = new PackageCard(version, PLATFORM, _program[0], [.. Packer.FilesIn(folder).Append($"{DATA}/{PackageCard.NAME}").Distinct().Order(StringComparer.Ordinal)]);
    File.WriteAllBytes(Path.Combine(folder, DATA, PackageCard.NAME), card.Write());
    return card;
  }

  /// <summary>Puts a version on the server. Its folder is still there afterwards, to compare.</summary>
  public string Release(string version, string protocol = "1", bool isLatest = true, params (string Path, byte[]? Data)[] more) {
    var folder = Path.Combine(_root, "made", version);
    Make(folder, version, more);
    var release = Directory.CreateDirectory(Path.Combine(Releases, version)).FullName;
    PackageIndex index;
    using (var pieces = File.Create(Path.Combine(release, "all.pieces"))) index = Packer.Pack(folder, version, PLATFORM, pieces, quality: 1);
    File.WriteAllBytes(Path.Combine(release, "all.index"), index.Write());
    Asset Describe(string name) => new(name, new FileInfo(Path.Combine(release, name)).Length, PackageIndex.HashOf(File.ReadAllBytes(Path.Combine(release, name))));
    var news = new ReleaseNews(ReleaseNews.OUR_REPOSITORY, version, protocol, new DateOnly(2027, 1, 6), [$"All about {version}"], new Dictionary<string, PackageOffer> { [PLATFORM] = new(Describe("all.index"), Describe("all.pieces")) });
    File.WriteAllBytes(Path.Combine(release, ReleaseNews.NAME), news.Sign(_key));
    if (isLatest) Server.Latest = version;
    return folder;
  }

  /// <summary>Everything in a folder, with what is in it: to see whether two of them are the same. What is hidden can belong to somebody who is still at work.</summary>
  public static SortedDictionary<string, string> Look(string folder, bool isHiddenToo = true) =>
    new(Packer.FilesIn(folder).Where(path => isHiddenToo || !path.StartsWith('.')).ToDictionary(path => path, path => PackageIndex.HashOf(File.ReadAllBytes(Path.Combine(folder, path)))), StringComparer.Ordinal);
}
