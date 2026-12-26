namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>What happens on the board while cities grow: scaffolds, workshops that get larger, people who move in, and bellflowers.</summary>
public class BuildingSiteTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 11, ME = 1, ENEMY = 2;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  private const float STEP = 0.02f;
  private static readonly Vector2I _home = new(4, 4), _mill = new(5, 4);
  private static readonly Vector2I[] _farms = [new(5, 3), new(5, 5), new(6, 4)];

  private readonly Grid _grid = new(SIZE);

  /// <summary>A capital with a mill next to some farms, seen by its owner.</summary>
  private ClientGameState NewState(int farms, bool hasMill = true, CityData? city = null, uint[]? sensed = null, Func<Vector2I, bool>? known = null) {
    for (var i = 0u; i < SIZE * SIZE; i++) _grid[i] = new Tile(TileKind.Field) { Biome = TribeType.Imperius };
    for (var y = -2; y <= 2; y++) for (var x = -2; x <= 2; x++) _grid.ModifyTile(_home + new Vector2I(x, y), (ref Tile tile) => (tile.Owner, tile.City) = ((int)ME, 1));
    var town = new Tile(TileKind.Village) { Biome = TribeType.Imperius, Owner = (int)ME, City = 1, Modifier = (int)VillageTileModifier.City };
    town.SetCustomData(city ?? new CityData { Owner = (int)ME, Level = 1, Capital = true });
    _grid[_home] = town;
    if (hasMill) _grid.ModifyTile(_mill, (ref Tile tile) => tile.Building = (int)FieldTileBuilding.Windmill);
    foreach (var farm in _farms.Take(farms)) _grid.ModifyTile(farm, (ref Tile tile) => (tile.Modifier, tile.Building) = ((int)FieldTileModifier.Crop, (int)FieldTileBuilding.Farm));
    var fog = new byte[((SIZE * SIZE) + 7) / 8];
    for (var i = 0u; i < SIZE * SIZE; i++) if (known == null || known(_grid.IndexToGridPosition(i))) fog[i >> 3] |= (byte)(1 << (int)(i & 7));
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 7, WorldSize = SIZE, Turn = 3, CurrentPlayer = ME, FogEnabled = true, FogMask = fog, SensedRuins = sensed ?? [], Troops = new uint[SIZE * SIZE],
      Tiles = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => _grid[(uint)i].Raw)],
      Players = [new() { PlayerId = ME, AccountId = 101, Name = "Clara", Alive = true, Tribe = (uint)TribeType.Imperius }, new() { PlayerId = ENEMY, AccountId = 102, Name = "Dario", Alive = true }],
    }, 101);
    return state;
  }

  private void WithBoard(ClientGameState state, Action<BoardRenderer> test) {
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    try {
      board.RenderFull(state);
      for (var i = 0; i < 400 && board.IsProcessing(); i++) board._Process(0.05);
      test(board);
    }
    finally { board.Free(); }
  }

  private static int Moving(BoardRenderer board) {
    var batches = (System.Collections.IDictionary)Field(Field(board, "_moving"), "_batches");
    return batches.Values.Cast<object>().Sum(batch => (int)Field(batch, "Count"));
  }
  private static object Field(object of, string name) => of.GetType().GetField(name, ANY)!.GetValue(of)!;

  /// <summary>Lets the board go on until nothing moves, and tells how long it has taken.</summary>
  private static float Finish(BoardRenderer board, Action<float>? every = null) {
    var time = 0f;
    for (; board.IsProcessing() && time < 10f; time += STEP) {
      every?.Invoke(time);
      board._Process(STEP);
    }
    return time;
  }

  [Test]
  public void TestABuildingGoesUpWithThreeBlows() => WithBoard(NewState(farms: 1), board => {
    var (knocks, hammers) = (0, new List<float>());
    var now = 0f;
    board.OnKnock += _ => knocks++;
    board.OnHammer += () => hammers.Add(now);
    board.PutUp(_mill, BuildingType.Sawmill).ShouldBeFalse("That isn't what stands there");
    board.PutUp(_mill, BuildingType.Windmill).ShouldBeTrue();
    board.IsProcessing().ShouldBeTrue();
    var most = 0;
    var took = Finish(board, time => {
      now = time;
      most = Math.Max(most, Moving(board));
    });
    took.ShouldBeInRange(1.2f, 2.2f);
    hammers.Count.ShouldBe(1, "One recording has all three blows in it");
    hammers[0].ShouldBeInRange(0.48f, 0.60f, "The mallet comes down when it's heard");
    knocks.ShouldBe(5, "Four poles, and the scaffold in the end");
    most.ShouldBeGreaterThan(10, "There is a scaffold around it");
    Moving(board).ShouldBe(0, "Somebody has cleaned up");
  });

  [Test]
  public void TestAWorkshopGrowsWithItsWork() {
    foreach (var (farms, level) in ((int, int)[])[(1, 1), (2, 2), (3, 3)]) BoardRenderer.LevelAt(NewState(farms), _mill).ShouldBe(level);
    WithBoard(NewState(farms: 3), board => {
      var knocks = new List<float>();
      board.OnKnock += knocks.Add;
      board.Resize(_mill, before: 2);
      Finish(board).ShouldBeInRange(0.5f, 1.5f);
      board.Resize(_mill, before: 5);
      Finish(board);
      knocks.Count.ShouldBe(2);
      knocks[0].ShouldBeGreaterThan(knocks[1], "It is quieter when it gets smaller");
      // Replays can be too fast to see anything of it.
      board.Pace = 16f;
      board.PutUp(_mill, BuildingType.Windmill).ShouldBeFalse();
      board.IsProcessing().ShouldBeFalse();
    });
  }

  [Test]
  public void TestPeopleMoveInOneByOne() {
    var (before, now) = (new CityData { Owner = (int)ME, Level = 1, Capital = true }, new CityData { Owner = (int)ME, Level = 2, Population = 1, Capital = true });
    WithBoard(NewState(farms: 3, city: now), board => {
      var (arrived, grown) = (new List<int>(), 0);
      board.OnMovedIn += arrived.Add;
      board.SendPeople(_home, _mill, before, now, () => grown++);
      (arrived.Count, grown).ShouldBe((0, 0), "They are still on their way");
      for (var i = 0; i < 200 && arrived.Count < 3; i++) foreach (var tween in TestScene.GetTree().GetProcessedTweens()) tween.CustomStep(0.05);
      arrived.ShouldBe([0, 1, 2], "Two of them make it a city of level 2, and the third is the first of the next level");
      grown.ShouldBe(1);

      board.SendPeople(_home, _mill, now, before, () => grown++);
      grown.ShouldBe(2, "When people leave there is nobody to wait for");
    });
    (BoardRenderer.PeopleAt(1), BoardRenderer.PeopleAt(2), BoardRenderer.PeopleAt(3), BoardRenderer.PeopleAt(5)).ShouldBe((0, 2, 5, 14));
  }

  [Test]
  public void TestTheNumberOfACityJumpsWhenItGoesUp() => WithBoard(NewState(farms: 3), board => {
    var signs = (Node)Field(board, "_badges");
    float Height() => signs.GetChildren().Where(sign => sign.GetType().Name == "CitySign").Max(sign => (float)Field(sign, "_jump"));
    Height().ShouldBe(0f);
    board.CheerCity(_home);
    signs._Process(0.2);
    Height().ShouldBeGreaterThan(0.9f);
    // The sign is taken down and hung up again while it jumps, as with any change.
    board.RefreshTiles(NewState(farms: 3), [_grid.GridPositionToIndex(_home)]);
    Height().ShouldBeGreaterThan(0.9f);
    signs._Process(1.0);
    Height().ShouldBe(0f);
    board.GetNode("Effects").GetChildren().OfType<Label3D>().ShouldBeEmpty("The sign says it already");
  });

  /// <summary>A replay that jumps to another moment leaves nothing in the air: neither people, nor what they would have done on arrival.</summary>
  [Test]
  public void TestNothingIsLeftInTheAir() {
    var (before, now) = (new CityData { Owner = (int)ME, Level = 1, Capital = true }, new CityData { Owner = (int)ME, Level = 2, Capital = true });
    WithBoard(NewState(farms: 3, city: now), board => {
      var (effects, grown) = (board.GetNode("Effects"), 0);
      board.SendPeople(_home, _mill, before, now, () => grown++);
      board.SpawnFloatingText(_home, "+5", Colors.Gold);
      board.SpawnBurst(_home, Colors.Gold);
      effects.GetChildCount().ShouldBeGreaterThan(3);
      board.Sweep();
      effects.GetChildCount().ShouldBe(0);
      for (var i = 0; i < 100; i++) foreach (var tween in TestScene.GetTree().GetProcessedTweens()) tween.CustomStep(0.05);
      (effects.GetChildCount(), grown).ShouldBe((0, 0));
      // What is written next begins afresh, although it may get the same label.
      board.SpawnFloatingText(_home, "+3", Colors.Gold);
      effects.GetChildren().OfType<Label3D>().Single().Text.ShouldBe("+3");
    });
  }

  /// <summary>Turns begin with a lot of temples and fungi that are larger than before, all at once.</summary>
  [Test]
  public void TestEverythingThatGrowsAtOnceIsLaidOnce() => WithBoard(NewState(farms: 3), board => {
    bool IsWaiting() => (bool)Field(board, "_laysSoon");
    IsWaiting().ShouldBeFalse();
    board.Resize(_mill, before: 1);
    foreach (var farm in _farms) board.PutUp(farm, BuildingType.Farm).ShouldBeTrue();
    (IsWaiting(), Moving(board)).ShouldBe((true, 0), "Whoever opens a site doesn't lay the board");
    board._Process(STEP);
    (IsWaiting(), Moving(board) > 0).ShouldBe((false, true));
    Finish(board).ShouldBeInRange(0.5f, 1.5f);
  });

  /// <summary>Forests, fields and algae don't just appear.</summary>
  [Test]
  public void TestWhatIsPlantedComesOutOfTheGround() {
    var state = NewState(farms: 1);
    var (wood, crop, bay) = (new Vector2I(3, 3), new Vector2I(3, 4), new Vector2I(3, 5));
    _grid.ModifyTile(wood, (ref Tile tile) => tile.Kind = TileKind.Forest);
    _grid.ModifyTile(crop, (ref Tile tile) => tile.Modifier = (int)FieldTileModifier.Crop);
    _grid.ModifyTile(bay, (ref Tile tile) => tile.Kind = TileKind.Water);
    state.ApplyUpdate(new GameUpdate {
      Players = [.. state.Players], Tiles = [.. ((Vector2I[])[wood, crop, bay]).Select(at => new TileUpdate { Index = _grid.GridPositionToIndex(at), Tile = _grid[at].Raw, Overlay = (byte)(at == bay ? TileOverlay.Algae : TileOverlay.None) })]
    });
    WithBoard(state, board => {
      var (sprouts, hammers) = (0, 0);
      board.OnSprout += () => sprouts++;
      board.OnHammer += () => hammers++;
      board.Sprout(wood);
      board._Process(STEP);
      // Two thirds of a second are enough to see it, and too short to wait for it.
      Finish(board).ShouldBeInRange(0.4f, 0.8f);
      board.Sprout(crop);
      Finish(board).ShouldBeInRange(0.4f, 0.8f);
      board.PutUp(crop, BuildingType.Algae).ShouldBeFalse("Nothing swims there");
      board.PutUp(bay, BuildingType.Algae).ShouldBeTrue();
      Finish(board).ShouldBeInRange(0.3f, 0.8f);
      (sprouts, hammers).ShouldBe((3, 0), "Nobody needs a hammer for algae");
    });
  }

  [Test]
  public void TestBellflowersOpenOneAfterTheOther() {
    var state = NewState(farms: 1, sensed: [new Grid(SIZE).GridPositionToIndex(new Vector2I(9, 9)), new Grid(SIZE).GridPositionToIndex(new Vector2I(9, 1))], known: at => at.X < 7);
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    try {
      var notes = new List<int>();
      board.OnBell += notes.Add;
      board.RenderFull(state);
      board.IsProcessing().ShouldBeTrue("Nobody has seen them yet");
      Finish(board).ShouldBeInRange(1.5f, 3.5f);
      notes.ShouldBe([0, 1, 2, 3, 4, 5, 6], "One ring of them is heard, however many there are");
      (Moving(board), board.IsProcessing()).ShouldBe((0, false));
    }
    finally { board.Free(); }
  }
}
