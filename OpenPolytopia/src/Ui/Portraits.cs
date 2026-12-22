namespace OpenPolytopia;

using System;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Which picture stands for which building, resource or tile.</summary>
internal static class Portraits {
  private static readonly TroopType[] _pieces = Enum.GetValues<TroopType>();
  private static readonly BuildingType[] _works = Enum.GetValues<BuildingType>();

  /// <summary>The first thing a technology gives: a piece, something to build, or the land it opens.</summary>
  public static Texture2D Tech(string id, ClientGameState state, TribeType tribe, Color color) {
    switch (id) {
      case "climbing": return Terrain(TileKind.Mountain, tribe);
      case "ramming": return PortraitStudio.Unit(TroopType.Rammer, tribe, color);
      case "navigation": return PortraitStudio.Unit(TroopType.Bomber, tribe, color);
      case "dragon_taming": return PortraitStudio.Unit(TroopType.Knight, tribe, color);
      case "polarism": return PortraitStudio.Model("terrain/ice", color);
      case TroopMovement.FOREST_MAGIC: return Building(BuildingType.Hunting, tribe, color);
      default: break;
    }
    foreach (var type in _pieces) {
      if (type == (tribe == TribeType.Polaris ? TroopType.Archer : TroopType.IceArcher) || !state.Troops.IsRegistered(type)) continue;
      if (state.Troops[type] is { Cost: > 0 } troop && troop.RequiredTech == id) return PortraitStudio.Unit(type, tribe, color);
    }
    foreach (var type in _works) {
      if (state.Buildings[type]?.RequiredTech == id) return Building(type, tribe, color);
    }
    return PortraitStudio.Token("book");
  }

  /// <summary>What a build option puts on the tile, or takes from it.</summary>
  public static Texture2D Building(BuildingType type, TribeType biome, Color color) {
    var land = ModelLibrary.TribeFile(biome);
    return type switch {
      BuildingType.Fruit => PortraitStudio.Model("fruit/" + land, color),
      BuildingType.Hunting => PortraitStudio.Model("animals/" + land, color, 20f),
      BuildingType.Fishing => PortraitStudio.Model("resources/fish", color),
      BuildingType.Farm => PortraitStudio.Scene($"farm/{land}/{color.ToHtml()}", models => {
        var farm = models["buildings/farm"].Place(color);
        foreach (var (x, z) in ((float, float)[])[(-0.2f, -0.2f), (0.2f, -0.2f), (-0.2f, 0.2f), (0.2f, 0.2f)]) Put(farm, models["crops/" + land], color, new Vector3(x, 0.03f, z), 0f, 1.05f);
        return farm;
      }),
      BuildingType.Mine => PortraitStudio.Model("buildings/mine", color),
      BuildingType.LumberHut => PortraitStudio.Model("buildings/lumber_hut", color),
      BuildingType.Port => PortraitStudio.Model("buildings/port", color),
      BuildingType.Windmill => PortraitStudio.Scene($"windmill/{color.ToHtml()}", models => {
        var mill = models["buildings/windmill"].Place(color);
        Put(mill, models["buildings/windmill_sails"], color, new Vector3(0.1345f, 0.425f, 0.1345f), 45f);
        return mill;
      }),
      BuildingType.Sawmill => PortraitStudio.Model("buildings/sawmill", color),
      BuildingType.Forge => PortraitStudio.Model("buildings/forge", color),
      BuildingType.Temple => PortraitStudio.Model("buildings/field_temple", color),
      BuildingType.ForestTemple => PortraitStudio.Model("buildings/forest_temple", color),
      BuildingType.MountainTemple => PortraitStudio.Model("buildings/mountain_temple", color),
      BuildingType.WaterTemple => PortraitStudio.Model("buildings/water_temple", color),
      BuildingType.Road => PortraitStudio.Scene("road", models => {
        var road = models["terrain/road_hub"].Place(color);
        foreach (var yaw in (float[])[0f, 180f, 270f]) Put(road, models["terrain/road"], color, Vector3.Zero, yaw);
        return road;
      }),
      BuildingType.Market => PortraitStudio.Model("buildings/market", color),
      BuildingType.Sanctuary => PortraitStudio.Model("buildings/sanctuary", color),
      BuildingType.IceBank => PortraitStudio.Model("buildings/ice_bank", color),
      BuildingType.Outpost => PortraitStudio.Model("buildings/outpost", color),
      BuildingType.Fungi => PortraitStudio.Model("buildings/fungi", color),
      BuildingType.Algae => PortraitStudio.Model("buildings/algae", color),
      _ => PortraitStudio.Model("buildings/ruin", color),
    };
  }

  /// <summary>A town of the given level, on its square.</summary>
  public static Texture2D City(TribeType biome, Color color, int level, bool wall) {
    var land = ModelLibrary.TribeFile(biome);
    var houses = Mathf.Clamp(level, 1, 4);
    (float, float)[] lots = [(0.24f, -0.27f), (-0.27f, 0.24f), (0.27f, 0.10f), (0.10f, 0.29f)];
    return PortraitStudio.Scene($"city/{land}/{color.ToHtml()}/{houses}/{wall}", models => {
      var city = models["cities/plaza"].Place(color);
      Put(city, models[$"cities/{land}_hall"], color, new Vector3(-0.12f, 0.02f, -0.12f), 0f, 1.05f);
      foreach (var (x, z) in lots[..houses]) {
        Put(city, models[$"cities/{land}_house"], color, new Vector3(x, 0.02f, z), 0f, 0.92f);
      }
      if (wall) Put(city, models["cities/wall"], color, Vector3.Zero);
      return city;
    });
  }

  /// <summary>Picture of whatever is most interesting on a tile, pieces excluded.</summary>
  public static Texture2D Tile(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    var color = TechCatalog.PlayerColor((uint)tile.Owner);
    if (tile.Kind == TileKind.Village) {
      return state.GetCityAt(pos) is { Level: > 0 } city
        ? City(tile.Biome, TechCatalog.PlayerColor((uint)city.Owner), city.Level, city.Wall)
        : PortraitStudio.Model("buildings/village", color);
    }
    if (BuildingOn(tile, state) is { } building) return Building(building, tile.Biome, color);
    if (tile.Ruin) return PortraitStudio.Model("buildings/ruin", color);
    return Terrain(tile.Kind, tile.Biome, tile.Modifier);
  }

  private static BuildingType? BuildingOn(Tile tile, ClientGameState state) {
    if (tile.Building == 0) return null;
    var tribe = tile.Owner > 0 && state.GetPlayer((uint)tile.Owner) is { } owner ? (TribeType)owner.Tribe : tile.Biome;
    return tile.Kind switch {
      TileKind.Field => tile.GetTileBuilding<FieldTileBuilding>() switch {
        FieldTileBuilding.Farm => tribe == TribeType.Cymanti ? BuildingType.Fungi : BuildingType.Farm,
        FieldTileBuilding.Windmill => BuildingType.Windmill,
        FieldTileBuilding.Sawmill => BuildingType.Sawmill,
        FieldTileBuilding.Forge => BuildingType.Forge,
        FieldTileBuilding.Market => BuildingType.Market,
        FieldTileBuilding.Altar => tribe == TribeType.Polaris ? BuildingType.IceBank : BuildingType.Temple,
        _ => BuildingType.Temple,
      },
      TileKind.Forest => tile.GetTileBuilding<ForestTileBuilding>() switch {
        ForestTileBuilding.LumberHut => BuildingType.LumberHut,
        ForestTileBuilding.Sanctuary => BuildingType.Sanctuary,
        _ => BuildingType.ForestTemple,
      },
      TileKind.Mountain => tile.GetTileBuilding<MountainTileBuilding>() == MountainTileBuilding.Mine ? BuildingType.Mine : BuildingType.MountainTemple,
      _ => tile.GetTileBuilding<WaterTileBuilding>() switch {
        WaterTileBuilding.Port => BuildingType.Port,
        WaterTileBuilding.Temple => BuildingType.WaterTemple,
        WaterTileBuilding.Outpost => BuildingType.Outpost,
        WaterTileBuilding.Algae => BuildingType.Algae,
        _ => BuildingType.IceBank,
      },
    };
  }

  /// <summary>A loose tile with its trees, mountain or resource.</summary>
  public static Texture2D Terrain(TileKind kind, TribeType biome, int modifier = 0) {
    var land = ModelLibrary.TribeFile(biome);
    return PortraitStudio.Scene($"tile/{kind}/{land}/{modifier}", models => {
      if (kind is TileKind.Water or TileKind.Ocean) {
        var sea = models["terrain/water"].Place(Colors.White, material: GD.Load<Material>("res://assets/materials/water.tres"));
        if (modifier == (int)WaterTileModifier.Fish) Put(sea, models["resources/fish"], Colors.White, Vector3.Zero, 0f, 1.3f);
        if (modifier == (int)WaterTileModifier.Star) Put(sea, models["resources/starfish"], Colors.White, Vector3.Zero, 0f, 1.3f);
        return sea;
      }

      var tile = models["terrain/land_a"].Place(TechCatalog.BiomeGroundColor(biome));
      switch (kind) {
        case TileKind.Forest:
          foreach (var (x, z, size) in ((float, float, float)[])[(-0.26f, -0.24f, 1.1f), (0.20f, -0.28f, 1.15f), (-0.28f, 0.20f, 1.0f), (0.19f, 0.17f, 1.05f)]) {
            if (modifier != 0 && x > 0f && z > 0f) continue;
            Put(tile, models[$"trees/{land}_a"], Colors.White, new Vector3(x, 0f, z), x * 900f, size);
          }
          if (modifier != 0) Put(tile, models["animals/" + land], Colors.White, new Vector3(0.16f, 0f, 0.16f), 25f, 1.2f);
          break;
        case TileKind.Mountain:
          Put(tile, models[$"mountains/{land}_a"], Colors.White, Vector3.Zero, 0f, 0.95f);
          if (modifier != 0) Put(tile, models["ore/" + land], Colors.White, new Vector3(0.14f, 0.13f, 0.14f), 45f, 1.15f);
          break;
        default:
          if (modifier == (int)FieldTileModifier.Fruit) Put(tile, models["fruit/" + land], Colors.White, Vector3.Zero, 30f, 1.3f);
          else if (modifier == (int)FieldTileModifier.Crop) Put(tile, models["crops/" + land], Colors.White, Vector3.Zero, 0f, 1.3f);
          else Put(tile, models["ground/" + land], Colors.White, new Vector3(-0.05f, 0f, 0.05f), 30f, 1.5f);
          break;
      }
      return tile;
    });
  }

  /// <summary>Tile that nobody turned over yet.</summary>
  public static Texture2D Unexplored() => PortraitStudio.Scene("unexplored", models => {
    var tile = models["terrain/fog_a"].Place(Color.FromHtml("#4A6A80"));
    Put(tile, models["terrain/cloud_a"], Colors.White, new Vector3(-0.08f, 0.06f, -0.05f), 20f, 0.95f);
    return tile;
  });

  /// <summary>What the two cards of a city that grew offer.</summary>
  public static Texture2D Reward(int level, uint choice, TribeType tribe, Color color) => (level, choice) switch {
    (2, 0) => PortraitStudio.Model("cities/workshop", color),
    (2, _) => PortraitStudio.Model("table/compass", color, 0f, -38f),
    (3, 0) => PortraitStudio.Model("cities/wall", color),
    (3, _) => PortraitStudio.Model("table/coins", color),
    (4, 0) => PortraitStudio.Scene($"borders/{color.ToHtml()}", models => {
      var land = models["terrain/land_a"].Place(TechCatalog.BiomeGroundColor(tribe));
      for (var i = 0; i < 4; i++) {
        Put(land, models["terrain/border"], color, Vector3.Zero, i * 90f);
        Put(land, models["terrain/border_post"], color, new Vector3(i is 0 or 1 ? 0.468f : -0.468f, 0f, i is 0 or 3 ? 0.468f : -0.468f), 0f, 1.4f);
      }
      return land;
    }),
    (4, _) => PortraitStudio.Model("table/meeples", color, 0f, -34f),
    (_, 0) => PortraitStudio.Unit(TroopType.Giant, tribe, color),
    _ => PortraitStudio.Model("cities/park", color),
  };

  public static void Put(Node3D parent, PieceModel model, Color color, Vector3 spot, float yaw = 0f, float size = 1f) {
    var piece = model.Place(color);
    piece.Position = spot;
    piece.RotationDegrees = new Vector3(0f, yaw, 0f);
    piece.Scale = new Vector3(size, size, size);
    parent.AddChild(piece);
  }
}
