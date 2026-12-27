namespace OpenPolytopia.Common.Maps;

using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Fills the land with villages. Each has a territory of its own, so two of them are never closer than three tiles, and there are as many
/// as fit: no land is left too far from all of them.
/// </summary>
internal sealed class VillagePlacer(MapDraft draft) {
  /// <summary>How many villages everybody finds close to home, and how close.</summary>
  private const int SUBURBS = 2;
  public const int SUBURB_DISTANCE = 4;

  public void Place() {
    // One at a time, so that nobody takes the place of somebody else's.
    for (var round = 0; round < SUBURBS; round++) {
      foreach (var capital in draft.Capitals) {
        var near = SuburbSpots(capital, round == 0);
        if (near.Count > 0 && draft.HasRoomForCities) draft.PlaceVillage(draft.Pick(near));
      }
    }
    while (draft.HasRoomForCities && Spots() is { Count: > 0 } spots) draft.PlaceVillage(draft.Pick(spots));
  }

  /// <summary>Around a capital. The first village is one that can be reached on foot, if there is room for it anywhere.</summary>
  private List<uint> SuburbSpots(uint capital, bool isFirst) {
    var spots = Spots();
    var near = spots.Where(spot => draft.Distance(spot, capital) <= SUBURB_DISTANCE).ToList();
    if (!isFirst) return near;
    var home = draft.LandAround(capital);
    if (near.Where(home.Contains).ToList() is { Count: > 0 } onFoot) return onFoot;
    // Somewhere farther then, or where the mountains have taken all the room there was.
    if (spots.Where(home.Contains).ToList() is { Count: > 0 } farther) return farther;
    var mountains = home.Where(spot => draft.Grid[spot].Kind == TileKind.Mountain && draft.IsRoomForVillage(spot)).ToList();
    return mountains.Count > 0 ? mountains : near;
  }

  /// <summary>Dry land away from the edge of the map and out of reach of the cities that are already there.</summary>
  private List<uint> Spots() {
    var spots = new List<uint>();
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (draft.Grid[tile].Kind is TileKind.Field or TileKind.Forest && draft.IsRoomForVillage(tile)) spots.Add(tile);
    }
    return spots;
  }
}
