namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Matches that began under older rules, brought up to date when they are opened.</summary>
internal static class OldMatches {
  /// <summary>The first snapshots with a note for every troop, and with the age of the buildings.</summary>
  private const int NOTES = 2;
  /// <summary>The first ones from after the tribes got all of their own rules.</summary>
  private const int EVERY_TRIBE_ITS_OWN = 3;
  /// <summary>The first ones in which a city takes all of its land along, and in which that freezes under Polaris.</summary>
  private const int LAND_GOES_WITH_ITS_CITY = 4;
  private const uint OLD_FUNGI_LEVELS = 3;

  /// <summary>
  /// Technologies that had another name, or that were in the place of another one: what they are now called for everybody.
  /// </summary>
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

  /// <summary>What a technology in a match of some version is called today.</summary>
  public static string TechNow(int version, TribeType tribe, string tech) =>
    version < EVERY_TRIBE_ITS_OWN ? _oldTechs.GetValueOrDefault((tribe, tech), tech) : tech;

  public static void BringUpToDate(Game game, GameSnapshot saved) {
    if (saved.Version < NOTES) FillInTheNotes(game, saved);
    foreach (var (head, segments) in saved.CentipedeChains ?? []) Mend(game.Board, head, segments ?? []);
    foreach (var player in game.Players) {
      // Only the capitals that are still in the right hands can be told from any other city.
      if (game.Started && game.FindCity(player.Capital) == null)
        player.Capital = game.CityIdsOf(player.Id).FirstOrDefault(id => game.Cities[id].Capital);
    }
    if (saved.Version < EVERY_TRIBE_ITS_OWN) BringLandUpToDate(game);
    if (saved.Version < LAND_GOES_WITH_ITS_CITY && game is { Started: true, Over: false }) HandLandOver(game);
    for (var i = 0; i < saved.Players.Count; i++) {
      if (saved.Players[i].Lighthouses == null) FindLighthouses(game, game.Players[i]);
    }
    if (game is { Started: true, Over: false }) ShareLighthouses(game);
  }

  /// <summary>
  /// Passengers had a list of their own, and nobody wrote down when something was built: whatever stands there begins to age now.
  /// </summary>
  private static void FillInTheNotes(Game game, GameSnapshot saved) {
    for (var index = 0u; index < saved.Tiles.Length; index++) {
      if (saved.CarriedTypes is { Length: > 0 } carried && carried[index] != 0)
        game.Board.ModifyTroopNote(index, (ref TroopNote note) => note.Carried = (TroopType)(carried[index] - 1));
      if (saved.BuiltTurns == null && game.Grid[index] is { Kind: not TileKind.Village, Building: not 0 })
        game.Board.SetBuiltTurn(index, Math.Max(1, saved.Turn));
    }
  }

  /// <summary>
  /// Puts a centipede together. Older matches could lose the head on a ship, or a piece along the way: whatever is still in one piece goes
  /// on.
  /// </summary>
  private static void Mend(Board board, uint head, uint[] segments) {
    var troops = board.Troops;
    bool IsPart(uint index, TroopType type) => index < troops.Size * troops.Size && troops[index].IsValid() && troops[index].Type == type;

    var tail = segments.Where(index => IsPart(index, TroopType.Segment)).ToList();
    if (tail.Count == 0) return;
    var isWhole = IsPart(head, TroopType.Centipede);
    var first = isWhole ? head : tail[0];
    var parts = tail.TakeWhile(index => troops[index].Player == troops[first].Player).Select(board.Grid.IndexToGridPosition).ToList();
    if (!isWhole) board.GrowHead(parts);
    else if (parts.Count > 0) board.Tie(board.Grid.IndexToGridPosition(head), parts);
    board.LineUp(board.Grid.IndexToGridPosition(first));
  }

  /// <summary>
  /// Gives every city the land that whoever had it before has kept, and lets everything that Polaris own freeze at last. It's done only
  /// once: where somebody breaks the ice after that, it stays broken.
  /// </summary>
  private static void HandLandOver(Game game) {
    for (var index = 0u; index < game.Grid.Size * game.Grid.Size; index++) {
      if (game.FindCity((uint)game.Grid[index].City) is not { Owner: > 0 and var id } || game[id] is not { } owner) continue;
      game.Grid.ModifyTile(index, (ref Tile tile) => tile.Owner = id);
      game.RevealAround(owner, game.Grid.IndexToGridPosition(index), radius: 0, isStart: true);
      if (owner.Tribe.BringsFrost()) game.Freeze(game.Grid.IndexToGridPosition(index), owner.Tribe);
      if (owner.Tribe.GrowsFungi()) game.TakeOverFarm(index);
    }
  }

  /// <summary>
  /// Writes the land down in today's way. Algae are no building any more, a clathrus doesn't live in the water, mountains and cities stay
  /// dry, and whatever has no number of its own has its name on its tile.
  /// </summary>
  private static void BringLandUpToDate(Game game) {
    var (grid, board) = (game.Grid, game.Board);
    for (var index = 0u; index < grid.Size * grid.Size; index++) {
      var (tile, position) = (grid[index], grid.IndexToGridPosition(index));
      if (tile.Kind is TileKind.Mountain or TileKind.Village && board.GetOverlay(index) == TileOverlay.Flooded)
        board.SetOverlay(position, TileOverlay.None);
      if (tile.Kind == TileKind.Village) continue;

      var isWater = TroopMovement.IsWater(tile);
      if (isWater && tile.Building is (int)WaterTileBuilding.Algae or (int)WaterTileBuilding.Clathrus) {
        if (tile.Building == (int)WaterTileBuilding.Clathrus && game[tile.Owner] is { } owner)
          owner.Stars += (int)(game.Buildings[BuildingType.Clathrus]?.Cost ?? 0);
        grid.ModifyTile(position, (ref Tile t) => t.Building = 0);
        board.SetBuiltTurn(index, 0);
      }
      else if (tile.Building == (int)FieldTileBuilding.Other) {
        // The mark of a mycelium was in the place of the resource.
        var isMycelium = !isWater && tile.Modifier == 3;
        grid.ModifyTile(position, (ref Tile t) => {
          if (isMycelium) t.Modifier = 0;
          t.SetCustomData(new SiteData { Building = isMycelium ? BuildingType.Mycelium : BuildingType.IceBank });
        });
      }
      else if (Construction.TypeAt(game, position) == BuildingType.Fungi) {
        var built = board.GetBuiltTurn(index);
        var age = game.Turn > built ? game.Turn - built : 0;
        grid.ModifyTile(position, (ref Tile t) => t.SetCustomData(new SiteData { Level = Math.Min(OLD_FUNGI_LEVELS, 1 + age) }));
      }
    }
    // Cymanti have a cult now where the others have an altar: whoever has earned one and not built it yet gets the other.
    var (altar, cult) = (Monuments.Bit(Wonder.AltarOfPeace), Monuments.Bit(Wonder.CultOfCiru));
    foreach (var player in game.Players) {
      if (player.Tribe.GrowsFungi() && (player.MonumentsReady & ~player.MonumentsBuilt & altar) != 0)
        player.MonumentsReady = (player.MonumentsReady & ~altar) | cult;
    }
  }

  /// <summary>
  /// In matches from before there were lighthouses, whoever has been in a corner already has seen the one that is there now.
  /// </summary>
  private static void FindLighthouses(Game game, PlayerState player) {
    foreach (var index in player.ExploredTiles) player.Lighthouses |= Monuments.LighthouseAt(game, game.Grid.IndexToGridPosition(index));
  }

  /// <summary>Team mates see the same light. There was a time when they had to find it themselves.</summary>
  private static void ShareLighthouses(Game game) {
    foreach (var player in game.Players) {
      for (var corner = 0; corner < Monuments.LIGHTHOUSES; corner++) {
        if ((player.Lighthouses & (1u << corner)) != 0) game.FindLighthouse(player, 1u << corner);
      }
    }
  }
}
