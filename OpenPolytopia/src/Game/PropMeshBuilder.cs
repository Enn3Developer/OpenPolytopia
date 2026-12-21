namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>Catalog of modular sculpted building props baked into single vertex-colored meshes.</summary>
public enum PropBuildingKind : byte {
  Farm,
  Windmill,
  LumberHut,
  Sawmill,
  Mine,
  Forge,
  Port,
  Market,
  Sanctuary,
  FieldTemple,
  ForestTemple,
  MountainTemple,
  WaterTemple,
  OceanTemple,
  Ruin,
  IceBank,
  Outpost,
  Fungi,
  Algae,
}

/// <summary>Catalog of sculpted resource props baked into single vertex-colored meshes.</summary>
public enum PropResourceKind : byte {
  Fruit,
  Crop,
  Ore,
  Fish,
}

/// <summary>Builds and caches sculpted low-poly vertex-colored meshes for cities, buildings, terrain props, trees, animals, and resources.</summary>
public sealed class PropMeshBuilder {
  private readonly record struct CityKey(
    TribeType Biome,
    uint OwnerRgba,
    int Level,
    bool Capital,
    bool Wall,
    bool Forge,
    bool NeutralVillage);

  private readonly record struct MountainKey(TribeType Biome, int Variant, bool Occupied);

  private readonly record struct TreeClusterKey(
    TribeType Biome,
    int Variant,
    bool HasBuilding,
    bool Occupied);

  private const float PLAZA_HEIGHT = 0.022f;
  private const float MOUNTAIN_LEDGE_HEIGHT = 0.34f;
  private const float OCCUPIED_TREE_SCALE = 0.74f;

  // Shared warm diorama material palette.
  private static readonly Color _stuccoCream = new("#EFE4CC");
  private static readonly Color _stuccoVengir = new("#8E8790");
  private static readonly Color _plazaStone = new("#D9C9AA");
  private static readonly Color _plazaTrim = new("#B5A282");
  private static readonly Color _stoneLight = new("#A9A49A");
  private static readonly Color _stoneMid = new("#837E77");
  private static readonly Color _stoneDark = new("#595654");
  private static readonly Color _oakLight = new("#A6754B");
  private static readonly Color _oakMid = new("#7C5232");
  private static readonly Color _oakDark = new("#4C3220");
  private static readonly Color _thatchWarm = new("#C47A40");
  private static readonly Color _thatchDark = new("#9E5E2E");
  private static readonly Color _barnRed = new("#B9443A");
  private static readonly Color _terracotta = new("#C7613F");
  private static readonly Color _soilDark = new("#5C4028");
  private static readonly Color _soilMid = new("#755233");
  private static readonly Color _wheatGold = new("#E8BA3C");
  private static readonly Color _wheatLight = new("#F5D66B");
  private static readonly Color _gold = new("#F4C442");
  private static readonly Color _goldDark = new("#C49022");
  private static readonly Color _steel = new("#C8D0D8");
  private static readonly Color _ironDark = new("#4A5059");
  private static readonly Color _silver = new("#DFE6EE");
  private static readonly Color _windowGlow = new("#FFCA66");
  private static readonly Color _emberOrange = new("#FF8C2A");
  private static readonly Color _emberCore = new("#FFE07A");
  private static readonly Color _snowWhite = new("#F2F6FA");
  private static readonly Color _mossGreen = new("#5E8043");
  private static readonly Color _canvasCream = new("#F4EAD2");
  private static readonly Color _crimson = new("#C93838");
  private static readonly Color _emeraldGlow = new("#2CE59B");
  private static readonly Color _magentaGlow = new("#E454D8");
  private static readonly Color _waterFoam = new("#E8F7FC");
  private static readonly Color _fishSilver = new("#86BED6");
  private static readonly Color _fishFin = new("#4D88A8");

  // Polaris, Aquarion, and Cymanti biome & overlay palette.
  private static readonly Color _iceCrystalLight = new("#DDF6FF");
  private static readonly Color _iceCrystalMid = new("#92D8F2");
  private static readonly Color _iceCrystalDeep = new("#4DA8D2");
  private static readonly Color _iceGlowCyan = new("#74F2FF");
  private static readonly Color _frostStoneLight = new("#C4DEEA");
  private static readonly Color _frostStoneDark = new("#6890AA");
  private static readonly Color _iceSheetBase = new("#C8EEFF");
  private static readonly Color _iceSheetFacet = new("#ECF9FF");
  private static readonly Color _algaeDeep = new("#1E6B42");
  private static readonly Color _algaeBright = new("#5CD442");
  private static readonly Color _sporeLimeGlow = new("#98FF3C");
  private static readonly Color _sporePurpleDark = new("#5E2A8A");
  private static readonly Color _sporePurpleMid = new("#8644BA");
  private static readonly Color _sporeMagentaGlow = new("#D868FF");
  private static readonly Color _floodTeal = new("#3AD4E8");
  private static readonly Color _floodShimmer = new("#B8F6FF");
  private static readonly Color _coralPink = new("#F07884");
  private static readonly Color _coralOrange = new("#F2925A");
  private static readonly Color _pearlCream = new("#ECF2F2");
  private static readonly Color _aquarionTeal = new("#2CA8B8");
  private static readonly Color _chitinDark = new("#323B2F");

  private static readonly Vector3[] _forestSlotsWithBuilding = [
    new(0.32f, 0f, -0.32f),
    new(-0.34f, 0f, 0.26f),
  ];

  private static readonly Vector3[] _forestSlotsOpen = [
    new(-0.32f, 0f, -0.30f),
    new(0.30f, 0f, -0.28f),
    new(-0.32f, 0f, 0.28f),
  ];

  private static readonly Vector3 _forestSaplingSlot = new(0.34f, 0f, 0.28f);

  private readonly Dictionary<CityKey, ArrayMesh> _cityCache = [];
  private readonly Dictionary<PropBuildingKind, ArrayMesh> _buildingCache = [];
  private readonly Dictionary<MountainKey, ArrayMesh> _mountainCache = [];
  private readonly Dictionary<TreeClusterKey, ArrayMesh> _treeCache = [];
  private readonly Dictionary<TribeType, ArrayMesh> _animalCache = [];
  private readonly Dictionary<PropResourceKind, ArrayMesh> _resourceCache = [];
  private readonly Dictionary<TileOverlay, ArrayMesh> _overlayCache = [];
  private readonly Dictionary<uint, ArrayMesh> _embassyCache = [];

  /// <summary>Clears all cached procedural meshes.</summary>
  public void ClearCache() {
    _cityCache.Clear();
    _buildingCache.Clear();
    _mountainCache.Clear();
    _treeCache.Clear();
    _animalCache.Clear();
    _resourceCache.Clear();
    _overlayCache.Clear();
    _embassyCache.Clear();
  }

  /// <summary>Returns a cached city or neutral village mesh grounded at Y = 0 with its front courtyard kept clear for units.</summary>
  public ArrayMesh GetCityMesh(
    TribeType biome,
    Color ownerColor,
    int level,
    bool capital,
    bool wall,
    bool forge,
    bool neutralVillage) {
    var clampedLevel = neutralVillage ? 0 : Math.Clamp(level, 1, 8);
    var key = new CityKey(biome, ownerColor.ToRgba32(), clampedLevel, capital, wall, forge, neutralVillage);
    if (_cityCache.TryGetValue(key, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    BuildCity(st, biome, ownerColor, clampedLevel, capital, wall, forge, neutralVillage);
    var mesh = FinishMesh(st);
    _cityCache[key] = mesh;
    return mesh;
  }

  /// <summary>Returns a cached compact miniature Embassy pavilion mesh grounded at Y = 0 and bounded within ±0.06 on X/Z.</summary>
  public ArrayMesh GetEmbassyMesh(Color accentColor) {
    var key = accentColor.ToRgba32();
    if (_embassyCache.TryGetValue(key, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    BuildEmbassy(st, accentColor);
    var mesh = FinishMesh(st);
    _embassyCache[key] = mesh;
    return mesh;
  }

  /// <summary>Returns a cached sculpted building mesh grounded at Y = 0.</summary>
  public ArrayMesh GetBuildingMesh(PropBuildingKind kind) {
    if (_buildingCache.TryGetValue(kind, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    switch (kind) {
      case PropBuildingKind.Farm:
        BuildFarm(st);
        break;
      case PropBuildingKind.Windmill:
        BuildWindmill(st);
        break;
      case PropBuildingKind.LumberHut:
        BuildLumberHut(st);
        break;
      case PropBuildingKind.Sawmill:
        BuildSawmill(st);
        break;
      case PropBuildingKind.Mine:
        BuildMine(st);
        break;
      case PropBuildingKind.Forge:
        BuildForge(st);
        break;
      case PropBuildingKind.Port:
        BuildPort(st);
        break;
      case PropBuildingKind.Market:
        BuildMarket(st);
        break;
      case PropBuildingKind.Sanctuary:
        BuildSanctuary(st);
        break;
      case PropBuildingKind.FieldTemple:
        BuildTemple(st, new Color("#F2EAD8"), new Color("#D4C29A"));
        break;
      case PropBuildingKind.ForestTemple:
        BuildTemple(st, new Color("#DCECD7"), new Color("#88AE80"));
        break;
      case PropBuildingKind.MountainTemple:
        BuildTemple(st, new Color("#EEF2F7"), new Color("#B4C0CE"));
        break;
      case PropBuildingKind.WaterTemple:
        BuildTemple(st, new Color("#D4EEF6"), new Color("#6CB0C6"));
        break;
      case PropBuildingKind.OceanTemple:
        BuildTemple(st, new Color("#C6E4F2"), new Color("#4D96B8"));
        break;
      case PropBuildingKind.Ruin:
        BuildRuin(st);
        break;
      case PropBuildingKind.IceBank:
        BuildIceBank(st);
        break;
      case PropBuildingKind.Outpost:
        BuildOutpost(st);
        break;
      case PropBuildingKind.Fungi:
        BuildFungi(st);
        break;
      case PropBuildingKind.Algae:
        BuildAlgae(st);
        break;
    }

    var mesh = FinishMesh(st);
    _buildingCache[kind] = mesh;
    return mesh;
  }

  /// <summary>Returns a cached asymmetric craggy mountain mesh grounded at Y = 0.</summary>
  public ArrayMesh GetMountainMesh(TribeType biome, int variant, bool occupied) {
    var normVariant = PositiveMod(variant, 3);
    var key = new MountainKey(biome, normVariant, occupied);
    if (_mountainCache.TryGetValue(key, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    BuildMountain(st, biome, normVariant, occupied);
    var mesh = FinishMesh(st);
    _mountainCache[key] = mesh;
    return mesh;
  }

  /// <summary>Returns a cached cluster of perimeter-ring biome trees grounded at Y = 0.</summary>
  public ArrayMesh GetBiomeTreeClusterMesh(TribeType biome, int variant, bool hasBuilding, bool occupied) {
    var normVariant = PositiveMod(variant, 3);
    var key = new TreeClusterKey(biome, normVariant, hasBuilding, occupied);
    if (_treeCache.TryGetValue(key, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    BuildTreeCluster(st, biome, normVariant, hasBuilding, occupied);
    var mesh = FinishMesh(st);
    _treeCache[key] = mesh;
    return mesh;
  }

  /// <summary>Returns a cached sculpted low-poly biome animal mesh grounded at Y = 0.</summary>
  public ArrayMesh GetAnimalMesh(TribeType biome) {
    if (_animalCache.TryGetValue(biome, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    switch (biome) {
      case TribeType.Bardur:
        BuildBear(st);
        break;
      case TribeType.Elyrion:
        BuildUnicorn(st);
        break;
      case TribeType.Vengir:
        BuildBoar(st);
        break;
      case TribeType.Polaris:
        BuildPolarBear(st);
        break;
      case TribeType.Aquarion:
        BuildSeaTurtle(st);
        break;
      case TribeType.Cymanti:
        BuildForestBeetle(st);
        break;
      default:
        BuildStag(st);
        break;
    }

    var mesh = FinishMesh(st);
    _animalCache[biome] = mesh;
    return mesh;
  }

  /// <summary>Returns a cached sculpted resource mesh grounded at Y = 0.</summary>
  public ArrayMesh GetResourceMesh(PropResourceKind kind) {
    if (_resourceCache.TryGetValue(kind, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    switch (kind) {
      case PropResourceKind.Fruit:
        BuildFruitBush(st);
        break;
      case PropResourceKind.Crop:
        BuildCropPatch(st);
        break;
      case PropResourceKind.Ore:
        BuildOreCluster(st);
        break;
      case PropResourceKind.Fish:
        BuildFishProp(st);
        break;
    }

    var mesh = FinishMesh(st);
    _resourceCache[kind] = mesh;
    return mesh;
  }

  /// <summary>Returns a cached sculpted tile overlay surface mesh grounded at Y = 0.</summary>
  public ArrayMesh GetOverlayMesh(TileOverlay overlay) {
    if (_overlayCache.TryGetValue(overlay, out var cached)) {
      return cached;
    }

    var st = BeginMesh();
    switch (overlay) {
      case TileOverlay.Ice:
        BuildIceOverlay(st);
        break;
      case TileOverlay.Algae:
        BuildAlgaeOverlay(st);
        break;
      case TileOverlay.Flooded:
        BuildFloodedOverlay(st);
        break;
      case TileOverlay.Spores:
        BuildSporesOverlay(st);
        break;
      case TileOverlay.None:
        break;
    }

    var mesh = FinishMesh(st);
    _overlayCache[overlay] = mesh;
    return mesh;
  }

  private static SurfaceTool BeginMesh() {
    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);
    return st;
  }

  private static ArrayMesh FinishMesh(SurfaceTool st) {
    return st.Commit();
  }

  private static int PositiveMod(int value, int modulus) {
    var rem = value % modulus;
    return rem < 0 ? rem + modulus : rem;
  }

  private static float HashFloat(int seed, int salt) {
    unchecked {
      uint h = (uint)(seed * 374761393 + salt * 668265263);
      h = (h ^ (h >> 13)) * 1274126177u;
      h ^= h >> 16;
      return (h & 0x00FFFFFFu) / (float)0x01000000u;
    }
  }

  private static float HashRange(int seed, int salt, float min, float max) {
    return min + ((max - min) * HashFloat(seed, salt));
  }

  private static Vector3 RotateY(Vector3 v, float deg) {
    if (Mathf.IsZeroApprox(deg)) {
      return v;
    }
    var rad = Mathf.DegToRad(deg);
    var c = Mathf.Cos(rad);
    var s = Mathf.Sin(rad);
    return new Vector3((v.X * c) + (v.Z * s), v.Y, (-v.X * s) + (v.Z * c));
  }

  private static void AddThinBorderFrame(
    SurfaceTool st,
    float yCenter,
    float offset,
    float thickness,
    float height,
    Color color) {
    var span = (offset * 2f) + thickness;
    MeshSculptor.AddBox(st, new Vector3(0f, yCenter, -offset), new Vector3(span, height, thickness), color, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, yCenter, offset), new Vector3(span, height, thickness), color, Vector3.Zero, 0.70f, true);
    var sideSpan = Math.Max(0.01f, (offset * 2f) - thickness);
    MeshSculptor.AddBox(st, new Vector3(-offset, yCenter, 0f), new Vector3(thickness, height, sideSpan), color, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(offset, yCenter, 0f), new Vector3(thickness, height, sideSpan), color, Vector3.Zero, 0.70f, true);
  }

  private static void AddRingAnnulus(
    SurfaceTool st,
    Vector3 center,
    float innerRadius,
    float outerRadius,
    float height,
    int segments,
    Color color,
    bool applyAo = false) {
    var yTop = center.Y + (height * 0.5f);
    for (var i = 0; i < segments; i++) {
      var a0 = (i / (float)segments) * Mathf.Tau;
      var a1 = ((i + 1) / (float)segments) * Mathf.Tau;
      var p0i = new Vector3(center.X + (Mathf.Cos(a0) * innerRadius), yTop, center.Z + (Mathf.Sin(a0) * innerRadius));
      var p0o = new Vector3(center.X + (Mathf.Cos(a0) * outerRadius), yTop, center.Z + (Mathf.Sin(a0) * outerRadius));
      var p1o = new Vector3(center.X + (Mathf.Cos(a1) * outerRadius), yTop, center.Z + (Mathf.Sin(a1) * outerRadius));
      var p1i = new Vector3(center.X + (Mathf.Cos(a1) * innerRadius), yTop, center.Z + (Mathf.Sin(a1) * innerRadius));
      MeshSculptor.AddFlatQuad(st, p0i, p0o, p1o, p1i, Vector3.Up, color, 0.70f, applyAo);
    }
  }

  // -------------------------------------------------------------------------
  // Cities and Neutral Villages
  // -------------------------------------------------------------------------

  private static void BuildCity(
    SurfaceTool st,
    TribeType biome,
    Color ownerColor,
    int level,
    bool capital,
    bool wall,
    bool forge,
    bool neutralVillage) {
    // Beveled warm stone plaza plinth (top at Y = 0.022f).
    MeshSculptor.AddBeveledBox(
      st,
      new Vector3(0f, PLAZA_HEIGHT * 0.5f, 0f),
      new Vector3(0.88f, PLAZA_HEIGHT, 0.88f),
      0.010f,
      _plazaStone,
      Vector3.Zero,
      0.65f,
      true);
    // Subtle carved outer rim skirt.
    AddThinBorderFrame(st, 0.008f, 0.44f, 0.024f, 0.016f, _plazaTrim);

    if (neutralVillage) {
      // Cozy thatched cottages strictly at Z <= -0.04f leaving front courtyard wide open.
      BuildCityHouse(st, TribeType.Imperius, new Vector3(-0.22f, PLAZA_HEIGHT, -0.22f), 0.175f, 0.135f, 0.118f, 14f, _stuccoCream, _thatchWarm, true, true, false);
      BuildCityHouse(st, TribeType.Imperius, new Vector3(0.20f, PLAZA_HEIGHT, -0.22f), 0.165f, 0.125f, 0.108f, -12f, _stuccoCream, _thatchDark, true, false, false);
      BuildCityHouse(st, TribeType.Imperius, new Vector3(0.28f, PLAZA_HEIGHT, -0.055f), 0.125f, 0.105f, 0.095f, 0f, _stuccoCream, _thatchWarm, false, false, false);
      BuildCampfire(st, new Vector3(-0.23f, PLAZA_HEIGHT, -0.06f));
      return;
    }

    // Subtle team border strip around the plaza inner perimeter.
    AddThinBorderFrame(st, PLAZA_HEIGHT + 0.003f, 0.405f, 0.024f, 0.007f, ownerColor);
    // Tiny stone stepping path leading toward the keep door (flush to avoid clipping).
    MeshSculptor.AddBox(st, new Vector3(-0.04f, PLAZA_HEIGHT + 0.001f, -0.04f), new Vector3(0.085f, 0.003f, 0.14f), _plazaTrim, Vector3.Zero, 0.70f, true);

    var wallColor = biome switch {
      TribeType.Vengir => _stuccoVengir,
      TribeType.Elyrion => new Color("#F5EFF7"),
      TribeType.Quetzali => new Color("#E5D8BD"),
      TribeType.Polaris => new Color("#E4F1F8"),
      TribeType.Aquarion => new Color("#DFEFEF"),
      TribeType.Cymanti => new Color("#D7DCC8"),
      _ => _stuccoCream,
    };

    var levelClamped = Math.Min(level, 6);
    var keepWidth = 0.21f + (Math.Min(level, 4) * 0.008f);
    var keepDepth = keepWidth * 0.84f;
    var keepHeight = 0.21f + (levelClamped * 0.044f);
    var keepPos = new Vector3(-0.04f, PLAZA_HEIGHT, -0.22f);

    var keepApexY = BuildCityHouse(
      st,
      biome,
      keepPos,
      keepWidth,
      keepDepth,
      keepHeight,
      0f,
      wallColor,
      ownerColor,
      hasDoor: true,
      hasChimney: true,
      isKeep: true);

    // Waving team banner on keep corner.
    BuildFlagPole(
      st,
      new Vector3(keepPos.X + (keepWidth * 0.36f), PLAZA_HEIGHT + keepHeight + 0.015f, keepPos.Z + 0.01f),
      ownerColor,
      0.16f);

    // Up to 4 side townhouses strictly at Z <= +0.02f.
    var sideSpecs = new[] {
      (Pos: new Vector3(-0.30f, PLAZA_HEIGHT, -0.24f), W: 0.135f, D: 0.120f, H: 0.145f, Rot: -6f, Door: false, Chimney: false),
      (Pos: new Vector3(0.28f, PLAZA_HEIGHT, -0.24f), W: 0.135f, D: 0.120f, H: 0.155f, Rot: 7f, Door: false, Chimney: true),
      (Pos: new Vector3(-0.33f, PLAZA_HEIGHT, -0.05f), W: 0.122f, D: 0.105f, H: 0.125f, Rot: 0f, Door: true, Chimney: false),
      (Pos: new Vector3(0.32f, PLAZA_HEIGHT, -0.05f), W: 0.122f, D: 0.105f, H: 0.132f, Rot: 0f, Door: true, Chimney: false),
    };
    var extraHouses = Math.Clamp(level, 1, 4);
    for (var i = 0; i < extraHouses; i++) {
      var s = sideSpecs[i];
      BuildCityHouse(st, biome, s.Pos, s.W, s.D, s.H, s.Rot, wallColor, ownerColor, s.Door, s.Chimney, isKeep: false);
    }

    // Capital golden crown & spire.
    if (capital) {
      var crownBase = new Vector3(keepPos.X, keepApexY + 0.004f, keepPos.Z);
      MeshSculptor.AddFrustum(st, crownBase + new Vector3(0f, 0.018f, 0f), 8, 0.056f, 0.044f, 0.036f, _gold, Vector3.Zero, 0.70f, true);
      for (var i = 0; i < 4; i++) {
        var ang = i * (Mathf.Tau / 4f) + (Mathf.Pi * 0.25f);
        var tipPos = crownBase + new Vector3(Mathf.Cos(ang) * 0.048f, 0.048f, Mathf.Sin(ang) * 0.048f);
        MeshSculptor.AddPyramid(st, tipPos, 4, 0.014f, 0.028f, _gold, Vector3.Zero, 0.70f, true);
      }
      MeshSculptor.AddPyramid(st, crownBase + new Vector3(0f, 0.095f, 0f), 6, 0.034f, 0.145f, _gold, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddFacetedEllipsoid(st, crownBase + new Vector3(0f, 0.172f, 0f), new Vector3(0.014f, 0.014f, 0.014f), 6, 4, _emberCore, Vector3.Zero, 0.70f, false);
    }

    // City forge hearth & glowing ember chimney.
    if (forge) {
      var forgePos = new Vector3(0.14f, PLAZA_HEIGHT, -0.32f);
      MeshSculptor.AddBeveledBox(st, forgePos + new Vector3(0f, 0.045f, 0f), new Vector3(0.095f, 0.090f, 0.088f), 0.008f, _stoneDark, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddFrustum(st, forgePos + new Vector3(0f, 0.155f, 0f), 4, 0.032f, 0.044f, 0.140f, _stoneMid, new Vector3(0f, 45f, 0f), 0.70f, true);
      MeshSculptor.AddBox(st, forgePos + new Vector3(0f, 0.228f, 0f), new Vector3(0.056f, 0.016f, 0.056f), _stoneDark, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddBox(st, forgePos + new Vector3(0f, 0.032f, 0.045f), new Vector3(0.044f, 0.036f, 0.010f), _emberOrange, Vector3.Zero, 0.70f, false);
      MeshSculptor.AddFacetedEllipsoid(st, forgePos + new Vector3(0f, 0.244f, 0f), new Vector3(0.022f, 0.018f, 0.022f), 6, 3, _emberOrange, Vector3.Zero, 0.70f, false);
      MeshSculptor.AddFacetedEllipsoid(st, forgePos + new Vector3(0f, 0.252f, 0f), new Vector3(0.011f, 0.012f, 0.011f), 5, 3, _emberCore, Vector3.Zero, 0.70f, false);
    }

    if (wall) {
      BuildCityWalls(st, ownerColor);
    }
  }

  /// <summary>Builds a biome-styled house/keep and returns the world Y of its roof apex.</summary>
  private static float BuildCityHouse(
    SurfaceTool st,
    TribeType biome,
    Vector3 baseCenter,
    float width,
    float depth,
    float wallHeight,
    float rotYDeg,
    Color wallColor,
    Color roofColor,
    bool hasDoor,
    bool hasChimney,
    bool isKeep) {
    var rot = new Vector3(0f, rotYDeg, 0f);
    var wallCenter = baseCenter + new Vector3(0f, wallHeight * 0.5f, 0f);

    // Subtle stone foundation plinth.
    MeshSculptor.AddBeveledBox(
      st,
      baseCenter + new Vector3(0f, 0.012f, 0f),
      new Vector3(width + 0.012f, 0.024f, depth + 0.012f),
      0.004f,
      _stoneLight,
      rot,
      0.70f,
      true);

    // Warm beveled stucco wall block.
    MeshSculptor.AddBeveledBox(
      st,
      wallCenter,
      new Vector3(width, wallHeight, depth),
      0.008f,
      wallColor,
      rot,
      0.70f,
      true);

    // Arched/framed dark oak front door.
    if (hasDoor) {
      var doorW = Math.Min(width * 0.28f, 0.056f);
      var doorH = Math.Min(wallHeight * 0.44f, 0.072f);
      var doorLocal = new Vector3(0f, doorH * 0.5f, (depth * 0.5f) + 0.003f);
      MeshSculptor.AddBox(st, baseCenter + RotateY(doorLocal, rotYDeg), new Vector3(doorW + 0.010f, doorH + 0.010f, 0.010f), _stoneDark, rot, 0.70f, true);
      MeshSculptor.AddBox(st, baseCenter + RotateY(doorLocal + new Vector3(0f, 0f, 0.002f), rotYDeg), new Vector3(doorW, doorH, 0.010f), _oakDark, rot, 0.70f, true);
      // Small arched timber top cap on door.
      var archColor = biome == TribeType.Elyrion ? _silver : _oakMid;
      MeshSculptor.AddFacetedEllipsoid(st, baseCenter + RotateY(new Vector3(0f, doorH, (depth * 0.5f) + 0.004f), rotYDeg), new Vector3(doorW * 0.58f, doorW * 0.34f, 0.008f), 6, 3, archColor, rot, 0.70f, true);
    }

    // Warm glowing amber windows (unshaded / no AO for cozy lantern warmth).
    var winW = Math.Clamp(width * 0.16f, 0.020f, 0.032f);
    var winH = Math.Clamp(wallHeight * 0.18f, 0.022f, 0.034f);
    var winY = wallHeight * (hasDoor ? 0.70f : 0.56f);
    if (isKeep) {
      // Twin front upper windows + side windows.
      var wx = width * 0.25f;
      foreach (var side in new[] { -1f, 1f }) {
        var frontWin = baseCenter + RotateY(new Vector3(side * wx, winY, (depth * 0.5f) + 0.003f), rotYDeg);
        MeshSculptor.AddBox(st, frontWin, new Vector3(winW + 0.008f, winH + 0.008f, 0.006f), _oakDark, rot, 0.70f, true);
        MeshSculptor.AddBox(st, baseCenter + RotateY(new Vector3(side * wx, winY, (depth * 0.5f) + 0.005f), rotYDeg), new Vector3(winW, winH, 0.006f), _windowGlow, rot, 0.70f, false);

        if (wallHeight > 0.24f) {
          var lowerWin = baseCenter + RotateY(new Vector3(side * wx, wallHeight * 0.34f, (depth * 0.5f) + 0.005f), rotYDeg);
          MeshSculptor.AddBox(st, lowerWin, new Vector3(winW * 0.9f, winH * 0.9f, 0.006f), _windowGlow, rot, 0.70f, false);
        }
      }
      // Side windows.
      foreach (var side in new[] { -1f, 1f }) {
        var sideWin = baseCenter + RotateY(new Vector3(side * ((width * 0.5f) + 0.004f), winY, 0f), rotYDeg);
        MeshSculptor.AddBox(st, sideWin, new Vector3(0.006f, winH, winW), _windowGlow, rot, 0.70f, false);
      }
    } else {
      var frontWin = baseCenter + RotateY(new Vector3(0f, winY, (depth * 0.5f) + 0.004f), rotYDeg);
      MeshSculptor.AddBox(st, frontWin, new Vector3(winW, winH, 0.006f), _windowGlow, rot, 0.70f, false);
    }

    var eaveY = baseCenter.Y + wallHeight;
    var apexY = eaveY;

    switch (biome) {
      case TribeType.Oumaji:
      case TribeType.Zebasi: {
        // Sculpted desert parapet & faceted dome + finial spire.
        MeshSculptor.AddBeveledBox(st, new Vector3(baseCenter.X, eaveY + 0.010f, baseCenter.Z), new Vector3(width + 0.016f, 0.022f, depth + 0.016f), 0.004f, wallColor.Lightened(0.06f), rot, 0.70f, true);
        var domeR = Math.Min(width, depth) * 0.48f;
        var domeH = domeR * 1.15f;
        MeshSculptor.AddFacetedEllipsoid(st, new Vector3(baseCenter.X, eaveY + 0.020f + (domeH * 0.25f), baseCenter.Z), new Vector3(domeR, domeH * 0.72f, domeR), 8, 5, roofColor, rot, 0.70f, true);
        var spireBaseY = eaveY + 0.020f + (domeH * 0.92f);
        MeshSculptor.AddPyramid(st, new Vector3(baseCenter.X, spireBaseY + 0.022f, baseCenter.Z), 4, 0.010f, 0.044f, _gold, rot, 0.70f, true);
        apexY = spireBaseY + 0.042f;
        break;
      }

      case TribeType.XinXi:
      case TribeType.AiMo: {
        // Flared curved upturned pagoda eaves.
        var darkTrim = roofColor.Darkened(0.22f);
        var wHalf = (width * 0.5f) + 0.032f;
        var dHalf = (depth * 0.5f) + 0.028f;
        var tierH = Math.Min(width, depth) * 0.48f;
        var pagodaRings = new[] {
          new ProfileRing(new Vector3(0f, 0f, 0f), wHalf * 1.44f, dHalf * 1.44f, 4, Mathf.Pi * 0.25f, 0f),
          new ProfileRing(new Vector3(0f, tierH * 0.26f, 0f), wHalf * 1.02f, dHalf * 1.02f, 4, Mathf.Pi * 0.25f, 0f),
          new ProfileRing(new Vector3(0f, tierH * 0.72f, 0f), wHalf * 0.58f, dHalf * 0.58f, 4, Mathf.Pi * 0.25f, 0f),
          new ProfileRing(new Vector3(0f, tierH * 1.05f, 0f), wHalf * 0.26f, dHalf * 0.26f, 4, Mathf.Pi * 0.25f, 0f),
        };
        var pagodaColors = new[] { darkTrim, roofColor, roofColor.Lightened(0.06f), darkTrim };
        MeshSculptor.AddLoftedProfileColored(st, pagodaRings, pagodaColors, 4, true, new Vector3(baseCenter.X, eaveY - 0.004f, baseCenter.Z), rot, 0.70f, true);
        // Decorative ridge bar on top.
        MeshSculptor.AddBox(st, new Vector3(baseCenter.X, eaveY + tierH + 0.006f, baseCenter.Z), new Vector3(width * 0.42f, 0.016f, 0.018f), _goldDark, rot, 0.70f, true);
        apexY = eaveY + tierH + 0.014f;
        if (isKeep) {
          // Second miniature upper pagoda crown tier.
          var upperY = eaveY + tierH;
          var upperH = tierH * 0.70f;
          var upperRings = new[] {
            new ProfileRing(new Vector3(0f, 0f, 0f), wHalf * 0.90f, dHalf * 0.90f, 4, Mathf.Pi * 0.25f, 0f),
            new ProfileRing(new Vector3(0f, upperH * 0.35f, 0f), wHalf * 0.52f, dHalf * 0.52f, 4, Mathf.Pi * 0.25f, 0f),
            new ProfileRing(new Vector3(0f, upperH, 0f), wHalf * 0.08f, dHalf * 0.08f, 4, Mathf.Pi * 0.25f, 0f),
          };
          var upperColors = new[] { darkTrim, roofColor, roofColor.Lightened(0.10f) };
          MeshSculptor.AddLoftedProfileColored(st, upperRings, upperColors, 4, true, new Vector3(baseCenter.X, upperY - 0.006f, baseCenter.Z), rot, 0.70f, true);
          apexY = upperY + upperH;
        }
        break;
      }

      case TribeType.Elyrion: {
        // Steep silver-trimmed gable roof + crystal spire.
        var roofH = Math.Min(width, depth) * 0.78f;
        var poly = new[] {
          new Vector2(-((width * 0.5f) + 0.022f), -0.006f),
          new Vector2((width * 0.5f) + 0.022f, -0.006f),
          new Vector2(0f, roofH),
        };
        MeshSculptor.AddExtrudedPolygon(st, poly, depth + 0.026f, new Vector3(baseCenter.X, eaveY, baseCenter.Z), rot, roofColor.Lightened(0.08f), 0.70f, true);
        // Silver ridge trim.
        MeshSculptor.AddBox(st, new Vector3(baseCenter.X, eaveY + roofH, baseCenter.Z), new Vector3(0.016f, 0.018f, depth + 0.032f), _silver, rot, 0.70f, true);
        if (isKeep) {
          var spireOffset = RotateY(new Vector3(-width * 0.22f, 0f, -depth * 0.14f), rotYDeg);
          MeshSculptor.AddPyramid(st, new Vector3(baseCenter.X, eaveY + roofH * 0.92f, baseCenter.Z) + spireOffset, 5, 0.024f, 0.115f, _magentaGlow, rot, 0.70f, false);
        }
        apexY = eaveY + roofH + 0.009f;
        break;
      }

      case TribeType.Quetzali: {
        // Stepped Mayan terraced roof with team trim and top comb.
        var step1H = 0.032f;
        var step2H = 0.030f;
        var step3H = 0.026f;
        MeshSculptor.AddBeveledBox(st, new Vector3(baseCenter.X, eaveY + (step1H * 0.5f), baseCenter.Z), new Vector3(width + 0.024f, step1H, depth + 0.022f), 0.004f, roofColor, rot, 0.70f, true);
        MeshSculptor.AddBeveledBox(st, new Vector3(baseCenter.X, eaveY + step1H + (step2H * 0.5f), baseCenter.Z), new Vector3(width * 0.80f, step2H, depth * 0.78f), 0.004f, wallColor.Darkened(0.06f), rot, 0.70f, true);
        MeshSculptor.AddBeveledBox(st, new Vector3(baseCenter.X, eaveY + step1H + step2H + (step3H * 0.5f), baseCenter.Z), new Vector3(width * 0.58f, step3H, depth * 0.56f), 0.004f, roofColor.Lightened(0.08f), rot, 0.70f, true);
        var combY = eaveY + step1H + step2H + step3H;
        MeshSculptor.AddBox(st, new Vector3(baseCenter.X, combY + 0.018f, baseCenter.Z), new Vector3(width * 0.44f, 0.036f, 0.022f), _goldDark, rot, 0.70f, true);
        apexY = combY + 0.036f;
        break;
      }

      case TribeType.Polaris: {
        // Layered frost-blue & snow-trimmed Nordic steeply pitched gable roof with crystalline ice ridge finial.
        var overhangX = Math.Min(width * 0.16f, 0.028f);
        var overhangZ = Math.Min(depth * 0.14f, 0.022f);
        var roofH = Math.Min(width, depth) * 0.80f;
        var frostBlue = roofColor.Lerp(_iceCrystalMid, 0.42f);
        ReadOnlySpan<Vector2> lowerPoly = [
          new(-((width * 0.5f) + overhangX), -0.008f),
          new((width * 0.5f) + overhangX, -0.008f),
          new(0f, roofH),
        ];
        MeshSculptor.AddExtrudedPolygon(st, lowerPoly, depth + (overhangZ * 2f), new Vector3(baseCenter.X, eaveY, baseCenter.Z), rot, frostBlue, 0.70f, true);
        // Layered snow-white upper gable cap.
        ReadOnlySpan<Vector2> snowPoly = [
          new(-((width * 0.42f) + (overhangX * 0.4f)), roofH * 0.42f),
          new((width * 0.42f) + (overhangX * 0.4f), roofH * 0.42f),
          new(0f, roofH + 0.014f),
        ];
        MeshSculptor.AddExtrudedPolygon(st, snowPoly, depth + (overhangZ * 2.15f), new Vector3(baseCenter.X, eaveY, baseCenter.Z), rot, _snowWhite, 0.70f, true);
        // Frost-blue eave trim bars.
        MeshSculptor.AddBox(st, new Vector3(baseCenter.X, eaveY + roofH + 0.014f, baseCenter.Z), new Vector3(0.020f, 0.016f, depth + (overhangZ * 2.3f)), _iceCrystalLight, rot, 0.70f, true);
        // Crystalline ice ridge finials at front and back gable tips.
        var frontTip = baseCenter + RotateY(new Vector3(0f, wallHeight + roofH + 0.042f, (depth * 0.5f) + overhangZ), rotYDeg);
        var backTip = baseCenter + RotateY(new Vector3(0f, wallHeight + roofH + 0.042f, -((depth * 0.5f) + overhangZ)), rotYDeg);
        MeshSculptor.AddPyramid(st, frontTip, 4, 0.016f, 0.056f, _iceCrystalLight, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, backTip, 4, 0.016f, 0.056f, _iceCrystalLight, rot, 0.70f, true);
        if (isKeep) {
          var crestPos = new Vector3(baseCenter.X, eaveY + roofH + 0.058f, baseCenter.Z);
          MeshSculptor.AddPyramid(st, crestPos, 5, 0.020f, 0.088f, _iceGlowCyan, rot, 0.70f, false);
        }
        apexY = eaveY + roofH + 0.024f;
        break;
      }

      case TribeType.Aquarion: {
        // Sea-shell scalloped teal/pearl dome roof with golden trident finial.
        var domeBaseY = eaveY + 0.012f;
        var domeR = Math.Min(width, depth) * 0.50f;
        var domeH = domeR * 0.96f;
        var tealRoof = roofColor.Lerp(_aquarionTeal, 0.45f);
        MeshSculptor.AddBeveledBox(st, new Vector3(baseCenter.X, eaveY + 0.008f, baseCenter.Z), new Vector3(width + 0.018f, 0.018f, depth + 0.018f), 0.004f, _pearlCream, rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, new Vector3(baseCenter.X, domeBaseY + (domeH * 0.24f), baseCenter.Z), new Vector3(domeR, domeH * 0.76f, domeR), 10, 5, tealRoof, rot, 0.70f, true);
        // Radiating scalloped shell ribs in pearl & seafoam teal.
        for (var i = 0; i < 6; i++) {
          var ang = (i / 6f) * Mathf.Tau;
          var ribDeg = rotYDeg - Mathf.RadToDeg(ang);
          var ribLocal = new Vector3(Mathf.Cos(ang) * domeR * 0.52f, wallHeight + 0.012f + (domeH * 0.48f), Mathf.Sin(ang) * domeR * 0.52f);
          var ribColor = (i & 1) == 0 ? _pearlCream : tealRoof.Lightened(0.14f);
          MeshSculptor.AddBox(st, baseCenter + RotateY(ribLocal, rotYDeg), new Vector3(domeR * 0.88f, 0.012f, 0.018f), ribColor, new Vector3(0f, ribDeg, -36f), 0.70f, true);
        }
        // Golden trident finial perched on dome crown.
        var crownY = domeBaseY + domeH;
        var crownRelY = crownY - baseCenter.Y;
        MeshSculptor.AddFrustum(st, new Vector3(baseCenter.X, crownY + 0.018f, baseCenter.Z), 6, 0.006f, 0.009f, 0.040f, _gold, rot, 0.70f, true);
        MeshSculptor.AddBox(st, new Vector3(baseCenter.X, crownY + 0.036f, baseCenter.Z), new Vector3(0.042f, 0.008f, 0.009f), _gold, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, new Vector3(baseCenter.X, crownY + 0.058f, baseCenter.Z), 4, 0.007f, 0.040f, _gold, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, baseCenter + RotateY(new Vector3(-0.018f, crownRelY + 0.050f, 0f), rotYDeg), 4, 0.005f, 0.028f, _gold, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, baseCenter + RotateY(new Vector3(0.018f, crownRelY + 0.050f, 0f), rotYDeg), 4, 0.005f, 0.028f, _gold, rot, 0.70f, true);
        apexY = crownY + 0.042f;
        break;
      }

      case TribeType.Cymanti: {
        // Organic curved chitin-and-spore dome roof with glowing lime crown ridge.
        var wHalf = (width * 0.5f) + 0.024f;
        var dHalf = (depth * 0.5f) + 0.024f;
        var roofH = Math.Min(width, depth) * 0.68f;
        var chitinMid = roofColor.Lerp(_chitinDark, 0.38f);
        ReadOnlySpan<ProfileRing> domeRings = [
          new(new Vector3(0f, -0.004f, 0f), wHalf * 1.18f, dHalf * 1.18f, 8, Mathf.Pi / 8f, 0f),
          new(new Vector3(0f, roofH * 0.24f, 0f), wHalf * 1.06f, dHalf * 1.06f, 8, Mathf.Pi / 8f, 0f),
          new(new Vector3(0f, roofH * 0.62f, 0f), wHalf * 0.78f, dHalf * 0.78f, 8, Mathf.Pi / 8f, 0f),
          new(new Vector3(0f, roofH * 0.90f, 0f), wHalf * 0.42f, dHalf * 0.42f, 8, Mathf.Pi / 8f, 0f),
          new(new Vector3(0f, roofH, 0f), wHalf * 0.14f, dHalf * 0.14f, 8, Mathf.Pi / 8f, 0f),
        ];
        ReadOnlySpan<Color> domeColors = [_chitinDark, chitinMid, roofColor, _sporePurpleMid.Lerp(chitinMid, 0.45f), _chitinDark];
        MeshSculptor.AddLoftedProfileColored(st, domeRings, domeColors, 8, true, new Vector3(baseCenter.X, eaveY, baseCenter.Z), rot, 0.70f, true);
        // Segmented chitin carapace ridge bands.
        for (var i = 0; i < 3; i++) {
          var zOff = (i - 1) * (depth * 0.26f);
          var bandPos = baseCenter + RotateY(new Vector3(0f, wallHeight + (roofH * 0.78f), zOff), rotYDeg);
          MeshSculptor.AddBox(st, bandPos, new Vector3(width * 0.56f, 0.014f, 0.016f), _chitinDark, rot, 0.70f, true);
        }
        // Glowing lime crown ridge along roof apex.
        MeshSculptor.AddBeveledBox(st, new Vector3(baseCenter.X, eaveY + roofH + 0.008f, baseCenter.Z), new Vector3(0.022f, 0.018f, depth * 0.76f), 0.004f, _sporeLimeGlow, rot, 0.70f, false);
        if (isKeep) {
          MeshSculptor.AddFacetedEllipsoid(st, new Vector3(baseCenter.X, eaveY + roofH + 0.032f, baseCenter.Z), new Vector3(0.024f, 0.022f, 0.024f), 6, 4, _sporeMagentaGlow, rot, 0.70f, false);
        }
        apexY = eaveY + roofH + 0.018f;
        break;
      }

      default: {
        // Classic overhanging pitched gable roof extruded along local Z.
        var overhangX = Math.Min(width * 0.14f, 0.024f);
        var overhangZ = Math.Min(depth * 0.13f, 0.018f);
        var roofH = Math.Min(width, depth) * 0.56f;
        var poly = new[] {
          new Vector2(-((width * 0.5f) + overhangX), -0.008f),
          new Vector2((width * 0.5f) + overhangX, -0.008f),
          new Vector2(0f, roofH),
        };
        MeshSculptor.AddExtrudedPolygon(st, poly, depth + (overhangZ * 2f), new Vector3(baseCenter.X, eaveY, baseCenter.Z), rot, roofColor, 0.70f, true);

        // Crisp roof ridge beam.
        var ridgeColor = biome == TribeType.Bardur ? _snowWhite : roofColor.Darkened(0.24f);
        MeshSculptor.AddBox(
          st,
          new Vector3(baseCenter.X, eaveY + roofH + 0.004f, baseCenter.Z),
          new Vector3(0.020f, 0.014f, depth + (overhangZ * 2.1f)),
          ridgeColor,
          rot,
          0.70f,
          true);

        // Subtle Bardur snow edge dusting on the roof crest.
        if (biome == TribeType.Bardur) {
          MeshSculptor.AddBox(
            st,
            new Vector3(baseCenter.X, eaveY + roofH - 0.008f, baseCenter.Z),
            new Vector3(width * 0.34f, 0.012f, depth + (overhangZ * 1.4f)),
            _snowWhite,
            rot,
            0.70f,
            true);
        }
        apexY = eaveY + roofH + 0.010f;
        break;
      }
    }

    // Small stone chimney tucked along back roof slope.
    if (hasChimney) {
      var chimneyLocal = new Vector3(-width * 0.24f, wallHeight + 0.055f, -depth * 0.22f);
      var chimneyPos = baseCenter + RotateY(chimneyLocal, rotYDeg);
      MeshSculptor.AddBox(st, chimneyPos, new Vector3(0.030f, 0.092f, 0.030f), _stoneMid, rot, 0.70f, true);
      MeshSculptor.AddBox(st, chimneyPos + new Vector3(0f, 0.048f, 0f), new Vector3(0.038f, 0.012f, 0.038f), _stoneDark, rot, 0.70f, true);
    }

    return apexY;
  }

  private static void BuildFlagPole(SurfaceTool st, Vector3 basePos, Color color, float height) {
    MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, height * 0.5f, 0f), 6, 0.006f, 0.008f, height, _ironDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, height + 0.006f, 0f), new Vector3(0.010f, 0.010f, 0.010f), 5, 3, _gold, Vector3.Zero, 0.70f, true);
    // Waving sculpted 2-segment pennant flag.
    var fy = basePos.Y + height - 0.022f;
    MeshSculptor.AddBox(st, new Vector3(basePos.X + 0.024f, fy, basePos.Z), new Vector3(0.044f, 0.034f, 0.006f), color, new Vector3(0f, 6f, 0f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(basePos.X + 0.060f, fy - 0.002f, basePos.Z - 0.005f), new Vector3(0.036f, 0.026f, 0.006f), color.Lightened(0.08f), new Vector3(0f, -12f, -3f), 0.70f, true);
  }

  private static void BuildEmbassy(SurfaceTool st, Color accentColor) {
    // Low stone plinth grounded strictly at Y = 0 (footprint 0.112 x 0.100).
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.007f, 0f), new Vector3(0.112f, 0.014f, 0.100f), 0.003f, _plazaTrim, Vector3.Zero, 0.70f, true);

    // Warm marble stucco diplomatic hall (0.096 x 0.072 x 0.084).
    const float hallBaseY = 0.014f;
    const float hallH = 0.072f;
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, hallBaseY + (hallH * 0.5f), -0.004f), new Vector3(0.096f, hallH, 0.084f), 0.003f, _stuccoCream, Vector3.Zero, 0.70f, true);

    // Two tiny marble front pillars flanking the entrance.
    var pillarColor = _stuccoCream.Lightened(0.06f);
    foreach (var side in new[] { -1f, 1f }) {
      var px = side * 0.034f;
      MeshSculptor.AddFrustum(st, new Vector3(px, hallBaseY + 0.035f, 0.042f), 6, 0.006f, 0.007f, 0.070f, pillarColor, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddBox(st, new Vector3(px, hallBaseY + 0.004f, 0.042f), new Vector3(0.016f, 0.008f, 0.014f), _plazaStone, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddBox(st, new Vector3(px, hallBaseY + 0.068f, 0.042f), new Vector3(0.016f, 0.008f, 0.014f), _goldDark, Vector3.Zero, 0.70f, true);
    }

    // Warm glowing amber arched window on the front facade (unshaded AO).
    MeshSculptor.AddBox(st, new Vector3(0f, hallBaseY + 0.028f, 0.039f), new Vector3(0.026f, 0.032f, 0.008f), _windowGlow, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, hallBaseY + 0.044f, 0.039f), new Vector3(0.013f, 0.012f, 0.005f), 6, 3, _windowGlow, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddBox(st, new Vector3(0f, hallBaseY + 0.010f, 0.041f), new Vector3(0.034f, 0.006f, 0.010f), _stoneMid, Vector3.Zero, 0.70f, true);

    // Overhanging pitched roof in accentColor with golden eave and ridge trim (strictly within ±0.058).
    const float eaveY = hallBaseY + hallH;
    var roofPoly = new[] {
      new Vector2(-0.057f, -0.004f),
      new Vector2(0.057f, -0.004f),
      new Vector2(0f, 0.044f),
    };
    MeshSculptor.AddExtrudedPolygon(st, roofPoly, 0.104f, new Vector3(0f, eaveY, -0.002f), Vector3.Zero, accentColor, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, eaveY + 0.044f, -0.002f), new Vector3(0.014f, 0.010f, 0.110f), _gold, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, eaveY - 0.003f, 0.051f), new Vector3(0.116f, 0.007f, 0.008f), _gold, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, eaveY - 0.003f, -0.054f), new Vector3(0.116f, 0.007f, 0.008f), _gold, Vector3.Zero, 0.70f, true);

    // Tall golden flagpole on roof corner with finial orb and waving dual-tone diplomatic pennant.
    const float poleHeight = 0.19f;
    var poleBase = new Vector3(-0.036f, eaveY - 0.004f, 0.026f);
    MeshSculptor.AddBox(st, poleBase + new Vector3(0f, 0.010f, 0f), new Vector3(0.016f, 0.016f, 0.016f), _goldDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFrustum(st, poleBase + new Vector3(0f, poleHeight * 0.5f, 0f), 6, 0.005f, 0.006f, poleHeight, _gold, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, poleBase + new Vector3(0f, poleHeight + 0.006f, 0f), new Vector3(0.009f, 0.009f, 0.009f), 5, 3, _gold, Vector3.Zero, 0.70f, true);

    var fy = poleBase.Y + poleHeight - 0.022f;
    MeshSculptor.AddBox(st, new Vector3(poleBase.X + 0.023f, fy, poleBase.Z), new Vector3(0.046f, 0.034f, 0.006f), accentColor, new Vector3(0f, 6f, 0f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(poleBase.X + 0.023f, fy - 0.006f, poleBase.Z), new Vector3(0.046f, 0.009f, 0.008f), _gold, new Vector3(0f, 6f, 0f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(poleBase.X + 0.059f, fy - 0.002f, poleBase.Z - 0.004f), new Vector3(0.034f, 0.026f, 0.006f), accentColor.Lightened(0.08f), new Vector3(0f, -12f, -3f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(poleBase.X + 0.059f, fy - 0.007f, poleBase.Z - 0.004f), new Vector3(0.034f, 0.007f, 0.008f), _gold, new Vector3(0f, -12f, -3f), 0.70f, true);
  }

  private static void BuildCampfire(SurfaceTool st, Vector3 basePos) {
    // Stone ring.
    const int stones = 7;
    for (var i = 0; i < stones; i++) {
      var a = (i / (float)stones) * Mathf.Tau;
      var sPos = basePos + new Vector3(Mathf.Cos(a) * 0.056f, 0.012f, Mathf.Sin(a) * 0.056f);
      MeshSculptor.AddBeveledBox(st, sPos, new Vector3(0.028f, 0.024f, 0.024f), 0.006f, (i & 1) == 0 ? _stoneMid : _stoneLight, new Vector3(0f, Mathf.RadToDeg(-a), 0f), 0.70f, true);
    }
    // Crossed logs.
    MeshSculptor.AddBox(st, basePos + new Vector3(0f, 0.014f, 0f), new Vector3(0.072f, 0.016f, 0.016f), _oakDark, new Vector3(0f, 32f, 12f), 0.70f, true);
    MeshSculptor.AddBox(st, basePos + new Vector3(0f, 0.016f, 0f), new Vector3(0.072f, 0.016f, 0.016f), _oakMid, new Vector3(0f, -40f, -10f), 0.70f, true);
    // Warm glowing layered flame.
    MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.044f, 0f), 5, 0.030f, 0.068f, _emberOrange, new Vector3(0f, 15f, 0f), 0.70f, false);
    MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.038f, 0f), 4, 0.018f, 0.044f, _emberCore, new Vector3(0f, 45f, 0f), 0.70f, false);
  }

  private static void BuildCityWalls(SurfaceTool st, Color ownerColor) {
    const float offset = 0.455f;
    const float wallH = 0.105f;
    const float wallThick = 0.056f;
    const float wallY = wallH * 0.5f;
    const float merlonH = 0.034f;
    const float merlonY = wallH + (merlonH * 0.5f);

    // Back wall + merlons.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, wallY, -offset), new Vector3(offset * 2f, wallH, wallThick), 0.006f, _stoneLight, Vector3.Zero, 0.70f, true);
    for (var x = -0.34f; x <= 0.341f; x += 0.136f) {
      MeshSculptor.AddBeveledBox(st, new Vector3(x, merlonY, -offset), new Vector3(0.068f, merlonH, wallThick + 0.006f), 0.004f, _stoneMid, Vector3.Zero, 0.70f, true);
    }

    // Left and right side walls + merlons.
    foreach (var side in new[] { -1f, 1f }) {
      var wx = side * offset;
      MeshSculptor.AddBeveledBox(st, new Vector3(wx, wallY, 0f), new Vector3(wallThick, wallH, offset * 2f), 0.006f, _stoneLight, Vector3.Zero, 0.70f, true);
      for (var z = -0.30f; z <= 0.301f; z += 0.15f) {
        MeshSculptor.AddBeveledBox(st, new Vector3(wx, merlonY, z), new Vector3(wallThick + 0.006f, merlonH, 0.068f), 0.004f, _stoneMid, Vector3.Zero, 0.70f, true);
      }
    }

    // Front wall split around the open gatehouse spanning X = ±0.24f.
    foreach (var side in new[] { -1f, 1f }) {
      const float segStart = 0.24f;
      const float segLen = offset - segStart;
      var segCenterX = side * (segStart + (segLen * 0.5f));
      MeshSculptor.AddBeveledBox(st, new Vector3(segCenterX, wallY, offset), new Vector3(segLen, wallH, wallThick), 0.006f, _stoneLight, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddBeveledBox(st, new Vector3(segCenterX, merlonY, offset), new Vector3(0.066f, merlonH, wallThick + 0.006f), 0.004f, _stoneMid, Vector3.Zero, 0.70f, true);

      // Gatehouse flanking pier at X = ±0.24f.
      var px = side * 0.24f;
      MeshSculptor.AddBeveledBox(st, new Vector3(px, 0.080f, offset), new Vector3(0.082f, 0.160f, 0.084f), 0.006f, _stoneMid, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddBeveledBox(st, new Vector3(px, 0.172f, offset), new Vector3(0.094f, 0.022f, 0.094f), 0.004f, _stoneDark, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddPyramid(st, new Vector3(px, 0.214f, offset), 4, 0.056f, 0.066f, ownerColor, new Vector3(0f, 45f, 0f), 0.70f, true);
    }

    // Segmented wedge stone arch spanning X = ±0.24f cleanly above the open threshold.
    const int archSegments = 5;
    for (var i = 0; i < archSegments; i++) {
      var t = (i + 0.5f) / archSegments;
      var ang = Mathf.Lerp(0.88f, -0.88f, t);
      var ax = -Mathf.Sin(ang) * 0.205f;
      var ay = 0.132f + (Mathf.Cos(ang) * 0.044f);
      var stoneCol = (i == 2) ? _stoneMid : _stoneLight;
      MeshSculptor.AddBeveledBox(
        st,
        new Vector3(ax, ay, offset),
        new Vector3(0.092f, 0.042f, 0.062f),
        0.005f,
        stoneCol,
        new Vector3(0f, 0f, Mathf.RadToDeg(ang)),
        0.70f,
        true);
    }

    // 4 Corner watchtowers with team conical roofs.
    var corners = new[] {
      new Vector2(-offset, -offset),
      new Vector2(offset, -offset),
      new Vector2(-offset, offset),
      new Vector2(offset, offset),
    };
    foreach (var c in corners) {
      var tPos = new Vector3(c.X, 0f, c.Y);
      MeshSculptor.AddFrustum(st, tPos + new Vector3(0f, 0.092f, 0f), 8, 0.068f, 0.078f, 0.184f, _stoneLight, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddFrustum(st, tPos + new Vector3(0f, 0.188f, 0f), 8, 0.080f, 0.072f, 0.024f, _stoneDark, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddPyramid(st, tPos + new Vector3(0f, 0.252f, 0f), 8, 0.084f, 0.106f, ownerColor, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddFacetedEllipsoid(st, tPos + new Vector3(0f, 0.310f, 0f), new Vector3(0.012f, 0.012f, 0.012f), 5, 3, _gold, Vector3.Zero, 0.70f, true);
    }
  }

  // -------------------------------------------------------------------------
  // Buildings
  // -------------------------------------------------------------------------

  private static void BuildFarm(SurfaceTool st) {
    // Low beveled tilled soil bed keeping center walkable for units at +0.03f.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.008f, 0f), new Vector3(0.78f, 0.016f, 0.78f), 0.005f, _soilDark, Vector3.Zero, 0.70f, true);

    // Low golden wheat rows (height <= 0.072f so units stand cleanly at +0.03f).
    for (var i = 0; i < 6; i++) {
      var z = -0.28f + (i * 0.112f);
      // Leave back-left clear for the charming red barn.
      var rowCenterX = i < 3 ? 0.13f : 0.0f;
      var rowWidth = i < 3 ? 0.44f : 0.68f;
      var color = (i & 1) == 0 ? _wheatGold : _wheatLight;
      MeshSculptor.AddBox(st, new Vector3(rowCenterX, 0.018f, z), new Vector3(rowWidth, 0.014f, 0.056f), _soilMid, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddBeveledBox(st, new Vector3(rowCenterX, 0.044f, z), new Vector3(rowWidth - 0.018f, 0.046f, 0.046f), 0.008f, color, Vector3.Zero, 0.70f, true);
    }

    // Tiny red-roofed oak barn tucked at back-left (-0.24, 0, -0.22).
    var barnBase = new Vector3(-0.24f, 0.016f, -0.22f);
    MeshSculptor.AddBeveledBox(st, barnBase + new Vector3(0f, 0.062f, 0f), new Vector3(0.18f, 0.124f, 0.16f), 0.006f, _barnRed, Vector3.Zero, 0.70f, true);
    var roofPoly = new[] {
      new Vector2(-0.112f, -0.006f),
      new Vector2(0.112f, -0.006f),
      new Vector2(0f, 0.088f),
    };
    MeshSculptor.AddExtrudedPolygon(st, roofPoly, 0.19f, barnBase + new Vector3(0f, 0.124f, 0f), Vector3.Zero, _oakDark, 0.70f, true);
    // White barn door with cross bracing.
    MeshSculptor.AddBox(st, barnBase + new Vector3(0f, 0.036f, 0.082f), new Vector3(0.066f, 0.068f, 0.008f), _oakLight, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, barnBase + new Vector3(0f, 0.036f, 0.087f), new Vector3(0.066f, 0.010f, 0.004f), _canvasCream, new Vector3(0f, 0f, 44f), 0.70f, true);
    MeshSculptor.AddBox(st, barnBase + new Vector3(0f, 0.036f, 0.087f), new Vector3(0.066f, 0.010f, 0.004f), _canvasCream, new Vector3(0f, 0f, -44f), 0.70f, true);
  }

  private static void BuildWindmill(SurfaceTool st) {
    // Stone base plinth.
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.025f, 0f), 8, 0.175f, 0.198f, 0.050f, _stoneMid, Vector3.Zero, 0.70f, true);

    // Tapered octagonal whitewashed tower.
    var rings = new[] {
      new ProfileRing(new Vector3(0f, 0.046f, 0f), 0.160f, 0.160f, 8, Mathf.Pi / 8f, 0f),
      new ProfileRing(new Vector3(0f, 0.220f, 0f), 0.128f, 0.128f, 8, Mathf.Pi / 8f, 0f),
      new ProfileRing(new Vector3(0f, 0.360f, 0f), 0.106f, 0.106f, 8, Mathf.Pi / 8f, 0f),
    };
    MeshSculptor.AddLoftedProfile(st, rings, 8, _stuccoCream, true, Vector3.Zero, Vector3.Zero, 0.70f, true);

    // Oak door & glowing warm window.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.088f, 0.146f), new Vector3(0.062f, 0.086f, 0.018f), _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.095f, 0.205f, 0.095f), new Vector3(0.028f, 0.036f, 0.012f), _windowGlow, new Vector3(0f, 45f, 0f), 0.70f, false);

    // Terracotta conical roof & wooden finial.
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.422f, 0f), 8, 0.132f, 0.130f, _terracotta, new Vector3(0f, 22.5f, 0f), 0.70f, true);
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.496f, 0f), 6, 0.008f, 0.014f, 0.036f, _oakDark, Vector3.Zero, 0.70f, true);

    // Timber hub protruding toward +Z.
    var hubPos = new Vector3(0f, 0.295f, 0.142f);
    MeshSculptor.AddFrustum(st, hubPos, 6, 0.028f, 0.032f, 0.072f, _oakDark, new Vector3(90f, 0f, 0f), 0.70f, true);

    // 4 detailed wooden lattice sails with cream canvas panels.
    const float sailLen = 0.27f;
    var sailCenterZ = hubPos.Z + 0.026f;
    for (var i = 0; i < 4; i++) {
      var deg = (i * 90f) + 22f;
      var rad = Mathf.DegToRad(deg);
      var dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
      var sideDir = new Vector3(-Mathf.Sin(rad), Mathf.Cos(rad), 0f);
      var rot = new Vector3(0f, 0f, deg);

      // Main wooden spar.
      MeshSculptor.AddBox(st, hubPos + (dir * (sailLen * 0.5f)) + new Vector3(0f, 0f, 0.026f), new Vector3(sailLen, 0.016f, 0.014f), _oakMid, rot, 0.70f, true);
      // Cream canvas panel trailing behind spar.
      MeshSculptor.AddBox(st, hubPos + (dir * (sailLen * 0.58f)) + (sideDir * 0.032f) + new Vector3(0f, 0f, 0.022f), new Vector3(sailLen * 0.72f, 0.056f, 0.006f), _canvasCream, rot, 0.70f, true);
      // Lattice cross-rungs.
      for (var r = 0; r < 3; r++) {
        var dist = 0.09f + (r * 0.068f);
        MeshSculptor.AddBox(st, new Vector3(hubPos.X, hubPos.Y, sailCenterZ) + (dir * dist) + (sideDir * 0.032f), new Vector3(0.010f, 0.064f, 0.010f), _oakDark, rot, 0.70f, true);
      }
    }
  }

  private static void BuildLumberHut(SurfaceTool st) {
    // Ground patch.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.008f, 0f), new Vector3(0.58f, 0.016f, 0.54f), 0.005f, _soilDark, Vector3.Zero, 0.70f, true);

    // Steep timber A-frame cabin shifted slightly back-left.
    var cabinBase = new Vector3(-0.07f, 0.016f, -0.08f);
    var gablePoly = new[] {
      new Vector2(-0.155f, 0f),
      new Vector2(0.155f, 0f),
      new Vector2(0f, 0.255f),
    };
    MeshSculptor.AddExtrudedPolygon(st, gablePoly, 0.255f, cabinBase, Vector3.Zero, _oakMid, 0.70f, true);

    // Overhanging shingle roof slabs.
    var slabLen = 0.305f;
    MeshSculptor.AddBox(st, cabinBase + new Vector3(-0.084f, 0.132f, 0f), new Vector3(0.022f, slabLen, 0.305f), _oakDark, new Vector3(0f, 0f, -31.5f), 0.70f, true);
    MeshSculptor.AddBox(st, cabinBase + new Vector3(0.084f, 0.132f, 0f), new Vector3(0.022f, slabLen, 0.305f), _oakDark, new Vector3(0f, 0f, 31.5f), 0.70f, true);
    // Ridge beam.
    MeshSculptor.AddBox(st, cabinBase + new Vector3(0f, 0.262f, 0f), new Vector3(0.026f, 0.022f, 0.320f), _oakLight, Vector3.Zero, 0.70f, true);

    // Door + glowing amber attic window.
    MeshSculptor.AddBox(st, cabinBase + new Vector3(0f, 0.048f, 0.130f), new Vector3(0.068f, 0.092f, 0.012f), _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, cabinBase + new Vector3(0f, 0.152f, 0.131f), new Vector3(0.038f, 0.036f, 0.008f), _windowGlow, Vector3.Zero, 0.70f, false);

    // Stone chimney stub.
    MeshSculptor.AddBox(st, cabinBase + new Vector3(-0.068f, 0.215f, -0.075f), new Vector3(0.044f, 0.11f, 0.044f), _stoneMid, Vector3.Zero, 0.70f, true);

    // Pyramid stack of cut logs.
    var logBase = new Vector3(0.205f, 0.016f, 0.04f);
    var logPositions = new[] {
      new Vector3(-0.048f, 0.024f, 0f),
      new Vector3(0f, 0.024f, 0f),
      new Vector3(0.048f, 0.024f, 0f),
      new Vector3(-0.024f, 0.064f, 0f),
      new Vector3(0.024f, 0.064f, 0f),
      new Vector3(0f, 0.104f, 0f),
    };
    foreach (var lp in logPositions) {
      MeshSculptor.AddFrustum(st, logBase + lp, 6, 0.024f, 0.024f, 0.185f, _oakDark, new Vector3(90f, 0f, 0f), 0.70f, true);
      MeshSculptor.AddFrustum(st, logBase + lp + new Vector3(0f, 0f, 0.094f), 6, 0.021f, 0.021f, 0.006f, _oakLight, new Vector3(90f, 0f, 0f), 0.70f, true);
    }

    // Stump with embedded gleaming iron axe.
    var stumpPos = new Vector3(-0.185f, 0.016f, 0.175f);
    MeshSculptor.AddFrustum(st, stumpPos + new Vector3(0f, 0.032f, 0f), 7, 0.046f, 0.056f, 0.064f, _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFrustum(st, stumpPos + new Vector3(0f, 0.065f, 0f), 7, 0.042f, 0.042f, 0.005f, _oakLight, Vector3.Zero, 0.70f, true);
    // Axe blade & handle.
    MeshSculptor.AddBox(st, stumpPos + new Vector3(0.006f, 0.082f, 0.002f), new Vector3(0.044f, 0.034f, 0.010f), _steel, new Vector3(0f, 15f, -32f), 0.70f, true);
    MeshSculptor.AddBox(st, stumpPos + new Vector3(0.036f, 0.128f, 0.010f), new Vector3(0.014f, 0.115f, 0.014f), _oakLight, new Vector3(0f, 15f, -32f), 0.70f, true);
  }

  private static void BuildSawmill(SurfaceTool st) {
    // Timber deck base.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.012f, 0f), new Vector3(0.62f, 0.024f, 0.56f), 0.006f, _oakMid, Vector3.Zero, 0.70f, true);

    // 4 sturdy oak posts of the open mill shed.
    var posts = new[] {
      new Vector3(-0.22f, 0.11f, -0.18f),
      new Vector3(0.10f, 0.11f, -0.18f),
      new Vector3(-0.22f, 0.11f, 0.12f),
      new Vector3(0.10f, 0.11f, 0.12f),
    };
    foreach (var p in posts) {
      MeshSculptor.AddBox(st, p, new Vector3(0.036f, 0.20f, 0.036f), _oakDark, Vector3.Zero, 0.70f, true);
    }

    // Slanted overhanging corrugated timber roof.
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.06f, 0.225f, -0.03f), new Vector3(0.42f, 0.026f, 0.40f), 0.005f, _terracotta, new Vector3(8f, 0f, 0f), 0.70f, true);
    for (var rx = -0.22f; rx <= 0.101f; rx += 0.08f) {
      MeshSculptor.AddBox(st, new Vector3(rx, 0.240f, -0.03f), new Vector3(0.016f, 0.010f, 0.39f), _oakDark, new Vector3(8f, 0f, 0f), 0.70f, true);
    }

    // Saw table bench.
    MeshSculptor.AddBox(st, new Vector3(-0.06f, 0.062f, -0.03f), new Vector3(0.24f, 0.072f, 0.18f), _oakDark, Vector3.Zero, 0.70f, true);

    // Gleaming circular toothed steel saw blade protruding out of the bench.
    var bladeCenter = new Vector3(-0.06f, 0.125f, -0.02f);
    MeshSculptor.AddFrustum(st, bladeCenter, 12, 0.086f, 0.086f, 0.012f, _steel, new Vector3(0f, 0f, 90f), 0.70f, true);
    for (var i = 0; i < 10; i++) {
      var a = (i / 10f) * Mathf.Tau;
      var toothPos = bladeCenter + new Vector3(0f, Mathf.Sin(a) * 0.086f, Mathf.Cos(a) * 0.086f);
      MeshSculptor.AddPyramid(st, toothPos, 4, 0.014f, 0.026f, _silver, new Vector3(90f - Mathf.RadToDeg(a), 0f, 0f), 0.70f, true);
    }
    MeshSculptor.AddFrustum(st, bladeCenter, 6, 0.018f, 0.018f, 0.028f, _ironDark, new Vector3(0f, 0f, 90f), 0.70f, true);

    // Stacked sawn blonde planks on the right.
    for (var layer = 0; layer < 4; layer++) {
      var py = 0.034f + (layer * 0.022f);
      var rotY = (layer & 1) == 0 ? 4f : -5f;
      MeshSculptor.AddBox(st, new Vector3(0.195f, py, 0.06f), new Vector3(0.135f, 0.016f, 0.255f), (layer & 1) == 0 ? _oakLight : _wheatLight, new Vector3(0f, rotY, 0f), 0.70f, true);
    }
  }

  private static void BuildMine(SurfaceTool st) {
    // Ground gravel pad.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.008f, 0.06f), new Vector3(0.60f, 0.016f, 0.56f), 0.006f, _stoneDark, Vector3.Zero, 0.70f, true);

    // Rugged sculpted stone hillside behind tunnel (shifted back so tunnel mouth stands completely clear).
    MeshSculptor.AddCraggyPeak(st, new Vector3(0f, 0f, -0.24f), 0.21f, 0.38f, 17u, _stoneMid, _stoneDark, _stoneLight, 0.78f, 0.75f);
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.20f, 0.07f, -0.06f), new Vector3(0.14f, 0.14f, 0.18f), 0.018f, _stoneDark, new Vector3(8f, 18f, -6f), 0.70f, true);
    MeshSculptor.AddBeveledBox(st, new Vector3(0.20f, 0.075f, -0.06f), new Vector3(0.14f, 0.15f, 0.18f), 0.018f, _stoneMid, new Vector3(-6f, -15f, 8f), 0.70f, true);

    // Recessed dark tunnel mouth + heavy oak support frame.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.10f, -0.02f), new Vector3(0.19f, 0.18f, 0.04f), new Color("#1A181B"), Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(-0.108f, 0.105f, 0.006f), new Vector3(0.036f, 0.21f, 0.038f), _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.108f, 0.105f, 0.006f), new Vector3(0.036f, 0.21f, 0.038f), _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.212f, 0.006f), new Vector3(0.27f, 0.038f, 0.044f), _oakDark, Vector3.Zero, 0.70f, true);
    // Stone arch cap crown above timber lintel.
    var archPoly = new[] {
      new Vector2(-0.135f, 0f),
      new Vector2(0.135f, 0f),
      new Vector2(0.092f, 0.056f),
      new Vector2(-0.092f, 0.056f),
    };
    MeshSculptor.AddExtrudedPolygon(st, archPoly, 0.050f, new Vector3(0f, 0.226f, -0.004f), Vector3.Zero, _stoneLight, 0.70f, true);

    // Twin steel mine rails + wooden sleeper ties.
    for (var z = 0.02f; z <= 0.281f; z += 0.052f) {
      MeshSculptor.AddBox(st, new Vector3(0f, 0.018f, z), new Vector3(0.175f, 0.010f, 0.020f), _oakDark, Vector3.Zero, 0.70f, true);
    }
    foreach (var sx in new[] { -0.058f, 0.058f }) {
      MeshSculptor.AddBox(st, new Vector3(sx, 0.027f, 0.15f), new Vector3(0.014f, 0.012f, 0.31f), _steel, Vector3.Zero, 0.70f, true);
    }

    // Wooden ore cart overflowing with gleaming gold nuggets.
    var cartCenter = new Vector3(0f, 0.088f, 0.185f);
    MeshSculptor.AddBeveledBox(st, cartCenter, new Vector3(0.150f, 0.076f, 0.165f), 0.006f, _oakMid, Vector3.Zero, 0.70f, true);
    // Cart iron rims & 4 wheels.
    MeshSculptor.AddBox(st, cartCenter + new Vector3(0f, 0.032f, 0f), new Vector3(0.158f, 0.012f, 0.172f), _ironDark, Vector3.Zero, 0.70f, true);
    foreach (var wx in new[] { -0.064f, 0.064f }) {
      foreach (var wz in new[] { -0.052f, 0.052f }) {
        MeshSculptor.AddFrustum(st, new Vector3(wx, 0.044f, 0.185f + wz), 6, 0.022f, 0.022f, 0.014f, _ironDark, new Vector3(0f, 0f, 90f), 0.70f, true);
      }
    }
    // Overflowing gold nuggets.
    var nuggets = new[] {
      new Vector3(0f, 0.050f, 0f),
      new Vector3(-0.034f, 0.044f, 0.026f),
      new Vector3(0.032f, 0.046f, -0.024f),
      new Vector3(-0.022f, 0.046f, -0.038f),
      new Vector3(0.026f, 0.042f, 0.038f),
    };
    foreach (var n in nuggets) {
      MeshSculptor.AddBeveledBox(st, cartCenter + n, new Vector3(0.038f, 0.034f, 0.038f), 0.008f, _gold, new Vector3(24f, 38f, 12f), 0.70f, true);
    }
  }

  private static void BuildForge(SurfaceTool st) {
    // Stone cobble pad.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.010f, 0f), new Vector3(0.60f, 0.020f, 0.56f), 0.006f, _stoneDark, Vector3.Zero, 0.70f, true);

    // Beveled dark masonry hearth shifted back-left.
    var hearthBase = new Vector3(-0.06f, 0.020f, -0.09f);
    MeshSculptor.AddBeveledBox(st, hearthBase + new Vector3(0f, 0.090f, 0f), new Vector3(0.28f, 0.180f, 0.22f), 0.012f, _stoneMid, Vector3.Zero, 0.70f, true);
    // Recessed firebox frame.
    MeshSculptor.AddBox(st, hearthBase + new Vector3(0f, 0.055f, 0.112f), new Vector3(0.16f, 0.096f, 0.018f), _stoneDark, Vector3.Zero, 0.70f, true);
    // Glowing orange ember coal bed (no AO).
    MeshSculptor.AddBox(st, hearthBase + new Vector3(0f, 0.046f, 0.118f), new Vector3(0.12f, 0.068f, 0.014f), _emberOrange, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddBox(st, hearthBase + new Vector3(0f, 0.040f, 0.124f), new Vector3(0.068f, 0.038f, 0.010f), _emberCore, Vector3.Zero, 0.70f, false);

    // Tapered stone chimney & ember glow at rim.
    MeshSculptor.AddFrustum(st, hearthBase + new Vector3(0f, 0.265f, -0.02f), 4, 0.064f, 0.105f, 0.185f, _stoneDark, new Vector3(0f, 45f, 0f), 0.70f, true);
    MeshSculptor.AddBox(st, hearthBase + new Vector3(0f, 0.362f, -0.02f), new Vector3(0.112f, 0.022f, 0.112f), _stoneMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, hearthBase + new Vector3(0f, 0.376f, -0.02f), new Vector3(0.034f, 0.018f, 0.034f), 6, 3, _emberOrange, Vector3.Zero, 0.70f, false);

    // Iron anvil on round oak block at front-right.
    var anvilBase = new Vector3(0.16f, 0.020f, 0.14f);
    MeshSculptor.AddFrustum(st, anvilBase + new Vector3(0f, 0.042f, 0f), 7, 0.062f, 0.068f, 0.084f, _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, anvilBase + new Vector3(0f, 0.094f, 0f), new Vector3(0.092f, 0.022f, 0.060f), _ironDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, anvilBase + new Vector3(0f, 0.118f, 0f), new Vector3(0.056f, 0.032f, 0.042f), _ironDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, anvilBase + new Vector3(0f, 0.142f, 0f), new Vector3(0.125f, 0.022f, 0.056f), _steel, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddPyramid(st, anvilBase + new Vector3(0.088f, 0.142f, 0f), 4, 0.024f, 0.056f, _steel, new Vector3(0f, 0f, -90f), 0.70f, true);
  }

  private static void BuildPort(SurfaceTool st) {
    // Shore-hugging weathered wooden pier strictly in Z in [+0.26, +0.49] so ships in open basin NEVER clip!
    const float pierCenterX = -0.05f;
    const float pierCenterZ = 0.375f;
    const float pierW = 0.56f;
    const float pierD = 0.21f; // covers Z in [0.270, 0.480]
    const float deckY = 0.062f;

    // Deck base + individual weathered planks for crisp low-poly craft.
    MeshSculptor.AddBeveledBox(st, new Vector3(pierCenterX, deckY, pierCenterZ), new Vector3(pierW, 0.024f, pierD), 0.004f, _oakDark, Vector3.Zero, 0.70f, true);
    for (var i = 0; i < 6; i++) {
      var px = (pierCenterX - (pierW * 0.42f)) + (i * (pierW * 0.168f));
      var plankColor = (i & 1) == 0 ? _oakLight : _oakMid;
      MeshSculptor.AddBox(st, new Vector3(px, deckY + 0.015f, pierCenterZ), new Vector3(0.078f, 0.008f, pierD - 0.008f), plankColor, Vector3.Zero, 0.70f, true);
    }

    // Sturdy corner pilings descending below Y = 0 into harbor water.
    foreach (var px in new[] { pierCenterX - 0.25f, pierCenterX + 0.25f }) {
      foreach (var pz in new[] { 0.285f, 0.465f }) {
        MeshSculptor.AddFrustum(st, new Vector3(px, 0.012f, pz), 6, 0.022f, 0.026f, 0.21f, _oakDark, Vector3.Zero, 0.70f, true);
      }
    }

    // Miniature wooden jib crane on the left shore side (-0.22, deckY, 0.40).
    var craneBase = new Vector3(-0.22f, deckY + 0.012f, 0.40f);
    MeshSculptor.AddBox(st, craneBase + new Vector3(0f, 0.11f, 0f), new Vector3(0.028f, 0.22f, 0.028f), _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, craneBase + new Vector3(0.085f, 0.20f, 0f), new Vector3(0.19f, 0.022f, 0.022f), _oakMid, new Vector3(0f, 0f, -14f), 0.70f, true);
    MeshSculptor.AddBox(st, craneBase + new Vector3(0.15f, 0.145f, 0f), new Vector3(0.006f, 0.092f, 0.006f), _canvasCream, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBeveledBox(st, craneBase + new Vector3(0.15f, 0.092f, 0f), new Vector3(0.044f, 0.040f, 0.044f), 0.004f, _oakLight, Vector3.Zero, 0.70f, true);

    // Glowing warm harbor lantern on shore corner (0.22, 0, 0.44).
    var lanternBase = new Vector3(0.22f, deckY + 0.012f, 0.44f);
    MeshSculptor.AddBox(st, lanternBase + new Vector3(0f, 0.082f, 0f), new Vector3(0.020f, 0.164f, 0.020f), _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBeveledBox(st, lanternBase + new Vector3(0f, 0.172f, 0f), new Vector3(0.044f, 0.044f, 0.044f), 0.006f, _windowGlow, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddPyramid(st, lanternBase + new Vector3(0f, 0.208f, 0f), 4, 0.036f, 0.032f, _ironDark, new Vector3(0f, 45f, 0f), 0.70f, true);

    // Tiny moored rowboat tucked alongside the pier strictly in Z in [0.275, 0.475].
    var boatPos = new Vector3(0.32f, 0.018f, 0.375f);
    var boatRings = new[] {
      new ProfileRing(new Vector3(0f, -0.010f, 0f), 0.034f, 0.072f, 6, 0f, 0f),
      new ProfileRing(new Vector3(0f, 0.024f, 0f), 0.052f, 0.094f, 6, 0f, 0f),
    };
    MeshSculptor.AddLoftedProfile(st, boatRings, 6, _oakMid, true, boatPos, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, boatPos + new Vector3(0f, 0.026f, 0f), new Vector3(0.078f, 0.008f, 0.022f), _oakLight, Vector3.Zero, 0.70f, true);
  }

  private static void BuildMarket(SurfaceTool st) {
    // Sandstone bazaar mat.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.010f, 0f), new Vector3(0.66f, 0.020f, 0.62f), 0.006f, _plazaStone, Vector3.Zero, 0.70f, true);

    // 4 oak corner posts.
    foreach (var px in new[] { -0.22f, 0.22f }) {
      foreach (var pz in new[] { -0.18f, 0.14f }) {
        MeshSculptor.AddBox(st, new Vector3(px, 0.115f, pz), new Vector3(0.028f, 0.21f, 0.028f), _oakDark, Vector3.Zero, 0.70f, true);
      }
    }

    // Crimson & gold striped pitched pavilion awning.
    const int stripes = 7;
    const float totalW = 0.56f;
    var stripeW = totalW / stripes;
    for (var i = 0; i < stripes; i++) {
      var sx = (-totalW * 0.5f) + (stripeW * (i + 0.5f));
      var sc = (i & 1) == 0 ? _crimson : _gold;
      // Front & back awning slopes.
      MeshSculptor.AddBox(st, new Vector3(sx, 0.245f, 0.072f), new Vector3(stripeW + 0.002f, 0.018f, 0.24f), sc, new Vector3(18f, 0f, 0f), 0.70f, true);
      MeshSculptor.AddBox(st, new Vector3(sx, 0.245f, -0.112f), new Vector3(stripeW + 0.002f, 0.018f, 0.24f), sc, new Vector3(-18f, 0f, 0f), 0.70f, true);
      // Hanging scalloped front valance flap.
      MeshSculptor.AddBox(st, new Vector3(sx, 0.194f, 0.188f), new Vector3(stripeW - 0.004f, 0.032f, 0.010f), sc.Darkened(0.08f), Vector3.Zero, 0.70f, true);
    }

    // Display counter & colorful goods crates.
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.04f, 0.056f, -0.02f), new Vector3(0.32f, 0.072f, 0.14f), 0.005f, _oakMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(-0.12f, 0.110f, -0.02f), new Vector3(0.068f, 0.040f, 0.068f), new Color("#4169B5"), Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(-0.03f, 0.106f, -0.01f), new Vector3(0.060f, 0.034f, 0.060f), new Color("#E69B2E"), new Vector3(0f, 12f, 0f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.06f, 0.108f, -0.02f), new Vector3(0.058f, 0.036f, 0.058f), new Color("#429E5E"), new Vector3(0f, -10f, 0f), 0.70f, true);

    // Golden urns.
    var urnRings = new[] {
      new ProfileRing(new Vector3(0f, 0f, 0f), 0.018f, 0.018f, 6, 0f, 0f),
      new ProfileRing(new Vector3(0f, 0.036f, 0f), 0.032f, 0.032f, 6, 0f, 0f),
      new ProfileRing(new Vector3(0f, 0.072f, 0f), 0.016f, 0.016f, 6, 0f, 0f),
      new ProfileRing(new Vector3(0f, 0.088f, 0f), 0.024f, 0.024f, 6, 0f, 0f),
    };
    MeshSculptor.AddLoftedProfile(st, urnRings, 6, _gold, true, new Vector3(0.18f, 0.020f, 0.16f), Vector3.Zero, 0.70f, true);

    // Banded wooden barrel.
    var barrelPos = new Vector3(-0.20f, 0.020f, 0.18f);
    MeshSculptor.AddFrustum(st, barrelPos + new Vector3(0f, 0.048f, 0f), 8, 0.042f, 0.042f, 0.096f, _oakMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFrustum(st, barrelPos + new Vector3(0f, 0.028f, 0f), 8, 0.046f, 0.046f, 0.012f, _ironDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFrustum(st, barrelPos + new Vector3(0f, 0.070f, 0f), 8, 0.046f, 0.046f, 0.012f, _ironDark, Vector3.Zero, 0.70f, true);
  }

  private static void BuildSanctuary(SurfaceTool st) {
    // Mossy stone turf circle base.
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.010f, 0f), 8, 0.31f, 0.34f, 0.020f, _mossGreen, Vector3.Zero, 0.70f, true);
    // Glowing emerald ritual floor circle (no AO).
    AddRingAnnulus(st, new Vector3(0f, 0.022f, 0f), 0.10f, 0.185f, 0.004f, 12, _emeraldGlow, applyAo: false);

    // 4 tilted weathered standing stones with glowing emerald rune bands.
    const int stoneCount = 4;
    for (var i = 0; i < stoneCount; i++) {
      var a = (i * (Mathf.Tau / stoneCount)) + (Mathf.Pi * 0.25f);
      var sPos = new Vector3(Mathf.Cos(a) * 0.22f, 0.020f, Mathf.Sin(a) * 0.22f);
      var yawDeg = Mathf.RadToDeg(-a);
      var tiltX = (i & 1) == 0 ? 7f : -6f;
      var h = 0.23f + ((i & 1) * 0.05f);
      MeshSculptor.AddBeveledBox(st, sPos + new Vector3(0f, h * 0.5f, 0f), new Vector3(0.078f, h, 0.046f), 0.010f, _stoneLight, new Vector3(tiltX, yawDeg, 0f), 0.70f, true);
      // Glowing rune band inset.
      MeshSculptor.AddBox(st, sPos + new Vector3(0f, h * 0.58f, 0f), new Vector3(0.084f, 0.022f, 0.052f), _emeraldGlow, new Vector3(tiltX, yawDeg, 0f), 0.70f, false);
    }

    // Center altar pedestal.
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.058f, 0f), 6, 0.068f, 0.084f, 0.076f, _stoneMid, Vector3.Zero, 0.70f, true);

    // Floating faceted magenta crystal above the altar (no AO).
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.268f, 0f), 6, 0.058f, 0.118f, _magentaGlow, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.168f, 0f), 6, 0.058f, 0.086f, _magentaGlow.Darkened(0.18f), new Vector3(180f, 0f, 0f), 0.70f, false);
  }

  private static void BuildTemple(SurfaceTool st, Color marble, Color trim) {
    // 3-tier stepped marble ziggurat.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.036f, 0f), new Vector3(0.54f, 0.072f, 0.54f), 0.008f, marble, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.074f, 0f), new Vector3(0.55f, 0.012f, 0.55f), trim, Vector3.Zero, 0.70f, true);

    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.122f, 0f), new Vector3(0.39f, 0.092f, 0.39f), 0.008f, marble.Lightened(0.03f), Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.172f, 0f), new Vector3(0.41f, 0.014f, 0.41f), trim, Vector3.Zero, 0.70f, true);

    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.218f, 0f), new Vector3(0.24f, 0.082f, 0.24f), 0.006f, marble, Vector3.Zero, 0.70f, true);

    // Front central marble staircase strip.
    for (var s = 0; s < 3; s++) {
      MeshSculptor.AddBox(st, new Vector3(0f, 0.016f + (s * 0.020f), 0.295f - (s * 0.024f)), new Vector3(0.13f, 0.020f, 0.034f), trim.Lightened(0.10f), Vector3.Zero, 0.70f, true);
    }

    // 4 fluted corner columns on the lower terrace framing the second tier.
    foreach (var cx in new[] { -0.22f, 0.22f }) {
      foreach (var cz in new[] { -0.22f, 0.22f }) {
        MeshSculptor.AddFrustum(st, new Vector3(cx, 0.136f, cz), 8, 0.026f, 0.030f, 0.122f, marble.Lightened(0.05f), Vector3.Zero, 0.70f, true);
        MeshSculptor.AddBox(st, new Vector3(cx, 0.200f, cz), new Vector3(0.064f, 0.018f, 0.064f), trim, Vector3.Zero, 0.70f, true);
      }
    }

    // Golden brazier bowl with glowing amber flame.
    var brazierBase = new Vector3(0f, 0.258f, 0f);
    var bowlRings = new[] {
      new ProfileRing(new Vector3(0f, 0f, 0f), 0.036f, 0.036f, 8, 0f, 0f),
      new ProfileRing(new Vector3(0f, 0.028f, 0f), 0.028f, 0.028f, 8, 0f, 0f),
      new ProfileRing(new Vector3(0f, 0.062f, 0f), 0.072f, 0.072f, 8, 0f, 0f),
    };
    MeshSculptor.AddLoftedProfile(st, bowlRings, 8, _gold, true, brazierBase, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddPyramid(st, brazierBase + new Vector3(0f, 0.118f, 0f), 5, 0.044f, 0.105f, _emberOrange, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddPyramid(st, brazierBase + new Vector3(0f, 0.108f, 0f), 4, 0.024f, 0.068f, _emberCore, new Vector3(0f, 45f, 0f), 0.70f, false);
  }

  private static void BuildRuin(SurfaceTool st) {
    // Mossy cracked base slab.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.014f, 0f), new Vector3(0.56f, 0.028f, 0.44f), 0.008f, _stoneMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(-0.18f, 0.026f, 0.12f), new Vector3(0.14f, 0.014f, 0.12f), _mossGreen, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.18f, 0.026f, -0.10f), new Vector3(0.12f, 0.014f, 0.10f), _mossGreen, Vector3.Zero, 0.70f, true);

    // Two weathered fluted marble columns.
    MeshSculptor.AddFrustum(st, new Vector3(-0.16f, 0.155f, 0f), 8, 0.046f, 0.056f, 0.258f, _stuccoCream, new Vector3(0f, 0f, 2f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(-0.165f, 0.290f, 0f), new Vector3(0.125f, 0.026f, 0.125f), _stoneLight, new Vector3(0f, 0f, 2f), 0.70f, true);

    MeshSculptor.AddFrustum(st, new Vector3(0.16f, 0.140f, 0f), 8, 0.044f, 0.054f, 0.228f, _stuccoCream.Darkened(0.06f), new Vector3(0f, 0f, -6f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.172f, 0.258f, 0f), new Vector3(0.120f, 0.024f, 0.120f), _stoneLight, new Vector3(0f, 0f, -6f), 0.70f, true);

    // Tilted cracked arch lintel bridging top.
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.01f, 0.315f, 0f), new Vector3(0.46f, 0.056f, 0.118f), 0.008f, _stuccoCream, new Vector3(0f, 0f, -5.5f), 0.70f, true);
    // Moss tuft on arch crown.
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.12f, 0.354f, 0.01f), new Vector3(0.13f, 0.024f, 0.088f), 0.006f, _mossGreen, new Vector3(0f, 0f, -5.5f), 0.70f, true);

    // Fallen cracked stone block beside the archway.
    MeshSculptor.AddBeveledBox(st, new Vector3(0.24f, 0.052f, 0.14f), new Vector3(0.11f, 0.068f, 0.088f), 0.008f, _stoneLight, new Vector3(8f, 26f, -12f), 0.70f, true);

    // Glowing golden rune orb suspended inside the arch (no AO).
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.168f, 0.01f), new Vector3(0.056f, 0.056f, 0.056f), 8, 5, _gold, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.168f, 0.01f), new Vector3(0.032f, 0.032f, 0.032f), 6, 4, _emberCore, Vector3.Zero, 0.70f, false);
  }

  private static void BuildIceBank(SurfaceTool st) {
    // Stepped octagonal frost-stone base plinth grounded at Y = 0.
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.028f, 0f), 8, 0.300f, 0.330f, 0.056f, _frostStoneDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.072f, 0f), 8, 0.230f, 0.262f, 0.036f, _frostStoneLight, new Vector3(0f, 22.5f, 0f), 0.70f, true);
    AddRingAnnulus(st, new Vector3(0f, 0.057f, 0f), 0.245f, 0.292f, 0.004f, 8, _iceCrystalLight, applyAo: true);

    // Subtle glowing cyan rune ring on the upper plinth surface.
    AddRingAnnulus(st, new Vector3(0f, 0.092f, 0f), 0.145f, 0.195f, 0.004f, 12, _iceGlowCyan, applyAo: false);

    // Faceted translucent-looking icy blue-white crystal dome bowl supporting the open crown.
    ReadOnlySpan<ProfileRing> domeRings = [
      new(new Vector3(0f, 0.088f, 0f), 0.185f, 0.185f, 8, Mathf.Pi / 8f, 0f),
      new(new Vector3(0f, 0.145f, 0f), 0.212f, 0.212f, 8, Mathf.Pi / 8f, 0f),
      new(new Vector3(0f, 0.215f, 0f), 0.172f, 0.172f, 8, Mathf.Pi / 8f, 0f),
      new(new Vector3(0f, 0.262f, 0f), 0.105f, 0.105f, 8, Mathf.Pi / 8f, 0f),
    ];
    ReadOnlySpan<Color> domeColors = [_iceCrystalDeep, _iceCrystalMid, _iceCrystalLight, _iceSheetFacet];
    MeshSculptor.AddLoftedProfileColored(st, domeRings, domeColors, 8, true, Vector3.Zero, Vector3.Zero, 0.70f, true);

    // 4 leaning crystal buttress spires flanking the diagonal corners.
    for (var i = 0; i < 4; i++) {
      var ang = (i * (Mathf.Tau / 4f)) + (Mathf.Pi * 0.25f);
      var yawDeg = Mathf.RadToDeg(-ang);
      var spireBase = new Vector3(Mathf.Cos(ang) * 0.242f, 0.062f, Mathf.Sin(ang) * 0.242f);
      var leanRot = new Vector3(0f, yawDeg, 16f);
      MeshSculptor.AddFrustum(st, spireBase + new Vector3(0f, 0.095f, 0f), 5, 0.044f, 0.068f, 0.195f, _iceCrystalMid, leanRot, 0.70f, true);
      var tipOff = RotateY(new Vector3(-0.042f, 0.235f, 0f), yawDeg);
      MeshSculptor.AddPyramid(st, spireBase + tipOff, 5, 0.046f, 0.125f, _iceCrystalLight, leanRot, 0.70f, true);
    }

    // 4 delicate icy crown prongs cradling the floating core.
    for (var i = 0; i < 4; i++) {
      var ang = i * (Mathf.Tau / 4f);
      var yawDeg = Mathf.RadToDeg(-ang);
      var prongPos = new Vector3(Mathf.Cos(ang) * 0.128f, 0.305f, Mathf.Sin(ang) * 0.128f);
      MeshSculptor.AddPyramid(st, prongPos, 4, 0.024f, 0.140f, _iceSheetFacet, new Vector3(0f, yawDeg, -18f), 0.70f, true);
    }

    // Floating glowing cyan ice-crystal core inside the open crown.
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.448f, 0f), 6, 0.072f, 0.132f, _iceGlowCyan, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.338f, 0f), 6, 0.072f, 0.098f, _iceCrystalLight, new Vector3(180f, 0f, 0f), 0.70f, false);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.388f, 0f), new Vector3(0.042f, 0.056f, 0.042f), 6, 4, _snowWhite, Vector3.Zero, 0.70f, false);
  }

  private static void BuildOutpost(SurfaceTool st) {
    // Grounded circular packed-snow skirt rim (radius 0.265 <= 0.30).
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.009f, 0f), 10, 0.252f, 0.265f, 0.018f, _iceSheetFacet, Vector3.Zero, 0.70f, true);

    // Faceted snow-white layered ice-block dome.
    ReadOnlySpan<ProfileRing> iglooRings = [
      new(new Vector3(0f, 0.012f, -0.01f), 0.236f, 0.232f, 10, 0f, 0f),
      new(new Vector3(0f, 0.068f, -0.01f), 0.228f, 0.224f, 10, 0.18f, 0f),
      new(new Vector3(0f, 0.130f, -0.01f), 0.194f, 0.190f, 10, 0f, 0f),
      new(new Vector3(0f, 0.186f, -0.01f), 0.138f, 0.135f, 10, 0.18f, 0f),
      new(new Vector3(0f, 0.228f, -0.01f), 0.068f, 0.068f, 10, 0f, 0f),
      new(new Vector3(0f, 0.244f, -0.01f), 0.014f, 0.014f, 10, 0f, 0f),
    ];
    ReadOnlySpan<Color> iglooColors = [_iceCrystalLight, _snowWhite, _iceSheetFacet, _snowWhite, _iceCrystalLight, _snowWhite];
    MeshSculptor.AddLoftedProfileColored(st, iglooRings, iglooColors, 10, true, Vector3.Zero, Vector3.Zero, 0.70f, true);

    // Subtle pale-blue ice-block horizontal seam collars around the dome.
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.070f, -0.01f), 10, 0.231f, 0.232f, 0.010f, _iceCrystalMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.132f, -0.01f), 10, 0.196f, 0.198f, 0.009f, _iceCrystalLight, Vector3.Zero, 0.70f, true);

    // Protruding arched entrance tunnel facing +Z (ends at Z = 0.292 <= 0.30).
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.044f, 0.215f), new Vector3(0.146f, 0.088f, 0.145f), 0.012f, _snowWhite, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.086f, 0.212f), new Vector3(0.072f, 0.056f, 0.076f), 8, 4, _iceSheetFacet, Vector3.Zero, 0.70f, true);
    // Crisp frost-blue doorway arch surround.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.046f, 0.286f), new Vector3(0.098f, 0.082f, 0.014f), _frostStoneDark, Vector3.Zero, 0.70f, true);
    // Warm glowing amber doorway interior.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.042f, 0.291f), new Vector3(0.074f, 0.072f, 0.010f), _windowGlow, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.076f, 0.290f), new Vector3(0.037f, 0.028f, 0.008f), 6, 3, _windowGlow, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.036f, 0.293f), new Vector3(0.040f, 0.040f, 0.008f), _emberCore, Vector3.Zero, 0.70f, false);

    // Tiny wooden frost-lantern post beside the door (radius ~0.27 <= 0.30).
    var postBase = new Vector3(0.160f, 0f, 0.215f);
    MeshSculptor.AddBox(st, postBase + new Vector3(0f, 0.092f, 0f), new Vector3(0.020f, 0.184f, 0.020f), _oakDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, postBase + new Vector3(-0.022f, 0.172f, 0f), new Vector3(0.056f, 0.016f, 0.016f), _oakMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBeveledBox(st, postBase + new Vector3(0f, 0.189f, 0f), new Vector3(0.028f, 0.012f, 0.028f), 0.003f, _snowWhite, Vector3.Zero, 0.70f, true);
    // Glowing hanging frost lantern.
    MeshSculptor.AddBox(st, postBase + new Vector3(-0.040f, 0.158f, 0f), new Vector3(0.006f, 0.018f, 0.006f), _ironDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBeveledBox(st, postBase + new Vector3(-0.040f, 0.136f, 0f), new Vector3(0.032f, 0.032f, 0.032f), 0.004f, _iceGlowCyan, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddPyramid(st, postBase + new Vector3(-0.040f, 0.154f, 0f), 4, 0.024f, 0.016f, _ironDark, new Vector3(0f, 45f, 0f), 0.70f, true);
  }

  private static void BuildFungi(SurfaceTool st) {
    // Dark mossy fungal soil pad grounded at Y = 0.
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.011f, 0f), 8, 0.270f, 0.300f, 0.022f, new Color("#333E2C"), Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(-0.14f, 0.018f, 0.12f), new Vector3(0.095f, 0.020f, 0.075f), 6, 3, new Color("#4A6634"), Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0.16f, 0.018f, 0.09f), new Vector3(0.088f, 0.018f, 0.080f), 6, 3, new Color("#425E2E"), Vector3.Zero, 0.70f, true);

    // 3 varied curved pale-stalk mushrooms with spotted purple-violet & lime caps (max height <= 0.275).
    AddMushroom(
      st,
      new Vector3(-0.10f, 0.020f, -0.09f),
      stalkHeight: 0.175f,
      capHeight: 0.072f,
      capRadius: 0.128f,
      lean: new Vector2(0.020f, 0.016f),
      capBase: _sporePurpleDark,
      capMid: _sporePurpleMid,
      capTop: _sporeMagentaGlow,
      spotColor: _sporeLimeGlow);

    AddMushroom(
      st,
      new Vector3(0.135f, 0.020f, -0.04f),
      stalkHeight: 0.125f,
      capHeight: 0.056f,
      capRadius: 0.098f,
      lean: new Vector2(-0.016f, 0.014f),
      capBase: _algaeDeep,
      capMid: _algaeBright,
      capTop: _sporeLimeGlow,
      spotColor: _sporeMagentaGlow);

    AddMushroom(
      st,
      new Vector3(-0.02f, 0.020f, 0.14f),
      stalkHeight: 0.082f,
      capHeight: 0.046f,
      capRadius: 0.076f,
      lean: new Vector2(0.010f, -0.012f),
      capBase: _sporePurpleDark,
      capMid: _sporeMagentaGlow,
      capTop: new Color("#EA96FF"),
      spotColor: _sporeLimeGlow);

    // Tiny glowing spore pebbles scattered on the fungal soil pad.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0.11f, 0.030f, 0.14f), new Vector3(0.020f, 0.016f, 0.020f), 5, 3, _sporeLimeGlow, Vector3.Zero, 0.70f, false);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(-0.20f, 0.028f, 0.05f), new Vector3(0.016f, 0.014f, 0.016f), 5, 3, _sporeMagentaGlow, Vector3.Zero, 0.70f, false);
  }

  private static void AddMushroom(
    SurfaceTool st,
    Vector3 basePos,
    float stalkHeight,
    float capHeight,
    float capRadius,
    Vector2 lean,
    Color capBase,
    Color capMid,
    Color capTop,
    Color spotColor) {
    var paleStalk = new Color("#D8E4C8");
    ReadOnlySpan<ProfileRing> stalkRings = [
      new(new Vector3(0f, 0f, 0f), capRadius * 0.28f, capRadius * 0.28f, 6, 0f, 0f),
      new(new Vector3(lean.X * 0.45f, stalkHeight * 0.45f, lean.Y * 0.45f), capRadius * 0.20f, capRadius * 0.20f, 6, 0.2f, 0f),
      new(new Vector3(lean.X, stalkHeight, lean.Y), capRadius * 0.18f, capRadius * 0.18f, 6, 0.4f, 0f),
    ];
    MeshSculptor.AddLoftedProfile(st, stalkRings, 6, paleStalk, true, basePos, Vector3.Zero, 0.70f, true);

    var capBasePos = basePos + new Vector3(lean.X, stalkHeight - 0.008f, lean.Y);
    ReadOnlySpan<ProfileRing> capRings = [
      new(new Vector3(0f, 0f, 0f), capRadius * 0.62f, capRadius * 0.62f, 8, 0f, 0f),
      new(new Vector3(0f, capHeight * 0.18f, 0f), capRadius, capRadius, 8, 0.15f, 0f),
      new(new Vector3(0f, capHeight * 0.58f, 0f), capRadius * 0.78f, capRadius * 0.78f, 8, 0f, 0f),
      new(new Vector3(0f, capHeight * 0.90f, 0f), capRadius * 0.36f, capRadius * 0.36f, 8, 0.15f, 0f),
      new(new Vector3(0f, capHeight, 0f), capRadius * 0.06f, capRadius * 0.06f, 8, 0f, 0f),
    ];
    ReadOnlySpan<Color> capColors = [capBase.Darkened(0.22f), capBase, capMid, capTop, capTop];
    MeshSculptor.AddLoftedProfileColored(st, capRings, capColors, 8, true, capBasePos, Vector3.Zero, 0.70f, true);

    // Bright glowing spots nestled across the mushroom cap slope.
    var spotR = capRadius * 0.18f;
    for (var i = 0; i < 4; i++) {
      var ang = (i * (Mathf.Tau / 4f)) + 0.42f;
      var dist = capRadius * ((i & 1) == 0 ? 0.56f : 0.42f);
      var sy = capHeight * ((i & 1) == 0 ? 0.62f : 0.78f);
      var sPos = capBasePos + new Vector3(Mathf.Cos(ang) * dist, sy, Mathf.Sin(ang) * dist);
      MeshSculptor.AddFacetedEllipsoid(st, sPos, new Vector3(spotR, spotR * 0.65f, spotR), 5, 3, spotColor, Vector3.Zero, 0.70f, false);
    }
  }

  private static void BuildAlgae(SurfaceTool st) {
    // Swirled emerald-lime organic base mound grounded at Y = 0.
    ReadOnlySpan<ProfileRing> moundRings = [
      new(new Vector3(0f, 0.000f, 0f), 0.285f, 0.285f, 8, 0.0f, 0f),
      new(new Vector3(0f, 0.044f, 0f), 0.252f, 0.246f, 8, 0.24f, 0f),
      new(new Vector3(0f, 0.094f, 0f), 0.182f, 0.178f, 8, 0.48f, 0f),
      new(new Vector3(0f, 0.128f, 0f), 0.092f, 0.092f, 8, 0.72f, 0f),
    ];
    ReadOnlySpan<Color> moundColors = [_algaeDeep, new("#2C8B48"), _algaeBright, new("#76EA4A")];
    MeshSculptor.AddLoftedProfileColored(st, moundRings, moundColors, 8, true, Vector3.Zero, Vector3.Zero, 0.70f, true);

    // Subtle organic rim pods around the swirled base.
    for (var i = 0; i < 4; i++) {
      var ang = (i * (Mathf.Tau / 4f)) + 0.35f;
      var podPos = new Vector3(Mathf.Cos(ang) * 0.215f, 0.042f, Mathf.Sin(ang) * 0.215f);
      MeshSculptor.AddFacetedEllipsoid(st, podPos, new Vector3(0.068f, 0.036f, 0.056f), 6, 3, (i & 1) == 0 ? _algaeDeep : _algaeBright, new Vector3(0f, Mathf.RadToDeg(-ang), 0f), 0.70f, true);
    }

    // 5 curved dark-green kelp fronds fanning outward and upward from the mound.
    var kelpDark = new Color("#195436");
    var kelpMid = new Color("#287A44");
    for (var i = 0; i < 5; i++) {
      var yawDeg = i * 72f + 16f;
      var frondColor = (i & 1) == 0 ? kelpDark : kelpMid;
      var baseOff = RotateY(new Vector3(0.085f, 0.115f, 0f), yawDeg);
      var tipOff = RotateY(new Vector3(0.195f, 0.175f, 0f), yawDeg);
      MeshSculptor.AddBox(st, baseOff, new Vector3(0.125f, 0.016f, 0.046f), frondColor, new Vector3(0f, yawDeg, 28f), 0.70f, true);
      MeshSculptor.AddBox(st, tipOff, new Vector3(0.120f, 0.013f, 0.034f), frondColor.Lightened(0.08f), new Vector3(0f, yawDeg, 12f), 0.70f, true);
    }

    // 3 raised glowing lime-cyan spore bulbs rising on curved stalks.
    var limeCyan = new Color("#6BFFB8");
    ReadOnlySpan<(Vector3 BasePos, float Height, float BulbR, Vector2 Lean, Color GlowColor)> bulbs = [
      (new Vector3(0.00f, 0.105f, -0.02f), 0.165f, 0.062f, new Vector2(0.014f, -0.016f), _sporeLimeGlow),
      (new Vector3(-0.085f, 0.095f, 0.045f), 0.115f, 0.048f, new Vector2(-0.045f, 0.030f), limeCyan),
      (new Vector3(0.080f, 0.090f, 0.050f), 0.095f, 0.042f, new Vector2(0.046f, 0.038f), _sporeLimeGlow),
    ];
    foreach (var bulb in bulbs) {
      ReadOnlySpan<ProfileRing> stalkRings = [
        new(new Vector3(0f, 0f, 0f), 0.020f, 0.020f, 6, 0f, 0f),
        new(new Vector3(bulb.Lean.X * 0.5f, bulb.Height * 0.5f, bulb.Lean.Y * 0.5f), 0.015f, 0.015f, 6, 0.2f, 0f),
        new(new Vector3(bulb.Lean.X, bulb.Height, bulb.Lean.Y), 0.018f, 0.018f, 6, 0.4f, 0f),
      ];
      MeshSculptor.AddLoftedProfile(st, stalkRings, 6, kelpMid, true, bulb.BasePos, Vector3.Zero, 0.70f, true);
      var bulbCenter = bulb.BasePos + new Vector3(bulb.Lean.X, bulb.Height + (bulb.BulbR * 0.6f), bulb.Lean.Y);
      // Dark emerald cup cradling the glowing spore bulb.
      MeshSculptor.AddFrustum(st, bulbCenter - new Vector3(0f, bulb.BulbR * 0.56f, 0f), 6, bulb.BulbR * 0.76f, bulb.BulbR * 0.34f, 0.028f, _algaeDeep, Vector3.Zero, 0.70f, true);
      MeshSculptor.AddFacetedEllipsoid(st, bulbCenter, new Vector3(bulb.BulbR, bulb.BulbR * 1.08f, bulb.BulbR), 7, 4, bulb.GlowColor, Vector3.Zero, 0.70f, false);
    }
  }

  // -------------------------------------------------------------------------
  // Tile Overlays
  // -------------------------------------------------------------------------

  private static void BuildIceOverlay(SurfaceTool st) {
    // Crystalline pale-blue beveled ice sheet grounded at Y = 0.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.018f, 0f), new Vector3(0.96f, 0.036f, 0.96f), 0.010f, _iceSheetBase, Vector3.Zero, 0.25f, true);

    // Subtle lighter frost-white raised polygonal ice plate facets.
    ReadOnlySpan<Vector2> plateA = [
      new(-0.24f, -0.14f),
      new(0.08f, -0.22f),
      new(0.24f, -0.02f),
      new(0.02f, 0.16f),
      new(-0.22f, 0.08f),
    ];
    MeshSculptor.AddExtrudedPolygon(st, plateA, 0.008f, new Vector3(-0.08f, 0.038f, -0.06f), new Vector3(90f, 12f, 0f), _iceSheetFacet, 0.25f, true);

    ReadOnlySpan<Vector2> plateB = [
      new(-0.14f, -0.10f),
      new(0.14f, -0.12f),
      new(0.16f, 0.08f),
      new(-0.06f, 0.12f),
    ];
    MeshSculptor.AddExtrudedPolygon(st, plateB, 0.007f, new Vector3(0.22f, 0.037f, 0.20f), new Vector3(90f, -18f, 0f), _iceSheetFacet, 0.25f, true);

    // Beveled ice-crystal corner flecks.
    ReadOnlySpan<(Vector3 Pos, Vector3 Rot, Color Col)> flecks = [
      (new Vector3(-0.37f, 0.042f, -0.35f), new Vector3(12f, 24f, 8f), _iceCrystalLight),
      (new Vector3(0.36f, 0.040f, -0.36f), new Vector3(-10f, -32f, 14f), _iceSheetFacet),
      (new Vector3(-0.36f, 0.040f, 0.35f), new Vector3(14f, 44f, -10f), _iceCrystalMid),
      (new Vector3(0.35f, 0.042f, 0.34f), new Vector3(-8f, -16f, -12f), _iceSheetFacet),
    ];
    foreach (var fleck in flecks) {
      MeshSculptor.AddBeveledBox(st, fleck.Pos, new Vector3(0.086f, 0.018f, 0.064f), 0.006f, fleck.Col, fleck.Rot, 0.25f, true);
    }
  }

  private static void BuildAlgaeOverlay(SurfaceTool st) {
    // Organic emerald-lime algae mat bridging Water/Ocean tiles.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.014f, 0f), new Vector3(0.93f, 0.028f, 0.93f), 0.008f, _algaeDeep, Vector3.Zero, 0.25f, true);

    // Overlapping organic lime-green floating algae pads.
    ReadOnlySpan<(Vector3 Pos, Vector3 Radii, Color Col)> pads = [
      (new Vector3(-0.20f, 0.030f, -0.18f), new Vector3(0.20f, 0.008f, 0.18f), _algaeBright),
      (new Vector3(0.18f, 0.030f, -0.20f), new Vector3(0.17f, 0.008f, 0.15f), new Color("#2F9C44")),
      (new Vector3(0.02f, 0.032f, 0.02f), new Vector3(0.23f, 0.008f, 0.21f), _algaeBright),
      (new Vector3(-0.22f, 0.030f, 0.22f), new Vector3(0.16f, 0.007f, 0.14f), new Color("#2F9C44")),
      (new Vector3(0.22f, 0.031f, 0.19f), new Vector3(0.18f, 0.008f, 0.17f), _algaeBright),
    ];
    foreach (var pad in pads) {
      MeshSculptor.AddFacetedEllipsoid(st, pad.Pos, pad.Radii, 7, 3, pad.Col, Vector3.Zero, 0.25f, true);
    }

    // Subtle glowing lime spore dots scattered across the floating pads.
    ReadOnlySpan<Vector3> dots = [
      new(-0.26f, 0.038f, -0.14f),
      new(-0.08f, 0.039f, -0.06f),
      new(0.12f, 0.039f, 0.08f),
      new(0.24f, 0.038f, -0.18f),
      new(-0.18f, 0.037f, 0.26f),
      new(0.28f, 0.038f, 0.22f),
    ];
    foreach (var dot in dots) {
      MeshSculptor.AddFacetedEllipsoid(st, dot, new Vector3(0.024f, 0.008f, 0.024f), 5, 3, _sporeLimeGlow, Vector3.Zero, 0.25f, false);
    }
  }

  private static void BuildFloodedOverlay(SurfaceTool st) {
    // Crisp shallow-turquoise water film keeping terrain and props completely readable.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.007f, 0f), new Vector3(0.95f, 0.014f, 0.95f), 0.004f, _floodTeal, Vector3.Zero, 0.25f, false);

    // Two subtle pale-cyan shimmer ripple bars angled gently across the sheen.
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.16f, 0.0155f, -0.22f), new Vector3(0.32f, 0.004f, 0.038f), 0.001f, _floodShimmer, new Vector3(0f, -18f, 0f), 0.25f, false);
    MeshSculptor.AddBeveledBox(st, new Vector3(0.18f, 0.0155f, 0.24f), new Vector3(0.28f, 0.004f, 0.034f), 0.001f, _floodShimmer, new Vector3(0f, -18f, 0f), 0.25f, false);
  }

  private static void BuildSporesOverlay(SurfaceTool st) {
    // 5 tiny scattered glowing violet-purple & lime spore clusters around tile edges, keeping center clear for units.
    ReadOnlySpan<(Vector3 Pos, float Scale, Color CapGlow)> clusters = [
      (new Vector3(-0.34f, 0f, -0.32f), 1.00f, _sporeMagentaGlow),
      (new Vector3(0.33f, 0f, -0.30f), 0.88f, _sporeLimeGlow),
      (new Vector3(-0.35f, 0f, 0.30f), 0.84f, _sporeLimeGlow),
      (new Vector3(0.34f, 0f, 0.32f), 0.96f, _sporeMagentaGlow),
      (new Vector3(0.02f, 0f, -0.37f), 0.78f, _sporeMagentaGlow),
    ];
    foreach (var cluster in clusters) {
      var s = cluster.Scale;
      // Dark-violet fungal puff base grounded at Y = 0.
      MeshSculptor.AddFacetedEllipsoid(st, cluster.Pos + new Vector3(0f, 0.018f * s, 0f), new Vector3(0.072f, 0.026f, 0.068f) * s, 6, 3, _sporePurpleDark, Vector3.Zero, 0.25f, true);
      // Primary glowing spore cap.
      MeshSculptor.AddFacetedEllipsoid(st, cluster.Pos + new Vector3(0.012f * s, 0.044f * s, -0.008f * s), new Vector3(0.038f, 0.022f, 0.036f) * s, 6, 3, cluster.CapGlow, Vector3.Zero, 0.25f, false);
      // Secondary tiny accent spore dot.
      var altGlow = cluster.CapGlow == _sporeMagentaGlow ? _sporeLimeGlow : _sporeMagentaGlow;
      MeshSculptor.AddFacetedEllipsoid(st, cluster.Pos + new Vector3(-0.034f * s, 0.032f * s, 0.024f * s), new Vector3(0.022f, 0.016f, 0.022f) * s, 5, 3, altGlow, Vector3.Zero, 0.25f, false);
    }
  }

  // -------------------------------------------------------------------------
  // Asymmetric Craggy Mountains
  // -------------------------------------------------------------------------

  private static (Color Rock, Color DarkRock, Color Cap, float SnowLine) MountainPalette(TribeType biome) {
    return biome switch {
      TribeType.Oumaji or TribeType.Zebasi => (new Color("#C87A4E"), new Color("#8C4B2C"), new Color("#E8BE8A"), 0.72f),
      TribeType.Vengir => (new Color("#433E46"), new Color("#28242C"), new Color("#5E5560"), 0.76f),
      TribeType.Elyrion => (new Color("#8E83A6"), new Color("#5D5373"), new Color("#F1EAF8"), 0.60f),
      TribeType.AiMo => (new Color("#859994"), new Color("#556662"), new Color("#F4F7F6"), 0.58f),
      TribeType.Polaris => (new Color("#88BED6"), new Color("#5282A0"), new Color("#F4FCFF"), 0.48f),
      TribeType.Aquarion => (new Color("#5E949E"), new Color("#3B6470"), new Color("#D8F0F2"), 0.68f),
      TribeType.Cymanti => (new Color("#4A5844"), new Color("#2D362A"), new Color("#7FA852"), 0.70f),
      _ => (new Color("#8E98A2"), new Color("#5A636E"), _snowWhite, 0.60f),
    };
  }

  private static void BuildMountain(SurfaceTool st, TribeType biome, int variant, bool occupied) {
    var (rock, darkRock, cap, snowLine) = MountainPalette(biome);
    var seed = ((int)biome * 31) + (variant * 13) + 7;

    if (occupied) {
      // Natural stepped craggy rocky cliff terrace centered at (0, 0, +0.10f) with flat top at EXACTLY Y = 0.34f!
      var terraceCenter = new Vector3(0f, 0f, 0.10f);
      var terraceRings = new[] {
        new ProfileRing(new Vector3(0f, 0.00f, 0f), 0.345f, 0.315f, 8, Mathf.DegToRad(18f), 0f),
        new ProfileRing(new Vector3(0f, 0.16f, 0f), 0.295f, 0.268f, 8, Mathf.DegToRad(26f), 0.01f),
        new ProfileRing(new Vector3(0f, MOUNTAIN_LEDGE_HEIGHT, 0f), 0.235f, 0.220f, 8, Mathf.DegToRad(22f), 0f),
      };
      var terraceColors = new[] { darkRock, rock.Darkened(0.08f), rock.Lightened(0.08f) };
      MeshSculptor.AddLoftedProfileColored(st, terraceRings, terraceColors, 8, true, terraceCenter, Vector3.Zero, 0.72f, true);

      // Broad natural crag buttress stones ringing the lower slope strictly BELOW Y = 0.32f.
      for (var i = 0; i < 5; i++) {
        var ang = (i / 5f) * Mathf.Tau + (variant * 0.45f);
        var dist = 0.25f;
        var bH = 0.14f + (HashFloat(seed, i) * 0.11f);
        var bPos = terraceCenter + new Vector3(Mathf.Cos(ang) * dist, bH * 0.46f, Mathf.Sin(ang) * dist);
        MeshSculptor.AddBeveledBox(
          st,
          bPos,
          new Vector3(0.13f, bH, 0.11f),
          0.018f,
          (i & 1) == 0 ? darkRock : rock,
          new Vector3(HashRange(seed, i + 20, -10f, 10f), Mathf.RadToDeg(-ang), HashRange(seed, i + 40, -10f, 10f)),
          0.72f,
          true);
      }

      // Asymmetric snow-capped craggy summit rising cleanly behind at (-0.15, 0, -0.20).
      MeshSculptor.AddCraggyPeak(
        st,
        new Vector3(-0.15f, 0f, -0.20f),
        0.22f,
        0.54f,
        (uint)(seed + 5),
        rock,
        darkRock,
        cap,
        snowLine,
        0.75f);

      if (biome == TribeType.Vengir) {
        // Subtle glowing magma cleft accent on volcanic rock flank.
        MeshSculptor.AddBox(st, new Vector3(-0.12f, 0.20f, -0.05f), new Vector3(0.022f, 0.14f, 0.018f), new Color("#FF5A1F"), new Vector3(12f, 20f, -18f), 0.70f, false);
      }
      return;
    }

    // Bold central asymmetric craggy peak.
    var mainX = HashRange(seed, 1, -0.03f, 0.03f);
    var mainZ = HashRange(seed, 2, -0.05f, 0.01f);
    var mainH = 0.60f + HashRange(seed, 3, -0.04f, 0.06f);
    MeshSculptor.AddCraggyPeak(
      st,
      new Vector3(mainX, 0f, mainZ),
      0.355f,
      mainH,
      (uint)seed,
      rock,
      darkRock,
      cap,
      snowLine,
      0.75f);

    // Dramatic offset secondary rocky sub-ridge.
    var ridgeAngle = (variant * 2.1f) + 0.55f;
    var ridgePos = new Vector3(Mathf.Cos(ridgeAngle) * 0.20f, 0f, Mathf.Sin(ridgeAngle) * 0.18f);
    MeshSculptor.AddCraggyPeak(
      st,
      ridgePos,
      0.215f,
      0.36f + HashRange(seed, 4, -0.03f, 0.05f),
      (uint)(seed + 19),
      rock.Darkened(0.06f),
      darkRock,
      cap,
      Math.Min(0.88f, snowLine + 0.12f),
      0.75f);

    // Grounded low rocky apron boulders around base.
    for (var i = 0; i < 3; i++) {
      var ba = ridgeAngle + 1.8f + (i * 1.45f);
      var bPos = new Vector3(Mathf.Cos(ba) * 0.28f, 0.055f, Mathf.Sin(ba) * 0.26f);
      MeshSculptor.AddBeveledBox(
        st,
        bPos,
        new Vector3(0.14f, 0.11f, 0.12f),
        0.020f,
        (i & 1) == 0 ? darkRock : rock.Darkened(0.10f),
        new Vector3(HashRange(seed, i + 50, -12f, 12f), Mathf.RadToDeg(-ba), HashRange(seed, i + 60, -12f, 12f)),
        0.72f,
        true);
    }

    if (biome == TribeType.Vengir) {
      // Glowing volcanic magma cleft veins.
      MeshSculptor.AddBox(st, new Vector3(mainX + 0.08f, 0.22f, mainZ + 0.16f), new Vector3(0.026f, 0.18f, 0.022f), new Color("#FF5A1F"), new Vector3(-22f, 18f, 14f), 0.70f, false);
      MeshSculptor.AddBox(st, new Vector3(mainX - 0.10f, 0.14f, mainZ + 0.18f), new Vector3(0.018f, 0.11f, 0.018f), _emberOrange, new Vector3(-26f, -20f, -18f), 0.70f, false);
    }
  }

  // -------------------------------------------------------------------------
  // Biome Tree Clusters
  // -------------------------------------------------------------------------

  private static void BuildTreeCluster(SurfaceTool st, TribeType biome, int variant, bool hasBuilding, bool occupied) {
    var seed = ((int)biome * 53) + (variant * 19) + (hasBuilding ? 7 : 0);
    var slots = hasBuilding ? _forestSlotsWithBuilding : _forestSlotsOpen;
    var occFactor = occupied ? OCCUPIED_TREE_SCALE : 1.0f;

    for (var i = 0; i < slots.Length; i++) {
      var slot = slots[i];
      var jitter = new Vector3(HashRange(seed, i * 7, -0.016f, 0.016f), 0f, HashRange(seed, i * 7 + 1, -0.016f, 0.016f));
      var scale = HashRange(seed, i * 7 + 2, 0.80f, 1.04f) * occFactor;
      var yawDeg = HashRange(seed, i * 7 + 3, 0f, 360f);
      BuildSingleBiomeTree(st, biome, slot + jitter, scale, yawDeg, i + variant);
    }

    // Tiny 4th corner sapling when open and unoccupied.
    if (!hasBuilding && !occupied) {
      var yaw = HashRange(seed, 99, 0f, 360f);
      BuildSingleBiomeTree(st, biome, _forestSaplingSlot, 0.56f, yaw, 3 + variant);
    }
  }

  private static void BuildSingleBiomeTree(
    SurfaceTool st,
    TribeType biome,
    Vector3 basePos,
    float scale,
    float yawDeg,
    int index) {
    var rot = new Vector3(0f, yawDeg, 0f);
    switch (biome) {
      case TribeType.Bardur: {
        // Rich dark-pine tiered snow-dusted spruce.
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.08f * scale, 0f), 5, 0.028f * scale, 0.044f * scale, 0.16f * scale, _oakDark, rot, 0.70f, true);
        var darkPine = new Color("#214738");
        var midPine = new Color("#2E604B");
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.21f * scale, 0f), 6, 0.175f * scale, 0.22f * scale, darkPine, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.31f * scale, 0f), 6, 0.140f * scale, 0.19f * scale, midPine, new Vector3(0f, yawDeg + 30f, 0f), 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.405f * scale, 0f), 6, 0.100f * scale, 0.16f * scale, _snowWhite, rot, 0.70f, true);
        break;
      }

      case TribeType.Imperius: {
        if ((index & 1) == 0) {
          // Slender tall Mediterranean cypress spire.
          MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.06f * scale, 0f), 5, 0.024f * scale, 0.036f * scale, 0.12f * scale, _oakDark, rot, 0.70f, true);
          var rings = new[] {
            new ProfileRing(new Vector3(0f, 0.09f * scale, 0f), 0.056f * scale, 0.056f * scale, 7, 0f, 0f),
            new ProfileRing(new Vector3(0f, 0.22f * scale, 0f), 0.092f * scale, 0.092f * scale, 7, 0.2f, 0f),
            new ProfileRing(new Vector3(0f, 0.39f * scale, 0f), 0.062f * scale, 0.062f * scale, 7, 0.4f, 0f),
            new ProfileRing(new Vector3(0f, 0.50f * scale, 0f), 0.012f * scale, 0.012f * scale, 7, 0f, 0f),
          };
          var colors = new[] { new Color("#2D5828"), new Color("#3B6F32"), new Color("#4B843C"), new Color("#5B9446") };
          MeshSculptor.AddLoftedProfileColored(st, rings, colors, 7, true, basePos, rot, 0.70f, true);
        } else {
          // Bushy silver-olive tree.
          MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.10f * scale, 0f), 5, 0.030f * scale, 0.048f * scale, 0.20f * scale, _oakMid, new Vector3(4f, yawDeg, -3f), 0.70f, true);
          MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.27f * scale, 0f), new Vector3(0.145f, 0.105f, 0.135f) * scale, 7, 4, new Color("#6E8B4B"), rot, 0.70f, true);
          MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(0.06f, 0.31f, 0.03f) * scale, yawDeg), new Vector3(0.095f, 0.075f, 0.090f) * scale, 6, 3, new Color("#88A462"), rot, 0.70f, true);
        }
        break;
      }

      case TribeType.Oumaji:
      case TribeType.Zebasi: {
        if ((index & 1) == 0) {
          // Wide flat-top savanna acacia.
          var trunkColor = new Color("#6F4E31");
          MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.11f * scale, 0f), 5, 0.026f * scale, 0.042f * scale, 0.22f * scale, trunkColor, new Vector3(4f, yawDeg, 5f), 0.70f, true);
          MeshSculptor.AddFrustum(st, basePos + RotateY(new Vector3(0.035f, 0.21f, 0f) * scale, yawDeg), 4, 0.016f * scale, 0.024f * scale, 0.10f * scale, trunkColor, new Vector3(0f, yawDeg, -26f), 0.70f, true);
          MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.275f * scale, 0f), new Vector3(0.195f, 0.056f, 0.165f) * scale, 7, 3, new Color("#6E8E32"), rot, 0.70f, true);
          MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(0.05f, 0.305f, 0.02f) * scale, yawDeg), new Vector3(0.125f, 0.040f, 0.115f) * scale, 6, 3, new Color("#8EAD42"), rot, 0.70f, true);
        } else {
          // Chunky swollen-trunk baobab.
          var baobabRings = new[] {
            new ProfileRing(new Vector3(0f, 0f, 0f), 0.068f * scale, 0.068f * scale, 6, 0f, 0f),
            new ProfileRing(new Vector3(0f, 0.12f * scale, 0f), 0.080f * scale, 0.076f * scale, 6, 0.15f, 0f),
            new ProfileRing(new Vector3(0f, 0.24f * scale, 0f), 0.048f * scale, 0.048f * scale, 6, 0.3f, 0f),
          };
          MeshSculptor.AddLoftedProfile(st, baobabRings, 6, new Color("#9E7A56"), true, basePos, rot, 0.70f, true);
          MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.28f * scale, 0f), new Vector3(0.15f, 0.068f, 0.13f) * scale, 7, 3, new Color("#5E8232"), rot, 0.70f, true);
        }
        break;
      }

      case TribeType.Kickoo: {
        // Leaning curved palm trunk + 5 fanned emerald palm fronds + coconuts.
        var palmRings = new[] {
          new ProfileRing(new Vector3(0f, 0.00f, 0f), 0.044f * scale, 0.044f * scale, 6, 0f, 0f),
          new ProfileRing(new Vector3(0.020f * scale, 0.09f * scale, 0f), 0.036f * scale, 0.036f * scale, 6, 0.2f, 0f),
          new ProfileRing(new Vector3(0.052f * scale, 0.19f * scale, 0f), 0.030f * scale, 0.030f * scale, 6, 0.4f, 0f),
          new ProfileRing(new Vector3(0.082f * scale, 0.29f * scale, 0f), 0.024f * scale, 0.024f * scale, 6, 0.6f, 0f),
        };
        MeshSculptor.AddLoftedProfile(st, palmRings, 6, new Color("#A67D4F"), true, basePos, rot, 0.70f, true);
        var crownCenter = basePos + RotateY(new Vector3(0.082f, 0.295f, 0f) * scale, yawDeg);
        // 5 fanned arching emerald palm fronds.
        for (var f = 0; f < 5; f++) {
          var fDeg = yawDeg + (f * 72f);
          var frondOff = RotateY(new Vector3(0.095f * scale, -0.014f * scale, 0f), fDeg);
          MeshSculptor.AddBox(
            st,
            crownCenter + frondOff,
            new Vector3(0.185f * scale, 0.014f * scale, 0.058f * scale),
            (f & 1) == 0 ? new Color("#2E9A4E") : new Color("#43B35E"),
            new Vector3(0f, fDeg, -20f),
            0.70f,
            true);
        }
        // Tiny brown coconuts beneath crown.
        for (var c = 0; c < 3; c++) {
          var cDeg = yawDeg + (c * 120f);
          var cPos = crownCenter + RotateY(new Vector3(0.028f * scale, -0.026f * scale, 0f), cDeg);
          MeshSculptor.AddFacetedEllipsoid(st, cPos, new Vector3(0.022f, 0.022f, 0.022f) * scale, 5, 3, new Color("#5E3D22"), Vector3.Zero, 0.70f, true);
        }
        break;
      }

      case TribeType.Elyrion: {
        // Pale silvery curved trunk + pastel pink/lavender/magenta blossom clouds.
        var elyrionRings = new[] {
          new ProfileRing(new Vector3(0f, 0f, 0f), 0.042f * scale, 0.042f * scale, 6, 0f, 0f),
          new ProfileRing(new Vector3(0.022f * scale, 0.13f * scale, 0f), 0.032f * scale, 0.032f * scale, 6, 0.3f, 0f),
          new ProfileRing(new Vector3(-0.010f * scale, 0.24f * scale, 0f), 0.024f * scale, 0.024f * scale, 6, 0.6f, 0f),
        };
        MeshSculptor.AddLoftedProfile(st, elyrionRings, 6, new Color("#D4CDE0"), true, basePos, rot, 0.70f, true);
        var c1 = (index & 1) == 0 ? new Color("#F5A6D9") : new Color("#CFA6F2");
        var c2 = (index & 1) == 0 ? new Color("#F8CEE8") : new Color("#E6CCF8");
        var c3 = new Color("#D96ED0");
        MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.285f * scale, 0f), new Vector3(0.145f, 0.105f, 0.135f) * scale, 7, 4, c1, rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(0.07f, 0.32f, 0.04f) * scale, yawDeg), new Vector3(0.092f, 0.076f, 0.088f) * scale, 6, 3, c2, rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(-0.07f, 0.26f, -0.04f) * scale, yawDeg), new Vector3(0.086f, 0.068f, 0.080f) * scale, 6, 3, c3, rot, 0.70f, true);
        break;
      }

      case TribeType.Vengir: {
        // Gnarled dark charcoal jagged thorny deadwood/ash pine.
        var bark = new Color("#363036");
        var ash = new Color("#50464E");
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.12f * scale, 0f), 5, 0.026f * scale, 0.050f * scale, 0.24f * scale, bark, new Vector3(6f, yawDeg, -8f), 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.26f * scale, 0f), 5, 0.135f * scale, 0.22f * scale, ash, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.38f * scale, 0f), 5, 0.082f * scale, 0.17f * scale, bark, new Vector3(0f, yawDeg + 36f, 6f), 0.70f, true);
        // Jagged thorn branches.
        MeshSculptor.AddPyramid(st, basePos + RotateY(new Vector3(0.072f, 0.18f, 0f) * scale, yawDeg), 4, 0.018f * scale, 0.095f * scale, bark, new Vector3(0f, yawDeg, -56f), 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + RotateY(new Vector3(-0.068f, 0.22f, 0.02f) * scale, yawDeg), 4, 0.016f * scale, 0.085f * scale, bark, new Vector3(0f, yawDeg, 58f), 0.70f, true);
        break;
      }

      case TribeType.XinXi: {
        // Dark sinuous trunk + vibrant pink cherry blossom canopies.
        var cherryRings = new[] {
          new ProfileRing(new Vector3(0f, 0f, 0f), 0.044f * scale, 0.044f * scale, 5, 0f, 0f),
          new ProfileRing(new Vector3(-0.024f * scale, 0.12f * scale, 0f), 0.032f * scale, 0.032f * scale, 5, 0.2f, 0f),
          new ProfileRing(new Vector3(0.018f * scale, 0.24f * scale, 0f), 0.024f * scale, 0.024f * scale, 5, 0.4f, 0f),
        };
        MeshSculptor.AddLoftedProfile(st, cherryRings, 5, new Color("#4A3431"), true, basePos, rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.29f * scale, 0f), new Vector3(0.155f, 0.092f, 0.145f) * scale, 7, 4, new Color("#F48FB1"), rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(0.08f, 0.33f, 0.03f) * scale, yawDeg), new Vector3(0.095f, 0.068f, 0.090f) * scale, 6, 3, new Color("#FBC2D4"), rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(-0.07f, 0.26f, -0.04f) * scale, yawDeg), new Vector3(0.088f, 0.062f, 0.085f) * scale, 6, 3, new Color("#DF6794"), rot, 0.70f, true);
        break;
      }

      case TribeType.Hoodrick: {
        // Sturdy oak trunk + rich autumn burnt-orange & golden-amber oak crowns.
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.105f * scale, 0f), 6, 0.036f * scale, 0.056f * scale, 0.21f * scale, new Color("#6B472B"), rot, 0.70f, true);
        var cMain = (index & 1) == 0 ? new Color("#C85A26") : new Color("#DA8A2A");
        var cTop = (index & 1) == 0 ? new Color("#EB9E38") : new Color("#C44722");
        var cShade = new Color("#8F361D");
        MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.27f * scale, 0f), new Vector3(0.155f, 0.120f, 0.145f) * scale, 7, 4, cMain, rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(0.068f, 0.32f, 0.042f) * scale, yawDeg), new Vector3(0.098f, 0.082f, 0.092f) * scale, 6, 3, cTop, rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(-0.072f, 0.24f, -0.042f) * scale, yawDeg), new Vector3(0.090f, 0.072f, 0.085f) * scale, 6, 3, cShade, rot, 0.70f, true);
        break;
      }

      case TribeType.AiMo: {
        // Misty jade highland cedars (layered wide flat horizontal boughs).
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.12f * scale, 0f), 5, 0.026f * scale, 0.044f * scale, 0.24f * scale, _oakDark, rot, 0.70f, true);
        var jadeDark = new Color("#3B6961");
        var jadeMid = new Color("#4F847B");
        var jadeLight = new Color("#6CA397");
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.175f * scale, 0f), 7, 0.115f * scale, 0.180f * scale, 0.082f * scale, jadeDark, rot, 0.70f, true);
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.275f * scale, 0f), 7, 0.086f * scale, 0.148f * scale, 0.082f * scale, jadeMid, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.375f * scale, 0f), 7, 0.105f * scale, 0.115f * scale, jadeLight, rot, 0.70f, true);
        break;
      }

      case TribeType.Quetzali: {
        // Lush emerald jungle canopy.
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.12f * scale, 0f), 5, 0.034f * scale, 0.052f * scale, 0.24f * scale, new Color("#5B3F28"), rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.285f * scale, 0f), new Vector3(0.165f, 0.112f, 0.155f) * scale, 7, 4, new Color("#1E6B40"), rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(0.075f, 0.33f, 0.035f) * scale, yawDeg), new Vector3(0.105f, 0.076f, 0.098f) * scale, 6, 3, new Color("#339857"), rot, 0.70f, true);
        MeshSculptor.AddFacetedEllipsoid(st, basePos + RotateY(new Vector3(-0.075f, 0.26f, -0.04f) * scale, yawDeg), new Vector3(0.092f, 0.068f, 0.092f) * scale, 6, 3, new Color("#298249"), rot, 0.70f, true);
        break;
      }

      case TribeType.Polaris: {
        // Heavy frost-laden glacier spruce with crystalline cyan-white snowy tiers.
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.08f * scale, 0f), 5, 0.028f * scale, 0.044f * scale, 0.16f * scale, _frostStoneDark, rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.20f * scale, 0f), 6, 0.180f * scale, 0.21f * scale, new Color("#2C637C"), rot, 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.295f * scale, 0f), 6, 0.145f * scale, 0.18f * scale, new Color("#5BA4BF"), new Vector3(0f, yawDeg + 30f, 0f), 0.70f, true);
        MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.395f * scale, 0f), 6, 0.106f * scale, 0.16f * scale, new Color("#F4FCFF"), rot, 0.70f, true);
        if ((index & 1) == 0) {
          MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.485f * scale, 0f), 4, 0.024f * scale, 0.065f * scale, _iceGlowCyan, rot, 0.70f, false);
        }
        break;
      }

      case TribeType.Aquarion: {
        // Graceful swaying coral-and-kelp trees with pale sand-coral trunks and turquoise/coral fan fronds.
        ReadOnlySpan<ProfileRing> trunkRings = [
          new(new Vector3(0f, 0f, 0f), 0.040f * scale, 0.040f * scale, 6, 0f, 0f),
          new(new Vector3(0.024f * scale, 0.11f * scale, 0f), 0.030f * scale, 0.030f * scale, 6, 0.25f, 0f),
          new(new Vector3(-0.012f * scale, 0.22f * scale, 0f), 0.024f * scale, 0.024f * scale, 6, 0.50f, 0f),
        ];
        MeshSculptor.AddLoftedProfile(st, trunkRings, 6, new Color("#DFD3BE"), true, basePos, rot, 0.70f, true);
        var crownCenter = basePos + RotateY(new Vector3(-0.012f, 0.23f, 0f) * scale, yawDeg);
        if ((index & 1) == 0) {
          // Coral fan canopy alternating turquoise and vibrant coral-pink.
          MeshSculptor.AddFacetedEllipsoid(st, crownCenter + new Vector3(0f, 0.065f * scale, 0f), new Vector3(0.145f, 0.088f, 0.082f) * scale, 7, 3, new Color("#26B8B8"), rot, 0.70f, true);
          MeshSculptor.AddFacetedEllipsoid(st, crownCenter + RotateY(new Vector3(0.085f, 0.10f, 0.02f) * scale, yawDeg), new Vector3(0.086f, 0.068f, 0.056f) * scale, 6, 3, _coralPink, rot, 0.70f, true);
          MeshSculptor.AddFacetedEllipsoid(st, crownCenter + RotateY(new Vector3(-0.080f, 0.075f, -0.02f) * scale, yawDeg), new Vector3(0.080f, 0.062f, 0.052f) * scale, 6, 3, _coralOrange, rot, 0.70f, true);
        } else {
          // Swaying sea-kelp fan fronds radiating upward.
          for (var f = 0; f < 4; f++) {
            var fDeg = yawDeg + (f * 90f) + 20f;
            var frondOff = RotateY(new Vector3(0.078f * scale, 0.070f * scale, 0f), fDeg);
            var frondCol = (f & 1) == 0 ? new Color("#20A8A0") : new Color("#4ED4C8");
            MeshSculptor.AddBox(st, crownCenter + frondOff, new Vector3(0.150f * scale, 0.018f * scale, 0.056f * scale), frondCol, new Vector3(0f, fDeg, 42f), 0.70f, true);
          }
          MeshSculptor.AddFacetedEllipsoid(st, crownCenter + new Vector3(0f, 0.02f * scale, 0f), new Vector3(0.044f, 0.040f, 0.044f) * scale, 6, 3, _coralPink, rot, 0.70f, true);
        }
        break;
      }

      case TribeType.Cymanti: {
        // Giant glowing spore-mushroom tree with curved dark stalk and wide spotted canopy.
        var capBase = (index & 1) == 0 ? _sporePurpleDark : _algaeDeep;
        var capMid = (index & 1) == 0 ? _sporePurpleMid : new Color("#389E4A");
        var capTop = (index & 1) == 0 ? _sporeMagentaGlow : _algaeBright;
        ReadOnlySpan<ProfileRing> stalkRings = [
          new(new Vector3(0f, 0f, 0f), 0.052f * scale, 0.052f * scale, 6, 0f, 0f),
          new(new Vector3(0.028f * scale, 0.13f * scale, 0f), 0.036f * scale, 0.036f * scale, 6, 0.25f, 0f),
          new(new Vector3(0.008f * scale, 0.26f * scale, 0f), 0.028f * scale, 0.028f * scale, 6, 0.50f, 0f),
        ];
        MeshSculptor.AddLoftedProfile(st, stalkRings, 6, _chitinDark, true, basePos, rot, 0.70f, true);
        var capPos = basePos + RotateY(new Vector3(0.008f, 0.245f, 0f) * scale, yawDeg);
        ReadOnlySpan<ProfileRing> capRings = [
          new(new Vector3(0f, 0f, 0f), 0.115f * scale, 0.115f * scale, 8, 0f, 0f),
          new(new Vector3(0f, 0.028f * scale, 0f), 0.185f * scale, 0.185f * scale, 8, 0.18f, 0f),
          new(new Vector3(0f, 0.088f * scale, 0f), 0.140f * scale, 0.140f * scale, 8, 0f, 0f),
          new(new Vector3(0f, 0.136f * scale, 0f), 0.058f * scale, 0.058f * scale, 8, 0.18f, 0f),
          new(new Vector3(0f, 0.152f * scale, 0f), 0.012f * scale, 0.012f * scale, 8, 0f, 0f),
        ];
        ReadOnlySpan<Color> capColors = [capBase.Darkened(0.20f), capBase, capMid, capTop, capTop];
        MeshSculptor.AddLoftedProfileColored(st, capRings, capColors, 8, true, capPos, rot, 0.70f, true);
        // 4 glowing lime spots on the mushroom tree canopy.
        for (var s = 0; s < 4; s++) {
          var sAng = yawDeg + (s * 90f) + 25f;
          var rad = ((s & 1) == 0 ? 0.110f : 0.080f) * scale;
          var sy = ((s & 1) == 0 ? 0.092f : 0.122f) * scale;
          var spotOff = RotateY(new Vector3(rad, sy, 0f), sAng);
          MeshSculptor.AddFacetedEllipsoid(st, capPos + spotOff, new Vector3(0.030f, 0.018f, 0.030f) * scale, 5, 3, _sporeLimeGlow, Vector3.Zero, 0.70f, false);
        }
        break;
      }

      default: {
        // Yadakk warm cypress-pine mix.
        MeshSculptor.AddFrustum(st, basePos + new Vector3(0f, 0.09f * scale, 0f), 5, 0.028f * scale, 0.044f * scale, 0.18f * scale, _oakDark, rot, 0.70f, true);
        if ((index & 1) == 0) {
          MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.21f * scale, 0f), 6, 0.160f * scale, 0.21f * scale, new Color("#4F6E30"), rot, 0.70f, true);
          MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.31f * scale, 0f), 6, 0.125f * scale, 0.18f * scale, new Color("#6B8B3F"), rot, 0.70f, true);
          MeshSculptor.AddPyramid(st, basePos + new Vector3(0f, 0.40f * scale, 0f), 6, 0.088f * scale, 0.14f * scale, new Color("#88A652"), rot, 0.70f, true);
        } else {
          MeshSculptor.AddFacetedEllipsoid(st, basePos + new Vector3(0f, 0.29f * scale, 0f), new Vector3(0.115f, 0.175f, 0.115f) * scale, 7, 4, new Color("#5E7D38"), rot, 0.70f, true);
        }
        break;
      }
    }
  }

  // -------------------------------------------------------------------------
  // Biome Animals (compact <= 0.24 extent, grounded at Y = 0)
  // -------------------------------------------------------------------------

  private static void BuildBear(SurfaceTool st) {
    var furDark = new Color("#4B3322");
    var furMid = new Color("#684830");
    var snout = new Color("#A68262");

    // 4 sturdy legs grounded at Y = 0.
    foreach (var lx in new[] { -0.044f, 0.044f }) {
      foreach (var lz in new[] { -0.048f, 0.048f }) {
        MeshSculptor.AddBeveledBox(st, new Vector3(lx, 0.036f, lz), new Vector3(0.038f, 0.072f, 0.038f), 0.008f, furDark, Vector3.Zero, 0.70f, true);
      }
    }
    // Broad arched body.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.100f, 0f), new Vector3(0.078f, 0.068f, 0.098f), 7, 4, furMid, Vector3.Zero, 0.70f, true);
    // Stubby tail.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.104f, -0.098f), new Vector3(0.024f, 0.024f, 0.024f), 5, 3, furDark, Vector3.Zero, 0.70f, true);
    // Chunky head & short snout.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.132f, 0.092f), new Vector3(0.056f, 0.052f, 0.056f), 6, 4, furMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.118f, 0.140f), new Vector3(0.044f, 0.034f, 0.036f), snout, Vector3.Zero, 0.70f, true);
    // Big round ears.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(-0.040f, 0.178f, 0.088f), new Vector3(0.020f, 0.020f, 0.016f), 5, 3, furDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0.040f, 0.178f, 0.088f), new Vector3(0.020f, 0.020f, 0.016f), 5, 3, furDark, Vector3.Zero, 0.70f, true);
  }

  private static void BuildUnicorn(SurfaceTool st) {
    var pearlWhite = new Color("#F6F4FA");
    var lavender = new Color("#C8A2F0");

    // 4 slender legs.
    foreach (var lx in new[] { -0.028f, 0.028f }) {
      foreach (var lz in new[] { -0.054f, 0.046f }) {
        MeshSculptor.AddFrustum(st, new Vector3(lx, 0.042f, lz), 5, 0.010f, 0.012f, 0.084f, pearlWhite, Vector3.Zero, 0.70f, true);
      }
    }
    // Graceful body.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.104f, -0.004f), new Vector3(0.044f, 0.042f, 0.086f), 7, 4, pearlWhite, Vector3.Zero, 0.70f, true);
    // Arched neck & head.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.156f, 0.054f), new Vector3(0.036f, 0.086f, 0.040f), pearlWhite, new Vector3(24f, 0f, 0f), 0.70f, true);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.194f, 0.094f), new Vector3(0.038f, 0.038f, 0.068f), 0.008f, pearlWhite, new Vector3(14f, 0f, 0f), 0.70f, true);
    // Gleaming golden spiral horn.
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.236f, 0.128f), 5, 0.010f, 0.082f, _gold, new Vector3(38f, 0f, 0f), 0.70f, true);
    // Flowing pastel lavender mane & tail.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.172f, 0.034f), new Vector3(0.020f, 0.072f, 0.030f), lavender, new Vector3(22f, 0f, 0f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.102f, -0.098f), new Vector3(0.022f, 0.074f, 0.028f), lavender, new Vector3(-28f, 0f, 0f), 0.70f, true);
  }

  private static void BuildBoar(SurfaceTool st) {
    var hideDark = new Color("#3B343B");
    var bristle = new Color("#262026");
    var snout = new Color("#9C7B7E");
    var ivory = new Color("#F2ECE0");

    // 4 stout legs.
    foreach (var lx in new[] { -0.036f, 0.036f }) {
      foreach (var lz in new[] { -0.044f, 0.040f }) {
        MeshSculptor.AddFrustum(st, new Vector3(lx, 0.024f, lz), 5, 0.014f, 0.016f, 0.048f, bristle, Vector3.Zero, 0.70f, true);
      }
    }
    // Stocky hunched body + bristle ridge.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.080f, 0f), new Vector3(0.064f, 0.056f, 0.092f), 7, 4, hideDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.132f, 0.012f), new Vector3(0.024f, 0.026f, 0.125f), bristle, new Vector3(-8f, 0f, 0f), 0.70f, true);
    // Flat snout.
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.076f, 0.102f), 6, 0.028f, 0.034f, 0.034f, snout, new Vector3(90f, 0f, 0f), 0.70f, true);
    // Twin curved ivory tusks.
    MeshSculptor.AddPyramid(st, new Vector3(-0.032f, 0.084f, 0.118f), 4, 0.008f, 0.044f, ivory, new Vector3(24f, -12f, 34f), 0.70f, true);
    MeshSculptor.AddPyramid(st, new Vector3(0.032f, 0.084f, 0.118f), 4, 0.008f, 0.044f, ivory, new Vector3(24f, 12f, -34f), 0.70f, true);
  }

  private static void BuildStag(SurfaceTool st) {
    var coat = new Color("#B98656");
    var coatDark = new Color("#7D5636");
    var antler = new Color("#EDE4D0");

    // 4 slender legs with dark hooves.
    foreach (var lx in new[] { -0.026f, 0.026f }) {
      foreach (var lz in new[] { -0.052f, 0.046f }) {
        MeshSculptor.AddFrustum(st, new Vector3(lx, 0.046f, lz), 5, 0.010f, 0.011f, 0.092f, coatDark, Vector3.Zero, 0.70f, true);
      }
    }
    // Lofted warm-tan body.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.106f, -0.002f), new Vector3(0.042f, 0.040f, 0.084f), 7, 4, coat, Vector3.Zero, 0.70f, true);
    // Fluffy white tail.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.112f, -0.090f), new Vector3(0.018f, 0.018f, 0.020f), 5, 3, _snowWhite, Vector3.Zero, 0.70f, true);
    // Proud upright neck & head.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.158f, 0.052f), new Vector3(0.032f, 0.082f, 0.036f), coat, new Vector3(20f, 0f, 0f), 0.70f, true);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.194f, 0.088f), new Vector3(0.034f, 0.034f, 0.060f), 0.006f, coat, new Vector3(12f, 0f, 0f), 0.70f, true);
    // Crisp branched ivory antlers.
    foreach (var side in new[] { -1f, 1f }) {
      MeshSculptor.AddBox(st, new Vector3(side * 0.032f, 0.232f, 0.072f), new Vector3(0.010f, 0.074f, 0.010f), antler, new Vector3(-16f, 0f, -side * 34f), 0.70f, true);
      MeshSculptor.AddBox(st, new Vector3(side * 0.050f, 0.242f, 0.088f), new Vector3(0.008f, 0.040f, 0.008f), antler, new Vector3(28f, 0f, -side * 16f), 0.70f, true);
    }
  }

  private static void BuildPolarBear(SurfaceTool st) {
    var furWhite = new Color("#F4FAFC");
    var furShade = new Color("#CEE2EC");
    var noseDark = new Color("#2B3238");

    // 4 chunky snow-white legs grounded at Y = 0.
    ReadOnlySpan<float> legX = [-0.046f, 0.046f];
    ReadOnlySpan<float> legZ = [-0.050f, 0.050f];
    foreach (var lx in legX) {
      foreach (var lz in legZ) {
        MeshSculptor.AddBeveledBox(st, new Vector3(lx, 0.038f, lz), new Vector3(0.042f, 0.076f, 0.042f), 0.009f, furShade, Vector3.Zero, 0.70f, true);
      }
    }
    // Broad chunky body.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.102f, 0f), new Vector3(0.082f, 0.070f, 0.104f), 7, 4, furWhite, Vector3.Zero, 0.70f, true);
    // Stubby tail.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.106f, -0.102f), new Vector3(0.024f, 0.024f, 0.024f), 5, 3, furShade, Vector3.Zero, 0.70f, true);
    // Chunky head, snout, and dark nose tip.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.132f, 0.096f), new Vector3(0.056f, 0.052f, 0.058f), 6, 4, furWhite, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.118f, 0.144f), new Vector3(0.044f, 0.034f, 0.038f), furShade, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.126f, 0.164f), new Vector3(0.018f, 0.014f, 0.010f), noseDark, Vector3.Zero, 0.70f, true);
    // Round frosty ears.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(-0.040f, 0.178f, 0.090f), new Vector3(0.020f, 0.020f, 0.016f), 5, 3, furShade, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0.040f, 0.178f, 0.090f), new Vector3(0.020f, 0.020f, 0.016f), 5, 3, furShade, Vector3.Zero, 0.70f, true);
  }

  private static void BuildSeaTurtle(SurfaceTool st) {
    var skinTeal = new Color("#2E9A92");
    var shellDeep = new Color("#1E6E74");
    var shellPlate = new Color("#58C4B4");
    var bellySand = new Color("#E6D8B8");

    // Pale sand belly shell grounded near Y = 0.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.030f, 0f), new Vector3(0.078f, 0.030f, 0.094f), 8, 3, bellySand, Vector3.Zero, 0.70f, true);
    // Chunky domed carapace shell with raised hexagonal ridge plate.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.056f, 0f), new Vector3(0.086f, 0.054f, 0.104f), 8, 4, shellDeep, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.096f, -0.004f), 6, 0.042f, 0.056f, 0.028f, shellPlate, Vector3.Zero, 0.70f, true);

    // 4 splayed paddle flippers grounded cleanly.
    MeshSculptor.AddBox(st, new Vector3(-0.104f, 0.022f, 0.036f), new Vector3(0.090f, 0.018f, 0.040f), skinTeal, new Vector3(0f, 22f, -8f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.104f, 0.022f, 0.036f), new Vector3(0.090f, 0.018f, 0.040f), skinTeal, new Vector3(0f, -22f, 8f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(-0.078f, 0.020f, -0.076f), new Vector3(0.056f, 0.016f, 0.032f), skinTeal, new Vector3(0f, -34f, -6f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.078f, 0.020f, -0.076f), new Vector3(0.056f, 0.016f, 0.032f), skinTeal, new Vector3(0f, 34f, 6f), 0.70f, true);

    // Rounded turtle head extending forward (+Z) and tiny tail (-Z).
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.048f, 0.122f), new Vector3(0.038f, 0.034f, 0.046f), 6, 4, skinTeal, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.032f, -0.114f), 4, 0.014f, 0.034f, skinTeal, new Vector3(-90f, 0f, 0f), 0.70f, true);
  }

  private static void BuildForestBeetle(SurfaceTool st) {
    var carapace = new Color("#2E362B");
    var legColor = new Color("#222820");
    var hornColor = new Color("#5A6E40");

    // 6 sturdy insect legs splayed out left & right grounded at Y = 0.
    ReadOnlySpan<float> legZ = [-0.054f, 0f, 0.054f];
    foreach (var lz in legZ) {
      MeshSculptor.AddBox(st, new Vector3(-0.088f, 0.024f, lz), new Vector3(0.052f, 0.014f, 0.016f), legColor, new Vector3(0f, 0f, 28f), 0.70f, true);
      MeshSculptor.AddBox(st, new Vector3(0.088f, 0.024f, lz), new Vector3(0.052f, 0.014f, 0.016f), legColor, new Vector3(0f, 0f, -28f), 0.70f, true);
    }

    // Chunky domed dark chitin carapace + center wing-case seam.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.068f, -0.008f), new Vector3(0.074f, 0.054f, 0.096f), 8, 4, carapace, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.098f, -0.012f), new Vector3(0.012f, 0.040f, 0.140f), legColor, Vector3.Zero, 0.70f, true);

    // Armored head thorax plate & curved mandibles/antennae facing +Z.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.062f, 0.088f), new Vector3(0.048f, 0.036f, 0.042f), 6, 4, legColor, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddPyramid(st, new Vector3(-0.028f, 0.098f, 0.126f), 4, 0.010f, 0.056f, hornColor, new Vector3(48f, -14f, 18f), 0.70f, true);
    MeshSculptor.AddPyramid(st, new Vector3(0.028f, 0.098f, 0.126f), 4, 0.010f, 0.056f, hornColor, new Vector3(48f, 14f, -18f), 0.70f, true);

    // Bright glowing lime spots on the beetle carapace + glowing tail tip.
    ReadOnlySpan<Vector3> glowSpots = [
      new(-0.038f, 0.102f, -0.028f),
      new(0.038f, 0.102f, -0.028f),
      new(-0.042f, 0.092f, 0.028f),
      new(0.042f, 0.092f, 0.028f),
    ];
    foreach (var spot in glowSpots) {
      MeshSculptor.AddFacetedEllipsoid(st, spot, new Vector3(0.018f, 0.012f, 0.018f), 5, 3, _sporeLimeGlow, Vector3.Zero, 0.70f, false);
    }
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.068f, -0.104f), new Vector3(0.024f, 0.020f, 0.022f), 6, 3, _sporeLimeGlow, Vector3.Zero, 0.70f, false);
  }

  // -------------------------------------------------------------------------
  // Resources
  // -------------------------------------------------------------------------

  private static void BuildFruitBush(SurfaceTool st) {
    var leafDark = new Color("#2E6D35");
    var leafMid = new Color("#439247");
    var leafLight = new Color("#5DB056");
    var ruby = new Color("#E03362");

    // Layered sculpted berry shrub.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.068f, 0f), new Vector3(0.145f, 0.085f, 0.135f), 7, 4, leafDark, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(-0.078f, 0.056f, 0.048f), new Vector3(0.082f, 0.064f, 0.078f), 6, 3, leafMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0.076f, 0.060f, -0.040f), new Vector3(0.086f, 0.066f, 0.080f), 6, 3, leafMid, Vector3.Zero, 0.70f, true);
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0.014f, 0.112f, 0.018f), new Vector3(0.092f, 0.062f, 0.086f), 6, 3, leafLight, Vector3.Zero, 0.70f, true);

    // 6 bright glossy ruby-magenta & golden fruits.
    var berries = new[] {
      (Pos: new Vector3(-0.082f, 0.092f, 0.102f), Color: ruby),
      (Pos: new Vector3(0.078f, 0.086f, 0.098f), Color: _gold),
      (Pos: new Vector3(-0.018f, 0.156f, 0.058f), Color: ruby),
      (Pos: new Vector3(0.108f, 0.098f, -0.010f), Color: ruby),
      (Pos: new Vector3(-0.114f, 0.086f, -0.022f), Color: _gold),
      (Pos: new Vector3(0.024f, 0.132f, -0.078f), Color: ruby),
    };
    foreach (var (pos, col) in berries) {
      MeshSculptor.AddFacetedEllipsoid(st, pos, new Vector3(0.026f, 0.026f, 0.026f), 6, 4, col, Vector3.Zero, 0.70f, false);
    }
  }

  private static void BuildCropPatch(SurfaceTool st) {
    // Dark beveled furrowed soil bed.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.010f, 0f), new Vector3(0.46f, 0.020f, 0.40f), 0.006f, _soilDark, Vector3.Zero, 0.70f, true);
    for (var i = 0; i < 4; i++) {
      var z = -0.12f + (i * 0.08f);
      MeshSculptor.AddBox(st, new Vector3(0f, 0.022f, z), new Vector3(0.40f, 0.010f, 0.044f), _soilMid, Vector3.Zero, 0.70f, true);
    }

    // 3 sculpted golden wheat sheaves tied with brown twine bands.
    var sheaves = new[] {
      (Pos: new Vector3(-0.11f, 0.020f, -0.03f), Rot: new Vector3(0f, 18f, 8f)),
      (Pos: new Vector3(0.01f, 0.020f, 0.04f), Rot: new Vector3(4f, -12f, -4f)),
      (Pos: new Vector3(0.12f, 0.020f, -0.02f), Rot: new Vector3(-4f, 24f, -10f)),
    };
    foreach (var (pos, rot) in sheaves) {
      var sheafRings = new[] {
        new ProfileRing(new Vector3(0f, 0f, 0f), 0.044f, 0.044f, 6, 0f, 0f),
        new ProfileRing(new Vector3(0f, 0.056f, 0f), 0.026f, 0.026f, 6, 0.2f, 0f),
        new ProfileRing(new Vector3(0f, 0.128f, 0f), 0.054f, 0.054f, 6, 0.4f, 0f),
      };
      MeshSculptor.AddLoftedProfile(st, sheafRings, 6, _wheatGold, true, pos, rot, 0.70f, true);
      MeshSculptor.AddFrustum(st, pos + new Vector3(0f, 0.058f, 0f), 6, 0.032f, 0.032f, 0.016f, _oakDark, rot, 0.70f, true);
    }
  }

  private static void BuildOreCluster(SurfaceTool st) {
    // Dark rock base.
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.038f, 0f), new Vector3(0.28f, 0.076f, 0.24f), 0.016f, _stoneDark, new Vector3(6f, 18f, -4f), 0.70f, true);

    // 5 jagged protruding faceted golden & silver crystal shards.
    var shards = new[] {
      (Pos: new Vector3(0f, 0.118f, 0f), R: 0.048f, H: 0.165f, Rot: new Vector3(8f, 14f, -10f), Color: _gold),
      (Pos: new Vector3(-0.074f, 0.088f, 0.042f), R: 0.036f, H: 0.122f, Rot: new Vector3(22f, 38f, 26f), Color: _steel),
      (Pos: new Vector3(0.080f, 0.092f, 0.030f), R: 0.038f, H: 0.128f, Rot: new Vector3(18f, -24f, -28f), Color: _gold),
      (Pos: new Vector3(-0.042f, 0.084f, -0.068f), R: 0.034f, H: 0.114f, Rot: new Vector3(-24f, 12f, 18f), Color: _goldDark),
      (Pos: new Vector3(0.052f, 0.078f, -0.058f), R: 0.032f, H: 0.102f, Rot: new Vector3(-22f, -35f, -22f), Color: _silver),
    };
    foreach (var s in shards) {
      MeshSculptor.AddPyramid(st, s.Pos, 5, s.R, s.H, s.Color, s.Rot, 0.70f, true);
    }
  }

  private static void BuildFishProp(SurfaceTool st) {
    // Concentric white foam ripple rings (no AO).
    AddRingAnnulus(st, new Vector3(0f, 0.008f, 0f), 0.118f, 0.146f, 0.004f, 12, _waterFoam, applyAo: false);
    AddRingAnnulus(st, new Vector3(0f, 0.010f, 0f), 0.195f, 0.218f, 0.004f, 14, _waterFoam, applyAo: false);

    // Sculpted arched leaping silver-blue fish.
    MeshSculptor.AddFacetedEllipsoid(st, new Vector3(0f, 0.078f, 0.010f), new Vector3(0.036f, 0.052f, 0.105f), 7, 4, _fishSilver, new Vector3(32f, 0f, 0f), 0.70f, true);
    // Dorsal fin.
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.122f, 0.014f), 4, 0.022f, 0.052f, _fishFin, new Vector3(-18f, 0f, 0f), 0.70f, true);
    // Side pectoral fins.
    MeshSculptor.AddBox(st, new Vector3(-0.040f, 0.078f, 0.040f), new Vector3(0.038f, 0.008f, 0.030f), _fishFin, new Vector3(24f, 22f, 28f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0.040f, 0.078f, 0.040f), new Vector3(0.038f, 0.008f, 0.030f), _fishFin, new Vector3(24f, -22f, -28f), 0.70f, true);
    // Forked tail fin.
    MeshSculptor.AddBox(st, new Vector3(0f, 0.024f, -0.078f), new Vector3(0.014f, 0.044f, 0.058f), _fishFin, new Vector3(58f, 0f, 0f), 0.70f, true);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.042f, -0.098f), new Vector3(0.012f, 0.038f, 0.044f), _fishFin, new Vector3(12f, 0f, 0f), 0.70f, true);
  }
}
