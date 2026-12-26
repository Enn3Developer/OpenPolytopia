namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>What the fog does to a match besides hiding it: they stop units, stones and blows.</summary>
public class HiddenLandTest {
  private static readonly Vector2I _here = P(2, 4);

  /// <summary>A match where the first player has never seen some tiles, and everybody has seen all the others.</summary>
  private static Game Clouded(params Vector2I[] hidden) {
    var game = NewDuel(TribeType.Imperius, TribeType.Bardur);
    Forget(game, 1, hidden);
    return game;
  }

  private static void Forget(Game game, int player, params Vector2I[] tiles) {
    foreach (var tile in tiles) game[player]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(tile));
  }

  [Fact]
  public void TestNobodyShootsAcrossLandThatTheyHaveNeverSeen() {
    var game = Clouded(P(3, 4), P(4, 4));
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Catapult);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Warrior);
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.OutOfRange);
    Combat.TargetsOf(game, 1, _here).ShouldBeEmpty();
    // All of the way has to be known.
    game[1]!.ExploredTiles.Add(game.Grid.GridPositionToIndex(P(3, 4)));
    Combat.TargetsOf(game, 1, _here).ShouldBeEmpty();
    game[1]!.ExploredTiles.Add(game.Grid.GridPositionToIndex(P(4, 4)));
    game.Attack(1, _here, P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestALineBetweenTwoTilesNeedsOneOfThem() {
    // Two to the right and one down: the middle of the way is on the edge between two tiles.
    foreach (var (hidden, isBlocked) in new[] { (new[] { P(3, 4) }, false), (new[] { P(3, 5) }, false), (new[] { P(3, 4), P(3, 5) }, true) }) {
      var game = Clouded(hidden);
      game.Troops.SpawnTroop(_here, 1, 0, TroopType.Archer);
      game.Troops.SpawnTroop(P(4, 5), 2, 0, TroopType.Warrior);
      Combat.Check(game, 1, _here, P(4, 5)).ShouldBe(isBlocked ? GameActionResult.OutOfRange : GameActionResult.Ok, string.Join(' ', hidden));
    }
    // A neighbor is a neighbor, however little one knows about the rest.
    var close = Clouded([.. Enumerable.Range(0, 64).Select(i => P(i % 8, i / 8)).Where(at => at != _here && at != P(3, 5))]);
    close.Troops.SpawnTroop(_here, 1, 0, TroopType.Warrior);
    close.Troops.SpawnTroop(P(3, 5), 2, 0, TroopType.Warrior);
    close.Attack(1, _here, P(3, 5)).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestWhoeverIsBelowTheCloudsStopsAUnitAllTheSame() {
    var game = Clouded(P(4, 2));
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.Rider);
    game.ReachableTiles(1, P(2, 4)).ShouldContain(P(4, 4));
    game.TilesHeldFromFog(1).ShouldBeEmpty();

    game.Troops.SpawnTroop(P(4, 2), 2, 0, TroopType.Warrior);
    game.TilesHeldFromFog(1).ShouldBe(game.NeighborsOf(P(4, 2)).Select(game.Grid.GridPositionToIndex), ignoreOrder: true);
    // Past (3, 3) there is no way today, and nobody can tell why.
    var reach = game.ReachableTiles(1, P(2, 4));
    reach.ShouldContain(P(3, 3));
    reach.ShouldNotContain(P(4, 2));
    game.Grid.ModifyTile(P(3, 4), (ref Tile t) => t.Kind = TileKind.Mountain);
    game.Grid.ModifyTile(P(3, 5), (ref Tile t) => t.Kind = TileKind.Mountain);
    game.ReachableTiles(1, P(2, 4)).ShouldNotContain(P(4, 4), "The only way goes past somebody who can't be seen");

    // Friends don't stop anybody, and neither does who doesn't want to be noticed.
    game.Troops.DeleteTroop(P(4, 2));
    game.Troops.SpawnTroop(P(4, 2), 2, 0, TroopType.Cloak);
    game.TilesHeldFromFog(1).ShouldBeEmpty();
    game.ReachableTiles(1, P(2, 4)).ShouldContain(P(4, 4));
    // They have no secrets from those they belong to.
    game.TilesHeldFromFog(2).ShouldBeEmpty();
  }

  [Fact]
  public void TestNobodyStrikesBackAtWhatTheyCannotSee() {
    var game = Clouded();
    game.Troops.SpawnTroop(_here, 1, 0, TroopType.Archer);
    game.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Archer);
    Combat.Forecast(game, _here, P(4, 4)).Retaliation.ShouldBeGreaterThan(0u);
    game.UnseenUnits(1).ShouldBeEmpty();

    Forget(game, 2, _here);
    Combat.Forecast(game, _here, P(4, 4)).Retaliation.ShouldBe(0u);
    game.UnseenUnits(1).ShouldBe([(game.Grid.GridPositionToIndex(_here) << 16) | 0b10u]);
    var health = game.Troops[_here].Hp;
    game.Attack(1, _here, P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    game.Troops[_here].Hp.ShouldBe(health);
  }

  /// <summary>What the fog hides gets to those it matters to, and in one piece.</summary>
  [Fact]
  public void TestHintsTravel() {
    var update = new GameUpdate { HeldTiles = [3, 77], UnseenUnits = [(12u << 16) | 5u] };
    var bytes = new System.Collections.Generic.List<byte>();
    update.Serialize(bytes);
    var (read, index) = (new GameUpdate(), 0u);
    read.Deserialize([.. bytes], ref index);
    (index, read.HeldTiles.Length).ShouldBe(((uint)bytes.Count, 2));
    read.UnseenUnits.ShouldBe(update.UnseenUnits);
  }
}
