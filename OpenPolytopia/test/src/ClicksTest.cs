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

/// <summary>
/// A click can send a unit somewhere, or home for good. It has to be about what somebody was pointing at, however the board moves
/// and whatever opens in the meantime.
/// </summary>
public class ClicksTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
  private const uint ME = 1, ACCOUNT = 101, SIZE = 11;
  private const ulong MATCH = 78;
  /// <summary>A unit that can go home for good, and a field that is worth a farm.</summary>
  private static readonly Vector2I _unit = new(5, 5), _crop = new(4, 6), _enemy = new(9, 2);
  /// <summary>Just below the edge of the card that opens there: a pointer that is a little higher is still on the board.</summary>
  private static readonly Vector2 _belowTheCard = new(280f, 580f);

  private static bool IsAwake(Control control) => control.MouseFilter != Control.MouseFilterEnum.Ignore;
  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));

  internal static GameStatePacket Match(uint account = ACCOUNT) {
    var grid = new Grid(SIZE);
    var troops = new TroopManager(SIZE);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    for (var i = 0u; i < SIZE * SIZE; i++) grid[i] = new Tile(TileKind.Field) { Biome = TribeType.Imperius };
    foreach (var (at, player) in ((Vector2I, int)[])[(_unit, 1), (_enemy, 2)]) {
      for (var i = 0; i < 9; i++) grid[at + new Vector2I((i % 3) - 1, (i / 3) - 1)] = new Tile(TileKind.Field) { Biome = TribeType.Imperius, Owner = player, City = player };
      var city = new Tile(TileKind.Village) { Biome = TribeType.Imperius, Owner = player, City = player, Modifier = (int)VillageTileModifier.City };
      city.SetCustomData(new CityData { Owner = player, Level = 2, Capital = true, Troops = 1 });
      grid[at] = city;
      troops.SpawnTroop(at, (uint)player, (uint)player, TroopType.Warrior);
      troops.ModifyTroop(at, (ref TroopData troop) => (troop.Moved, troop.Attacked) = (false, false));
    }
    grid.ModifyTile(_crop, (ref Tile tile) => tile.Modifier = (int)FieldTileModifier.Crop);
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = MATCH, WorldSize = SIZE, Turn = 5, CurrentPlayer = ME,
      Tiles = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => troops[(uint)i].Raw)],
      Players = [
        new GamePlayerData { PlayerId = ME, AccountId = account, Name = "Clara", Tribe = (uint)TribeType.Imperius, Stars = 50, Alive = true, ResearchedTechs = ["organization", "farming", "free_spirit"] },
        new GamePlayerData { PlayerId = 2, AccountId = 102, Name = "Bob", Tribe = (uint)TribeType.Bardur, Stars = 5, Alive = true, ResearchedTechs = ["hunting"] },
      ],
    };
  }

  /// <summary>A match with somebody who has a mouse. The room is its own: whoever uses this computer meanwhile has one, too.</summary>
  private sealed class Table(MatchScreen game, Node scene) {
    public IsometricCamera Camera { get; } = game.GetNode<IsometricCamera>("IsometricCamera");
    public GameHud Hud { get; } = game.GetNode<GameHud>("GameHud");
    public MatchScreen Game => game;

    public T Of<T>(string field) => (T)typeof(MatchScreen).GetField(field, ANY)!.GetValue(game)!;
    public (Vector2I? Tile, bool Ground, bool Ordered) Now => (Of<Vector2I?>("_selectedTile"), Of<bool>("_looksAtGround"), Of<Orders>("_orders").IsBusy);
    public HashSet<Vector2I> Reach => Of<HashSet<Vector2I>>("_reachableTiles");
    public Vector2I? Hovered => Of<Vector2I?>("_hoveredTile");

    public Vector2 PlaceOf(Vector2I tile) => Camera.Camera.UnprojectPosition(new Vector3(tile.X, 0.25f, tile.Y) * BoardRenderer.TILE_SIZE);
    public Vector2I? Below(Vector2 spot) => (Vector2I?)typeof(IsometricCamera).GetMethod("PickTile", ANY)!.Invoke(Camera, [spot]);

    public void Push(InputEvent @event) => game.GetViewport().PushInput(@event, true);
    public void PointAt(Vector2 spot) => Push(new InputEventMouseMotion { Position = spot, GlobalPosition = spot });
    public void Press(Vector2 spot, bool down, MouseButton button = MouseButton.Left) => Push(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = spot, GlobalPosition = spot });
    public void Click(Vector2 spot) {
      Press(spot, true);
      Press(spot, false);
    }

    /// <summary>The server nods, and the unit goes. It could go on from there.</summary>
    public void Answer(Vector2I from, Vector2I to) {
      var state = Of<ClientGameState>("_state");
      TileUpdate At(Vector2I tile, uint troop) => new() { Index = state.Grid.GridPositionToIndex(tile), Tile = state.Grid[tile].Raw, Troop = troop };
      var update = new GameUpdate { Tiles = [At(from, 0), At(to, state.Troops[from].Raw)], Players = [.. state.Players] };
      typeof(MatchScreen).GetMethod("OnActionResult", ANY)!.Invoke(game, ["Move", GameActionResult.Ok]);
      typeof(MatchScreen).GetMethod("Tell", ANY, [typeof(IPacket)])!.Invoke(game, [new TroopMovedPacket { GameId = MATCH, PlayerId = ME, From = from, To = to, Update = update }]);
    }

    public Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(scene, done, what);
    /// <summary>Lets containers put their things where they belong. Meanwhile no time goes by for the match, however slow the computer is.</summary>
    public async Task ArrangeAsync() {
      game.SetProcess(false);
      for (var i = 0; i < 2; i++) await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
      game.SetProcess(true);
    }
    /// <summary>Waits for a time that somebody needs: the game counts it as they do.</summary>
    public Task WaitAsync(ulong milliseconds) {
      var begin = Time.GetTicksMsec();
      return Until(() => Time.GetTicksMsec() - begin > milliseconds, "Time stands still");
    }

    /// <summary>Lets the camera arrive wherever it's going.</summary>
    public void Settle() {
      for (var i = 0; i < 60; i++) Camera._Process(0.1);
    }

    /// <summary>Moves the board as a card does, and not as a hand does.</summary>
    public void Shift(Vector2 way) => typeof(IsometricCamera).GetMethod("PanByScreenVector", ANY)!.Invoke(Camera, [-way]);

    /// <summary>Nothing is selected, and the middle of a tile is where this test needs it.</summary>
    public void Bring(Vector2I tile, Vector2 place) {
      typeof(MatchScreen).GetMethod("SelectTile", ANY)!.Invoke(game, [null, false]);
      Of<Orders>("_orders").Forget();
      typeof(IsometricCamera).GetField("_targetSize", ANY)!.SetValue(Camera, 5f);
      PointAt(new Vector2(640f, 200f));
      Camera.FocusOnTile(tile, instant: true);
      Settle();
      Shift(place - PlaceOf(tile));
      Settle();
      PlaceOf(tile).DistanceTo(place).ShouldBeLessThan(2f, "The board is too small to go there");
    }

    /// <summary>What is below the pointer now is somewhere the unit could go: a click there would be an order.</summary>
    public Vector2I ShouldBeTempting(Vector2 spot) {
      var there = Below(spot).ShouldNotBeNull("This test looks at the wrong place");
      Reach.ShouldContain(there, "It wouldn't be an order: this test looks at the wrong place");
      return there;
    }

    /// <summary>Clicks a unit that ends up half below its card, and stays there until the board has slid.</summary>
    /// <param name="slip">How far the hand moves during the click, and then once more as far.</param>
    /// <returns>Where the pointer is.</returns>
    public async Task<Vector2> SlideAsync(Vector2 slip = default) {
      Bring(_unit, _belowTheCard);
      var spot = PlaceOf(_unit) - new Vector2(0f, 24f);
      Below(spot).ShouldBe(_unit);
      var before = PlaceOf(_unit);
      PointAt(spot);
      Press(spot, true);
      Press(spot + slip, false);
      PointAt(spot + (slip * 2f));
      Now.ShouldBe((_unit, false, false));
      Reach.Count.ShouldBe(8);
      await Until(() => PlaceOf(_unit).DistanceTo(before) > 5f, "The board never slides");
      return spot + (slip * 2f);
    }
  }

  private async Task PlayAsync(Func<Table, Task> play) {
    using var eyes = new EyesClosed();
    var room = new SubViewport { Size = new Vector2I(1280, 720), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
    TestScene.AddChild(room);
    room.AddChild(new NetworkNode { AutoConnect = false });
    var (state, account, isIn) = (typeof(NetworkNode).GetField("_activeGameState", ANY)!, typeof(NetworkNode).GetField("_accountId", ANY)!, typeof(NetworkNode).GetField("_authenticated", ANY)!);
    try {
      state.SetValue(null, Match());
      account.SetValue(null, ACCOUNT);
      isIn.SetValue(null, true);
      var game = new MatchScreen();
      room.AddChild(game);
      await play(new Table(game, TestScene));
    }
    finally {
      state.SetValue(null, null);
      account.SetValue(null, 0u);
      isIn.SetValue(null, false);
      room.QueueFree();
    }
  }

  /// <summary>One match for all of them: setting the table takes longer than everything that happens on it.</summary>
  [Test, Timeout(90_000)]
  public async Task TestAClickIsAboutWhatSomebodyPointedAt() => await PlayAsync(async table => {
    foreach (var check in (Func<Table, Task>[])[
      WhoeverMovesOnIsLeftInPeace, ASecondClickIsForTheSameTile, AHandIsNeverQuiteStill, WhoeverGoesSomewhereMeansWhatIsThere,
      TheCameraIsOnItsWayAtTheBeginning, NobodyAimsAtWhatHasJustMoved, CardsDoNotTakeTheSecondClick, TheTableIsNotInTheWay, WhatIsGoneForGoodAsksFirst,
      GiftsWaitUntilSomebodyHasSeenThem, TwoClicksAreOneOrder, WhatComesNextWaitsForTheUnit, AHandSlipsOverTheEdge, SmallTilesAreCloseToEachOther, KeysAreFasterThanTheCamera, KeysDoWhatTheyHaveBeenGiven,
    ]) {
      try { await check(table); }
      catch (Exception e) when (e is ShouldAssertException) { throw new ShouldAssertException($"{check.Method.Name}: {e.Message}\n{e.StackTrace}"); }
    }
  });

  /// <summary>Whoever goes on at once is already aiming at something, and that stays where it is.</summary>
  private static async Task WhoeverMovesOnIsLeftInPeace(Table table) {
    table.Bring(_unit, _belowTheCard);
    var (spot, before) = (table.PlaceOf(_unit) - new Vector2(0f, 24f), table.PlaceOf(_unit));
    table.Click(spot);
    table.Hud.Dozes.ShouldBeTrue();
    table.PointAt(spot - new Vector2(40f, 60f));
    table.Hud.Dozes.ShouldBeFalse();
    await table.WaitAsync(700);
    table.PlaceOf(_unit).DistanceTo(before).ShouldBeLessThan(0.5f);
  }

  private static async Task ASecondClickIsForTheSameTile(Table table) {
    var spot = await table.SlideAsync();
    table.Settle();
    table.ShouldBeTempting(spot);
    table.PointAt(spot + new Vector2(9f, 5f));
    table.Hovered.ShouldBe(_unit, "A hand that rests on the mouse isn't pointing at anything else");
    // One notch by mistake, fingers that rest on the trackpad, and a key that goes to the same unit again: nobody has aimed at anything.
    table.Press(spot, true, MouseButton.WheelDown);
    table.Push(new InputEventPanGesture { Position = spot, Delta = Vector2.Zero });
    table.Push(new InputEventPanGesture { Position = spot, Delta = new Vector2(0.2f, 0.1f) });
    table.Camera.FocusOnTile(_unit);
    table.Settle();
    table.Click(spot);
    table.Now.ShouldBe((_unit, true, false));
    table.Click(spot);
    table.Now.ShouldBe((null, false, false), "The unit, the ground, and nothing");
  }

  /// <summary>The hand may slip a little during each of the clicks, and between them.</summary>
  private static async Task AHandIsNeverQuiteStill(Table table) {
    var spot = await table.SlideAsync(slip: new Vector2(6.5f, 0f));
    table.Settle();
    table.PointAt(spot + new Vector2(8f, 2f));
    table.Press(spot + new Vector2(8f, 2f), true);
    table.Press(spot + new Vector2(14f, 4f), false);
    table.Now.ShouldBe((_unit, true, false));
  }

  private static async Task WhoeverGoesSomewhereMeansWhatIsThere(Table table) {
    // Away and back again.
    var spot = await table.SlideAsync();
    table.Settle();
    var there = table.ShouldBeTempting(spot);
    table.PointAt(spot - new Vector2(0f, 90f));
    table.PointAt(spot);
    table.Hovered.ShouldBe(there);
    await table.WaitAsync(250);
    table.Click(spot);
    table.Now.ShouldBe((_unit, false, true), "That is an order");

    // A finger doesn't go there first.
    spot = await table.SlideAsync();
    table.Settle();
    await table.WaitAsync(250);
    var elsewhere = Enumerable.Range(1, 40).Select(i => spot - new Vector2(0f, i * 10f)).First(place => table.Below(place) is { } tile && tile != _unit && !table.Reach.Contains(tile));
    table.Click(elsewhere);
    table.Now.Tile.ShouldBe(table.Below(elsewhere));

    // Two fingers can bring the board to the pointer as well.
    spot = await table.SlideAsync();
    table.Settle();
    table.Push(new InputEventPanGesture { Position = spot, Delta = new Vector2(1f, 0f) });
    table.Settle();
    await table.WaitAsync(250);
    there = table.ShouldBeTempting(spot);
    table.Click(spot);
    table.Now.ShouldBe((_unit, false, true));
  }

  /// <summary>A match begins with a look at the whole board. Whoever is in a hurry clicks before the camera has arrived.</summary>
  private static async Task TheCameraIsOnItsWayAtTheBeginning(Table table) {
    table.Bring(_unit, new Vector2(640f, 360f));
    void Begin() {
      table.Camera.LeanIn(_unit);
      table.Shift(new Vector2(120f, 0f));
    }
    Begin();
    table.Settle();
    var end = table.PlaceOf(_unit);
    Begin();
    for (var i = 0; i < 400 && table.PlaceOf(_unit).DistanceTo(end) > 75f; i++) table.Camera._Process(0.02);
    var spot = table.PlaceOf(_unit) - new Vector2(0f, 6f);
    table.Click(spot);
    table.Now.ShouldBe((_unit, false, false));
    table.Settle();
    table.ShouldBeTempting(spot);
    table.Click(spot);
    table.Now.ShouldBe((_unit, true, false));

    // Nor does anybody hit a tile that is still rushing past.
    Begin();
    for (var i = 0; i < 400 && table.PlaceOf(_unit).DistanceTo(end) > 75f; i++) table.Camera._Process(0.02);
    table.PointAt(table.PlaceOf(_unit));
    table.Click(table.PlaceOf(_unit));
    table.Now.ShouldBe((null, false, false), "It was about the ground, and that was all there is");
    table.Click(table.PlaceOf(_unit));
    var aim = table.PlaceOf(_unit) + new Vector2(50f, -30f);
    table.PointAt(aim);
    table.ShouldBeTempting(aim);
    table.Click(aim);
    table.Now.ShouldBe((_unit, false, false));
    await Task.CompletedTask;
  }

  /// <summary>Somebody has begun to move just before the board did: that click is for where things were.</summary>
  private static async Task NobodyAimsAtWhatHasJustMoved(Table table) {
    var spot = await table.SlideAsync();
    var aim = spot + new Vector2(60f, -34f);
    table.PointAt(aim);
    table.Settle();
    table.ShouldBeTempting(aim);
    table.Click(aim);
    table.Now.ShouldBe((_unit, false, false));
    await table.WaitAsync(250);
    table.Click(aim);
    table.Now.ShouldBe((_unit, false, true), "Now they have seen it");
  }

  /// <summary>The first card opens right where the click was, and it could send the unit home.</summary>
  private static async Task CardsDoNotTakeTheSecondClick(Table table) {
    var built = 0;
    void Count(Vector2I at, BuildingType type) => built++;
    table.Hud.OnBuildPressed += Count;
    try {
      ActionCard Card() => All<ActionCard>(table.Hud).First(card => card.IsAvailable && card.IsVisibleInTree());
      // Where will the card be?
      table.Bring(_crop, new Vector2(640f, 360f));
      table.Click(table.PlaceOf(_crop));
      await table.ArrangeAsync();
      var spot = Card().GetGlobalRect().GetCenter();

      table.Bring(_crop, spot);
      table.Click(spot);
      table.Now.Tile.ShouldBe(_crop);
      await table.ArrangeAsync();
      Card().GetGlobalRect().HasPoint(spot).ShouldBeTrue("The card isn't there: this test looks at the wrong place");
      table.Click(spot);
      (table.Now, built).ShouldBe(((null, false, false), 0), "Whoever clicks twice wants to put it back");

      // After a while they have seen what is below the pointer.
      table.Click(spot);
      await table.Until(() => !table.Hud.Dozes && IsAwake(All<Button>(Card()).First()), "The card never wakes up");
      table.Click(spot);
      built.ShouldBe(1);
    }
    finally { table.Hud.OnBuildPressed -= Count; }
  }

  /// <summary>Nobody gets a unit back that has gone home.</summary>
  private static async Task WhatIsGoneForGoodAsksFirst(Table table) {
    var done = new List<TileActionKind>();
    void Note(Vector2I at, TileActionKind kind) => done.Add(kind);
    bool IsAsked() => All<Question>(table.Hud).Single().Asking;
    void Press(string word) => All<Button>(table.Hud).Last(button => button.IsVisibleInTree() && button.Text == word).EmitSignal(BaseButton.SignalName.Pressed);
    table.Hud.OnTileActionPressed += Note;
    try {
      table.Bring(_unit, new Vector2(640f, 300f));
      table.Click(table.PlaceOf(_unit));
      var card = All<ActionCard>(table.Hud).Single(card => card.IsVisibleInTree() && All<Label>(card).Any(label => label.Text == "Disband"));
      var play = All<Button>(card).First();
      play.EmitSignal(BaseButton.SignalName.Pressed);
      (IsAsked(), done.Count).ShouldBe((true, 0));
      All<Label>(table.Hud).Where(label => label.IsVisibleInTree()).ShouldContain(label => label.Text == "Your Warrior goes home for good.\nYou get 1 coin back.");
      Press("Cancel");
      (IsAsked(), done.Count).ShouldBe((false, 0));
      play.EmitSignal(BaseButton.SignalName.Pressed);
      Press("Disband");
      (IsAsked(), done).ShouldBe((false, done));
      done.ShouldBe([TileActionKind.Disband]);

      void Act(TileActionKind kind) => typeof(GameHud).GetMethod("Act", ANY)!.Invoke(table.Hud, ["", _crop, new TileActionOption(kind, "", 0, "Tear the building down", true, null)]);
      Act(TileActionKind.DestroyBuilding);
      (IsAsked(), done.Count).ShouldBe((true, 1));
      Press("Destroy");
      Act(TileActionKind.BurnForest);
      (IsAsked(), done.Count).ShouldBe((false, 3), "Everything else is only one click away");
    }
    finally { table.Hud.OnTileActionPressed -= Note; }
    await Task.CompletedTask;
  }

  /// <summary>A city grows while somebody is clicking somewhere, and a gift can't be given back.</summary>
  private static async Task GiftsWaitUntilSomebodyHasSeenThem(Table table) {
    var chosen = new List<uint>();
    void Note(Vector2I city, uint gift) => chosen.Add(gift);
    table.Hud.OnCityRewardChosen += Note;
    try {
      // Where will they be?
      table.Hud.ShowCityRewardModal(_unit, "Verona", 3);
      await table.ArrangeAsync();
      var gift = All<Button>(table.Hud).First(button => button.IsVisibleInTree() && All<Label>(button).Any(label => label.Text == "Resources"));
      var spot = gift.GetGlobalRect().GetCenter();
      table.Hud.CloseCityRewardModal();
      table.PointAt(spot);

      table.Hud.ShowCityRewardModal(_unit, "Verona", 3);
      table.Click(spot);
      chosen.ShouldBeEmpty();
      await table.Until(() => IsAwake(gift), "It never wakes up");
      table.PointAt(spot + Vector2.One);
      table.Click(spot);
      chosen.ShouldBe([1u]);
    }
    finally {
      table.Hud.OnCityRewardChosen -= Note;
      table.Hud.CloseCityRewardModal();
    }
  }

  /// <summary>A finger that comes down twice has given one order, however fast the server answers in between.</summary>
  private static async Task TwoClicksAreOneOrder(Table table) {
    table.Bring(_unit, new Vector2(640f, 300f));
    var (spot, there) = (table.PlaceOf(_unit + Vector2I.Right), _unit + Vector2I.Right);
    table.Click(table.PlaceOf(_unit));
    table.PointAt(spot);
    table.Click(spot);
    table.Now.ShouldBe((_unit, false, true));
    table.Reach.ShouldBeEmpty("It has been told where to go");
    table.Answer(_unit, there);
    table.Now.ShouldBe((there, false, false), "The board moves on with it");
    table.Click(spot);
    table.Now.ShouldBe((there, false, false), "It's the other half of the same click");
    await table.WaitAsync(450);
    table.Click(spot);
    table.Now.ShouldBe((there, true, false), "And this is another one");
    table.Answer(there, _unit);
  }

  /// <summary>Whoever knows what a unit should do next doesn't wait until it has got there.</summary>
  private static async Task WhatComesNextWaitsForTheUnit(Table table) {
    table.Bring(_unit, new Vector2(640f, 300f));
    var (there, next) = (_unit + Vector2I.Right, _unit + (Vector2I.Right * 2));
    table.Click(table.PlaceOf(_unit));
    table.PointAt(table.PlaceOf(there));
    table.Click(table.PlaceOf(there));
    table.PointAt(table.PlaceOf(next));
    table.Click(table.PlaceOf(next));
    table.Now.ShouldBe((_unit, false, true), "It's still busy");
    // The server is slow, but the unit can go on from where it is then.
    table.Answer(_unit, there);
    table.Now.ShouldBe((there, false, true), "That was the next order");
    table.Of<Orders>("_orders").Now.ShouldNotBeNull().Target.ShouldBe(next);
    table.Answer(there, _unit);
    await Task.CompletedTask;
  }

  /// <summary>Nothing has moved but the hand, and only a little: that was the second click on the same tile.</summary>
  private static async Task AHandSlipsOverTheEdge(Table table) {
    table.Bring(_unit, new Vector2(640f, 300f));
    var (middle, way) = (table.PlaceOf(_unit), new Vector2(0.84f, -0.54f));
    var inside = Enumerable.Range(1, 200).Select(i => middle + (way * i)).Last(spot => table.Below(spot) == _unit);
    table.Click(inside);
    table.Now.ShouldBe((_unit, false, false));
    table.ShouldBeTempting(inside + (way * 5f));
    table.Click(inside + (way * 5f));
    table.Now.ShouldBe((_unit, true, false));

    // Whoever really goes there gets there.
    table.Click(inside);
    table.Click(inside);
    table.Now.ShouldBe((_unit, false, false));
    table.PointAt(inside + (way * 40f));
    table.Hovered.ShouldBe(table.ShouldBeTempting(inside + (way * 40f)));
    table.Click(inside + (way * 40f));
    table.Now.ShouldBe((_unit, false, true));
    await Task.CompletedTask;
  }

  /// <summary>From far away the next tile is only a few pixels farther, and the camera takes a moment to stop.</summary>
  private static async Task SmallTilesAreCloseToEachOther(Table table) {
    table.Bring(_unit, new Vector2(640f, 360f));
    typeof(IsometricCamera).GetField("_maxZoom", ANY)!.SetValue(table.Camera, 40f);
    typeof(IsometricCamera).GetField("_targetSize", ANY)!.SetValue(table.Camera, 34f);
    for (var i = 0; i < 12; i++) table.Camera._Process(0.04);
    var here = table.PlaceOf(_unit);
    var next = table.PlaceOf(_unit + Vector2I.Right);
    next.DistanceTo(here).ShouldBeLessThan(20f);
    table.Click(here + ((next - here) * 0.35f));
    table.Now.ShouldBe((_unit, false, false));
    table.Settle();
    var spot = table.PlaceOf(_unit + Vector2I.Right);
    table.ShouldBeTempting(spot).ShouldBe(_unit + Vector2I.Right);
    table.Click(spot);
    table.Now.ShouldBe((_unit, false, true));
    await Task.CompletedTask;
  }

  /// <summary>
  /// Space, click, Space, click: the pointer rests beside the middle of the screen, where every unit ends up. A click before the
  /// camera has arrived is for what is going to be there, and one in the same moment as the key was for the unit before.
  /// </summary>
  private static async Task KeysAreFasterThanTheCamera(Table table) {
    var clicked = new List<Vector2I>();
    void Space() {
      foreach (var down in (bool[])[true, false]) table.Push(new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Pressed = down });
    }
    table.Camera.OnTileClicked += clicked.Add;
    try {
      table.Bring(_unit, new Vector2(300f, 520f));
      var spot = new Vector2(640f, 360f) + (table.PlaceOf(_unit + Vector2I.Right) - table.PlaceOf(_unit));
      table.PointAt(spot);
      table.Game.GetNode<IsometricCamera>("IsometricCamera").SetProcess(false);
      Space();
      table.Now.ShouldBe((_unit, false, false));
      All<ActionCard>(table.Hud).First(card => card.IsAvailable && card.IsVisibleInTree()).WakesIn.ShouldBe(Ui.EXPECTED, "They know which cards come");
      table.Click(spot);
      table.Now.Ordered.ShouldBeFalse("That was on its way before the key");

      await table.WaitAsync(150);
      Space();
      await table.WaitAsync(150);
      for (var i = 0; i < 3; i++) table.Camera._Process(0.04);
      table.PlaceOf(_unit).DistanceTo(new Vector2(640f, 360f)).ShouldBeGreaterThan(40f, "It's still on its way");
      clicked.Clear();
      table.Click(spot);
      (clicked, table.Now).ShouldBe((clicked, (_unit, false, true)));
      table.Settle();
      clicked.ShouldBe([_unit + Vector2I.Right]);
      table.Below(spot).ShouldBe(_unit + Vector2I.Right);
    }
    finally {
      table.Camera.OnTileClicked -= clicked.Add;
      table.Camera.SetProcess(true);
    }
  }

  /// <summary>N goes to the next unit because many are used to it, but not for somebody who has given it something else to do.</summary>
  private static Task KeysDoWhatTheyHaveBeenGiven(Table table) {
    var (settings, before) = (Settings.Instance!, Shortcuts.Of(Shortcut.Sound));
    Vector2I? Press(Key key) {
      table.Bring(_unit, new Vector2(300f, 520f));
      foreach (var down in (bool[])[true, false]) table.Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
      return table.Now.Tile;
    }
    try {
      (Press(Key.N), Press(Key.Tab)).ShouldBe((_unit, _unit));
      Shortcuts.Assign(Shortcut.Sound, Key.N);
      Press(Key.N).ShouldBeNull("It's for the sound now, and the settings have to hear of it");
      Press(Key.Tab).ShouldBe(_unit);
    }
    finally { settings.KeepKey(Shortcut.Sound, before); }
    return Task.CompletedTask;
  }

  /// <summary>In the first row there is nothing left below the pointer when the board has slid: only the table.</summary>
  private static async Task TheTableIsNotInTheWay(Table table) {
    var corner = new Vector2I((int)SIZE - 1, (int)SIZE - 1);
    table.Bring(corner, new Vector2(640f, 420f));
    var spot = table.PlaceOf(corner);
    table.Click(spot);
    table.Now.Tile.ShouldBe(corner);
    table.Shift(new Vector2(0f, -120f));
    table.Settle();
    table.Below(spot).ShouldBeNull();
    table.Click(spot);
    table.Now.Tile.ShouldBeNull();
    await Task.CompletedTask;
  }
}
