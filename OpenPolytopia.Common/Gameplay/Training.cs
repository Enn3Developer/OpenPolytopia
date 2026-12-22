namespace OpenPolytopia.Common.Gameplay;

using Godot;

/// <summary>Which units a city can raise.</summary>
public static class Training {
  public static GameActionResult Check(IMatch match, int playerId, Vector2I city, TroopType type) {
    if (!match.IsInside(city)) return GameActionResult.InvalidPosition;
    if (match.CityAt(city) is not { } data) return GameActionResult.NotACity;
    if (data.Owner != playerId) return GameActionResult.CityNotOwned;
    if (match.Troops[city].IsValid()) return GameActionResult.TileOccupied;
    if (!match.Troops.IsRegistered(type)) return GameActionResult.InvalidTroopType;

    var troop = match.Troops[type];
    if (troop.Cost == 0) return GameActionResult.TroopNotTrainable;
    if (!match.Troops.BelongsTo(match.TribeOf(playerId), type)) return GameActionResult.InvalidTroopType;
    if (troop.RequiredTech != null && !match.Unlocks(playerId, troop.RequiredTech)) return GameActionResult.TechLocked;
    if (troop.Skills.HasSkill(Skill.Water) && !TouchesWater(match, city)) return GameActionResult.WrongTile;
    if (data.Troops >= CapacityOf(data)) return GameActionResult.CityFull;
    return match.StarsOf(playerId) < (int)troop.Cost ? GameActionResult.NotEnoughStars : GameActionResult.Ok;
  }

  /// <summary>Units a city can support.</summary>
  public static int CapacityOf(CityData city) => city.Level + 1;

  /// <summary>Whether a unit that swims would find water outside the city gates.</summary>
  public static bool TouchesWater(IMatch match, Vector2I city) {
    foreach (var neighbor in match.NeighborsOf(city)) {
      if (TroopMovement.IsWater(match.Grid[neighbor]) && match.GetOverlay(neighbor) != TileOverlay.Ice) return true;
    }
    return false;
  }
}
