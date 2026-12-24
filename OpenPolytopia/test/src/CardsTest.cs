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
  private static Button? BookOf(Control card) => All<Button>(card).FirstOrDefault(button => button.TooltipText.StartsWith("Read about it", StringComparison.Ordinal));

  private async Task FramesAsync(int frames) {
    for (var i = 0; i < frames; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
  }

  private async Task PointAsync(Vector2 at) {
    TestScene.GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = Vector2.One }, true);
    await FramesAsync(2);
  }

  private async Task ClickAsync(Vector2 at, MouseButton button = MouseButton.Left) {
    await PointAsync(at);
    foreach (var pressed in (bool[])[true, false]) {
      TestScene.GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed }, true);
      await FramesAsync(2);
    }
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
    await ReadAboutAsync(All<Button>(tree).First(card => !card.Disabled && BookOf(card) != null));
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
    await FramesAsync(3);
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

  /// <summary>Stands in for the board: it gets whatever nobody else has wanted.</summary>
  private sealed partial class StrayClicks : Node {
    public Action Heard { get; init; } = () => { };

    public override void _UnhandledInput(InputEvent @event) {
      if (@event is InputEventMouseButton) Heard();
    }
  }
}
