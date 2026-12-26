namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>An example of the map that a new match would have, drawn again whenever its settings change.</summary>
public partial class MapPreview : BoardMap {
  private int _request;

  public MapPreview() : this(300f) { }
  public MapPreview(float width) : base(width) => MouseFilter = MouseFilterEnum.Ignore;

  /// <param name="seed">0 for a random map.</param>
  public async void Draw(MapType type, uint size, int players, int seed) {
    var request = ++_request;
    Grid grid;
    try {
      grid = await Task.Run(() => LayAsync(type, size, players, seed));
    }
    catch (Exception e) {
      GD.PushWarning($"no example for this map: {e.Message}");
      return;
    }
    if (request != _request || !IsInstanceValid(this)) return;

    Lay((int)size, (x, y) => {
      var tile = grid[new Vector2I(x, y)];
      return new Square(Land(tile.Kind, tile.Biome), tile.Owner);
    }, Towns(grid).ToList(), TechCatalog.SeatColor);
  }

  private static async Task<Grid> LayAsync(MapType type, uint size, int players, int seed) {
    var grid = new Grid(size);
    var tribes = new TribeManager();
    if (EmbeddedResources.LoadTribes() is { } data) tribes.RegisterTribes(data);
    var seats = Enumerable.Range(1, players).Select(id => new Player((TribeType)((id - 1) % Enum.GetValues<TribeType>().Length), id)).ToArray();
    await new TerrainGeneration(grid, new CityManager(grid), tribes, seats, seed == 0 ? null : seed) { MapType = type }.GenerateMapAsync();
    return grid;
  }

  private static IEnumerable<Mark> Towns(Grid grid) {
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      if (grid[i] is not { Kind: TileKind.Village } tile) continue;
      yield return new Mark(grid.IndexToGridPosition(i), TechCatalog.SeatColor((uint)tile.Owner), Town: true, tile.Owner != 0 ? 1.25f : 0.85f, tile.Owner != 0);
    }
  }
}
