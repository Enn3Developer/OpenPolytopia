namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What is laid out in front of the camera for each entry.</summary>
internal sealed partial class PlateMaker {
  private const float SIDEWAYS = 8f, FACING = 38f;
  private const float ON_ALGAE = 0.022f;

  /// <summary>Four tribes whose land can't be mistaken for each other's.</summary>
  private static readonly TribeType[] _lands = [TribeType.Imperius, TribeType.XinXi, TribeType.Oumaji, TribeType.Bardur];
  private static TribeType Land4(Vector2I at) => _lands[((at.Y * 2) + at.X) % _lands.Length];

  private static float YawOf(TroopType type) => ModelLibrary.IsLongUnit(type) ? SIDEWAYS : FACING;

  internal Node3D Scene(ModelLibrary models, RuleEntry entry) {
    var (shelf, name) = entry.Id.Split('/') is [var one, var two] ? (one, two) : ("", entry.Id);
    return (shelf switch {
      "unit" => Of(models, Enum.Parse<TroopType>(name)),
      "building" => Of(models, Enum.Parse<BuildingType>(name)),
      "land" => Of(models, Enum.Parse<Land>(name)),
      "tech" => OfTech(models, entry.Id, name),
      "tribe" => Of(models, Enum.Parse<TribeType>(name)),
      _ => OfLesson(models, entry.Id),
    }).Finish();
  }

  // Units ---------------------------------------------------------------------------------------------------------------------

  private Diorama Of(ModelLibrary models, TroopType type) {
    var (home, skills) = (OwnerOf(type), book.Troops[type].Skills);
    Diorama On(params string[] map) => new(models, home, color, map);
    var yaw = YawOf(type);
    switch (type) {
      case TroopType.Cloak or TroopType.Dagger or TroopType.Moth or TroopType.Larva or TroopType.InsectEgg:
        // In front of somebody else's city.
        return On("..", "..").City(0, 0, 3, wall: type is TroopType.Cloak or TroopType.Moth, tint: Rival).Hero(type, 1, 1, yaw);
      case TroopType.Scuba or TroopType.MermaidDagger:
        return On(".~", "~~").City(0, 0, 3, tint: Rival).Hero(type, 1, 1, yaw, -0.15f, -0.15f);
      case TroopType.Centipede or TroopType.Segment:
        return Crawl(On("f.", ".."));
      case TroopType.MindBender or TroopType.Siren or TroopType.Shaman:
        return On("..", "..").Unit(TroopType.Warrior, 1, 0, SIDEWAYS - 24f, TribeType.Bardur, Rival, 0.1f, -0.1f).Put("ground/*", 0, 0, size: 1.3f).Hero(type, 1, 1, yaw, -0.2f, 0.1f);
      case TroopType.LivingIsland:
        return On("~~", "~~").Put("terrain/algae", 0, 0, size: 1f).Hero(type, 1, 1, yaw, -0.3f, -0.3f);
      case TroopType.Polytaur:
        return On("fb", "f.").Hero(type, 1, 1, yaw, -0.1f, -0.1f);
    }
    if (home == TribeType.Polaris) return On(".i", "ii").Put("ground/*", 0, 0, size: 1.2f).Hero(type, 1, 1, yaw, -0.12f, -0.12f, Diorama.ON_ICE);
    if (skills.HasSkill(Skill.Water)) return On(".~", "~~").Put("ground/*", 0, 0, size: 1.2f).Hero(type, 1, 1, yaw, -0.22f, -0.22f);
    if (skills.HasSkill(Skill.Amphibious)) return On("~~", "~.").Hero(type, 1, 1, yaw, -0.1f, -0.1f);
    return On("f.", "..").Put("ground/*", 0, 1, size: 1.2f).Put("ground/*", 1, 0, 0.1f, -0.1f, 120f, 1.1f).Hero(type, 1, 1, yaw);
  }

  /// <summary>A centipede after a good meal.</summary>
  private Diorama Crawl(Diorama ground) {
    ground.Unit(TroopType.Centipede, 1, 1, 90f, dx: 0.55f).Unit(TroopType.Segment, 1, 1, 90f, dx: -0.28f).Unit(TroopType.Segment, 0, 1, 90f, dx: -0.02f);
    foreach (var (x, size) in ((float, float)[])[(1.13f, 0.88f), (0.98f, 0.88f), (0.40f, 0.88f), (0.24f, 0.88f)]) ground.Put("units/link", 0, 1, x, yaw: 90f, size: size);
    return ground.Put("units/tail", 0, 1, -0.19f, yaw: 90f, size: 0.88f);
  }

  // Buildings --------------------------------------------------------------------------------------------------------------------

  private Diorama Of(ModelLibrary models, BuildingType type) {
    var home = OwnerOf(type);
    Diorama On(params string[] map) => new(models, home, color, map);
    return type switch {
      BuildingType.Fruit => On("..", "..").City(0, 0, 2).Put("fruit/*", 1, 1, yaw: 40f, size: 1.22f).Put("ground/*", 0, 1).Put("ground/*", 1, 0, yaw: 90f),
      BuildingType.Hunting => On("..", ".b").City(0, 0, 2).Put("animals/*", 1, 1, 0.13f, 0.13f, 40f, 1.18f).Put("ground/*", 0, 1),
      BuildingType.Fishing => On(".~", "~~").City(0, 0, 2).Put("resources/fish", 1, 1, yaw: 30f, size: 1.15f),
      BuildingType.Farm => On("..", "..").City(0, 0, 2).Farm(1, 1).Put("crops/*", 1, 0, size: 1.22f).Put("ground/*", 0, 1),
      BuildingType.Mine => On("..", ".m").City(0, 0, 2).Mine(1, 1).Put("ground/*", 0, 1),
      BuildingType.LumberHut => On("ff", ".t").Put("buildings/lumber_hut", 1, 1, 0.09f, 0.09f, size: 0.92f).Put("ground/*", 0, 1),
      BuildingType.Port => On(".~", ".~").Put("ground/*", 0, 0, size: 1.2f).Put("ground/*", 0, 1).Put("buildings/port", 1, 0, yaw: 90f, size: 1f).Unit(TroopType.Raft, 1, 1, 20f, dx: 0.05f, dz: 0.1f),
      BuildingType.Windmill => On("..", "..").Windmill(0, 0).Farm(1, 0).Farm(0, 1).Farm(1, 1),
      BuildingType.Sawmill => On("tt", "t.").Put("buildings/lumber_hut", 0, 0, 0.09f, 0.09f, size: 0.90f).Put("buildings/lumber_hut", 1, 0, 0.09f, 0.09f, size: 0.90f).Put("buildings/lumber_hut", 0, 1, 0.09f, 0.09f, size: 0.90f).Put("buildings/sawmill", 1, 1),
      BuildingType.Forge => On("mm", "..").Mine(0, 0).Mine(1, 0).Put("buildings/forge", 1, 1).Put("ground/*", 0, 1),
      BuildingType.Market => On("..", "..").Windmill(0, 0).Put("buildings/sawmill", 1, 0).Put("buildings/forge", 0, 1).Put("buildings/market", 1, 1),
      BuildingType.Temple => On("f.", "..").Put("ground/*", 1, 0).Put("ground/*", 0, 1, yaw: 90f).Put("buildings/field_temple", 1, 1),
      BuildingType.ForestTemple => On("ff", "ft").Put("buildings/forest_temple", 1, 1),
      BuildingType.MountainTemple => On("m.", ".m").Put("ground/*", 1, 0).Put("ground/*", 0, 1).Put("buildings/mountain_temple", 1, 1, 0.14f, 0.14f, size: 0.92f, up: Diorama.ON_LEDGE),
      BuildingType.WaterTemple => On(".~", "~~").Put("ground/*", 0, 0, size: 1.2f).Put("buildings/water_temple", 1, 1),
      BuildingType.IceTemple => On(".i", "ii").Put("ground/*", 0, 0, size: 1.2f).Put("buildings/ice_temple", 1, 1, up: Diorama.ON_ICE),
      BuildingType.Road => On("..", "..").City(0, 0, 2).Road(1, 0, (-1, 0), (0, 1)).Road(1, 1, (0, -1), (-1, 0)).Road(0, 1, (1, 0), (-1, 0)).Unit(TroopType.Rider, 1, 1, SIDEWAYS),
      BuildingType.Bridge => On(".~.", ".~.").Road(0, 1, (1, 0), (-1, 0)).Road(2, 1, (-1, 0), (1, 0)).Road(1, 1, (-1, 0), (1, 0)).Put("ground/*", 0, 0).Put("ground/*", 2, 0).Unit(TroopType.Warrior, 1, 1, FACING, up: Diorama.ON_DECK),
      BuildingType.Sanctuary => On("bb", "bt").Put("animals/*", 1, 0, 0.13f, 0.13f, 40f, 1.18f).Put("animals/*", 0, 1, 0.13f, 0.13f, 10f, 1.18f).Put("buildings/sanctuary", 1, 1),
      BuildingType.IceBank => On("ii", "ii").Put("buildings/ice_bank", 1, 1, up: Diorama.ON_ICE),
      BuildingType.Outpost => On(".i", "ii").Put("ground/*", 0, 0, size: 1.2f).Put("buildings/outpost", 1, 1, up: Diorama.ON_ICE),
      BuildingType.Fungi => On("..", "..").City(0, 0, 2).Put("buildings/fungi_1", 0, 1).Put("buildings/fungi_2", 1, 1).Put("buildings/fungi_3", 1, 0),
      BuildingType.Algae => On(".~", "~~").Put("ground/*", 0, 0, size: 1.2f).Put("terrain/algae", 1, 1, size: 1f).Put("fruit/cymanti", 1, 1, yaw: 40f, size: 1.2f, up: ON_ALGAE).Put("terrain/algae", 0, 1, yaw: 90f, size: 1f).Put("buildings/algae", 0, 1, yaw: 90f),
      BuildingType.Mycelium => On("..", "..").City(0, 0, 2).Put("buildings/mycelium", 1, 1).Put("terrain/root_diagonal", 1, 1, yaw: 225f, size: 1f).Put("terrain/root_diagonal", 0, 0, yaw: 45f, size: 1f).Put("ground/*", 1, 0).Put("ground/*", 0, 1),
      BuildingType.Clathrus => On("..", "..").Put("buildings/fungi_1", 0, 0).Put("buildings/fungi_3", 1, 0).Put("buildings/fungi_2", 0, 1).Put("buildings/clathrus", 1, 1),
      BuildingType.AquaFarm => On("~o", "oo").Put("resources/kelp", 1, 0, yaw: 60f, size: 1.15f).Put("resources/kelp", 0, 1, yaw: 200f, size: 1.15f).Put("buildings/aqua_farm", 1, 1),
      BuildingType.Atoll => On(".~", "~~").City(0, 0, 2).Put("buildings/atoll", 1, 1),
      _ when Portraits.MonumentFile(type) is { } monument => On("f.", "..").Put("ground/*", 1, 0).Put("ground/*", 0, 1, yaw: 90f).Put(monument, 1, 1, size: 1.15f),
      _ => On(".").Put("buildings/ruin", 0, 0),
    };
  }

  // Land ----------------------------------------------------------------------------------------------------------------------------

  private Diorama Of(ModelLibrary models, Land land) {
    Diorama Everywhere(params string[] map) => new(models, Land4, color, map);
    Diorama Here(params string[] map) => new(models, tribe, color, map);
    static Diorama Four(Diorama ground, string model, float size, float dx = 0f, float up = 0f) {
      foreach (var (x, y) in ((int, int)[])[(0, 0), (1, 0), (0, 1), (1, 1)]) ground.Put(model, x, y, dx, dx, 40f, size, up);
      return ground;
    }
    return land switch {
      Land.Field => Four(Everywhere("..", ".."), "ground/*", 1.25f),
      Land.Forest => Everywhere("ff", "ff"),
      Land.Mountain => Everywhere("mm", "mm"),
      Land.Fruit => Four(Everywhere("..", ".."), "fruit/*", 1.22f),
      Land.Crop => Four(Everywhere("..", ".."), "crops/*", 1.22f),
      Land.Animal => Four(Everywhere("bb", "bb"), "animals/*", 1.18f, 0.13f),
      Land.Ore => Four(Everywhere("mm", "mm"), "ore/*", 1.15f, 0.14f, Diorama.ON_LEDGE),
      Land.Water => Here(".~", "~~").Put("ground/*", 0, 0, size: 1.2f).Put("resources/fish", 1, 1, yaw: 30f, size: 1.15f),
      Land.Ocean => Here("~o", "oo").Unit(TroopType.Scout, 1, 1, SIDEWAYS, Common, dx: -0.2f, dz: -0.2f),
      Land.Fish => Here("~~", "~~").Put("resources/fish", 1, 1, yaw: 30f, size: 1.15f).Put("resources/fish", 0, 0, yaw: 80f, size: 1.15f),
      Land.Starfish => Here("~~", "oo").Put("resources/starfish", 1, 1, yaw: 20f, size: 1.3f),
      Land.Kelp => Here("~o", "oo").Put("resources/kelp", 1, 1, yaw: 20f, size: 1.15f).Put("resources/kelp", 1, 0, yaw: 200f, size: 1.15f),
      Land.Village => Here("f.", "..").Put("ground/*", 1, 0).Put("ground/*", 0, 1, yaw: 90f).Put("buildings/village", 1, 1),
      Land.City => Here("..", "..").City(0, 0, 5, capital: true, wall: true).City(1, 0, 3).City(0, 1, 1).Put("ground/*", 1, 1),
      Land.Ruin => Here("ff", "f.").Put("buildings/ruin", 1, 1, yaw: 20f, size: 1.05f),
      Land.Lighthouse => Here("~~", "~.").Put("buildings/lighthouse", 1, 1, size: 1f),
      Land.Fog => Here("??", "?.").Put("terrain/cloud_a", 0, 0, -0.05f, 0f, 20f, 0.9f, 0.10f, Colors.White).Figure("units/explorer", 1, 1, FACING),
      Land.Ice => Here("~i", "ii").Unit(TroopType.BattleSled, 1, 1, SIDEWAYS, TribeType.Polaris, dx: -0.1f, dz: -0.1f, up: Diorama.ON_ICE),
      Land.Flooded => new Diorama(models, TribeType.Aquarion, color, "f~", "..").Put("terrain/flooded", 1, 1, size: 1f).Put("terrain/flooded", 0, 1, yaw: 90f, size: 1f).Put("terrain/flooded", 0, 0, yaw: 180f, size: 1f).Unit(TroopType.Crab, 1, 1, FACING, dx: -0.05f, dz: -0.05f),
      Land.Spores => new Diorama(models, TribeType.Cymanti, color, "f.", "..").Put("terrain/spores", 1, 1, size: 1f).Put("buildings/fungi_2", 1, 0).Put("terrain/spores", 0, 1, size: 1f),
      _ => throw new ArgumentOutOfRangeException(nameof(land), land, null),
    };
  }

  // Technologies ---------------------------------------------------------------------------------------------------------------------

  /// <summary>What it gives, side by side.</summary>
  private Diorama OfTech(ModelLibrary models, string id, string tech) {
    var gifts = GiftsOf(id).ToList();
    var home = StudentOf(tech) ?? Common;
    switch (tech) {
      case TechIds.CLIMBING: return new Diorama(models, home, color, "..", ".m").Put("ground/*", 1, 0).Put("ground/*", 0, 1).Unit(TroopType.Warrior, 1, 1, FACING, dx: 0.138f, dz: 0.138f, up: Diorama.ON_LEDGE);
      case TechIds.FOREST_MAGIC: return Of(models, TroopType.Polytaur);
      case "waterways": return new Diorama(models, home, color, "f.", "..").Put("terrain/flooded", 0, 0, size: 1f).Put("terrain/flooded", 1, 0, yaw: 180f, size: 1f).Put("terrain/flooded", 1, 1, yaw: 90f, size: 1f).Unit(TroopType.Mermaid, 1, 1, FACING, home).Bubble(1, 1);
      case "recycling": return new Diorama(models, home, color, "..", "..").Put("buildings/fungi_1", 0, 1).Put("buildings/fungi_2", 1, 0).Put("buildings/fungi_3", 1, 1, size: 1.1f);
    }
    // One on the left, one in the middle, one on the right: each on a tile of its own.
    (int X, int Y)[] spots = gifts.Count switch { 1 => [(0, 0)], 2 => [(0, 1), (1, 0)], _ => [(0, 2), (1, 1), (2, 0)] };
    var map = Enumerable.Range(0, spots.Max(spot => spot.Y) + 1).Select(_ => new char[spots.Max(spot => spot.X) + 1]).ToArray();
    foreach (var row in map) Array.Fill(row, ' ');
    for (var i = 0; i < spots.Length; i++) map[spots[i].Y][spots[i].X] = GroundOf(gifts[i]);
    var scene = new Diorama(models, home, color, [.. map.Select(row => new string(row))]);
    for (var i = 0; i < spots.Length; i++) Set(scene, gifts[i], spots[i].X, spots[i].Y, home);
    return scene;
  }

  private char GroundOf(string gift) => gift.Split('/') switch {
    ["unit", var name] => book.Troops[Enum.Parse<TroopType>(name)].Skills.HasSkill(Skill.Water) ? '~' : '.',
    ["building", var name] when Enum.Parse<BuildingType>(name) is var type => type switch {
      BuildingType.Hunting => 'b',
      BuildingType.Outpost or BuildingType.IceTemple => 'i',
      _ => book.Buildings[type]!.Kind switch { TileKind.Forest => 't', TileKind.Mountain => 'm', TileKind.Water => '~', TileKind.Ocean => 'o', _ => '.' },
    },
    _ => '.',
  };

  private void Set(Diorama scene, string gift, int x, int y, TribeType home) {
    var name = gift.Split('/')[1];
    if (gift.StartsWith("unit/", StringComparison.Ordinal)) {
      var type = Enum.Parse<TroopType>(name);
      scene.Unit(type, x, y, YawOf(type), home);
      return;
    }
    var building = Enum.Parse<BuildingType>(name);
    _ = building switch {
      BuildingType.Fruit => scene.Put("fruit/*", x, y, yaw: 40f, size: 1.22f),
      BuildingType.Hunting => scene.Put("animals/*", x, y, 0.13f, 0.13f, 40f, 1.18f),
      BuildingType.Fishing => scene.Put("resources/fish", x, y, yaw: 30f, size: 1.15f),
      BuildingType.Farm => scene.Farm(x, y),
      BuildingType.Mine => scene.Mine(x, y),
      BuildingType.LumberHut => scene.Put("buildings/lumber_hut", x, y, 0.09f, 0.09f, size: 0.92f),
      BuildingType.Port => scene.Put("buildings/port", x, y, size: 1f),
      BuildingType.Windmill => scene.Windmill(x, y),
      BuildingType.Road => scene.Road(x, y, (0, 1), (0, -1), (1, 0), (-1, 0)),
      BuildingType.Bridge => scene.Road(x, y, (1, 0), (-1, 0)),
      BuildingType.MountainTemple => scene.Put("buildings/mountain_temple", x, y, 0.14f, 0.14f, size: 0.92f, up: Diorama.ON_LEDGE),
      BuildingType.Fungi => scene.Put("buildings/fungi_3", x, y),
      BuildingType.Algae => scene.Put("terrain/algae", x, y, size: 1f).Put("fruit/cymanti", x, y, yaw: 40f, size: 1.2f, up: ON_ALGAE),
      BuildingType.Temple => scene.Put("buildings/field_temple", x, y),
      _ => scene.Put("buildings/" + ModelLibrary.SnakeCase(building.ToString()), x, y),
    };
  }

  // Tribes ------------------------------------------------------------------------------------------------------------------------------

  /// <summary>A corner of their land: the capital, what grows around it, and whoever comes to say hello.</summary>
  private Diorama Of(ModelLibrary models, TribeType type) {
    var data = book.DataOf(type)!;
    var (forest, mountain, water) = (data.TerrainRate.ForestRate, data.TerrainRate.MountainRate, data.TerrainRate.WaterRate);
    // Where the land is nothing special there is just another field.
    var beside = Math.Max(water, Math.Max(forest, mountain)) switch { < 0.95f => '.', var most when most == forest => 'f', var most when most == mountain => 'm', _ => '~' };
    (string Model, float Rate)[] fields = [("fruit/*", data.SpawnRate.FruitRate), ("crops/*", data.SpawnRate.CropRate)];
    var scene = new Diorama(models, type, color, type == TribeType.Polaris ? ".i" : $".{beside}", "..");
    if (type == TribeType.Aquarion) scene.Put("terrain/flooded", 0, 1, size: 1f).Put("terrain/flooded", 1, 1, yaw: 90f, size: 1f);
    if (beside == '~' && type != TribeType.Polaris) scene.Put("resources/fish", 1, 0, yaw: 30f, size: 1.1f);
    if (beside == '.') scene.Put(fields.MinBy(field => field.Rate).Model, 1, 0, yaw: 30f, size: 1.2f);
    return scene.City(0, 0, 3, capital: true).Put(fields.MaxBy(field => field.Rate).Model, 0, 1, yaw: 30f, size: 1.2f).Unit(data.StartingUnit, 1, 1, YawOf(data.StartingUnit), type, size: 1.12f);
  }
}
