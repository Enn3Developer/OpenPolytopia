namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static Nodes;

/// <summary>A board with everything on it that there is, and what it does when nobody does anything.</summary>
public class BoardTest(Node testScene) : TestClass(testScene) {
  private void WithBoard(ClientGameState state, Action<BoardRenderer> test) {
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    try {
      board.RenderFull(state);
      test(board);
    }
    finally { board.QueueFree(); }
  }

  /// <summary>Every kind of land with everything that can stand on it, on roads and off them, and somebody on every other tile.</summary>
  private static HandLaid Everything() {
    var match = new HandLaid(TribeType.Elyrion)
      .Seat(TribeType.Elyrion, ["forest_magic", "climbing", "navigation", "roads", "aquatism"]).Seat(TribeType.Imperius, ["organization"])
      .City(new(1, 1), owner: 1, level: 3, isCapital: true, hasWall: true, troops: 3).City(new(3, 1), owner: 1, level: 2, troops: 1).City(new(5, 1), owner: 1, level: 2, isConnected: true)
      .City(new(7, 1), owner: 0).City(new(9, 1), owner: 2, level: 3, isCapital: true, hasWall: true, troops: 2).Bridge(new(10, 10), owner: 1);
    var kinds = new List<(TileKind Kind, int Building, int Modifier, bool HasRuin)>();
    void Add<TBuilding, TModifier>(TileKind kind) where TBuilding : struct, Enum where TModifier : struct, Enum {
      kinds.AddRange(Enum.GetValues<TBuilding>().Select(building => (kind, Convert.ToInt32(building), 0, false)));
      kinds.AddRange(Enum.GetValues<TModifier>().Where(modifier => Convert.ToInt32(modifier) > 0).Select(modifier => (kind, 0, Convert.ToInt32(modifier), false)));
      kinds.Add((kind, 0, 0, true));
    }
    Add<FieldTileBuilding, FieldTileModifier>(TileKind.Field);
    Add<ForestTileBuilding, ForestTileModifier>(TileKind.Forest);
    Add<MountainTileBuilding, MountainTileModifier>(TileKind.Mountain);
    Add<WaterTileBuilding, WaterTileModifier>(TileKind.Water);
    Add<OceanTileBuilding, OceanTileModifier>(TileKind.Ocean);
    kinds.Count.ShouldBeInRange(25, 8 * (int)HandLaid.SIZE);
    for (var i = 0; i < kinds.Count; i++) {
      var (at, tile) = (new Vector2I(i % 11, 3 + (i / 11)), kinds[i]);
      match.Land(at, tile.Kind, city: i % 5 == 4 ? 5 : 1, tile.Building, tile.Modifier, roads: i % 3 == 0 && tile.Kind is TileKind.Field or TileKind.Forest, tile.HasRuin,
        looksLike: (TribeType)(i % 16));
      if (i % 2 == 0) match.Unit(at, tile.Kind is TileKind.Water or TileKind.Ocean ? TroopType.Rammer : TroopType.Knight, player: (uint)(1 + (i % 4 / 2)), hp: 5, isVeteran: i % 3 == 0);
    }
    return match;
  }

  [Test]
  public void TestEverythingThatThereIs() {
    var state = Everything().For(1);
    WithBoard(state, board => {
      var units = Enumerable.Range(0, (int)HandLaid.CELLS).Count(i => state.Troops[(uint)i].IsValid());
      board.GetNode("Troops").GetChildCount().ShouldBe(units, "Everybody is there");
      All<MultiMeshInstance3D>(board).ShouldNotBeEmpty("What doesn't move is drawn all at once");
      foreach (var (kind, height) in ((TileKind, float)[])[
        (TileKind.Field, BoardSpace.LAND_TOP_Y), (TileKind.Forest, BoardSpace.LAND_TOP_Y), (TileKind.Mountain, BoardSpace.LAND_TOP_Y), (TileKind.Village, BoardSpace.LAND_TOP_Y),
        (TileKind.Water, BoardSpace.WATER_TOP_Y), (TileKind.Ocean, BoardSpace.OCEAN_TOP_Y)
      ]) {
        var at = Enumerable.Range(0, (int)HandLaid.CELLS).Select(i => state.Grid.IndexToGridPosition((uint)i)).First(tile => state.Grid[tile].Kind == kind);
        board.Sight.TryGetSurface(at, out var top).ShouldBeTrue();
        top.ShouldBe(height, $"{kind}");
      }
      board.Sight.TryGetSurface(new(-1, 0), out _).ShouldBeFalse();
      board.Sight.TryGetSurface(new(11, 11), out _).ShouldBeFalse();

      // The same again, tile by tile: nothing gets lost, and nothing is there twice.
      var before = board.Still();
      board.RefreshTiles(state, Enumerable.Range(0, (int)HandLaid.CELLS).Select(i => (uint)i));
      board.Still().ShouldBe(before);
      // Somebody plays: they look at everybody, and everybody fights.
      foreach (var at in Enumerable.Range(0, (int)HandLaid.CELLS).Select(i => state.Grid.IndexToGridPosition((uint)i)).Where(at => state.Troops[at].Player == 1)) {
        var targets = state.GetAttackableTargets(at);
        board.Markers.Show(state, at, state.GetReachableTiles(at), targets);
        board.Markers.Hover(at);
        board.Markers.Preview(state, targets.Count > 0 ? targets[0] : null);
        if (targets.Count > 0) board.Fights.Strike(at, targets[0].Position, damageToDefender: 6, damageToAttacker: 2, defenderKilled: false);
      }
      board._Process(0.016);
    });
  }

  /// <summary>Whatever glows, waves or turns is the business of the graphics card. A board where nothing happens costs the program nothing.</summary>
  [Test]
  public void TestAQuietBoardIsReallyQuiet() {
    var rider = new Vector2I(2, 4);
    var state = new HandLaid().Seat(TribeType.Imperius).Seat(TribeType.Bardur).City(new(2, 2), owner: 1, isCapital: true).City(new(9, 9), owner: 2, isCapital: true)
      .Unit(rider, TroopType.Rider).Unit(new(3, 4), TroopType.Warrior, player: 2).For(1);
    WithBoard(state, board => {
      board.IsProcessing().ShouldBeFalse();
      var targets = state.GetAttackableTargets(rider);
      targets.Count.ShouldBe(1);
      board.Markers.Show(state, rider, state.GetReachableTiles(rider), targets);
      board.Markers.Preview(state, targets[0]);
      board.Effects.Burst(rider, Colors.Gold, 8);
      All<MeshInstance3D>(board.GetNode("Highlights")).ShouldContain(mark => mark.MaterialOverride is ShaderMaterial);
      board.IsProcessing().ShouldBeFalse("Not for some marks, either");
    });
  }

  [Test]
  public void TestEveryCityHasItsName() {
    var state = new HandLaid(TribeType.Elyrion).Seat(TribeType.Elyrion).City(new(2, 2), owner: 1, isCapital: true).City(new(5, 2), owner: 1).City(new(8, 2), owner: 0).For(1);
    WithBoard(state, board => board.Badges.Signs.Select(sign => sign.Badge.Name)
      .ShouldBe([CityNames.NameFor(TribeType.Elyrion, 1, HandLaid.ID), CityNames.NameFor(TribeType.Elyrion, 2, HandLaid.ID)], ignoreOrder: true, "A village has none"));
  }

  [Test]
  public void TestABoardThatIsGoneHasForgottenEverything() {
    var home = new Vector2I(2, 2);
    WithBoard(new HandLaid().Seat(TribeType.Imperius).City(home, owner: 1, isCapital: true).For(1), board => {
      board.Sight.TryGetSurface(home, out _).ShouldBeTrue();
      TestScene.RemoveChild(board);
      board.Sight.TryGetSurface(home, out _).ShouldBeFalse();
    });
  }
}
