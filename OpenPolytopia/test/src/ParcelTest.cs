namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;
using Updates;

/// <summary>A new version arrives as a parcel: what is said about it, and the one button that makes sense.</summary>
public class ParcelTest(Node testScene) : TestClass(testScene) {
  private static readonly ReleaseNews _news = new(ReleaseNews.OUR_REPOSITORY, "0.5.0", "x", new DateOnly(2027, 1, 6), ["Bots learn to lose"], new Dictionary<string, PackageOffer>());

  private static Delivery At(Stage stage, Trouble trouble = Trouble.None, Obstacle obstacle = Obstacle.None, bool isWelcome = false, bool isForeign = false, bool isPlaying = false, bool hasNews = true, long total = 0, PieceCount? count = null, bool isOldNews = false) =>
    new(new UpdateStatus(stage, hasNews ? _news : null, total / 2, total, trouble, new DateTime(2027, 1, 6, 9, 5, 0), count, IsOldNews: isOldNews), Habit.OnTheirOwn, obstacle, "0.4.0", isWelcome, isForeign, isPlaying);

  private async Task FrameAsync() => await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);

  /// <summary>Lets the postman say something for a while, and puts everything back.</summary>
  private async Task PretendAsync(Func<Postman, Task> play) {
    var postman = Postman.Instance!;
    try { await play(postman); }
    finally {
      postman.Pretend(null);
      await FrameAsync();
    }
  }

  [Test]
  public void TestThereIsAlwaysSomethingToSayAndItsNeverAnError() {
    HashSet<string> said = [];
    foreach (var stage in Enum.GetValues<Stage>()) foreach (var trouble in Enum.GetValues<Trouble>()) foreach (var obstacle in Enum.GetValues<Obstacle>()) foreach (var total in (long[])[0, 31_000_000]) {
      var line = ParcelWords.Line(At(stage, trouble, obstacle, total: total));
      line.ShouldNotBeNullOrWhiteSpace();
      line.Length.ShouldBeLessThan(125, line);
      "?.!".ShouldContain(line[^1], line);
      foreach (var word in (string[])["Exception", "error", "HTTP", "SHA", "protocol", "manifest", "null"]) line.ShouldNotContain(word, Case.Insensitive, line);
      said.Add(line);
    }
    said.Count.ShouldBeGreaterThan(20);
  }

  [Test]
  public void TestWhatIsSaidAboutEachMoment() {
    ParcelWords.Line(At(Stage.Arriving, total: 31_000_000)).ShouldBe("16 of 31 MB are here. It goes on while you play.");
    ParcelWords.Line(At(Stage.Arriving, total: 400_000)).ShouldContain("less than 1 MB");
    ParcelWords.Line(At(Stage.Ready, isWelcome: true)).ShouldBe("It unpacks itself the next time you open the game.");
    ParcelWords.Line(At(Stage.Ready, isForeign: true)).ShouldBe("It's here, and stays packed until you say so.");
    ParcelWords.Line(At(Stage.Resting, hasNews: false)).ShouldBe("This is the last version. Somebody has looked at 09:05.");
    ParcelWords.Line(At(Stage.Resting, hasNews: false, count: new PieceCount(214, 0))).ShouldBe("All 214 pieces are there, and none is broken.");
    ParcelWords.Line(At(Stage.Returned, Trouble.DoesNotStart)).ShouldBe("0.5.0 doesn't start on this computer. You still have 0.4.0, and nothing is lost.");
    ParcelWords.Warning(At(Stage.Ready)).ShouldBeNull();
    ParcelWords.Warning(At(Stage.Ready, isForeign: true)).ShouldNotBeNull();
  }

  [Test]
  public void TestThereIsOnlyOneThingToDo() {
    ParcelDeed Deed(Delivery delivery) => ParcelWords.Button(delivery).Deed;
    Deed(At(Stage.Found)).ShouldBe(ParcelDeed.BringIt);
    Deed(At(Stage.Arriving, total: 10)).ShouldBe(ParcelDeed.None);
    Deed(At(Stage.Arriving, Trouble.Offline)).ShouldBe(ParcelDeed.TryNow);
    Deed(At(Stage.Ready)).ShouldBe(ParcelDeed.Restart);
    Deed(At(Stage.Ready, isPlaying: true)).ShouldBe(ParcelDeed.None, "Nothing interrupts a match");
    Deed(At(Stage.Returned, Trouble.DoesNotStart)).ShouldBe(ParcelDeed.TryAgain);
    Deed(At(Stage.Returned, Trouble.Forbidden)).ShouldBe(ParcelDeed.ShowByHand);
    // Where the game can't do it by itself there is still a way to get it.
    foreach (var obstacle in (Obstacle[])[Obstacle.NotWritable, Obstacle.Translocated, Obstacle.PrivateFolder]) Deed(At(Stage.Found, obstacle: obstacle)).ShouldBe(ParcelDeed.Download);
    Deed(At(Stage.Found, obstacle: Obstacle.NotAPackage)).ShouldBe(ParcelDeed.None);
    foreach (var stage in Enum.GetValues<Stage>()) {
      var (deed, text) = ParcelWords.Button(At(stage));
      (text.Length > 0).ShouldBe(deed != ParcelDeed.None);
    }
  }

  [Test]
  public void TestAParcelIsOnlyThereForSomethingNew() {
    foreach (var stage in (Stage[])[Stage.Found, Stage.Arriving, Stage.Trying, Stage.Ready, Stage.Returned]) At(stage).HasParcel.ShouldBeTrue($"{stage}");
    // It doesn't go away while somebody has another look, and comes back a moment later.
    At(Stage.Looking).HasParcel.ShouldBeTrue();
    At(Stage.Resting).HasParcel.ShouldBeFalse();
    foreach (var stage in (Stage[])[Stage.Looking, Stage.Counting, Stage.Ready]) At(stage, hasNews: false).HasParcel.ShouldBeFalse($"{stage}");
    At(Stage.Returned, isOldNews: true).HasParcel.ShouldBeFalse("Who knows it already doesn't have to see it every day");
  }

  [Test, Timeout(40_000)]
  public async Task TestTheWindowShowsWhatIsInItAndFollowsTheNews() => await PretendAsync(async postman => {
    using var eyes = new EyesClosed();
    var window = new ParcelWindow();
    TestScene.AddChild(window);
    try {
      postman.Pretend(At(Stage.Arriving, total: 31_000_000));
      window.Shown.ShouldBeFalse("Nobody has asked for it");
      window.Open();
      string[] Said() => [.. window.FindChildren("*", "Label", true, false).Cast<Label>().Where(label => label.IsVisibleInTree()).Select(label => label.Text)];
      Button? With(string text) => window.FindChildren("*", "Button", true, false).Cast<Button>().FirstOrDefault(button => button.IsVisibleInTree() && button.Text == text);
      Said().ShouldContain("Bots learn to lose");
      Said().ShouldContain("0.5.0");
      With("Restart now").ShouldBeNull();
      var bar = window.FindChildren("*", "ProgressBar", true, false).Cast<ProgressBar>().Single();
      (bar.Visible, bar.Value / bar.MaxValue).ShouldBe((true, 0.5));
      postman.Pretend(At(Stage.Ready, isForeign: true));
      bar.Visible.ShouldBeFalse();
      With("Restart now").ShouldNotBeNull();
      With("Next time").ShouldNotBeNull();
      // Two of the buttons have a name from this table. Whoever has never sat at it finds the usual words behind them.
      With("Look now")!.TooltipText.ShouldStartWith("Check for updates");
      With("Count the pieces")!.TooltipText.ShouldStartWith("Verify the files");
      window._Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
      window.Shown.ShouldBeFalse();
      // Whoever has built the game has nothing to choose.
      postman.Pretend(At(Stage.Resting, obstacle: Obstacle.NotAPackage, hasNews: false));
      window.Open();
      Said().ShouldContain("Somebody has built this copy by hand. It stays as it is.");
      With("Look now").ShouldBeNull();
    }
    finally { window.QueueFree(); }
    await FrameAsync();
  });

  [Test, Timeout(40_000)]
  public async Task TestTheSignIsOnlyThereWithAParcel() => await PretendAsync(async postman => {
    using var eyes = new EyesClosed();
    var window = new ParcelWindow();
    var sign = new ParcelSign(window);
    foreach (var node in (Node[])[window, sign]) TestScene.AddChild(node);
    try {
      sign.Visible.ShouldBeFalse();
      postman.Pretend(At(Stage.Arriving));
      sign.Visible.ShouldBeTrue();
      sign.TooltipText.ShouldContain("0.5.0");
      sign.EmitSignal(BaseButton.SignalName.Pressed);
      window.Shown.ShouldBeTrue();
      postman.Pretend(At(Stage.Resting));
      sign.Visible.ShouldBeFalse();
    }
    finally { foreach (var node in (Node[])[window, sign]) node.QueueFree(); }
    await FrameAsync();
  });

  [Test, Timeout(40_000)]
  public async Task TestWhoeverIsTurnedAwayGetsAnOffer() => await PretendAsync(async postman => {
    using var eyes = new EyesClosed();
    var window = new ParcelWindow();
    TestScene.AddChild(window);
    List<(string Words, bool IsBad)> said = [];
    var offer = new ParcelOffer(window, (words, isBad) => said.Add((words, isBad)));
    Delivery LookedAt(DateTime looked) => At(Stage.Resting, hasNews: false) with { Update = new UpdateStatus(Stage.Resting, Looked: looked) };
    try {
      // Somebody has looked this morning, but the server may have changed since then.
      postman.Pretend(LookedAt(DateTime.Now.AddHours(-3)));
      offer.Read();
      offer.TurnedAway(ServerAddress.Official);
      said.ShouldBeEmpty();
      postman.Pretend(At(Stage.Found, isForeign: true));
      offer.Read();
      said.ShouldBe([("enn3.ovh plays another version of the game. There is a newer one in the parcel", false)]);
      window.Shown.ShouldBeTrue();
      window.Close();
      offer.Read();
      window.Shown.ShouldBeFalse("Once is enough");
      // This time there is nothing newer: then it's the server that is behind.
      offer.TurnedAway(ServerAddress.Official);
      said.Clear();
      window.Close();
      postman.Pretend(LookedAt(DateTime.Now.AddHours(-3)));
      offer.TurnedAway(ServerAddress.Official);
      postman.Pretend(LookedAt(DateTime.Now.AddSeconds(1)));
      offer.Read();
      said.ShouldBe([("enn3.ovh plays an older version of the game: you have the last one (0.4.0)", true)]);
      window.Shown.ShouldBeFalse();
    }
    finally { window.QueueFree(); }
    await FrameAsync();
  });

  [Test, Timeout(40_000)]
  public async Task TestItLandsAndStaysWhereItWasPut() {
    var parcel = new Parcel(new ModelLibrary());
    TestScene.AddChild(parcel);
    try {
      List<float> hits = [];
      parcel.Landed += hits.Add;
      parcel.Address("0.5.0-rc.12");
      parcel.IsMoving.ShouldBeFalse("It has been there for a while");
      parcel.Arrive();
      var whole = parcel.GetChildren().OfType<Node3D>().First();
      (whole.Position.Length() > 5f).ShouldBeTrue("It comes from far away");
      var lowest = float.MaxValue;
      for (var i = 0; i < 600 && parcel.IsMoving; i++) {
        parcel.Advance(1f / 60f);
        for (var corner = 0; corner < 8; corner++) lowest = Mathf.Min(lowest, (whole.Transform * parcel.Body.GetEndpoint(corner)).Y);
      }
      parcel.IsMoving.ShouldBeFalse();
      lowest.ShouldBeGreaterThan(-0.02f, "It never goes through the table");
      whole.Transform.IsEqualApprox(Transform3D.Identity).ShouldBeTrue();
      hits.ShouldBe([0.7f, 1f]);
    }
    finally { parcel.QueueFree(); }
    await FrameAsync();
  }

  [Test]
  public void TestTheChoiceIsKept() {
    var settings = Settings.Instance!;
    var before = settings.Updates;
    try {
      settings.Updates = Habit.AskFirst;
      settings.Updates.ShouldBe(Habit.AskFirst);
    }
    finally { settings.Updates = before; }
    // Whoever works on the game keeps the one that they have.
    Postman.Instance!.Delivery.Obstacle.ShouldBe(Obstacle.NotAPackage);
    Postman.IsAtWork.ShouldBeFalse();
  }
}
