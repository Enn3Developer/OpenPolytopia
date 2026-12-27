namespace OpenPolytopia.Common.Maps;

using System;
using System.Linq;

/// <summary>
/// Raises land out of the sea wherever some random hills are high enough, for maps where it doesn't matter which piece is which.
/// </summary>
internal sealed class LandBuilder(MapDraft draft) {
  // Land with so few neighbors goes under when the coasts are smoothed, and sea with so many of them is filled up.
  private const int LONELY = 2;
  private const int SURROUNDED = 6;

  public void Raise(Climate climate) {
    for (var tile = 0u; tile < draft.Tiles; tile++) draft.SetKind(tile, TileKind.Ocean);
    var land = (int)(draft.Tiles * climate.Land);
    if (land == 0) return;
    foreach (var tile in Highest(climate.Pull).Take(land)) draft.SetKind(tile, TileKind.Field);
    for (var pass = 0; pass < climate.Smoothing; pass++) {
      if (!SmoothCoasts()) break;
    }
  }

  /// <summary>All the tiles, the highest first.</summary>
  private uint[] Highest(float pull) {
    var size = (int)draft.Size;
    var hills = new Noise(draft.Dice, draft.Size, Math.Max(2.2f, size / 3.5f));
    var slopes = new Noise(draft.Dice, draft.Size, Math.Max(3.5f, size / 6f));
    var stones = new Noise(draft.Dice, draft.Size, Math.Max(5f, size / 10f));
    var middle = Math.Max(0.5f, (size - 1) * 0.5f);
    var heights = new float[draft.Tiles];
    var order = new uint[draft.Tiles];
    for (var y = 0; y < size; y++) {
      for (var x = 0; x < size; x++) {
        var tile = draft.Grid.GridPositionToIndex(x, y);
        var height = (hills.At(x, y) * 0.58f) + (slopes.At(x, y) * 0.29f) + (stones.At(x, y) * 0.13f);
        var (dx, dy) = ((x - middle) / middle, (y - middle) / middle);
        var distance = MathF.Sqrt((dx * dx) + (dy * dy));
        (heights[tile], order[tile]) = (height + ((1f - Math.Clamp(distance, 0f, 1.35f)) * pull), tile);
      }
    }
    Array.Sort(order, (a, b) => heights[b].CompareTo(heights[a]));
    return order;
  }

  /// <summary>Takes away what sticks out and fills up what is nearly closed. Returns whether there was anything to do.</summary>
  private bool SmoothCoasts() {
    var before = new TileKind[draft.Tiles];
    for (var tile = 0u; tile < draft.Tiles; tile++) before[tile] = draft.Grid[tile].Kind;
    var land = before.Count(kind => kind == TileKind.Field);
    var hasChanged = false;
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      var neighbors = draft.Around(tile, 1).Count(next => before[next] == TileKind.Field);
      // There is always some land left, and some sea.
      if (before[tile] == TileKind.Ocean ? neighbors >= SURROUNDED && land < draft.Tiles - 1 : neighbors <= LONELY && land > 1) {
        var kind = before[tile] == TileKind.Ocean ? TileKind.Field : TileKind.Ocean;
        draft.SetKind(tile, kind);
        land += kind == TileKind.Field ? 1 : -1;
        hasChanged = true;
      }
    }
    return hasChanged;
  }
}
