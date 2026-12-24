namespace OpenPolytopia;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>A picture of the table ends up on paper, with the others, and never on top of another one.</summary>
public class PostcardTest(Node testScene) : TestClass(testScene) {
  [Test, Timeout(40_000)]
  public async Task TestAPictureIsPrintedAndKept() => await WithAnAlbumAsync(async (card, album) => {
    var picture = Image.CreateEmpty(320, 180, false, Image.Format.Rgba8);
    picture.Fill(new Color(0f, 0.5f, 0f));
    var path = await card.MakeAsync(picture, "The Snoring Ambassador", "Turn 4, 24 December 2026");
    path.ShouldBe(Path.Combine(album, "The Snoring Ambassador.png"));
    card.IsBusy.ShouldBeFalse();

    var print = Image.LoadFromFile(path!);
    print.GetWidth().ShouldBeGreaterThan(1600, "There is paper all around it");
    print.GetPixel(4, 4).IsEqualApprox(UiTheme.Cream).ShouldBeTrue($"Paper, not {print.GetPixel(4, 4)}");
    var middle = print.GetPixel(print.GetWidth() / 2, print.GetHeight() / 2);
    (middle.R < 0.1f, Mathf.Abs(middle.G - 0.5f) < 0.03f, middle.B < 0.1f).ShouldBe((true, true, true), $"The picture, not {middle}");
    // The line below it is written in ink: something there is much darker than the paper.
    Enumerable.Range(50, 500).Any(x => Enumerable.Range(print.GetHeight() - 100, 70).Any(y => print.GetPixel(x, y).Luminance < 0.4f)).ShouldBeTrue("Nobody would know what it is");

    (await card.MakeAsync(picture, "The Snoring Ambassador", "Turn 5")).ShouldBe(Path.Combine(album, "The Snoring Ambassador 2.png"));
    Directory.GetFiles(album).Length.ShouldBe(2);
  });

  [Test, Timeout(40_000)]
  public async Task TestThereMayBeNoPlaceForIt() => await WithAnAlbumAsync(async (card, album) => {
    await File.WriteAllTextAsync(album, "Somebody called a file like the album");
    try { (await card.MakeAsync(Image.CreateEmpty(32, 18, false, Image.Format.Rgba8), "Lost", "")).ShouldBeNull(); }
    finally { File.Delete(album); }
    card.IsBusy.ShouldBeFalse("The next one may be luckier");
  });

  [Test]
  public void TestAnyNameOfAMatchIsAGoodNameForAFile() {
    var folder = Path.GetTempPath();
    Path.GetFileName(Postcard.FreeName(folder, "Who? Me: \"never\" / always...")).ShouldBe("Who Me never  always.png");
    Path.GetFileName(Postcard.FreeName(folder, "../../..")).ShouldBe("OpenPolytopia.png");
    Path.GetFileName(Postcard.FreeName(folder, "Who's là")).ShouldBe("Who's là.png");
  }

  private async Task WithAnAlbumAsync(Func<Postcard, string, Task> test) {
    var album = Path.Combine(Path.GetTempPath(), $"openpolytopia-album-{Guid.NewGuid():N}");
    var card = new Postcard { Size = new Vector2(1280f, 720f) };
    TestScene.AddChild(card);
    Postcard.Album = album;
    try { await test(card, album); }
    finally {
      Postcard.Album = null;
      card.QueueFree();
      if (Directory.Exists(album)) Directory.Delete(album, true);
    }
  }
}
