namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>Builds and caches sculpted vertex-colored unit and naval fleet meshes with tribe headgear.</summary>
public sealed class UnitMeshBuilder {
  private readonly record struct UnitCacheKey(
    TroopType Type,
    TribeType Tribe,
    uint TeamColorRgba,
    bool Exhausted);

  private readonly record struct UnitPalette(
    Color Team,
    Color TeamLight,
    Color TeamDark,
    Color Skin,
    Color SkinShadow,
    Color Leather,
    Color LeatherDark,
    Color Wood,
    Color WoodLight,
    Color WoodDark,
    Color Steel,
    Color SteelLight,
    Color Iron,
    Color Gold,
    Color Bronze,
    Color Cream,
    Color Stone,
    Color DarkCloth,
    Color EyeDark,
    Color GlowCyan,
    Color GlowMagenta,
    Color GlowAmber,
    Color Emerald,
    Color Turquoise,
    Color Crimson,
    Color Saffron,
    Color Rope);

  private static readonly float[] _knightPlumeRadii = [0.020f, 0.036f, 0.024f, 0.008f];

  private readonly Dictionary<UnitCacheKey, ArrayMesh> _cache = [];

  private const float HEAD_CENTER_Y = 0.435f;
  private const float HEAD_SIZE = 0.195f;
  private const float HEAD_HALF = HEAD_SIZE * 0.5f;
  private const float HEAD_TOP_Y = HEAD_CENTER_Y + HEAD_HALF;

  /// <summary>Returns a cached vertex-colored mesh for the given unit, tribe, team color, and action state.</summary>
  public ArrayMesh GetUnitMesh(TroopType type, TribeType tribe, uint playerId, Color teamColor, bool exhausted) {
    _ = playerId;
    var key = new UnitCacheKey(type, tribe, teamColor.ToRgba32(), exhausted);
    if (_cache.TryGetValue(key, out var cached)) return cached;

    var palette = CreatePalette(teamColor, exhausted);
    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);

    switch (type) {
      case TroopType.Warrior: BuildWarrior(st, tribe, palette); break;
      case TroopType.Archer: BuildArcher(st, tribe, palette); break;
      case TroopType.Defender: BuildDefender(st, tribe, palette); break;
      case TroopType.Swordsman: BuildSwordsman(st, tribe, palette); break;
      case TroopType.Rider: BuildRider(st, tribe, palette); break;
      case TroopType.Knight: BuildKnight(st, tribe, palette); break;
      case TroopType.Catapult: BuildCatapult(st, palette); break;
      case TroopType.MindBender: BuildMindBender(st, tribe, palette); break;
      case TroopType.Cloak: BuildCloak(st, palette); break;
      case TroopType.Dagger: BuildDagger(st, palette); break;
      case TroopType.Giant: BuildGiant(st, tribe, palette); break;
      case TroopType.Raft: BuildRaft(st, tribe, palette); break;
      case TroopType.Scout: BuildScout(st, palette); break;
      case TroopType.Rammer: BuildRammer(st, palette); break;
      case TroopType.Bomber: BuildBomber(st, palette); break;
      case TroopType.Juggernaut: BuildJuggernaut(st, palette); break;
      case TroopType.Dinghy: BuildDinghy(st, palette); break;
      case TroopType.Pirate: BuildPirate(st, palette); break;
      default: BuildWarrior(st, tribe, palette); break;
    }

    var mesh = st.Commit();
    _cache[key] = mesh;
    return mesh;
  }

  /// <summary>Returns the top height of each unit silhouette for health pill placement.</summary>
  public static float GetUnitTopY(TroopType type) => type switch {
    TroopType.Warrior => 0.72f,
    TroopType.Archer => 0.70f,
    TroopType.Defender => 0.80f,
    TroopType.Swordsman => 0.79f,
    TroopType.Rider => 0.82f,
    TroopType.Knight => 0.92f,
    TroopType.Catapult => 0.56f,
    TroopType.MindBender => 0.78f,
    TroopType.Cloak => 0.68f,
    TroopType.Dagger => 0.66f,
    TroopType.Giant => 0.98f,
    TroopType.Raft => 0.60f,
    TroopType.Scout => 0.88f,
    TroopType.Rammer => 0.84f,
    TroopType.Bomber => 0.98f,
    TroopType.Juggernaut => 0.90f,
    TroopType.Dinghy => 0.64f,
    TroopType.Pirate => 0.70f,
    _ => 0.72f,
  };

  /// <summary>Returns true when the troop type represents a waterborne vessel.</summary>
  public static bool IsNavalUnit(TroopType type) => type is
    TroopType.Raft or
    TroopType.Scout or
    TroopType.Rammer or
    TroopType.Bomber or
    TroopType.Juggernaut or
    TroopType.Dinghy or
    TroopType.Pirate;

  /// <summary>Clears all cached unit meshes.</summary>
  public void ClearCache() => _cache.Clear();

  private static UnitPalette CreatePalette(Color teamColor, bool exhausted) {
    Color Adjust(Color c, float mix = 0.45f, float darken = 0.20f) =>
      exhausted ? c.Lerp(new Color(0.42f, 0.45f, 0.50f), mix).Darkened(darken) : c;

    var team = Adjust(teamColor);
    var teamLight = Adjust(teamColor.Lightened(0.24f));
    var teamDark = Adjust(teamColor.Darkened(0.26f));

    return new UnitPalette(
      Team: team,
      TeamLight: teamLight,
      TeamDark: teamDark,
      Skin: Adjust(new Color(0.953f, 0.784f, 0.643f), 0.38f, 0.16f),
      SkinShadow: Adjust(new Color(0.835f, 0.643f, 0.498f), 0.38f, 0.16f),
      Leather: Adjust(new Color(0.36f, 0.23f, 0.14f), 0.42f, 0.18f),
      LeatherDark: Adjust(new Color(0.22f, 0.14f, 0.09f), 0.42f, 0.18f),
      Wood: Adjust(new Color(0.55f, 0.36f, 0.20f), 0.42f, 0.18f),
      WoodLight: Adjust(new Color(0.71f, 0.52f, 0.32f), 0.42f, 0.18f),
      WoodDark: Adjust(new Color(0.34f, 0.22f, 0.13f), 0.42f, 0.18f),
      Steel: Adjust(new Color(0.72f, 0.76f, 0.82f), 0.36f, 0.20f),
      SteelLight: Adjust(new Color(0.86f, 0.90f, 0.95f), 0.36f, 0.20f),
      Iron: Adjust(new Color(0.28f, 0.31f, 0.36f), 0.36f, 0.18f),
      Gold: Adjust(new Color(0.969f, 0.788f, 0.220f), 0.44f, 0.22f),
      Bronze: Adjust(new Color(0.78f, 0.56f, 0.28f), 0.44f, 0.20f),
      Cream: Adjust(new Color(0.95f, 0.92f, 0.84f), 0.40f, 0.18f),
      Stone: Adjust(new Color(0.56f, 0.58f, 0.61f), 0.35f, 0.18f),
      DarkCloth: Adjust(new Color(0.16f, 0.18f, 0.24f), 0.35f, 0.14f),
      EyeDark: exhausted ? new Color(0.14f, 0.16f, 0.20f) : new Color(0.078f, 0.098f, 0.137f),
      GlowCyan: exhausted ? new Color(0.26f, 0.56f, 0.64f) : new Color(0.22f, 0.95f, 1.0f),
      GlowMagenta: exhausted ? new Color(0.54f, 0.28f, 0.60f) : new Color(0.96f, 0.28f, 1.0f),
      GlowAmber: exhausted ? new Color(0.62f, 0.48f, 0.24f) : new Color(1.0f, 0.74f, 0.26f),
      Emerald: Adjust(new Color(0.18f, 0.76f, 0.40f), 0.45f, 0.22f),
      Turquoise: Adjust(new Color(0.18f, 0.78f, 0.76f), 0.45f, 0.22f),
      Crimson: Adjust(new Color(0.84f, 0.18f, 0.22f), 0.45f, 0.22f),
      Saffron: Adjust(new Color(0.95f, 0.62f, 0.14f), 0.45f, 0.22f),
      Rope: Adjust(new Color(0.76f, 0.66f, 0.46f), 0.40f, 0.18f));
  }

  private static Vector3 S(Vector3 origin, float scale, float x, float y, float z) =>
    origin + (new Vector3(x, y, z) * scale);

  private static Color GetMountCoatColor(TribeType tribe, UnitPalette p) => tribe switch {
    TribeType.Elyrion => p.Cream.Lerp(p.SteelLight, 0.25f),
    TribeType.Vengir => p.Iron.Darkened(0.20f),
    TribeType.Bardur => p.WoodDark.Darkened(0.10f),
    TribeType.Oumaji => p.WoodLight.Lerp(p.Cream, 0.28f),
    _ => p.Wood.Lerp(p.Leather, 0.35f),
  };

  // =========================================================================
  // Land Units
  // =========================================================================

  private static void BuildWarrior(SurfaceTool st, TribeType tribe, UnitPalette p) {
    AddHeroBody(st, p, Vector3.Zero, 1.0f, armored: false, includeLegs: true,
      leftArmEuler: new Vector3(-28f, -18f, 12f), rightArmEuler: new Vector3(-42f, 10f, -14f));
    AddHeroHead(st, p, Vector3.Zero, 1.0f);
    AddTribeHeadgear(st, new Vector3(0f, HEAD_TOP_Y, 0f), 1.0f, tribe, p);

    // Round bossed shield on left arm (+X side)
    AddRoundShield(st, new Vector3(0.150f, 0.245f, 0.105f), 0.108f, p.Team, p.Iron, p.SteelLight,
      new Vector3(0f, 24f, 0f));

    // Short sword in right hand (-X side)
    AddSword(st, new Vector3(-0.158f, 0.228f, 0.088f), 1.0f, bladeLen: 0.25f, bladeWidth: 0.044f,
      eulerDeg: new Vector3(26f, -8f, 10f), p);
  }

  private static void BuildArcher(SurfaceTool st, TribeType tribe, UnitPalette p) {
    const float sc = 0.96f;
    AddHeroBody(st, p, Vector3.Zero, sc, armored: false, includeLegs: true,
      leftArmEuler: new Vector3(-72f, -10f, 6f), rightArmEuler: new Vector3(-62f, 24f, -8f));
    AddHeroHead(st, p, Vector3.Zero, sc);
    AddTribeHeadgear(st, new Vector3(0f, HEAD_TOP_Y * sc, 0f), sc, tribe, p);

    // Leather back quiver with cream feathered arrows
    var qCenter = new Vector3(-0.042f, 0.285f, -0.108f);
    var qEuler = new Vector3(-16f, 0f, -24f);
    MeshSculptor.AddFrustum(st, qCenter, 6, 0.040f, 0.030f, 0.19f, p.Leather, qEuler);
    MeshSculptor.AddFrustum(st, qCenter + new Vector3(-0.015f, 0.075f, -0.022f), 6, 0.044f, 0.044f, 0.024f,
      p.LeatherDark, qEuler);
    for (var i = -1; i <= 1; i++) {
      var aOff = new Vector3(i * 0.016f, 0.115f, i * 0.008f);
      MeshSculptor.AddBox(st, qCenter + aOff + new Vector3(-0.02f, 0.01f, -0.025f),
        new Vector3(0.010f, 0.068f, 0.010f), p.WoodDark, qEuler);
      MeshSculptor.AddBox(st, qCenter + aOff + new Vector3(-0.030f, 0.036f, -0.034f),
        new Vector3(0.026f, 0.032f, 0.008f), p.Cream, qEuler);
    }

    // Curved wooden recurve bow in left hand (+X)
    var bowPos = new Vector3(0.092f, 0.285f, 0.145f);
    Vector3[] bowPts = [
      bowPos + new Vector3(0.01f, -0.175f, -0.055f),
      bowPos + new Vector3(0.01f, -0.110f, 0.012f),
      bowPos + new Vector3(0.01f, -0.038f, 0.038f),
      bowPos + new Vector3(0.01f, 0.0f, 0.032f),
      bowPos + new Vector3(0.01f, 0.038f, 0.038f),
      bowPos + new Vector3(0.01f, 0.110f, 0.012f),
      bowPos + new Vector3(0.01f, 0.175f, -0.055f),
    ];
    float[] bowRadii = [0.010f, 0.014f, 0.017f, 0.020f, 0.017f, 0.014f, 0.010f];
    AddCurvedTube(st, bowPts, bowRadii, 6, p.Wood);
    MeshSculptor.AddBox(st, bowPos + new Vector3(0.01f, 0f, 0.032f), new Vector3(0.030f, 0.052f, 0.034f),
      p.LeatherDark);
    // Bowstring
    MeshSculptor.AddBox(st, bowPos + new Vector3(0.01f, 0f, -0.052f), new Vector3(0.006f, 0.34f, 0.006f), p.Cream,
      applyAo: false);

    // Readied arrow pointing forward (+Z)
    AddArrow(st, bowPos + new Vector3(0.026f, 0.008f, 0.048f), 0.23f, p);
  }

  private static void BuildDefender(SurfaceTool st, TribeType tribe, UnitPalette p) {
    const float sc = 1.04f;
    AddHeroBody(st, p, Vector3.Zero, sc, armored: false, includeLegs: true,
      leftArmEuler: new Vector3(-34f, -20f, 8f), rightArmEuler: new Vector3(-22f, 0f, -10f));
    AddHeroHead(st, p, Vector3.Zero, sc);
    AddTribeHeadgear(st, new Vector3(0f, HEAD_TOP_Y * sc, 0f), sc, tribe, p);

    // Massive convex extruded heater shield
    Vector2[] outerShield = [
      new Vector2(-0.122f, 0.165f),
      new Vector2(0.122f, 0.165f),
      new Vector2(0.120f, 0.025f),
      new Vector2(0.088f, -0.095f),
      new Vector2(0.0f, -0.175f),
      new Vector2(-0.088f, -0.095f),
      new Vector2(-0.120f, 0.025f),
    ];
    Vector2[] innerShield = [
      new Vector2(-0.096f, 0.140f),
      new Vector2(0.096f, 0.140f),
      new Vector2(0.095f, 0.022f),
      new Vector2(0.068f, -0.078f),
      new Vector2(0.0f, -0.142f),
      new Vector2(-0.068f, -0.078f),
      new Vector2(-0.095f, 0.022f),
    ];
    var shPos = new Vector3(0.095f, 0.225f, 0.155f);
    var shEuler = new Vector3(-6f, 16f, 0f);
    MeshSculptor.AddExtrudedPolygon(st, outerShield, 0.036f, shPos, shEuler, p.Steel);
    MeshSculptor.AddExtrudedPolygon(st, innerShield, 0.042f, shPos + new Vector3(0.002f, 0f, 0.006f), shEuler, p.Team);
    MeshSculptor.AddBeveledBox(st, shPos + new Vector3(0.006f, 0.02f, 0.028f), new Vector3(0.036f, 0.155f, 0.016f),
      0.005f, p.Gold, shEuler);
    MeshSculptor.AddBeveledBox(st, shPos + new Vector3(0.006f, 0.045f, 0.028f), new Vector3(0.118f, 0.032f, 0.016f),
      0.005f, p.Gold, shEuler);

    // Tall upright spear in right hand (-X)
    AddSpear(st, new Vector3(-0.162f, 0.425f, 0.072f), 0.76f, new Vector3(4f, 0f, -3f), p, addRibbon: true);
  }

  private static void BuildSwordsman(SurfaceTool st, TribeType tribe, UnitPalette p) {
    const float sc = 1.06f;
    AddHeroBody(st, p, Vector3.Zero, sc, armored: true, includeLegs: true,
      leftArmEuler: new Vector3(-30f, -18f, 12f), rightArmEuler: new Vector3(-36f, 8f, -12f));
    AddHeroHead(st, p, Vector3.Zero, sc);
    AddTribeHeadgear(st, new Vector3(0f, HEAD_TOP_Y * sc, 0f), sc, tribe, p);

    // Oversized beveled broadsword held upright
    AddSword(st, new Vector3(-0.165f, 0.28f, 0.095f), 1.25f, bladeLen: 0.34f, bladeWidth: 0.062f,
      eulerDeg: new Vector3(12f, -6f, 10f), p);

    // Compact steel forearm buckler on left side
    AddRoundShield(st, new Vector3(0.165f, 0.260f, 0.105f), 0.074f, p.Steel, p.Iron, p.Gold,
      new Vector3(0f, 32f, 0f));
  }

  private static void BuildRider(SurfaceTool st, TribeType tribe, UnitPalette p) {
    var coat = GetMountCoatColor(tribe, p);
    AddHorseMount(st, 1.0f, coat, p, armored: false);

    // Mounted rider hero seated cleanly on saddle
    var seatPos = new Vector3(0f, 0.295f, -0.025f);
    const float rScale = 0.72f;
    AddHeroBody(st, p, seatPos, rScale, armored: false, includeLegs: false,
      leftArmEuler: new Vector3(-42f, -16f, 8f), rightArmEuler: new Vector3(-56f, 12f, -10f));
    // Straddling riding legs tucked beside saddlecloth
    MeshSculptor.AddBeveledBox(st, new Vector3(0.105f, 0.265f, 0.015f), new Vector3(0.052f, 0.13f, 0.068f),
      0.010f, p.LeatherDark, new Vector3(-24f, 0f, -10f));
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.105f, 0.265f, 0.015f), new Vector3(0.052f, 0.13f, 0.068f),
      0.010f, p.LeatherDark, new Vector3(-24f, 0f, 10f));

    AddHeroHead(st, p, seatPos, rScale);
    AddTribeHeadgear(st, S(seatPos, rScale, 0f, HEAD_TOP_Y, 0f), rScale, tribe, p);

    // Forward-angled rider spear
    AddSpear(st, new Vector3(-0.118f, 0.455f, 0.085f), 0.56f, new Vector3(54f, 0f, -6f), p, addRibbon: false);
  }

  private static void BuildKnight(SurfaceTool st, TribeType tribe, UnitPalette p) {
    var whiteCoat = p.Cream.Lerp(p.SteelLight, 0.20f);
    AddHorseMount(st, 1.06f, whiteCoat, p, armored: true);

    var seatPos = new Vector3(0f, 0.315f, -0.025f);
    const float kScale = 0.75f;
    AddHeroBody(st, p, seatPos, kScale, armored: true, includeLegs: false,
      leftArmEuler: new Vector3(-38f, -16f, 10f), rightArmEuler: new Vector3(-68f, 8f, -8f));
    // Armored riding legs
    MeshSculptor.AddBeveledBox(st, new Vector3(0.112f, 0.285f, 0.015f), new Vector3(0.056f, 0.135f, 0.072f),
      0.010f, p.Steel, new Vector3(-22f, 0f, -10f));
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.112f, 0.285f, 0.015f), new Vector3(0.056f, 0.135f, 0.072f),
      0.010f, p.Steel, new Vector3(-22f, 0f, 10f));

    AddHeroHead(st, p, seatPos, kScale);
    var headTop = S(seatPos, kScale, 0f, HEAD_TOP_Y, 0f);
    AddTribeHeadgear(st, headTop, kScale, tribe, p);

    // Tall knight plume crowning the headgear
    AddCurvedTube(st, new Vector3[] {
      headTop + new Vector3(0f, 0.075f, -0.03f),
      headTop + new Vector3(0f, 0.135f, -0.055f),
      headTop + new Vector3(0f, 0.185f, -0.090f),
      headTop + new Vector3(0f, 0.165f, -0.135f),
    }, _knightPlumeRadii, 6, p.TeamLight);

    // Small knight shield on left side
    AddRoundShield(st, new Vector3(0.132f, 0.495f, 0.068f), 0.074f, p.Team, p.Gold, p.SteelLight,
      new Vector3(0f, 38f, 0f));

    // Gleaming jousting lance angled upward-forward so silhouette stays crisp and compact
    var lanceBase = new Vector3(-0.125f, 0.475f, 0.025f);
    var lanceEuler = new Vector3(62f, 0f, -4f);
    MeshSculptor.AddFrustum(st, lanceBase, 6, 0.034f, 0.018f, 0.075f, p.Gold, lanceEuler);
    MeshSculptor.AddFrustum(st, lanceBase + new Vector3(0.012f, 0.115f, 0.215f), 6, 0.006f, 0.028f, 0.46f,
      p.SteelLight, lanceEuler);
    AddPennant(st, lanceBase + new Vector3(0.020f, 0.165f, 0.295f), 0.095f, 0.052f, p.Team,
      new Vector3(0f, 90f, -12f));
  }

  private static void BuildCatapult(SurfaceTool st, UnitPalette p) {
    // 4 spoked oak wheels with iron rims grounded flush at Y = 0
    const float wheelRadius = 0.068f;
    float[] wx = [-0.145f, 0.145f];
    float[] wz = [-0.115f, 0.115f];
    foreach (var x in wx) {
      foreach (var z in wz) {
        AddCatapultWheel(st, new Vector3(x, wheelRadius, z), wheelRadius, p);
      }
    }

    // Twin axles
    MeshSculptor.AddBox(st, new Vector3(0f, wheelRadius, -0.115f), new Vector3(0.32f, 0.028f, 0.028f), p.WoodDark);
    MeshSculptor.AddBox(st, new Vector3(0f, wheelRadius, 0.115f), new Vector3(0.32f, 0.028f, 0.028f), p.WoodDark);

    // Main beveled oak chassis rails and crossbeams
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.105f, 0.088f, 0f), new Vector3(0.044f, 0.042f, 0.34f), 0.006f, p.Wood);
    MeshSculptor.AddBeveledBox(st, new Vector3(0.105f, 0.088f, 0f), new Vector3(0.044f, 0.042f, 0.34f), 0.006f, p.Wood);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.088f, 0.145f), new Vector3(0.25f, 0.040f, 0.048f), 0.006f, p.WoodDark);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.088f, -0.145f), new Vector3(0.25f, 0.040f, 0.048f), 0.006f, p.WoodDark);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.098f, 0f), new Vector3(0.19f, 0.018f, 0.27f), p.WoodLight);

    // Iron corner brackets
    foreach (var x in new[] { -0.105f, 0.105f }) {
      foreach (var z in new[] { -0.145f, 0.145f }) {
        MeshSculptor.AddBox(st, new Vector3(x, 0.088f, z), new Vector3(0.052f, 0.046f, 0.052f), p.Iron);
      }
    }

    // Twin A-frame upright supports
    foreach (var x in new[] { -0.105f, 0.105f }) {
      MeshSculptor.AddBeveledBox(st, new Vector3(x, 0.195f, 0.090f), new Vector3(0.036f, 0.22f, 0.036f), 0.005f,
        p.Wood, new Vector3(-24f, 0f, 0f));
      MeshSculptor.AddBeveledBox(st, new Vector3(x, 0.195f, -0.025f), new Vector3(0.036f, 0.22f, 0.036f), 0.005f,
        p.Wood, new Vector3(24f, 0f, 0f));
      MeshSculptor.AddBox(st, new Vector3(x, 0.285f, 0.032f), new Vector3(0.048f, 0.042f, 0.048f), p.Iron);
    }
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.285f, 0.032f), new Vector3(0.24f, 0.042f, 0.042f), 0.006f, p.WoodDark);

    // Twisted rope torsion drum
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.125f, 0.050f), 8, 0.038f, 0.038f, 0.20f, p.Rope,
      new Vector3(0f, 0f, 90f));
    MeshSculptor.AddBox(st, new Vector3(-0.08f, 0.125f, 0.050f), new Vector3(0.022f, 0.082f, 0.082f), p.Iron);
    MeshSculptor.AddBox(st, new Vector3(0.08f, 0.125f, 0.050f), new Vector3(0.022f, 0.082f, 0.082f), p.Iron);

    // Angled throwing spoon arm cradling boulder
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.265f, -0.065f), new Vector3(0.040f, 0.34f, 0.032f), 0.006f,
      p.Wood, new Vector3(-38f, 0f, 0f));
    var bowlCenter = new Vector3(0f, 0.395f, -0.158f);
    MeshSculptor.AddLoftedProfile(st, new ProfileRing[] {
      new(bowlCenter + new Vector3(0f, -0.032f, 0f), 0.038f, 0.038f),
      new(bowlCenter + new Vector3(0f, 0.012f, 0f), 0.082f, 0.082f),
      new(bowlCenter + new Vector3(0f, 0.028f, 0f), 0.086f, 0.086f),
    }, 6, p.WoodDark);
    MeshSculptor.AddFacetedEllipsoid(st, bowlCenter + new Vector3(0f, 0.058f, 0f),
      new Vector3(0.072f, 0.064f, 0.068f), 7, 4, p.Stone);

    // Small rear-left team pennant flag
    MeshSculptor.AddBox(st, new Vector3(0.115f, 0.255f, -0.145f), new Vector3(0.016f, 0.34f, 0.016f), p.WoodDark);
    AddPennant(st, new Vector3(0.115f, 0.395f, -0.145f), 0.105f, 0.068f, p.Team, new Vector3(0f, 90f, 0f));
  }

  private static void BuildMindBender(SurfaceTool st, TribeType tribe, UnitPalette p) {
    // Grounded flared mystical robe
    MeshSculptor.AddLoftedProfileColored(st, new ProfileRing[] {
      new(new Vector3(0f, 0.00f, 0f), 0.158f, 0.140f),
      new(new Vector3(0f, 0.038f, 0f), 0.150f, 0.132f),
      new(new Vector3(0f, 0.165f, 0f), 0.106f, 0.088f),
      new(new Vector3(0f, 0.285f, 0f), 0.112f, 0.092f),
      new(new Vector3(0f, 0.338f, 0f), 0.082f, 0.068f),
    }, new Color[] {
      p.Gold,
      p.TeamDark,
      p.Team,
      p.Team,
      p.TeamLight,
    }, 8, closedCaps: true);

    // Front golden stole strip
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.18f, 0.102f), new Vector3(0.048f, 0.28f, 0.016f), 0.004f,
      p.Gold, new Vector3(-8f, 0f, 0f));
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.326f, 0f), new Vector3(0.20f, 0.028f, 0.168f), 0.008f, p.Gold);

    // Sleeved arms
    MeshSculptor.AddBeveledBox(st, new Vector3(0.136f, 0.242f, 0.032f), new Vector3(0.068f, 0.135f, 0.068f), 0.012f,
      p.TeamLight, new Vector3(-34f, -14f, 14f));
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.136f, 0.258f, 0.042f), new Vector3(0.068f, 0.135f, 0.068f), 0.012f,
      p.TeamLight, new Vector3(-48f, 10f, -12f));
    MeshSculptor.AddBeveledBox(st, new Vector3(0.125f, 0.228f, 0.092f), new Vector3(0.046f, 0.046f, 0.046f), 0.010f,
      p.Skin);
    MeshSculptor.AddBeveledBox(st, new Vector3(-0.148f, 0.268f, 0.096f), new Vector3(0.046f, 0.046f, 0.046f), 0.010f,
      p.Skin);

    // Head and tribe headgear
    AddHeroHead(st, p, Vector3.Zero, 1.0f);
    AddTribeHeadgear(st, new Vector3(0f, HEAD_TOP_Y, 0f), 1.0f, tribe, p);

    // Floating golden mystic halo behind head
    const int haloSegs = 8;
    var haloCenter = new Vector3(0f, 0.485f, -0.055f);
    for (var i = 0; i < haloSegs; i++) {
      var angle = i * (MathF.Tau / haloSegs);
      var pos = haloCenter + new Vector3(MathF.Cos(angle) * 0.155f, MathF.Sin(angle) * 0.155f, 0f);
      MeshSculptor.AddBox(st, pos, new Vector3(0.018f, 0.118f, 0.018f), p.Gold,
        new Vector3(0f, 0f, Mathf.RadToDeg(angle)), applyAo: false);
    }

    // Crooked wooden staff with levitating glowing magenta crystal
    Vector3[] staffPts = [
      new(-0.155f, 0.00f, 0.075f),
      new(-0.160f, 0.22f, 0.088f),
      new(-0.148f, 0.42f, 0.102f),
      new(-0.165f, 0.56f, 0.115f),
    ];
    float[] staffR = [0.018f, 0.018f, 0.017f, 0.015f];
    AddCurvedTube(st, staffPts, staffR, 6, p.Wood);
    MeshSculptor.AddBox(st, new Vector3(-0.165f, 0.565f, 0.115f), new Vector3(0.072f, 0.018f, 0.028f), p.Gold);
    AddGlowingCrystal(st, new Vector3(-0.165f, 0.655f, 0.115f), 0.048f, 0.078f, p.GlowMagenta);
  }

  private static void BuildCloak(SurfaceTool st, UnitPalette p) {
    // Boots barely peeking under dark cloak
    AddHeroBoots(st, p, Vector3.Zero, 0.94f);

    // Swirling dark hooded cloak mantle
    MeshSculptor.AddLoftedProfileColored(st, new ProfileRing[] {
      new(new Vector3(0f, 0.035f, -0.018f), 0.155f, 0.145f),
      new(new Vector3(0f, 0.095f, -0.012f), 0.140f, 0.130f),
      new(new Vector3(0f, 0.240f, -0.008f), 0.128f, 0.112f),
      new(new Vector3(0f, 0.345f, -0.004f), 0.108f, 0.094f),
    }, new Color[] {
      p.TeamDark,
      p.DarkCloth,
      p.DarkCloth,
      p.DarkCloth.Lightened(0.06f),
    }, 8, closedCaps: true);

    // Team shoulder clasp & draped scarf edge
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.335f, 0.035f), new Vector3(0.20f, 0.032f, 0.15f), 0.008f, p.Team);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.335f, 0.112f), new Vector3(0.036f, 0.036f, 0.018f), p.Gold);

    // Shadowed inner face cavity
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.425f, 0.008f), new Vector3(0.165f, 0.172f, 0.160f), 0.024f,
      new Color(0.06f, 0.07f, 0.10f));
    // Two glowing cyan eyes peering out from shadow
    MeshSculptor.AddBox(st, new Vector3(0.038f, 0.432f, 0.090f), new Vector3(0.028f, 0.020f, 0.010f), p.GlowCyan,
      applyAo: false);
    MeshSculptor.AddBox(st, new Vector3(-0.038f, 0.432f, 0.090f), new Vector3(0.028f, 0.020f, 0.010f), p.GlowCyan,
      applyAo: false);

    // Deep overhanging sculpted hood
    MeshSculptor.AddLoftedProfile(st, new ProfileRing[] {
      new(new Vector3(0f, 0.35f, -0.022f), 0.125f, 0.128f),
      new(new Vector3(0f, 0.465f, 0.005f), 0.118f, 0.132f),
      new(new Vector3(0f, 0.560f, -0.028f), 0.088f, 0.102f),
      new(new Vector3(0f, 0.625f, -0.105f), 0.028f, 0.036f),
    }, 7, p.DarkCloth);
    // Hood rim overhang in front
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.505f, 0.062f), new Vector3(0.188f, 0.038f, 0.096f), 0.010f,
      p.DarkCloth, new Vector3(14f, 0f, 0f));

    // Tucked curved dark steel blade
    AddSword(st, new Vector3(-0.145f, 0.21f, 0.065f), 0.78f, bladeLen: 0.21f, bladeWidth: 0.036f,
      eulerDeg: new Vector3(52f, -18f, 18f), p, darkBlade: true);
  }

  private static void BuildDagger(SurfaceTool st, UnitPalette p) {
    const float sc = 0.92f;
    AddHeroBoots(st, p, Vector3.Zero, sc);
    // Agile dark tunic with bold team scarf
    MeshSculptor.AddLoftedProfileColored(st, new ProfileRing[] {
      new(S(Vector3.Zero, sc, 0f, 0.090f, 0f), 0.105f * sc, 0.082f * sc),
      new(S(Vector3.Zero, sc, 0f, 0.165f, 0f), 0.092f * sc, 0.074f * sc),
      new(S(Vector3.Zero, sc, 0f, 0.285f, 0f), 0.102f * sc, 0.082f * sc),
      new(S(Vector3.Zero, sc, 0f, 0.335f, 0f), 0.076f * sc, 0.062f * sc),
    }, new Color[] { p.TeamDark, p.DarkCloth, p.DarkCloth, p.Team }, 8, closedCaps: true);

    MeshSculptor.AddBeveledBox(st, S(Vector3.Zero, sc, 0f, 0.165f, 0f), new Vector3(0.195f, 0.030f, 0.156f) * sc,
      0.005f, p.LeatherDark);
    MeshSculptor.AddBeveledBox(st, S(Vector3.Zero, sc, 0f, 0.330f, 0f), new Vector3(0.188f, 0.036f, 0.155f) * sc,
      0.008f, p.Team);
    // Trailing team scarf tail
    MeshSculptor.AddBeveledBox(st, new Vector3(0.052f, 0.245f, -0.102f), new Vector3(0.044f, 0.145f, 0.016f),
      0.004f, p.TeamLight, new Vector3(24f, 0f, -12f));

    // Arms poised forward holding twin daggers
    MeshSculptor.AddBeveledBox(st, S(Vector3.Zero, sc, 0.128f, 0.245f, 0.032f),
      new Vector3(0.062f, 0.125f, 0.062f) * sc, 0.010f, p.DarkCloth, new Vector3(-48f, -18f, 12f));
    MeshSculptor.AddBeveledBox(st, S(Vector3.Zero, sc, -0.128f, 0.245f, 0.032f),
      new Vector3(0.062f, 0.125f, 0.062f) * sc, 0.010f, p.DarkCloth, new Vector3(-48f, 18f, -12f));
    MeshSculptor.AddBeveledBox(st, S(Vector3.Zero, sc, 0.132f, 0.232f, 0.092f),
      new Vector3(0.046f, 0.046f, 0.046f) * sc, 0.010f, p.Skin);
    MeshSculptor.AddBeveledBox(st, S(Vector3.Zero, sc, -0.132f, 0.232f, 0.092f),
      new Vector3(0.046f, 0.046f, 0.046f) * sc, 0.010f, p.Skin);

    // Head with tight team bandana
    AddHeroHead(st, p, Vector3.Zero, sc);
    var headTop = HEAD_TOP_Y * sc;
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, headTop - 0.016f, 0f),
      new Vector3(0.205f, 0.056f, 0.205f) * sc, 0.012f, p.Team);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, headTop + 0.012f, -0.008f),
      new Vector3(0.185f, 0.048f, 0.185f) * sc, 0.018f, p.DarkCloth);
    // Bandana trailing ribbons
    MeshSculptor.AddBox(st, new Vector3(0.032f, headTop - 0.035f, -0.125f), new Vector3(0.028f, 0.095f, 0.012f),
      p.TeamLight, new Vector3(36f, 0f, -16f));

    // Twin curved beveled daggers angled forward-outward
    AddSword(st, new Vector3(0.138f, 0.235f, 0.105f), 0.72f, bladeLen: 0.20f, bladeWidth: 0.038f,
      eulerDeg: new Vector3(62f, 18f, -16f), p);
    AddSword(st, new Vector3(-0.138f, 0.235f, 0.105f), 0.72f, bladeLen: 0.20f, bladeWidth: 0.038f,
      eulerDeg: new Vector3(62f, -18f, 16f), p);
  }

  private static void BuildGiant(SurfaceTool st, TribeType tribe, UnitPalette p) {
    // Slightly tucked width (1.30x) and towering height (1.42x)
    const float sx = 1.28f;
    const float sy = 1.42f;
    Vector3 G(float x, float y, float z) => new(x * sx, y * sy, z * sx);

    // Massive grounded iron-shod boots
    MeshSculptor.AddBeveledBox(st, G(0.062f, 0.044f, 0.012f), new Vector3(0.080f * sx, 0.088f * sy, 0.118f * sx),
      0.014f, p.LeatherDark);
    MeshSculptor.AddBeveledBox(st, G(-0.062f, 0.044f, 0.012f), new Vector3(0.080f * sx, 0.088f * sy, 0.118f * sx),
      0.014f, p.LeatherDark);
    MeshSculptor.AddBeveledBox(st, G(0.062f, 0.068f, 0.025f), new Vector3(0.084f * sx, 0.028f * sy, 0.102f * sx),
      0.006f, p.Iron);
    MeshSculptor.AddBeveledBox(st, G(-0.062f, 0.068f, 0.025f), new Vector3(0.084f * sx, 0.028f * sy, 0.102f * sx),
      0.006f, p.Iron);

    // Legs & broad team waist cloth
    MeshSculptor.AddBox(st, G(0.060f, 0.105f, 0f), new Vector3(0.066f * sx, 0.072f * sy, 0.068f * sx), p.Leather);
    MeshSculptor.AddBox(st, G(-0.060f, 0.105f, 0f), new Vector3(0.066f * sx, 0.072f * sy, 0.068f * sx), p.Leather);

    // Massive barrel torso with team loin-cloth/sash & bare muscular skin chest
    MeshSculptor.AddLoftedProfileColored(st, new ProfileRing[] {
      new(G(0f, 0.095f, 0f), 0.122f * sx, 0.098f * sx),
      new(G(0f, 0.165f, 0f), 0.108f * sx, 0.088f * sx),
      new(G(0f, 0.285f, 0f), 0.126f * sx, 0.100f * sx),
      new(G(0f, 0.342f, 0f), 0.094f * sx, 0.078f * sx),
    }, new Color[] {
      p.TeamDark,
      p.Team,
      p.Skin,
      p.SkinShadow,
    }, 8, closedCaps: true);

    // Wide leather belt & gold giant buckle
    MeshSculptor.AddBeveledBox(st, G(0f, 0.168f, 0f), new Vector3(0.224f * sx, 0.036f * sy, 0.184f * sx), 0.008f,
      p.LeatherDark);
    MeshSculptor.AddBeveledBox(st, G(0f, 0.168f, 0.094f), new Vector3(0.062f * sx, 0.044f * sy, 0.018f * sx), 0.005f,
      p.Gold);

    // Leather X-strap chest harness with iron center ring
    MeshSculptor.AddBox(st, G(0f, 0.258f, 0.094f), new Vector3(0.23f * sx, 0.028f * sy, 0.016f * sx), p.LeatherDark,
      new Vector3(0f, 0f, 40f));
    MeshSculptor.AddBox(st, G(0f, 0.258f, 0.094f), new Vector3(0.23f * sx, 0.028f * sy, 0.016f * sx), p.LeatherDark,
      new Vector3(0f, 0f, -40f));
    MeshSculptor.AddBox(st, G(0f, 0.258f, 0.102f), new Vector3(0.048f * sx, 0.048f * sx, 0.018f * sx), p.Iron);

    // Thick arms with iron-studded wrist bracers
    MeshSculptor.AddBeveledBox(st, G(0.150f, 0.245f, 0.025f), new Vector3(0.072f * sx, 0.145f * sy, 0.074f * sx),
      0.014f, p.Skin, new Vector3(-16f, 0f, 10f));
    MeshSculptor.AddBeveledBox(st, G(-0.150f, 0.265f, 0.032f), new Vector3(0.072f * sx, 0.145f * sy, 0.074f * sx),
      0.014f, p.Skin, new Vector3(-42f, 0f, -12f));
    // Wrist bracers
    MeshSculptor.AddBeveledBox(st, G(0.158f, 0.205f, 0.045f), new Vector3(0.078f * sx, 0.046f * sy, 0.078f * sx),
      0.008f, p.Iron, new Vector3(-16f, 0f, 10f));
    MeshSculptor.AddBeveledBox(st, G(-0.162f, 0.272f, 0.078f), new Vector3(0.078f * sx, 0.046f * sy, 0.078f * sx),
      0.008f, p.Iron, new Vector3(-42f, 0f, -12f));

    // Massive titan head with stern brow & iron crown-helm
    var headCenter = G(0f, HEAD_CENTER_Y, 0f);
    MeshSculptor.AddBeveledBox(st, headCenter, new Vector3(0.195f, 0.195f, 0.195f) * 1.24f, 0.038f, p.Skin);
    MeshSculptor.AddBox(st, headCenter + new Vector3(0.056f, 0.012f, 0.122f), new Vector3(0.034f, 0.040f, 0.014f),
      p.EyeDark, applyAo: false);
    MeshSculptor.AddBox(st, headCenter + new Vector3(-0.056f, 0.012f, 0.122f), new Vector3(0.034f, 0.040f, 0.014f),
      p.EyeDark, applyAo: false);
    // Stern brow bar
    MeshSculptor.AddBeveledBox(st, headCenter + new Vector3(0f, 0.052f, 0.118f), new Vector3(0.178f, 0.028f, 0.026f),
      0.006f, p.SkinShadow);

    // Titan iron crown-helm with tribe crest jewel
    var crownBase = headCenter + new Vector3(0f, 0.115f, 0f);
    MeshSculptor.AddBeveledBox(st, crownBase, new Vector3(0.256f, 0.072f, 0.256f), 0.016f, p.Iron);
    for (var i = 0; i < 4; i++) {
      var a = (i * MathF.PI * 0.5f) + (MathF.PI * 0.25f);
      var sp = crownBase + new Vector3(MathF.Cos(a) * 0.105f, 0.068f, MathF.Sin(a) * 0.105f);
      MeshSculptor.AddPyramid(st, sp, 4, 0.036f, 0.078f, i < 2 ? p.Gold : p.Iron);
    }
    MeshSculptor.AddBox(st, crownBase + new Vector3(0f, 0.005f, 0.134f), new Vector3(0.048f, 0.048f, 0.022f), p.Team);
    // Compact tribe badge crown topping the giant helm
    AddTribeHeadgear(st, crownBase + new Vector3(0f, 0.042f, 0f), 0.72f, tribe, p);

    // Massive iron-banded oak war-club
    var clubBase = G(-0.168f, 0.265f, 0.088f);
    var clubEuler = new Vector3(24f, 0f, -14f);
    MeshSculptor.AddFrustum(st, clubBase + new Vector3(-0.042f, 0.215f, 0.085f), 7, 0.076f, 0.026f, 0.48f, p.Wood,
      clubEuler);
    MeshSculptor.AddFrustum(st, clubBase + new Vector3(-0.056f, 0.285f, 0.115f), 7, 0.080f, 0.064f, 0.034f, p.Iron,
      clubEuler);
    MeshSculptor.AddFrustum(st, clubBase + new Vector3(-0.072f, 0.365f, 0.148f), 7, 0.084f, 0.072f, 0.034f, p.Iron,
      clubEuler);
    MeshSculptor.AddBox(st, clubBase + new Vector3(-0.095f, 0.365f, 0.215f), new Vector3(0.028f, 0.028f, 0.040f),
      p.SteelLight, clubEuler);
    MeshSculptor.AddBox(st, clubBase + new Vector3(-0.015f, 0.365f, 0.148f), new Vector3(0.040f, 0.028f, 0.028f),
      p.SteelLight, clubEuler);
  }

  // =========================================================================
  // Shared Hero & Mount Builders
  // =========================================================================

  private static void AddHeroBoots(SurfaceTool st, UnitPalette p, Vector3 origin, float scale) {
    var bSize = new Vector3(0.072f, 0.084f, 0.105f) * scale;
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0.058f, 0.042f, 0.010f), bSize, 0.012f * scale, p.LeatherDark);
    MeshSculptor.AddBeveledBox(st, S(origin, scale, -0.058f, 0.042f, 0.010f), bSize, 0.012f * scale, p.LeatherDark);
    // Trouser connectors
    var lSize = new Vector3(0.058f, 0.048f, 0.062f) * scale;
    MeshSculptor.AddBox(st, S(origin, scale, 0.058f, 0.094f, 0f), lSize, p.DarkCloth);
    MeshSculptor.AddBox(st, S(origin, scale, -0.058f, 0.094f, 0f), lSize, p.DarkCloth);
  }

  private static void AddHeroBody(
    SurfaceTool st,
    UnitPalette p,
    Vector3 origin,
    float scale,
    bool armored,
    bool includeLegs,
    Vector3 leftArmEuler,
    Vector3 rightArmEuler) {
    if (includeLegs) {
      AddHeroBoots(st, p, origin, scale);
    }

    var bodyColor = armored ? p.Steel : p.Team;
    var hemColor = armored ? p.Iron : p.TeamDark;
    var trimColor = armored ? p.Gold : p.TeamLight;

    // Beveled trapezoid tunic / armor torso
    MeshSculptor.AddLoftedProfileColored(st, new ProfileRing[] {
      new(S(origin, scale, 0f, 0.088f, 0f), 0.108f * scale, 0.084f * scale),
      new(S(origin, scale, 0f, 0.155f, 0f), 0.094f * scale, 0.074f * scale),
      new(S(origin, scale, 0f, 0.285f, 0f), 0.104f * scale, 0.082f * scale),
      new(S(origin, scale, 0f, 0.335f, 0f), 0.078f * scale, 0.062f * scale),
    }, new Color[] {
      hemColor,
      p.Team,
      bodyColor,
      trimColor,
    }, 8, closedCaps: true);

    // Belt and gold buckle
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0f, 0.162f, 0f),
      new Vector3(0.206f, 0.032f, 0.164f) * scale, 0.006f * scale, p.LeatherDark);
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0f, 0.162f, 0.083f),
      new Vector3(0.048f, 0.038f, 0.014f) * scale, 0.004f * scale, p.Gold);

    // Bright shoulder collar trim
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0f, 0.324f, 0f),
      new Vector3(0.188f, 0.026f, 0.152f) * scale, 0.007f * scale, trimColor);

    // Short back cape tab for visual depth from rear camera angles
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0f, 0.215f, -0.092f),
      new Vector3(0.135f, 0.195f, 0.018f) * scale, 0.005f * scale, p.TeamDark, new Vector3(12f, 0f, 0f));

    // Stubby posed arms with small hands
    var armSize = new Vector3(0.062f, 0.125f, 0.062f) * scale;
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0.134f, 0.242f, 0.022f), armSize, 0.011f * scale,
      bodyColor, leftArmEuler);
    MeshSculptor.AddBeveledBox(st, S(origin, scale, -0.134f, 0.242f, 0.022f), armSize, 0.011f * scale,
      bodyColor, rightArmEuler);
    var fistSize = new Vector3(0.046f, 0.046f, 0.046f) * scale;
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0.145f, 0.228f, 0.072f), fistSize, 0.010f * scale, p.Skin);
    MeshSculptor.AddBeveledBox(st, S(origin, scale, -0.145f, 0.228f, 0.072f), fistSize, 0.010f * scale, p.Skin);

    // Beveled steel shoulder guards and chest plate ridge for armored classes
    if (armored) {
      MeshSculptor.AddBeveledBox(st, S(origin, scale, 0f, 0.265f, 0.078f),
        new Vector3(0.138f, 0.105f, 0.022f) * scale, 0.008f * scale, p.SteelLight);
      MeshSculptor.AddBeveledBox(st, S(origin, scale, 0f, 0.265f, 0.090f),
        new Vector3(0.040f, 0.092f, 0.010f) * scale, 0.003f * scale, p.Team);
      var guardSize = new Vector3(0.078f, 0.066f, 0.098f) * scale;
      MeshSculptor.AddBeveledBox(st, S(origin, scale, 0.128f, 0.305f, 0.0f), guardSize, 0.014f * scale, p.SteelLight,
        new Vector3(0f, 0f, -18f));
      MeshSculptor.AddBeveledBox(st, S(origin, scale, -0.128f, 0.305f, 0.0f), guardSize, 0.014f * scale, p.SteelLight,
        new Vector3(0f, 0f, 18f));
    }
  }

  private static void AddHeroHead(SurfaceTool st, UnitPalette p, Vector3 origin, float scale) {
    // Neck connector
    MeshSculptor.AddFrustum(st, S(origin, scale, 0f, 0.340f, 0f), 6, 0.048f * scale, 0.056f * scale, 0.028f * scale,
      p.SkinShadow);

    // Beveled cube head facing +Z
    MeshSculptor.AddBeveledBox(st, S(origin, scale, 0f, HEAD_CENTER_Y, 0f),
      new Vector3(HEAD_SIZE, HEAD_SIZE, HEAD_SIZE) * scale, 0.032f * scale, p.Skin);

    // Crisp dark geometric eyes facing +Z
    var eyeSize = new Vector3(0.028f, 0.036f, 0.012f) * scale;
    MeshSculptor.AddBox(st, S(origin, scale, 0.044f, 0.445f, 0.098f), eyeSize, p.EyeDark, applyAo: false);
    MeshSculptor.AddBox(st, S(origin, scale, -0.044f, 0.445f, 0.098f), eyeSize, p.EyeDark, applyAo: false);
  }

  private static void AddHorseMount(SurfaceTool st, float s, Color coat, UnitPalette p, bool armored) {
    var maneColor = coat.Darkened(0.45f);
    var hoofColor = p.LeatherDark;
    Vector3 H(float x, float y, float z) => new(x * s, y * s, z * s);

    // 4 trotting legs grounded flush at Y = 0
    (float X, float Z, float Tilt)[] legs = [
      (0.068f, 0.115f, -12f),
      (-0.068f, 0.115f, 8f),
      (0.068f, -0.118f, 10f),
      (-0.068f, -0.118f, -10f),
    ];
    foreach (var leg in legs) {
      MeshSculptor.AddBeveledBox(st, H(leg.X, 0.018f, leg.Z), new Vector3(0.044f, 0.036f, 0.048f) * s, 0.006f * s,
        hoofColor);
      MeshSculptor.AddBeveledBox(st, H(leg.X, 0.105f, leg.Z), new Vector3(0.040f, 0.165f, 0.042f) * s, 0.008f * s,
        coat, new Vector3(leg.Tilt, 0f, 0f));
    }

    // Muscular sculpted barrel torso oriented along Z using perpendicular cross-sections
    AddEllipticalTube(st, new Vector3[] {
      H(0f, 0.255f, -0.172f),
      H(0f, 0.265f, -0.105f),
      H(0f, 0.260f, 0.0f),
      H(0f, 0.272f, 0.115f),
      H(0f, 0.272f, 0.170f),
    }, new Vector2[] {
      new(0.064f * s, 0.070f * s),
      new(0.102f * s, 0.096f * s),
      new(0.098f * s, 0.092f * s),
      new(0.104f * s, 0.098f * s),
      new(0.058f * s, 0.062f * s),
    }, 8, coat);

    // Arched neck rising to head
    AddEllipticalTube(st, new Vector3[] {
      H(0f, 0.295f, 0.120f),
      H(0f, 0.375f, 0.162f),
      H(0f, 0.432f, 0.185f),
    }, new Vector2[] {
      new(0.062f * s, 0.070f * s),
      new(0.052f * s, 0.058f * s),
      new(0.044f * s, 0.048f * s),
    }, 7, coat);

    // Flowing mane ridge
    MeshSculptor.AddBeveledBox(st, H(0f, 0.388f, 0.128f), new Vector3(0.026f, 0.135f, 0.042f) * s, 0.006f * s,
      maneColor, new Vector3(-28f, 0f, 0f));

    // Tapered head & snout facing +Z
    AddEllipticalTube(st, new Vector3[] {
      H(0f, 0.435f, 0.170f),
      H(0f, 0.415f, 0.235f),
      H(0f, 0.392f, 0.288f),
    }, new Vector2[] {
      new(0.048f * s, 0.052f * s),
      new(0.040f * s, 0.042f * s),
      new(0.028f * s, 0.028f * s),
    }, 6, coat);

    // Ears
    MeshSculptor.AddPyramid(st, H(0.032f, 0.492f, 0.172f), 4, 0.016f * s, 0.052f * s, coat,
      new Vector3(-12f, 0f, -14f));
    MeshSculptor.AddPyramid(st, H(-0.032f, 0.492f, 0.172f), 4, 0.016f * s, 0.052f * s, coat,
      new Vector3(-12f, 0f, 14f));

    // Crisp horse eyes
    MeshSculptor.AddBox(st, H(0.046f, 0.432f, 0.215f), new Vector3(0.010f, 0.016f, 0.016f) * s, p.EyeDark,
      applyAo: false);
    MeshSculptor.AddBox(st, H(-0.046f, 0.432f, 0.215f), new Vector3(0.010f, 0.016f, 0.016f) * s, p.EyeDark,
      applyAo: false);

    // Tail
    AddCurvedTube(st, new Vector3[] {
      H(0f, 0.280f, -0.165f),
      H(0f, 0.205f, -0.215f),
      H(0f, 0.115f, -0.228f),
    }, new float[] { 0.022f * s, 0.032f * s, 0.016f * s }, 6, maneColor);

    // Team saddlecloth & leather saddle
    MeshSculptor.AddBeveledBox(st, H(0f, 0.288f, -0.020f), new Vector3(0.222f, 0.105f, 0.185f) * s, 0.012f * s,
      p.Team);
    MeshSculptor.AddBeveledBox(st, H(0f, 0.236f, -0.020f), new Vector3(0.228f, 0.018f, 0.192f) * s, 0.004f * s,
      p.Gold);
    MeshSculptor.AddBeveledBox(st, H(0f, 0.348f, -0.020f), new Vector3(0.140f, 0.036f, 0.125f) * s, 0.008f * s,
      p.LeatherDark);

    // Draped knight cloth armor & steel head guard
    if (armored) {
      MeshSculptor.AddBeveledBox(st, H(0f, 0.215f, -0.025f), new Vector3(0.236f, 0.145f, 0.305f) * s, 0.014f * s,
        p.TeamDark);
      MeshSculptor.AddBeveledBox(st, H(0f, 0.142f, -0.025f), new Vector3(0.240f, 0.022f, 0.310f) * s, 0.005f * s,
        p.Gold);
      // Front steel chest plate & head guard plate
      MeshSculptor.AddBeveledBox(st, H(0f, 0.285f, 0.158f), new Vector3(0.145f, 0.102f, 0.032f) * s, 0.008f * s,
        p.SteelLight);
      MeshSculptor.AddBeveledBox(st, H(0f, 0.432f, 0.242f), new Vector3(0.068f, 0.034f, 0.118f) * s, 0.006f * s,
        p.SteelLight, new Vector3(24f, 0f, 0f));
      // Small horse head plume
      AddCurvedTube(st, new Vector3[] {
        H(0f, 0.488f, 0.195f),
        H(0f, 0.542f, 0.178f),
        H(0f, 0.525f, 0.142f),
      }, new float[] { 0.014f * s, 0.028f * s, 0.010f * s }, 6, p.Team);
    }
  }

  // =========================================================================
  // All 12 Tribe Signature Headgear
  // =========================================================================

  private static void AddTribeHeadgear(
    SurfaceTool st,
    Vector3 headTop,
    float scale,
    TribeType tribe,
    UnitPalette p) {
    switch (tribe) {
      case TribeType.Imperius: AddImperiusHelm(st, headTop, scale, p); break;
      case TribeType.Bardur: AddBardurHelm(st, headTop, scale, p); break;
      case TribeType.Oumaji: AddOumajiTurban(st, headTop, scale, p); break;
      case TribeType.Kickoo: AddKickooFeathers(st, headTop, scale, p); break;
      case TribeType.Vengir: AddVengirHelm(st, headTop, scale, p); break;
      case TribeType.Elyrion: AddElyrionCirclet(st, headTop, scale, p); break;
      case TribeType.XinXi: AddXinXiHelm(st, headTop, scale, p); break;
      case TribeType.Zebasi: AddZebasiSunCrown(st, headTop, scale, p); break;
      case TribeType.Hoodrick: AddHoodrickHood(st, headTop, scale, p); break;
      case TribeType.AiMo: AddAiMoHat(st, headTop, scale, p); break;
      case TribeType.Quetzali: AddQuetzaliCrest(st, headTop, scale, p); break;
      case TribeType.Yadakk: AddYadakkFez(st, headTop, scale, p); break;
      default: AddImperiusHelm(st, headTop, scale, p); break;
    }
  }

  private static void AddImperiusHelm(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    MeshSculptor.AddLoftedProfile(st, new ProfileRing[] {
      new(P(0f, -0.025f, 0f), 0.112f * s, 0.112f * s),
      new(P(0f, 0.028f, 0f), 0.106f * s, 0.106f * s),
      new(P(0f, 0.068f, 0f), 0.068f * s, 0.068f * s),
    }, 8, p.SteelLight);
    MeshSculptor.AddBeveledBox(st, P(0f, -0.026f, 0.015f), new Vector3(0.228f, 0.026f, 0.215f) * s, 0.005f * s, p.Gold);
    // Side cheek guards
    MeshSculptor.AddBox(st, P(0.104f, -0.068f, 0.022f), new Vector3(0.022f, 0.072f, 0.072f) * s, p.Steel);
    MeshSculptor.AddBox(st, P(-0.104f, -0.068f, 0.022f), new Vector3(0.022f, 0.072f, 0.072f) * s, p.Steel);
    // Bold transverse Roman crest plume in vibrant crimson/team
    MeshSculptor.AddBox(st, P(0f, 0.078f, 0f), new Vector3(0.088f, 0.026f, 0.036f) * s, p.Gold);
    Vector3[] archPts = [
      P(-0.125f, 0.095f, 0f),
      P(-0.082f, 0.148f, 0f),
      P(0f, 0.172f, 0f),
      P(0.082f, 0.148f, 0f),
      P(0.125f, 0.095f, 0f),
    ];
    float[] archR = [0.026f * s, 0.038f * s, 0.044f * s, 0.038f * s, 0.026f * s];
    AddCurvedTube(st, archPts, archR, 6, p.Crimson.Lerp(p.Team, 0.35f));
  }

  private static void AddBardurHelm(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    MeshSculptor.AddLoftedProfile(st, new ProfileRing[] {
      new(P(0f, -0.024f, 0f), 0.114f * s, 0.114f * s),
      new(P(0f, 0.035f, 0f), 0.102f * s, 0.102f * s),
      new(P(0f, 0.078f, 0f), 0.052f * s, 0.052f * s),
    }, 8, p.Iron);
    MeshSculptor.AddBeveledBox(st, P(0f, -0.022f, 0f), new Vector3(0.232f, 0.028f, 0.232f) * s, 0.005f * s, p.Steel);
    // Nose guard bar
    MeshSculptor.AddBox(st, P(0f, -0.068f, 0.108f), new Vector3(0.024f, 0.078f, 0.016f) * s, p.Steel);

    // Twin curved Viking horns
    foreach (var side in new[] { 1f, -1f }) {
      MeshSculptor.AddFrustum(st, P(side * 0.112f, 0.018f, 0f), 6, 0.028f * s, 0.034f * s, 0.024f * s, p.Iron,
        new Vector3(0f, 0f, -side * 78f));
      Vector3[] hornPts = [
        P(side * 0.118f, 0.020f, 0f),
        P(side * 0.168f, 0.038f, 0.006f),
        P(side * 0.194f, 0.088f, 0.016f),
        P(side * 0.172f, 0.155f, 0.024f),
      ];
      float[] hornR = [0.026f * s, 0.022f * s, 0.015f * s, 0.006f * s];
      AddCurvedTube(st, hornPts, hornR, 6, p.Cream);
    }
  }

  private static void AddOumajiTurban(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    MeshSculptor.AddLoftedProfileColored(st, new ProfileRing[] {
      new(P(0f, -0.032f, 0f), 0.116f * s, 0.116f * s),
      new(P(0f, 0.018f, 0f), 0.142f * s, 0.136f * s),
      new(P(0f, 0.068f, 0f), 0.126f * s, 0.122f * s),
      new(P(0f, 0.105f, 0f), 0.064f * s, 0.064f * s),
    }, new Color[] { p.Cream, p.Team, p.Cream, p.TeamLight }, 8, closedCaps: true);

    // Forehead ruby jewel set in gold
    MeshSculptor.AddBeveledBox(st, P(0f, 0.018f, 0.136f), new Vector3(0.044f, 0.048f, 0.024f) * s, 0.006f * s, p.Gold);
    MeshSculptor.AddFacetedEllipsoid(st, P(0f, 0.020f, 0.150f), new Vector3(0.018f, 0.022f, 0.014f) * s, 6, 3, p.Crimson);
    // Cloth tail draped behind right side
    MeshSculptor.AddBeveledBox(st, P(0.088f, -0.065f, -0.102f), new Vector3(0.056f, 0.135f, 0.024f) * s, 0.006f * s,
      p.Cream, new Vector3(18f, 0f, -14f));
  }

  private static void AddKickooFeathers(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    // Woven headband with gold trim
    MeshSculptor.AddBeveledBox(st, P(0f, -0.018f, 0f), new Vector3(0.214f, 0.044f, 0.214f) * s, 0.010f * s, p.Team);
    MeshSculptor.AddBeveledBox(st, P(0f, -0.002f, 0f), new Vector3(0.218f, 0.014f, 0.218f) * s, 0.003f * s, p.Gold);
    MeshSculptor.AddBeveledBox(st, P(0f, 0.016f, 0f), new Vector3(0.184f, 0.036f, 0.184f) * s, 0.014f * s, p.WoodDark);

    // 3 fanned tropical parrot feathers
    AddFeather(st, P(0f, 0.095f, 0.015f), 0.048f * s, 0.155f * s, p.Emerald, new Vector3(-8f, 0f, 0f));
    AddFeather(st, P(0.058f, 0.082f, 0.010f), 0.044f * s, 0.140f * s, p.Gold, new Vector3(-8f, 0f, -28f));
    AddFeather(st, P(-0.058f, 0.082f, 0.010f), 0.044f * s, 0.140f * s, p.Crimson, new Vector3(-8f, 0f, 28f));
  }

  private static void AddVengirHelm(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    var obsidian = p.DarkCloth.Darkened(0.18f);
    MeshSculptor.AddLoftedProfile(st, new ProfileRing[] {
      new(P(0f, -0.030f, 0f), 0.114f * s, 0.116f * s),
      new(P(0f, 0.035f, 0f), 0.106f * s, 0.106f * s),
      new(P(0f, 0.082f, 0f), 0.056f * s, 0.056f * s),
    }, 6, obsidian);
    // Angular visor overhang with crimson slit glint
    MeshSculptor.AddBeveledBox(st, P(0f, -0.042f, 0.088f), new Vector3(0.205f, 0.036f, 0.068f) * s, 0.008f * s,
      obsidian, new Vector3(12f, 0f, 0f));
    MeshSculptor.AddBox(st, P(0f, -0.062f, 0.108f), new Vector3(0.125f, 0.012f, 0.012f) * s, p.Crimson, applyAo: false);

    // Sharp aggressive obsidian spikes/horns
    foreach (var side in new[] { 1f, -1f }) {
      MeshSculptor.AddPyramid(st, P(side * 0.118f, 0.075f, 0f), 4, 0.032f * s, 0.135f * s, obsidian,
        new Vector3(-10f, 0f, -side * 34f));
    }
    MeshSculptor.AddPyramid(st, P(0f, 0.115f, -0.01f), 4, 0.028f * s, 0.095f * s, p.Iron);
  }

  private static void AddElyrionCirclet(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    // Delicate silver circlet
    MeshSculptor.AddBeveledBox(st, P(0f, -0.022f, 0f), new Vector3(0.212f, 0.028f, 0.212f) * s, 0.006f * s,
      p.SteelLight);
    MeshSculptor.AddPyramid(st, P(0f, 0.026f, 0.102f), 4, 0.032f * s, 0.078f * s, p.SteelLight);
    // Glowing cyan forehead gem
    AddGlowingCrystal(st, P(0f, 0.008f, 0.118f), 0.022f * s, 0.036f * s, p.GlowCyan);
    // Hair cap softly blended with team color
    MeshSculptor.AddBeveledBox(st, P(0f, 0.012f, -0.012f), new Vector3(0.188f, 0.048f, 0.188f) * s, 0.018f * s, p.Team);

    // Pointed elf ears at sides of head
    foreach (var side in new[] { 1f, -1f }) {
      MeshSculptor.AddPyramid(st, P(side * 0.125f, -0.088f, -0.008f), 4, 0.026f * s, 0.090f * s, p.Skin,
        new Vector3(-16f, 0f, -side * 76f));
    }
  }

  private static void AddXinXiHelm(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    var lacquer = p.DarkCloth.Lerp(p.TeamDark, 0.35f);
    MeshSculptor.AddLoftedProfile(st, new ProfileRing[] {
      new(P(0f, -0.020f, 0f), 0.116f * s, 0.116f * s),
      new(P(0f, 0.035f, 0f), 0.102f * s, 0.102f * s),
      new(P(0f, 0.076f, 0f), 0.048f * s, 0.048f * s),
    }, 8, lacquer);
    // Tiered neck-guard flaps curving out on back and sides
    MeshSculptor.AddBeveledBox(st, P(0f, -0.048f, -0.098f), new Vector3(0.245f, 0.032f, 0.078f) * s, 0.006f * s,
      lacquer, new Vector3(28f, 0f, 0f));
    MeshSculptor.AddBeveledBox(st, P(0.118f, -0.052f, -0.020f), new Vector3(0.058f, 0.028f, 0.165f) * s, 0.005f * s,
      p.Team, new Vector3(0f, 0f, -38f));
    MeshSculptor.AddBeveledBox(st, P(-0.118f, -0.052f, -0.020f), new Vector3(0.058f, 0.028f, 0.165f) * s, 0.005f * s,
      p.Team, new Vector3(0f, 0f, 38f));

    // Gleaming golden crescent crest built from two curved lofted arms
    MeshSculptor.AddBox(st, P(0f, 0.012f, 0.112f), new Vector3(0.042f, 0.042f, 0.020f) * s, p.Gold);
    foreach (var side in new[] { 1f, -1f }) {
      Vector3[] armPts = [
        P(side * 0.010f, 0.018f, 0.116f),
        P(side * 0.072f, 0.042f, 0.116f),
        P(side * 0.122f, 0.105f, 0.112f),
        P(side * 0.132f, 0.168f, 0.108f),
      ];
      float[] armR = [0.014f * s, 0.018f * s, 0.014f * s, 0.005f * s];
      AddCurvedTube(st, armPts, armR, 5, p.Gold);
    }
  }

  private static void AddZebasiSunCrown(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    // Warm woven headband crown
    MeshSculptor.AddBeveledBox(st, P(0f, -0.018f, 0f), new Vector3(0.214f, 0.048f, 0.214f) * s, 0.010f * s, p.Team);
    MeshSculptor.AddBeveledBox(st, P(0f, -0.012f, 0f), new Vector3(0.218f, 0.016f, 0.218f) * s, 0.004f * s, p.Gold);
    // Radiant golden savanna sun-disc halo behind brow
    var discCenter = P(0f, 0.058f, -0.035f);
    MeshSculptor.AddFrustum(st, discCenter, 10, 0.118f * s, 0.118f * s, 0.024f * s, p.Gold, new Vector3(90f, 0f, 0f));
    for (var i = 0; i < 7; i++) {
      var a = Mathf.DegToRad(-15f + (i * 35f));
      var rPos = discCenter + new Vector3(MathF.Cos(a) * 0.145f * s, MathF.Sin(a) * 0.145f * s, 0f);
      MeshSculptor.AddPyramid(st, rPos, 4, 0.022f * s, 0.068f * s, i % 2 == 0 ? p.Gold : p.Saffron,
        new Vector3(0f, 0f, Mathf.RadToDeg(a) - 90f));
    }
  }

  private static void AddHoodrickHood(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    var hoodColor = p.Emerald.Darkened(0.22f).Lerp(p.Team, 0.45f);
    MeshSculptor.AddLoftedProfile(st, new ProfileRing[] {
      new(P(0f, -0.028f, 0f), 0.122f * s, 0.124f * s),
      new(P(0f, 0.028f, -0.015f), 0.106f * s, 0.118f * s),
      new(P(0f, 0.088f, -0.058f), 0.064f * s, 0.072f * s),
      new(P(0f, 0.112f, -0.135f), 0.020f * s, 0.024f * s),
    }, 8, hoodColor);
    MeshSculptor.AddBeveledBox(st, P(0f, -0.022f, 0.025f), new Vector3(0.228f, 0.028f, 0.195f) * s, 0.008f * s,
      p.Leather);
    // Jaunty angled white-gold feather on right side
    AddFeather(st, P(-0.118f, 0.068f, 0.012f), 0.036f * s, 0.145f * s, p.Cream, new Vector3(-24f, 0f, 26f));
  }

  private static void AddAiMoHat(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    var hatColor = p.Saffron.Lerp(p.Team, 0.32f);
    // Wide sculpted brim + tiered highland hat
    MeshSculptor.AddFrustum(st, P(0f, -0.012f, 0f), 8, 0.155f * s, 0.172f * s, 0.032f * s, hatColor);
    MeshSculptor.AddFrustum(st, P(0f, 0.030f, 0f), 8, 0.110f * s, 0.132f * s, 0.052f * s, p.Team);
    MeshSculptor.AddFrustum(st, P(0f, 0.078f, 0f), 8, 0.062f * s, 0.092f * s, 0.048f * s, hatColor);
    MeshSculptor.AddFacetedEllipsoid(st, P(0f, 0.122f, 0f), new Vector3(0.028f, 0.028f, 0.028f) * s, 6, 3, p.Gold);
  }

  private static void AddQuetzaliCrest(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    MeshSculptor.AddBeveledBox(st, P(0f, -0.016f, 0f), new Vector3(0.214f, 0.042f, 0.214f) * s, 0.008f * s, p.Gold);
    MeshSculptor.AddBox(st, P(0f, -0.016f, 0.112f), new Vector3(0.040f, 0.032f, 0.016f) * s, p.Turquoise);
    MeshSculptor.AddBeveledBox(st, P(0f, 0.018f, 0f), new Vector3(0.184f, 0.032f, 0.184f) * s, 0.012f * s, p.Emerald);

    // Ornate 5-feather Mayan fan crest
    Color[] fanColors = [p.Turquoise, p.Emerald, p.Gold, p.Emerald, p.Turquoise];
    for (var i = 0; i < 5; i++) {
      var deg = -54f + (i * 27f);
      var rad = Mathf.DegToRad(deg);
      var fPos = P(MathF.Sin(rad) * 0.095f, 0.095f + (MathF.Cos(rad) * 0.032f), -0.012f);
      AddFeather(st, fPos, 0.046f * s, (i == 2 ? 0.165f : 0.145f) * s, fanColors[i], new Vector3(-6f, 0f, -deg));
    }
  }

  private static void AddYadakkFez(SurfaceTool st, Vector3 top, float s, UnitPalette p) {
    Vector3 P(float x, float y, float z) => top + (new Vector3(x, y, z) * s);
    var fezColor = p.Crimson.Lerp(p.Team, 0.35f);
    MeshSculptor.AddBeveledBox(st, P(0f, -0.016f, 0f), new Vector3(0.208f, 0.028f, 0.208f) * s, 0.006f * s,
      p.DarkCloth);
    MeshSculptor.AddFrustum(st, P(0f, 0.062f, 0f), 8, 0.078f * s, 0.104f * s, 0.132f * s, fezColor);
    // Golden tassel draped cleanly down right side
    MeshSculptor.AddBox(st, P(-0.042f, 0.132f, 0f), new Vector3(0.088f, 0.014f, 0.014f) * s, p.Gold);
    MeshSculptor.AddBox(st, P(-0.095f, 0.065f, 0f), new Vector3(0.016f, 0.125f, 0.016f) * s, p.Gold,
      new Vector3(0f, 0f, -12f));
    MeshSculptor.AddFrustum(st, P(-0.108f, -0.008f, 0f), 6, 0.014f * s, 0.026f * s, 0.048f * s, p.Gold);
  }

  // =========================================================================
  // Naval Fleet (Seated directly in water at Y = 0)
  // =========================================================================

  private static void BuildRaft(SurfaceTool st, TribeType tribe, UnitPalette p) {
    // 5 lashed rough wooden logs seated flush at Y = 0
    float[] lx = [-0.140f, -0.070f, 0f, 0.070f, 0.140f];
    float[] lengths = [0.40f, 0.46f, 0.50f, 0.46f, 0.40f];
    for (var i = 0; i < lx.Length; i++) {
      MeshSculptor.AddFrustum(st, new Vector3(lx[i], 0.036f, 0f), 6, 0.035f, 0.035f, lengths[i],
        i % 2 == 0 ? p.Wood : p.WoodDark, new Vector3(90f, 0f, 0f));
    }
    // Cross-ties and rope lashings
    MeshSculptor.AddBox(st, new Vector3(0f, 0.066f, 0.12f), new Vector3(0.32f, 0.022f, 0.032f), p.WoodLight);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.066f, -0.12f), new Vector3(0.32f, 0.022f, 0.032f), p.WoodLight);
    foreach (var x in new[] { -0.14f, 0.14f }) {
      foreach (var z in new[] { -0.12f, 0.12f }) {
        MeshSculptor.AddBox(st, new Vector3(x, 0.056f, z), new Vector3(0.052f, 0.048f, 0.048f), p.Rope);
      }
    }

    // Small mast with tiny team pennant
    MeshSculptor.AddBox(st, new Vector3(0.115f, 0.255f, 0.095f), new Vector3(0.018f, 0.36f, 0.018f), p.WoodDark);
    AddPennant(st, new Vector3(0.115f, 0.405f, 0.095f), 0.125f, 0.078f, p.Team, new Vector3(0f, 90f, 0f));

    // Small passenger hero in tribe headgear holding an oar
    var passengerOrigin = new Vector3(-0.022f, 0.072f, -0.020f);
    const float ps = 0.72f;
    AddHeroBody(st, p, passengerOrigin, ps, armored: false, includeLegs: true,
      leftArmEuler: new Vector3(-36f, -12f, 8f), rightArmEuler: new Vector3(-48f, 8f, -10f));
    AddHeroHead(st, p, passengerOrigin, ps);
    AddTribeHeadgear(st, S(passengerOrigin, ps, 0f, HEAD_TOP_Y, 0f), ps, tribe, p);

    // Slanted wooden oar
    MeshSculptor.AddBox(st, new Vector3(-0.148f, 0.185f, 0.045f), new Vector3(0.018f, 0.34f, 0.018f), p.WoodLight,
      new Vector3(18f, 0f, 38f));
    MeshSculptor.AddBox(st, new Vector3(-0.242f, 0.068f, 0.095f), new Vector3(0.056f, 0.095f, 0.012f), p.Wood,
      new Vector3(18f, 0f, 38f));
  }

  private static void BuildScout(SurfaceTool st, UnitPalette p) {
    AddHull(st, length: 0.64f, beam: 0.165f, height: 0.14f, hullColor: p.Wood, trimColor: p.Team,
      deckColor: p.WoodLight, prowLift: 0.085f, sternLift: 0.068f);

    // Mast, yardarms, and crow's nest
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.435f, 0.015f), 6, 0.016f, 0.026f, 0.68f, p.WoodDark);
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.615f, 0.015f), 6, 0.052f, 0.042f, 0.045f, p.Wood);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.565f, 0.045f), new Vector3(0.32f, 0.020f, 0.020f), p.WoodDark);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.255f, 0.045f), new Vector3(0.30f, 0.018f, 0.018f), p.WoodDark);

    // Billowing curved white sail with bold team horizontal stripe
    AddBillowingSail(st, new Vector3(0f, 0.410f, 0.052f), 0.285f, 0.305f, 0.095f, p.Cream, p.Team);

    // Masthead team pennant
    AddPennant(st, new Vector3(0f, 0.745f, 0.015f), 0.155f, 0.072f, p.Team, new Vector3(0f, 90f, 0f));
  }

  private static void BuildRammer(SurfaceTool st, UnitPalette p) {
    // Sleek narrow war ship hull
    AddHull(st, length: 0.68f, beam: 0.148f, height: 0.135f, hullColor: p.WoodDark, trimColor: p.Team,
      deckColor: p.Wood, prowLift: 0.095f, sternLift: 0.115f);

    // Curved upturned dragon stern neck
    Vector3[] sternPts = [
      new(0f, 0.17f, -0.30f),
      new(0f, 0.28f, -0.33f),
      new(0f, 0.36f, -0.28f),
    ];
    float[] sternR = [0.036f, 0.028f, 0.016f];
    AddCurvedTube(st, sternPts, sternR, 6, p.WoodDark);

    // Huge spiked bronze prow ram
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.088f, 0.30f), 6, 0.052f, 0.064f, 0.054f, p.Bronze,
      new Vector3(90f, 0f, 0f));
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.088f, 0.37f), 4, 0.054f, 0.135f, p.Bronze,
      new Vector3(90f, 0f, 0f));

    // Row of painted round shields along both side rails
    float[] sz = [-0.16f, -0.05f, 0.06f, 0.17f];
    for (var i = 0; i < sz.Length; i++) {
      var z = sz[i];
      var leftColor = i % 2 == 0 ? p.Team : p.Gold;
      var rightColor = i % 2 == 0 ? p.Gold : p.Team;
      AddRoundShield(st, new Vector3(0.156f, 0.115f, z), 0.048f, leftColor, p.Iron,
        p.SteelLight, new Vector3(0f, 90f, 0f));
      AddRoundShield(st, new Vector3(-0.156f, 0.115f, z), 0.048f, rightColor, p.Iron,
        p.SteelLight, new Vector3(0f, -90f, 0f));
    }

    // Mast & striped square sail
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.41f, 0.01f), 6, 0.016f, 0.024f, 0.62f, p.WoodDark);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.53f, 0.04f), new Vector3(0.30f, 0.020f, 0.020f), p.WoodDark);
    AddBillowingSail(st, new Vector3(0f, 0.39f, 0.045f), 0.275f, 0.270f, 0.090f, p.Cream, p.Team);
    AddPennant(st, new Vector3(0f, 0.70f, 0.01f), 0.145f, 0.068f, p.Team, new Vector3(0f, 90f, 0f));
  }

  private static void BuildBomber(SurfaceTool st, UnitPalette p) {
    // Broad multi-deck ship hull
    AddHull(st, length: 0.70f, beam: 0.210f, height: 0.165f, hullColor: p.Wood, trimColor: p.Team,
      deckColor: p.WoodLight, prowLift: 0.075f, sternLift: 0.095f);

    // Raised stern castle with gold railing and glowing amber windows
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.225f, -0.185f), new Vector3(0.34f, 0.16f, 0.21f), 0.012f,
      p.WoodDark);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.308f, -0.185f), new Vector3(0.36f, 0.026f, 0.22f), 0.006f, p.Gold);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.285f, -0.285f), new Vector3(0.32f, 0.036f, 0.026f), 0.005f, p.Team);
    for (var i = -1; i <= 1; i++) {
      MeshSculptor.AddBox(st, new Vector3(i * 0.088f, 0.232f, -0.292f), new Vector3(0.048f, 0.048f, 0.012f),
        p.GlowAmber, applyAo: false);
    }

    // 4 broadside iron cannons (2 per side)
    foreach (var side in new[] { 1f, -1f }) {
      foreach (var z in new[] { -0.025f, 0.115f }) {
        AddCannon(st, new Vector3(side * 0.205f, 0.128f, z), new Vector3(0f, side * 90f, 0f), p);
      }
    }

    // Front angled wood spar
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.235f, 0.385f), 6, 0.012f, 0.024f, 0.22f, p.WoodDark,
      new Vector3(58f, 0f, 0f));

    // Twin masts with billowing striped sails
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.48f, -0.04f), 6, 0.018f, 0.028f, 0.78f, p.WoodDark);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.65f, -0.01f), new Vector3(0.35f, 0.020f, 0.020f), p.WoodDark);
    AddBillowingSail(st, new Vector3(0f, 0.49f, -0.002f), 0.32f, 0.31f, 0.105f, p.Cream, p.Team);
    AddPennant(st, new Vector3(0f, 0.84f, -0.04f), 0.17f, 0.075f, p.Team, new Vector3(0f, 90f, 0f));

    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.39f, 0.18f), 6, 0.014f, 0.022f, 0.56f, p.WoodDark);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.52f, 0.21f), new Vector3(0.25f, 0.018f, 0.018f), p.WoodDark);
    AddBillowingSail(st, new Vector3(0f, 0.395f, 0.216f), 0.23f, 0.23f, 0.078f, p.Cream, p.Team);
    AddPennant(st, new Vector3(0f, 0.65f, 0.18f), 0.12f, 0.058f, p.Team, new Vector3(0f, 90f, 0f));
  }

  private static void BuildJuggernaut(SurfaceTool st, UnitPalette p) {
    // Colossal riveted steel armored hull
    AddHull(st, length: 0.74f, beam: 0.235f, height: 0.185f, hullColor: p.Iron, trimColor: p.Team,
      deckColor: p.Steel, prowLift: 0.055f, sternLift: 0.045f);

    // Massive spiked steel prow ram
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.105f, 0.325f), new Vector3(0.165f, 0.140f, 0.085f), 0.014f,
      p.Steel);
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.100f, 0.395f), 4, 0.082f, 0.125f, p.SteelLight,
      new Vector3(90f, 0f, 0f));

    // Heavy sloped armored cabin (axis-aligned rectangle via 45-degree ring angle offset)
    MeshSculptor.AddLoftedProfileColored(st, new ProfileRing[] {
      new(new Vector3(0f, 0.175f, 0f), 0.205f, 0.235f, 4, MathF.PI * 0.25f),
      new(new Vector3(0f, 0.305f, 0f), 0.165f, 0.195f, 4, MathF.PI * 0.25f),
    }, new Color[] { p.Iron, p.Steel }, 4, closedCaps: true, offset: new Vector3(0f, 0f, -0.02f));

    // Armored bridge with glowing amber viewing slits
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.365f, -0.045f), new Vector3(0.19f, 0.105f, 0.16f), 0.012f,
      p.Iron);
    MeshSculptor.AddBox(st, new Vector3(0f, 0.378f, 0.038f), new Vector3(0.135f, 0.020f, 0.012f), p.GlowAmber,
      applyAo: false);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, 0.312f, -0.02f), new Vector3(0.32f, 0.024f, 0.36f), 0.005f, p.Team);

    // Twin iron smokestacks
    foreach (var z in new[] { -0.095f, -0.015f }) {
      MeshSculptor.AddFrustum(st, new Vector3(0f, 0.485f, z), 8, 0.034f, 0.042f, 0.165f, p.Iron);
      MeshSculptor.AddFrustum(st, new Vector3(0f, 0.562f, z), 8, 0.038f, 0.036f, 0.022f, p.DarkCloth);
      MeshSculptor.AddFrustum(st, new Vector3(0f, 0.515f, z), 8, 0.040f, 0.042f, 0.026f, p.Team);
    }

    // Forward deck turret gun + side cannons
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.235f, 0.215f), 8, 0.068f, 0.078f, 0.068f, p.Steel);
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.245f, 0.305f), 6, 0.018f, 0.026f, 0.16f, p.DarkCloth,
      new Vector3(90f, 0f, 0f));
    foreach (var side in new[] { 1f, -1f }) {
      AddCannon(st, new Vector3(side * 0.225f, 0.138f, 0.05f), new Vector3(0f, side * 90f, 0f), p);
      AddCannon(st, new Vector3(side * 0.225f, 0.138f, -0.10f), new Vector3(0f, side * 90f, 0f), p);
    }

    // Rear mast with bold war banner
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.525f, -0.225f), 6, 0.016f, 0.024f, 0.52f, p.Steel);
    AddPennant(st, new Vector3(0f, 0.725f, -0.225f), 0.22f, 0.125f, p.Team, new Vector3(0f, 90f, 0f));
  }

  private static void BuildDinghy(SurfaceTool st, UnitPalette p) {
    AddHull(st, length: 0.48f, beam: 0.135f, height: 0.105f, hullColor: p.WoodDark, trimColor: p.Team,
      deckColor: p.WoodLight, prowLift: 0.065f, sternLift: 0.055f);

    // Small angled mast & tattered slate/team sail
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.285f, 0.01f), 6, 0.012f, 0.018f, 0.44f, p.WoodDark,
      new Vector3(-6f, 0f, 0f));
    AddBillowingSail(st, new Vector3(0f, 0.305f, 0.040f), 0.205f, 0.215f, 0.072f, p.DarkCloth.Lightened(0.18f), p.Team);
    AddPennant(st, new Vector3(0f, 0.495f, -0.012f), 0.115f, 0.052f, p.Team, new Vector3(0f, 90f, 0f));
  }

  private static void BuildPirate(SurfaceTool st, UnitPalette p) {
    var charred = p.DarkCloth.Darkened(0.12f);
    AddHull(st, length: 0.52f, beam: 0.145f, height: 0.118f, hullColor: charred, trimColor: p.Team,
      deckColor: p.WoodDark, prowLift: 0.082f, sternLift: 0.072f);

    // Small brass prow spike
    MeshSculptor.AddPyramid(st, new Vector3(0f, 0.095f, 0.31f), 4, 0.036f, 0.115f, p.Bronze,
      new Vector3(90f, 0f, 0f));

    // Angled dark mast & tattered dark charcoal sail with skull-and-bones emblem
    MeshSculptor.AddFrustum(st, new Vector3(0f, 0.325f, 0.01f), 6, 0.014f, 0.020f, 0.50f, p.WoodDark,
      new Vector3(-5f, 0f, 0f));
    AddBillowingSail(st, new Vector3(0f, 0.340f, 0.042f), 0.235f, 0.235f, 0.080f, charred, p.DarkCloth);

    // Simple crisp geometric skull-and-crossbones emblem on front of sail
    var emCenter = new Vector3(0f, 0.345f, 0.136f);
    MeshSculptor.AddBox(st, emCenter + new Vector3(0f, 0.022f, 0f), new Vector3(0.052f, 0.048f, 0.014f), p.Cream,
      applyAo: false);
    MeshSculptor.AddBox(st, emCenter + new Vector3(0f, -0.010f, 0f), new Vector3(0.032f, 0.020f, 0.014f), p.Cream,
      applyAo: false);
    MeshSculptor.AddBox(st, emCenter + new Vector3(0f, -0.030f, 0f), new Vector3(0.098f, 0.014f, 0.012f), p.Cream,
      new Vector3(0f, 0f, 24f), applyAo: false);
    MeshSculptor.AddBox(st, emCenter + new Vector3(0f, -0.030f, 0f), new Vector3(0.098f, 0.014f, 0.012f), p.Cream,
      new Vector3(0f, 0f, -24f), applyAo: false);

    AddPennant(st, new Vector3(0f, 0.555f, -0.010f), 0.135f, 0.062f, p.Crimson.Lerp(p.Team, 0.4f),
      new Vector3(0f, 90f, 0f));
  }

  // =========================================================================
  // Reusable Sculpted Sub-Helpers
  // =========================================================================

  private static void AddHull(
    SurfaceTool st,
    float length,
    float beam,
    float height,
    Color hullColor,
    Color trimColor,
    Color deckColor,
    float prowLift,
    float sternLift) {
    var halfL = length * 0.5f;
    var deckY = height * 0.78f;
    var bottomColor = hullColor.Darkened(0.24f);

    // 5-station sculpted V-hull along Z seated cleanly at Y = 0
    (float Z, float KeelY, float BilgeY, float RailY, float KeelW, float BilgeW, float RailW)[] stations = [
      (-halfL, height * 0.68f + (sternLift * 0.65f), height * 0.85f + (sternLift * 0.80f), height + sternLift, 0.008f, 0.016f, 0.022f),
      (-halfL * 0.62f, 0.020f, height * 0.42f, height + (sternLift * 0.28f), beam * 0.36f, beam * 0.70f, beam * 0.80f),
      (0f, 0.00f, height * 0.36f, height, beam * 0.54f, beam * 0.90f, beam),
      (halfL * 0.62f, 0.020f, height * 0.42f, height + (prowLift * 0.28f), beam * 0.34f, beam * 0.66f, beam * 0.78f),
      (halfL, height * 0.66f + (prowLift * 0.65f), height * 0.84f + (prowLift * 0.80f), height + prowLift, 0.006f, 0.014f, 0.018f),
    ];

    for (var i = 0; i < stations.Length - 1; i++) {
      var s0 = stations[i];
      var s1 = stations[i + 1];

      var kl0 = new Vector3(-s0.KeelW, s0.KeelY, s0.Z);
      var kr0 = new Vector3(s0.KeelW, s0.KeelY, s0.Z);
      var bl0 = new Vector3(-s0.BilgeW, s0.BilgeY, s0.Z);
      var br0 = new Vector3(s0.BilgeW, s0.BilgeY, s0.Z);
      var rl0 = new Vector3(-s0.RailW, s0.RailY, s0.Z);
      var rr0 = new Vector3(s0.RailW, s0.RailY, s0.Z);

      var kl1 = new Vector3(-s1.KeelW, s1.KeelY, s1.Z);
      var kr1 = new Vector3(s1.KeelW, s1.KeelY, s1.Z);
      var bl1 = new Vector3(-s1.BilgeW, s1.BilgeY, s1.Z);
      var br1 = new Vector3(s1.BilgeW, s1.BilgeY, s1.Z);
      var rl1 = new Vector3(-s1.RailW, s1.RailY, s1.Z);
      var rr1 = new Vector3(s1.RailW, s1.RailY, s1.Z);

      // Flat bottom keel band
      MeshSculptor.AddFlatQuad(st, kl0, kr0, kr1, kl1, Vector3.Down, bottomColor);
      // Lower curved plank bilge
      MeshSculptor.AddFlatQuad(st, bl0, kl0, kl1, bl1, new Vector3(-1f, -0.55f, 0f), bottomColor);
      MeshSculptor.AddFlatQuad(st, kr0, br0, br1, kr1, new Vector3(1f, -0.55f, 0f), bottomColor);
      // Upper hull wall
      MeshSculptor.AddFlatQuad(st, rl0, bl0, bl1, rl1, Vector3.Left, hullColor);
      MeshSculptor.AddFlatQuad(st, br0, rr0, rr1, br1, Vector3.Right, hullColor);
      // Flat deck / top cap sealing hull interior
      var dl0 = new Vector3(-s0.RailW, Mathf.Min(s0.RailY, deckY + (s0.RailY - height) * 0.45f), s0.Z);
      var dr0 = new Vector3(s0.RailW, Mathf.Min(s0.RailY, deckY + (s0.RailY - height) * 0.45f), s0.Z);
      var dl1 = new Vector3(-s1.RailW, Mathf.Min(s1.RailY, deckY + (s1.RailY - height) * 0.45f), s1.Z);
      var dr1 = new Vector3(s1.RailW, Mathf.Min(s1.RailY, deckY + (s1.RailY - height) * 0.45f), s1.Z);
      MeshSculptor.AddFlatQuad(st, dl0, dr0, dr1, dl1, Vector3.Up, deckColor);
    }

    // Watertight stern and bow end caps
    var stFirst = stations[0];
    MeshSculptor.AddFlatQuad(st,
      new Vector3(-stFirst.RailW, stFirst.RailY, stFirst.Z),
      new Vector3(stFirst.RailW, stFirst.RailY, stFirst.Z),
      new Vector3(stFirst.KeelW, stFirst.KeelY, stFirst.Z),
      new Vector3(-stFirst.KeelW, stFirst.KeelY, stFirst.Z),
      Vector3.Forward, hullColor);
    var stLast = stations[^1];
    MeshSculptor.AddFlatQuad(st,
      new Vector3(-stLast.RailW, stLast.RailY, stLast.Z),
      new Vector3(stLast.RailW, stLast.RailY, stLast.Z),
      new Vector3(stLast.KeelW, stLast.KeelY, stLast.Z),
      new Vector3(-stLast.KeelW, stLast.KeelY, stLast.Z),
      Vector3.Back, hullColor);

    // Crisp side rail trim strips along mid flanks
    foreach (var side in new[] { 1f, -1f }) {
      MeshSculptor.AddBeveledBox(st, new Vector3(side * beam * 0.88f, height * 0.92f, 0f),
        new Vector3(0.028f, 0.034f, length * 0.50f), 0.006f, trimColor);
    }
    // Raised stem post accent at prow and stern
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, height + prowLift * 0.85f, halfL * 0.96f),
      new Vector3(0.030f, 0.048f, 0.034f), 0.006f, trimColor);
    MeshSculptor.AddBeveledBox(st, new Vector3(0f, height + sternLift * 0.85f, -halfL * 0.96f),
      new Vector3(0.032f, 0.046f, 0.034f), 0.006f, trimColor);
  }

  private static void AddBillowingSail(
    SurfaceTool st,
    Vector3 center,
    float width,
    float height,
    float bulge,
    Color baseColor,
    Color stripeColor) {
    const int cols = 4;
    const int rows = 4;
    const float halfThick = 0.009f;

    Vector3 GridPt(int ix, int iy, float zSign) {
      var u = (ix / (float)cols) - 0.5f;
      var v = (iy / (float)rows) - 0.5f;
      var bowX = MathF.Cos(u * MathF.PI);
      var bowY = MathF.Cos(v * MathF.PI);
      var zOff = (bulge * bowX * bowY) + (zSign * halfThick);
      return center + new Vector3(u * width, v * height, zOff);
    }

    for (var iy = 0; iy < rows; iy++) {
      var color = (iy == 1 || iy == 2) ? stripeColor : baseColor;
      for (var ix = 0; ix < cols; ix++) {
        // Front face (+Z)
        var fa = GridPt(ix, iy, 1f);
        var fb = GridPt(ix + 1, iy, 1f);
        var fc = GridPt(ix + 1, iy + 1, 1f);
        var fd = GridPt(ix, iy + 1, 1f);
        var fn = (fb - fa).Cross(fd - fa);
        if (fn.LengthSquared() > 1e-8f) {
          fn = fn.Normalized();
          if (fn.Z < 0f) fn = -fn;
          MeshSculptor.AddFlatQuad(st, fa, fb, fc, fd, fn, color);
        }

        // Back face (-Z)
        var ba = GridPt(ix + 1, iy, -1f);
        var bb = GridPt(ix, iy, -1f);
        var bc = GridPt(ix, iy + 1, -1f);
        var bd = GridPt(ix + 1, iy + 1, -1f);
        var bn = (bb - ba).Cross(bd - ba);
        if (bn.LengthSquared() > 1e-8f) {
          bn = bn.Normalized();
          if (bn.Z > 0f) bn = -bn;
          MeshSculptor.AddFlatQuad(st, ba, bb, bc, bd, bn, color);
        }

        // Side & top/bottom thickness caps (bb=(ix,iy,-1), ba=(ix+1,iy,-1), bc=(ix,iy+1,-1), bd=(ix+1,iy+1,-1))
        if (ix == 0) {
          MeshSculptor.AddFlatQuad(st, bb, fa, fd, bc, Vector3.Left, color);
        }
        if (ix == cols - 1) {
          MeshSculptor.AddFlatQuad(st, fb, ba, bd, fc, Vector3.Right, color);
        }
        if (iy == 0) {
          MeshSculptor.AddFlatQuad(st, bb, ba, fb, fa, Vector3.Down, color);
        }
        if (iy == rows - 1) {
          MeshSculptor.AddFlatQuad(st, fd, fc, bd, bc, Vector3.Up, color);
        }
      }
    }
  }

  private static void AddRoundShield(
    SurfaceTool st,
    Vector3 center,
    float radius,
    Color faceColor,
    Color rimColor,
    Color bossColor,
    Vector3 eulerDeg) {
    var rot = Basis.FromEuler(new Vector3(Mathf.DegToRad(eulerDeg.X), Mathf.DegToRad(eulerDeg.Y),
      Mathf.DegToRad(eulerDeg.Z)));
    var diskEuler = (rot * Basis.FromEuler(new Vector3(MathF.PI * 0.5f, 0f, 0f))).GetEuler() * (180f / MathF.PI);

    MeshSculptor.AddFrustum(st, center, 8, radius, radius, 0.024f, rimColor, diskEuler);
    MeshSculptor.AddFrustum(st, center + (rot * new Vector3(0f, 0f, 0.008f)), 8, radius * 0.80f, radius * 0.80f,
      0.020f, faceColor, diskEuler);
    MeshSculptor.AddFacetedEllipsoid(st, center + (rot * new Vector3(0f, 0f, 0.022f)),
      new Vector3(radius * 0.28f, radius * 0.28f, 0.020f), 6, 3, bossColor, eulerDeg);
  }

  private static void AddSword(
    SurfaceTool st,
    Vector3 gripCenter,
    float scale,
    float bladeLen,
    float bladeWidth,
    Vector3 eulerDeg,
    UnitPalette p,
    bool darkBlade = false) {
    var rot = Basis.FromEuler(new Vector3(Mathf.DegToRad(eulerDeg.X), Mathf.DegToRad(eulerDeg.Y),
      Mathf.DegToRad(eulerDeg.Z)));
    var bladeColor = darkBlade ? p.Iron : p.SteelLight;

    // Grip & pommel
    MeshSculptor.AddBox(st, gripCenter, new Vector3(0.024f, 0.072f, 0.024f) * scale, p.LeatherDark, eulerDeg);
    MeshSculptor.AddFacetedEllipsoid(st, gripCenter + (rot * new Vector3(0f, -0.042f * scale, 0f)),
      new Vector3(0.020f, 0.020f, 0.020f) * scale, 6, 3, p.Gold, eulerDeg);

    // Cross guard
    MeshSculptor.AddBeveledBox(st, gripCenter + (rot * new Vector3(0f, 0.042f * scale, 0f)),
      new Vector3(bladeWidth * 2.15f, 0.024f * scale, 0.036f * scale), 0.005f, p.Gold, eulerDeg);

    // Beveled blade body & pointed tip
    var bodyLen = bladeLen * 0.78f;
    MeshSculptor.AddBeveledBox(st, gripCenter + (rot * new Vector3(0f, (0.052f * scale) + (bodyLen * 0.5f), 0f)),
      new Vector3(bladeWidth, bodyLen, 0.018f * scale), 0.004f, bladeColor, eulerDeg);
    MeshSculptor.AddPyramid(st,
      gripCenter + (rot * new Vector3(0f, (0.052f * scale) + bodyLen + (bladeLen * 0.11f), 0f)),
      4, bladeWidth * 0.62f, bladeLen * 0.24f, bladeColor, eulerDeg);
  }

  private static void AddSpear(
    SurfaceTool st,
    Vector3 center,
    float shaftLen,
    Vector3 eulerDeg,
    UnitPalette p,
    bool addRibbon) {
    var rot = Basis.FromEuler(new Vector3(Mathf.DegToRad(eulerDeg.X), Mathf.DegToRad(eulerDeg.Y),
      Mathf.DegToRad(eulerDeg.Z)));
    MeshSculptor.AddFrustum(st, center, 6, 0.014f, 0.014f, shaftLen, p.Wood, eulerDeg);
    var tipBase = center + (rot * new Vector3(0f, shaftLen * 0.5f, 0f));
    MeshSculptor.AddFrustum(st, tipBase + (rot * new Vector3(0f, 0.012f, 0f)), 6, 0.020f, 0.018f, 0.028f, p.Gold,
      eulerDeg);
    MeshSculptor.AddPyramid(st, tipBase + (rot * new Vector3(0f, 0.072f, 0f)), 4, 0.028f, 0.110f, p.SteelLight,
      eulerDeg);
    if (addRibbon) {
      AddPennant(st, tipBase + (rot * new Vector3(0f, -0.048f, 0f)), 0.095f, 0.048f, p.Team,
        new Vector3(0f, 90f, 0f));
    }
  }

  private static void AddArrow(SurfaceTool st, Vector3 center, float len, UnitPalette p) {
    MeshSculptor.AddFrustum(st, center, 6, 0.008f, 0.008f, len, p.WoodDark, new Vector3(90f, 0f, 0f));
    MeshSculptor.AddPyramid(st, center + new Vector3(0f, 0f, (len * 0.5f) + 0.026f), 4, 0.018f, 0.056f, p.SteelLight,
      new Vector3(90f, 0f, 0f));
    MeshSculptor.AddBox(st, center + new Vector3(0f, 0f, -len * 0.42f), new Vector3(0.032f, 0.006f, 0.044f), p.Cream);
    MeshSculptor.AddBox(st, center + new Vector3(0f, 0f, -len * 0.42f), new Vector3(0.006f, 0.032f, 0.044f), p.Cream);
  }

  private static void AddFeather(
    SurfaceTool st,
    Vector3 center,
    float width,
    float height,
    Color color,
    Vector3 eulerDeg) {
    var hw = width * 0.5f;
    var hh = height * 0.5f;
    Vector2[] poly = [
      new(0f, -hh),
      new(hw * 0.72f, -hh * 0.35f),
      new(hw, hh * 0.25f),
      new(hw * 0.38f, hh * 0.86f),
      new(0f, hh),
      new(-hw * 0.38f, hh * 0.86f),
      new(-hw, hh * 0.25f),
      new(-hw * 0.72f, -hh * 0.35f),
    ];
    MeshSculptor.AddExtrudedPolygon(st, poly, 0.012f, center, eulerDeg, color);
  }

  private static void AddPennant(
    SurfaceTool st,
    Vector3 mastAttach,
    float length,
    float height,
    Color color,
    Vector3 eulerDeg) {
    var hh = height * 0.5f;
    Vector2[] poly = [
      new(0f, -hh),
      new(length, 0f),
      new(0f, hh),
    ];
    MeshSculptor.AddExtrudedPolygon(st, poly, 0.012f, mastAttach, eulerDeg, color);
  }

  private static void AddGlowingCrystal(
    SurfaceTool st,
    Vector3 center,
    float radius,
    float halfHeight,
    Color color) {
    MeshSculptor.AddPyramid(st, center + new Vector3(0f, halfHeight * 0.5f, 0f), 4, radius, halfHeight, color,
      applyAo: false);
    MeshSculptor.AddPyramid(st, center + new Vector3(0f, -halfHeight * 0.5f, 0f), 4, radius, halfHeight, color,
      new Vector3(180f, 0f, 0f), applyAo: false);
  }

  private static void AddCatapultWheel(SurfaceTool st, Vector3 center, float radius, UnitPalette p) {
    var wheelEuler = new Vector3(0f, 0f, 90f);
    MeshSculptor.AddFrustum(st, center, 8, radius, radius, 0.032f, p.Iron, wheelEuler);
    MeshSculptor.AddFrustum(st, center, 8, radius * 0.78f, radius * 0.78f, 0.036f, p.WoodDark, wheelEuler);
    MeshSculptor.AddFrustum(st, center, 6, 0.020f, 0.020f, 0.044f, p.Iron, wheelEuler);
    MeshSculptor.AddBox(st, center, new Vector3(0.038f, radius * 1.48f, 0.018f), p.WoodLight);
    MeshSculptor.AddBox(st, center, new Vector3(0.038f, 0.018f, radius * 1.48f), p.WoodLight);
  }

  private static void AddCannon(SurfaceTool st, Vector3 center, Vector3 eulerDeg, UnitPalette p) {
    var rot = Basis.FromEuler(new Vector3(Mathf.DegToRad(eulerDeg.X), Mathf.DegToRad(eulerDeg.Y),
      Mathf.DegToRad(eulerDeg.Z)));
    var barrelEuler = (rot * Basis.FromEuler(new Vector3(MathF.PI * 0.5f, 0f, 0f))).GetEuler() * (180f / MathF.PI);
    MeshSculptor.AddFrustum(st, center, 6, 0.022f, 0.032f, 0.115f, p.DarkCloth, barrelEuler);
    MeshSculptor.AddFrustum(st, center + (rot * new Vector3(0f, 0f, 0.056f)), 6, 0.028f, 0.028f, 0.018f, p.Bronze,
      barrelEuler);
  }

  private static void AddCurvedTube(
    SurfaceTool st,
    Vector3[] points,
    float[] radii,
    int sides,
    Color color) {
    var elliptical = new Vector2[radii.Length];
    for (var i = 0; i < radii.Length; i++) {
      elliptical[i] = new Vector2(radii[i], radii[i]);
    }
    AddEllipticalTube(st, points, elliptical, sides, color);
  }

  private static void AddEllipticalTube(
    SurfaceTool st,
    Vector3[] points,
    Vector2[] radii,
    int sides,
    Color color) {
    var count = points.Length;
    if (count < 2 || sides < 3) return;

    Span<Vector3> ringVerts = stackalloc Vector3[count * sides];
    var prevRight = Vector3.Zero;

    for (var r = 0; r < count; r++) {
      var tangent = r == 0
        ? points[1] - points[0]
        : r == count - 1
          ? points[count - 1] - points[count - 2]
          : points[r + 1] - points[r - 1];
      if (tangent.LengthSquared() < 1e-8f) tangent = Vector3.Up;
      tangent = tangent.Normalized();

      Vector3 right;
      if (r == 0) {
        var refVec = MathF.Abs(tangent.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
        right = refVec.Cross(tangent).Normalized();
      } else {
        right = prevRight - (tangent * prevRight.Dot(tangent));
        if (right.LengthSquared() < 1e-6f) {
          var refVec = MathF.Abs(tangent.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
          right = refVec.Cross(tangent);
        }
        right = right.Normalized();
      }
      var up = tangent.Cross(right).Normalized();
      prevRight = right;

      var rad = radii[r];
      var row = r * sides;
      for (var i = 0; i < sides; i++) {
        var angle = Mathf.Tau * i / sides;
        ringVerts[row + i] = points[r] + (right * (MathF.Cos(angle) * rad.X)) + (up * (MathF.Sin(angle) * rad.Y));
      }
    }

    for (var r = 0; r < count - 1; r++) {
      var row0 = r * sides;
      var row1 = (r + 1) * sides;
      var spineMid = (points[r] + points[r + 1]) * 0.5f;
      for (var i = 0; i < sides; i++) {
        var next = (i + 1) % sides;
        var a = ringVerts[row0 + i];
        var b = ringVerts[row0 + next];
        var c = ringVerts[row1 + next];
        var d = ringVerts[row1 + i];
        var outDir = ((a + b + c + d) * 0.25f) - spineMid;
        MeshSculptor.AddFlatQuad(st, a, b, c, d, outDir, color);
      }
    }

    // Closed end caps
    var startOut = (points[0] - points[1]).Normalized();
    for (var i = 0; i < sides; i++) {
      var next = (i + 1) % sides;
      MeshSculptor.AddFlatTri(st, points[0], ringVerts[next], ringVerts[i], startOut, color);
    }

    var lastRow = (count - 1) * sides;
    var endOut = (points[count - 1] - points[count - 2]).Normalized();
    for (var i = 0; i < sides; i++) {
      var next = (i + 1) % sides;
      MeshSculptor.AddFlatTri(st, points[count - 1], ringVerts[lastRow + i], ringVerts[lastRow + next], endOut, color);
    }
  }
}
