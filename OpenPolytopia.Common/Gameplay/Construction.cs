namespace OpenPolytopia.Common.Gameplay;

using System;
using Godot;

/// <summary>What can be built where, and what it gives.</summary>
public static class Construction {
  private const uint MAX_TEMPLE_LEVEL = 5;
  private const uint TURNS_PER_TEMPLE_LEVEL = 3;
  /// <summary>Turns between two animals that a sanctuary calls.</summary>
  public const uint SANCTUARY_PERIOD = 3;
  /// <summary>Fungi get a level taller every turn, up to this one.</summary>
  public const uint MAX_FUNGI_LEVEL = 3;
  /// <summary>Health that a mycelium gives to the units around it at the end of their turn.</summary>
  public const uint MYCELIUM_HEALTH = 4;
  /// <summary>What a tile has in place of a resource when a mycelium, and not an ice bank, stands on it.</summary>
  private const int MYCELIUM_MODIFIER = 3;

  private static readonly BuildingType[] _types = Enum.GetValues<BuildingType>();

  /// <summary>Whether a player can put up a building on a tile, and if not, why.</summary>
  public static GameActionResult Check(IMatch match, int playerId, Vector2I position, BuildingType type) {
    if (!match.IsInside(position)) return GameActionResult.InvalidPosition;
    if (match.Buildings[type] is not { } building) return GameActionResult.InvalidBuilding;
    if (!building.IsFor(match.TribeOf(playerId))) return GameActionResult.TechLocked;

    var place = CheckPlace(match, playerId, position, type, building);
    if (place != GameActionResult.Ok) return place;
    if (building.Wonder != Wonder.None) return Monuments.CheckBuild(match, playerId, building.Wonder);
    if (building.RequiredTech != null && !match.Unlocks(playerId, building.RequiredTech))
      return GameActionResult.TechLocked;
    if (type is not (BuildingType.Road or BuildingType.Bridge)) {
      var cityId = (uint)match.Grid[position].City;
      if (type == BuildingType.IceBank && HasIceBank(match, playerId)) return GameActionResult.BuildingAlreadyInCity;
      if (building.UniquePerCity && CityHas(match, cityId, type)) return GameActionResult.BuildingAlreadyInCity;
      if (type == BuildingType.Market && MarketStars(match, position) == 0) return GameActionResult.MissingResource;
    }
    return match.StarsOf(playerId) < (int)building.Cost ? GameActionResult.NotEnoughStars : GameActionResult.Ok;
  }

  /// <summary>Whether the ground suits a building, before asking who owns what.</summary>
  private static bool Suits(IMatch match, int playerId, Vector2I position, BuildingType type, Building building) {
    var tile = match.Grid[position];
    var overlay = match.GetOverlay(position);
    var isWater = TroopMovement.IsWater(tile);
    return type switch {
      BuildingType.Road => tile.Kind is TileKind.Field or TileKind.Forest,
      BuildingType.Bridge => BridgeDirectionAt(match, playerId, position) != null,
      BuildingType.WaterTemple or BuildingType.Clathrus or BuildingType.Atoll => isWater,
      // Fungi take the place of the trees that the spores have eaten.
      BuildingType.Fungi => tile.Kind == TileKind.Field || (tile.Kind == TileKind.Forest && overlay == TileOverlay.Spores),
      BuildingType.Mycelium =>
        tile.Kind is TileKind.Field or TileKind.Forest && tile.Modifier == 0 && !tile.Ruin,
      BuildingType.Outpost => isWater && overlay == TileOverlay.Ice,
      BuildingType.Algae => isWater && overlay is not (TileOverlay.Ice or TileOverlay.Algae),
      BuildingType.IceBank => tile.Kind == building.Kind || (isWater && overlay == TileOverlay.Ice),
      _ when building.Wonder != Wonder.None =>
        tile.Kind is TileKind.Field or TileKind.Water && tile.Modifier == 0 && !tile.Ruin && !tile.Roads,
      _ => tile.Kind == building.Kind,
    };
  }

  private static GameActionResult CheckPlace(IMatch match, int playerId, Vector2I position, BuildingType type,
    Building building) {
    var tile = match.Grid[position];
    // Nobody works in the fog, and nobody gets to know what is in there by trying.
    if (type is BuildingType.Road or BuildingType.Bridge && !IsExplored(match, playerId, position))
      return GameActionResult.WrongTile;
    if (!Suits(match, playerId, position, type, building)) return GameActionResult.WrongTile;
    if (type is BuildingType.Road or BuildingType.Bridge) {
      if (tile.Roads) return GameActionResult.WrongTile;
      return tile.Owner == playerId || tile.Owner == 0 ? GameActionResult.Ok : GameActionResult.TileNotOwned;
    }

    if (tile.Owner != playerId) return GameActionResult.TileNotOwned;
    if (tile.City == 0 || match.FindCity((uint)tile.City) is not { } city || city.Owner != playerId)
      return GameActionResult.TileNotInCity;
    if (tile.Building != 0 || tile.Wonder != Wonder.None || (tile.Roads && tile.Kind == TileKind.Water))
      return GameActionResult.TileOccupied;
    return HasResource(match, position, type, building) ? GameActionResult.Ok : GameActionResult.MissingResource;
  }

  private static bool HasResource(IMatch match, Vector2I position, BuildingType type, Building building) {
    var tile = match.Grid[position];
    if (type == BuildingType.Fungi) return HasSpores(match, position);
    if (type == BuildingType.AquaFarm) return HasKelp(tile);
    return building.RequiresResource == ResourceType.None ||
           (BuildingManager.TryGetResourceTile(building.RequiresResource, out _, out var modifier) &&
            tile.Modifier == modifier);
  }

  /// <summary>Population a building brings to its city, neighbors included; for fungi, what they have brought so far.</summary>
  public static uint PopulationOf(IMatch match, Vector2I position, BuildingType type) =>
    match.Buildings[type] is { } building
      ? (building.Population * (type == BuildingType.Fungi ? FungiLevel(match, position) : 1)) +
        (building.AdjacentPopulation * (uint)CountAround(match, position, building.AdjacentTo))
      : 0u;

  /// <summary>Whether Cymanti fungi would grow on a tile: other tribes only see a crop, or a stain, there.</summary>
  public static bool HasSpores(IMatch match, Vector2I position) =>
    match.GetOverlay(position) == TileOverlay.Spores ||
    match.Grid[position] is { Kind: TileKind.Field, Modifier: (int)FieldTileModifier.Crop };

  /// <summary>How tall fungi are: a level more for every turn since somebody planted them.</summary>
  public static uint FungiLevel(IMatch match, Vector2I position) {
    var planted = match.GetBuiltTurn(position);
    return planted == 0 || match.Turn < planted ? 1 : Math.Min(MAX_FUNGI_LEVEL, 1 + match.Turn - planted);
  }

  /// <summary>The building that stands on a tile.</summary>
  public static BuildingType? TypeAt(IMatch match, Vector2I position) {
    var tile = match.Grid[position];
    if (tile.Wonder != Wonder.None) return Monuments.BuildingOf(tile.Wonder);
    if (tile.Building == 0) return null;
    var kind = tile.Kind == TileKind.Ocean ? TileKind.Water : tile.Kind;
    if (IsMycelium(tile)) return BuildingType.Mycelium;
    if (IsIceBank(tile)) return BuildingType.IceBank;
    if (IsAquaFarm(tile)) return BuildingType.AquaFarm;
    if (IsAtoll(tile)) return BuildingType.Atoll;
    // Fungi and farms look the same to the tile: who owns the land tells them apart.
    if (kind == TileKind.Field && tile.Building == (int)FieldTileBuilding.Farm)
      return match.TribeOf(tile.Owner) == TribeType.Cymanti ? BuildingType.Fungi : BuildingType.Farm;
    foreach (var type in _types) {
      if (match.Buildings[type] is { TileBuilding: not 0 } building && building.Kind == kind &&
          building.TileBuilding == tile.Building)
        return type;
    }
    return null;
  }

  /// <summary>Level of a building: how many others feed a windmill, a sawmill or a forge, how tall fungi are.</summary>
  public static int LevelOf(IMatch match, Vector2I position) => TypeAt(match, position) switch {
    BuildingType.Fungi => (int)FungiLevel(match, position),
    { } type when match.Buildings[type] is { AdjacentTo: { } feeder } => CountAround(match, position, feeder),
    _ => 0,
  };

  /// <summary>Stars a building earns every turn.</summary>
  public static int StarsAt(IMatch match, Vector2I position) {
    var tile = match.Grid[position];
    if (IsMarket(tile)) return MarketStars(match, position);
    if (IsClathrus(tile)) return ClathrusStars(match, tile.Owner, position);
    return IsSanctuary(tile) ? SanctuaryStars(match, position) : 0;
  }

  /// <summary>A clathrus earns a star for all the algae around it, in the waters of friends.</summary>
  public static int ClathrusStars(IMatch match, int playerId, Vector2I position) {
    var stars = 0;
    foreach (var neighbor in match.NeighborsOf(position)) {
      var owner = match.Grid[neighbor].Owner;
      if (owner != 0 && match.AreFriends(playerId, owner) && match.GetOverlay(neighbor) == TileOverlay.Algae) stars++;
    }
    return stars;
  }

  /// <summary>A market earns a star for every level of the workshops around it.</summary>
  public static int MarketStars(IMatch match, Vector2I position) {
    var stars = 0;
    foreach (var neighbor in match.NeighborsOf(position)) {
      if (TypeAt(match, neighbor) != BuildingType.Fungi) stars += LevelOf(match, neighbor);
    }
    return Economy.ClampMarket(stars);
  }

  /// <summary>A sanctuary earns a star for every wild animal around it.</summary>
  public static int SanctuaryStars(IMatch match, Vector2I position) {
    var stars = 0;
    foreach (var neighbor in match.NeighborsOf(position)) {
      var tile = match.Grid[neighbor];
      if (tile.Kind == TileKind.Forest && tile.Modifier == (int)ForestTileModifier.Animal) stars++;
    }
    return stars;
  }

  /// <summary>A temple grows a level every few turns.</summary>
  public static uint TempleLevel(IMatch match, Vector2I position) {
    var built = match.GetBuiltTurn(position);
    if (built == 0 || match.Turn < built) return 1;
    return Math.Min(MAX_TEMPLE_LEVEL, 1 + ((match.Turn - built) / TURNS_PER_TEMPLE_LEVEL));
  }

  /// <summary>Whether a temple of a certain age gets a new level right on this turn.</summary>
  public static bool GrowsNow(uint age) =>
    age % TURNS_PER_TEMPLE_LEVEL == 0 && age / TURNS_PER_TEMPLE_LEVEL < MAX_TEMPLE_LEVEL;

  public static bool IsTemple(IMatch match, Vector2I position) =>
    TypeAt(match, position) is { } type && match.Buildings[type] is { IsTemple: true };

  /// <summary>
  /// Which way a bridge would run over a tile of shallow water: it needs land on both sides, as far as the builder has
  /// seen, and follows roads if it can.
  /// </summary>
  public static BridgeDirection? BridgeDirectionAt(IMatch match, int playerId, Vector2I position) {
    var tile = match.Grid[position];
    if (tile.Kind != TileKind.Water || tile.Building != 0 || tile.Wonder != Wonder.None) return null;
    var horizontal = SpanWorth(match, playerId, position, Vector2I.Left, Vector2I.Right);
    var vertical = SpanWorth(match, playerId, position, Vector2I.Up, Vector2I.Down);
    if (horizontal == 0 && vertical == 0) return null;
    return horizontal >= vertical ? BridgeDirection.Horizontal : BridgeDirection.Vertical;
  }

  private static int SpanWorth(IMatch match, int playerId, Vector2I position, Vector2I one, Vector2I other) {
    if (!match.IsInside(position + one) || !match.IsInside(position + other)) return 0;
    var (a, b) = (match.Grid[position + one], match.Grid[position + other]);
    if (!TroopMovement.IsGround(a) || !TroopMovement.IsGround(b)) return 0;
    if (!IsExplored(match, playerId, position + one) || !IsExplored(match, playerId, position + other)) return 0;
    return 1 + TroopMovement.IsRoad(a).ToInt() + TroopMovement.IsRoad(b).ToInt();
  }

  private static bool IsExplored(IMatch match, int playerId, Vector2I position) =>
    match.ExploredBy(playerId)(match.Grid.GridPositionToIndex(position));

  public static bool IsMarket(Tile tile) =>
    tile.Kind == TileKind.Field && tile.Building == (int)FieldTileBuilding.Market;

  public static bool IsClathrus(Tile tile) =>
    TroopMovement.IsWater(tile) && tile.Building == (int)WaterTileBuilding.Clathrus;

  /// <summary>The crops of the sea, that only Aquarion farm.</summary>
  public static bool HasKelp(Tile tile) => tile is { Kind: TileKind.Ocean, Modifier: (int)OceanTileModifier.Kelp };

  /// <summary>
  /// Aqua farms and atolls share a number, the last one that water has. The kelp tells them apart: a farm stays in the
  /// middle of it, and an atoll takes its place.
  /// </summary>
  public static bool IsAquaFarm(Tile tile) => HasKelp(tile) && tile.Building == (int)OceanTileBuilding.Reef;

  public static bool IsAtoll(Tile tile) =>
    TroopMovement.IsWater(tile) && tile.Building == (int)WaterTileBuilding.Reef && !HasKelp(tile);

  public static bool IsSanctuary(Tile tile) =>
    tile.Kind == TileKind.Forest && tile.Building == (int)ForestTileBuilding.Sanctuary;

  /// <summary>Ice banks stand on fields and on frozen water alike, always with the same number.</summary>
  public static bool IsIceBank(Tile tile) => tile.Building == (int)FieldTileBuilding.Altar && !IsMycelium(tile) &&
    tile.Kind is TileKind.Field or TileKind.Water or TileKind.Ocean;

  /// <summary>
  /// A mycelium shares its number with the ice bank, because fields have none left. It works for whoever has the land,
  /// so the tribe of the owner can't tell them apart: the mark that <see cref="Plant"/> leaves does.
  /// </summary>
  public static bool IsMycelium(Tile tile) => tile is {
    Kind: TileKind.Field or TileKind.Forest, Building: (int)FieldTileBuilding.Altar, Modifier: MYCELIUM_MODIFIER
  };

  public static void Plant(ref Tile tile) =>
    (tile.Building, tile.Modifier) = ((int)FieldTileBuilding.Altar, MYCELIUM_MODIFIER);

  public static bool HasIceBank(IMatch match, int playerId) {
    var cells = match.Grid.Size * match.Grid.Size;
    for (var index = 0u; index < cells; index++) {
      if (match.Grid[index].Owner == playerId && IsIceBank(match.Grid[index])) return true;
    }
    return false;
  }

  public static int CountAround(IMatch match, Vector2I position, BuildingType? type) {
    if (type == null || match.Buildings[type.Value] is not { } building) return 0;
    var count = 0;
    foreach (var neighbor in match.NeighborsOf(position)) {
      var tile = match.Grid[neighbor];
      if ((tile.Kind == building.Kind && tile.Building == building.TileBuilding) ||
          (type == BuildingType.Farm && IsAquaFarm(tile)))
        count++;
    }
    return count;
  }

  private static bool CityHas(IMatch match, uint cityId, BuildingType type) {
    var cells = match.Grid.Size * match.Grid.Size;
    for (var index = 0u; index < cells; index++) {
      if (match.Grid[index].City == (int)cityId && TypeAt(match, match.Grid.IndexToGridPosition(index)) == type)
        return true;
    }
    return false;
  }
}
