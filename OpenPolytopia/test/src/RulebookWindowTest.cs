namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>Opening the rulebook from every screen, finding the way around in it, and going back to what one was doing.</summary>
public class RulebookWindowTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
  private const uint ACCOUNT = 101;
  private const float STEP = 0.05f;

  private static Rulebook Shelf => Rulebook.Instance.ShouldNotBeNull("The rulebook must always be in the tree");

  private (bool Closed, int Exposure) _before;

  /// <summary>Nobody looks at the pictures here, and the paper doesn't have to wait for them.</summary>
  [SetupAll]
  public void CloseTheStudio() {
    _before = (PortraitStudio.Closed, Leaf.Exposure);
    (PortraitStudio.Closed, Leaf.Exposure) = (true, 0);
    // Somebody may have read something already.
    typeof(Rulebook).GetField("_place", ANY)!.SetValue(Shelf, 0);
  }

  [CleanupAll]
  public void OpenItAgain() => (PortraitStudio.Closed, Leaf.Exposure) = _before;

  [Cleanup]
  public void PutItBack() => Shelf.Close();

  // Every screen ----------------------------------------------------------------------------------------------------------

  [Test, Timeout(40_000)]
  public async Task TestFirstScreenGoesOnWhereItWas() => await WithScene("res://src/Screens/StartScreen.tscn", async screen => {
    All<Button>(screen).ShouldContain(button => button.Text == "Rulebook");
    // On a computer where somebody plays there are the profiles first.
    if (!screen.GetNode<Control>("%FormView").Visible) screen.GetNode<Button>("%NewProfileButton").EmitSignal(BaseButton.SignalName.Pressed);
    var name = screen.GetNode<LineEdit>("%UsernameEdit");
    name.Text = "ali";
    name.GrabFocus();
    Press(Key.F1);
    Rulebook.IsOpen.ShouldBeTrue("F1 works even while one is writing");
    Shelf.Window!.Place.ShouldBe(0);
    name.HasFocus().ShouldBeFalse("Whatever is written now is for the book");
    Press(Key.Escape);
    Rulebook.IsOpen.ShouldBeFalse();
    (name.HasFocus(), name.Text).ShouldBe((true, "ali"));
    await Frames(1);

    All<Button>(screen).First(button => button.Text == "Rulebook").EmitSignal(BaseButton.SignalName.Pressed);
    Rulebook.IsOpen.ShouldBeTrue();
    Press(Key.F1);
    Rulebook.IsOpen.ShouldBeFalse("The key that opens it closes it, too");

    // So does a question mark, which anybody can write without opening anything.
    screen.GetViewport().GuiReleaseFocus();
    Press(Key.Question, '?');
    Rulebook.IsOpen.ShouldBeTrue();
    Press(Key.Question, '?');
    Rulebook.IsOpen.ShouldBeFalse();
    name.GrabFocus();
    name.CaretColumn = name.Text.Length;
    Press(Key.Question, '?');
    (Rulebook.IsOpen, name.Text).ShouldBe((false, "ali?"));
  });

  [Test, Timeout(40_000)]
  public async Task TestLobbyKeepsItsWindows() => await WithScene("res://src/Screens/LobbyScreen.tscn", async screen => {
    // Whoever has played before may find a newspaper on the table, and it wants to be read first.
    All<Gazette>(screen).ForEach(paper => paper.Close());
    var settings = All<SettingsWindow>(screen).Single();
    settings.Open();
    Press(Key.F1);
    Rulebook.IsOpen.ShouldBeTrue();
    Press(Key.Escape);
    Rulebook.IsOpen.ShouldBeFalse();
    settings.Shown.ShouldBeTrue("Escape closes one thing at a time");
    Press(Key.Escape);
    settings.Shown.ShouldBeFalse();

    // The tribe below the pointer is the one to read about.
    var picker = All<TribePicker>(screen).Single();
    picker.Open(Enum.GetValues<TribeType>(), TribeType.Bardur, Colors.Blue, _ => null);
    var card = All<Button>(picker).Single(button => All<Label>(button).Any(label => label.Text == "Kickoo"));
    card.EmitSignal(Control.SignalName.MouseEntered);
    Press(Key.F1);
    Shelf.Window!.Place.ShouldBe(Spreads.Shared.PlaceOf("tribe/Kickoo"));
    Press(Key.Escape);
    picker.Shown.ShouldBeTrue();
    card.EmitSignal(Control.SignalName.MouseExited);
    Press(Key.F1);
    Shelf.Window!.Place.ShouldBe(Spreads.Shared.PlaceOf("tribe/Kickoo"), "It opens where it was left");
    await Frames(1);
  });

  [Test, Timeout(40_000)]
  public async Task TestMatchGoesOnBehindIt() => await WithMatch(async (game, hud) => {
    void Select(Vector2I tile) => typeof(MatchScreen).GetMethod("SelectTile", ANY)!.Invoke(game, [tile, false]);
    Vector2I? Selected() => (Vector2I?)typeof(MatchScreen).GetField("_selectedTile", ANY)!.GetValue(game);
    var tree = All<TechTreeOverlay>(hud).Single();

    Select(FirstStepsTest.Capital);
    Press(Key.F1);
    Shelf.Window!.Place.ShouldBe(Spreads.Shared.PlaceOf("unit/Warrior"));
    // The keys of the match do nothing while one is reading.
    foreach (var key in (Key[])[Key.G, Key.Tab, Key.Down]) Press(key);
    tree.Visible.ShouldBeFalse();
    Press(Key.Escape);
    Rulebook.IsOpen.ShouldBeFalse();
    Selected().ShouldBe(FirstStepsTest.Capital, "The first Escape is only for the book");
    Press(Key.Escape);
    Selected().ShouldBeNull();

    Press(Key.T);
    tree.Visible.ShouldBeTrue();
    Press(Key.F1);
    Shelf.Window!.Place.ShouldBe(Spreads.Shared.PlaceOf(Lessons.LEARNING));
    Press(Key.Escape);
    tree.Visible.ShouldBeTrue();
    var card = All<Button>(tree).First(button => All<Label>(button).Any(label => label.Text == "Archery"));
    card.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });
    Shelf.Window!.Place.ShouldBe(Spreads.Shared.PlaceOf("tech/archery"));
    Press(Key.Escape);
    Press(Key.Escape);
    tree.Visible.ShouldBeFalse();

    All<Button>(hud).Single(button => button.Text == "Rulebook").EmitSignal(BaseButton.SignalName.Pressed);
    Rulebook.IsOpen.ShouldBeTrue();
    await Frames(1);
  });

  [Test]
  public void TestEveryTileHasItsPage() {
    var state = FirstStepsTest.Seen(FirstStepsTest.NewMatch());
    var capital = FirstStepsTest.Capital;
    GameHud.SubjectAt(state, capital, ground: false).ShouldBe("unit/Warrior");
    GameHud.SubjectAt(state, capital, ground: true).ShouldBe("land/City");
    GameHud.SubjectAt(state, FirstStepsTest.Village, ground: false).ShouldBe("land/Village");
    GameHud.SubjectAt(state, FirstStepsTest.Fruit, ground: false).ShouldBe("land/Fruit");
    GameHud.SubjectAt(state, capital + Vector2I.One, ground: false).ShouldBe("land/Field");
    GameHud.SubjectAt(state, new Vector2I(9, 9), ground: false).ShouldBe("land/Fog");
    foreach (var kind in Enum.GetValues<TileKind>()) Enum.TryParse<Land>(kind.ToString(), out _).ShouldBeTrue($"{kind} has no page");
  }

  // Looking for something ----------------------------------------------------------------------------------------------------

  [Test, Timeout(40_000)]
  public async Task TestWritingLooksForSomething() {
    Shelf.Open("unit/Rider");
    await Frames(1);
    var window = Shelf.Window!;
    var field = All<LineEdit>(window).Single();
    foreach (var letter in "arch") Press((Key)char.ToUpperInvariant(letter), letter);
    field.Text.ShouldBe("arch");
    await Frames(1);
    List<string> Found() => [.. All<Button>(window).Where(button => button.ThemeTypeVariation == "RowButton").Select(button => All<Label>(button).First().Text)];
    Found()[0].ShouldBe("Archer");
    Found()[1].ShouldBe("Archery");
    Press(Key.Down);
    Press(Key.Enter);
    window.Place.ShouldBe(Spreads.Shared.PlaceOf("tech/archery"));
    field.Text.ShouldBeEmpty();
    field.HasFocus().ShouldBeFalse();

    Press(Key.Backspace);
    window.Place.ShouldBe(Spreads.Shared.PlaceOf("unit/Rider"), "Backspace goes back to where one was");
    Press(Key.X, 'x');
    await Frames(1);
    Press(Key.Escape);
    Rulebook.IsOpen.ShouldBeTrue("Escape forgets the search first");
    field.Text.ShouldBeEmpty();
    Press(Key.Escape);
    Rulebook.IsOpen.ShouldBeFalse();
  }

  [Test, Timeout(40_000)]
  public async Task TestResultsHaveRoomForTheirNames() {
    Shelf.Open();
    await Frames(1);
    var window = Shelf.Window!;
    var result = typeof(RulebookWindow).GetMethod("Result", ANY)!;
    var column = Ui.Column(0, [.. Almanac.Shared.Entries.Select(entry => (Control)result.Invoke(window, [entry])!)]);
    var empty = Ui.Panel("", new Control());
    foreach (var part in (Control[])[column, empty]) window.AddChild(part);
    var most = (float)typeof(RulebookWindow).GetField("RESULTS_WIDTH", ANY)!.GetRawConstantValue()! - empty.GetCombinedMinimumSize().X;
    foreach (var row in column.GetChildren().Cast<Button>()) ((Control)row.GetChild(0)).GetCombinedMinimumSize().X.ShouldBeLessThanOrEqualTo(most, All<Label>(row).First().Text);
  }

  // Paper ------------------------------------------------------------------------------------------------------------------------

  [Test, Timeout(40_000)]
  public async Task TestPagesTurnOneAfterTheOther() {
    Shelf.Open("unit/Warrior");
    await Frames(1);
    var (window, book) = (Shelf.Window!, Shelf.Window!.Book);
    var start = window.Place;
    void Settle() {
      for (var i = 0; i < 200 && book.SheetsInTheAir > 0; i++) book.Advance(STEP);
      book.SheetsInTheAir.ShouldBe(0, "Every sheet has to land");
      Shown(book).ShouldBe((window.Place, window.Place));
    }

    Press(Key.Right);
    window.Place.ShouldBe(start + 1);
    book.IsTurning.ShouldBeTrue();
    book.Advance(STEP);
    Shown(book).ShouldBe((start, start + 1), "On the left there is still the old page, on the right already the new one");
    // Whoever changes their mind sees the same sheet come back.
    Press(Key.Left);
    book.SheetsInTheAir.ShouldBe(1);
    Settle();
    window.Place.ShouldBe(start);

    // Somebody in a hurry doesn't have to wait for the paper.
    for (var i = 0; i < 6; i++) {
      Press(Key.Pagedown);
      book.Advance(STEP);
      book.SheetsInTheAir.ShouldBeInRange(1, 3);
    }
    window.Place.ShouldBe(start + 6);
    Settle();

    // Far away a few sheets go for all of them, and the tabs go with them.
    window.Follow("tribe/Bardur");
    book.SheetsInTheAir.ShouldBeInRange(2, 3);
    Settle();
    Tabs(book, "_leftSide").ShouldBe(Enum.GetValues<Chapter>().Select(chapter => chapter.TabOf()));
    Tabs(book, "_rightSide").ShouldBeEmpty();
    Press(Key.Home);
    Settle();
    window.Place.ShouldBe(0);
    Tabs(book, "_leftSide").ShouldBeEmpty();
    Press(Key.Left);
    window.Place.ShouldBe(0, "There is nothing before the first page");

    // A corner that comes up and falls back leaves everything as it was.
    book.Peek(forward: true, up: true);
    for (var i = 0; i < 10; i++) book.Advance(STEP);
    book.SheetsInTheAir.ShouldBe(1);
    book.Peek(forward: true, up: false);
    Settle();
    window.Place.ShouldBe(0);
  }

  /// <summary>Until a sheet has its pictures it isn't there yet, and everything else has to look as if nobody had touched it.</summary>
  [Test, Timeout(40_000)]
  public async Task TestALiftedCornerNeverShowsTheWrongPage() {
    const int LATE = 2;
    Shelf.Open("unit/Warrior");
    await Frames(1);
    var (book, room) = (Shelf.Window!.Book, All<SubViewport>(Shelf.Window!.Book).First());
    var (place, open) = (book.Place, Leaf.Exposure);
    Leaf.Exposure = LATE;
    try {
      foreach (var forward in (bool[])[true, false]) {
        book.Peek(forward, up: true);
        Shown(book).ShouldBe((place, place), "The sheet still lies where it was, and so does its page");
        for (var i = 0; i < 12; i++) book._Process(STEP);
        Shown(book).ShouldBe(forward ? (place, place + 1) : (place - 1, place), "Now one can have a look at what is below it");
        room.RenderTargetUpdateMode.ShouldBe(SubViewport.UpdateMode.Once, "It is held still, and nobody has to film it");

        // It falls back in front of everybody, and not all at once in the end. Whoever comes back finds it where it is.
        book.Peek(forward, up: false);
        room.RenderTargetUpdateMode.ShouldBe(SubViewport.UpdateMode.Always);
        book._Process(STEP);
        book.Peek(forward, up: true);
        for (var i = 0; i < 12; i++) book._Process(STEP);
        book.SheetsInTheAir.ShouldBe(1);
        book.Peek(forward, up: false);
        for (var i = 0; i < 12; i++) book._Process(STEP);
        (book.SheetsInTheAir, Shown(book), book.Place).ShouldBe((0, (place, place), place));
      }
    }
    finally { Leaf.Exposure = open; }
  }

  [Test, Timeout(40_000)]
  public async Task TestTheLastPageIsTheLast() {
    Shelf.Open("tribe/Cymanti");
    await Frames(1);
    Shelf.Window!.Place.ShouldBe(Spreads.Shared.Count - 1);
    Press(Key.Right);
    Shelf.Window!.Place.ShouldBe(Spreads.Shared.Count - 1);
    Shelf.Window!.Book.SheetsInTheAir.ShouldBe(0);
  }

  /// <summary>However small the window is, there are always this many points in it, see <c>project.godot</c>.</summary>
  [Test]
  public void TestTheBookFitsTheSmallestWindow() {
    var smallest = new Vector2(ProjectSettings.GetSetting("display/window/size/viewport_width").AsSingle(), ProjectSettings.GetSetting("display/window/size/viewport_height").AsSingle());
    var top = (float)typeof(RulebookWindow).GetField("TOP", ANY)!.GetRawConstantValue()!;
    (OpenBook.Extent.X <= smallest.X && top + OpenBook.Extent.Y <= smallest.Y).ShouldBeTrue($"{OpenBook.Extent} below {top} don't fit in {smallest}");
  }

  [Test, Timeout(40_000)]
  public async Task TestOnlyClicksNextToTheBookCloseIt() {
    Shelf.Open("unit/Warrior");
    await Frames(1);
    var (window, book) = (Shelf.Window!, Shelf.Window!.Book);
    // It has just been put down, and is still settling.
    (book.Position, book.RotationDegrees) = (new Vector2(40f, 80f), 0f);
    var cover = OpenBook.CoverPlace;
    foreach (var spot in (Vector2[])[cover.Position + new Vector2(6f, 420f), cover.GetCenter(), cover.GetCenter() + new Vector2(200f, 240f)]) {
      Click(book.Position + spot);
      Rulebook.IsOpen.ShouldBeTrue($"The book is there, at {spot}");
    }
    Click(book.Position + cover.GetCenter(), MouseButton.WheelDown);
    window.Place.ShouldBe(Spreads.Shared.PlaceOf("unit/Warrior") + 1, "The wheel turns the pages");
    Click(new Vector2(3f, 300f));
    Rulebook.IsOpen.ShouldBeFalse();
  }

  [Test, Timeout(40_000)]
  public async Task TestASwipeTurnsOnePage() {
    Shelf.Open("unit/Warrior");
    await Frames(1);
    var window = Shelf.Window!;
    var start = window.Place;
    void Swipe(params float[] steps) {
      foreach (var step in steps) window._GuiInput(new InputEventPanGesture { Delta = new Vector2(step, step * 0.3f) });
    }
    Swipe(0.2f, 0.3f);
    window.Place.ShouldBe(start, "The fingers have hardly moved");
    // Fingers that go on, and then the momentum that they leave behind.
    Swipe(0.8f, 1.4f, 1.2f, 0.9f, 0.6f, 0.4f, 0.2f, 0.1f);
    window.Place.ShouldBe(start + 1);
  }

  [Test, Timeout(40_000)]
  public async Task TestNewsArriveWhileOneIsReading() {
    Rulebook.Tell("Nobody is reading: nothing happens");
    Shelf.Open();
    await Frames(1);
    Rulebook.Tell("It's your turn");
    All<Label>(Shelf.Window!).ShouldContain(label => label.Text == "It's your turn" && label.IsVisibleInTree());
    Rulebook.Tell("");
    All<Label>(Shelf.Window!).ShouldNotContain(label => label.Text == "It's your turn");
  }

  // Pieces -------------------------------------------------------------------------------------------------------------------------

  private static (int, int) Shown(OpenBook book) => ((int, int))typeof(OpenBook).GetField("_shown", ANY)!.GetValue(book)!;

  private static List<string> Tabs(OpenBook book, string side) =>
    [.. ((Node)typeof(OpenBook).GetField(side, ANY)!.GetValue(book)!).GetChildren().Where(child => child is Button && !child.IsQueuedForDeletion()).Select(tab => All<Label>(tab).Single().Text)];

  private void Press(Key key, char letter = '\0') {
    foreach (var down in (bool[])[true, false]) TestScene.GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = down ? letter : 0, Pressed = down }, true);
  }

  private void Click(Vector2 at, MouseButton button = MouseButton.Left) {
    foreach (var down in (bool[])[true, false]) TestScene.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Factor = 1f, Position = at, GlobalPosition = at }, true);
  }

  private async Task Frames(int count) {
    for (var i = 0; i < count; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
  }

  private async Task WithScene(string path, Func<Control, Task> test) {
    var screen = GD.Load<PackedScene>(path).Instantiate<Control>();
    screen.GetNode<NetworkNode>("NetworkNode").AutoConnect = false;
    // Nor does anybody look at the table behind the menus.
    screen.GetNodeOrNull("Backdrop")?.Free();
    TestScene.AddChild(screen);
    try {
      await test(screen);
    }
    finally {
      Shelf.Close();
      screen.QueueFree();
      // As long as it's there it listens to the keys.
      await Frames(1);
    }
  }

  /// <summary>Nobody has to look for the paint among the settings, and the menu doesn't cover the button that ends the turn.</summary>
  [Test, Timeout(40_000)]
  public async Task TestTheMenuOfAMatchHasThePaint() => await WithMatch(async (_, hud) => {
    hud.ToggleMenu();
    await Frames(2);
    var row = All<Button>(hud).Single(button => button.IsVisibleInTree() && button.Text == WorkbenchWindow.INVITATION);
    var (menu, end) = ((Control)typeof(GameHud).GetField("_menuPanel", ANY)!.GetValue(hud)!, (Control)typeof(GameHud).GetField("_endTurnButton", ANY)!.GetValue(hud)!);
    menu.GetGlobalRect().Intersects(end.GetGlobalRect()).ShouldBeFalse($"{menu.GetGlobalRect()} is above {end.GetGlobalRect()}");
    hud.IsModalOpen.ShouldBeFalse();
    row.EmitSignal(BaseButton.SignalName.Pressed);
    (hud.IsModalOpen, menu.Visible).ShouldBe((true, false));
    Press(Key.Escape);
    hud.IsModalOpen.ShouldBeFalse();
    await Frames(1);
  });

  private async Task WithMatch(Func<MatchScreen, GameHud, Task> test) {
    var host = new Node3D();
    TestScene.AddChild(host);
    host.AddChild(new NetworkNode { AutoConnect = false });
    var (active, account) = (typeof(NetworkNode).GetField("_activeGameState", ANY)!, typeof(NetworkNode).GetField("_accountId", ANY)!);
    try {
      active.SetValue(null, FirstStepsTest.PacketOf(FirstStepsTest.NewMatch()));
      account.SetValue(null, ACCOUNT);
      var game = new MatchScreen();
      host.AddChild(game);
      await test(game, All<GameHud>(game).Single());
    }
    finally {
      Shelf.Close();
      active.SetValue(null, null);
      account.SetValue(null, 0u);
      host.QueueFree();
      await Frames(1);
    }
  }

  private static List<T> All<T>(Node root) where T : Node {
    var found = new List<T>();
    void Look(Node node) {
      if (node is T match && !node.IsQueuedForDeletion()) found.Add(match);
      foreach (var child in node.GetChildren()) Look(child);
    }
    Look(root);
    return found;
  }
}
