namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Explorers look for the closest fog, and know what they are doing.</summary>
public class ExplorerTest {
  private const int SIZE = 16;
  private static readonly Vector2I _city = P(8, 8);

  /// <summary>One player in the middle of a wide field, with everything within some tiles already seen.</summary>
  private static Game NewField(int seen, TileKind kind = TileKind.Field, int seed = 1) {
    var grid = new Grid(SIZE);
    for (var i = 0u; i < SIZE * SIZE; i++) grid.ModifyTile(i, (ref Tile t) => t.Kind = kind);
    var pieces = BuildPieces();
    var cities = new CityManager(grid);
    foreach (var (position, owner) in new[] { (_city, 1), (P(1, 1), 2) }) {
      var id = cities.RegisterCity(position);
      grid.ModifyTile(position, (ref Tile t) => (t.Kind, t.Modifier, t.Owner) = (TileKind.Village, (int)VillageTileModifier.City, owner));
      cities.ModifyCity(id, (ref CityData c) => (c.Owner, c.Level, c.Capital) = (owner, 1, true));
    }
    var troops = new TroopManager(SIZE);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    var game = new Game(grid, cities, troops, pieces.Tribes, pieces.Buildings, pieces.TechTree, pieces.Players) {
      Random = new Random(seed)
    };
    game.Start();
    for (var y = 0; y < SIZE; y++) {
      for (var x = 0; x < SIZE; x++) {
        if (MatchExtensions.Distance(P(x, y), _city) <= seen) game[1]!.ExploredTiles.Add(grid.GridPositionToIndex(x, y));
      }
    }
    return game;
  }

  private static ExplorerTrail Send(Game game) {
    game.Cities.ModifyCity(game.CityIdsOf(1).First(), (ref CityData c) => (c.Level, c.PendingRewardLevel) = (2, 2));
    game.ChooseCityReward(1, _city, 1).ShouldBe(GameActionResult.Ok);
    var trail = game.TakeExplorerTrail().ShouldNotBeNull();
    game.TakeExplorerTrail().ShouldBeNull();
    return trail;
  }

  /// <summary>Dice that find an explorer in the ruin, and then fall as they like.</summary>
  private sealed class LuckyDice(int seed) : Random(seed) {
    private bool _isFirst = true;

    public override int Next(int maxValue) {
      if (!_isFirst) return base.Next(maxValue);
      _isFirst = false;
      return (int)(0.7 * maxValue);
    }
  }

  [Fact]
  public void TestFifteenStepsAndNoTeleports() {
    for (var seed = 1; seed <= 10; seed++) {
      var trail = Send(NewField(seen: 2, seed: seed));
      (trail.Player, trail.Tiles.Count, trail.Tiles[0]).ShouldBe((1, 16, _city));
      foreach (var (from, to) in trail.Tiles.Zip(trail.Tiles.Skip(1))) MatchExtensions.Distance(from, to).ShouldBe(1);
    }
  }

  [Theory]
  [InlineData(2, 1)]
  [InlineData(3, 2)]
  [InlineData(4, 3)]
  public void TestItGoesStraightForTheFogItCanReach(int seen, int steps) {
    // Four steps ahead it still knows where the fog is, and doesn't waste any of them.
    for (var seed = 1; seed <= 10; seed++) {
      var game = NewField(seen, seed: seed);
      var trail = Send(game);
      MatchExtensions.Distance(trail.Tiles[steps], _city).ShouldBe(steps, $"seed {seed}");
    }
  }

  [Fact]
  public void TestTheOnlyFogAroundIsTheTarget() {
    for (var seed = 1; seed <= 10; seed++) {
      var game = NewField(seen: SIZE, seed: seed);
      var corner = P(12, 10);
      game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(corner));
      var trail = Send(game);
      // Three steps away, around whichever side.
      trail.Tiles.Take(4).ShouldContain(tile => MatchExtensions.Distance(tile, corner) == 1, $"seed {seed}");
    }
  }

  [Fact]
  public void TestItUncoversALotAndDoesNotPaceUpAndDown() {
    var uncovered = 0;
    for (var seed = 1; seed <= 20; seed++) {
      var game = NewField(seen: 2, seed: seed);
      var before = game[1]!.ExploredTiles.Count;
      Send(game);
      uncovered += game[1]!.ExploredTiles.Count - before;
    }
    (uncovered / 20).ShouldBeGreaterThan(40);

    // With nothing left to see it walks around, but not over its own footsteps.
    for (var seed = 1; seed <= 10; seed++) {
      var trail = Send(NewField(seen: SIZE, seed: seed)).Tiles;
      Enumerable.Range(2, trail.Count - 2).Count(i => trail[i] == trail[i - 2]).ShouldBe(0, $"seed {seed}");
    }
  }

  [Fact]
  public void TestLighthousesShineThroughTheClouds() {
    // Fog all around at the same distance: the way to the corner is worth more.
    for (var seed = 1; seed <= 10; seed++) {
      var game = NewField(seen: SIZE, seed: seed);
      foreach (var fog in new[] { P(0, 14), P(1, 15), P(0, 15) }) game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(fog));
      foreach (var fog in new[] { P(5, 12), P(6, 11), P(5, 11) }) game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(fog));
      game.Grid.ModifyTile(P(3, 12), (ref Tile t) => t.Ruin = true);
      game.Troops.SpawnTroop(P(3, 12), 1, 0, TroopType.Warrior);
      game[1]!.Lighthouses.ShouldBe(0u);
      game.Random = new LuckyDice(seed);
      game.PerformTileAction(1, P(3, 12), TileActionKind.ExamineRuin, out var reward).ShouldBe(GameActionResult.Ok);
      ((RuinReward)reward).ShouldBe(RuinReward.Explorer);
      game[1]!.Lighthouses.ShouldNotBe(0u, $"seed {seed}");
    }
  }

  [Fact]
  public void TestMountainsAndWaterAskForKnowledge() {
    foreach (var (kind, tech) in new[] {
      (TileKind.Mountain, TechIds.CLIMBING), (TileKind.Water, TechIds.FISHING), (TileKind.Ocean, TechIds.SAILING)
    }) {
      Send(NewField(seen: 2, kind)).Tiles.ShouldBe([_city], $"{kind}");
      var game = NewField(seen: 2, kind);
      game[1]!.TechTree.Research(tech);
      Send(game).Tiles.Count.ShouldBe(16, $"{kind}");
    }
  }

  [Fact]
  public void TestUnitsAreNotInTheWay() {
    var game = NewField(seen: 2);
    foreach (var around in game.NeighborsOf(_city)) game.Troops.SpawnTroop(around, 2, 0, TroopType.Giant);
    Send(game).Tiles.Count.ShouldBe(16);
  }
}
