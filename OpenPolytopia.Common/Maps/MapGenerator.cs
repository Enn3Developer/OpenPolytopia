namespace OpenPolytopia.Common.Maps;

using System;
using System.Collections.Generic;
using Gameplay;

/// <summary>
/// Lays out a map: land and sea, somewhere to live for everybody, forests and mountains, villages, and everything there is to collect or to
/// find. It takes up to half a second for the largest ones, so nobody should do this where somebody waits for the next picture.
/// </summary>
/// <param name="grid">Where to.</param>
/// <param name="cities">The cities of that grid; there are none yet.</param>
/// <param name="tribes">Every tribe there is: they don't all live on the same kind of land.</param>
/// <param name="players">Who needs a capital.</param>
/// <param name="seed">The same number always gives the same map. Without one it's a surprise.</param>
public sealed class MapGenerator(Grid grid, CityManager cities, TribeCatalog tribes, IReadOnlyList<IPlayer> players, int? seed = null) {
  private const int MOST_PLAYERS = 16;

  public MapType MapType { get; init; } = MapType.Continents;
  /// <summary>Whether there is something to discover: then there is a lighthouse in every corner.</summary>
  public bool Lighthouses { get; init; } = true;

  /// <summary>
  /// One step after the other. They all throw the same dice: a seed only gives the same map as long as every step asks for as many numbers
  /// as it always has, and in the same order.
  /// </summary>
  public void Generate() {
    Check();
    var draft = new MapDraft(grid, cities, players, MapType, Lighthouses, seed is { } number ? new Random(number) : new Random());
    var climate = Climate.Of(MapType);
    var continents = new ContinentBuilder(draft);
    if (climate.HasContinents) continents.Raise(climate.Land);
    else new LandBuilder(draft).Raise(climate);
    if (MapType == MapType.WaterWorld) draft.ForgetContinents();
    new CapitalPlacer(draft).Place(climate.HasContinents);
    if (climate.HasContinents) continents.RaiseIslets();
    if (MapType == MapType.WaterWorld) continents.ScatterIslands();
    new Landscaper(draft, tribes).Shape(climate.Water);
    if (Lighthouses) PlaceLighthouses(draft);
    new VillagePlacer(draft).Place();
    new ResourcePlacer(draft, tribes).Place();
    new TreasurePlacer(draft).Place();
  }

  private void Check() {
    if (cities.Cities.Count > 0) throw new InvalidOperationException("there is a map on this board already");
    if (players.Count is 0 or > MOST_PLAYERS)
      throw new InvalidOperationException($"a map is made for 1 to {MOST_PLAYERS} players, and not for {players.Count}");
    var seen = new HashSet<int>();
    foreach (var player in players) {
      if (player.Id is < 1 or > MOST_PLAYERS || !seen.Add(player.Id))
        throw new InvalidOperationException($"players have numbers from 1 to {MOST_PLAYERS}, everybody another one, and not {player.Id}");
      if (!Enum.IsDefined(player.Tribe)) throw new InvalidOperationException($"there is no tribe {player.Tribe}");
    }
  }

  /// <summary>
  /// The lighthouses stand in the corners, and nothing else does: neither trees nor mountains, nothing to collect and nothing to find.
  /// </summary>
  private static void PlaceLighthouses(MapDraft draft) {
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (draft.IsCorner(tile)) draft.Grid.ModifyTile(tile, Construction.PlaceLighthouse);
    }
  }
}

/// <summary>What a kind of map is like.</summary>
/// <param name="Land">How much of it is dry.</param>
/// <param name="Water">How many tiles of dry land are ponds after all.</param>
/// <param name="Pull">How strongly the land comes together in the middle.</param>
/// <param name="Smoothing">How often the coasts are smoothed.</param>
/// <param name="HasContinents">Whether the land comes in large pieces with the sea around them, and some villages are out there.</param>
internal sealed record Climate(float Land, float Water, float Pull, int Smoothing, bool HasContinents = false) {
  public static Climate Of(MapType type) => type switch {
    MapType.Dryland => new(0.90f, 0.01f, 0.14f, 3),
    MapType.Lakes => new(0.72f, 0.08f, 0.16f, 3),
    MapType.Archipelago => new(0.38f, 0.06f, 0.06f, 1),
    // There is only the land that people stand on.
    MapType.WaterWorld => new(0f, 0f, 0f, 0),
    // Continents have the sea around them, and few ponds inside.
    _ => new(0.5f, 0.02f, 0f, 0, HasContinents: true),
  };
}
