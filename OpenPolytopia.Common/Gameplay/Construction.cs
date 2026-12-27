namespace OpenPolytopia.Common.Gameplay;

using System;
using Godot;

/// <summary>What can be built where, and what it gives.</summary>
public static class Construction {
  private const uint MAX_TEMPLE_LEVEL = 5;
  private const uint TURNS_PER_TEMPLE_LEVEL = 2;
  /// <summary>Turns between two animals that a sanctuary calls.</summary>
  public const uint SANCTUARY_PERIOD = 3;
  /// <summary>Fungi get a level taller every turn, up to this one. Microbes help them to one more.</summary>
  public const uint FUNGI_LEVELS = 2;
  /// <summary>Health that a mycelium gives to the units around it at the end of their turn.</summary>
  public const uint MYCELIUM_HEALTH = 4;
  /// <summary>The number of all the buildings that have their name written on their tile instead, see <see cref="SiteData"/>.</summary>
  private const int OTHER = (int)FieldTileBuilding.Other;

  private static readonly BuildingType[] _types = Enum.GetValues<BuildingType>();
  /// <summary>What Aquarion put on the water as well: everything that needs a place, and nothing that comes out of the ground.</summary>
  private static readonly BuildingType[] _afloat = [BuildingType.Sawmill, BuildingType.Windmill, BuildingType.Forge, BuildingType.Market, BuildingType.Temple];

  /// <summary>Whether a player can put up a building on a tile, and if not, why.</summary>
  public static GameActionResult Check(IMatch match, int playerId, Vector2I position, BuildingType type) {
    if (!match.IsInside(position)) return GameActionResult.InvalidPosition;
    if (match.Buildings[type] is not { } building) return GameActionResult.InvalidBuilding;
    var tribe = match.TribeOf(playerId);
    if (!building.IsFor(tribe)) return GameActionResult.TechLocked;

    var place = CheckPlace(match, playerId, position, type, building);
    if (place != GameActionResult.Ok) return place;
    if (building.Wonder != Wonder.None) return Monuments.CheckBuild(match, playerId, building.Wonder);
    if (building.TechFor(tribe) is { } tech && !match.Unlocks(playerId, tech)) return GameActionResult.TechLocked;
    if (type is not (BuildingType.Road or BuildingType.Bridge)) {
      var cityId = (uint)match.Grid[position].City;
      if (type == BuildingType.IceBank && HasIceBank(match, playerId)) return GameActionResult.BuildingAlreadyInCity;
      if (building.UniquePerCity && CityHas(match, cityId, type)) return GameActionResult.BuildingAlreadyInCity;
      if (!HasWork(match, playerId, position, type, building)) return GameActionResult.MissingResource;
    }
    return match.StarsOf(playerId) < (int)building.Cost ? GameActionResult.NotEnoughStars : GameActionResult.Ok;
  }

  /// <summary>Whether a workshop would have something to do on a tile: a mill needs a farm next to it, and a market somebody to sell for.</summary>
  private static bool HasWork(IMatch match, int playerId, Vector2I position, BuildingType type, Building building) => type switch {
    BuildingType.Market => MarketStars(match, position) > 0,
    BuildingType.Clathrus => ClathrusStars(match, playerId, position) > 0,
    _ => building.AdjacentTo is not { } feeder || CountAround(match, position, feeder) > 0,
  };

  /// <summary>Whether the ground suits a building, before asking who owns what.</summary>
  private static bool Suits(IMatch match, int playerId, Vector2I position, BuildingType type, Building building) {
    var tile = match.Grid[position];
    var overlay = match.GetOverlay(position);
    var isWater = TroopMovement.IsWater(tile);
    return type switch {
      BuildingType.Fruit => tile.Kind == TileKind.Field || HasNectar(match, position),
      BuildingType.Road => tile.Kind is TileKind.Field or TileKind.Forest && overlay != TileOverlay.Flooded,
      BuildingType.Bridge => BridgeDirectionAt(match, playerId, position) != null,
      BuildingType.Port => tile.Kind == TileKind.Water || (tile.Kind == TileKind.Field && overlay == TileOverlay.Flooded),
      BuildingType.Forge when tile.Kind == TileKind.Forest => true,
      BuildingType.Sanctuary => tile.Kind is TileKind.Field or TileKind.Forest or TileKind.Mountain,
      BuildingType.WaterTemple or BuildingType.Atoll => isWater,
      // Fungi take the place of the trees that the spores have eaten.
      BuildingType.Fungi => tile.Kind == TileKind.Field || (tile.Kind == TileKind.Forest && overlay == TileOverlay.Spores),
      BuildingType.Mycelium => (tile.Kind is TileKind.Field or TileKind.Forest || (isWater && overlay == TileOverlay.Algae)) && tile.Modifier == 0,
      BuildingType.Outpost or BuildingType.IceTemple => isWater && overlay == TileOverlay.Ice,
      BuildingType.Algae => isWater && overlay is not (TileOverlay.Ice or TileOverlay.Algae),
      BuildingType.IceBank => tile.Kind == building.Kind || (isWater && overlay == TileOverlay.Ice),
      _ when building.Wonder != Wonder.None => tile.Kind is TileKind.Field or TileKind.Water && tile.Modifier == 0,
      _ => tile.Kind == building.Kind ||
           (isWater && Array.IndexOf(_afloat, type) >= 0 && match.TribeOf(playerId).LivesInWater()),
    };
  }

  private static GameActionResult CheckPlace(IMatch match, int playerId, Vector2I position, BuildingType type,
    Building building) {
    var tile = match.Grid[position];
    // Nobody works in the fog, and nobody gets to know what is in there by trying.
    if (type is BuildingType.Road or BuildingType.Bridge && !IsExplored(match, playerId, position))
      return GameActionResult.WrongTile;
    if (!Suits(match, playerId, position, type, building) || IsLighthouse(tile)) return GameActionResult.WrongTile;
    if (type is BuildingType.Road or BuildingType.Bridge) {
      if (tile.Roads) return GameActionResult.WrongTile;
      if (tile.Owner != playerId && tile.Owner != 0) return GameActionResult.TileNotOwned;
      return match.IsHeldByEnemy(playerId, position) ? GameActionResult.TileOccupied : GameActionResult.Ok;
    }

    if (tile.Owner != playerId) return GameActionResult.TileNotOwned;
    if (match.IsHeldByEnemy(playerId, position)) return GameActionResult.TileOccupied;
    if (tile.City == 0 || match.FindCity((uint)tile.City) is not { } city || city.Owner != playerId)
      return GameActionResult.TileNotInCity;
    // Nobody builds on a ruin before somebody has had a look inside.
    if (tile.Building != 0 || tile.Wonder != Wonder.None || tile.Ruin || (tile.Roads && tile.Kind == TileKind.Water))
      return GameActionResult.TileOccupied;
    return HasResource(match, position, type, building) ? GameActionResult.Ok : GameActionResult.MissingResource;
  }

  private static bool HasResource(IMatch match, Vector2I position, BuildingType type, Building building) {
    var tile = match.Grid[position];
    if (type == BuildingType.Fruit && HasNectar(match, position)) return true;
    if (type == BuildingType.Fungi) return HasSpores(match, position);
    if (type == BuildingType.AquaFarm) return HasKelp(tile);
    return building.RequiresResource switch {
      ResourceType.None => true,
      ResourceType.Fruit => tile.Modifier == (int)FieldTileModifier.Fruit,
      ResourceType.Crop => tile.Modifier == (int)FieldTileModifier.Crop,
      ResourceType.Animal => tile.Modifier == (int)ForestTileModifier.Animal,
      ResourceType.Fish => tile.Modifier == (int)WaterTileModifier.Fish,
      ResourceType.Mineral => tile.Modifier == (int)MountainTileModifier.Ore,
      _ => false,
    };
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

  /// <summary>How tall fungi are.</summary>
  public static uint FungiLevel(IMatch match, Vector2I position) =>
    match.CityAt(position) == null ? Math.Max(1, match.Grid[position].GetCustomData<SiteData>().Level) : 1;

  /// <summary>How tall the fungi of a player can get.</summary>
  public static uint MaxFungiLevel(IMatch match, int playerId) =>
    FUNGI_LEVELS + (match.TribeOf(playerId).GrowsFungi() && match.Unlocks(playerId, TechIds.CONSTRUCTION) ? 1u : 0u);

  /// <summary>Whether there is a fruit on top of the algae.</summary>
  public static bool HasNectar(IMatch match, Vector2I position) =>
    match.GetOverlay(position) == TileOverlay.Algae && match.Grid[position] is var tile && TroopMovement.IsWater(tile) &&
    tile.GetCustomData<SiteData>().HasNectar;

  /// <summary>Whether what lies on a tile hasn't always been there, see <see cref="HouseRules.SpecialDelivery"/>.</summary>
  public static bool IsParcel(IMatch match, Vector2I position) => match.Grid[position].Ruin && match.GetBuiltTurn(position) > 0;

  /// <summary>Whether a tile belongs to one of the lighthouses: there is room for nothing else.</summary>
  public static bool IsLighthouse(Tile tile) => tile.Kind != TileKind.Village && tile.Building == OTHER && tile.GetCustomData<SiteData>().Building == BuildingType.Lighthouse;

  /// <summary>Gives a tile to a lighthouse, whatever was on it. Only a city stays: without theirs somebody would be left with nothing.</summary>
  public static void PlaceLighthouse(ref Tile tile) {
    if (tile.Kind == TileKind.Village) return;
    if (tile.Kind is not (TileKind.Water or TileKind.Ocean)) tile.Kind = TileKind.Field;
    (tile.Modifier, tile.Building, tile.Ruin) = (0, OTHER, false);
    tile.SetCustomData(new SiteData { Building = BuildingType.Lighthouse });
  }

  /// <summary>Whether something on a tile will be gone at the end of the turn.</summary>
  public static bool IsDecaying(Tile tile) => tile.Kind != TileKind.Village && tile.GetCustomData<SiteData>().IsDecaying;

  /// <summary>Whether a tile is under the spell of Polaris: frozen water, land that has become theirs, or a city of theirs, whoever built it.</summary>
  public static bool IsFrozen(IMatch match, Vector2I position) {
    var tile = match.Grid[position];
    if (TroopMovement.IsWater(tile)) return match.GetOverlay(position) == TileOverlay.Ice;
    return (tile is { Kind: TileKind.Village, Owner: > 0 } ? match.TribeOf(tile.Owner) : tile.Biome).BringsFrost();
  }

  /// <summary>How many tiles are frozen, as far as somebody can see.</summary>
  public static int CountFrozen(IMatch match) {
    var frozen = 0;
    for (var index = 0u; index < match.Grid.Size * match.Grid.Size; index++) {
      if (IsFrozen(match, match.Grid.IndexToGridPosition(index))) frozen++;
    }
    return frozen;
  }

  /// <summary>The building that stands on a tile.</summary>
  public static BuildingType? TypeAt(IMatch match, Vector2I position) {
    var tile = match.Grid[position];
    if (tile.Wonder != Wonder.None) return Monuments.BuildingOf(tile.Wonder);
    if (tile.Building == 0) return null;
    // The replays of matches from before 0.4.0 have no names on their tiles, and there were only these two.
    if (tile.Building == OTHER) return tile.GetCustomData<SiteData>().Building ?? (tile.Modifier == 3 ? BuildingType.Mycelium : BuildingType.IceBank);
    var kind = tile.Kind == TileKind.Ocean ? TileKind.Water : tile.Kind;
    if (IsAquaFarm(tile)) return BuildingType.AquaFarm;
    if (IsAtoll(tile)) return BuildingType.Atoll;
    // Fungi and farms look the same to the tile: who owns the land tells them apart.
    if (kind == TileKind.Field && tile.Building == (int)FieldTileBuilding.Farm)
      return match.TribeOf(tile.Owner).GrowsFungi() ? BuildingType.Fungi : BuildingType.Farm;
    foreach (var type in _types) {
      if (match.Buildings[type] is { TileBuilding: not (0 or OTHER) } building && building.Kind == kind &&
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

  /// <summary>Level that a building would have on a tile where there is none yet.</summary>
  public static int LevelIf(IMatch match, Vector2I position, BuildingType type) =>
    type == BuildingType.Market ? MarketStars(match, position) : match.Buildings[type]?.AdjacentTo is { } feeder ? CountAround(match, position, feeder) : 0;

  /// <summary>Stars a building earns every turn.</summary>
  public static int StarsAt(IMatch match, Vector2I position) => TypeAt(match, position) switch {
    BuildingType.Market => MarketStars(match, position),
    BuildingType.Clathrus => ClathrusStars(match, match.Grid[position].Owner, position),
    BuildingType.Sanctuary => SanctuaryStars(match, position),
    _ => 0,
  };

  /// <summary>A clathrus is the market of those who live on fungi: a star for every level of the ones around it, if friends grow them.</summary>
  public static int ClathrusStars(IMatch match, int playerId, Vector2I position) {
    var stars = 0;
    foreach (var neighbor in match.NeighborsOf(position)) {
      if (TypeAt(match, neighbor) == BuildingType.Fungi && match.AreFriends(playerId, match.Grid[neighbor].Owner))
        stars += (int)FungiLevel(match, neighbor);
    }
    return Economy.ClampMarket(stars);
  }

  /// <summary>A market earns a star for every level of the workshops around it.</summary>
  public static int MarketStars(IMatch match, Vector2I position) {
    var stars = 0;
    foreach (var neighbor in match.NeighborsOf(position)) {
      if (TypeAt(match, neighbor) != BuildingType.Fungi && WorkTogether(match, position, neighbor)) stars += LevelOf(match, neighbor);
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

  /// <summary>The crops of the sea, that only Aquarion farm.</summary>
  public static bool HasKelp(Tile tile) => tile is { Kind: TileKind.Ocean, Modifier: (int)OceanTileModifier.Kelp };

  /// <summary>
  /// Aqua farms and atolls share a number, the last one that water has. The kelp tells them apart: a farm stays in the
  /// middle of it, and an atoll takes its place.
  /// </summary>
  public static bool IsAquaFarm(Tile tile) => HasKelp(tile) && tile.Building == (int)OceanTileBuilding.Reef;

  public static bool IsAtoll(Tile tile) =>
    TroopMovement.IsWater(tile) && tile.Building == (int)WaterTileBuilding.Reef && !HasKelp(tile);

  /// <summary>Whether land units go aboard here: ports are by the sea, or on land that somebody has flooded.</summary>
  public static bool IsPort(Tile tile) =>
    tile is { Kind: TileKind.Water, Building: (int)WaterTileBuilding.Port } || IsOther(tile, BuildingType.Port);

  public static bool IsIceBank(Tile tile) => IsOther(tile, BuildingType.IceBank);
  public static bool IsMycelium(Tile tile) => IsOther(tile, BuildingType.Mycelium);

  private static bool IsOther(Tile tile, BuildingType type) =>
    tile is { Building: OTHER, Kind: not TileKind.Village } && tile.GetCustomData<SiteData>().Building == type;

  /// <summary>Writes a building on its tile: with its number if it's on its own kind of land, and with its name anywhere else.</summary>
  public static void Place(ref Tile tile, BuildingType type, Building building) {
    ArgumentNullException.ThrowIfNull(building);
    var isAtHome = tile.Kind == building.Kind || (building.Kind == TileKind.Water && tile.Kind == TileKind.Ocean);
    tile.Building = isAtHome ? building.TileBuilding : OTHER;
    var site = tile.GetCustomData<SiteData>();
    (site.Building, site.Level) = (tile.Building == OTHER ? type : null, type == BuildingType.Fungi ? 1u : 0u);
    tile.SetCustomData(site);
  }

  /// <summary>Leaves nothing of a building on its tile.</summary>
  public static void Clear(ref Tile tile) {
    tile.Building = 0;
    var site = tile.GetCustomData<SiteData>();
    (site.Building, site.Level, site.IsDecaying, site.Frozen) = (null, 0, false, 0);
    tile.SetCustomData(site);
  }

  public static bool HasIceBank(IMatch match, int playerId) {
    var cells = match.Grid.Size * match.Grid.Size;
    for (var index = 0u; index < cells; index++) {
      if (match.Grid[index].Owner == playerId && IsIceBank(match.Grid[index])) return true;
    }
    return false;
  }

  /// <summary>Whether a building that others put on land stands in the water, on something that holds it up.</summary>
  public static bool IsAfloat(Tile tile, BuildingType type) => TroopMovement.IsWater(tile) && Array.IndexOf(_afloat, type) >= 0;

  /// <summary>How many buildings of a kind work for whatever stands on a tile. Whatever grows is a farm to a mill.</summary>
  public static int CountAround(IMatch match, Vector2I position, BuildingType? type) {
    if (type == null) return 0;
    var count = 0;
    foreach (var neighbor in match.NeighborsOf(position)) {
      if (TypeAt(match, neighbor) is { } other && ProductOf(other) == type && WorkTogether(match, position, neighbor)) count++;
    }
    return count;
  }

  /// <summary>Whether the owners of two tiles share what is made there: nobody saws the wood of an enemy.</summary>
  public static bool WorkTogether(IMatch match, Vector2I one, Vector2I other) =>
    match.Grid[one].Owner == match.Grid[other].Owner || match.AreTeammates(match.Grid[one].Owner, match.Grid[other].Owner);

  /// <summary>What the workshops around a building make of it: fungi and kelp go to the mill like any other crop.</summary>
  public static BuildingType ProductOf(BuildingType type) =>
    type is BuildingType.Fungi or BuildingType.AquaFarm ? BuildingType.Farm : type;

  private static bool CityHas(IMatch match, uint cityId, BuildingType type) {
    var cells = match.Grid.Size * match.Grid.Size;
    for (var index = 0u; index < cells; index++) {
      if (match.Grid[index].City == (int)cityId && TypeAt(match, match.Grid.IndexToGridPosition(index)) == type)
        return true;
    }
    return false;
  }
}
