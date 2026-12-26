namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>The small book in the corner of a card, with a mouse that points and clicks like a real one.</summary>
public partial class CardsTest(Node testScene) : TestClass(testScene) {
  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));
  private static Button? BookOf(Control card) => All<Button>(card).FirstOrDefault(button => button.TooltipText.StartsWith("Rulebook", StringComparison.Ordinal));

  /// <summary>What is drawn over what doesn't depend on the tree alone.</summary>
  private static int HeightOf(CanvasItem? item) => item == null ? 0 : item.ZIndex + (item.ZAsRelative ? HeightOf(item.GetParent() as CanvasItem) : 0);

  private async Task FramesAsync(int frames) {
    for (var i = 0; i < frames; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
  }

  private async Task PointAsync(Vector2 at) {
    TestScene.GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = Vector2.One }, true);
    await FramesAsync(2);
  }

  private async Task ClickAsync(Vector2 at, MouseButton button = MouseButton.Left) {
    await PointAsync(at);
    // Nothing gets in between: where somebody is using the computer the window can lose the focus, and the click with it.
    foreach (var pressed in (bool[])[true, false]) TestScene.GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed }, true);
    await FramesAsync(2);
  }

  /// <summary>Until something that has just come up takes clicks.</summary>
  private async Task WakeAsync(Button button) {
    while (button.MouseFilter == Control.MouseFilterEnum.Ignore) await FramesAsync(1);
  }

  private async Task WithLayerAsync(Func<CanvasLayer, Task> test) {
    using var eyes = new EyesClosed();
    var layer = new CanvasLayer();
    TestScene.AddChild(layer);
    try { await test(layer); }
    finally {
      Rulebook.Instance?.Close();
      layer.QueueFree();
      await PointAsync(Vector2.Zero);
    }
  }

  /// <summary>Points at a card, and clicks the small book that comes up.</summary>
  private async Task ReadAboutAsync(Control card) {
    await PointAsync(card.GetGlobalRect().GetCenter());
    var book = BookOf(card).ShouldNotBeNull();
    book.IsVisibleInTree().ShouldBeTrue("The small book is there while the pointer is on the card");
    await ClickAsync(book.GetGlobalRect().GetCenter());
    Rulebook.IsOpen.ShouldBeTrue();
    Rulebook.Instance?.Close();
    await FramesAsync(2);
  }

  [Test, Timeout(40_000)]
  public async Task TestWhoReadsAboutACardDoesNotPlayIt() => await WithLayerAsync(async layer => {
    var played = 0;
    var card = Ui.Button("", "CardButton", () => played++);
    (card.Position, card.Size) = (new Vector2(200f, 200f), new Vector2(160f, 200f));
    card.Explains(() => Almanac.IdOf(TroopType.Warrior));
    layer.AddChild(card);
    await FramesAsync(2);
    await ClickAsync(new Vector2(230f, 350f));
    played.ShouldBe(1, "A click on the card plays it");
    await ReadAboutAsync(card);
    played.ShouldBe(1);
  });

  /// <summary>It lies on the corner like a thing would: whatever happens to it, it's always the same size and in the same place.</summary>
  [Test, Timeout(40_000)]
  public async Task TestTheSmallBookLiesOnTheCorner() => await WithLayerAsync(async layer => {
    var card = Ui.Button("", "CardButton");
    (card.Position, card.Size) = (new Vector2(200f, 200f), new Vector2(106f, 122f));
    card.Explains(() => Almanac.IdOf(TribeType.Bardur));
    layer.AddChild(card);
    await FramesAsync(2);
    var book = BookOf(card).ShouldNotBeNull();
    book.IsVisibleInTree().ShouldBeFalse("Until somebody points at the card there is nothing on it");
    var corner = new Rect2(card.GetGlobalRect().End.X + SmallBook.OUT - SmallBook.SIDE, card.GetGlobalRect().Position.Y - SmallBook.OUT, SmallBook.SIDE, SmallBook.SIDE);
    await PointAsync(card.GetGlobalRect().GetCenter());
    (book.IsVisibleInTree(), book.GetGlobalRect()).ShouldBe((true, corner));
    // Also where it's outside of the card.
    await PointAsync(corner.Position + new Vector2(SmallBook.SIDE - 4f, 4f));
    (book.IsVisibleInTree(), book.GetGlobalRect()).ShouldBe((true, corner));
    // On a slow computer its tooltip is there by now, too.
    book.GetChildren().OfType<TextureRect>().ShouldAllBe(layer => layer.Size == corner.Size);
  });

  [Test, Timeout(60_000)]
  public async Task TestReadingAboutATechnologyOrATribeIsFree() => await WithLayerAsync(async layer => {
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 7, WorldSize = 11, Turn = 3, CurrentPlayer = 1, Tiles = new ulong[121], Troops = new uint[121],
      Players = [new GamePlayerData { PlayerId = 1, AccountId = 1, Name = "Clara", Stars = 50, Alive = true }, new GamePlayerData { PlayerId = 2, AccountId = 2, Name = "Dario", Tribe = 1, Alive = true }],
    }, 1);
    var learned = new List<string>();
    var tree = new TechTreeOverlay();
    tree.OnResearchRequested += learned.Add;
    layer.AddChild(tree);
    tree.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    tree.Open(state);
    await FramesAsync(3);
    // The stars, the title and the way out are in front of the curtain, not behind it.
    var curtain = All<ColorRect>(tree).First();
    foreach (var thing in (Control[])[All<Button>(tree).Single(button => button.Text == "Close"), All<Label>(tree).Single(label => label.Text == "50"), All<Label>(tree).Single(label => label.Text == "Technologies")])
      (HeightOf(thing) >= HeightOf(curtain) && thing.IsGreaterThan(curtain)).ShouldBeTrue($"{thing} is in the dark");
    var card = All<Button>(tree).First(card => !card.Disabled && BookOf(card) != null);
    await WakeAsync(card);
    await ReadAboutAsync(card);
    // One hand opens it while the other one is clicking on the board: coins don't come back.
    tree.Close();
    tree.Open(state);
    foreach (var down in (bool[])[true, false]) TestScene.GetViewport().PushInput(new InputEventMouseButton { Position = card.GetGlobalRect().GetCenter(), GlobalPosition = card.GetGlobalRect().GetCenter(), ButtonIndex = MouseButton.Left, Pressed = down }, true);
    learned.ShouldBeEmpty();
    tree.Close();

    var picked = new List<TribeType>();
    var tribes = new TribePicker();
    tribes.Picked += picked.Add;
    layer.AddChild(tribes);
    tribes.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    tribes.Open([TribeType.Imperius, TribeType.Bardur, TribeType.Oumaji], TribeType.Imperius, Colors.Blue, _ => null);
    await FramesAsync(3);
    await ReadAboutAsync(All<Button>(tribes).Where(card => BookOf(card) != null).ElementAt(1));
    (learned.Count, picked.Count, tribes.Shown).ShouldBe((0, 0, true), "Nobody has decided anything yet");
  });

  /// <summary>What lights up on a note has to be on its paper.</summary>
  [Test, Timeout(40_000)]
  public async Task TestButtonsOfANoteStayOnThePaper() => await WithLayerAsync(async layer => {
    var (dismissed, silenced) = (0, 0);
    var note = new PaperNote("Your Warrior has been sitting there all morning. Click it to pick it up.", () => dismissed++, () => silenced++);
    layer.AddChild(note);
    note.Settle(new Vector2(400f, 300f), null);
    await FramesAsync(3);
    var paper = note.GetGlobalRect();
    var buttons = All<Button>(note).ToList();
    buttons.Count.ShouldBe(2);
    foreach (var button in buttons) {
      paper.Encloses(button.GetGlobalRect()).ShouldBeTrue($"{button.TooltipText}: {button.GetGlobalRect()} isn't on {paper}");
      await ClickAsync(button.GetGlobalRect().GetCenter());
      paper.Encloses(button.GetGlobalRect()).ShouldBeTrue();
    }
    (dismissed, silenced).ShouldBe((1, 1));
  });

  /// <summary>These are the ones below the board: a click on them must never get as far as the board.</summary>
  [Test, Timeout(40_000)]
  public async Task TestCardsOfUnitsNoticeThePointer() => await WithLayerAsync(async layer => {
    var (trained, strays) = (0, 0);
    var row = Ui.Row(9);
    layer.AddChild(row);
    row.Position = new Vector2(300f, 300f);
    var unit = new ActionCard("Warrior", UiTheme.Icon("star"), ActionCard.MAX_WIDTH, UiTheme.PaperShade, () => trained++).Costs(2).ReadsAbout(Almanac.IdOf(TroopType.Warrior));
    row.AddChild(unit);
    var board = new StrayClicks { Heard = () => strays++ };
    layer.AddChild(board);
    await WakeAsync(All<Button>(unit).First());
    await ReadAboutAsync(unit);
    trained.ShouldBe(0);
    await ClickAsync(unit.GetGlobalRect().GetCenter(), MouseButton.Right);
    Rulebook.IsOpen.ShouldBeTrue("The right button opens it too");
    Rulebook.Instance?.Close();
    await FramesAsync(2);
    await ClickAsync(unit.GetGlobalRect().GetCenter());
    (trained, strays).ShouldBe((1, 0));
    await ClickAsync(new Vector2(20f, 600f));
    strays.ShouldBeGreaterThan(0, "Next to the cards there is the board");
  });

  /// <summary>Something comes up below the pointer while somebody is clicking: that was for what was there before, and they get to see it.</summary>
  [Test, Timeout(40_000)]
  public async Task TestWhatHasJustComeUpIsNotForThatClick() => await WithLayerAsync(async layer => {
    var (played, strays, closed, spot) = (0, 0, 0, new Vector2(400f, 300f));
    void Click() {
      foreach (var down in (bool[])[true, false]) TestScene.GetViewport().PushInput(new InputEventMouseButton { Position = spot, GlobalPosition = spot, ButtonIndex = MouseButton.Left, Pressed = down }, true);
    }
    await PointAsync(spot);
    layer.AddChild(new StrayClicks { Heard = () => strays++ });
    var card = new ActionCard("Disband", UiTheme.Icon("star"), ActionCard.MAX_WIDTH, UiTheme.PaperShade, () => played++);
    layer.AddChild(card);
    card.Position = spot - new Vector2(40f, 60f);
    Click();
    (played, strays).ShouldBe((0, 0), "Neither for the card nor for the board below it");
    await WakeAsync(All<Button>(card).First());
    Click();
    (played, strays).ShouldBe((1, 0));

    // It goes away and comes back.
    card.Visible = false;
    card.Visible = true;
    Click();
    played.ShouldBe(1);
    card.QueueFree();

    // A window that opens with two clicks doesn't close with the second one.
    var stage = Ui.Stage(Ui.Text("Really?"), () => closed++);
    layer.AddChild(stage);
    stage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    spot = new Vector2(100f, 100f);
    await FramesAsync(2);
    stage.Visible = true;
    Click();
    closed.ShouldBe(0);
    for (var begin = Time.GetTicksMsec(); Time.GetTicksMsec() - begin < (Ui.UNSEEN * 1000f) + 50f;) await FramesAsync(1);
    Click();
    closed.ShouldBe(1);
  });

  private void Push(InputEvent @event) => TestScene.GetViewport().PushInput(@event, true);

  /// <summary>More cards than there is room for: the wheel and the hand move them, and nobody is played by mistake.</summary>
  [Test, Timeout(40_000)]
  public async Task TestTheHandSlidesUnderTheFinger() => await WithLayerAsync(async layer => {
    var (played, strays) = (new List<int>(), 0);
    layer.AddChild(new StrayClicks { Heard = () => strays++ });
    var hand = new CardHand();
    layer.AddChild(hand);
    hand.Deal([.. Enumerable.Range(0, 12).Select(i => new ActionCard($"Card {i}", UiTheme.Icon("star"), ActionCard.MIN_WIDTH, UiTheme.PaperShade, () => played.Add(i)) { WakesIn = 0f })], 560f, stays: false);
    hand.Position = new Vector2(200f, 400f);
    hand.Slides.ShouldBeTrue();
    var cards = hand.Cards.ToList();
    float At() => cards[0].GlobalPosition.X;
    async Task RestAsync() {
      do await FramesAsync(1); while (hand.IsProcessing());
    }
    async Task RollAsync(Vector2 at, MouseButton wheel) {
      await PointAsync(at);
      foreach (var down in (bool[])[true, false]) Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = wheel, Pressed = down, Factor = 1f });
      await RestAsync();
    }
    void Hold(Vector2 at, bool down) => Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down });
    async Task DragAsync(Vector2 from, float way) {
      await PointAsync(from);
      Hold(from, true);
      for (var i = 1; i <= 10; i++) Push(new InputEventMouseMotion { Position = from + new Vector2(way * i / 10f, 0f), GlobalPosition = from + new Vector2(way * i / 10f, 0f), ButtonMask = MouseButtonMask.Left });
      Hold(from + new Vector2(way, 0f), false);
      await RestAsync();
    }
    await FramesAsync(2);
    var (start, middle) = (At(), new Vector2(460f, 470f));
    await RollAsync(middle, MouseButton.WheelDown);
    At().ShouldBe(start - 110f, 1f);
    await RollAsync(middle, MouseButton.WheelUp);
    At().ShouldBe(start, 1f);

    // The board gets whatever is above the cards. The other half of a turn of the wheel means nothing to anybody.
    strays = 0;
    await RollAsync(new Vector2(460f, 385f), MouseButton.WheelDown);
    (At(), strays > 0).ShouldBe((start, true));

    // A card that is only moved isn't played, and the pointer still works for the others. The board doesn't hear of any of it.
    strays = 0;
    await DragAsync(middle, -150f);
    At().ShouldBe(start - 150f, 2f);
    played.ShouldBeEmpty("Whoever drags the cards plays none of them");
    var gap = new Vector2((cards[4].GetGlobalRect().Position.X + cards[3].GetGlobalRect().End.X) * 0.5f, 480f);
    await DragAsync(gap, 150f);
    (Mathf.Abs(At() - start) < 2f, strays, played.Count).ShouldBe((true, 0, 0), "Between two cards it's still the hand");
    await PointAsync(middle);
    TestScene.GetViewport().GuiGetHoveredControl().ShouldNotBeNull();
    var below = cards.FindIndex(card => card.GetGlobalRect().HasPoint(middle));
    await ClickAsync(middle);
    played.ShouldBe([below], "A click is a click");

    // Nobody turns the cards below a window.
    var window = new ColorRect { Size = new Vector2(1000f, 700f), MouseFilter = Control.MouseFilterEnum.Stop };
    layer.AddChild(window);
    await FramesAsync(2);
    await RollAsync(middle, MouseButton.WheelDown);
    await DragAsync(middle, -150f);
    (At(), played.Count).ShouldBe((start, 1));
  });

  /// <summary>Stands in for the board: it gets whatever nobody else has wanted.</summary>
  private sealed partial class StrayClicks : Node {
    public Action Heard { get; init; } = () => { };

    public override void _UnhandledInput(InputEvent @event) {
      if (@event is InputEventMouseButton) Heard();
    }
  }
}
