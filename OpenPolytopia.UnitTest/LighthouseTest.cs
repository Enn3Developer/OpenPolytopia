namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>The lighthouses in the corners of the map: each of them has a tile, and nobody else has any business there.</summary>
public class LighthouseTest {
  private static async Task<Grid> MapOf(MapType map, int seed, bool lighthouses = true) {
    var grid = new Grid(16);
    await new TerrainGeneration(grid, new CityManager(grid), BuildPieces().Tribes, [new Player(TribeType.Aquarion, 1), new Player(TribeType.Bardur, 2), new Player(TribeType.Elyrion, 3)], seed) {
      MapType = map, Lighthouses = lighthouses
    }.GenerateMapAsync();
    return grid;
  }

  private static Vector2I[] CornersOf(Grid grid) {
    var last = (int)grid.Size - 1;
    return [P(0, 0), P(last, 0), P(0, last), P(last, last)];
  }

  [Fact]
  public async Task TestEveryCornerBelongsToALighthouse() {
    foreach (var map in Enum.GetValues<MapType>()) {
      for (var seed = 1; seed <= 12; seed++) {
        var grid = await MapOf(map, seed);
        var corners = CornersOf(grid);
        for (var i = 0u; i < grid.Size * grid.Size; i++) {
          var (tile, at) = (grid[i], grid.IndexToGridPosition(i));
          Construction.IsLighthouse(tile).ShouldBe(corners.Contains(at), $"{map} {seed}: {at}");
          if (corners.Contains(at)) (tile.Kind is TileKind.Field or TileKind.Water or TileKind.Ocean, tile.Modifier, tile.Ruin, tile.City).ShouldBe((true, 0, false, tile.City));
          // They need all the attention that they can get.
          else if (corners.Any(corner => MatchExtensions.Distance(corner, at) == 1) && TroopMovement.IsWater(tile)) tile.Modifier.ShouldNotBe((int)WaterTileModifier.Star, $"{map} {seed}: {at}");
        }
      }
    }
  }

  /// <summary>Tables where there is hardly any room: people live closer to each other then, but nobody is sent to a lighthouse.</summary>
  [Theory]
  [InlineData(MapType.WaterWorld, 11, 7)]
  [InlineData(MapType.WaterWorld, 14, 12)]
  [InlineData(MapType.Archipelago, 14, 16)]
  [InlineData(MapType.Continents, 11, 9)]
  [InlineData(MapType.Dryland, 11, 9)]
  public async Task TestEverybodyStartsWithACity(MapType map, int size, int players) {
    var tribes = Enum.GetValues<TribeType>();
    // So many because a corner with land in it, where somebody would like to live, only comes up in the 23rd archipelago.
    for (var seed = 1; seed <= 24; seed++) {
      var grid = new Grid((uint)size);
      var cities = new CityManager(grid);
      await new TerrainGeneration(grid, cities, BuildPieces().Tribes, [.. Enumerable.Range(1, players).Select(i => new Player(tribes[((i * 3) + seed) % tribes.Length], i))], seed) { MapType = map }.GenerateMapAsync();
      var corners = CornersOf(grid);
      for (var id = 1; id <= players; id++) {
        var (city, home) = (cities[(uint)id], grid.IndexToGridPosition(cities.GetIndex((uint)id)));
        (city.Owner, city.Capital, grid[home].Kind).ShouldBe((id, true, TileKind.Village), $"{seed}: the capital of {id} on {home}");
        corners.ShouldNotContain(home, $"{seed}: {id}");
      }
      // What somebody starts with isn't there either: nobody could collect it.
      foreach (var corner in corners) (Construction.IsLighthouse(grid[corner]), grid[corner].Modifier).ShouldBe((true, 0), $"{seed}: {corner}");
    }
  }

  [Fact]
  public void TestACityIsWorthMoreThanALighthouse() {
    var game = NewDuel(TribeType.Imperius);
    var home = CapitalPos(game, 1);
    var before = game.Grid[home];
    game.Grid.ModifyTile(home, Construction.PlaceLighthouse);
    game.Grid[home].ShouldBe(before);
  }

  [Fact]
  public async Task TestThereAreNoneWhereEverythingIsKnown() {
    var grid = await MapOf(MapType.Dryland, 4, lighthouses: false);
    CornersOf(grid).ShouldAllBe(corner => !Construction.IsLighthouse(grid[corner]));
  }

  [Theory]
  [InlineData(TileKind.Field, BuildingType.Road)]
  [InlineData(TileKind.Field, BuildingType.Temple)]
  [InlineData(TileKind.Field, BuildingType.Windmill)]
  [InlineData(TileKind.Field, BuildingType.AltarOfPeace)]
  [InlineData(TileKind.Water, BuildingType.Port)]
  [InlineData(TileKind.Water, BuildingType.WaterTemple)]
  [InlineData(TileKind.Ocean, BuildingType.WaterTemple)]
  public void TestNobodyElseBuildsThere(TileKind ground, BuildingType type) {
    var game = NewDuel(TribeType.Imperius);
    LearnEverything(game, 1);
    game[1]!.Stars = 100;
    // The capital is close enough to own the corner.
    var corner = P(0, 0);
    game.Grid.ModifyTile(P(1, 1), (ref Tile t) => t.Kind = TileKind.Field);
    game.Grid.ModifyTile(corner, (ref Tile t) => (t.Kind, t.Owner, t.City, t.Modifier) = (ground, 1, (int)game.CityIdsOf(1).First(), 0));
    game.Grid.ModifyTile(corner, Construction.PlaceLighthouse);
    game.Grid[corner].Kind.ShouldBe(ground);
    Construction.TypeAt(game, corner).ShouldBe(BuildingType.Lighthouse);

    Construction.Check(game, 1, corner, type).ShouldNotBe(GameActionResult.Ok);
    foreach (var action in (TileActionKind[])[TileActionKind.DestroyBuilding, TileActionKind.GrowForest, TileActionKind.Fertilize, TileActionKind.Decompose])
      TileActions.Check(game, 1, corner, action).ShouldNotBe(GameActionResult.Ok, $"{action}");
    game.Buildings[BuildingType.Lighthouse].ShouldBeNull();
  }

  [Fact]
  public void TestATileLosesEverythingToIt() {
    var tile = new Tile(TileKind.Mountain) { Modifier = (int)MountainTileModifier.Ore, Building = (int)MountainTileBuilding.Mine, Ruin = true, Owner = 2, City = 5 };
    Construction.PlaceLighthouse(ref tile);
    (tile.Kind, tile.Modifier, tile.Ruin, tile.Owner, tile.City, Construction.IsLighthouse(tile)).ShouldBe((TileKind.Field, 0, false, 2, 5, true));
  }

  [Fact]
  public void TestOldMapsKeepWhatTheyHave() {
    // There was a bit of everything in the corners before.
    var game = NewDuel(TribeType.Imperius);
    LearnEverything(game, 1);
    game[1]!.Stars = 100;
    game.Grid.ModifyTile(P(0, 0), (ref Tile t) => (t.Kind, t.Owner, t.City, t.Modifier) = (TileKind.Field, 1, (int)game.CityIdsOf(1).First(), 0));
    Monuments.LighthouseAt(game, P(0, 0)).ShouldBe(1u);
    Construction.Check(game, 1, P(0, 0), BuildingType.Temple).ShouldBe(GameActionResult.Ok);
  }
}
