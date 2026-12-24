// cspell:ignore größe lproj
namespace OpenPolytopia;

using System.Security.Cryptography;
using System.Text;
using OpenPolytopia.Updates;
using Shouldly;

/// <summary>Files are cut, described and signed, and nothing that comes back is believed before it has been checked.</summary>
public class UpdatePiecesTest {
  private static byte[] Noise(int length, int seed = 7) {
    var data = new byte[length];
    new Random(seed).NextBytes(data);
    return data;
  }

  private static List<string> Cut(byte[] data) {
    List<string> pieces = [];
    var end = 0L;
    // Streams give what they have, and not what one would like.
    Cutter.Cut(new Trickle(data), (offset, piece) => {
      offset.ShouldBe(end);
      end += piece.Length;
      pieces.Add(PackageIndex.HashOf(piece));
      piece.Length.ShouldBeLessThanOrEqualTo(Cutter.MOST);
      if (end < data.Length) piece.Length.ShouldBeGreaterThanOrEqualTo(Cutter.LEAST);
    });
    end.ShouldBe(data.Length);
    return pieces;
  }

  /// <summary>A stream that never gives more than a few thousand bytes at a time.</summary>
  private sealed class Trickle(byte[] data) : MemoryStream(data) {
    public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 5000)]);
  }

  [Fact]
  public void TestFilesAreAlwaysCutInTheSamePlaces() {
    var pieces = Cut(Noise(3_000_000));
    pieces.Count.ShouldBeInRange(30, 70);
    // Whoever changes the cutter makes everybody download everything again, once: better to know it.
    PackageIndex.HashOf(Encoding.ASCII.GetBytes(string.Join('\n', pieces))).ShouldBe("5f4e80304724b297626b95c1b69f7d093bda5bad01bcd76976c148a78368babf");
    Cut([]).ShouldBeEmpty();
    Cut(Noise(100)).Count.ShouldBe(1);
    // There is no reason to cut nothing at all anywhere, but the pieces can't be endless.
    Cut(new byte[Cutter.MOST * 3]).Distinct().Count().ShouldBe(1);
  }

  [Fact]
  public void TestWhatIsTheSameIsFoundAgainWhereverItHasGone() {
    var data = Noise(4_000_000);
    var before = Cut(data);
    // Something is written in the middle, something else is missing at the beginning.
    foreach (var changed in (byte[][])[[.. data[..2_000_000], .. "hello"u8, .. data[2_000_000..]], data[1234..]]) {
      var fresh = Cut(changed).Except(before).Count();
      fresh.ShouldBeInRange(1, 4);
    }
  }

  [Theory]
  [InlineData("0.4.0", "0.5.0"), InlineData("0.9.0", "0.10.0"), InlineData("0.5.0-rc.1", "0.5.0"), InlineData("0.5.0-rc.2", "0.5.0-rc.10"), InlineData("0.5.0-alpha", "0.5.0-alpha.1"), InlineData("0.5.0-1", "0.5.0-a"), InlineData("1.0.0", "2.0.0-rc.1")]
  public void TestVersionsHaveAnOrder(string old, string now) {
    (GameVersion.Parse(now) > GameVersion.Parse(old)).ShouldBeTrue();
    (GameVersion.Parse(old) < GameVersion.Parse(now)).ShouldBeTrue();
    GameVersion.Parse(old).ShouldBe(GameVersion.Parse(old));
  }

  [Theory]
  [InlineData(""), InlineData("v0.5.0"), InlineData("0.5"), InlineData("0.05.0"), InlineData("0.5.0-"), InlineData("0.5.0/../x"), InlineData("99999999999.0.0"), InlineData(null)]
  public void TestOtherThingsAreNotVersions(string? text) => GameVersion.TryParse(text).ShouldBeNull();

  [Theory]
  [InlineData("../x"), InlineData("a/../../x"), InlineData("/etc/passwd"), InlineData("C:/x"), InlineData("C:x"), InlineData(@"a\b"), InlineData("a//b"), InlineData("a/"), InlineData("./a"), InlineData(""),
   InlineData("a/NUL"), InlineData("con.txt"), InlineData("a/lpt1.dll"), InlineData("name."), InlineData("name "), InlineData(" name"), InlineData("a\0b"), InlineData("a\nb"), InlineData("x:stream"), InlineData("a?"), InlineData("größe"), InlineData("~/x\u202e")]
  public void TestPathsThatLeadSomewhereElseAreNotPaths(string path) => PackagePath.IsSafe(path).ShouldBeFalse();

  [Fact]
  public void TestPathsHaveToFitTogetherOnEveryDisk() {
    PackagePath.AreSafe(["OpenPolytopia.exe", "data_OpenPolytopia_windows_x86_64/System.dll", "Contents/Resources/zh_Hans.lproj/InfoPlist.strings", "a~b (1).txt"]).ShouldBeTrue();
    PackagePath.AreSafe(["a/B.dll", "a/b.dll"]).ShouldBeFalse("On Windows it's the same file");
    PackagePath.AreSafe(["a/b", "A"]).ShouldBeFalse("There can't be a file where a folder has to be");
    PackagePath.AreSafe(["a/b/c", "a/b"]).ShouldBeFalse();
  }

  private static PackageIndex SmallIndex() => new("0.5.0", "linux-x64", [new PackedFile("game", 5, true, new string('a', 64), [0, 0])], [new Piece(new string('b', 64), 5, 5)]) { };

  [Fact]
  public void TestAnIndexIsOnlyBelievedIfItMakesSense() {
    var fine = SmallIndex() with { Files = [new PackedFile("data/game", 10, true, new string('a', 64), [0, 0]), new PackedFile("empty", 0, false, new string('c', 64), [])] };
    var back = PackageIndex.Read(fine.Write());
    back.Files.Select(file => (file.Path, file.Size, file.Runs, file.Sha256, string.Join(',', file.Pieces))).ShouldBe(fine.Files.Select(file => (file.Path, file.Size, file.Runs, file.Sha256, string.Join(',', file.Pieces))));
    back.Pieces.ShouldBe(fine.Pieces);

    PackageIndex With(PackedFile file) => fine with { Files = [file] };
    var game = fine.Files[0];
    PackageIndex[] wrong = [
      With(game with { Path = "../game" }), With(game with { Size = 11 }), With(game with { Pieces = [0, 1] }), With(game with { Pieces = [-1, 0] }), With(game with { Sha256 = "x" }), With(game with { Path = null! }), With(null!),
      fine with { Files = [] }, fine with { Files = [game, game with { Path = "DATA/GAME" }] }, fine with { Version = "new" }, fine with { Platform = "../x" }, fine with { Pieces = null! },
      fine with { Pieces = [new Piece(new string('b', 64), 5, 6)] }, fine with { Pieces = [new Piece(new string('b', 64), 5, 0)] }, fine with { Pieces = [new Piece(new string('B', 64), 5, 5)] },
    ];
    foreach (var index in wrong) Should.Throw<UpdateException>(() => PackageIndex.Read(index.Write())).Trouble.ShouldBe(Trouble.Forged);
    foreach (var junk in (byte[][])[[], Noise(500), fine.Write()[..^3], Encoding.UTF8.GetBytes("{}")]) Should.Throw<UpdateException>(() => PackageIndex.Read(junk)).Trouble.ShouldBe(Trouble.Forged);
  }

  // The first word ------------------------------------------------------------------------------------------------------

  private static readonly Asset _asset = new("OpenPolytopia-Update-0.5.0-linux-x64.index", 10, new string('a', 64));
  private static readonly ReleaseNews _news = new(ReleaseNews.OUR_REPOSITORY, "0.5.0", "0.5.0", new DateOnly(2027, 1, 6), ["Bots learn to lose", "“Quotes” & <angles>"], new Dictionary<string, PackageOffer> { ["linux-x64"] = new(_asset, _asset with { Name = "x.pieces" }) });

  private static Keyring KeyOf(ECDsa key) => Keyring.Of(key.ExportSubjectPublicKeyInfoPem());

  [Fact]
  public void TestTheNewsAreOnlyBelievedIfSomebodyWeKnowHasSignedThem() {
    using var ours = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    using var theirs = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    using var keys = KeyOf(ours);
    var file = _news.Sign(ours);
    var read = ReleaseNews.Read(file, keys);
    (read.Version, read.Protocol, read.Date).ShouldBe(("0.5.0", "0.5.0", _news.Date));
    read.Headlines.ShouldBe(_news.Headlines);
    read.Packages["linux-x64"].ShouldBe(_news.Packages["linux-x64"]);
    // When the key changes, a release is signed with both.
    ReleaseNews.Read(_news.Sign(theirs, ours), keys).Version.ShouldBe("0.5.0");

    // One letter more or less, and it was never said.
    var text = Encoding.UTF8.GetString(file);
    string[] forged = [text.Replace("\"version\":\"0.5.0\"", "\"version\":\"0.6.0\""), text.Replace("lose", "win"), text.Replace("\"signatures\":[", "\"signatures\":[\"AAAA\"],\"x\":["), text[..^1], "{}", "[]", "null", ""];
    foreach (var lie in forged) {
      lie.ShouldNotBe(text);
      Should.Throw<UpdateException>(() => ReleaseNews.Read(Encoding.UTF8.GetBytes(lie), keys)).Trouble.ShouldBe(Trouble.Forged, lie);
    }
    Should.Throw<UpdateException>(() => ReleaseNews.Read(_news.Sign(theirs), keys)).Trouble.ShouldBe(Trouble.Forged);
    Should.Throw<UpdateException>(() => ReleaseNews.Read(_news.Sign(), keys)).Trouble.ShouldBe(Trouble.Forged);
    using var nobody = new Keyring();
    Should.Throw<UpdateException>(() => ReleaseNews.Read(file, nobody));
  }

  [Fact]
  public void TestASignatureIsOnlyGoodForThisGameAndForNamesThatAreNames() {
    using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    using var keys = KeyOf(key);
    var offer = _news.Packages["linux-x64"];
    ReleaseNews With(PackageOffer package) => _news with { Packages = new Dictionary<string, PackageOffer> { ["linux-x64"] = package } };
    ReleaseNews[] wrong = [
      _news with { Repository = "Somebody/Else" }, _news with { Version = "latest" }, _news with { Version = "0.5.0/../../x" }, _news with { Protocol = "" }, _news with { Headlines = null! }, _news with { Packages = null! },
      With(offer with { Index = _asset with { Name = "../index" } }), With(offer with { Index = _asset with { Name = "a/b" } }), With(offer with { Pieces = _asset with { Sha256 = "" } }), With(offer with { Index = _asset with { Size = long.MaxValue } }), With(offer with { Index = null! }),
    ];
    foreach (var news in wrong) Should.Throw<UpdateException>(() => ReleaseNews.Read(news.Sign(key), keys)).Trouble.ShouldBe(Trouble.Forged);
    using var small = ECDsa.Create(ECCurve.NamedCurves.nistP384);
    Should.Throw<CryptographicException>(() => KeyOf(small));
  }

  [Fact]
  public void TestNobodyIsAskedThatHasNothingToDoWithIt() {
    var official = Feed.Official;
    official.News.ToString().ShouldBe("https://github.com/Enn3Developer/OpenPolytopia/releases/latest/download/OpenPolytopia-Update.json");
    official.FileOf("0.5.0", "x.index").ToString().ShouldBe("https://github.com/Enn3Developer/OpenPolytopia/releases/download/v0.5.0/x.index");
    foreach (var fine in (string[])["https://github.com/x", "https://release-assets.githubusercontent.com/x?sig=1", "https://objects.githubusercontent.com/"]) official.Allows(new Uri(fine)).ShouldBeTrue(fine);
    foreach (var wrong in (string[])["http://github.com/x", "https://github.com:8443/x", "https://me@github.com/x", "https://github.com.evil.org/x", "https://evilgithubusercontent.com/", "https://127.0.0.1/", "https://gıthub.com/", "file:///etc/passwd"]) official.Allows(new Uri(wrong)).ShouldBeFalse(wrong);
    // A test can bring its own server, but only from this computer.
    foreach (var wrong in (string?[])[null, "", "x", "https://github.com/a/releases", "http://192.168.1.4/releases", "http://localhost.evil.org/", "http://localhost/", "http://me@127.0.0.1/", "file:///tmp"]) Feed.ForTest(wrong).ShouldBeNull(wrong);
    var test = Feed.ForTest("http://127.0.0.1:1234/releases")!;
    test.News.ToString().ShouldBe("http://127.0.0.1:1234/releases/latest/download/OpenPolytopia-Update.json");
    test.Allows(new Uri("http://127.0.0.1:99/x")).ShouldBeTrue();
    test.Allows(new Uri("https://github.com/x")).ShouldBeFalse("A test has nothing to do there");
    Feed.ForTest("http://[::1]:80/r").ShouldNotBeNull();
  }

  [Fact]
  public void TestAnErrandSurvivesTheCommandLine() {
    var errand = new Errand(ErrandKind.Install, "/Games/Ünï code/Open Polytopia.app/x", Watched: 12, Patience: 7, Log: "/tmp/a b.txt", Arguments: ["--headless", "--", "--server-host=x", "--update-now"]);
    var back = Errand.In(errand.Write())!;
    back.Arguments.ShouldBe(errand.Arguments);
    (back with { Arguments = null }).ShouldBe(errand with { Arguments = null });
    // What the game was started with is for the game that comes next, and not for whoever does the errand.
    var quiet = Errand.In(new Errand(ErrandKind.Install, "x", Arguments: ["--update-patience=3", "--update-watch=3"]).Write())!;
    (quiet.Patience, quiet.Watched).ShouldBe((Errand.USUAL_PATIENCE, 0));
    Errand.In(new Errand(ErrandKind.Try, "word").Write())!.Kind.ShouldBe(ErrandKind.Try);
    Errand.In(["--server-host=x", "--self-check"]).ShouldBeNull();
  }
}
