namespace OpenPolytopia;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>
/// The card with the result of the day: what is on it, and how it gets into other programs. Nobody's real clipboard is touched here.
/// </summary>
public class ResultCardTest(Node testScene) : TestClass(testScene) {
  private static DailyPacket Today => new() {
    Day = new DateOnly(2026, 12, 24).DayNumber, Name = "Cloak and Stagger", Tribe = (uint)TribeType.Bardur, Turns = 20, Difficulty = 3, Rivals = "Old Stump, Tim Burr", MyPlace = 3, MyScore = 4210, HowMany = 12, Streak = 5,
  };

  private static MatchTale Tale(uint outAt = 0) => new() {
    Players = [
      new PlayerTale { PlayerId = 1, Tribe = (uint)TribeType.Bardur, Scores = [500, 900, 1800, 2600, 4210], OutAt = outAt },
      new PlayerTale { PlayerId = 2, Tribe = (uint)TribeType.Vengir, Scores = [510, 800, 1500, 2700, 3900] },
      new PlayerTale { PlayerId = 3, Tribe = (uint)TribeType.Kickoo, Scores = [480, 700, 900], OutAt = 3 },
    ],
  };

  private static string[] Words(ResultCard card) => [.. card.FindChildren("*", "Label", true, false).Cast<Label>().Select(label => label.Text)];

  [Test]
  public void TestWhatIsWrittenOnIt() {
    var all = Words(new ResultCard(new ResultCard.Result(Today, false, Tale())));
    foreach (var words in (string[])["24 December, 20 turns as the Bardur", "4,210", "Beat 2 Hard bots", "3rd of 12 today", "5 days in a row"]) all.ShouldContain(words);

    // Alone there is no board, and whoever gave up has beaten nobody.
    var few = Words(new ResultCard(new ResultCard.Result(Today, true, Tale(outAt: 7))));
    few.ShouldContain("Against 2 Hard bots");
    few.ShouldContain("Out on turn 7");
    few.ShouldNotContain(words => words.Contains("of 12", StringComparison.Ordinal));
    Words(new ResultCard(new ResultCard.Result(new DailyPacket { Day = 1, MyPlace = 1, HowMany = 1 }, false, null))).ShouldContain("First to finish today");
  }

  [Test, Timeout(40_000)]
  public async Task TestItIsPrintedWhereNobodySeesIt() {
    var with = (await ResultCard.PrintAsync(TestScene, new ResultCard.Result(Today, false, Tale()))).ShouldNotBeNull();
    var without = (await ResultCard.PrintAsync(TestScene, new ResultCard.Result(Today, false, null))).ShouldNotBeNull();
    with.GetWidth().ShouldBe(without.GetWidth());
    with.GetHeight().ShouldBeGreaterThan(without.GetHeight(), "Without a chart it doesn't need all that paper");
    with.GetPixel(with.GetWidth() / 2, with.GetHeight() - 90).IsEqualApprox(UiTheme.Paper).ShouldBeTrue();
    TestScene.GetChildren().OfType<SubViewport>().ShouldAllBe(room => room.IsQueuedForDeletion());
  }

  [Test, Timeout(40_000)]
  public async Task TestWhereItCannotBeCopiedItIsKept() {
    var album = Path.Combine(Path.GetTempPath(), $"openpolytopia-album-{Guid.NewGuid():N}");
    var (copy, copyWords, words) = (Postcard.Copy, Postcard.CopyWords, "");
    var postcard = new Postcard { Size = new Vector2(1280f, 720f) };
    TestScene.AddChild(postcard);
    (Postcard.Album, Postcard.CopyWords) = (album, text => words = text);
    try {
      Image? copied = null;
      Postcard.Copy = picture => (copied = picture) != null;
      (await postcard.ShareAsync(new ResultCard.Result(Today, false, Tale()))).ShouldBe(Shared.Picture);
      copied.ShouldNotBeNull();
      words.ShouldBeEmpty();
      Directory.Exists(album).ShouldBeFalse("Somebody asked for a copy, and not for one more file");

      Postcard.Copy = _ => false;
      (await postcard.ShareAsync(new ResultCard.Result(Today, false, Tale()))).ShouldBe(Shared.WordsAndFile);
      var file = Directory.GetFiles(album).ShouldHaveSingleItem();
      Path.GetFileName(file).ShouldBe("Cloak and Stagger.png");
      words.ShouldContain("Cloak and Stagger");

      // There can't be a folder where there is a file.
      (Postcard.Album, words) = (Path.Combine(file, "album"), "");
      (await postcard.ShareAsync(new ResultCard.Result(Today, false, Tale()))).ShouldBe(Shared.Words);
      words.ShouldContain("Cloak and Stagger");
      postcard.IsBusy.ShouldBeFalse();
    }
    finally {
      (Postcard.Copy, Postcard.CopyWords, Postcard.Album) = (copy, copyWords, null);
      postcard.QueueFree();
      if (Directory.Exists(album)) Directory.Delete(album, true);
    }
  }

  /// <summary>Windows wants the lines from the last to the first, and blue before red.</summary>
  [Test]
  public void TestABitmapForWindows() {
    var picture = Image.CreateEmpty(3, 2, false, Image.Format.Rgba8);
    picture.SetPixel(0, 0, new Color(1f, 0f, 0f));
    picture.SetPixel(2, 1, new Color(0f, 0f, 1f, 0.5f));
    var bytes = PictureClipboard.Windows.Bitmap(picture);
    bytes.Length.ShouldBe(40 + (3 * 2 * 4));
    (BitConverter.ToInt32(bytes, 0), BitConverter.ToInt32(bytes, 4), BitConverter.ToInt32(bytes, 8), BitConverter.ToInt16(bytes, 12), BitConverter.ToInt16(bytes, 14)).ShouldBe((40, 3, 2, (short)1, (short)32));
    bytes[(40 + 8)..(40 + 12)].ShouldBe([255, 0, 0, 255], "The last pixel of the last line comes with the first line");
    bytes[(40 + 12)..(40 + 16)].ShouldBe([0, 0, 255, 255], "The first pixel of the first line comes with the last one");
  }

  /// <summary>On Linux the picture goes through another program, and the game stands still until it's done with it.</summary>
  [Test]
  public void TestNobodyWaitsForAProgramThatDoesNotRead() {
    if (OS.GetName() == "Windows") return;
    var picture = new byte[600_000];
    PictureClipboard.Linux.Run("/bin/sh", picture, "-c", "cat > /dev/null").ShouldBeTrue();
    PictureClipboard.Linux.Run("/bin/sh", picture, "-c", "exit 1").ShouldBeFalse("It left before it had the whole picture");
    PictureClipboard.Linux.Run("a-program-that-nobody-has", picture).ShouldBeFalse();
    var since = Time.GetTicksMsec();
    PictureClipboard.Linux.Run("/bin/sh", picture, "-c", "cat > /dev/null; sleep 9 &").ShouldBeTrue("Whoever holds the picture stays behind, and that's fine");
    PictureClipboard.Linux.Run("/bin/sh", picture, "-c", "sleep 9").ShouldBeFalse();
    (Time.GetTicksMsec() - since).ShouldBeLessThan(5000ul);
  }

  /// <summary>Only on a Mac, and on a pasteboard that nobody else uses.</summary>
  [Test]
  public void TestAPasteboardTakesIt() {
    if (OS.GetName() != "macOS") return;
    var picture = Image.CreateEmpty(64, 40, false, Image.Format.Rgba8);
    picture.Fill(Colors.Orange);
    var (png, board) = (picture.SavePngToBuffer(), PictureClipboard.Mac.Another());
    board.ShouldNotBe(0);
    try {
      PictureClipboard.Mac.SizeOn(board).ShouldBe(0);
      PictureClipboard.Mac.Copy(png, board).ShouldBeTrue();
      PictureClipboard.Mac.SizeOn(board).ShouldBe(png.Length);
    }
    finally { PictureClipboard.Mac.ThrowAway(board); }
  }
}
