namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;

/// <summary>Matches that began before the tribes got all of their own rules, brought up to date when they are opened.</summary>
public partial class Game {
  /// <summary>The first snapshots that were written with those rules.</summary>
  private const int EVERY_TRIBE_ITS_OWN = 3;
  private const uint OLD_FUNGI_LEVELS = 3;

  /// <summary>Technologies that had another name, or that were in the place of another one: what they are now called for everybody.</summary>
  private static readonly Dictionary<(TribeType Tribe, string Tech), string> _oldTechs = new() {
    [(TribeType.Elyrion, "sanctuary")] = TechIds.FORESTRY,
    [(TribeType.Elyrion, "dragon_taming")] = TechIds.CHIVALRY,
    [(TribeType.Polaris, "polarism")] = TechIds.RAMMING,
    [(TribeType.Polaris, "ice_fortress")] = TechIds.NAVIGATION,
    [(TribeType.Polaris, "ice_bank")] = TechIds.TRADE,
    [(TribeType.Aquarion, "waterways")] = TechIds.RIDING,
    [(TribeType.Aquarion, "tridentions")] = TechIds.CHIVALRY,
    [(TribeType.Cymanti, "mycelium")] = TechIds.ORGANIZATION,
    [(TribeType.Cymanti, "fungi")] = TechIds.FARMING,
    [(TribeType.Cymanti, "hexapods")] = TechIds.RIDING,
    [(TribeType.Cymanti, "raychi")] = TechIds.SAILING,
    [(TribeType.Cymanti, "doomux")] = TechIds.CHIVALRY,
  };

  private static string TechNow(int version, TribeType tribe, string tech) =>
    version < EVERY_TRIBE_ITS_OWN ? _oldTechs.GetValueOrDefault((tribe, tech), tech) : tech;

  /// <summary>
  /// Writes the land down in today's way. Algae are no building any more, a clathrus doesn't live in the water, mountains and cities
  /// stay dry, and whatever has no number of its own has its name on its tile.
  /// </summary>
  private void BringLandUpToDate() {
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      var (tile, position) = (Grid[index], Grid.IndexToGridPosition(index));
      if (tile.Kind is TileKind.Mountain or TileKind.Village && GetOverlay(index) == TileOverlay.Flooded) SetOverlay(position, TileOverlay.None);
      if (tile.Kind == TileKind.Village) continue;

      var isWater = TroopMovement.IsWater(tile);
      if (isWater && tile.Building is (int)WaterTileBuilding.Algae or (int)WaterTileBuilding.Clathrus) {
        if (tile.Building == (int)WaterTileBuilding.Clathrus && this[tile.Owner] is { } owner) owner.Stars += (int)(Buildings[BuildingType.Clathrus]?.Cost ?? 0);
        Grid.ModifyTile(position, (ref Tile t) => t.Building = 0);
        _builtTurns[index] = 0;
      }
      else if (tile.Building == (int)FieldTileBuilding.Other) {
        // The mark of a mycelium was in the place of the resource.
        var isMycelium = !isWater && tile.Modifier == 3;
        Grid.ModifyTile(position, (ref Tile t) => {
          if (isMycelium) t.Modifier = 0;
          t.SetCustomData(new SiteData { Building = isMycelium ? BuildingType.Mycelium : BuildingType.IceBank });
        });
      }
      else if (Construction.TypeAt(this, position) == BuildingType.Fungi) {
        var age = Turn > _builtTurns[index] ? Turn - _builtTurns[index] : 0;
        Grid.ModifyTile(position, (ref Tile t) => t.SetCustomData(new SiteData { Level = Math.Min(OLD_FUNGI_LEVELS, 1 + age) }));
      }
    }
    // Cymanti have a cult now where the others have an altar: whoever has earned one and not built it yet gets the other.
    var (altar, cult) = (Monuments.Bit(Wonder.AltarOfPeace), Monuments.Bit(Wonder.CultOfCiru));
    foreach (var player in Players) {
      if (player.Tribe == TribeType.Cymanti && (player.MonumentsReady & ~player.MonumentsBuilt & altar) != 0)
        player.MonumentsReady = (player.MonumentsReady & ~altar) | cult;
    }
  }
}
