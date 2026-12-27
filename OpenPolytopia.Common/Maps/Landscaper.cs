namespace OpenPolytopia.Common.Maps;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Gives the land its looks: everybody's surroundings are those of their tribe, with ponds, mountains and forests where the noise puts
/// them. Wherever the sea touches land it's shallow.
/// </summary>
internal sealed class Landscaper(MapDraft draft, TribeCatalog tribes) {
  /// <summary>How much of the land is covered with them, for an average tribe. The rest are fields.</summary>
  public const float FORESTS = 0.38f, MOUNTAINS = 0.14f;
  /// <summary>Nobody wants to live between mountains only.</summary>
  private const int MOUNTAINS_AROUND_A_CAPITAL = 2;
  /// <summary>How many tiles the borders between two landscapes are shifted by the noise, at most half of it to either side.</summary>
  private const float DRIFT = 2.6f;

  public void Shape(float water) {
    var size = (int)draft.Size;
    var (driftX, driftY) = (NoiseOf(Math.Max(2.5f, size / 4.5f)), NoiseOf(Math.Max(2.5f, size / 4.5f)));
    var (woods, trees) = (NoiseOf(Math.Max(3f, size / 4f)), NoiseOf(Math.Max(4.5f, size / 2.2f)));
    var (ridges, peaks) = (NoiseOf(Math.Max(3f, size / 3.8f)), NoiseOf(Math.Max(2.2f, size / 6f)));
    var fields = SettleLandscapes(driftX, driftY, water);
    RaiseMountainsAndForests(fields, woods, trees, ridges, peaks);
    MakeCoastsShallow();
  }

  private Noise NoiseOf(float frequency) => new(draft.Dice, draft.Size, frequency);

  /// <summary>Whose land every tile looks like, and which of them are ponds. Returns what is left of the fields.</summary>
  private List<uint> SettleLandscapes(Noise driftX, Noise driftY, float water) {
    var fields = new List<uint>();
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      var tribe = NeighborOf(tile, driftX, driftY);
      draft.Grid.ModifyTile(tile, (ref Tile t) => t.Biome = tribe);
      if (draft.Grid[tile] is not { Kind: TileKind.Field } field) continue;
      if (field.Owner == 0 && draft.Dice.NextSingle() < water * (tribes[tribe]?.TerrainRate.WaterRate ?? 1f))
        draft.SetKind(tile, TileKind.Water);
      else fields.Add(tile);
    }
    return fields;
  }

  /// <summary>
  /// The tribe that lives closest to a tile. Whoever brings the frost has no land of their own, and only freezes what is around them: the
  /// rest looks like that of whoever is closest, or of Imperius if there is nobody else.
  /// </summary>
  private TribeType NeighborOf(uint tile, Noise driftX, Noise driftY) {
    if (CapitalNextTo(tile) is >= 0 and var home) return draft.Players[home].Tribe;
    draft.Grid.IndexToGridPosition(tile, out var x, out var y);
    var (shiftedX, shiftedY) = (x + ((driftX.At(x, y) - 0.5f) * DRIFT), y + ((driftY.At(x, y) - 0.5f) * DRIFT));
    var (tribe, closest) = (TribeType.Imperius, float.MaxValue);
    for (var i = 0; i < draft.Capitals.Count; i++) {
      if (draft.Players[i].Tribe.BringsFrost()) continue;
      draft.Grid.IndexToGridPosition(draft.Capitals[i], out var capitalX, out var capitalY);
      var (dx, dy) = (shiftedX - capitalX, shiftedY - capitalY);
      var distance = (dx * dx) + (dy * dy);
      if (distance < closest) (closest, tribe) = (distance, draft.Players[i].Tribe);
    }
    return tribe;
  }

  /// <summary>The player whose capital is on a tile or right next to it, or -1.</summary>
  private int CapitalNextTo(uint tile) => draft.Capitals.FindIndex(capital => draft.Distance(tile, capital) <= 1);

  /// <summary>
  /// The highest fields become mountains and the ones with the best soil forests, as many as the tribes there like. How high and how good
  /// is a matter of rank: there are always as many of them, whatever the noise looks like.
  /// </summary>
  private void RaiseMountainsAndForests(List<uint> fields, Noise woods, Noise trees, Noise ridges, Noise peaks) {
    var (heights, soils) = (new float[fields.Count], new float[fields.Count]);
    for (var i = 0; i < fields.Count; i++) {
      draft.Grid.IndexToGridPosition(fields[i], out var x, out var y);
      var ridge = 1f - MathF.Abs((ridges.At(x, y) * 2f) - 1f);
      heights[i] = (ridge * 0.55f) + (peaks.At(x, y) * 0.25f) + (draft.Dice.NextSingle() * 0.20f);
      soils[i] = (woods.At(x, y) * 0.55f) + (trees.At(x, y) * 0.25f) + (draft.Dice.NextSingle() * 0.20f);
    }
    var (heightRanks, soilRanks) = (RanksOf(heights), RanksOf(soils));
    var mountains = new int[draft.Capitals.Count];
    for (var i = 0; i < fields.Count; i++) {
      var rates = tribes[draft.Grid[fields[i]].Biome]?.TerrainRate;
      var home = CapitalNextTo(fields[i]);
      if (heightRanks[i] < MOUNTAINS * (rates?.MountainRate ?? 1f) && (home < 0 || mountains[home] < MOUNTAINS_AROUND_A_CAPITAL)) {
        draft.SetKind(fields[i], TileKind.Mountain);
        if (home >= 0) mountains[home]++;
      }
      else if (soilRanks[i] < FORESTS * (rates?.ForestRate ?? 1f)) {
        draft.SetKind(fields[i], TileKind.Forest);
      }
    }
  }

  /// <summary>Where every number stands among the others: 0 for the largest one, 1 for the smallest.</summary>
  private static float[] RanksOf(float[] numbers) {
    var order = Enumerable.Range(0, numbers.Length).ToArray();
    Array.Sort(order, (a, b) => numbers[b].CompareTo(numbers[a]));
    var ranks = new float[numbers.Length];
    for (var place = 0; place < order.Length; place++) ranks[order[place]] = place / Math.Max(1f, order.Length - 1f);
    return ranks;
  }

  private void MakeCoastsShallow() {
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (draft.Grid[tile].Kind == TileKind.Ocean && draft.Around(tile, 1).Any(draft.IsLand)) draft.SetKind(tile, TileKind.Water);
    }
  }
}
