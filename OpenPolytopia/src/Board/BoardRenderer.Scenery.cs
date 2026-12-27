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
  private const string ICE = "terrain/ice";
  private const float ALGAE_Y = 0.022f;
  private const float REEF_Y = 0.050f;
  /// <summary>How deep things stand in the water of flooded land. Their foam is cut at this height.</summary>
  internal const float WADE = 0.034f;
  private const float RAIL = 0.468f;
  private const float TABLE_SPAN = 4.4f;
  /// <summary>What algae carry: the fruit that grows in the land of Cymanti.</summary>
  private const string NECTAR = "fruit/cymanti";

  private static readonly Color _fogColor = Color.FromHtml("#4A6A80");

  /// <summary>Places around the unit, or on an empty tile, where trees grow: x, z and size.</summary>
  private static readonly Vector3[] _openGrove = [new(-0.26f, 1.00f, -0.24f), new(0.20f, 1.06f, -0.29f), new(-0.29f, 0.90f, 0.20f), new(0.17f, 0.96f, 0.14f)];
  private static readonly Vector3[] _backGrove = [new(-0.32f, 0.94f, -0.32f), new(0.08f, 1.00f, -0.36f), new(-0.36f, 0.92f, 0.08f), new(0.36f, 0.66f, -0.24f), new(-0.24f, 0.64f, 0.36f)];
  /// <summary>House lots of a city: x, z and size. Cities fill them in this order while they grow.</summary>
  private static readonly Vector3[] _lots = [new(0.17f, 0.92f, -0.31f), new(-0.31f, 0.92f, 0.17f), new(0.36f, 0.78f, -0.10f), new(-0.10f, 0.78f, 0.36f)];

  private readonly HashSet<uint> _tilesBuiltWithTroop = [];

  /// <summary>What the builder needs to know about the tile it is working on.</summary>
  private readonly record struct Site(ClientGameState State, Vector2I Pos, Tile Tile, uint Hash, bool Occupied) {
    /// <summary>Whether it's land below the sea, and how far the water has closed over it.</summary>
    public bool IsWet { get; init; }
    public float Fill { get; init; } = 1f;
    /// <summary>What lies on it, as far as anybody can see.</summary>
    public TileOverlay Cover { get; init; }
    public Vector3 Top => TileOrigin(Pos) + new Vector3(0f, IsWet ? WATER_TOP_Y : TileTopY(Tile.Kind), 0f);
    public string Biome => ModelLibrary.TribeFile(Tile.Biome);
    public Color Owner => State.ColorOf((uint)Tile.Owner);
  }

  private Site SiteAt(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    // The frost isn't there yet.
    if (_shivering.TryGetValue(state.Grid.GridPositionToIndex(pos), out var warm) && !warm.IsFrozen) tile.Biome = warm.Biome;
    return new(state, pos, tile, HashTile(pos.X, pos.Y), state.Troops[pos].IsValid()) { IsWet = IsWet(state, pos), Cover = CoverAt(state, pos) };
  }

  private void RebuildScenery(ClientGameState state) {
    _scenery.Begin();
    _tilesBuiltWithTroop.Clear();
    var size = state.WorldSize;
    if (size > 0) {
      LayTray(size);
      // The closest tiles come first: what they cover doesn't have to be painted.
      for (var i = size * size; i-- > 0;) {
        // Somebody else is taking care of the ones that are moving.
        if (_turning.ContainsKey(i) || _diving.ContainsKey(i) || _shivering.ContainsKey(i) || _working.ContainsKey(i)) continue;
        var site = SiteAt(state, state.Grid.IndexToGridPosition(i));
        if (!IsShown(state, site.Pos)) {
          LayCover(site);
          continue;
        }
        if (site.Occupied) _tilesBuiltWithTroop.Add(i);
        BuildTile(site);
      }
      LayTradeRoutes(state);
    }
    _everywhere = new Aabb(new Vector3(-8f, -2f, -8f), new Vector3(size + 16f, 8f, size + 16f));
    _scenery.Commit(_everywhere);
  }

  private void BuildTile(in Site site) {
    var tile = site.Tile;
    LayGround(site);
    if (!IsSea(tile.Kind) && !site.IsWet) LayBeaches(site);
    LayOverlay(site);

    if (Construction.IsLighthouse(tile)) {
      BuildLighthouse(site);
    }
    else if (tile.Kind == TileKind.Village) {
      if (TroopMovement.IsRoad(tile)) LayRoadArms(site, "terrain/way_arm", LAND_TOP_Y, out _);
      BuildCity(site);
    }
    else {
      if (tile.Roads) {
        var road = site;
        LayRising(site, default, 1f, () => LayRoad(road), isFlat: true);
      }
      if (tile.Wonder != Wonder.None) BuildWork(site, Monuments.BuildingOf(tile.Wonder), BuildingSpot(site), BuildingSize(site));
      if (tile.Ruin) BuildRuin(site);
      switch (tile.Kind) {
        case TileKind.Field: BuildField(site); break;
        case TileKind.Forest: BuildForest(site); break;
        case TileKind.Mountain: BuildMountain(site); break;
        default: BuildSea(site); break;
      }
    }
    // What the microbes are eating bubbles until the end of the turn.
    if (Construction.IsDecaying(tile)) Put(site, "fx/poisoned", BuildingSpot(site), size: 1.6f, shadow: false, material: MarkerMaterial("bubbles"));
    if (tile.Owner > 0) LayBorder(site);
    // In matches from before 0.5.0 they have to share their corner with whatever is there.
    if (!Construction.IsLighthouse(tile) && Monuments.LighthouseAt(site.State, site.Pos) != 0) BuildLighthouse(site);
  }

  /// <summary>How large a parcel is on a tile, compared with the one that somebody finds on their doormat.</summary>
  private const float PARCEL = 0.32f;

  /// <summary>In the mountains a ruin lies on the ledge in front of the rock, or beside it when a piece needs the ledge.</summary>
  private void BuildRuin(in Site site) {
    var yaw = Chance(site.Hash, 1) < 0.5f ? 0f : 90f;
    if (Construction.IsParcel(site.State, site.Pos)) {
      Stand(site, "table/delivery", BuildingSpot(site), 20f + (Chance(site.Hash, 2) * 50f), BuildingSize(site) * PARCEL);
      return;
    }
    if (site.Tile.Kind != TileKind.Mountain) Stand(site, "buildings/ruin", BuildingSpot(site), yaw, BuildingSize(site));
    else if (site.Occupied) Put(site, "buildings/ruin", new Vector3(0.31f, 0.01f, -0.17f), 0f, 0.44f);
    else Put(site, "buildings/ruin", new Vector3(0.15f, LEDGE_Y * 0.93f, 0.15f), 0f, 0.74f);
  }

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
    Lay(_models[model], new Transform3D(basis, site.Top + spot), dye, shadow, material, isGround: _pose is { CarriesWorks: true } && IsWork(model), isSheet: model == ICE);
  }

  /// <summary>Whether somebody has put it there, and it didn't come out of the ground.</summary>
  private static bool IsWork(string model) => model.StartsWith("buildings/", StringComparison.Ordinal) || model.StartsWith("cities/", StringComparison.Ordinal) ||
    model.StartsWith("terrain/way", StringComparison.Ordinal) || model.StartsWith("terrain/border", StringComparison.Ordinal) ||
    model.StartsWith("terrain/shore", StringComparison.Ordinal);

  /// <summary>Puts something on the ground of a tile. When that is below the sea it stands in the water, with foam all around it.</summary>
  private void Stand(in Site site, string model, Vector3 spot = default, float yaw = 0f, float size = 1f, Color? tint = null, float? seed = null, bool shadow = true, Material? material = null) {
    if (site.IsWet) spot.Y -= WADE * size * site.Fill;
    Put(site, model, spot, yaw, size, tint, seed, shadow, material);
    if (!site.IsWet || site.Fill < CLOSED || _models[model].Foam is not { } foam) return;
    var basis = new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size));
    Lay(foam, new Transform3D(basis, site.Top + spot), ModelBatcher.Dye(Colors.White, QuietSeed(0)), shadow: false);
  }

  /// <summary>Buildings make room when a piece stands on the same tile.</summary>
  private static Vector3 BuildingSpot(in Site site) => site.Occupied ? new Vector3(-0.15f, SurfaceRise(site), -0.15f) : new Vector3(0f, SurfaceRise(site), 0f);
  private static float BuildingSize(in Site site) => site.Occupied ? 0.72f : 0.96f;

  private static float SurfaceRise(in Site site) => OverlayRise(site.Cover);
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

    Things.Lay(worldSize);
  }

  // Tiles -----------------------------------------------------------------------------------------------------------------

  /// <summary>The back of a tile that nobody has turned over yet.</summary>
  private void LayCover(in Site site) {
    var hash = site.Hash;
    var shade = ((site.Pos.X + site.Pos.Y) & 1) == 0 ? _fogColor : _fogColor.Darkened(0.05f);
    var place = new Transform3D(new Basis(Vector3.Up, (hash % 4) * Mathf.Pi * 0.5f), TileOrigin(site.Pos) + new Vector3(0f, LAND_TOP_Y, 0f));
    Lay(_models[FogModel(hash)], place, ModelBatcher.Dye(shade, QuietSeed(hash)), shadow: false, LoadMaterial(GROUND_MATERIAL), isGround: true);
    LaySmoke(site);
    if (!site.State.SensesRuinAt(site.Pos)) return;
    var (around, dye) = (new Transform3D(Basis.Identity, place.Origin), ModelBatcher.Dye(Colors.White, QuietSeed(0)));
    Lay(_models["fx/pollen"], around, dye, shadow: false, LoadMaterial(POLLEN_MATERIAL), roam: POLLEN_HEIGHT);
    // While the flowers grow or swing, somebody else takes care of them.
    if (_ringing.ContainsKey(site.State.Grid.GridPositionToIndex(site.Pos))) return;
    Lay(_models["fx/bell_light"], around, dye, shadow: false, LoadMaterial(GAPS_MATERIAL));
    Lay(_models["terrain/ruin_bells"], around, dye, material: LoadMaterial(BELLS_MATERIAL));
  }

  private static string FogModel(uint hash) => (hash / 7 % 3) switch { 0 => "terrain/fog_a", 1 => "terrain/fog_b", _ => "terrain/fog_c" };

  /// <summary>The tile itself, bare.</summary>
  private void LayGround(in Site site) {
    if (IsSea(site.Tile.Kind)) {
      LaySea(site);
      return;
    }
    var ground = GroundAt(site);
    if (((site.Pos.X + site.Pos.Y) & 1) == 0) ground = ground.Darkened(0.045f);
    if (site.IsWet) {
      LayFlood(site, ground);
      return;
    }
    var variant = (site.Hash / 5 % 3) switch { 0 => "terrain/land_a", 1 => "terrain/land_b", _ => "terrain/land_c" };
    Lay(_models[variant], new Transform3D(new Basis(Vector3.Up, (site.Hash % 4) * Mathf.Pi * 0.5f), site.Top), ModelBatcher.Dye(ground, QuietSeed(site.Hash)), shadow: false, LoadMaterial(GROUND_MATERIAL), isGround: true);
  }

  /// <summary>Beaches where the land meets the sea.</summary>
  private void LayBeaches(in Site site) {
    var sand = TechCatalog.BiomeShoreColor(site.Tile.Biome);
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (_cardinalDirs[i], _cardinalDirs[(i + 1) % 4]);
      if (SeaLevel(site.State, site.Pos + dir) is not { } level) continue;
      Put(site, "terrain/shore", new Vector3(0f, level - site.Top.Y, 0f), i * 90f, tint: sand, seed: QuietSeed(site.Hash), shadow: false, material: LoadMaterial(GROUND_MATERIAL));
      if (SeaLevel(site.State, site.Pos + side) != null && SeaLevel(site.State, site.Pos + dir + side) is { } corner) {
        Put(site, "terrain/shore_corner", new Vector3(0f, corner - site.Top.Y, 0f), i * 90f, tint: sand, seed: QuietSeed(site.Hash), shadow: false, material: LoadMaterial(GROUND_MATERIAL));
      }
    }
  }

  private float? SeaLevel(ClientGameState state, Vector2I pos) =>
    state.IsInside(pos) && IsShown(state, pos) && (IsSea(state.Grid[pos].Kind) || IsWet(state, pos)) ? TopY(state, pos) : null;

  private void LaySea(in Site site) {
    var (coast, shelf, ocean) = (0, 0, site.Tile.Kind == TileKind.Ocean);
    for (var i = 0; i < _allDirs.Length; i++) {
      var next = site.Pos + _allDirs[i];
      if (!site.State.IsInside(next) || !IsShown(site.State, next)) continue;
      // Where the land is flooded the water goes on, and it's never deep.
      var kind = IsWet(site.State, next) ? TileKind.Water : site.State.Grid[next].Kind;
      if (!IsSea(kind)) coast |= 1 << i;
      else if (kind != site.Tile.Kind) shelf |= 1 << i;
    }
    var frozen = site.Cover == TileOverlay.Ice;
    var info = new Color(coast / 255f, ocean ? 1f : 0f, frozen ? 1f : 0f, shelf / 255f);
    Lay(_models["terrain/water"], new Transform3D(Basis.Identity, site.Top), info, shadow: false, LoadMaterial(WATER_MATERIAL), isGround: true);
  }

  private void LayOverlay(in Site site) {
    var overlay = site.Cover;
    var model = overlay switch {
      TileOverlay.Ice => ICE,
      TileOverlay.Algae => "terrain/algae",
      TileOverlay.Spores => "terrain/spores",
      _ => null,
    };
    if (model == null) return;
    var yaw = overlay == TileOverlay.Spores ? 0f : (site.Hash % 4) * 90f;
    if (!IsUnder(Job.Spread, site)) {
      Put(site, model, yaw: yaw);
      return;
    }
    var (place, way) = (site, yaw);
    LayRising(site, default, 1f, () => Put(place, "terrain/algae", yaw: way), isFlat: true);
  }

  // Nature --------------------------------------------------------------------------------------------------------------------

  private void BuildField(in Site site) {
    var tile = site.Tile;
    if (Construction.TypeAt(site.State, site.Pos) is { } work && tile.Wonder == Wonder.None) {
      BuildWork(site, work, BuildingSpot(site), BuildingSize(site));
      return;
    }

    var resource = tile.GetTileModifier<FieldTileModifier>();
    var spot = site.Occupied ? new Vector3(-0.22f, 0f, -0.22f) : tile.Roads ? new Vector3(-0.20f, 0f, 0.20f) : Vector3.Zero;
    var size = site.Occupied || tile.Roads ? 0.86f : 1.22f;
    switch (resource) {
      case FieldTileModifier.Fruit:
        Stand(site, "fruit/" + site.Biome, spot, 25f + (Chance(site.Hash, 11) * 40f), size);
        break;
      case FieldTileModifier.Crop when IsUnder(Job.Plant, site):
        var (field, corner, width) = (site, spot, size);
        LayRising(site, spot, size, () => Stand(field, "crops/" + field.Biome, corner, (field.Hash % 4) * 90f, width));
        break;
      case FieldTileModifier.Crop:
        Stand(site, "crops/" + site.Biome, spot, (site.Hash % 4) * 90f, size, shadow: true);
        break;
      default:
        if (!site.Occupied && !tile.Roads && !tile.Ruin && Chance(site.Hash, 12) < 0.62f) {
          spot = new Vector3((Chance(site.Hash, 13) - 0.5f) * 0.36f, 0f, (Chance(site.Hash, 14) - 0.5f) * 0.36f);
          Stand(site, "ground/" + site.Biome, spot, Chance(site.Hash, 15) * 360f, 1.0f + (Chance(site.Hash, 16) * 0.35f));
        }
        break;
    }
  }

  private void BuildForest(in Site site) {
    var work = Construction.TypeAt(site.State, site.Pos);
    var animal = work == null && site.Tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal;
    var crowded = site.Occupied || work != null || animal || site.Tile.Ruin || site.Tile.Roads;

    var grove = crowded ? _backGrove : _openGrove;
    var count = work != null || site.Tile.Ruin ? 2 : site.Tile.Roads ? 3 : grove.Length;
    if (work != null || !IsUnder(Job.Plant, site)) LayTrees(site, grove, count);
    else {
      var (forest, trees, many) = (site, grove, count);
      LayRising(site, default, 1f, () => LayTrees(forest, trees, many));
    }

    if (work == BuildingType.LumberHut) BuildWork(site, work.Value, site.Occupied ? new Vector3(-0.12f, 0f, -0.12f) : new Vector3(0.09f, 0f, 0.09f), site.Occupied ? 0.70f : 0.90f);
    else if (work is { } building) BuildWork(site, building, BuildingSpot(site), BuildingSize(site));
    else if (animal) Stand(site, "animals/" + site.Biome, site.Occupied ? new Vector3(-0.17f, 0f, -0.12f) : new Vector3(0.13f, 0f, 0.13f), 18f + (Chance(site.Hash, 9) * 54f), site.Occupied ? 0.90f : 1.18f);
  }

  private void LayTrees(in Site site, Vector3[] grove, int count) {
    for (var i = 0; i < count; i++) {
      var (x, size, z) = grove[i];
      var salt = 20 + (i * 5);
      var spot = new Vector3(x + ((Chance(site.Hash, salt) - 0.5f) * 0.07f), 0f, z + ((Chance(site.Hash, salt + 1) - 0.5f) * 0.07f));
      var tree = Chance(site.Hash, salt + 2) < 0.62f ? "_a" : "_b";
      Stand(site, $"trees/{site.Biome}{tree}", spot, Chance(site.Hash, salt + 3) * 360f, size * (0.92f + (0.18f * Chance(site.Hash, salt + 4))), seed: Chance(site.Hash, salt + 4));
    }
  }

  private void BuildMountain(in Site site) {
    Put(site, $"mountains/{site.Biome}{(site.Hash / 3 % 2 == 0 ? "_a" : "_b")}", size: 0.95f);
    switch (Construction.TypeAt(site.State, site.Pos)) {
      case BuildingType.Mine:
        BuildWork(site, BuildingType.Mine, site.Occupied ? new Vector3(0.24f, 0f, -0.18f) : new Vector3(0.06f, 0f, 0.06f), site.Occupied ? 0.62f : 1.0f);
        break;
      // Everything else stands on the ledge, or behind whoever needs it.
      case { } work:
        BuildWork(site, work, site.Occupied ? new Vector3(0.30f, 0f, -0.16f) : new Vector3(0.14f, LEDGE_Y * 0.93f, 0.14f), site.Occupied ? 0.60f : 0.92f);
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
    // A clathrus only lives in the water in the replays of old matches.
    var work = Construction.TypeAt(site.State, site.Pos) ?? (tile.Building == (int)WaterTileBuilding.Clathrus ? BuildingType.Clathrus : null);
    if (work is { } building && tile.Wonder == Wonder.None) {
      BuildWork(site, building, BuildingSpot(site), BuildingSize(site));
      return;
    }

    var spot = site.Occupied ? new Vector3(-0.24f, 0f, -0.20f) : Vector3.Zero;
    var size = site.Occupied ? 0.80f : 1.15f;
    if (site.Cover == TileOverlay.Algae && tile is { Roads: false, Ruin: false, Wonder: Wonder.None }) {
      var (place, corner, width) = (site, spot, size);
      LayRising(site, default, 1f, () => {
        if (Construction.HasNectar(place.State, place.Pos)) Put(place, NECTAR, corner + new Vector3(0f, ALGAE_Y, 0f), 25f + (Chance(place.Hash, 11) * 40f), width);
        else Put(place, "buildings/algae", BuildingSpot(place), Chance(place.Hash, 11) * 360f, BuildingSize(place));
      }, isFlat: true);
    }
    if (Construction.HasKelp(tile)) {
      Put(site, "resources/kelp", spot, Chance(site.Hash, 9) * 360f, size);
      return;
    }
    // Water and ocean number the others in the same way.
    switch (tile.GetTileModifier<WaterTileModifier>()) {
      case WaterTileModifier.Fish: Put(site, "resources/fish", spot, Chance(site.Hash, 9) * 60f, size); break;
      case WaterTileModifier.Star: Put(site, "resources/starfish", spot, Chance(site.Hash, 9) * 72f, size); break;
    }
  }

  private static float PortYaw(ClientGameState state, Vector2I pos) =>
    PortLandDirection(state, pos) is { } land ? Mathf.RadToDeg(YawTowards(-land)) : 0f;

  // Buildings -----------------------------------------------------------------------------------------------------------------------

  /// <summary>Puts up a building, with whatever belongs to it and whatever holds it up.</summary>
  private void BuildWork(in Site site, BuildingType type, Vector3 spot, float size) {
    if (Construction.IsAfloat(site.Tile, type)) {
      Put(site, "terrain/reef", spot, (site.Hash % 5) * 72f, size);
      spot.Y += REEF_Y * size;
    }
    var place = site;
    LayRising(site, spot, size, () => LayBuilding(place, type, spot, size));
  }

  private void LayBuilding(in Site site, BuildingType type, Vector3 spot, float size) {
    switch (type) {
      case BuildingType.Fungi:
        Stand(site, $"buildings/fungi_{Math.Clamp(LooksOf(site), 1, 3)}", spot, size: size);
        break;
      case BuildingType.Farm:
        Stand(site, "buildings/farm");
        foreach (var (x, z) in ((float, float)[])[(0.21f, -0.21f), (-0.21f, 0.21f), (0.21f, 0.21f), (-0.17f, -0.17f)]) {
          if (site.Occupied && x > 0f && z > 0f) continue;
          Stand(site, "crops/" + site.Biome, new Vector3(x, FARM_Y, z), size: 1.05f, seed: Chance(site.Hash, (int)((x + (3f * z)) * 100f)), shadow: false);
        }
        break;
      case BuildingType.Windmill:
        var mill = ModelLibrary.BuildingFile(type, LooksOf(site));
        Stand(site, mill, spot, size: size);
        foreach (var (name, hub) in _models[mill].Sockets) {
          if (name.StartsWith("sails", StringComparison.Ordinal)) Stand(site, ModelLibrary.SailsFor(name, LooksOf(site)), spot + (hub.Origin * size), 45f, size * ModelLibrary.SailSize(hub), material: LoadMaterial(TURNING_MATERIAL));
        }
        break;
      case BuildingType.Mine:
        Put(site, "buildings/mine", spot, site.Occupied ? 30f : 0f, size);
        break;
      case BuildingType.Port:
        Put(site, "buildings/port", yaw: PortYaw(site.State, site.Pos));
        break;
      case BuildingType.WaterTemple when site.Tile.Kind == TileKind.Ocean:
        Stand(site, $"buildings/ocean_temple_{Math.Clamp(LooksOf(site), 1, ModelLibrary.TEMPLE_LEVELS)}", spot, size: size);
        break;
      case BuildingType.Temple or BuildingType.ForestTemple or BuildingType.MountainTemple or BuildingType.WaterTemple or BuildingType.IceTemple:
        Stand(site, $"{ModelLibrary.BuildingFile(type)}_{Math.Clamp(LooksOf(site), 1, ModelLibrary.TEMPLE_LEVELS)}", spot, size: size);
        break;
      case var _ when Portraits.MonumentFile(type) is { } monument:
        Stand(site, monument, spot, size: size);
        break;
      default:
        Stand(site, ModelLibrary.BuildingFile(type, LooksOf(site)), spot, size: size);
        break;
    }
  }

  private void BuildCity(in Site site) {
    if (site.Tile.City == 0 || site.Tile.GetCustomData<CityData>() is not { Level: > 0 } city) {
      Put(site, "buildings/village", site.Occupied ? new Vector3(-0.10f, 0f, -0.10f) : default, size: site.Occupied ? 0.80f : 0.96f);
      return;
    }

    var color = site.State.ColorOf((uint)city.Owner);
    var floor = new Vector3(0f, PLAZA_Y, 0f);
    Put(site, "cities/plaza", tint: color, seed: QuietSeed(site.Hash), shadow: false);
    var hall = Mathf.Min(0.90f + (city.Level * 0.045f), 1.16f);
    var edition = site.State.EditionOf(site.Tile);
    Put(site, $"cities/{edition.File}_hall", floor + new Vector3(-0.17f, 0f, -0.17f), size: hall, tint: color);
    var houses = Math.Min(city.Level, _lots.Length);
    for (var i = 0; i < houses; i++) {
      var (x, size, z) = _lots[i];
      Put(site, $"cities/{edition.File}_house", floor + new Vector3(x, 0f, z), size: size, tint: color, seed: Chance(site.Hash, 40 + i));
    }

    if (city.Wall) Put(site, "cities/wall", tint: color);
    if (city.Capital) RaiseCrest(site, floor + Crests.BESIDE_THE_HALL, site.State.KitOf((uint)city.Owner), color);
    // Rewards take the front corners, next to the piece that guards the city.
    if (city.Forge) Put(site, "cities/workshop", floor + new Vector3(-0.32f, 0f, 0.37f), size: 0.72f, tint: color);
    if (city.Parks > 0) Put(site, "cities/park", floor + new Vector3(0.37f, 0f, -0.32f), size: 0.72f, tint: color);
    if (city.Capital && VisitingEmbassy(site.State, (uint)city.Owner) is { } guest) {
      Put(site, "buildings/embassy", floor + new Vector3(0.36f, 0f, 0.36f), size: 0.72f, tint: guest);
    }
    LaySmoke(site);
  }

  /// <summary>Over every capital there is the coat of arms of whoever rules there.</summary>
  private void RaiseCrest(in Site site, Vector3 spot, Kit kit, Color color) {
    const string pole = "cities/capital_pole";
    Put(site, pole, spot, tint: color);
    var place = new Transform3D(Basis.Identity, site.Top + spot) * Crests.On(_models[pole].Sockets["crest"]);
    var wood = _models.SceneryOf(Crests.StandOf(kit));
    foreach (var (model, paint) in Crests.PartsOf(kit, color)) Lay(_models[model], place, ModelBatcher.Dye(paint, QuietSeed(site.Hash)), material: wood);
  }

  /// <summary>Color of the first player who has an embassy with the owner of a capital.</summary>
  private static Color? VisitingEmbassy(ClientGameState state, uint ownerId) {
    if (state.GetPlayer(ownerId)?.Embassies is { Count: > 0 } own) return state.ColorOf(own[0]);
    foreach (var player in state.Players) {
      if (player.PlayerId != ownerId && player.Embassies != null && player.Embassies.Contains(ownerId)) return state.ColorOf(player.PlayerId);
    }
    return null;
  }

  // Roads ------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Roads run into other roads, cities and piers; the square of a city only opens towards real roads.</summary>
  private static bool RunsInto(Tile from, Tile to) => to.Roads || (from.Kind != TileKind.Village && (TroopMovement.IsRoad(to) || Construction.IsPort(to)));

  private void LayRoad(in Site site) {
    var kind = IsSea(site.Tile.Kind) ? "terrain/way_bridge" : "terrain/way_arm";
    var arms = LayRoadArms(site, kind, TileTopY(site.Tile.Kind), out var isPaved);
    var finish = isPaved ? "_paved" : "";
    var spot = new Vector3(0f, SurfaceRise(site), 0f);
    if (IsSea(site.Tile.Kind)) Put(site, "terrain/way_bridge_hub" + finish, spot, (site.Hash % 6) * 60f, seed: QuietSeed(site.Hash), tint: GroundOf(site));
    else Put(site, "terrain/way_hub" + finish, spot, isPaved ? 0f : (site.Hash % 6) * 60f, seed: QuietSeed(site.Hash), tint: GroundOf(site), shadow: false);
    if (arms > 0) return;
    // One that leads nowhere yet still looks like a road, and a bridge like a bridge.
    if (IsSea(site.Tile.Kind)) {
      var across = site.Tile.GetCustomData<BridgeData>().Direction == BridgeDirection.Horizontal ? 90f : 0f;
      foreach (var yaw in (float[])[across, across + 180f]) Put(site, kind, spot, yaw, seed: QuietSeed(site.Hash));
    }
    else {
      foreach (var yaw in (float[])[45f, 225f]) Put(site, "terrain/way_end", spot, yaw, seed: QuietSeed(site.Hash), tint: GroundOf(site), shadow: false);
    }
  }

  private int LayRoadArms(in Site site, string kind, float level, out bool isPaved) {
    (var arms, isPaved) = (0, false);
    foreach (var dir in _allDirs) {
      var next = site.Pos + dir;
      // Nobody gets on a bridge from the side.
      if (!site.State.IsInside(next) || !IsShown(site.State, next) || !RunsInto(site.Tile, site.State.Grid[next]) || !TroopMovement.FollowsBridges(site.Tile, site.State.Grid[next], dir)) continue;
      var (diagonal, trades) = (dir.X != 0 && dir.Y != 0, site.State.IsHighway(site.Pos, next));
      var model = $"{kind}{(diagonal ? "_diagonal" : "")}{(trades ? "_paved" : "")}";
      Put(site, model, new Vector3(0f, level - site.Top.Y, 0f), Mathf.RadToDeg(YawTowards(dir)), seed: QuietSeed(site.Hash + (uint)arms), tint: GroundOf(site), shadow: kind == "terrain/way_bridge");
      isPaved |= trades;
      arms++;
    }
    return arms;
  }

  /// <summary>The color of the ground: the grass at the side of a road is trodden down, but it's still the same grass.</summary>
  private static Color GroundOf(in Site site) {
    var ground = TechCatalog.BiomeGroundColor(site.Tile.Biome);
    return ((site.Pos.X + site.Pos.Y) & 1) == 0 ? ground.Darkened(0.045f) : ground;
  }

  // Borders ------------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// Whether the land ends on that side, as far as anybody has seen. It ends where the unknown begins, too: a border with a gap in it
  /// says nothing.
  /// </summary>
  private bool IsForeign(in Site site, Vector2I dir) {
    var next = site.Pos + dir;
    return !site.State.IsInside(next) || !IsShown(site.State, next) || site.State.Grid[next].Owner != site.Tile.Owner;
  }

  private void LayBorder(in Site site) {
    // Nobody anchors buoys in the ice: there are rails on it, as on land.
    var (frozen, sea) = (site.Cover == TileOverlay.Ice, IsSea(site.Tile.Kind) || site.IsWet);
    var (rail, post) = sea && !frozen ? ("terrain/border_buoys", "terrain/border_buoy") : ("terrain/border", "terrain/border_post");
    var (rise, seed) = (new Vector3(0f, SurfaceRise(site), 0f), QuietSeed(0));
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (_cardinalDirs[i], _cardinalDirs[(i + 1) % 4]);
      var (edge, next) = (IsForeign(site, dir), IsForeign(site, side));
      if (edge) Put(site, rail, rise, i * 90f, seed: seed, shadow: false);
      // Posts stand on every corner of the territory, outer and inner ones.
      if ((edge && next) || (!edge && !next && IsForeign(site, dir + side)))
        Put(site, post, rise + new Vector3((dir.X + side.X) * RAIL, 0f, (dir.Y + side.Y) * RAIL), seed: seed, shadow: false);
    }
  }
}
