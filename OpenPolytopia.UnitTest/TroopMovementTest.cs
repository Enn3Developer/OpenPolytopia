namespace OpenPolytopia;

using System.Collections.Generic;
using Common;
using Godot;
using Shouldly;
using static GameTestFixture;

public class TroopMovementTest {
  private readonly TroopManager _troops = new(10);

  public TroopMovementTest() => _troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());

  private HashSet<Vector2I> Reachable(Grid grid, Vector2I pos, bool canClimb = false) =>
    new TroopMovement(_troops, grid).ReachableTiles(pos, new() { CanClimb = canClimb });

  private static Grid GridWith(TileKind kind, params Vector2I[] positions) {
    var grid = new Grid(10);
    foreach (var p in positions) {
      grid.ModifyTile(p, (ref Tile t) => t.Kind = kind);
    }
    return grid;
  }

  [Fact]
  public void TestStepsStayOnTheBoardAndOnFreeTiles() {
    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    Reachable(new Grid(10), P(0, 0)).Count.ShouldBe(3);

    _troops.SpawnTroop(P(5, 0), 1, 1, TroopType.Warrior);
    _troops.SpawnTroop(P(6, 0), 1, 1, TroopType.Warrior);
    var reachable = Reachable(new Grid(10), P(5, 0));
    reachable.Count.ShouldBe(4);
    reachable.ShouldNotContain(P(6, 0));
    reachable.ShouldNotContain(P(5, 0));
  }

  [Fact]
  public void TestUnitsPassThroughFriendsButNotEnemies() {
    var corridor = new Grid(10);
    for (var x = 0; x < 10; x++) corridor.ModifyTile(P(x, 1), (ref Tile t) => t.Kind = TileKind.Water);
    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Rider);
    _troops.SpawnTroop(P(1, 0), 1, 1, TroopType.Warrior);
    var past = Reachable(corridor, P(0, 0));
    (past.Contains(P(1, 0)), past.Contains(P(2, 0))).ShouldBe((false, true));

    _troops.ModifyTroop(P(1, 0), (ref TroopData t) => t.Player = 2);
    Reachable(corridor, P(0, 0)).ShouldBeEmpty();
    new TroopMovement(_troops, corridor).ReachableTiles(P(0, 0), new() { AreAllies = (_, _) => true })
      .ShouldContain(P(2, 0));
  }

  [Fact]
  public void TestUnknownTilesAndHiddenEnemies() {
    _troops.SpawnTroop(P(4, 4), 1, 1, TroopType.Rider);
    _troops.SpawnTroop(P(6, 4), 2, 1, TroopType.Cloak);
    var grid = new Grid(10);
    var movement = new TroopMovement(_troops, grid);

    var known = movement.ReachableTiles(P(4, 4), new() { IsExplored = index => index % 10 <= 5 });
    known.ShouldContain(P(5, 4));
    known.ShouldNotContain(P(6, 3));

    // Nobody plans around a cloak that nobody sees: it doesn't hold the rider and its tile looks free.
    movement.ReachableTiles(P(4, 4)).ShouldNotContain(P(6, 3));
    var fooled = movement.ReachableTiles(P(4, 4), new() { IsHidden = index => index == 46 });
    fooled.ShouldContain(P(6, 3));
    fooled.ShouldContain(P(6, 4));
  }

  [Fact]
  public void TestAnyStepIsFineWithSomeMovementLeft() {
    // Half a point is left after the road: enough for one more step on any ground.
    var grid = new Grid(10);
    grid.ModifyTile(P(0, 0), (ref Tile t) => t.Roads = true);
    grid.ModifyTile(P(1, 0), (ref Tile t) => t.Roads = true);
    grid.ModifyTile(P(2, 1), (ref Tile t) => t.Kind = TileKind.Forest);
    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    var reachable = Reachable(grid, P(0, 0));
    reachable.ShouldContain(P(2, 0));
    reachable.ShouldContain(P(2, 1));
    reachable.ShouldNotContain(P(3, 0));
  }

  [Fact]
  public void TestForestOnlyLetsThroughWhoFollowsTheRoad() {
    var grid = new Grid(10);
    for (var x = 0; x < 10; x++) grid.ModifyTile(P(x, 2), (ref Tile t) => t.Kind = TileKind.Water);
    for (var x = 1; x < 4; x++) grid.ModifyTile(P(x, 0), (ref Tile t) => t.Roads = true);
    grid.ModifyTile(P(2, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(2, 1), (ref Tile t) => t.Kind = TileKind.Water);

    _troops.SpawnTroop(P(1, 0), 1, 1, TroopType.Rider);
    Reachable(grid, P(1, 0)).ShouldContain(P(4, 0));
    _troops.DeleteTroop(P(1, 0));

    // Coming in from the side the trees are still in the way.
    grid.ModifyTile(P(1, 0), (ref Tile t) => t.Roads = false);
    _troops.SpawnTroop(P(1, 1), 1, 1, TroopType.Rider);
    var fromTheSide = Reachable(grid, P(1, 1));
    (fromTheSide.Contains(P(2, 0)), fromTheSide.Contains(P(3, 0))).ShouldBe((true, false));
  }

  [Fact]
  public void TestVillagesCountAsRoadsAndSkatersLoveIce() {
    var grid = new Grid(10);
    grid.ModifyTile(P(1, 0), (ref Tile t) => t.Kind = TileKind.Village);
    grid.ModifyTile(P(0, 0), (ref Tile t) => t.Roads = true);
    grid.ModifyTile(P(2, 0), (ref Tile t) => t.Roads = true);
    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    Reachable(grid, P(0, 0)).ShouldContain(P(2, 0));
    _troops.DeleteTroop(P(0, 0));

    var lake = new Grid(10);
    var overlays = new byte[100];
    for (var i = 0u; i < 100; i++) {
      lake.ModifyTile(i, (ref Tile t) => t.Kind = TileKind.Water);
      overlays[i] = (byte)TileOverlay.Ice;
    }
    for (var x = 0; x < 10; x++) {
      lake.ModifyTile(P(x, 6), (ref Tile t) => t.Kind = TileKind.Field);
      lake.ModifyTile(P(x, 7), (ref Tile t) => t.Kind = TileKind.Field);
    }
    _troops.SpawnTroop(P(5, 5), 1, 1, TroopType.Mooni);
    var onIce = new TroopMovement(_troops, lake).ReachableTiles(P(5, 5), new() { TileOverlays = overlays });
    onIce.ShouldContain(P(7, 5));
    onIce.ShouldNotContain(P(8, 5));
    // Land is no place for skates: one tile and that's it.
    onIce.ShouldContain(P(5, 6));
    onIce.ShouldNotContain(P(5, 7));
  }

  [Fact]
  public void TestStatusesAndTailsChangeMovement() {
    TroopMovement.PointsOf(_troops[TroopType.Rider], TroopStatusFlags.None).ShouldBe(2u);
    TroopMovement.PointsOf(_troops[TroopType.Rider], TroopStatusFlags.Boosted).ShouldBe(3u);
    TroopMovement.PointsOf(_troops[TroopType.Rider], TroopStatusFlags.Poisoned).ShouldBe(1u);
    TroopMovement.PointsOf(_troops[TroopType.Warrior], TroopStatusFlags.Poisoned).ShouldBe(1u);
    TroopMovement.PointsOf(_troops[TroopType.Centipede], TroopStatusFlags.None, tail: 2).ShouldBe(1u);
    TroopMovement.PointsOf(_troops[TroopType.InsectEgg], TroopStatusFlags.Boosted).ShouldBe(0u);
  }

  [Fact]
  public void TestObstaclesAndTerrainRules() {
    void CheckPair(Grid g, Vector2I a, bool expA, Vector2I b, bool expB) {
      var r = Reachable(g, P(0, 0));
      (r.Contains(a), r.Contains(b)).ShouldBe((expA, expB));
    }

    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Rider);
    _troops.SpawnTroop(P(2, 0), 2, 1, TroopType.Warrior);
    CheckPair(new Grid(10), P(1, 0), true, P(2, 1), false);
    _troops.DeleteTroop(P(2, 0));

    var forestGrid = GridWith(TileKind.Water, P(1, 1));
    forestGrid.ModifyTile(P(1, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    CheckPair(forestGrid, P(1, 0), true, P(2, 0), false);

    CheckPair(GridWith(TileKind.Water, P(1, 0), P(1, 1)), P(1, 0), false, P(2, 0), false);
    _troops.DeleteTroop(P(0, 0));

    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    var mtnGrid = GridWith(TileKind.Mountain, P(1, 0));
    (Reachable(mtnGrid, P(0, 0)).Contains(P(1, 0)), Reachable(mtnGrid, P(0, 0), canClimb: true).Contains(P(1, 0))).ShouldBe((false, true));

    var roadGrid = new Grid(10);
    roadGrid.ModifyTile(P(1, 0), (ref Tile t) => t.Roads = true);
    CheckPair(roadGrid, P(1, 0), true, P(2, 0), false);
    roadGrid.ModifyTile(P(0, 0), (ref Tile t) => t.Roads = true);
    roadGrid.ModifyTile(P(2, 0), (ref Tile t) => t.Roads = true);
    Reachable(roadGrid, P(0, 0)).ShouldContain(P(2, 0));

    _troops.SpawnTroop(P(5, 5), 1, 1, TroopType.Scout);
    Reachable(GridWith(TileKind.Water, P(5, 5)), P(5, 5)).ShouldBeEmpty();
    _troops.DeleteTroop(P(5, 5));

    var bridgeGrid = new Grid(10);
    bridgeGrid.ModifyTile(P(5, 5), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Roads = true;
      t.SetCustomData(new BridgeData { Direction = BridgeDirection.Horizontal });
    });
    _troops.SpawnTroop(P(4, 5), 1, 1, TroopType.Warrior);
    _troops.SpawnTroop(P(5, 4), 1, 1, TroopType.Warrior);
    (Reachable(bridgeGrid, P(4, 5)).Contains(P(5, 5)), Reachable(bridgeGrid, P(5, 4)).Contains(P(5, 5))).ShouldBe((true, false));

    // Ships go under it whichever way it runs.
    bridgeGrid.ModifyTile(P(5, 3), (ref Tile t) => t.Kind = TileKind.Water);
    bridgeGrid.ModifyTile(P(5, 4), (ref Tile t) => t.Kind = TileKind.Water);
    _troops.DeleteTroop(P(5, 4));
    _troops.SpawnTroop(P(5, 4), 1, 1, TroopType.Rammer);
    Reachable(bridgeGrid, P(5, 4)).ShouldContain(P(5, 5));
  }

  [Fact]
  public void TestPortsAndNavalMovementRules() {
    var portGrid = new Grid(10);
    portGrid.ModifyTile(P(1, 0), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 1;
    });
    portGrid.ModifyTile(P(2, 0), (ref Tile t) => t.Kind = TileKind.Water);
    portGrid.ModifyTile(P(0, 1), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 2;
    });
    portGrid.ModifyTile(P(1, 1), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 0;
    });

    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Rider);
    var mv = new TroopMovement(_troops, portGrid);
    mv.ReachableTiles(P(0, 0)).ShouldNotContain(P(1, 0));

    var embarkReach = mv.ReachableTiles(P(0, 0), new() { CanEmbark = true });
    embarkReach.ShouldContain(P(1, 0));
    embarkReach.ShouldNotContain(P(2, 0));
    embarkReach.ShouldNotContain(P(0, 1));
    embarkReach.ShouldNotContain(P(1, 1));
    _troops.DeleteTroop(P(0, 0));

    var seaGrid = new Grid(10);
    seaGrid.ModifyTile(P(5, 5), (ref Tile t) => t.Kind = TileKind.Water);
    seaGrid.ModifyTile(P(6, 5), (ref Tile t) => t.Kind = TileKind.Ocean);
    seaGrid.ModifyTile(P(4, 5), (ref Tile t) => t.Kind = TileKind.Water);
    seaGrid.ModifyTile(P(5, 4), (ref Tile t) => t.Kind = TileKind.Mountain);

    _troops.SpawnTroop(P(5, 5), 1, 1, TroopType.Scout);
    var seaMv = new TroopMovement(_troops, seaGrid);

    var coastal = seaMv.ReachableTiles(P(5, 5), new() { CanSail = false, CanDisembark = true });
    coastal.ShouldContain(P(4, 5));
    coastal.ShouldNotContain(P(6, 5));
    coastal.ShouldContain(P(5, 6));
    coastal.ShouldNotContain(P(5, 7));
    coastal.ShouldNotContain(P(5, 4));

    var sailing = seaMv.ReachableTiles(P(5, 5), new() { CanClimb = true, CanDisembark = true });
    sailing.ShouldContain(P(6, 5));
    sailing.ShouldContain(P(5, 4));
    _troops.DeleteTroop(P(5, 5));

    // A shark has nobody to put ashore; it only comes out of the water for a village.
    seaGrid.ModifyTile(P(6, 6), (ref Tile t) => t.Kind = TileKind.Village);
    _troops.SpawnTroop(P(5, 5), 1, 1, TroopType.Shark);
    var sharkReach = seaMv.ReachableTiles(P(5, 5), new() { CanClimb = true, CanDisembark = true });
    sharkReach.ShouldContain(P(4, 5));
    sharkReach.ShouldNotContain(P(5, 6));
    sharkReach.ShouldContain(P(6, 6));
    _troops.DeleteTroop(P(5, 5));
  }

  [Fact]
  public void TestRoadBoostThroughForestAndFromCity() {
    var grid = new Grid(10);
    for (var x = 0; x <= 6; x++) {
      grid.ModifyTile(P(x, 0), (ref Tile t) => t.Roads = true);
    }
    grid.ModifyTile(P(1, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    grid.ModifyTile(P(3, 0), (ref Tile t) => t.Kind = TileKind.Forest);

    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    var warriorReach = Reachable(grid, P(0, 0));
    warriorReach.ShouldContain(P(2, 0));
    warriorReach.ShouldNotContain(P(3, 0));
    _troops.DeleteTroop(P(0, 0));

    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Rider);
    var riderReach = Reachable(grid, P(0, 0));
    riderReach.ShouldContain(P(4, 0));
    riderReach.ShouldNotContain(P(5, 0));
    _troops.DeleteTroop(P(0, 0));

    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Knight);
    var knightReach = Reachable(grid, P(0, 0));
    knightReach.ShouldContain(P(6, 0));
    knightReach.ShouldNotContain(P(7, 0));
    _troops.DeleteTroop(P(0, 0));

    var cityGrid = new Grid(10);
    cityGrid.ModifyTile(P(0, 0), (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
    });
    cityGrid.ModifyTile(P(1, 0), (ref Tile t) => t.Roads = true);
    cityGrid.ModifyTile(P(2, 0), (ref Tile t) => t.Roads = true);

    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    var cityReach = Reachable(cityGrid, P(0, 0));
    cityReach.ShouldContain(P(2, 0));
    cityReach.ShouldNotContain(P(3, 0));
    _troops.DeleteTroop(P(0, 0));

    var enemyRoadGrid = new Grid(10);
    for (var x = 0; x <= 3; x++) {
      enemyRoadGrid.ModifyTile(P(x, 0), (ref Tile t) => {
        t.Roads = true;
        t.Owner = 2;
      });
    }
    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Rider);
    var enemyOpenRoadReach = Reachable(enemyRoadGrid, P(0, 0));
    enemyOpenRoadReach.ShouldContain(P(2, 0));
    enemyOpenRoadReach.ShouldNotContain(P(3, 0));

    enemyRoadGrid.ModifyTile(P(1, 0), (ref Tile t) => t.Kind = TileKind.Forest);
    enemyRoadGrid.ModifyTile(P(1, 1), (ref Tile t) => t.Kind = TileKind.Water);
    var enemyForestRoadReach = Reachable(enemyRoadGrid, P(0, 0));
    enemyForestRoadReach.ShouldContain(P(1, 0));
    enemyForestRoadReach.ShouldNotContain(P(2, 0));
    _troops.DeleteTroop(P(0, 0));
  }
}
