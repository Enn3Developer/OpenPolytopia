namespace OpenPolytopia.Common.Maps;

using System;
using System.Collections.Generic;
using System.Linq;
using Gameplay;

/// <summary>Gives everybody a capital, with enough land around it to live on and room for a village that can be reached on foot.</summary>
internal sealed class CapitalPlacer(MapDraft draft) {
  /// <summary>
  /// The land right around a capital, and the smallest island that somebody can start on. In a water world people make do with less.
  /// </summary>
  private const int LEAST_LAND = 5;
  private const int LEAST_ISLAND = 14;
  private const int LEAST_ISLAND_IN_A_WATER_WORLD = 9;
  private const int ISLAND_RADIUS = 2;

  /// <summary>How far away the first village is, and how many places for one there should be.</summary>
  private const int VILLAGE_DISTANCE = 3;
  private const int VILLAGE_ROOM = 3;
  /// <summary>How much of the land around that place comes out of the sea with it.</summary>
  private const float VILLAGE_LAND_RATE = 0.6f;

  public void Place(bool hasContinents) {
    var planner = new HomePlanner(draft);
    var plan = hasContinents ? planner.PlanOnContinents() : [];
    if (plan.Count == 0) plan = planner.PlanOnLand();
    foreach (var player in draft.Players) {
      var number = draft.Capitals.Count;
      var tile = plan.Count > number && IsFree(plan[number]) ? plan[number] : planner.FindSpot();
      draft.PlaceCapital(tile, player);
      // In a water world everybody has an island of their own.
      if (draft.Type == MapType.WaterWorld) draft.Continents[tile] = number + 1;
      RaiseShore(tile);
      draft.DrawBorders(tile);
    }
    foreach (var capital in draft.Capitals) {
      GrowIsland(capital);
      LeaveRoomForVillage(capital);
    }
  }

  private bool IsFree(uint tile) => draft.Grid[tile] is { Kind: not TileKind.Village, Owner: 0 } && draft.ZoneOf(tile) == Zone.Free;

  /// <summary>Nobody starts on a rock in the sea: a few of the tiles right next to a capital are land.</summary>
  private void RaiseShore(uint capital) {
    var land = draft.CountLand(capital, 1);
    var sea = draft.Around(capital, 1).Where(tile => draft.Grid[tile] is { Kind: TileKind.Ocean, Owner: 0 }).ToList();
    while (land < LEAST_LAND && sea.Count > 0) {
      var tile = draft.Pick(sea);
      sea.Remove(tile);
      draft.Raise(tile, capital);
      land++;
    }
  }

  /// <summary>Makes sure that there is something to live on around a capital, even in the middle of the sea.</summary>
  private void GrowIsland(uint capital) {
    var land = draft.LandAround(capital);
    var least = draft.Type == MapType.WaterWorld ? LEAST_ISLAND_IN_A_WATER_WORLD : LEAST_ISLAND;
    while (land.Count < least) {
      var shore = draft.Around(capital, ISLAND_RADIUS)
        .Where(tile => !land.Contains(tile) && draft.Around(tile, 1).Any(land.Contains) && IsOpenTo(capital, tile)).ToList();
      if (shore.Count == 0) return;
      // The closest tiles first, or the island would have holes.
      var nearest = shore.Min(tile => draft.Distance(tile, capital));
      draft.Raise(draft.Pick(shore.Where(tile => draft.Distance(tile, capital) == nearest).ToList()), capital);
      land = draft.LandAround(capital);
    }
  }

  /// <summary>Makes sure that the first village can be reached on foot, with a strip of land where there is only sea.</summary>
  private void LeaveRoomForVillage(uint capital) {
    // Some of these may become mountains later: one is not enough.
    bool IsNear(uint tile) => draft.Distance(tile, capital) <= VillagePlacer.SUBURB_DISTANCE;
    if (draft.LandAround(capital).Count(tile => IsNear(tile) && draft.IsRoomForVillage(tile)) >= VILLAGE_ROOM) return;
    var sites = draft.Around(capital, VILLAGE_DISTANCE)
      .Where(tile => draft.Distance(tile, capital) == VILLAGE_DISTANCE && draft.IsRoomForVillage(tile) && IsOpenTo(capital, tile)).ToList();
    if (sites.Count == 0) return;

    var site = draft.Pick(sites);
    foreach (var tile in WayTo(capital, site)) {
      if (IsOpenTo(capital, tile)) draft.Raise(tile, capital);
    }
    foreach (var tile in draft.Around(site, 1)) {
      if (IsOpenTo(capital, tile) && draft.Dice.NextSingle() < VILLAGE_LAND_RATE) draft.Raise(tile, capital);
    }
  }

  /// <summary>The tiles from a capital to the site of a village, as straight as it gets.</summary>
  private IEnumerable<uint> WayTo(uint capital, uint site) {
    var (from, to) = (draft.Grid.IndexToGridPosition(capital), draft.Grid.IndexToGridPosition(site));
    for (var step = 1; step <= VILLAGE_DISTANCE; step++) {
      yield return draft.Grid.GridPositionToIndex(from.X + (int)Math.Round((to.X - from.X) * step / (float)VILLAGE_DISTANCE),
        from.Y + (int)Math.Round((to.Y - from.Y) * step / (float)VILLAGE_DISTANCE));
    }
  }

  /// <summary>Whether a tile can become land for a capital: nobody else has it, and it doesn't join two continents.</summary>
  private bool IsOpenTo(uint capital, uint tile) {
    bool IsApart(uint next) => draft.Continents[next] == MapDraft.SEA || draft.Continents[next] == draft.Continents[capital];
    var land = draft.Grid[tile];
    return land.Kind != TileKind.Village && (land.Owner == 0 || land.Owner == draft.Grid[capital].Owner) &&
           (draft.Continents.Length == 0 || (IsApart(tile) && draft.Around(tile, 1).All(IsApart)));
  }
}
