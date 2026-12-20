namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Shouldly;

public class TerrainGenerationTest {
  private const uint SIZE = 16;

  private static async Task<(Grid Grid, CityManager Cities, TribeManager Tribes, Player[] Players)> GenerateMapAsync(
    int seed = 42,
    TribeType[]? playerTribes = null) {
    var grid = new Grid(SIZE);
    var cities = new CityManager(grid);
    var tribes = new TribeManager();
    tribes.RegisterTribes(EmbeddedResources.LoadTribes()!);
    var chosen = playerTribes ?? [TribeType.Imperius, TribeType.Imperius];
    var players = chosen.Select((t, i) => new Player(t, i + 1)).ToArray();
    await new TerrainGeneration(grid, cities, tribes, players, seed).GenerateMapAsync();
    return (grid, cities, tribes, players);
  }

  private static int Chebyshev(Grid grid, uint a, uint b) {
    grid.IndexToGridPosition(a, out var x1, out var y1);
    grid.IndexToGridPosition(b, out var x2, out var y2);
    return Math.Max(Math.Abs((int)x1 - (int)x2), Math.Abs((int)y1 - (int)y2));
  }

  private static bool IsLand(TileKind kind) => kind is not TileKind.Water and not TileKind.Ocean;

  private static bool IsBranchResource(Tile tile, BranchType branch) {
    if (tile.Modifier == 0 || tile.Kind == TileKind.Village) return false;
    return branch switch {
      BranchType.Organization =>
        tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit,
      BranchType.Hunting =>
        (tile.Kind == TileKind.Forest && tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal) ||
        (tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit),
      BranchType.Fishing =>
        (tile.Kind == TileKind.Water && tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Fish) ||
        (tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit),
      BranchType.Climbing =>
        (tile.Kind == TileKind.Mountain && tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore) ||
        (tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit),
      BranchType.Riding =>
        tile.Kind == TileKind.Field &&
        tile.GetTileModifier<FieldTileModifier>() is FieldTileModifier.Fruit or FieldTileModifier.Crop,
      _ => false,
    };
  }

  [Fact]
  public async Task TestGeneratedMapInvariants() {
    var (grid, cities, _, players) = await GenerateMapAsync();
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

  [Theory]
  [InlineData(1)]
  [InlineData(42)]
  [InlineData(123)]
  [InlineData(999)]
  public async Task TestCapitalPlayabilityAndCoastlines(int seed) {
    TribeType[] lineup = [TribeType.Imperius, TribeType.Bardur, TribeType.Elyrion, TribeType.Kickoo];
    var (grid, cities, tribes, players) = await GenerateMapAsync(seed, lineup);

    for (var i = 0u; i < SIZE * SIZE; i++) {
      if (grid[i].Kind != TileKind.Ocean) continue;
      grid.IndexToGridPosition(i, out var x, out var y);
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++) {
          if (dx == 0 && dy == 0) continue;
          int nx = (int)x + dx, ny = (int)y + dy;
          if (nx < 0 || ny < 0 || nx >= SIZE || ny >= SIZE) continue;
          IsLand(grid[grid.GridPositionToIndex(nx, ny)].Kind).ShouldBeFalse(
            $"ocean tile at ({x},{y}) touches land diagonally or cardinally at ({nx},{ny})");
        }
      }
    }

    foreach (var index in cities.Cities) {
      var city = grid[index].GetCustomData<CityData>();
      if (!city.Capital) continue;

      var ownerTribe = players.Single(p => p.Id == city.Owner).Tribe;
      var branch = tribes[ownerTribe]!.StartingBranch;
      grid.IndexToGridPosition(index, out var cx, out var cy);

      var landCount = 0;
      var mountainCount = 0;
      var matchingResources = 0;
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++) {
          int nx = (int)cx + dx, ny = (int)cy + dy;
          if (nx < 0 || ny < 0 || nx >= SIZE || ny >= SIZE) continue;
          var tile = grid[grid.GridPositionToIndex(nx, ny)];
          if (IsLand(tile.Kind)) landCount++;
          if (tile.Kind == TileKind.Mountain) mountainCount++;
          tile.Biome.ShouldBe(ownerTribe);
          if (IsBranchResource(tile, branch)) matchingResources++;
        }
      }

      landCount.ShouldBeGreaterThanOrEqualTo(5);
      mountainCount.ShouldBeLessThanOrEqualTo(2);
      matchingResources.ShouldBeGreaterThanOrEqualTo(2);
    }
  }

  [Fact]
  public void TestElyrionStartsWithForestMagic() {
    var tribes = new TribeManager();
    tribes.RegisterTribes(EmbeddedResources.LoadTribes()!);
    var elyrion = tribes[TribeType.Elyrion].ShouldNotBeNull();
    elyrion.StartingBranch.ShouldBe(BranchType.Hunting);
    var techTree = TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree()!).CreateTechTree(elyrion);
    techTree.HasResearched("forest_magic").ShouldBeTrue();
    techTree.Find("hunting").ShouldBeNull();
    techTree[BranchType.Hunting].Nodes[0].Id.ShouldBe("forest_magic");
  }

  [Fact]
  public async Task TestValidationAndDeterminism() {
    var g1 = new Grid(SIZE);
    await Should.ThrowAsync<InvalidOperationException>(new TerrainGeneration(g1, new CityManager(g1), new TribeManager(), []).GenerateMapAsync);

    var g2 = new Grid(SIZE);
    var single = new TerrainGeneration(g2, new CityManager(g2), new TribeManager(), [new Player(TribeType.Imperius, 1)]);
    await single.GenerateMapAsync();
    await Should.ThrowAsync<InvalidOperationException>(single.GenerateMapAsync);

    var (first, _, _, _) = await GenerateMapAsync();
    var (second, _, _, _) = await GenerateMapAsync();
    for (var i = 0u; i < SIZE * SIZE; i++) {
      (first[i].Kind, first[i].Biome, first[i].Modifier, first[i].Ruin)
        .ShouldBe((second[i].Kind, second[i].Biome, second[i].Modifier, second[i].Ruin));
    }
  }
}