namespace OpenPolytopia.Common.Maps;

using System;
using System.Collections.Generic;
using System.Linq;
using Gameplay;

/// <summary>
/// Continents: pieces of land with the sea between them, about half and half, and some villages on islets out at sea. In Pangea there is
/// only one, in the middle. In a water world there is none, and only the villages have some land around them.
/// </summary>
internal sealed class ContinentBuilder(MapDraft draft) {
  /// <summary>Land of an average continent, and the least that deserves the name.</summary>
  private const int CONTINENT_SIZE = 58;
  private const int MIN_CONTINENT_SIZE = 22;
  private const float SIZE_VARIETY = 0.15f;
  private const float LAND_VARIETY = 0.06f;
  /// <summary>Steps that spread the continents over the map: with too many, all maps would look alike.</summary>
  private const int SPREADING = 3;

  // What makes a tile emerge before another one: the noise, how close to the heart of the continent it is, how much land is already around
  // it. The edge of the map is no place for villages.
  private const float RUGGEDNESS = 1.5f;
  private const float COMPACTNESS = 0.05f;
  private const float EDGE_PENALTY = 0.25f;
  /// <summary>Pangea has the sea all around.</summary>
  private const float PANGEA_EDGE_PENALTY = 3f;

  private const int CELLS_PER_ISLET = 100;
  private const int SMALLEST_SIZE_WITH_ISLETS = 14;
  private const int ISLET_NEIGHBORS = 3;
  /// <summary>In a water world, tiles for every village out at sea, and the land around each.</summary>
  private const int CELLS_PER_ISLAND = 26;
  private const int MIN_ISLAND = 2, MAX_ISLAND = 4;

  private int Islets => draft.Size < SMALLEST_SIZE_WITH_ISLETS ? 0 : (int)draft.Tiles / CELLS_PER_ISLET;

  public void Raise(float share) {
    var land = (int)((int)draft.Tiles * share * Vary(LAND_VARIETY)) - (Islets * 2);
    var wanted = Math.Max(draft.Players.Count, (int)MathF.Round(land / (float)CONTINENT_SIZE));
    var count = Math.Clamp(wanted, 1, Math.Max(1, land / MIN_CONTINENT_SIZE));
    var middle = (draft.Size - 1) * 0.5f;
    var hearts = draft.Type == MapType.Pangea ? [(middle, middle)] : SpreadHearts(count);
    var shares = hearts.Select(_ => Vary(SIZE_VARIETY)).ToArray();
    var quotas = shares.Select(part => Math.Max(1, (int)(land * part / shares.Sum()))).ToArray();

    draft.ForgetContinents();
    Grow(hearts, quotas);
    FillHoles();
    for (var tile = 0u; tile < draft.Tiles; tile++)
      draft.SetKind(tile, draft.Continents[tile] == MapDraft.SEA ? TileKind.Ocean : TileKind.Field);
  }

  private float Vary(float share) => 1f + (((draft.Dice.NextSingle() * 2f) - 1f) * share);

  /// <summary>Scatters the hearts of the continents, then pushes each one towards the middle of the room it has.</summary>
  private (float X, float Y)[] SpreadHearts(int count) {
    var size = (int)draft.Size;
    var hearts = Enumerable.Range(0, count).Select(_ => (X: draft.Dice.NextSingle() * size, Y: draft.Dice.NextSingle() * size)).ToArray();
    for (var step = 0; step < SPREADING; step++) {
      var sums = new (float X, float Y, int Tiles)[count];
      for (var y = 0; y < size; y++) {
        for (var x = 0; x < size; x++) {
          var closest = Enumerable.Range(0, count).MinBy(i => SquaredDistance(hearts[i], x, y));
          var (sumX, sumY, tiles) = sums[closest];
          sums[closest] = (sumX + x, sumY + y, tiles + 1);
        }
      }
      for (var i = 0; i < count; i++) {
        if (sums[i].Tiles > 0) hearts[i] = (sums[i].X / sums[i].Tiles, sums[i].Y / sums[i].Tiles);
      }
    }
    return hearts;
  }

  private static float SquaredDistance((float X, float Y) heart, int x, int y) =>
    ((heart.X - x) * (heart.X - x)) + ((heart.Y - y) * (heart.Y - y));

  /// <summary>
  /// Lets the continents emerge a tile at a time, all together, until each has its share. They never touch: there is always at least a tile
  /// of water in between.
  /// </summary>
  private void Grow((float X, float Y)[] hearts, int[] quotas) {
    var continents = draft.Continents;
    var coasts = new Noise(draft.Dice, draft.Size, Math.Max(3f, (int)draft.Size / 3.2f));
    var coves = new Noise(draft.Dice, draft.Size, Math.Max(5f, (int)draft.Size / 1.8f));
    var tiles = new int[hearts.Length];
    var shores = hearts.Select(heart => new HashSet<uint> { draft.Grid.GridPositionToIndex((int)heart.X, (int)heart.Y) }).ToArray();

    float Score(int continent, uint tile) {
      draft.Grid.IndexToGridPosition(tile, out var x, out var y);
      var around = draft.Around(tile, 1).Count(next => continents[next] == continent);
      var radius = MathF.Sqrt(quotas[continent] / MathF.PI);
      return (RUGGEDNESS * ((coasts.At(x, y) * 0.7f) + (coves.At(x, y) * 0.3f))) -
             (MathF.Sqrt(SquaredDistance(hearts[continent], (int)x, (int)y)) / radius) + (COMPACTNESS * around) -
             (draft.DistanceToEdge(tile) > 0 ? 0f : draft.Type == MapType.Pangea ? PANGEA_EDGE_PENALTY : EDGE_PENALTY);
    }

    bool IsFree(int continent, uint tile) => continents[tile] == MapDraft.SEA &&
      draft.Around(tile, 1).All(next => continents[next] == MapDraft.SEA || continents[next] == continent);

    while (true) {
      // The one that is the farthest from what it should become goes first.
      var next = -1;
      for (var i = 0; i < hearts.Length; i++) {
        shores[i].RemoveWhere(tile => !IsFree(i, tile));
        if (shores[i].Count > 0 && tiles[i] < quotas[i] && (next < 0 || (float)tiles[i] / quotas[i] < (float)tiles[next] / quotas[next]))
          next = i;
      }
      if (next < 0) return;
      var emerging = shores[next].MaxBy(tile => Score(next, tile));
      continents[emerging] = next;
      tiles[next]++;
      // Only through the sides: land that touches at a corner is not land that one can walk on.
      foreach (var beside in draft.Around(emerging, 1).Where(tile => draft.IsBeside(emerging, tile))) shores[next].Add(beside);
    }
  }

  /// <summary>Ponds of a single tile are the rivers' business, not the coasts'.</summary>
  private void FillHoles() {
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (draft.Continents[tile] != MapDraft.SEA) continue;
      var shores = draft.Around(tile, 1).Where(next => draft.IsBeside(tile, next)).Select(next => draft.Continents[next]).ToList();
      if (!shores.Contains(MapDraft.SEA)) draft.Continents[tile] = shores[^1];
    }
  }

  /// <summary>Puts some villages out at sea, each with a strip of land that leads nowhere.</summary>
  public void RaiseIslets() {
    for (var left = Islets; left > 0; left--) {
      if (PlaceVillageAtSea() is not { } village) return;
      var beaches = draft.Around(village, 1).ToList();
      for (var tries = draft.Dice.Next(1, ISLET_NEIGHBORS + 1); tries > 0; tries--) {
        var beach = draft.Pick(beaches);
        if (draft.Around(beach, 1).All(next => !draft.IsLand(next) || draft.Distance(next, village) <= 1)) draft.Raise(beach);
      }
    }
  }

  /// <summary>
  /// A water world: villages out at sea, each on an island of its own that is small and has no regular shape. They keep a distance from
  /// each other, and only stop when there is no room or there are enough.
  /// </summary>
  public void ScatterIslands() {
    for (var left = (int)draft.Tiles / CELLS_PER_ISLAND; left > 0; left--) {
      if (PlaceVillageAtSea() is not { } village) return;
      var island = new List<uint> { village };
      for (var tiles = draft.Dice.Next(MIN_ISLAND, MAX_ISLAND + 1); island.Count < tiles;) {
        // Tiles with more neighbors are there more than once: islands come out round rather than long.
        var shore = island.SelectMany(tile => draft.Around(tile, 1).Where(next => draft.IsBeside(tile, next)))
          .Where(next => draft.Distance(next, village) <= 2 && !island.Contains(next) && IsLonely(next, island)).ToList();
        if (shore.Count == 0) break;
        var emerging = draft.Pick(shore);
        draft.Raise(emerging);
        island.Add(emerging);
      }
    }
  }

  /// <summary>A village where there is only sea around; null when there is no room for another one.</summary>
  private uint? PlaceVillageAtSea() {
    var spots = new List<uint>();
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (draft.IsRoomForVillage(tile) && draft.CountLand(tile, 1) == 0) spots.Add(tile);
    }
    if (spots.Count == 0 || !draft.HasRoomForCities) return null;
    var village = draft.Pick(spots);
    draft.PlaceVillage(village);
    return village;
  }

  /// <summary>Whether a tile of the sea only touches the land of its own island.</summary>
  private bool IsLonely(uint tile, List<uint> island) => !draft.IsLand(tile) && draft.Grid[tile].Owner == 0 &&
    draft.Around(tile, 1).All(next => !draft.IsLand(next) || island.Contains(next));
}
