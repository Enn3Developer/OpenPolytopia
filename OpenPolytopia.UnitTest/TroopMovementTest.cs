namespace OpenPolytopia;

using System.Collections.Generic;
using System.Threading.Tasks;
using Common;
using Godot;
using Shouldly;
using static GameTestFixture;

public class TroopMovementTest {
  private readonly TroopManager _troops = new(10);

  public TroopMovementTest() => _troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());

  private HashSet<Vector2I> Reachable(Grid grid, Vector2I pos, bool canClimb = false) =>
    new TroopMovement(_troops, grid).ReachableTiles(pos, canClimb);

  private static Grid GridWith(TileKind kind, params Vector2I[] positions) {
    var grid = new Grid(10);
    foreach (var p in positions) {
      grid.ModifyTile(p, (ref Tile t) => t.Kind = kind);
    }
    return grid;
  }

  [Fact]
  public async Task TestDiscoverPathAndMovementAsync() {
    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    var counter = 0;
    await foreach (var _ in new TroopMovement(_troops, new Grid(10)).DiscoverPathAsync(P(0, 0))) {
      counter++;
    }
    counter.ShouldBe(3);

    var last = P(9, 9);
    _troops.SpawnTroop(last, 1, 1, TroopType.Warrior);
    var index = _troops.GridPositionToIndex(last);
    await foreach (var pos in new TroopMovement(_troops, new Grid(10)).DiscoverPathAsync(last)) {
      _troops[index].IsValid().ShouldBeTrue();
      _troops.MoveTroop(last, pos);
      _troops[index].IsValid().ShouldBeFalse();
      (index, last) = (_troops.GridPositionToIndex(pos), pos);
    }

    _troops.SpawnTroop(P(5, 0), 1, 1, TroopType.Warrior);
    _troops.SpawnTroop(P(6, 0), 1, 1, TroopType.Warrior);
    await foreach (var pos in new TroopMovement(_troops, new Grid(10)).DiscoverPathAsync(P(5, 0))) {
      pos.ShouldNotBe(P(6, 0));
    }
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

    _troops.SpawnTroop(P(1, 0), 1, 1, TroopType.Warrior);
    CheckPair(GridWith(TileKind.Water, P(1, 1)), P(1, 0), false, P(2, 0), false);
    _troops.DeleteTroop(P(1, 0));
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
  }
}
