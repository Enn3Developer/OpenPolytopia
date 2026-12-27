namespace OpenPolytopia.Common.Maps;

using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Hides the things that are worth a detour: ruins on land and at sea, starfish, and kelp for those who know what to do with it.
/// </summary>
internal sealed class TreasurePlacer(MapDraft draft) {
  private const int TILES_PER_RUIN = 40;
  private const int SEA_PER_STARFISH = 25;
  private const int STARFISH_SPACING = 2;
  /// <summary>How much of the open sea around cities and villages has kelp.</summary>
  private const float KELP_RATE = 0.6f;

  public void Place() {
    HideRuins();
    ScatterStarfish();
    // Kelp comes after everything else, so that nothing else changes because of it.
    if (draft.Players.Any(player => player.Tribe.LivesInWater())) GrowKelp();
  }

  /// <summary>Away from the cities and from each other, up to a third of them at sea.</summary>
  private void HideRuins() {
    var total = (int)draft.Tiles / TILES_PER_RUIN;
    var (left, atSea) = (total, total / 3);
    for (var tries = total * 30; left > 0 && tries > 0; tries--) {
      var tile = (uint)draft.Dice.Next(0, (int)draft.Tiles);
      if (draft.Grid[tile] is not { Ruin: false, Modifier: 0, Kind: not TileKind.Village } || draft.ZoneOf(tile) >= Zone.Territory)
        continue;
      if (draft.IsLighthouse(tile) || (!draft.IsLand(tile) && atSea == 0) || draft.Around(tile, 1).Any(next => draft.Grid[next].Ruin))
        continue;
      draft.Grid.ModifyTile(tile, (ref Tile t) => t.Ruin = true);
      left--;
      if (!draft.IsLand(tile)) atSea--;
    }
  }

  /// <summary>Scatters starfish over the sea, away from land that somebody starts on, from the lighthouses and from each other.</summary>
  private void ScatterStarfish() {
    var sea = new List<uint>();
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (!draft.IsLand(tile)) sea.Add(tile);
    }
    var free = sea.Where(tile => draft.Grid[tile] is { Modifier: 0, Ruin: false } && draft.ZoneOf(tile) < Zone.Territory).ToList();
    for (var left = sea.Count / SEA_PER_STARFISH; left > 0 && free.Count > 0;) {
      var tile = draft.Pick(free);
      free.Remove(tile);
      if (draft.IsLighthouse(tile) || draft.Around(tile, 1).Any(draft.IsLighthouse) || draft.Around(tile, STARFISH_SPACING).Any(IsStarfish))
        continue;
      draft.Grid.ModifyTile(tile, (ref Tile t) => t.Modifier = (int)WaterTileModifier.Star);
      left--;
    }
  }

  private bool IsStarfish(uint tile) => !draft.IsLand(tile) && draft.Grid[tile].Modifier == (int)WaterTileModifier.Star;

  private void GrowKelp() {
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (draft.ZoneOf(tile) is not (Zone.Territory or Zone.Border) || draft.IsLighthouse(tile)) continue;
      if (draft.Grid[tile] is { Kind: TileKind.Ocean, Modifier: 0, Ruin: false } && draft.Dice.NextSingle() < KELP_RATE)
        draft.Grid.ModifyTile(tile, (ref Tile t) => t.Modifier = (int)OceanTileModifier.Kelp);
    }
  }
}
