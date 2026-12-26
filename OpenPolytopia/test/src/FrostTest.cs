namespace OpenPolytopia;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>What Polaris do to a board, as somebody who sits at the table sees it: frost, sleds, and a bank that counts tiles.</summary>
public class FrostTest(Node testScene) : TestClass(testScene) {
  private const int SIZE = 9;
  private const uint ME = 1, ENEMY = 2;
  private const float LAND = 0.25f;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  private static readonly Vector2I _village = new(4, 4), _wood = new(3, 3), _guard = new(5, 4), _bank = new(1, 1);

  private readonly Grid _grid = new(SIZE);
  private readonly byte[] _overlays = new byte[SIZE * SIZE];
  private ClientGameState _state = null!;

  private uint IndexOf(Vector2I at) => _grid.GridPositionToIndex(at);
  private static IEnumerable<Vector2I> Around(Vector2I middle) => Compass.Points.Select(way => middle + way);

  /// <summary>Warm land and warm water around a village, with a guard next to it.</summary>
  private ClientGameState NewState(params (Vector2I At, TroopType Type)[] units) {
    Array.Clear(_overlays);
    for (var i = 0u; i < SIZE * SIZE; i++) _grid[i] = new Tile(_grid.IndexToGridPosition(i).Y >= 5 ? TileKind.Water : TileKind.Field) { Biome = TribeType.Kickoo };
    _grid[_wood] = new Tile(TileKind.Forest) { Biome = TribeType.Kickoo, Modifier = (int)ForestTileModifier.Animal };
    var village = new Tile(TileKind.Village) { Biome = TribeType.Kickoo, City = 1 };
    village.SetCustomData(new CityData());
    _grid[_village] = village;
    return Load(units);
  }

  private ClientGameState Load(params (Vector2I At, TroopType Type)[] units) {
    var troops = new TroopManager(SIZE);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    foreach (var (at, type) in units) troops.SpawnTroop(at, ME, 0, type);
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 9, WorldSize = SIZE, Turn = 3, CurrentPlayer = ME, TileOverlays = [.. _overlays],
      Tiles = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => _grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => troops[(uint)i].Raw)],
      Players = [
        new() { PlayerId = ME, AccountId = 101, Name = "Alice", Alive = true, Tribe = (uint)TribeType.Polaris, Stars = 50, ResearchedTechs = ["frostwork", "trade"] },
        new() { PlayerId = ENEMY, AccountId = 102, Name = "Bob", Alive = true, Tribe = (uint)TribeType.Bardur },
      ],
    }, 101);
    return state;
  }

  /// <summary>What the server says when some tiles freeze.</summary>
  private GameUpdate Freeze(IEnumerable<Vector2I> tiles, params (Vector2I At, uint Troop)[] units) {
    var update = new GameUpdate { Players = [.. _state.Players] };
    foreach (var at in tiles.Concat(units.Select(unit => unit.At)).Distinct()) {
      var isWater = TroopMovement.IsWater(_grid[at]);
      if (tiles.Contains(at)) {
        _grid.ModifyTile(at, (ref Tile t) => t.Biome = isWater ? t.Biome : TribeType.Polaris);
        if (isWater) _overlays[IndexOf(at)] = (byte)TileOverlay.Ice;
      }
      var unit = units.FirstOrDefault(unit => unit.At == at);
      update.Tiles.Add(new TileUpdate { Index = IndexOf(at), Tile = _grid[at].Raw, Overlay = _overlays[IndexOf(at)], Troop = unit.At == at ? unit.Troop : _state.Troops[at].Raw });
    }
    return update;
  }

  private BoardRenderer NewBoard() {
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    board.RenderFull(_state);
    return board;
  }

  private static T Field<T>(object of, string name) => (T)of.GetType().GetField(name, ANY)!.GetValue(of)!;
  private static bool IsMoving(BoardRenderer board) => Field<IDictionary>(board, "_shivering").Count > 0;
  private static float HeightOf(BoardRenderer board, Vector2I at) => board.GetNode<Node3D>($"Troops/U_{at.X}_{at.Y}").Position.Y;

  private static List<string> Drawn(BoardRenderer board, params string[] batchers) {
    var all = new List<string>();
    foreach (var batcher in batchers) {
      foreach (DictionaryEntry entry in Field<IDictionary>(Field<object>(board, batcher), "_batches")) {
        var (mesh, _, _) = ((Mesh, Material, bool))entry.Key;
        var (count, data) = (Field<int>(entry.Value!, "Count"), Field<float[]>(entry.Value!, "Data"));
        for (var i = 0; i < count; i++) all.Add($"{mesh.ResourcePath} {string.Join(' ', data.Skip(i * 16).Take(16).Select(f => f.ToString("0.000")))}");
      }
    }
    all.Sort(StringComparer.Ordinal);
    return all;
  }

  private static int Count(BoardRenderer board, string model) => Drawn(board, "_scenery", "_moving").Count(line => line.Contains(model, StringComparison.Ordinal));

  /// <summary>Lets it go on until nothing shivers any more. Returns how much of a model there was after every step.</summary>
  private static List<int> Watch(BoardRenderer board, string model, Action? step = null) {
    var seen = new List<int>();
    for (var time = 0; time < 80 && IsMoving(board); time++) {
      step?.Invoke();
      board._Process(0.05);
      seen.Add(Count(board, model));
    }
    IsMoving(board).ShouldBeFalse("It ends");
    return seen;
  }

  [Test]
  public void TestFrostGetsToOneTileAfterTheOther() {
    _state = NewState((_guard, TroopType.Warrior), (_village, TroopType.Warrior));
    var board = NewBoard();
    try {
      var (story, crackles) = (new MatchStory(_state, board) { Silent = true }, 0);
      board.OnFrost += () => crackles++;
      var land = Around(_village).ToList();
      var trees = Count(board, "trees/kickoo");
      foreach (var at in land.Append(_village)) _grid.ModifyTile(at, (ref Tile t) => (t.Owner, t.City) = ((int)ME, 1));
      var city = _grid[_village];
      (city.Biome, city.Modifier) = (TribeType.Polaris, (int)VillageTileModifier.City);
      city.SetCustomData(new CityData { Owner = (int)ME, Level = 1 });
      _grid[_village] = city;
      var update = Freeze(land);
      update.Tiles.Add(new TileUpdate { Index = IndexOf(_village), Tile = city.Raw, Troop = _state.Troops[_village].Raw });
      story.Tell(new CityCapturedPacket { GameId = 9, PlayerId = ME, Position = _village, Update = update });

      // The rules are done with it. Whoever is looking still sees what was there.
      land.ShouldAllBe(at => Construction.IsFrozen(_state, at));
      (Count(board, "terrain/ice"), Count(board, "trees/polaris"), Count(board, "trees/kickoo")).ShouldBe((0, 0, trees));
      Count(board, "cities/polaris").ShouldBeGreaterThan(0, "The city is theirs right away");

      var highest = 0f;
      var ice = Watch(board, "terrain/ice", () => {
        (Count(board, "terrain/land_") + Count(board, "terrain/water.glb")).ShouldBe(SIZE * SIZE, "Nothing is ever missing");
        highest = Mathf.Max(highest, HeightOf(board, _guard));
      });
      ice.Zip(ice.Skip(1)).ShouldAllBe(pair => pair.Second >= pair.First);
      (ice[0], ice[^1]).ShouldBe((0, 3));
      ice.Distinct().Count().ShouldBeGreaterThan(2, "Not all of it at once");
      crackles.ShouldBeInRange(2, 5, "One can hear it, and that's enough");
      highest.ShouldBeGreaterThan(LAND + 0.03f, "A tile that jumps takes whoever stands there along");
      // Exactly where it was, and not almost.
      var place = board.GetNode<Node3D>($"Troops/U_{_guard.X}_{_guard.Y}").Transform;
      (place.Basis, place.Origin).ShouldBe((Basis.Identity, new Vector3(_guard.X, LAND, _guard.Y)));

      // From here on it's as if it had always been like that.
      Drawn(board, "_moving").ShouldBeEmpty();
      var fresh = NewBoard();
      try { Drawn(board, "_scenery").ShouldBe(Drawn(fresh, "_scenery")); }
      finally { fresh.Free(); }
    }
    finally { board.Free(); }
  }

  [Test]
  public void TestWhoeverBringsTheColdGetsThereFirst() {
    var (from, to) = (new Vector2I(6, 3), new Vector2I(6, 4));
    // How long it takes until the frost gets to three tiles, when somebody walks there with it and when nobody does.
    List<double> Waits(bool isBrought) {
      _state = NewState((from, TroopType.Mooni));
      var board = NewBoard();
      try {
        var story = new MatchStory(_state, board) { Silent = true };
        var mooni = _state.Troops[from].Raw;
        var sea = Around(to).Where(at => TroopMovement.IsWater(_grid[at]));
        story.Tell(isBrought
          ? new TroopMovedPacket { GameId = 9, PlayerId = ME, From = from, To = to, Update = Freeze(sea, (from, 0u), (to, mooni)) }
          : new LandChangedPacket { GameId = 9, Update = Freeze(sea) });
        var waits = Field<IDictionary>(board, "_shivering").Values.Cast<object>().Select(tile => (double)tile.GetType().GetProperty("Start")!.GetValue(tile)! - Field<double>(board, "_clock")).Order().ToList();
        Watch(board, "terrain/ice")[^1].ShouldBe(3);
        return waits;
      }
      finally { board.Free(); }
    }
    var hop = (float)typeof(BoardRenderer).GetField("HOP_TIME", ANY | BindingFlags.Static)!.GetRawConstantValue()!;
    foreach (var (alone, brought) in Waits(isBrought: false).Zip(Waits(isBrought: true))) (brought - alone).ShouldBe(hop, 0.0001);
  }

  /// <summary>The ground still shakes where somebody is going who brings more of the cold. Whenever they get there, they stand upright.</summary>
  [Test]
  public void TestNobodyStaysCrooked() {
    var (from, to) = (new Vector2I(6, 3), new Vector2I(6, 4));
    for (var wait = 0; wait < 12; wait++) {
      _state = NewState((from, TroopType.Mooni));
      var board = NewBoard();
      try {
        var story = new MatchStory(_state, board) { Silent = true };
        story.Tell(new LandChangedPacket { GameId = 9, Update = Freeze([to]) });
        for (var i = 0; i < 80 && !Field<IDictionary>(board, "_shivering").Values.Cast<object>().Any(tile => (bool)tile.GetType().GetProperty("IsFrozen")!.GetValue(tile)!); i++) board._Process(0.05);
        board._Process(0.05 * wait);

        var others = TestScene.GetTree().GetProcessedTweens();
        var sea = Around(to).Where(at => TroopMovement.IsWater(_grid[at]));
        story.Tell(new TroopMovedPacket { GameId = 9, PlayerId = ME, From = from, To = to, Update = Freeze(sea, (from, 0u), (to, _state.Troops[from].Raw)) });
        // The first tile is done while it's on its way, and it gets there before the others are.
        board._Process(0.6);
        foreach (var walk in TestScene.GetTree().GetProcessedTweens().Except(others).Where(walk => walk.IsValid())) walk.CustomStep(5);
        Watch(board, "terrain/ice");
        board.GetNode<Node3D>($"Troops/U_{to.X}_{to.Y}").Basis.ShouldBe(Basis.Identity, $"{wait} steps after the frost");
      }
      finally { board.Free(); }
    }
  }

  /// <summary>What the server says when the ice on some tiles is gone, with everything on it.</summary>
  private GameUpdate Melt(IReadOnlyCollection<Vector2I> tiles) {
    foreach (var at in tiles) {
      _overlays[IndexOf(at)] = 0;
      _grid.ModifyTile(at, (ref Tile t) => t.Building = 0);
    }
    return new GameUpdate { Players = [.. _state.Players], Tiles = [.. tiles.Select(at => new TileUpdate { Index = IndexOf(at), Tile = _grid[at].Raw, Troop = _state.Troops[at].Raw })] };
  }

  /// <summary>
  /// Somebody breaks the ice around them. Every sheet looks whole until the cracks get there, and what stands on it isn't gone before it has gone
  /// down. In the replays of old matches it was only a single one, and nobody jumped.
  /// </summary>
  [Test]
  public void TestTheIceBreaksAllAroundAUnit() {
    var (unit, bank, old, far) = (new Vector2I(4, 6), new Vector2I(5, 7), new Vector2I(1, 7), new Vector2I(7, 7));
    _state = NewState();
    var ring = Around(unit).ToList();
    foreach (var at in (Vector2I[])[.. ring, unit, old, far]) _overlays[IndexOf(at)] = (byte)TileOverlay.Ice;
    _grid.ModifyTile(bank, (ref Tile t) => {
      (t.Owner, t.Building) = ((int)ENEMY, (int)WaterTileBuilding.Other);
      t.SetCustomData(new SiteData { Building = BuildingType.IceBank });
    });
    _state = Load((unit, TroopType.Warrior));
    var board = NewBoard();
    try {
      var (story, cracks) = (new MatchStory(_state, board) { Silent = true }, 0);
      board.OnCrack += () => cracks++;
      List<Node> Effects() => [.. Field<Node3D>(board, "_effectsRoot").GetChildren().Where(thing => !thing.IsQueuedForDeletion())];
      // A whole one, and the five pieces that it's going to be.
      List<Node> Sheets() => [.. Effects().Where(thing => thing.GetChildCount() == 6)];
      void Later() {
        foreach (var tween in TestScene.GetTree().GetProcessedTweens()) tween.CustomStep(4.0);
      }

      story.Tell(new TileActionAppliedPacket { GameId = 9, PlayerId = ME, Position = unit, Action = (uint)TileActionKind.BreakIce, Update = Melt(ring) });
      ring.ShouldAllBe(at => _state.GetOverlay(at) == TileOverlay.None);
      _state.GetOverlay(unit).ShouldBe(TileOverlay.Ice);
      (Sheets().Count, Effects().Count, cracks).ShouldBe((ring.Count, ring.Count + 1, 0), "Eight sheets and a bank, and nobody has landed yet");
      Sheets().ShouldAllBe(sheet => sheet.GetChildren().Cast<Node3D>().Count(part => part.Visible) == 1);
      Later();
      cracks.ShouldBe(1);
      Later();
      Effects().ShouldBeEmpty();

      story.Tell(new TileActionAppliedPacket { GameId = 9, PlayerId = ME, Position = old, Action = (uint)TileActionKind.BreakIce, Update = Melt([old]) });
      Sheets().Count.ShouldBe(1);
      story.Tell(new LandChangedPacket { GameId = 9, Update = Melt([far]) });
      Sheets().Count.ShouldBe(2, "It can be seen even if nobody can see who has done it");
    }
    finally { board.Free(); }
  }

  /// <summary>Frost was on its way to a tile, and then the water came: it can't be in both places.</summary>
  [Test]
  public void TestWaterIsQuickerThanFrost() {
    _state = NewState();
    var board = NewBoard();
    try {
      var (story, meadow) = (new MatchStory(_state, board) { Silent = true }, new Vector2I(2, 2));
      story.Tell(new LandChangedPacket { GameId = 9, Update = Freeze([meadow]) });
      Field<IDictionary>(board, "_shivering").Contains(IndexOf(meadow)).ShouldBeTrue();
      _overlays[IndexOf(meadow)] = (byte)TileOverlay.Flooded;
      story.Tell(new LandChangedPacket { GameId = 9, Update = new GameUpdate { Players = [.. _state.Players], Tiles = [new TileUpdate { Index = IndexOf(meadow), Tile = _grid[meadow].Raw, Overlay = _overlays[IndexOf(meadow)] }] } });
      (Field<IDictionary>(board, "_shivering").Contains(IndexOf(meadow)), Field<IDictionary>(board, "_diving").Contains(IndexOf(meadow))).ShouldBe((false, true));
    }
    finally { board.Free(); }
  }

  [Test]
  public void TestWhoeverIsInAHurryDoesNotWaitForTheFrost() {
    _state = NewState();
    var board = NewBoard();
    try {
      board.Pace = 16f;
      new MatchStory(_state, board) { Silent = true }.Tell(new LandChangedPacket { GameId = 9, Update = Freeze(Around(_village)) });
      (IsMoving(board), Count(board, "terrain/ice")).ShouldBe((false, 3));
    }
    finally { board.Free(); }
  }

  /// <summary>Goods go by boat as far as there is water, and on a sled from there on: one can see where they go in both places.</summary>
  [Test]
  public void TestSledsCrossTheIce() {
    NewState();
    var (home, town) = (new Vector2I(1, 5), new Vector2I(7, 5));
    foreach (var (at, city) in new[] { (home, 1), (town, 2) }) {
      _grid.ModifyTile(at, (ref Tile t) => (t.Building, t.Owner, t.City) = ((int)WaterTileBuilding.Outpost, (int)ME, city));
      var place = new Tile(TileKind.Village) { Biome = TribeType.Polaris, Owner = (int)ME, City = city, Modifier = (int)VillageTileModifier.City };
      place.SetCustomData(new CityData { Owner = (int)ME, Level = 2, Capital = city == 1 });
      _grid[at + Vector2I.Up] = place;
    }
    _grid.ModifyTile(_village, (ref Tile t) => t = new Tile(TileKind.Field));
    // Frozen at both ends, and open in the middle.
    foreach (var x in (int[])[1, 2, 3, 6, 7]) _overlays[IndexOf(new Vector2I(x, 5))] = (byte)TileOverlay.Ice;
    _state = Load();
    var board = NewBoard();
    try {
      var (_, route) = _state.TradeRoutes.ShouldHaveSingleItem();
      route.Tiles.Count.ShouldBe(7);
      (Count(board, "terrain/sled_trail_") > 6, Count(board, "terrain/route") > 6).ShouldBe((true, true));
      var others = TestScene.GetTree().GetProcessedTweens();
      board.AnimateTrade(route, Colors.Blue);
      var voyage = TestScene.GetTree().GetProcessedTweens().Except(others).ShouldHaveSingleItem();
      var merchant = board.GetNode("Effects").GetChildren().OfType<Node3D>().Last();
      var seen = new HashSet<(bool Boat, bool Sled)>();
      for (var i = 0; i < 60 && !merchant.IsQueuedForDeletion(); i++) {
        voyage.CustomStep(0.05);
        if (merchant.Visible) seen.Add((merchant.GetChild<Node3D>(0).Visible, merchant.GetChild<Node3D>(1).Visible));
      }
      seen.ShouldBe([(false, true), (true, false)], ignoreOrder: true);
    }
    finally { board.Free(); }
  }

  /// <summary>What the card of an ice bank says when there are so many frozen tiles in its books.</summary>
  private (string Card, string Hover) ReadBank(uint owner, uint books, bool isGoing = false) {
    NewState();
    var bank = new Tile(TileKind.Field) { Biome = TribeType.Kickoo, Owner = (int)owner, City = 1, Building = (int)FieldTileBuilding.Other };
    bank.SetCustomData(new SiteData { Building = BuildingType.IceBank, Frozen = books, IsDecaying = isGoing });
    _grid[_bank] = bank;
    _state = Load();
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try {
      static IEnumerable<Label> Labels(Node node) => node.GetChildren().SelectMany(child => (child is Label label ? [label] : Enumerable.Empty<Label>()).Concat(Labels(child)));
      hud.RefreshState(_state, _bank, ground: true);
      var card = string.Join(" | ", Labels(Field<Control>(hud, "_selection")).Where(label => label.Text.Length > 0 && label.IsVisibleInTree()).Select(label => label.Text));
      hud.RefreshState(_state, null, _bank);
      return (card, $"{Field<Label>(hud, "_hoverTitle").Text}: {Field<Label>(hud, "_hoverNote").Text}");
    }
    finally { hud.Free(); }
  }

  [Test]
  public void TestAnIceBankSaysWhatIsMissing() {
    // Three numbers, and not a word more than that.
    ReadBank(ME, 33).ShouldBe(("Ice Bank | Level 1 | 13/20 | +2", "Ice Bank: Level 1"));
    ReadBank(ME, 40).ShouldBe(("Ice Bank | Level 2 | 0/20 | +4", "Ice Bank: Level 2"));
    ReadBank(ME, 640).ShouldBe(("Ice Bank | Level 30 | +60", "Ice Bank: Level 30"), "There is no next level");
    // The books of the others are closed.
    ReadBank(ENEMY, 0).Card.ShouldNotContain("/20");
    ReadBank(ME, 33, isGoing: true).Card.ShouldBe("Ice Bank | Gone at the end of the turn | Level 1 | 13/20 | +2");
  }

  [Test]
  public void TestEverybodyHearsWhenABankGetsBigger() {
    ReadBank(ME, 39);
    var board = NewBoard();
    try {
      var news = new List<string>();
      var story = new MatchStory(_state, board) { Silent = true };
      story.OnNews += (line, _, _) => news.Add(line);
      void Write(uint books, uint owner = ME) {
        _grid.ModifyTile(_bank, (ref Tile t) => {
          t.Owner = (int)owner;
          t.SetCustomData(new SiteData { Building = BuildingType.IceBank, Frozen = books });
        });
        story.Tell(new LandChangedPacket { GameId = 9, Update = new GameUpdate { Players = [.. _state.Players], Tiles = [new TileUpdate { Index = IndexOf(_bank), Tile = _grid[_bank].Raw }] } });
      }
      foreach (var books in (uint[])[40, 41, 38]) Write(books);
      news.ShouldBe(["Your ice bank reached level 2: +4 coins every turn"]);
      // Somebody takes it away, and gives it back: its books are closed in between, and it's as big as it was.
      Write(0, ENEMY);
      Write(60);
      news.Count.ShouldBe(1, "It hasn't grown, one can only read again how big it is");
    }
    finally { board.Free(); }
  }
}
