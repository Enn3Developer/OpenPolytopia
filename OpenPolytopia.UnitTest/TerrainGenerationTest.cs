namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Shouldly;

public class TerrainGenerationTest {
  private const uint SIZE = 16;

  private static async Task<(Grid Grid, CityManager Cities, TribeCatalog Tribes, Player[] Players)> GenerateMapAsync(
    int seed = 42,
    TribeType[]? playerTribes = null,
    MapType? mapType = null) {
    Player[] players = [.. Field.PlayersOf(playerTribes ?? [TribeType.Imperius, TribeType.Imperius])];
    var field = new Field(SIZE);
    var generator = mapType is { } explicitMapType
      ? new TerrainGeneration(field.Grid, field.Cities, Field.Data.Tribes, players, seed) { MapType = explicitMapType }
      : new TerrainGeneration(field.Grid, field.Cities, Field.Data.Tribes, players, seed);
    await generator.GenerateMapAsync();
    return (field.Grid, field.Cities, Field.Data.Tribes, players);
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
    var (capitals, villages, land, water, ruins, waterRuins, starfish) = (0, 0, 0, 0, 0, 0, 0);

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
      if (isWater && tile.Modifier == (int)WaterTileModifier.Star) {
        // Starfish are wherever the sea is, but never two in the same spot.
        starfish++;
        for (var other = i + 1; other < SIZE * SIZE; other++) {
          if (grid[other].Kind is TileKind.Water or TileKind.Ocean && grid[other].Modifier == (int)WaterTileModifier.Star)
            Chebyshev(grid, i, other).ShouldBeGreaterThan(2);
        }
      }
      else if (tile.Kind != TileKind.Village && tile.Modifier != 0) {
        cities.Cities.Any(c => Chebyshev(grid, i, c) <= 2).ShouldBeTrue($"resource at index {i} too far from cities");
      }
      if (tile.Ruin) {
        ruins++;
        waterRuins += isWater ? 1 : 0;
        tile.Modifier.ShouldBe(0);
      }
    }

    starfish.ShouldBeInRange(1, water / 25);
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
      var branch = tribes[ownerTribe]!.StartingBranch!.Value;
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
    var elyrion = Field.Data.Tribes[TribeType.Elyrion].ShouldNotBeNull();
    elyrion.StartingBranch.ShouldBe(BranchType.Hunting);
    var techTree = Field.Data.TechTree.CreateTechTree(elyrion);
    techTree.HasResearched(TechIds.FOREST_MAGIC).ShouldBeTrue();
    techTree.Find(TechIds.HUNTING).ShouldBeNull();
    techTree[BranchType.Hunting].Nodes[0].Id.ShouldBe(TechIds.FOREST_MAGIC);
  }

  [Fact]
  public async Task TestValidationAndDeterminism() {
    var g1 = new Grid(SIZE);
    var nobody = new TerrainGeneration(g1, new CityManager(g1), Field.Data.Tribes, []);
    await Should.ThrowAsync<InvalidOperationException>(nobody.GenerateMapAsync);

    var g2 = new Grid(SIZE);
    var single = new TerrainGeneration(g2, new CityManager(g2), Field.Data.Tribes, [new Player(TribeType.Imperius, 1)]);
    await single.GenerateMapAsync();
    await Should.ThrowAsync<InvalidOperationException>(single.GenerateMapAsync);

    var (first, _, _, _) = await GenerateMapAsync();
    var (second, _, _, _) = await GenerateMapAsync();
    for (var i = 0u; i < SIZE * SIZE; i++) {
      (first[i].Kind, first[i].Biome, first[i].Modifier, first[i].Ruin)
        .ShouldBe((second[i].Kind, second[i].Biome, second[i].Modifier, second[i].Ruin));
    }
  }

  [Fact]
  public async Task TestContinentsMatchesDefaultBitForBit() {
    var (defaultGrid, _, _, _) = await GenerateMapAsync(42);
    var (continentsGrid, _, _, _) = await GenerateMapAsync(42, mapType: MapType.Continents);

    for (var i = 0u; i < SIZE * SIZE; i++) {
      (continentsGrid[i].Kind, continentsGrid[i].Biome, continentsGrid[i].Modifier, continentsGrid[i].Ruin)
        .ShouldBe((defaultGrid[i].Kind, defaultGrid[i].Biome, defaultGrid[i].Modifier, defaultGrid[i].Ruin));
    }
  }

  [Theory]
  [InlineData(7)]
  [InlineData(42)]
  public async Task TestMapTypesProduceExpectedLandAndWaterProfiles(int seed) {
    var cells = (int)(SIZE * SIZE);
    var (dryland, dryCities, _, dryPlayers) = await GenerateMapAsync(seed, mapType: MapType.Dryland);
    var (lakes, lakeCities, _, lakePlayers) = await GenerateMapAsync(seed, mapType: MapType.Lakes);
    var (archipelago, archCities, _, archPlayers) = await GenerateMapAsync(seed, mapType: MapType.Archipelago);
    var (continents, _, _, _) = await GenerateMapAsync(seed, mapType: MapType.Continents);

    var (dryLand, dryWater, _) = CountTerrain(dryland);
    var (lakesLand, lakesWater, _) = CountTerrain(lakes);
    var (archLand, archWater, archOcean) = CountTerrain(archipelago);
    var (contLand, _, _) = CountTerrain(continents);

    dryLand.ShouldBeGreaterThan((int)(cells * 0.80));
    dryWater.ShouldBeLessThan((int)(cells * 0.20));
    dryLand.ShouldBeGreaterThan(contLand);

    lakesLand.ShouldBeGreaterThan((int)(cells * 0.50));
    lakesWater.ShouldBeGreaterThan(0);
    lakesLand.ShouldBeLessThan(dryLand);

    archWater.ShouldBeGreaterThan(archLand);
    archOcean.ShouldBeGreaterThan(0);
    archWater.ShouldBeGreaterThan(lakesWater);

    dryCities.Cities.Count(i => dryland[i].GetCustomData<CityData>().Capital).ShouldBe(dryPlayers.Length);
    lakeCities.Cities.Count(i => lakes[i].GetCustomData<CityData>().Capital).ShouldBe(lakePlayers.Length);
    archCities.Cities.Count(i => archipelago[i].GetCustomData<CityData>().Capital).ShouldBe(archPlayers.Length);

    var (archRepeat, _, _, _) = await GenerateMapAsync(seed, mapType: MapType.Archipelago);
    for (var i = 0u; i < SIZE * SIZE; i++) {
      (archRepeat[i].Kind, archRepeat[i].Biome, archRepeat[i].Modifier, archRepeat[i].Ruin)
        .ShouldBe((archipelago[i].Kind, archipelago[i].Biome, archipelago[i].Modifier, archipelago[i].Ruin));
    }
  }

  /// <summary>Every piece of land, from the largest, with the capitals and the villages on it.</summary>
  private static List<(int Tiles, int Capitals, int Towns)> Lands(Grid grid) {
    var (seen, lands) = (new HashSet<uint>(), new List<(int, int, int)>());
    for (var start = 0u; start < SIZE * SIZE; start++) {
      if (!IsLand(grid[start].Kind) || !seen.Add(start)) continue;
      var (land, pending) = (new List<uint>(), new Queue<uint>([start]));
      while (pending.TryDequeue(out var tile)) {
        land.Add(tile);
        for (var next = 0u; next < SIZE * SIZE; next++)
          if (IsLand(grid[next].Kind) && Chebyshev(grid, tile, next) == 1 && seen.Add(next)) pending.Enqueue(next);
      }
      var towns = land.Where(tile => grid[tile].Kind == TileKind.Village).ToList();
      lands.Add((land.Count, towns.Count(tile => grid[tile].GetCustomData<CityData>().Capital), towns.Count));
    }
    return [.. lands.OrderByDescending(land => land.Item1)];
  }

  [Fact]
  public async Task TestPangeaIsOneLandWithTheSeaAround() {
    for (var seed = 1; seed <= 12; seed++) {
      var (grid, cities, _, players) = await GenerateMapAsync(seed, [TribeType.Imperius, TribeType.Bardur, TribeType.Oumaji, TribeType.Kickoo], MapType.Pangea);
      var lands = Lands(grid);
      lands[0].Tiles.ShouldBeInRange((int)(SIZE * SIZE * 0.4), (int)(SIZE * SIZE * 0.6));
      lands[0].Capitals.ShouldBe(players.Length, "Everybody lives on it");
      lands.Skip(1).ShouldAllBe(land => land.Tiles < 6 && land.Towns == 1);
      // People like the coast.
      var capitals = cities.Cities.Where(index => grid[index].GetCustomData<CityData>().Capital).ToList();
      capitals.Count(capital => Enumerable.Range(0, (int)(SIZE * SIZE)).Any(i => !IsLand(grid[(uint)i].Kind) && Chebyshev(grid, capital, (uint)i) == 1)).ShouldBeGreaterThanOrEqualTo(3);
    }
  }

  [Fact]
  public async Task TestInAWaterWorldEverybodyHasASmallIslandOfTheirOwn() {
    for (var seed = 1; seed <= 12; seed++) {
      var (grid, _, _, players) = await GenerateMapAsync(seed, [TribeType.Imperius, TribeType.Bardur, TribeType.Oumaji, TribeType.Kickoo], MapType.WaterWorld);
      var lands = Lands(grid);
      lands.Sum(land => land.Tiles).ShouldBeLessThan((int)(SIZE * SIZE * 0.45));
      lands.Count(land => land.Capitals == 1).ShouldBe(players.Length);
      lands.ShouldAllBe(land => land.Tiles < 20 && land.Towns >= 1 && land.Towns <= 3, "Nobody goes far without a boat, and no island is there for nothing");
      lands.Count.ShouldBeGreaterThan(players.Length + 4);
    }
  }

  private static (int Land, int Water, int Ocean) CountTerrain(Grid grid) {
    int land = 0, water = 0, ocean = 0;
    for (var i = 0u; i < SIZE * SIZE; i++) {
      var kind = grid[i].Kind;
      if (IsLand(kind)) land++;
      else water++;
      if (kind == TileKind.Ocean) ocean++;
    }
    return (land, water, ocean);
  }

  [Fact]
  public async Task TestThereIsMoreLandOnADryMap() {
    var landCounts = new Dictionary<MapType, int>();
    foreach (var mapType in Enum.GetValues<MapType>()) {
      var grid = (await Field.OfMapAsync(mapType, 11, seed: 77, TribeType.Elyrion, TribeType.Imperius)).Grid;
      var land = 0;
      for (var i = 0u; i < grid.Size * grid.Size; i++) {
        if (grid[i].Kind is not (TileKind.Water or TileKind.Ocean)) land++;
      }
      land.ShouldBeGreaterThan(0);
      landCounts[mapType] = land;
    }
    landCounts[MapType.Dryland].ShouldBeGreaterThan(landCounts[MapType.Archipelago]);
  }
}
