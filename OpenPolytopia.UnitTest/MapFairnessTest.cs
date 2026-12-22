namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;

/// <summary>What makes a map playable for everybody: distances between cities, reachable villages, resources.</summary>
public class MapFairnessTest {
  private const int SEEDS = 12;

  public static TheoryData<MapType, uint, int> Lobbies => new() {
    { MapType.Continents, 11, 2 }, { MapType.Continents, 14, 4 }, { MapType.Continents, 18, 6 },
    { MapType.Dryland, 11, 3 }, { MapType.Dryland, 18, 4 }, { MapType.Lakes, 11, 2 }, { MapType.Lakes, 16, 5 },
    { MapType.Archipelago, 11, 2 }, { MapType.Archipelago, 14, 4 }, { MapType.Archipelago, 24, 8 },
  };

  private static async Task<Grid> GenerateAsync(MapType map, uint size, int players, int seed) {
    var grid = new Grid(size);
    var tribes = new TribeManager();
    tribes.RegisterTribes(EmbeddedResources.LoadTribes()!);
    var seats = Enumerable.Range(0, players).Select(i => new Player((TribeType)((seed + (i * 4)) % 15), i + 1)).ToArray();
    await new TerrainGeneration(grid, new CityManager(grid), tribes, seats, seed) { MapType = map }.GenerateMapAsync();
    return grid;
  }

  private static IEnumerable<Vector2I> Tiles(Grid grid) =>
    Enumerable.Range(0, (int)(grid.Size * grid.Size)).Select(i => grid.IndexToGridPosition((uint)i));

  private static int Distance(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

  private static bool IsInland(Grid grid, Vector2I at) =>
    at.X > 0 && at.Y > 0 && at.X < (int)grid.Size - 1 && at.Y < (int)grid.Size - 1;

  [Theory]
  [MemberData(nameof(Lobbies))]
  public async Task TestVillagesHaveRoomAndLeaveNoGaps(MapType map, uint size, int players) {
    for (var seed = 1; seed <= SEEDS; seed++) {
      var grid = await GenerateAsync(map, size, players, seed);
      var towns = Tiles(grid).Where(at => grid[at].Kind == TileKind.Village).ToList();
      foreach (var town in towns) {
        IsInland(grid, town).ShouldBeTrue($"seed {seed}: the territory of {town} goes over the edge of the map");
        foreach (var other in towns.Where(other => other != town))
          Distance(town, other).ShouldBeGreaterThanOrEqualTo(3, $"seed {seed}: the territories of {town} and {other} overlap");
      }
      foreach (var at in Tiles(grid).Where(at => grid[at].Kind is TileKind.Field or TileKind.Forest && IsInland(grid, at)))
        towns.Min(town => Distance(town, at)).ShouldBeLessThanOrEqualTo(2, $"seed {seed}: there is room for a village at {at}");
    }
  }

  [Theory]
  [MemberData(nameof(Lobbies))]
  public async Task TestCapitalsStartFarFromEachOther(MapType map, uint size, int players) {
    var closest = players <= 2 ? 4 : players <= 4 && size >= 18 ? 8 : 4;
    for (var seed = 1; seed <= SEEDS; seed++) {
      var grid = await GenerateAsync(map, size, players, seed);
      var capitals = Tiles(grid).Where(at => grid[at].Kind == TileKind.Village && grid[at].GetCustomData<CityData>().Capital).ToList();
      capitals.Count.ShouldBe(players);
      foreach (var capital in capitals) {
        foreach (var other in capitals.Where(other => other != capital))
          Distance(capital, other).ShouldBeGreaterThanOrEqualTo(closest, $"seed {seed}: {capital} and {other}");
      }
    }
  }

  [Fact]
  public async Task TestEveryPlaceHasItsShareOfResources() {
    var found = new Dictionary<string, int>();
    var land = 0;
    for (var seed = 1; seed <= SEEDS * 2; seed++) {
      var grid = await GenerateAsync(MapType.Dryland, 18, 4, seed);
      var towns = Tiles(grid).Where(at => grid[at].Kind == TileKind.Village).ToList();
      foreach (var at in Tiles(grid).Where(at => towns.Any(town => Distance(town, at) == 1))) {
        var tile = grid[at];
        if (tile.Kind is TileKind.Water or TileKind.Ocean) continue;
        land++;
        var name = (tile.Kind, tile.Modifier) switch {
          (TileKind.Field, (int)FieldTileModifier.Fruit) => "fruit",
          (TileKind.Field, (int)FieldTileModifier.Crop) => "crop",
          (TileKind.Forest, (int)ForestTileModifier.Animal) => "animal",
          (TileKind.Mountain, (int)MountainTileModifier.Ore) => "ore",
          _ => "nothing",
        };
        found[name] = found.GetValueOrDefault(name) + 1;
      }
    }
    double Share(string name) => found.GetValueOrDefault(name) / (double)land;
    // Tribes pull these up and down: on average they stay around what the original has.
    Share("fruit").ShouldBeInRange(0.12, 0.28);
    Share("crop").ShouldBeInRange(0.12, 0.28);
    Share("animal").ShouldBeInRange(0.12, 0.28);
    Share("ore").ShouldBeInRange(0.06, 0.18);
  }
}
