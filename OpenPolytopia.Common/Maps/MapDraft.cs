namespace OpenPolytopia.Common.Maps;

using System;
using System.Collections.Generic;
using System.Linq;
using Gameplay;

/// <summary>What the closest city makes of a tile. Whoever is closer has the last word.</summary>
internal enum Zone : byte { Free, Border, Territory, City }

/// <summary>A map in the making, and what one step has to tell the next ones about it.</summary>
internal sealed class MapDraft(Grid grid, CityManager cities, IReadOnlyList<IPlayer> players, MapType type, bool hasLighthouses,
  Random dice) {
  /// <summary>The continent of a tile that doesn't belong to any.</summary>
  public const int SEA = -1;

  private readonly Zone[] _zones = new Zone[grid.Size * grid.Size];
  /// <summary>Everybody asks for the same neighbors over and over again. Here they are, for up to three steps, once somebody has.</summary>
  private readonly uint[]?[][] _around = [.. Enumerable.Range(0, 3).Select(_ => new uint[]?[grid.Size * grid.Size])];

  public Grid Grid => grid;
  public uint Size => grid.Size;
  public uint Tiles => grid.Size * grid.Size;
  public IReadOnlyList<IPlayer> Players => players;
  public MapType Type => type;
  public Random Dice => dice;
  /// <summary>Where everybody starts, in the order of the players.</summary>
  public List<uint> Capitals { get; } = [];
  /// <summary>The continent of every tile, on the maps where it matters which piece of land is which.</summary>
  public int[] Continents { get; private set; } = [];
  public bool HasRoomForCities => cities.Cities.Count < CityManager.MAX_CITIES;

  /// <summary>From here on there is a list of continents, and none of them on it.</summary>
  public void ForgetContinents() {
    Continents = new int[Tiles];
    Array.Fill(Continents, SEA);
  }

  public T Pick<T>(IReadOnlyList<T> from) => from[dice.Next(from.Count)];

  // Where things are -------------------------------------------------------------------------------------------------

  /// <summary>The tiles up to some steps away from another one, row by row, and without that one.</summary>
  public uint[] Around(uint tile, int radius) => _around[radius - 1][tile] ??= FindAround(tile, radius);

  private uint[] FindAround(uint tile, int radius) {
    var (middle, around) = (grid.IndexToGridPosition(tile), new List<uint>());
    for (var y = Math.Max(0, middle.Y - radius); y <= Math.Min((int)grid.Size - 1, middle.Y + radius); y++) {
      for (var x = Math.Max(0, middle.X - radius); x <= Math.Min((int)grid.Size - 1, middle.X + radius); x++) {
        if (x != middle.X || y != middle.Y) around.Add(grid.GridPositionToIndex(x, y));
      }
    }
    return [.. around];
  }

  public int Distance(uint a, uint b) {
    grid.IndexToGridPosition(a, out var ax, out var ay);
    grid.IndexToGridPosition(b, out var bx, out var by);
    return Math.Max(Math.Abs((int)ax - (int)bx), Math.Abs((int)ay - (int)by));
  }

  /// <summary>Whether two neighbors touch at a side, and not only at a corner.</summary>
  public bool IsBeside(uint a, uint b) {
    grid.IndexToGridPosition(a, out var ax, out var ay);
    grid.IndexToGridPosition(b, out var bx, out var by);
    return ax == bx || ay == by;
  }

  /// <summary>How many tiles there are between a tile and the closest edge of the map.</summary>
  public uint DistanceToEdge(uint tile) {
    grid.IndexToGridPosition(tile, out var x, out var y);
    return Math.Min(Math.Min(x, y), grid.Size - 1 - Math.Max(x, y));
  }

  public bool IsCorner(uint tile) {
    grid.IndexToGridPosition(tile, out var x, out var y);
    return (x == 0 || x == grid.Size - 1) && (y == 0 || y == grid.Size - 1);
  }

  public bool IsLighthouse(uint tile) => hasLighthouses && IsCorner(tile);

  // Land -------------------------------------------------------------------------------------------------------------

  public static bool IsLand(TileKind kind) => kind is not (TileKind.Water or TileKind.Ocean);
  public bool IsLand(uint tile) => IsLand(grid[tile].Kind);

  /// <summary>How much land there is up to some steps away from a tile, that one included.</summary>
  public int CountLand(uint tile, int radius) => (IsLand(tile) ? 1 : 0) + Around(tile, radius).Count(IsLand);

  /// <summary>All the land that can be reached on foot from a tile, itself included.</summary>
  public HashSet<uint> LandAround(uint start) {
    HashSet<uint> land = [start];
    var pending = new Queue<uint>([start]);
    while (pending.TryDequeue(out var tile)) {
      foreach (var next in Around(tile, 1)) {
        if (IsLand(next) && land.Add(next)) pending.Enqueue(next);
      }
    }
    return land;
  }

  public void SetKind(uint tile, TileKind kind) => grid.ModifyTile(tile, (ref Tile t) => t.Kind = kind);

  /// <summary>Turns sea into land, for the island of a capital if there is one.</summary>
  public void Raise(uint tile, uint? capital = null) {
    if (IsLand(tile)) return;
    SetKind(tile, TileKind.Field);
    if (capital is { } home && Continents.Length > 0) Continents[tile] = Continents[home];
  }

  // Cities -----------------------------------------------------------------------------------------------------------

  public Zone ZoneOf(uint tile) => _zones[tile];

  /// <summary>Whether a tile is far enough from every city that there is, and from the edge of the map.</summary>
  public bool IsRoomForVillage(uint tile) => _zones[tile] == Zone.Free && DistanceToEdge(tile) > 0;

  public void PlaceVillage(uint tile) {
    cities.RegisterCity(tile);
    grid.ModifyTile(tile, (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Village, (int)VillageTileModifier.Village));
    Surround(tile);
  }

  public void PlaceCapital(uint tile, IPlayer player) {
    Capitals.Add(tile);
    var id = cities.RegisterCity(tile);
    grid.ModifyTile(tile, (ref Tile t) =>
      (t.Owner, t.Kind, t.Modifier, t.Biome) = (player.Id, TileKind.Village, (int)VillageTileModifier.City, player.Tribe));
    cities.ModifyCity(id, (ref CityData city) => (city.Capital, city.Owner, city.Level) = (true, player.Id, 1));
  }

  /// <summary>Draws the borders of a capital, and keeps the others away from it.</summary>
  public void DrawBorders(uint capital) {
    var (owner, city) = (grid[capital].Owner, grid[capital].City);
    foreach (var tile in Around(capital, 1)) {
      if (grid[tile] is { Owner: 0, Kind: not TileKind.Village }) grid.ModifyTile(tile, (ref Tile t) => (t.Owner, t.City) = (owner, city));
    }
    Surround(capital);
  }

  private void Surround(uint city) {
    _zones[city] = Zone.City;
    foreach (var tile in Around(city, 2)) Claim(tile, Distance(tile, city) == 1 ? Zone.Territory : Zone.Border);
  }

  private void Claim(uint tile, Zone zone) {
    if (_zones[tile] < zone) _zones[tile] = zone;
  }
}
