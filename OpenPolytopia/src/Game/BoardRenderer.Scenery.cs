namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Everything that does not move: tray, table, tiles, nature, buildings, cities, roads and borders.</summary>
public partial class BoardRenderer {
  private const float LEDGE_Y = 0.14f;
  private const float PLAZA_Y = 0.020f;
  private const float FARM_Y = 0.030f;
  private const float DECK_Y = 0.166f;
  private const float ICE_Y = 0.036f;
  private const float ALGAE_Y = 0.022f;
  private const float RAIL = 0.468f;
  private const float LIGHTHOUSE_CORNER = 0.27f;
  private const int ICE_BANK = 6;
  private const float TABLE_SPAN = 4.4f;

  private static readonly Color _fogColor = Color.FromHtml("#4A6A80");
  private static readonly Color _cloudColor = Colors.White;

  /// <summary>Places around the unit, or on an empty tile, where trees grow: x, z and size.</summary>
  private static readonly Vector3[] _openGrove = [new(-0.26f, 1.00f, -0.24f), new(0.20f, 1.06f, -0.29f), new(-0.29f, 0.90f, 0.20f), new(0.17f, 0.96f, 0.14f)];
  private static readonly Vector3[] _backGrove = [new(-0.32f, 0.94f, -0.32f), new(0.08f, 1.00f, -0.36f), new(-0.36f, 0.92f, 0.08f), new(0.36f, 0.66f, -0.24f), new(-0.24f, 0.64f, 0.36f)];
  /// <summary>House lots of a city: x, z and size. Cities fill them in this order while they grow.</summary>
  private static readonly Vector3[] _lots = [new(0.17f, 0.92f, -0.31f), new(-0.31f, 0.92f, 0.17f), new(0.36f, 0.78f, -0.10f), new(-0.10f, 0.78f, 0.36f)];

  private readonly HashSet<uint> _tilesBuiltWithTroop = [];

  /// <summary>What the builder needs to know about the tile it is working on.</summary>
  private readonly record struct Site(ClientGameState State, Vector2I Pos, Tile Tile, uint Hash, bool Occupied) {
    public Vector3 Top { get; } = TileOrigin(Pos) + new Vector3(0f, TileTopY(Tile.Kind), 0f);
    public string Biome => ModelLibrary.TribeFile(Tile.Biome);
    public Color Owner => TechCatalog.PlayerColor((uint)Tile.Owner);
  }

  private void RebuildScenery(ClientGameState state) {
    _scenery.Begin();
    _tilesBuiltWithTroop.Clear();
    var size = state.WorldSize;
    if (size > 0) {
      LayTray(size);
      // The closest tiles come first: what they cover doesn't have to be painted.
      for (var i = size * size; i-- > 0;) {
        var pos = state.Grid.IndexToGridPosition(i);
        var occupied = state.Troops[pos].IsValid();
        var site = new Site(state, pos, state.Grid[i], HashTile(pos.X, pos.Y), occupied);
        if (!IsShown(state, pos)) {
          LayFaceDown(site);
          continue;
        }
        if (occupied) _tilesBuiltWithTroop.Add(i);
        BuildTile(site);
      }
      LayTradeRoutes(state);
    }
    _scenery.Commit(new Aabb(new Vector3(-8f, -2f, -8f), new Vector3(size + 16f, 8f, size + 16f)));
  }

  private void BuildTile(in Site site) {
    var tile = site.Tile;
    if (IsSea(tile.Kind)) LaySea(site);
    else LayLand(site);
    LayOverlay(site);

    if (tile.Kind == TileKind.Village) {
      if (TroopMovement.IsRoad(tile)) LayRoadArms(site, "terrain/road", LAND_TOP_Y);
      BuildCity(site);
    }
    else {
      if (tile.Roads) LayRoad(site);
      if (tile.Wonder != Wonder.None) Put(site, Portraits.MonumentFile(Monuments.BuildingOf(tile.Wonder))!, BuildingSpot(site), size: BuildingSize(site));
      if (tile.Ruin) BuildRuin(site);
      switch (tile.Kind) {
        case TileKind.Field: BuildField(site); break;
        case TileKind.Forest: BuildForest(site); break;
        case TileKind.Mountain: BuildMountain(site); break;
        default: BuildSea(site); break;
      }
    }
    if (tile.Owner > 0) LayBorder(site);
    if (GameHud.IsLighthouse(site.State, site.Pos)) Put(site, "buildings/lighthouse", LighthouseSpot(site), size: 0.78f);
  }

  /// <summary>In the mountains a ruin lies on the ledge in front of the rock, or beside it when a piece needs the ledge.</summary>
  private void BuildRuin(in Site site) {
    var yaw = Chance(site.Hash, 1) < 0.5f ? 0f : 90f;
    if (site.Tile.Kind != TileKind.Mountain) Put(site, "buildings/ruin", BuildingSpot(site), yaw, BuildingSize(site));
    else if (site.Occupied) Put(site, "buildings/ruin", new Vector3(0.31f, 0.01f, -0.17f), 0f, 0.44f);
    else Put(site, "buildings/ruin", new Vector3(0.15f, LEDGE_Y * 0.93f, 0.15f), 0f, 0.74f);
  }

  /// <summary>Lighthouses keep to the very corner of the map, whatever else is on the tile.</summary>
  private static Vector3 LighthouseSpot(in Site site) => new(
    site.Pos.X == 0 ? -LIGHTHOUSE_CORNER : LIGHTHOUSE_CORNER, SurfaceRise(site), site.Pos.Y == 0 ? -LIGHTHOUSE_CORNER : LIGHTHOUSE_CORNER);

  // Placing ---------------------------------------------------------------------------------------------------

  /// <summary>Seeds that shift the grain without changing the shade, for pieces that must match their neighbors.</summary>
  private static float QuietSeed(uint hash) => ((hash % 7) + 0.5f) / 7.31f;

  /// <param name="site">Tile to work on.</param>
  /// <param name="model">Model to place.</param>
  /// <param name="spot">Offset from the middle of the tile, Y is up from its surface.</param>
  /// <param name="yaw">Degrees.</param>
  /// <param name="size">Scale.</param>
  /// <param name="tint">Dye of the tintable parts, the color of the owner when missing.</param>
  /// <param name="seed">Random seed for grain and shade.</param>
  /// <param name="shadow">Whether the piece casts a shadow.</param>
  /// <param name="material">Instead of the usual paint.</param>
  private void Put(in Site site, string model, Vector3 spot = default, float yaw = 0f, float size = 1f, Color? tint = null, float? seed = null, bool shadow = true, Material? material = null) {
    var basis = new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size));
    var dye = ModelBatcher.Dye(tint ?? site.Owner, seed ?? 0.05f + (0.9f * Chance(site.Hash, model.Length)));
    _scenery.Add(_models[model], new Transform3D(basis, site.Top + spot), dye, shadow, material);
  }

  /// <summary>Buildings make room when a piece stands on the same tile.</summary>
  private static Vector3 BuildingSpot(in Site site) => site.Occupied ? new Vector3(-0.15f, SurfaceRise(site), -0.15f) : new Vector3(0f, SurfaceRise(site), 0f);
  private static float BuildingSize(in Site site) => site.Occupied ? 0.72f : 0.96f;

  private static float SurfaceRise(in Site site) => OverlayRise(site.State.GetOverlay(site.Pos));
  private static float OverlayRise(TileOverlay overlay) => overlay switch {
    TileOverlay.Ice => ICE_Y,
    TileOverlay.Algae => ALGAE_Y,
    _ => 0f,
  };

  // The table around the board --------------------------------------------------------------------------------------

  private void LayTray(uint worldSize) {
    var span = worldSize * TILE_SIZE;
    var middle = (span - TILE_SIZE) * 0.5f;
    var center = new Vector3(middle, 0f, middle);
    var wood = ModelBatcher.Dye(Colors.White, QuietSeed(0));
    for (var side = 0; side < 4; side++) {
      var turn = new Basis(Vector3.Up, side * Mathf.Pi * 0.5f);
      _scenery.Add(_models["table/tray_edge"], new Transform3D(turn * Basis.FromScale(new Vector3(span, 1f, 1f)), center + (turn * new Vector3(0f, 0f, span * 0.5f))), wood);
      _scenery.Add(_models["table/tray_corner"], new Transform3D(turn, center + (turn * new Vector3(span * 0.5f, 0f, span * 0.5f))), wood);
    }

    _tableMaterial?.SetShaderParameter("center", new Vector2(middle, middle));
    _tableMaterial?.SetShaderParameter("reach", span * 0.7071f);
    // The table goes on until its light has died, however big the board is.
    if (_table != null) {
      var size = Mathf.Max(1f, span * TABLE_SPAN / _tableSize);
      _table.Transform = new Transform3D(Basis.FromScale(new Vector3(size, 1f, size)), new Vector3(middle, _table.Position.Y, middle));
    }

    // Things somebody left on the table, always at the same distance from the tray.
    var far = middle + (span * 0.5f);
    foreach (var (model, x, z, yaw) in ((string, float, float, float)[])[
      ("coins", far + 1.35f, span * 0.22f, 20f), ("die", far + 1.05f, span * 0.52f, 34f), ("die", far + 1.62f, span * 0.60f, 71f), ("cards", far + 1.75f, span * 0.86f, -14f),
      ("notebook", span * 0.20f, far + 1.95f, 16f), ("pencil", span * 0.20f - 0.7f, far + 1.20f, 78f), ("meeples", span * 0.58f, far + 1.15f, 0f), ("coin", span * 0.80f, far + 1.35f, 0f),
      ("mug", -2.45f, span * 0.72f, 200f), ("compass", -1.95f, span * 0.30f, 60f), ("scroll", span * 0.42f, -2.25f, 8f), ("meeples", span * 0.86f, -1.75f, 140f),
    ]) {
      var place = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), new Vector3(x, -0.44f, z));
      _scenery.Add(_models["table/" + model], place, ModelBatcher.Dye(Colors.White, QuietSeed((uint)(yaw + 400f))));
    }
  }

  // Tiles -----------------------------------------------------------------------------------------------------------------

  private void LayFaceDown(in Site site) {
    var hash = site.Hash;
    var shade = ((site.Pos.X + site.Pos.Y) & 1) == 0 ? _fogColor : _fogColor.Darkened(0.05f);
    var place = new Transform3D(new Basis(Vector3.Up, (hash % 4) * Mathf.Pi * 0.5f), TileOrigin(site.Pos) + new Vector3(0f, LAND_TOP_Y, 0f));
    _scenery.Add(_models[FogModel(hash)], place, ModelBatcher.Dye(shade, QuietSeed(hash)), shadow: false, LoadMaterial(GROUND_MATERIAL));

    if (site.State.SensesRuinAt(site.Pos)) {
      _scenery.Add(_models["terrain/ruin_flame"], new Transform3D(Basis.Identity, place.Origin), ModelBatcher.Dye(Colors.White, QuietSeed(hash)), shadow: false, LoadMaterial(FLAME_MATERIAL));
      return;
    }

    // Clouds gather where the known world ends. They show their front to the player, give or take a little.
    var frontier = false;
    foreach (var dir in _allDirs) frontier |= site.State.IsInside(site.Pos + dir) && IsShown(site.State, site.Pos + dir);
    if (Chance(hash, 3) > (frontier ? 0.30f : 0.13f)) return;
    var size = 0.92f + (0.34f * Chance(hash, 4));
    var spot = new Vector3((Chance(hash, 5) - 0.5f) * 0.24f, LAND_TOP_Y + 0.06f, (Chance(hash, 6) - 0.5f) * 0.24f);
    var basis = new Basis(Vector3.Up, Mathf.DegToRad(45f + ((Chance(hash, 7) - 0.5f) * 36f))).Scaled(new Vector3(size, size, size));
    _scenery.Add(_models[(hash % 3) switch { 0 => "terrain/cloud_a", 1 => "terrain/cloud_b", _ => "terrain/cloud_c" }], new Transform3D(basis, TileOrigin(site.Pos) + spot), ModelBatcher.Dye(_cloudColor, Chance(hash, 8)));
  }

  private static string FogModel(uint hash) => (hash / 7 % 3) switch { 0 => "terrain/fog_a", 1 => "terrain/fog_b", _ => "terrain/fog_c" };

  private void LayLand(in Site site) {
    var ground = TechCatalog.BiomeGroundColor(site.Tile.Biome);
    if (((site.Pos.X + site.Pos.Y) & 1) == 0) ground = ground.Darkened(0.045f);
    var variant = (site.Hash / 5 % 3) switch { 0 => "terrain/land_a", 1 => "terrain/land_b", _ => "terrain/land_c" };
    Put(site, variant, yaw: (site.Hash % 4) * 90f, tint: ground, seed: QuietSeed(site.Hash), shadow: false, material: LoadMaterial(GROUND_MATERIAL));

    // Beaches where the land meets the sea.
    var sand = TechCatalog.BiomeShoreColor(site.Tile.Biome);
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (_cardinalDirs[i], _cardinalDirs[(i + 1) % 4]);
      if (SeaLevel(site.State, site.Pos + dir) is not { } level) continue;
      var spot = new Vector3(0f, level - LAND_TOP_Y, 0f);
      Put(site, "terrain/shore", spot, i * 90f, tint: sand, seed: QuietSeed(site.Hash), shadow: false, material: LoadMaterial(GROUND_MATERIAL));
      if (SeaLevel(site.State, site.Pos + side) != null && SeaLevel(site.State, site.Pos + dir + side) is { } corner) {
        Put(site, "terrain/shore_corner", new Vector3(0f, corner - LAND_TOP_Y, 0f), i * 90f, tint: sand, seed: QuietSeed(site.Hash), shadow: false, material: LoadMaterial(GROUND_MATERIAL));
      }
    }
  }

  private float? SeaLevel(ClientGameState state, Vector2I pos) =>
    state.IsInside(pos) && IsShown(state, pos) && IsSea(state.Grid[pos].Kind) ? TileTopY(state.Grid[pos].Kind) : null;

  private void LaySea(in Site site) {
    var (coast, shelf, ocean) = (0, 0, site.Tile.Kind == TileKind.Ocean);
    for (var i = 0; i < _allDirs.Length; i++) {
      var next = site.Pos + _allDirs[i];
      if (!site.State.IsInside(next) || !IsShown(site.State, next)) continue;
      var kind = site.State.Grid[next].Kind;
      if (!IsSea(kind)) coast |= 1 << i;
      else if (kind != site.Tile.Kind) shelf |= 1 << i;
    }
    var frozen = site.State.GetOverlay(site.Pos) == TileOverlay.Ice;
    var info = new Color(coast / 255f, ocean ? 1f : 0f, frozen ? 1f : 0f, shelf / 255f);
    _scenery.Add(_models["terrain/water"], new Transform3D(Basis.Identity, site.Top), info, shadow: false, LoadMaterial(WATER_MATERIAL));
  }

  private void LayOverlay(in Site site) {
    var overlay = site.State.GetOverlay(site.Pos);
    var model = overlay switch {
      TileOverlay.Ice => "terrain/ice",
      TileOverlay.Algae => "terrain/algae",
      TileOverlay.Flooded => "terrain/flooded",
      TileOverlay.Spores => "terrain/spores",
      _ => null,
    };
    if (model != null) Put(site, model, yaw: overlay == TileOverlay.Spores ? 0f : (site.Hash % 4) * 90f, shadow: overlay != TileOverlay.Flooded);
  }

  // Nature --------------------------------------------------------------------------------------------------------------------

  private void BuildField(in Site site) {
    var tile = site.Tile;
    var building = tile.GetTileBuilding<FieldTileBuilding>();
    if (building != FieldTileBuilding.None) {
      BuildOnField(site, building);
      return;
    }

    var resource = tile.GetTileModifier<FieldTileModifier>();
    var spot = site.Occupied ? new Vector3(-0.22f, 0f, -0.22f) : tile.Roads ? new Vector3(-0.20f, 0f, 0.20f) : Vector3.Zero;
    var size = site.Occupied || tile.Roads ? 0.86f : 1.22f;
    switch (resource) {
      case FieldTileModifier.Fruit:
        Put(site, "fruit/" + site.Biome, spot, 25f + (Chance(site.Hash, 11) * 40f), size);
        break;
      case FieldTileModifier.Crop:
        Put(site, "crops/" + site.Biome, spot, (site.Hash % 4) * 90f, size, shadow: true);
        break;
      default:
        if (!site.Occupied && !tile.Roads && !tile.Ruin && Chance(site.Hash, 12) < 0.62f) {
          spot = new Vector3((Chance(site.Hash, 13) - 0.5f) * 0.36f, 0f, (Chance(site.Hash, 14) - 0.5f) * 0.36f);
          Put(site, "ground/" + site.Biome, spot, Chance(site.Hash, 15) * 360f, 1.0f + (Chance(site.Hash, 16) * 0.35f));
        }
        break;
    }
  }

  private void BuildForest(in Site site) {
    var building = site.Tile.GetTileBuilding<ForestTileBuilding>();
    var animal = building == ForestTileBuilding.None && site.Tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal;
    var crowded = site.Occupied || building != ForestTileBuilding.None || animal || site.Tile.Ruin || site.Tile.Roads;

    var grove = crowded ? _backGrove : _openGrove;
    var count = building != ForestTileBuilding.None || site.Tile.Ruin ? 2 : site.Tile.Roads ? 3 : grove.Length;
    for (var i = 0; i < count; i++) {
      var (x, size, z) = grove[i];
      var salt = 20 + (i * 5);
      var spot = new Vector3(x + ((Chance(site.Hash, salt) - 0.5f) * 0.07f), 0f, z + ((Chance(site.Hash, salt + 1) - 0.5f) * 0.07f));
      var tree = Chance(site.Hash, salt + 2) < 0.62f ? "_a" : "_b";
      Put(site, $"trees/{site.Biome}{tree}", spot, Chance(site.Hash, salt + 3) * 360f, size * (0.92f + (0.18f * Chance(site.Hash, salt + 4))), seed: Chance(site.Hash, salt + 4));
    }

    switch (building) {
      case ForestTileBuilding.LumberHut:
        Put(site, "buildings/lumber_hut", site.Occupied ? new Vector3(-0.12f, 0f, -0.12f) : new Vector3(0.09f, 0f, 0.09f), size: site.Occupied ? 0.70f : 0.90f);
        break;
      case ForestTileBuilding.Temple:
        Put(site, "buildings/forest_temple", BuildingSpot(site), size: BuildingSize(site));
        break;
      case ForestTileBuilding.Sanctuary:
        Put(site, "buildings/sanctuary", BuildingSpot(site), size: BuildingSize(site));
        break;
      case var _ when Construction.IsMycelium(site.Tile):
        Put(site, "buildings/mycelium", BuildingSpot(site), size: BuildingSize(site));
        break;
      default:
        if (animal) Put(site, "animals/" + site.Biome, site.Occupied ? new Vector3(-0.17f, 0f, -0.12f) : new Vector3(0.13f, 0f, 0.13f), 18f + (Chance(site.Hash, 9) * 54f), site.Occupied ? 0.90f : 1.18f);
        break;
    }
  }

  private void BuildMountain(in Site site) {
    Put(site, $"mountains/{site.Biome}{(site.Hash / 3 % 2 == 0 ? "_a" : "_b")}", size: 0.95f);
    switch (site.Tile.GetTileBuilding<MountainTileBuilding>()) {
      case MountainTileBuilding.Mine:
        Put(site, "buildings/mine", site.Occupied ? new Vector3(0.24f, 0f, -0.18f) : new Vector3(0.06f, 0f, 0.06f), site.Occupied ? 30f : 0f, site.Occupied ? 0.62f : 1.0f);
        break;
      case MountainTileBuilding.Temple:
        Put(site, "buildings/mountain_temple", site.Occupied ? new Vector3(0.30f, 0f, -0.16f) : new Vector3(0.14f, LEDGE_Y * 0.93f, 0.14f), size: site.Occupied ? 0.60f : 0.92f);
        break;
      default:
        if (site.Tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore) {
          Put(site, "ore/" + site.Biome, site.Occupied ? new Vector3(0.35f, 0f, -0.08f) : new Vector3(0.14f, LEDGE_Y * 0.93f, 0.14f), 45f, site.Occupied ? 0.80f : 1.15f);
        }
        break;
    }
  }

  private void BuildSea(in Site site) {
    var tile = site.Tile;
    var building = tile.Kind == TileKind.Water ? (int)tile.GetTileBuilding<WaterTileBuilding>() : tile.Building;
    if (tile.Building == ICE_BANK) {
      Put(site, "buildings/ice_bank", BuildingSpot(site), size: BuildingSize(site));
      return;
    }
    switch ((WaterTileBuilding)building) {
      case WaterTileBuilding.Port:
        Put(site, "buildings/port", yaw: PortYaw(site.State, site.Pos));
        return;
      case WaterTileBuilding.Temple:
        Put(site, tile.Kind == TileKind.Ocean ? "buildings/ocean_temple" : "buildings/water_temple", BuildingSpot(site), size: BuildingSize(site));
        return;
      case WaterTileBuilding.Outpost:
        Put(site, "buildings/outpost", BuildingSpot(site), size: BuildingSize(site));
        return;
      case WaterTileBuilding.Algae:
        Put(site, "buildings/algae", BuildingSpot(site), size: BuildingSize(site));
        return;
      case WaterTileBuilding.Clathrus:
        Put(site, "buildings/clathrus", BuildingSpot(site), size: BuildingSize(site));
        return;
    }

    var spot = site.Occupied ? new Vector3(-0.24f, 0f, -0.20f) : Vector3.Zero;
    var size = site.Occupied ? 0.80f : 1.15f;
    // Water and ocean number their resources in the same way.
    switch (tile.GetTileModifier<WaterTileModifier>()) {
      case WaterTileModifier.Fish: Put(site, "resources/fish", spot, Chance(site.Hash, 9) * 60f, size); break;
      case WaterTileModifier.Star: Put(site, "resources/starfish", spot, Chance(site.Hash, 9) * 72f, size); break;
    }
  }

  private static float PortYaw(ClientGameState state, Vector2I pos) =>
    PortLandDirection(state, pos) is { } land ? Mathf.RadToDeg(YawTowards(-land)) : 0f;

  // Buildings -----------------------------------------------------------------------------------------------------------------------

  private void BuildOnField(in Site site, FieldTileBuilding building) {
    var (spot, size) = (BuildingSpot(site), BuildingSize(site));
    switch (building) {
      case FieldTileBuilding.Farm when Construction.TypeAt(site.State, site.Pos) == BuildingType.Fungi:
        Put(site, $"buildings/fungi_{Construction.LevelOf(site.State, site.Pos)}", spot, size: size);
        break;
      case FieldTileBuilding.Farm:
        Put(site, "buildings/farm");
        foreach (var (x, z) in ((float, float)[])[(0.21f, -0.21f), (-0.21f, 0.21f), (0.21f, 0.21f), (-0.17f, -0.17f)]) {
          if (site.Occupied && x > 0f && z > 0f) continue;
          Put(site, "crops/" + site.Biome, new Vector3(x, FARM_Y, z), size: 1.05f, seed: Chance(site.Hash, (int)((x + (3f * z)) * 100f)), shadow: false);
        }
        break;
      case FieldTileBuilding.Windmill:
        Put(site, "buildings/windmill", spot, size: size);
        var hub = new Vector3(0.1345f, 0.425f, 0.1345f) * size;
        Put(site, "buildings/windmill_sails", spot + hub, 45f, size, material: LoadMaterial(TURNING_MATERIAL));
        break;
      case FieldTileBuilding.Sawmill: Put(site, "buildings/sawmill", spot, size: size); break;
      case FieldTileBuilding.Forge: Put(site, "buildings/forge", spot, size: size); break;
      case FieldTileBuilding.Market: Put(site, "buildings/market", spot, size: size); break;
      case FieldTileBuilding.Temple: Put(site, "buildings/field_temple", spot, size: size); break;
      case FieldTileBuilding.Altar: Put(site, Construction.IsMycelium(site.Tile) ? "buildings/mycelium" : "buildings/ice_bank", spot, size: size); break;
    }
  }

  private void BuildCity(in Site site) {
    if (site.Tile.City == 0 || site.Tile.GetCustomData<CityData>() is not { Level: > 0 } city) {
      Put(site, "buildings/village", site.Occupied ? new Vector3(-0.10f, 0f, -0.10f) : default, size: site.Occupied ? 0.80f : 0.96f);
      return;
    }

    var color = TechCatalog.PlayerColor((uint)city.Owner);
    var floor = new Vector3(0f, PLAZA_Y, 0f);
    Put(site, "cities/plaza", tint: color, seed: QuietSeed(site.Hash), shadow: false);
    var hall = Mathf.Min(0.90f + (city.Level * 0.045f), 1.16f);
    Put(site, $"cities/{site.Biome}_hall", floor + new Vector3(-0.17f, 0f, -0.17f), size: hall, tint: color);
    var houses = Math.Min(city.Level, _lots.Length);
    for (var i = 0; i < houses; i++) {
      var (x, size, z) = _lots[i];
      Put(site, $"cities/{site.Biome}_house", floor + new Vector3(x, 0f, z), size: size, tint: color, seed: Chance(site.Hash, 40 + i));
    }

    if (city.Wall) Put(site, "cities/wall", tint: color);
    if (city.Capital) Put(site, "cities/capital_banner", floor + new Vector3(-0.38f, 0f, -0.38f), tint: color);
    // Rewards take the front corners, next to the piece that guards the city.
    if (city.Forge) Put(site, "cities/workshop", floor + new Vector3(-0.32f, 0f, 0.37f), size: 0.72f, tint: color);
    if (city.Parks > 0) Put(site, "cities/park", floor + new Vector3(0.37f, 0f, -0.32f), size: 0.72f, tint: color);
    if (city.Capital && VisitingEmbassy(site.State, (uint)city.Owner) is { } guest) {
      Put(site, "buildings/embassy", floor + new Vector3(0.36f, 0f, 0.36f), size: 0.72f, tint: guest);
    }
  }

  /// <summary>Color of the first player who has an embassy with the owner of a capital.</summary>
  private static Color? VisitingEmbassy(ClientGameState state, uint ownerId) {
    if (state.GetPlayer(ownerId)?.Embassies is { Count: > 0 } own) return TechCatalog.PlayerColor(own[0]);
    foreach (var player in state.Players) {
      if (player.PlayerId != ownerId && player.Embassies != null && player.Embassies.Contains(ownerId)) return TechCatalog.PlayerColor(player.PlayerId);
    }
    return null;
  }

  // Roads ------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Roads run into other roads, cities and piers; the square of a city only opens towards real roads.</summary>
  private static bool RunsInto(Tile from, Tile to) => to.Roads || (from.Kind != TileKind.Village && (TroopMovement.IsRoad(to) || IsPort(to)));

  private void LayRoad(in Site site) {
    var kind = IsSea(site.Tile.Kind) ? "terrain/bridge" : "terrain/road";
    Put(site, kind + "_hub", yaw: (site.Hash % 6) * 60f, seed: QuietSeed(site.Hash));
    if (LayRoadArms(site, kind, TileTopY(site.Tile.Kind)) > 0) return;
    // A road that leads nowhere yet still looks like a road.
    Put(site, kind, seed: QuietSeed(site.Hash));
    Put(site, kind, yaw: 180f, seed: QuietSeed(site.Hash + 1));
  }

  private int LayRoadArms(in Site site, string kind, float level) {
    var arms = 0;
    foreach (var dir in _allDirs) {
      var next = site.Pos + dir;
      if (!site.State.IsInside(next) || !IsShown(site.State, next) || !RunsInto(site.Tile, site.State.Grid[next])) continue;
      var diagonal = dir.X != 0 && dir.Y != 0;
      Put(site, diagonal ? kind + "_diagonal" : kind, new Vector3(0f, level - site.Top.Y, 0f), Mathf.RadToDeg(YawTowards(dir)), seed: QuietSeed(site.Hash + (uint)arms));
      arms++;
    }
    return arms;
  }

  // Borders ------------------------------------------------------------------------------------------------------------------------------------------

  private static bool IsForeign(in Site site, Vector2I dir) =>
    !site.State.IsInside(site.Pos + dir) || site.State.Grid[site.Pos + dir].Owner != site.Tile.Owner;

  private void LayBorder(in Site site) {
    var sea = IsSea(site.Tile.Kind);
    var seed = QuietSeed(0);
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (_cardinalDirs[i], _cardinalDirs[(i + 1) % 4]);
      var (edge, next) = (IsForeign(site, dir), IsForeign(site, side));
      if (edge) Put(site, sea ? "terrain/border_buoys" : "terrain/border", yaw: i * 90f, seed: seed, shadow: false);
      // Posts stand on every corner of the territory, outer and inner ones.
      if ((edge && next) || (!edge && !next && IsForeign(site, dir + side))) {
        Put(site, sea ? "terrain/border_buoy" : "terrain/border_post", new Vector3((dir.X + side.X) * RAIL, 0f, (dir.Y + side.Y) * RAIL), seed: seed, shadow: false);
      }
    }
  }
}
