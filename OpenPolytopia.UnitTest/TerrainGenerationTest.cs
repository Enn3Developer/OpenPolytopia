namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Shouldly;

public class TerrainGenerationTest {
  private const uint SIZE = 16;

  private static async Task<(Grid Grid, CityManager Cities, Player[] Players)> GenerateMapAsync() {
    var grid = new Grid(SIZE);
    var cities = new CityManager(grid);
    var tribes = new TribeManager();
    tribes.RegisterTribe(TribeType.Imperius, new Tribe {
      StartingBranch = BranchType.Organization, StartingStars = 7,
      SpawnRate = new() { FruitRate = 2f, CropRate = 1f, AnimalRate = 0.5f, MineralRate = 1f, FishRate = 1f },
      TerrainRate = new() { ForestRate = 1f, MountainRate = 1f, WaterRate = 1f }
    });
    Player[] players = [new(TribeType.Imperius, 1), new(TribeType.Imperius, 2)];
    await new TerrainGeneration(grid, cities, tribes, players, 42).GenerateMapAsync();
    return (grid, cities, players);
  }

  private static int Chebyshev(Grid grid, uint a, uint b) {
    grid.IndexToGridPosition(a, out var x1, out var y1);
    grid.IndexToGridPosition(b, out var x2, out var y2);
    return Math.Max(Math.Abs((int)x1 - (int)x2), Math.Abs((int)y1 - (int)y2));
  }

  [Fact]
  public async Task TestGeneratedMapInvariants() {
    var (grid, cities, players) = await GenerateMapAsync();
    var (capitals, villages, land, water, ruins, waterRuins) = (0, 0, 0, 0, 0, 0);

    foreach (var index in cities.Cities) {
      var tile = grid[index];
      tile.Kind.ShouldBe(TileKind.Village);
      var city = tile.GetCustomData<CityData>();
      if (city.Capital) {
        capitals++;
        (city.Level, tile.GetTileModifier<VillageTileModifier>()).ShouldBe((1, VillageTileModifier.City));
        city.Owner.ShouldBeGreaterThan(0);
        grid.IndexToGridPosition(index, out var x, out var y);
        x.ShouldBeInRange(2u, SIZE - 3);
        y.ShouldBeInRange(2u, SIZE - 3);
      }
      else {
        villages++;
        (city.Owner, city.Level).ShouldBe((0, 0));
        cities.Cities.Where(o => o != index).ShouldAllBe(o => Chebyshev(grid, index, o) >= 2);
      }
    }

    for (var i = 0u; i < SIZE * SIZE; i++) {
      var tile = grid[i];
      var isWater = tile.Kind is TileKind.Water or TileKind.Ocean;
      water += isWater ? 1 : 0;
      land += isWater ? 0 : 1;
      if (tile.Kind != TileKind.Village && tile.Modifier != 0) {
        cities.Cities.Any(c => Chebyshev(grid, i, c) <= 2).ShouldBeTrue($"resource at index {i} too far from cities");
      }
      if (tile.Ruin) {
        ruins++;
        waterRuins += isWater ? 1 : 0;
        tile.Modifier.ShouldBe(0);
      }
    }

    capitals.ShouldBe(players.Length);
    villages.ShouldBeGreaterThan(0);
    land.ShouldBeGreaterThan(0);
    water.ShouldBeGreaterThan(0);
    var total = (int)(SIZE * SIZE / 40);
    ruins.ShouldBeInRange(total - (total / 3), total);
    waterRuins.ShouldBeLessThanOrEqualTo(total / 3);
  }

  [Fact]
  public async Task TestValidationAndDeterminism() {
    var g1 = new Grid(SIZE);
    await Should.ThrowAsync<InvalidOperationException>(new TerrainGeneration(g1, new CityManager(g1), new TribeManager(), []).GenerateMapAsync);

    var g2 = new Grid(SIZE);
    var single = new TerrainGeneration(g2, new CityManager(g2), new TribeManager(), [new Player(TribeType.Imperius, 1)]);
    await single.GenerateMapAsync();
    await Should.ThrowAsync<InvalidOperationException>(single.GenerateMapAsync);

    var (first, _, _) = await GenerateMapAsync();
    var (second, _, _) = await GenerateMapAsync();
    for (var i = 0u; i < SIZE * SIZE; i++) {
      (first[i].Kind, first[i].Modifier, first[i].Ruin).ShouldBe((second[i].Kind, second[i].Modifier, second[i].Ruin));
    }
  }
}
