namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
using Godot;
using Shouldly;

/// <summary>Everything that players can make theirs: the pieces, the table, the records and the keys.</summary>
public class WorkbenchTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));
  private static T Field<T>(object of, string name) => (T)of.GetType().GetField(name, ANY)!.GetValue(of)!;

  /// <summary>Somebody else's pieces, table and keys: the ones of whoever runs the tests are back at the end.</summary>
  private static void Borrowed(Action test) {
    var (settings, sets) = (Settings.Instance!, MySet.FilePath);
    var (look, away) = (settings.Look, settings.PutAway);
    var keys = Enum.GetValues<Shortcut>().ToDictionary(shortcut => shortcut, Shortcuts.Of);
    MySet.FilePath = "user://sets_test.cfg";
    MySet.Leave();
    try { test(); }
    finally {
      DirAccess.RemoveAbsolute(MySet.FilePath);
      MySet.FilePath = sets;
      MySet.Leave();
      (settings.Look, settings.PutAway) = (look, away);
      foreach (var (shortcut, key) in keys) settings.KeepKey(shortcut, key);
    }
  }

  private void WithBench(Action<WorkbenchWindow> test) => Borrowed(() => {
    var bench = new WorkbenchWindow();
    TestScene.AddChild(bench);
    try {
      bench.Open(TribeType.Bardur);
      test(bench);
    }
    finally { bench.Free(); }
  });

  private static List<Button> Drawer(WorkbenchWindow bench, string name) {
    var tab = All<Button>(bench).Single(button => button.Text == name && button.ToggleMode);
    tab.ButtonPressed = true;
    return [.. All<Button>(Field<Control>(bench, "_drawer"))];
  }

  private static void Press(Button button) => button.EmitSignal(BaseButton.SignalName.Pressed);
  private static Button Named(IEnumerable<Button> things, string name) => things.First(thing => thing.Text == name || (thing.HasMeta("name") && thing.GetMeta("name").AsString() == name));

  // Pieces ----------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestEverythingIsInItsDrawer() => WithBench(bench => {
    bench.Shown.ShouldBeTrue();
    Drawer(bench, "Paint").Count.ShouldBe(Paints.COUNT);
    Drawer(bench, "Crest").Count.ShouldBe(Enum.GetValues<CrestShape>().Length + Enum.GetValues<CrestPattern>().Length + Paints.COUNT);
    Drawer(bench, "Symbol").Count.ShouldBe(Enum.GetValues<CrestSymbol>().Length - 1 + Paints.COUNT);
    Drawer(bench, "Stand").Count.ShouldBe(Enum.GetValues<StandWood>().Length);
    Drawer(bench, "Party").Count.ShouldBe(Enum.GetValues<Cheer>().Length);
    Drawer(bench, "Table").Count.ShouldBe(TableLook.CLOTHS.Count + Enum.GetValues<Weave>().Length + Enum.GetValues<Drink>().Length + Enum.GetValues<Plant>().Length + Enum.GetValues<Cat>().Length);
    Drawer(bench, "Boxes").Count.ShouldBe(Enum.GetValues<TribeType>().Length);
    bench.Close();
    bench.Shown.ShouldBeFalse();
  });

  [Test]
  public void TestWhateverIsTakenIsOnThePiecesRightAway() => WithBench(bench => {
    var heard = 0;
    void Hear() => heard++;
    MySet.Changed += Hear;
    try {
      Press(Named(Drawer(bench, "Paint"), Paints.All[7].Name));
      (MySet.Kit.Paint, MySet.Color, heard).ShouldBe(((byte)7, TechCatalog.PaintColor(7), 1));
      Press(Named(Drawer(bench, "Paint"), Paints.All[7].Name));
      heard.ShouldBe(1, "It's the same paint");

      var crest = Drawer(bench, "Crest");
      Press(Named(crest, "Hexagon"));
      // A second paint on a plain board wouldn't be seen: it gets a pattern, too.
      Press(Named(crest, Paints.All[2].Name));
      (MySet.Kit.Shape, MySet.Kit.Pattern, MySet.Kit.SecondPaint).ShouldBe((CrestShape.Hexagon, CrestPattern.Half, (byte)2));
      var symbols = Drawer(bench, "Symbol");
      Press(Named(symbols, "Fox"));
      MySet.Kit.Symbol.ShouldBe(CrestSymbol.Fox);
      Press(Named(symbols, "Fox"));
      MySet.Kit.Symbol.ShouldBe(CrestSymbol.None, "Whoever takes it twice puts it back");
      Press(Named(Drawer(bench, "Stand"), "Marble"));
      Press(Named(Drawer(bench, "Party"), "Somersault"));
      (MySet.Kit.Stand, MySet.Kit.Cheer, MySet.Kit.Paint, MySet.Kit.IsValid).ShouldBe((StandWood.Marble, Cheer.Somersault, (byte)7, true));
    }
    finally { MySet.Changed -= Hear; }
    // And it's still there tomorrow.
    var kit = MySet.Kit;
    MySet.Leave();
    MySet.Kit.ShouldBe(kit);
  });

  [Test]
  public void TestTheDiePutsTogetherWhatCanBeLookedAt() => WithBench(bench => {
    var throwDie = typeof(WorkbenchWindow).GetMethod("TakeAnything", ANY)!;
    var before = MySet.Kit;
    for (var i = 0; i < 60; i++) {
      throwDie.Invoke(bench, null);
      var kit = MySet.Kit;
      kit.IsValid.ShouldBeTrue($"{kit}");
      kit.Paint.ShouldNotBe(before.Paint, "Something has to happen");
      Paints.AreAlike(kit.Paint, kit.SecondPaint).ShouldBeFalse($"{kit}");
      Paints.AreAlike(kit.Paint, kit.Ink).ShouldBeFalse($"{kit}");
      Paints.AreAlike(kit.SecondPaint, kit.Ink).ShouldBeFalse($"{kit}");
      before = kit;
    }
    Drawer(bench, "Table");
    Settings.Instance!.Look = Settings.Instance.Look with { Cat = Cat.None };
    for (var i = 0; i < 40; i++) {
      var look = Settings.Instance.Look;
      throwDie.Invoke(bench, null);
      var next = Settings.Instance.Look;
      (next.Cloth == look.Cloth, next.Weave == look.Weave, next.Cat).ShouldBe((false, false, Cat.None), "Whoever doesn't want a cat doesn't get one from a die");
    }
    MySet.Kit.ShouldBe(before, "The pieces have nothing to do with the table");

    // It can still be rolling when somebody closes the window: then they have thought better of it.
    Drawer(bench, "Paint");
    bench.Close();
    throwDie.Invoke(bench, null);
    MySet.Kit.ShouldBe(before);
  });

  /// <summary>The shelves don't go blank while the pictures of another paint are being taken.</summary>
  [Test]
  public void TestTheOldPictureStaysUntilTheNewOneIsReady() {
    var before = PortraitStudio.Closed;
    PortraitStudio.Closed = false;
    var frame = new TextureRect();
    TestScene.AddChild(frame);
    try {
      static Texture2D Crest(CrestSymbol symbol) => Crests.Picture(new Kit { Symbol = symbol, SecondPaint = 7 }, Colors.Teal);
      // Nobody waits for the studio here: it says when a picture is ready.
      static void Develop(Texture2D print) => typeof(PortraitStudio).GetMethod("Deliver", ANY)!.Invoke(null, [print]);
      var (first, second, third) = (Crest(CrestSymbol.Owl), Crest(CrestSymbol.Crab), Crest(CrestSymbol.Snail));
      PortraitStudio.Hang(frame, first);
      frame.Texture.ShouldBe(first, "There is nothing else to look at");
      PortraitStudio.Hang(frame, second);
      PortraitStudio.Hang(frame, third);
      frame.Texture.ShouldBe(first);
      Develop(second);
      frame.Texture.ShouldBe(first, "Somebody has changed their mind in the meantime");
      Develop(third);
      Develop(first);
      frame.Texture.ShouldBe(third);
      PortraitStudio.Hang(frame, first);
      frame.Texture.ShouldBe(first, "That one has been taken long ago");
    }
    finally {
      PortraitStudio.Closed = before;
      frame.Free();
    }
  }

  /// <summary>Whoever tries every paint on every crest must not end up with all of them in memory.</summary>
  [Test]
  public void TestPicturesOfWhatIsOnlyTriedOnAreNotKeptForever() => WithBench(bench => {
    var (fittings, before) = ((List<string>)typeof(PortraitStudio).GetField("_fittings", ANY)!.GetValue(null)!, PortraitStudio.Closed);
    // Hundreds of pictures that nobody looks at would keep the studio busy for the next tests.
    PortraitStudio.Closed = true;
    try {
      foreach (var paint in Paints.All.Skip(1)) Press(Named(Drawer(bench, "Crest"), paint.Name));
    }
    finally { PortraitStudio.Closed = before; }
    fittings.Count.ShouldBeInRange(Enum.GetValues<CrestShape>().Length + Enum.GetValues<CrestPattern>().Length, 64);
    fittings.ShouldBeUnique();
  });

  [Test]
  public void TestTheTurntableComesToRest() => WithBench(bench => {
    var stage = Field<SetStage>(bench, "_set");
    float Rest() {
      var time = 0f;
      for (; stage.IsProcessing() && time < 12f; time += 0.05f) stage.Advance(0.05f);
      return time;
    }
    Rest().ShouldBeInRange(0.5f, 6f, "It comes around to say hello");
    Press(Named(Drawer(bench, "Paint"), Paints.All[3].Name));
    Rest().ShouldBeInRange(0.5f, 3f);
    foreach (var cheer in Enum.GetValues<Cheer>()) {
      Press(Named(Drawer(bench, "Party"), Cheers.NameOf(cheer)));
      Rest().ShouldBeInRange(0f, 5f, $"{cheer} never ends");
    }
  });

  /// <summary>
  /// However fast somebody goes through the drawers: paint is only where a drop has fallen, nobody is suddenly somewhere else, the pole of the
  /// crest stands still, and in the end all of them look the way they should.
  /// </summary>
  [Test]
  public void TestNothingOnTheTurntableHappensAllAtOnce() => WithBench(bench => {
    const float frame = 1f / 60f;
    var stage = Field<SetStage>(bench, "_set");
    void Rest() {
      for (var i = 0; stage.IsProcessing() && i < 600; i++) stage.Advance(frame);
      stage.IsProcessing().ShouldBeFalse();
    }
    Rest();
    var bare = stage.Pieces.Last().Look;
    stage.Show(bare.Kit with { Shape = CrestShape.Round }, Colors.Green);
    for (var i = 0; i < 9; i++) stage.Advance(frame);
    stage.Pieces.ShouldAllBe(piece => piece.Look.Color == bare.Color, "The paint is still in the air");

    var random = new Random(5);
    T Any<T>() where T : struct, Enum => Enum.GetValues<T>()[random.Next(Enum.GetValues<T>().Length)];
    Color[] paints = [Colors.Green, Colors.Blue, Colors.Red];
    var (kit, paint) = (bare.Kit, bare.Color);
    var before = stage.Pieces.Select(piece => piece.Node.Transform).ToList();
    for (var i = 0; i < 240; i++) {
      if (i % 9 == 0) {
        kit = new Kit { Shape = Any<CrestShape>(), Pattern = Any<CrestPattern>(), Symbol = Any<CrestSymbol>(), Stand = Any<StandWood>(), Cheer = Any<Cheer>() };
        if (i % 27 == 0) paint = paints[i / 27 % paints.Length];
        stage.Show(kit, paint);
      }
      stage.Advance(frame);
      var now = stage.Pieces.Select(piece => piece.Node.Transform).ToList();
      for (var k = 0; k < now.Count; k++) (now[k].Origin - before[k].Origin).Length().ShouldBeLessThan(0.15f, $"Piece {k} at {i}");
      var (pole, was) = (now[^1], before[^1]);
      (pole.Basis.Y.Normalized() - Vector3.Up).Length().ShouldBeLessThan(0.001f, "The star stays where it is");
      // The two sides of a pole can't be told apart.
      Mathf.Abs(pole.Basis.X.Normalized().Dot(was.Basis.X.Normalized())).ShouldBeGreaterThan(0.85f, $"It turns, but it doesn't jump, at {i}");
      before = now;
    }
    Rest();
    stage.Pieces.ShouldAllBe(piece => piece.Look.Color == paint);
    stage.Pieces.Take(2).ShouldAllBe(piece => piece.Look.Kit.Stand == kit.Stand);
    (stage.Pieces.Last().Look.Kit with { Cheer = default }).ShouldBe(kit with { Cheer = default });
  });

  /// <summary>Which set counts when somebody comes in: whichever has been painted last, here or somewhere else.</summary>
  [Test]
  public void TestTheLastPaintCounts() => Borrowed(() => {
    var (clara, dario) = (new Profile(ServerAddress.Here, "Clara"), new Profile(ServerAddress.Here, "Dario"));
    MySet.Meet(clara, default, 0).ShouldBeNull("Nobody has ever painted anything");
    MySet.IsPainted.ShouldBeFalse();
    MySet.Paint(new Kit { Paint = 4 });
    var mine = MySet.Meet(clara, new Kit { Paint = 9 }, 1000).ShouldNotBeNull("This one is newer than what the server has");
    (mine.Kit.Paint, MySet.Kit.Paint).ShouldBe(((byte)4, (byte)4));
    MySet.Meet(clara, new Kit { Paint = 9 }, mine.ChangedAt + 1).ShouldBeNull("She has painted them again on another computer");
    MySet.Kit.Paint.ShouldBe((byte)9);

    // Who only sits down at her computer begins with bare wood.
    MySet.SitDown(new Profile(ServerAddress.Here, "Emma"), default, 0).ShouldBeNull();
    MySet.Kit.ShouldBe(default);
    MySet.SitDown(clara, new Kit { Paint = 9 }, mine.ChangedAt + 1).ShouldBeNull();
    MySet.Kit.Paint.ShouldBe((byte)9);

    // Another account at the same computer begins with the newest one, but doesn't take a set away from anybody.
    MySet.Meet(dario, default, 0).ShouldNotBeNull().Kit.Paint.ShouldBe((byte)9);
    MySet.Paint(new Kit { Paint = 12 });
    MySet.Meet(clara, default, 0);
    MySet.Kit.Paint.ShouldBe((byte)9);
    MySet.Meet(dario, default, 0);
    MySet.Kit.Paint.ShouldBe((byte)12);

    // Whatever somebody has written into the file by hand can't break anything.
    var file = new ConfigFile();
    file.SetValue("clara@this computer", "kit", "{\"Paint\": 250}");
    file.SetValue("clara@this computer", "changed_at", 5000L);
    file.Save(MySet.FilePath);
    MySet.Leave();
    MySet.Meet(clara, default, 0).ShouldBeNull();
    MySet.Kit.ShouldBe(default);
  });

  [Test]
  public void TestEveryCrestCanBeCarved() {
    var models = new ModelLibrary();
    foreach (var shape in Enum.GetValues<CrestShape>()) {
      foreach (var pattern in Enum.GetValues<CrestPattern>()) {
        foreach (var (part, _) in Crests.PartsOf(new Kit { Shape = shape, Pattern = pattern, Symbol = CrestSymbol.Star }, Colors.Red)) models[part].Parts.ShouldNotBeEmpty(part);
      }
    }
    foreach (var symbol in Enum.GetValues<CrestSymbol>().Skip(1)) models[Crests.PartsOf(new Kit { Symbol = symbol }, Colors.Red).Last().Model].Parts.ShouldNotBeEmpty($"{symbol}");
    Crests.PartsOf(default, Colors.Red).Count().ShouldBe(2, "Nobody has an empty board over their capital");
    models.Clear();
  }

  // Keys ------------------------------------------------------------------------------------------------------------------------------

  private static InputEventKey Key(Key key, bool ctrl = false) => new() { Keycode = key, Pressed = true, CtrlPressed = ctrl };

  [Test]
  public void TestKeysChangePlaces() => Borrowed(() => {
    Shortcuts.Reset();
    Shortcuts.AreUsual.ShouldBeTrue();
    (Shortcuts.Meant(Key(Godot.Key.T)), Shortcuts.Meant(Key(Godot.Key.KpEnter)), Shortcuts.Meant(Key(Godot.Key.B))).ShouldBe((Shortcut.Technologies, Shortcut.EndTurn, null));
    Shortcuts.Meant(Key(Godot.Key.T, ctrl: true)).ShouldBeNull("That is for the computer");
    Shortcuts.Assign(Shortcut.Technologies, Godot.Key.B).ShouldBeNull("Nobody had that one");
    (Shortcuts.Meant(Key(Godot.Key.B)), Shortcuts.Meant(Key(Godot.Key.T)), Shortcuts.NameOf(Shortcut.Technologies)).ShouldBe((Shortcut.Technologies, null, "B"));
    Shortcuts.Assign(Shortcut.Technologies, Godot.Key.G).ShouldBe(Shortcut.Map);
    (Shortcuts.Of(Shortcut.Technologies), Shortcuts.Of(Shortcut.Map)).ShouldBe((Godot.Key.G, Godot.Key.B), "They have changed places");
    foreach (var key in (Key[])[Godot.Key.W, Godot.Key.Escape, Godot.Key.Left, Godot.Key.Shift]) {
      Shortcuts.CanBe(key).ShouldBeFalse($"{key}");
      Shortcuts.Assign(Shortcut.Picture, key);
      Shortcuts.Of(Shortcut.Picture).ShouldBe(Godot.Key.P);
    }
    Enum.GetValues<Shortcut>().Select(Shortcuts.Of).ShouldBeUnique();
    // The book says the ones that are true now.
    Almanac.Shared["rules/learning"]!.Sections.SelectMany(section => section.Passages).OfType<Keys>().Single().Of[0].Key.ToString().ShouldBe("G");
    // So does whatever has a key: it looks again when somebody points at it.
    var button = new Button().TellsKey(Shortcut.Technologies, "Read");
    button.TooltipText.ShouldBe("Read (G)");
    Shortcuts.Reset();
    Shortcuts.AreUsual.ShouldBeTrue();
    button.EmitSignal(Control.SignalName.MouseEntered);
    button.TooltipText.ShouldBe("Read (T)");
    button.Free();
  });

  [Test]
  public void TestAKeyIsChangedByPressingAnotherOne() => Borrowed(() => {
    Shortcuts.Reset();
    var window = new SettingsWindow();
    TestScene.AddChild(window);
    try {
      window.Open();
      var cap = All<KeyButton>(window).Single(key => key.Text == "T");
      All<Label>(window).ShouldContain(label => label.Text == "Click a key to change it");
      cap.ButtonPressed = true;
      cap.Text.ShouldBe("Press a key");
      cap._Input(Key(Godot.Key.A));
      (cap.Text, Shortcuts.AreUsual).ShouldBe(("T", true), "That one looks around");
      cap.ButtonPressed = true;
      cap._Input(Key(Godot.Key.Escape));
      (cap.Text, cap.ButtonPressed, window.Shown).ShouldBe(("T", false, true), "Whoever changes their mind keeps the key, and the window");
      cap.ButtonPressed = true;
      cap._Input(Key(Godot.Key.G));
      (cap.Text, All<KeyButton>(window).Count(key => key.Text == "T"), Shortcuts.Of(Shortcut.Map)).ShouldBe(("G", 1, Godot.Key.T));
      All<Label>(window).ShouldContain(label => label.Text == "They have changed places: Map is T now");
      Press(All<Button>(window).Single(button => button.Text == "As they were"));
      cap.Text.ShouldBe("T");
    }
    finally { window.Free(); }
  });

  // Records ------------------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestTheShelfHasEveryRecord() => Borrowed(() => {
    var band = MusicPlayer.Instance!;
    var mood = band.Mood;
    var window = new SettingsWindow();
    TestScene.AddChild(window);
    try {
      band.Play(Mood.Silence);
      Settings.Instance!.PutAway = [];
      window.OpenRecords();
      window.Shown.ShouldBeTrue();
      var shelf = All<RecordShelf>(window).Single();
      var cards = Field<System.Collections.IDictionary>(shelf, "_cards");
      cards.Count.ShouldBe(Records.ALL.Count);
      Button Card(string tune) => (Button)cards[Records.Find(tune)!]!.GetType().GetField("Item1")!.GetValue(cards[Records.Find(tune)!])!;
      Press(Card("firewood"));
      All<Label>(shelf).ShouldContain(label => label.Text == "Firewood");
      var tick = All<CheckBox>(shelf).Single();
      tick.ButtonPressed.ShouldBeTrue();
      tick.ButtonPressed = false;
      Settings.Instance.PutAway.ShouldBe(["firewood"]);
      MusicPlayer.TunesFor(Mood.Match).ShouldNotContain("firewood");
      tick.ButtonPressed = true;
      Settings.Instance.PutAway.ShouldBeEmpty();
      shelf.Close();
      window.Shown.ShouldBeFalse();
    }
    finally {
      window.Free();
      band.Play(Mood.Silence);
      band.Play(mood);
    }
  });
}
