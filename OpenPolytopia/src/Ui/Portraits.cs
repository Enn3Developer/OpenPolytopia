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
  public static Texture2D Tech(string id, ClientGameState state, Edition edition, Color color) {
    var (tribe, tree) = (edition.Tribe, state.TechTreeOf(state.MyPlayerId).Definition);
    if (id == tree.Resolve(TechIds.CLIMBING)) return Terrain(TileKind.Mountain, tribe);
    if (tribe == TribeType.Elyrion && id == TechIds.FOREST_MAGIC) return PortraitStudio.Unit(TroopType.Polytaur, edition, color);
    var hasPorts = state.Buildings[BuildingType.Port]?.IsFor(tribe) == true;
    foreach (var type in _pieces) {
      if (!state.Troops.IsRegistered(type) || !state.Troops.BelongsTo(tribe, type) || state.Troops[type] is not { RequiredTech: { } tech } troop) continue;
      if ((troop.Cost > 0 || (troop.UpgradeCost > 0 && hasPorts)) && tree.Resolve(tech) == id) return PortraitStudio.Unit(type, edition, color);
    }
    foreach (var type in _works) {
      if (state.Buildings[type] is { } work && work.IsFor(tribe) && work.TechFor(tribe) is { } tech && tree.Resolve(tech) == id) return Building(type, tribe, color);
    }
    return Craft(tree.OriginalOf(id), tribe, color);
  }

  /// <summary>What stands for a technology that gives nothing to train and nothing to build.</summary>
  public static Texture2D Craft(string tech, TribeType tribe, Color color) => (tech, tribe) switch {
    (TechIds.ROADS, TribeType.Aquarion) => PortraitStudio.Token("bucket"),
    (TechIds.CONSTRUCTION, TribeType.Cymanti) => PortraitStudio.Token("leftovers"),
    _ => PortraitStudio.Token("book"),
  };

  /// <summary>What a build option puts on the tile, or takes from it.</summary>
  /// <param name="type">What it is.</param>
  /// <param name="biome">In which land.</param>
  /// <param name="color">Of whom.</param>
  /// <param name="size">The level of whatever gets larger with time, or with what there is to do.</param>
  public static Texture2D Building(BuildingType type, TribeType biome, Color color, int size = 3) {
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
      BuildingType.Windmill => PortraitStudio.Scene($"windmill/{size}/{color.ToHtml()}", models => {
        var mill = models[ModelLibrary.BuildingFile(type, size)].Place(color);
        foreach (var (name, hub) in models[ModelLibrary.BuildingFile(type, size)].Sockets) {
          if (name.StartsWith("sails", StringComparison.Ordinal)) Put(mill, models[ModelLibrary.SailsFor(name, size)], color, hub.Origin, 45f, ModelLibrary.SailSize(hub));
        }
        return mill;
      }),
      BuildingType.Sawmill or BuildingType.Forge or BuildingType.Market or BuildingType.Sanctuary or BuildingType.Clathrus or BuildingType.IceBank => PortraitStudio.Model(ModelLibrary.BuildingFile(type, size), color),
      BuildingType.Temple or BuildingType.ForestTemple or BuildingType.MountainTemple or BuildingType.WaterTemple or BuildingType.IceTemple =>
        PortraitStudio.Model($"{ModelLibrary.BuildingFile(type)}_{Math.Clamp(size, 1, ModelLibrary.TEMPLE_LEVELS)}", color),
      BuildingType.Road => PortraitStudio.Scene("road/" + land, models => {
        var ground = TechCatalog.BiomeGroundColor(biome);
        var road = models["terrain/way_hub"].Place(ground);
        foreach (var yaw in (float[])[0f, 180f, 270f]) Put(road, models["terrain/way_arm"], ground, Vector3.Zero, yaw);
        return road;
      }),
      BuildingType.Lighthouse => PortraitStudio.Scene("lighthouse", models => {
        var ground = models["terrain/lighthouse_green"];
        var tile = ground.Place(TechCatalog.BiomeGroundColor(biome));
        var foot = ground.Sockets["tower"].Origin;
        foreach (var part in (string[])["foot", "floor", "floor", "top"]) {
          var model = models["buildings/lighthouse_" + part];
          Put(tile, model, UiTheme.Danger, foot);
          if (model.Sockets.TryGetValue("next", out var next)) foot += next.Origin;
        }
        return tile;
      }),
      BuildingType.Outpost => PortraitStudio.Model("buildings/outpost", color),
      BuildingType.Fungi => PortraitStudio.Model("buildings/fungi_3", color),
      BuildingType.Algae => PortraitStudio.Scene("algae/fruit", models => {
        var pond = models["terrain/algae"].Place(color);
        Put(pond, models["fruit/cymanti"], color, new Vector3(0f, 0.02f, 0f), 30f, 1.2f);
        return pond;
      }),
      BuildingType.Mycelium => PortraitStudio.Model("buildings/mycelium", color),
      BuildingType.AquaFarm => PortraitStudio.Model("buildings/aqua_farm", color),
      BuildingType.Atoll => PortraitStudio.Model("buildings/atoll", color),
      BuildingType.Bridge => PortraitStudio.Scene("bridge", models => {
        var bridge = models["terrain/way_bridge_hub"].Place(color);
        foreach (var yaw in (float[])[90f, 270f]) Put(bridge, models["terrain/way_bridge"], color, Vector3.Zero, yaw);
        return bridge;
      }),
      _ when MonumentFile(type) is { } monument => PortraitStudio.Model(monument, color),
      _ => PortraitStudio.Model("buildings/ruin", color),
    };
  }

  /// <summary>Model of a monument, or null for everything else.</summary>
  public static string? MonumentFile(BuildingType type) => type switch {
    BuildingType.AltarOfPeace => "buildings/altar_of_peace",
    BuildingType.EmperorsTomb => "buildings/emperors_tomb",
    BuildingType.EyeOfGod => "buildings/eye_of_god",
    BuildingType.GateOfPower => "buildings/gate_of_power",
    BuildingType.GrandBazaar => "buildings/grand_bazaar",
    BuildingType.ParkOfFortune => "buildings/park_of_fortune",
    BuildingType.TowerOfWisdom => "buildings/tower_of_wisdom",
    BuildingType.CultOfCiru => "buildings/cult_of_ciru",
    _ => null,
  };

  /// <summary>A town of the given level, on its square.</summary>
  public static Texture2D City(Edition people, Color color, int level, bool wall) {
    var land = people.File;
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
    var color = state.ColorOf((uint)tile.Owner);
    if (tile.Kind == TileKind.Village) {
      return state.GetCityAt(pos) is { Level: > 0 } city
        ? City(state.EditionOf(tile), state.ColorOf((uint)city.Owner), city.Level, city.Wall)
        : PortraitStudio.Model("buildings/village", color);
    }
    if (Construction.TypeAt(state, pos) is { } building) return Building(building, tile.Biome, color, Math.Max(1, BoardRenderer.LevelAt(state, pos)));
    if (TroopMovement.IsBridge(tile)) return Building(BuildingType.Bridge, tile.Biome, color);
    if (tile.Ruin) return PortraitStudio.Model(Construction.IsParcel(state, pos) ? "table/delivery" : "buildings/ruin", color, 30f);
    if (TroopMovement.IsWater(tile) && state.GetOverlay(pos) == TileOverlay.Algae)
      return Construction.HasNectar(state, pos) ? Building(BuildingType.Algae, tile.Biome, color) : PortraitStudio.Model("terrain/algae", color);
    return Terrain(tile.Kind, tile.Biome, tile.Modifier, state.GetOverlay(pos));
  }

  /// <summary>A loose tile with its trees, mountain or resource, and whatever covers it.</summary>
  public static Texture2D Terrain(TileKind kind, TribeType biome, int modifier = 0, TileOverlay cover = TileOverlay.None) {
    var land = ModelLibrary.TribeFile(biome);
    return PortraitStudio.Scene($"tile/{kind}/{land}/{modifier}/{cover}", models => {
      if (kind is TileKind.Water or TileKind.Ocean) {
        var sea = models["terrain/water"].Place(Colors.White, material: GD.Load<Material>("res://assets/materials/water.tres"));
        if (cover == TileOverlay.Ice) Put(sea, models["terrain/ice"], Colors.White, Vector3.Zero);
        if (modifier == (int)WaterTileModifier.Fish) Put(sea, models["resources/fish"], Colors.White, Vector3.Zero, 0f, 1.3f);
        if (modifier == (int)WaterTileModifier.Star) Put(sea, models["resources/starfish"], Colors.White, Vector3.Zero, 0f, 1.3f);
        if (kind == TileKind.Ocean && modifier == (int)OceanTileModifier.Kelp) Put(sea, models["resources/kelp"], Colors.White, Vector3.Zero, 0f, 1.3f);
        return sea;
      }

      if (cover == TileOverlay.Flooded) return Flooded(models, kind, biome, modifier);
      var tile = models["terrain/land_a"].Place(TechCatalog.BiomeGroundColor(biome));
      if (cover == TileOverlay.Spores) Put(tile, models["terrain/spores"], Colors.White, Vector3.Zero);
      switch (kind) {
        case TileKind.Forest:
          foreach (var (x, z, size) in _grove) {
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

  private static readonly (float X, float Z, float Size)[] _grove = [(-0.26f, -0.24f, 1.1f), (0.20f, -0.28f, 1.15f), (-0.28f, 0.20f, 1.0f), (0.19f, 0.17f, 1.05f)];

  /// <summary>The same land below the sea.</summary>
  private static Node3D Flooded(ModelLibrary models, TileKind kind, TribeType biome, int modifier) {
    var scene = new Diorama(models, biome, Colors.White, "w");
    if (kind == TileKind.Forest) {
      foreach (var (x, z, size) in _grove) {
        if (modifier == 0 || x < 0f || z < 0f) scene.Put("trees/*_a", 0, 0, x, z, x * 900f, size);
      }
      if (modifier != 0) scene.Put("animals/*", 0, 0, 0.16f, 0.16f, 25f, 1.2f);
    }
    else {
      scene.Put(modifier switch { (int)FieldTileModifier.Fruit => "fruit/*", (int)FieldTileModifier.Crop => "crops/*", _ => "ground/*" }, 0, 0, yaw: 30f, size: 1.35f);
    }
    return scene.Finish();
  }

  /// <summary>Tile that nobody turned over yet.</summary>
  public static Texture2D Unexplored() => PortraitStudio.Scene("unexplored", models => models["terrain/fog_a"].Place(Color.FromHtml("#4A6A80")));

  /// <summary>What the two cards of a city that grew offer.</summary>
  public static Texture2D Reward(int level, uint choice, Edition edition, Color color, TroopType superUnit = TroopType.Giant) => (level, choice) switch {
    (2, 0) => PortraitStudio.Model("cities/workshop", color),
    (2, _) => PortraitStudio.Model("table/compass", color, 0f, -38f),
    (3, 0) => PortraitStudio.Model("cities/wall", color),
    (3, _) => PortraitStudio.Model("table/coins", color),
    (4, 0) => PortraitStudio.Scene($"borders/{color.ToHtml()}", models => {
      var land = models["terrain/land_a"].Place(TechCatalog.BiomeGroundColor(edition.Tribe));
      for (var i = 0; i < 4; i++) {
        Put(land, models["terrain/border"], color, Vector3.Zero, i * 90f);
        Put(land, models["terrain/border_post"], color, new Vector3(i is 0 or 1 ? 0.468f : -0.468f, 0f, i is 0 or 3 ? 0.468f : -0.468f), 0f, 1.4f);
      }
      return land;
    }),
    (4, _) => PortraitStudio.Model("table/meeples", color, 0f, -34f),
    (_, 0) => PortraitStudio.Unit(superUnit, edition, color),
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
