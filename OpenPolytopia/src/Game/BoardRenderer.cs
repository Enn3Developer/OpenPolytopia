namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Procedural low-poly 3D isometric diorama renderer using sculpted meshes, baked AO, and projected 2D HUD badges.</summary>
public partial class BoardRenderer : Node3D {
  public const float TILE_SIZE = 1.0f;

  internal const float LAND_TOP_Y = 0.25f;
  internal const float WATER_TOP_Y = 0.09f;
  internal const float OCEAN_TOP_Y = 0.02f;
  private const float PLAZA_SURFACE_OFFSET = 0.022f;
  private const float MOUNTAIN_LEDGE_HEIGHT = 0.34f;
  private const float FARM_TROOP_OFFSET = 0.03f;
  private const float BORDER_HEIGHT = 0.010f;
  private const float BORDER_THICKNESS = 0.032f;
  private const float BORDER_EDGE = 0.468f;
  private const float BORDER_DASH_LEN = 0.22f;
  private const float BORDER_DASH_SPACING = 0.30f;
  private const float BORDER_CORNER_RADIUS = 0.020f;
  private const float BORDER_ALPHA = 0.90f;

  private const float ROAD_SURFACE_WIDTH = 0.102f;
  private const float ROAD_CURB_WIDTH = 0.136f;
  private const float ROAD_SURFACE_OFFSET = 0.005f;
  private const float ROAD_CURB_OFFSET = 0.003f;

  private const int LABEL_FONT_SIZE = 28;
  private const int LABEL_OUTLINE_SIZE = 8;
  private const int MAX_LABEL_POOL_SIZE = 256;

  private enum MeshKind : byte {
    Box, Cylinder, Torus, Pyramid, Frustum, FacetedSphere, BeveledTileCap, AttackReticle
  }

  private enum BatchMaterialKind : byte {
    OpaqueMatte,
    OpaqueSatin,
    OpaqueMetallic,
    WaterSurface,
    TransparentUnshaded,
    BorderUnshaded,
    EmissiveUnshaded,
  }

  private readonly record struct MeshKey(MeshKind Kind, int P1, int P2, int P3, int P4);

  private readonly record struct BatchKey(MeshKey Mesh, BatchMaterialKind Material, bool CastShadow);

  private readonly record struct PropBatchKey(ArrayMesh Mesh, bool CastShadow, bool Translucent = false);

  private readonly record struct BatchInstance(Transform3D Transform, Color Color);

  private readonly record struct CloudInstance(Transform3D Transform, Color Color, Color CustomData);

  private readonly record struct TroopVisualKey(
    uint RawTroop,
    TribeType Tribe,
    byte TeamId,
    bool Exhausted,
    bool ReadyRing,
    TroopStatusFlags Status,
    Vector3 WorldPos);

  private readonly record struct MaterialKey(
    uint AlbedoRgba,
    int RoughnessQ,
    int MetallicQ,
    uint EmissionRgba,
    int EmissionEnergyQ,
    bool Transparent,
    bool Unshaded);

  private readonly PropMeshBuilder _propBuilder = new();
  private readonly UnitMeshBuilder _unitBuilder = new();

  private readonly Dictionary<MaterialKey, StandardMaterial3D> _materials = [];
  private readonly Dictionary<BatchMaterialKind, StandardMaterial3D> _batchMaterials = [];
  private readonly Dictionary<(uint ColorRgba, int EmissionBoostQ), ShaderMaterial> _pulsingMaterials = [];
  private readonly Dictionary<MeshKey, Mesh> _meshes = [];
  private readonly Dictionary<BatchKey, MultiMeshInstance3D> _batchNodes = [];
  private readonly Dictionary<BatchKey, List<BatchInstance>> _batchLists = [];
  private readonly Dictionary<PropBatchKey, MultiMeshInstance3D> _propBatchNodes = [];
  private readonly Dictionary<PropBatchKey, List<Transform3D>> _propBatchLists = [];
  private readonly Dictionary<uint, Label3D> _cityLabels = [];
  private readonly Dictionary<Vector2I, Node3D> _troopNodes = [];
  private readonly Dictionary<Vector2I, TroopVisualKey> _troopVisualKeys = [];
  private readonly Dictionary<Vector2I, uint> _lastTroopPlayers = [];
  private readonly Dictionary<Vector2I, TroopType> _lastTroopTypes = [];
  private readonly Stack<Label3D> _labelPool = [];
  private readonly HashSet<uint> _refreshScratch = [];
  private readonly HashSet<uint> _tilesBuiltWithTroop = [];
  private readonly List<Vector2I> _troopRemoveScratch = [];
  private readonly List<CloudInstance> _cloudInstances = [];

  private Node3D _boardBaseRoot = null!;
  private Node3D _staticBatchesRoot = null!;
  private Node3D _tilesRoot = null!;
  private Node3D _troopsRoot = null!;
  private Node3D _highlightsRoot = null!;
  private Node3D _hoverRoot = null!;
  private Node3D _effectsRoot = null!;
  private BadgeProjectionLayer? _badgeLayer;
  private MultiMeshInstance3D? _cloudMultiMeshNode;
  private DirectionalLight3D? _sunLight;
  private StandardMaterial3D? _propMaterial;
  private StandardMaterial3D? _translucentPropMaterial;
  private StandardMaterial3D? _frozenCrystalMaterial;
  private StandardMaterial3D? _unitMaterial;
  private StandardMaterial3D? _stealthUnitMaterial;
  private ShaderMaterial? _cloudShaderMaterial;
  private Shader? _pulsingReticleShader;
  private Node3D? _hoverFrame;

  private uint _renderedWorldSize;
  private ClientGameState? _lastState;
  private bool[] _lastExplored = [];
  private Vector2I? _hoveredTile;
  private Vector2I? _selectedTile;
  private bool _initialized;

  private static readonly Vector2I[] _cardinalDirs = [
    new(1, 0),
    new(-1, 0),
    new(0, 1),
    new(0, -1),
  ];

  private static readonly Vector2I[] _allDirs = [
    new(-1, -1), new(0, -1), new(1, -1),
    new(-1, 0),              new(1, 0),
    new(-1, 1),  new(0, 1),  new(1, 1),
  ];

  private static readonly Color _labelOutlineColor = new(0.05f, 0.08f, 0.14f, 0.96f);
  private static readonly Color _oceanWaveCrestColor = new(0.32f, 0.56f, 0.96f, 0.55f);

  // Cozy sunlit diorama palette
  private static readonly Color _waterColor = new(0.157f, 0.698f, 0.902f);      // #28B2E6
  private static readonly Color _oceanColor = new(0.090f, 0.251f, 0.525f);      // #174086
  private static readonly Color _foamColor = new(0.92f, 0.98f, 1.0f, 0.74f);
  private static readonly Color _sandColor = new(0.902f, 0.827f, 0.604f);       // #E6D39A
  private static readonly Color _landDesaturateTarget = new(0.62f, 0.64f, 0.60f);
  private static readonly Color _earthColor = new(0.49f, 0.36f, 0.24f);
  private static readonly Color _darkEarthColor = new(0.36f, 0.25f, 0.16f);
  private static readonly Color _woodColor = new(0.50f, 0.32f, 0.17f);
  private static readonly Color _darkWoodColor = new(0.31f, 0.19f, 0.10f);
  private static readonly Color _plankColor = new(0.60f, 0.41f, 0.23f);
  private static readonly Color _stoneColor = new(0.62f, 0.67f, 0.74f);
  private static readonly Color _slateColor = new(0.26f, 0.30f, 0.38f);
  private static readonly Color _creamColor = new(0.96f, 0.93f, 0.85f);
  private static readonly Color _roadColor = new(0.784f, 0.710f, 0.580f);       // #C8B594
  private static readonly Color _roadCurbColor = new(0.549f, 0.478f, 0.376f);   // #8C7A60
  private static readonly Color _silverColor = new(0.85f, 0.89f, 0.94f);
  private static readonly Color _emberColor = new(1.0f, 0.46f, 0.08f);
  private static readonly Color _crimsonColor = new(0.84f, 0.18f, 0.22f);
  private static readonly Color _slabOceanColor = new(0.06f, 0.23f, 0.48f);
  private static readonly Color _slabDeepColor = new(0.04f, 0.14f, 0.29f);
  private static readonly Color _slabRimColor = new(0.16f, 0.45f, 0.78f);
  private static readonly Color _cloudColor = new(0.97f, 0.98f, 1.0f, 0.94f);
  private static readonly Color _fogTopColor = new(0.58f, 0.75f, 0.90f);
  private static readonly Color _fogBevelColor = new(0.47f, 0.63f, 0.79f);
  private static readonly Color _fogCliffColor = new(0.36f, 0.50f, 0.66f);
  private static readonly Color _contactShadowColor = new(0.039f, 0.063f, 0.110f, 0.28f); // #0A101C
  private static readonly Color _wakeFoamColor = new(0.941f, 0.980f, 1.0f, 0.60f);        // #F0FAFF
  private static readonly Color _readyHaloColor = new(0.847f, 0.973f, 1.0f, 0.90f);       // #D8F8FF

  private const string CloudShaderCode = """
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_disabled, fog_disabled;

varying vec4 v_color;

vec3 srgb_to_linear(vec3 c) {
  return mix(
    pow((c + vec3(0.055)) / vec3(1.055), vec3(2.4)),
    c / vec3(12.92),
    lessThanEqual(c, vec3(0.04045)));
}

void vertex() {
  float phase = INSTANCE_CUSTOM.x;
  float speed = INSTANCE_CUSTOM.y;
  float scale_y = max(INSTANCE_CUSTOM.z, 0.001);
  float amp = INSTANCE_CUSTOM.w > 0.0 ? INSTANCE_CUSTOM.w : 0.09;
  VERTEX.y += (sin((TIME * speed) + phase) * amp) / scale_y;
  v_color = vec4(srgb_to_linear(COLOR.rgb), COLOR.a);
}

void fragment() {
  ALBEDO = v_color.rgb;
  ALPHA = v_color.a;
  ROUGHNESS = 0.90;
}
""";

  private const string PulsingReticleShaderCode = """
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, unshaded, fog_disabled;

uniform vec4 tint_color : source_color = vec4(1.0, 0.2, 0.26, 0.95);
uniform float emission_boost = 1.0;

void vertex() {
  float s = 1.0 + (sin(TIME * 6.5) * 0.085);
  VERTEX.xz *= s;
}

void fragment() {
  ALBEDO = tint_color.rgb * emission_boost;
  ALPHA = tint_color.a;
}
""";

  public override void _Ready() {
    EnsureInitialized();
    SetProcess(false);
  }

  public override void _ExitTree() {
    while (_labelPool.Count > 0) {
      var label = _labelPool.Pop();
      if (IsInstanceValid(label)) label.QueueFree();
    }

    _badgeLayer?.ClearAll();
    _badgeLayer = null;

    _propBuilder.ClearCache();
    _unitBuilder.ClearCache();

    _materials.Clear();
    _batchMaterials.Clear();
    _pulsingMaterials.Clear();
    _meshes.Clear();
    _batchNodes.Clear();
    _batchLists.Clear();
    _propBatchNodes.Clear();
    _propBatchLists.Clear();
    _cityLabels.Clear();
    _troopNodes.Clear();
    _troopVisualKeys.Clear();
    _lastTroopPlayers.Clear();
    _lastTroopTypes.Clear();
    _tilesBuiltWithTroop.Clear();
    _refreshScratch.Clear();
    _troopRemoveScratch.Clear();
    _cloudInstances.Clear();
    _cloudMultiMeshNode = null;
    _cloudShaderMaterial = null;
    _pulsingReticleShader = null;
    _propMaterial = null;
    _translucentPropMaterial = null;
    _frozenCrystalMaterial = null;
    _unitMaterial = null;
    _stealthUnitMaterial = null;
    _sunLight = null;
    _lastState = null;
    _lastExplored = [];
    _selectedTile = null;
    _hoverFrame = null;
    _initialized = false;
  }

  public void UpdateShadowFrustum(float cameraSize) {
    if (_sunLight == null || !IsInstanceValid(_sunLight)) return;
    _sunLight.DirectionalShadowMaxDistance = Mathf.Clamp((cameraSize * 2.4f) + 16f, 28f, 68f);
  }

  public void RenderFull(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureInitialized();
    _lastState = state;
    _renderedWorldSize = state.WorldSize;
    _selectedTile = null;

    ReleaseAllCityLabels();
    _badgeLayer?.ClearAll();

    _cloudMultiMeshNode = null;
    ClearChildren(_boardBaseRoot);
    ClearChildren(_tilesRoot);
    ClearChildren(_troopsRoot);
    ClearChildren(_highlightsRoot);
    _troopNodes.Clear();
    _troopVisualKeys.Clear();
    _lastTroopPlayers.Clear();
    _lastTroopTypes.Clear();
    _tilesBuiltWithTroop.Clear();

    if (state.WorldSize == 0) {
      _lastExplored = [];
      ClearStaticBatches();
      SetHoveredTile(_hoveredTile);
      return;
    }

    var cells = state.WorldSize * state.WorldSize;
    if (_lastExplored.Length != (int)cells) {
      _lastExplored = new bool[cells];
    }
    for (var i = 0u; i < cells; i++) {
      _lastExplored[i] = state.IsTileExplored(state.Grid.IndexToGridPosition(i));
    }

    RebuildStaticBatches(state);

    for (var i = 0u; i < cells; i++) {
      var tile = state.Grid[i];
      if (tile.Kind != TileKind.Village) continue;
      var pos = state.Grid.IndexToGridPosition(i);
      if (!state.IsTileExplored(pos)) continue;
      AttachCityLabel(state, i, pos, tile, LAND_TOP_Y);
    }

    foreach (var (index, troop) in state.Troops.Troops()) {
      var pos = state.Grid.IndexToGridPosition(index);
      if (!state.IsTileExplored(pos)) continue;
      var tribe = ResolveTroopTribe(state, troop);
      var teamId = state.GetPlayer(troop.Player)?.TeamId ?? 0;
      var exhausted = IsTroopExhausted(state, pos, troop);
      var readyRing = troop.Player == state.MyPlayerId && state.IsMyTurn && !exhausted;
      var status = state.GetTroopStatus(pos);
      var worldPos = TroopWorldPosition(state, pos);
      var key = new TroopVisualKey(troop.Raw, tribe, teamId, exhausted, readyRing, status, worldPos);
      BuildTroopNode(state, pos, troop, tribe, exhausted, readyRing, worldPos, key);
    }

    SetHoveredTile(_hoveredTile);
  }

  public void RefreshTiles(ClientGameState state, IEnumerable<uint> changedIndices) {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(changedIndices);
    EnsureInitialized();

    if (state.WorldSize != _renderedWorldSize) {
      RenderFull(state);
      return;
    }

    _lastState = state;
    var cells = state.WorldSize * state.WorldSize;
    _refreshScratch.Clear();

    // Refresh changed tiles and all 8 neighbors so diagonal roads, coastal trim, and borders stay in sync
    foreach (var idx in changedIndices) {
      if (idx >= cells) continue;
      _refreshScratch.Add(idx);
      var pos = state.Grid.IndexToGridPosition(idx);
      foreach (var dir in _allDirs) {
        var neighbor = pos + dir;
        if (state.IsInside(neighbor)) {
          _refreshScratch.Add(state.Grid.GridPositionToIndex(neighbor));
        }
      }
    }

    // Also refresh any tile where troop occupancy changed so anti-clipping spatial zones stay exact
    for (var idx = 0u; idx < cells; idx++) {
      if (state.Troops[idx].IsValid() != _tilesBuiltWithTroop.Contains(idx)) {
        _refreshScratch.Add(idx);
      }
    }

    // Track fog of war transitions to refresh neighboring geometry/labels and trigger parting cloud pops
    if (_lastExplored.Length != (int)cells) {
      _lastExplored = new bool[cells];
      for (var idx = 0u; idx < cells; idx++) {
        _lastExplored[idx] = state.IsTileExplored(state.Grid.IndexToGridPosition(idx));
      }
    }

    var partingCount = 0;
    const int maxPartingPerRefresh = 24;
    for (var idx = 0u; idx < cells; idx++) {
      var pos = state.Grid.IndexToGridPosition(idx);
      var isExplored = state.IsTileExplored(pos);
      var wasExplored = _lastExplored[idx];
      if (wasExplored != isExplored) {
        _refreshScratch.Add(idx);
        foreach (var dir in _allDirs) {
          var neighbor = pos + dir;
          if (state.IsInside(neighbor)) {
            _refreshScratch.Add(state.Grid.GridPositionToIndex(neighbor));
          }
        }
        if (!wasExplored && partingCount < maxPartingPerRefresh) {
          SpawnCloudParting(pos);
          partingCount++;
        }
      }
      _lastExplored[idx] = isExplored;
    }

    foreach (var idx in _refreshScratch) {
      ReleaseCityLabel(idx);
      var tile = state.Grid[idx];
      if (tile.Kind != TileKind.Village) continue;
      var pos = state.Grid.IndexToGridPosition(idx);
      if (!state.IsTileExplored(pos)) continue;
      AttachCityLabel(state, idx, pos, tile, LAND_TOP_Y);
    }

    RebuildStaticBatches(state);

    // Diff-based troop refresh: remove gone or hidden troops and rebuild only changed ones
    _troopRemoveScratch.Clear();
    foreach (var pos in _troopNodes.Keys) {
      if (!state.IsInside(pos) || !state.Troops[pos].IsValid() || !state.IsTileExplored(pos)) {
        _troopRemoveScratch.Add(pos);
      }
    }
    for (var i = 0; i < _troopRemoveScratch.Count; i++) {
      RemoveTroopNode(_troopRemoveScratch[i]);
    }

    foreach (var (index, troop) in state.Troops.Troops()) {
      var pos = state.Grid.IndexToGridPosition(index);
      if (!state.IsTileExplored(pos)) continue;
      var tribe = ResolveTroopTribe(state, troop);
      var teamId = state.GetPlayer(troop.Player)?.TeamId ?? 0;
      var exhausted = IsTroopExhausted(state, pos, troop);
      var readyRing = troop.Player == state.MyPlayerId && state.IsMyTurn && !exhausted;
      var status = state.GetTroopStatus(pos);
      var worldPos = TroopWorldPosition(state, pos);
      var key = new TroopVisualKey(troop.Raw, tribe, teamId, exhausted, readyRing, status, worldPos);
      if (_troopVisualKeys.TryGetValue(pos, out var prev) &&
          prev == key &&
          _troopNodes.TryGetValue(pos, out var existing) &&
          IsInstanceValid(existing)) {
        continue;
      }

      RemoveTroopNode(pos);
      BuildTroopNode(state, pos, troop, tribe, exhausted, readyRing, worldPos, key);
    }

    SetHoveredTile(_hoveredTile);
  }

  public void UpdateHighlights(
    ClientGameState state,
    Vector2I? selectedTile,
    HashSet<Vector2I> reachableTiles,
    List<AttackTargetInfo> attackTargets) {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(reachableTiles);
    ArgumentNullException.ThrowIfNull(attackTargets);
    EnsureInitialized();
    _lastState = state;
    _selectedTile = selectedTile;

    ClearChildren(_highlightsRoot);

    var selectedPlayer = 0u;
    var selectedIsLandUnit = false;
    var selectedIsNavalUnit = false;
    var isConvertAttacker = false;
    var isStealthSelected = false;
    if (selectedTile is { } sel && state.IsInside(sel)) {
      var selTroop = state.Troops[sel];
      if (selTroop.IsValid()) {
        selectedPlayer = selTroop.Player;
        selectedIsNavalUnit = UnitMeshBuilder.IsNavalUnit(selTroop.Type);
        selectedIsLandUnit = !selectedIsNavalUnit;
        isConvertAttacker = selTroop.Type == TroopType.MindBender ||
          state.Troops[selTroop.Type].Skills.HasSkill(Skill.Convert);
        isStealthSelected = selTroop.Type is TroopType.Cloak or TroopType.Dinghy;
      }

      var topY = TileTopY(state.Grid[sel].Kind);
      var corners = CreateCornerBracketFrame(
        new Color(1.0f, 0.94f, 0.56f, 0.98f),
        new Color(1.0f, 0.84f, 0.22f),
        1.30f,
        0.070f,
        0.26f,
        0.028f,
        0.96f);
      corners.Position = new Vector3(sel.X * TILE_SIZE, topY + 0.024f, sel.Y * TILE_SIZE);
      _highlightsRoot.AddChild(corners);
    }

    var moveRingMesh = GetTorusMesh(0.18f, 0.24f, 10, 22);
    var moveInnerMesh = GetCylinderMesh(0.145f, 0.145f, 0.016f, 18);
    var moveRingMat = GetMaterial(
      new Color(0.18f, 0.82f, 1.0f, 0.94f),
      roughness: 0.25f,
      emission: new Color(0.16f, 0.80f, 1.0f),
      emissionEnergy: 1.10f,
      transparent: true,
      unshaded: true);
    var moveInnerMat = GetMaterial(
      new Color(0.55f, 0.92f, 1.0f, 0.42f),
      roughness: 0.30f,
      emission: new Color(0.45f, 0.90f, 1.0f),
      emissionEnergy: 0.52f,
      transparent: true,
      unshaded: true);

    var embarkOuterMesh = GetTorusMesh(0.255f, 0.315f, 10, 22);
    var embarkAnchorBar = GetBoxMesh(0.22f, 0.014f, 0.044f);
    var embarkAnchorStem = GetBoxMesh(0.044f, 0.014f, 0.24f);
    var embarkRingMat = GetMaterial(
      new Color(0.08f, 0.92f, 0.78f, 0.96f),
      roughness: 0.25f,
      emission: new Color(0.05f, 0.88f, 0.76f),
      emissionEnergy: 1.25f,
      transparent: true,
      unshaded: true);
    var embarkInnerMat = GetMaterial(
      new Color(0.46f, 1.0f, 0.88f, 0.46f),
      roughness: 0.25f,
      transparent: true,
      unshaded: true);

    var disembarkRingMat = GetMaterial(
      new Color(0.16f, 0.94f, 0.46f, 0.96f),
      roughness: 0.25f,
      emission: new Color(0.12f, 0.88f, 0.42f),
      emissionEnergy: 1.20f,
      transparent: true,
      unshaded: true);
    var disembarkInnerMat = GetMaterial(
      new Color(0.52f, 1.0f, 0.68f, 0.44f),
      roughness: 0.25f,
      transparent: true,
      unshaded: true);

    foreach (var pos in reachableTiles) {
      if (!state.IsInside(pos)) continue;
      var tile = state.Grid[pos];
      var topY = TileTopY(tile.Kind);
      var isEmbarkPort = selectedIsLandUnit &&
        selectedPlayer > 0 &&
        tile.Kind == TileKind.Water &&
        tile.GetTileBuilding<WaterTileBuilding>() == WaterTileBuilding.Port &&
        tile.Owner == (int)selectedPlayer;
      var isDisembarkLand = selectedIsNavalUnit && TroopMovement.IsGround(tile);

      var portOffset = Vector3.Zero;
      if (isEmbarkPort && GetPortLandDirection(state, pos) is { } landDir) {
        portOffset = new Vector3(-landDir.X * 0.12f, 0f, -landDir.Y * 0.12f);
      }

      var holder = new Node3D {
        Position = new Vector3(pos.X * TILE_SIZE, topY + (isEmbarkPort ? 0.024f : 0.022f), pos.Y * TILE_SIZE) + portOffset,
      };

      if (isEmbarkPort) {
        holder.AddChild(CreateMesh(moveInnerMesh, embarkInnerMat, new Vector3(0f, 0.004f, 0f), castShadow: false));
        holder.AddChild(CreateMesh(embarkOuterMesh, embarkRingMat, new Vector3(0f, 0.010f, 0f), castShadow: false));
        holder.AddChild(CreateMesh(moveRingMesh, embarkRingMat, new Vector3(0f, 0.010f, 0f), castShadow: false));
        holder.AddChild(CreateMesh(embarkAnchorBar, embarkRingMat, new Vector3(0f, 0.012f, 0f), castShadow: false));
        holder.AddChild(CreateMesh(embarkAnchorStem, embarkRingMat, new Vector3(0f, 0.012f, 0f), castShadow: false));
      } else if (isDisembarkLand) {
        holder.AddChild(CreateMesh(moveInnerMesh, disembarkInnerMat, new Vector3(0f, 0.004f, 0f), castShadow: false));
        holder.AddChild(CreateMesh(moveRingMesh, disembarkRingMat, new Vector3(0f, 0.010f, 0f), castShadow: false));
      } else {
        holder.AddChild(CreateMesh(moveInnerMesh, moveInnerMat, new Vector3(0f, 0.004f, 0f), castShadow: false));
        holder.AddChild(CreateMesh(moveRingMesh, moveRingMat, new Vector3(0f, 0.009f, 0f), castShadow: false));
      }

      _highlightsRoot.AddChild(holder);
    }

    var reticleMesh = GetAttackReticleMesh();
    var attackColor = isConvertAttacker
      ? new Color(0.88f, 0.24f, 0.98f, 0.95f)
      : new Color(1.0f, 0.20f, 0.26f, 0.95f);
    var attackMat = GetPulsingReticleMaterial(attackColor, 1.45f);
    var attackPadMesh = GetCylinderMesh(0.37f, 0.37f, 0.016f, 22);
    var attackPadColor = isConvertAttacker
      ? new Color(0.88f, 0.24f, 0.98f, 0.28f)
      : new Color(1.0f, 0.16f, 0.22f, 0.28f);
    var attackPadMat = GetPulsingReticleMaterial(attackPadColor, 1.0f);

    ShaderMaterial? infiltrateMat = null;
    ShaderMaterial? infiltratePadMat = null;
    Mesh? daggerBladeMesh = null;
    Mesh? daggerGuardMesh = null;
    Mesh? daggerGripMesh = null;
    Mesh? daggerPommelMesh = null;
    StandardMaterial3D? daggerBladeMat = null;
    StandardMaterial3D? daggerGuardMat = null;
    StandardMaterial3D? daggerPommelMat = null;

    foreach (var target in attackTargets) {
      if (!state.IsInside(target.Position)) continue;
      var targetTile = state.Grid[target.Position];
      var isInfiltrateTarget = isStealthSelected &&
        targetTile.Kind == TileKind.Village &&
        targetTile.City != 0 &&
        targetTile.Owner != 0 &&
        targetTile.Owner != (int)selectedPlayer;
      var topY = TileTopY(targetTile.Kind);
      var marker = new Node3D {
        Position = new Vector3(target.Position.X * TILE_SIZE, topY + 0.026f, target.Position.Y * TILE_SIZE),
      };

      if (isInfiltrateTarget) {
        if (infiltrateMat == null || infiltratePadMat == null) {
          var infiltrateColor = new Color(0.72f, 0.28f, 0.95f, 0.96f);
          var infiltratePadColor = new Color(0.72f, 0.28f, 0.95f, 0.34f);
          infiltrateMat = GetPulsingReticleMaterial(infiltrateColor, 1.55f);
          infiltratePadMat = GetPulsingReticleMaterial(infiltratePadColor, 1.0f);
          daggerBladeMesh = GetPyramidMesh(4, 0.042f, 0.16f);
          daggerGuardMesh = GetBoxMesh(0.115f, 0.018f, 0.028f);
          daggerGripMesh = GetBoxMesh(0.024f, 0.056f, 0.024f);
          daggerPommelMesh = GetFacetedSphereMesh(0.022f, 6, 4);
          daggerBladeMat = GetMaterial(
            new Color(0.80f, 0.34f, 1.0f, 0.96f),
            roughness: 0.22f,
            emission: new Color(0.72f, 0.24f, 1.0f),
            emissionEnergy: 1.50f,
            unshaded: true);
          daggerGuardMat = GetMaterial(
            new Color(0.96f, 0.78f, 0.26f),
            roughness: 0.28f,
            metallic: 0.72f);
          daggerPommelMat = GetMaterial(
            new Color(0.24f, 0.14f, 0.34f),
            roughness: 0.45f);
        }

        marker.AddChild(CreateMesh(attackPadMesh, infiltratePadMat, Vector3.Zero, castShadow: false));
        marker.AddChild(CreateMesh(reticleMesh, infiltrateMat, Vector3.Zero, castShadow: false));

        var blade = CreateMesh(daggerBladeMesh!, daggerBladeMat!, new Vector3(0f, 0.22f, 0f), castShadow: false);
        blade.RotationDegrees = new Vector3(180f, 45f, 0f);
        marker.AddChild(blade);
        marker.AddChild(CreateMesh(daggerGuardMesh!, daggerGuardMat!, new Vector3(0f, 0.305f, 0f), castShadow: false));
        marker.AddChild(CreateMesh(daggerGripMesh!, daggerPommelMat!, new Vector3(0f, 0.342f, 0f), castShadow: false));
        marker.AddChild(CreateMesh(daggerPommelMesh!, daggerPommelMat!, new Vector3(0f, 0.376f, 0f), castShadow: false));
      } else {
        marker.AddChild(CreateMesh(attackPadMesh, attackPadMat, Vector3.Zero, castShadow: false));
        marker.AddChild(CreateMesh(reticleMesh, attackMat, Vector3.Zero, castShadow: false));
      }

      _highlightsRoot.AddChild(marker);
    }
  }

  public void SetHoveredTile(Vector2I? tile) {
    EnsureInitialized();
    _hoveredTile = tile;

    if (_hoverFrame == null || !IsInstanceValid(_hoverFrame)) return;
    if (tile is not { } pos || _lastState == null || !_lastState.IsInside(pos)) {
      _hoverFrame.Visible = false;
      return;
    }

    var topY = _lastState.IsTileExplored(pos) ? TileTopY(_lastState.Grid[pos].Kind) : LAND_TOP_Y;
    _hoverFrame.Position = new Vector3(pos.X * TILE_SIZE, topY + 0.036f, pos.Y * TILE_SIZE);
    _hoverFrame.Visible = true;
  }

  public void SetAttackPreview(ClientGameState state, AttackTargetInfo? preview) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureInitialized();

    if (_badgeLayer == null) return;

    if (preview is not { } info || !state.IsInside(info.Position)) {
      _badgeLayer.SetAttackPreview(null, string.Empty, Colors.White);
      return;
    }

    var isInfiltrate = false;
    if (_selectedTile is { } selPos && state.IsInside(selPos)) {
      var selTroop = state.Troops[selPos];
      if (selTroop.IsValid() && selTroop.Type is TroopType.Cloak or TroopType.Dinghy) {
        var targetTile = state.Grid[info.Position];
        isInfiltrate = targetTile.Kind == TileKind.Village &&
          targetTile.City != 0 &&
          targetTile.Owner != 0 &&
          targetTile.Owner != (int)selTroop.Player;
      }
    }

    string text;
    Color accent;
    if (isInfiltrate) {
      text = "✦ Infiltrate";
      accent = new Color(0.78f, 0.38f, 1.0f);
    } else if (info.ExpectedDamage == 0 && !info.KillsTarget) {
      text = "✦ Convert";
      accent = new Color(0.95f, 0.48f, 1.0f);
    } else if (info.KillsTarget) {
      text = $"-{info.ExpectedDamage} KO";
      accent = new Color(1.0f, 0.34f, 0.36f);
    } else if (info.RetaliationDamage > 0) {
      text = $"-{info.ExpectedDamage} / -{info.RetaliationDamage}";
      accent = info.KillsAttacker
        ? new Color(1.0f, 0.38f, 0.28f)
        : new Color(1.0f, 0.84f, 0.34f);
    } else {
      text = $"-{info.ExpectedDamage}";
      accent = new Color(1.0f, 0.72f, 0.30f);
    }

    var targetTroop = state.Troops[info.Position];
    var unitTopY = targetTroop.IsValid() ? UnitMeshBuilder.GetUnitTopY(targetTroop.Type) : 0.60f;
    var anchor = TroopWorldPosition(state, info.Position) + new Vector3(0f, unitTopY + 0.42f, 0f);
    _badgeLayer.SetAttackPreview(anchor, text, accent);
  }

  public void AnimateTroopMove(Vector2I from, Vector2I to) {
    EnsureInitialized();
    var fromWorld = TroopWorldPosition(_lastState, from);
    var toWorld = TroopWorldPosition(_lastState, to);

    Node3D? node = null;
    if (_troopNodes.TryGetValue(to, out var atTo) && IsInstanceValid(atTo)) {
      node = atTo;
      node.Position = fromWorld;
    } else if (_troopNodes.TryGetValue(from, out var atFrom) && IsInstanceValid(atFrom)) {
      node = atFrom;
    }

    if (node == null) return;

    var peakY = Mathf.Max(fromWorld.Y, toWorld.Y) + 0.28f;
    var tween = CreateTween();
    tween.SetParallel(false);
    tween.TweenMethod(
      Callable.From<float>(t => {
        if (!IsInstanceValid(node)) return;
        var pos = fromWorld.Lerp(toWorld, t);
        var baseY = Mathf.Lerp(fromWorld.Y, toWorld.Y, t);
        var arc = 4f * t * (1f - t);
        pos.Y = baseY + (arc * (peakY - baseY));
        node.Position = pos;
      }),
      0f,
      1f,
      0.19f)
      .SetTrans(Tween.TransitionType.Cubic)
      .SetEase(Tween.EaseType.Out);
  }

  public void AnimateCombat(
    Vector2I from,
    Vector2I target,
    uint damageToDefender,
    uint damageToAttacker,
    bool defenderKilled) {
    EnsureInitialized();

    var attackerType = _lastState != null && _lastState.IsInside(from) && _lastState.Troops[from].IsValid()
      ? _lastState.Troops[from].Type
      : _lastTroopTypes.GetValueOrDefault(from, TroopType.Warrior);
    var defenderColor = _lastState != null && _lastState.IsInside(target) && _lastState.Troops[target].IsValid()
      ? TechCatalog.PlayerColor(_lastState.Troops[target].Player)
      : _lastTroopPlayers.TryGetValue(target, out var pid)
        ? TechCatalog.PlayerColor(pid)
        : _crimsonColor;

    var dist = Math.Max(Math.Abs(from.X - target.X), Math.Abs(from.Y - target.Y));
    if (dist > 1) {
      var fromWorld = TroopWorldPosition(_lastState, from) + new Vector3(0f, 0.42f, 0f);
      var targetWorld = TroopWorldPosition(_lastState, target) + new Vector3(0f, 0.34f, 0f);
      var arcHeight = 0.42f + (dist * 0.14f);
      var isSpinning = attackerType is TroopType.Catapult or TroopType.Bomber or TroopType.Juggernaut;

      var projectile = CreateProjectileNode(attackerType);
      projectile.Position = fromWorld;
      _effectsRoot.AddChild(projectile);
      if (!isSpinning) {
        OrientAlongTangent(projectile, (targetWorld - fromWorld) + new Vector3(0f, 4f * arcHeight, 0f));
      }

      var tween = CreateTween();
      tween.TweenMethod(
        Callable.From<float>(t => {
          if (!IsInstanceValid(projectile)) return;
          var pos = fromWorld.Lerp(targetWorld, t);
          pos.Y += 4f * t * (1f - t) * arcHeight;
          projectile.Position = pos;
          if (isSpinning) {
            projectile.Rotation = new Vector3(t * Mathf.Tau * 2.2f, t * Mathf.Pi * 1.4f, 0f);
          } else {
            var tangent = (targetWorld - fromWorld) + new Vector3(0f, 4f * (1f - (2f * t)) * arcHeight, 0f);
            OrientAlongTangent(projectile, tangent);
          }
        }),
        0f,
        1f,
        0.16f);
      tween.TweenCallback(Callable.From(() => {
        if (IsInstanceValid(projectile)) projectile.QueueFree();
        if (!defenderKilled) {
          ShakeTroopNode(target);
        } else {
          SpawnBurst(target, defenderColor);
        }
        SpawnCombatDamageText(from, target, damageToDefender, damageToAttacker, defenderKilled);
      }));
      return;
    }

    if (_troopNodes.TryGetValue(from, out var attackerNode) && IsInstanceValid(attackerNode)) {
      var start = attackerNode.Position;
      var targetWorld = TroopWorldPosition(_lastState, target);
      var lunge = start.Lerp(targetWorld, 0.38f) + new Vector3(0f, 0.09f, 0f);
      var tween = CreateTween();
      tween.TweenProperty(attackerNode, "position", lunge, 0.08f)
        .SetTrans(Tween.TransitionType.Quad)
        .SetEase(Tween.EaseType.Out);
      tween.TweenProperty(attackerNode, "position", start, 0.14f)
        .SetTrans(Tween.TransitionType.Quad)
        .SetEase(Tween.EaseType.In);
    }

    ShakeTroopNode(target);
    if (defenderKilled) {
      SpawnBurst(target, defenderColor);
    }
    SpawnCombatDamageText(from, target, damageToDefender, damageToAttacker, defenderKilled);
  }

  public void SpawnBurst(Vector2I tile, Color color, int count = 8) {
    EnsureInitialized();
    count = Math.Clamp(count, 1, 24);

    var burstRoot = new Node3D {
      Position = TroopWorldPosition(_lastState, tile) + new Vector3(0f, 0.28f, 0f),
    };
    _effectsRoot.AddChild(burstRoot);

    var cubeMesh = GetBoxMesh(0.072f, 0.072f, 0.072f);
    var matA = GetMaterial(color, roughness: 0.55f);
    var matB = GetMaterial(color.Lightened(0.32f), roughness: 0.55f);

    var nodes = new MeshInstance3D[count];
    var vx = new float[count];
    var vy = new float[count];
    var vz = new float[count];
    var rx = new float[count];
    var ry = new float[count];

    for (var i = 0; i < count; i++) {
      var h = HashTile(tile.X + (i * 13), tile.Y + (i * 7));
      var angle = (Mathf.Tau * i / count) + ((i & 1) == 0 ? 0.12f : -0.10f);
      var radialSpeed = 0.55f + ((h & 7) * 0.085f);
      vx[i] = Mathf.Cos(angle) * radialSpeed;
      vz[i] = Mathf.Sin(angle) * radialSpeed;
      vy[i] = 1.45f + (((h >> 3) & 7) * 0.12f);
      rx[i] = (((h >> 6) & 1) == 0 ? 1f : -1f) * (5.5f + (((h >> 7) & 3) * 1.4f));
      ry[i] = (((h >> 9) & 1) == 0 ? 1f : -1f) * (4.5f + (((h >> 10) & 3) * 1.5f));

      var cube = CreateMesh(cubeMesh, (i & 1) == 0 ? matA : matB, Vector3.Zero, castShadow: false);
      burstRoot.AddChild(cube);
      nodes[i] = cube;
    }

    var tween = CreateTween();
    tween.TweenMethod(
      Callable.From<float>(t => {
        if (!IsInstanceValid(burstRoot)) return;
        var scale = Mathf.Max(0.001f, 1f - (t * t));
        var scaleVec = new Vector3(scale, scale, scale);
        var gravity = -2.6f * t * t;
        for (var i = 0; i < count; i++) {
          var cube = nodes[i];
          if (!IsInstanceValid(cube)) continue;
          cube.Position = new Vector3(vx[i] * t, (vy[i] * t) + gravity, vz[i] * t);
          cube.Rotation = new Vector3(rx[i] * t, ry[i] * t, 0f);
          cube.Scale = scaleVec;
        }
      }),
      0f,
      1f,
      0.45f);
    tween.TweenCallback(Callable.From(() => {
      if (IsInstanceValid(burstRoot)) burstRoot.QueueFree();
    }));
  }

  public void SpawnFloatingText(Vector2I tile, string text, Color color) {
    EnsureInitialized();
    var unitOffset = 0.88f;
    if (_lastState != null && _lastState.IsInside(tile)) {
      var troop = _lastState.Troops[tile];
      if (troop.IsValid()) unitOffset = UnitMeshBuilder.GetUnitTopY(troop.Type) + 0.36f;
    }
    var startPos = TroopWorldPosition(_lastState, tile) + new Vector3(0f, unitOffset, 0f);
    var label = AcquireLabel(text, color, pixelSize: 0.0072f, noDepthTest: true, renderPriority: 20);
    label.Position = startPos;
    _effectsRoot.AddChild(label);

    var tween = CreateTween();
    tween.SetParallel(true);
    tween.TweenProperty(label, "position", startPos + new Vector3(0f, 0.88f, 0f), 0.88f)
      .SetTrans(Tween.TransitionType.Cubic)
      .SetEase(Tween.EaseType.Out);
    tween.TweenProperty(label, "modulate:a", 0f, 0.88f)
      .SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.In);
    tween.TweenProperty(label, "outline_modulate:a", 0f, 0.88f)
      .SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.In);
    tween.Chain().TweenCallback(Callable.From(() => ReleaseLabel(label)));
  }

  public void SpawnMapPing(Vector2I tile, Color color, uint pingKind) {
    EnsureInitialized();
    TryGetTileSurfaceY(tile, out var topY);

    var pingRoot = new Node3D {
      Position = new Vector3(tile.X * TILE_SIZE, topY, tile.Y * TILE_SIZE),
    };
    _effectsRoot.AddChild(pingRoot);

    var pillarBase = new Color(color.R, color.G, color.B, 0.72f);
    var ringBase = new Color(color.R, color.G, color.B, 0.92f);
    var beaconBase = color.Lightened(0.28f);
    var beaconColor = new Color(beaconBase.R, beaconBase.G, beaconBase.B, 1.0f);

    var pillarMat = new StandardMaterial3D {
      AlbedoColor = pillarBase,
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      BlendMode = BaseMaterial3D.BlendModeEnum.Add,
      DisableFog = true,
    };
    var ringMat = new StandardMaterial3D {
      AlbedoColor = ringBase,
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      BlendMode = BaseMaterial3D.BlendModeEnum.Add,
      DisableFog = true,
    };
    var beaconMat = new StandardMaterial3D {
      AlbedoColor = beaconColor,
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      DisableFog = true,
    };

    var pillar = CreateMesh(GetCylinderMesh(0.05f, 0.05f, 1.6f, 12), pillarMat, new Vector3(0f, 0.80f, 0f), castShadow: false);
    pingRoot.AddChild(pillar);

    var ring = CreateMesh(GetTorusMesh(0.24f, 0.30f, 8, 22), ringMat, new Vector3(0f, 0.03f, 0f), castShadow: false);
    ring.Scale = new Vector3(0.45f, 0.25f, 0.45f);
    pingRoot.AddChild(ring);

    var beacon = new Node3D {
      Position = new Vector3(0f, 1.65f, 0f),
    };
    var beaconMesh = GetPyramidMesh(4, 0.11f, 0.22f);
    if (pingKind == 1) {
      var warningShard = CreateMesh(beaconMesh, beaconMat, Vector3.Zero, castShadow: false);
      warningShard.Rotation = new Vector3(Mathf.Pi, 0f, 0f);
      beacon.AddChild(warningShard);
    } else {
      var topHalf = CreateMesh(beaconMesh, beaconMat, new Vector3(0f, 0.055f, 0f), castShadow: false);
      topHalf.Scale = new Vector3(1f, 0.5f, 1f);
      var bottomHalf = CreateMesh(beaconMesh, beaconMat, new Vector3(0f, -0.055f, 0f), castShadow: false);
      bottomHalf.Rotation = new Vector3(Mathf.Pi, 0f, 0f);
      bottomHalf.Scale = new Vector3(1f, 0.5f, 1f);
      beacon.AddChild(topHalf);
      beacon.AddChild(bottomHalf);
    }
    pingRoot.AddChild(beacon);

    var tween = CreateTween();
    tween.TweenMethod(
      Callable.From<float>(t => {
        if (!IsInstanceValid(pingRoot)) return;

        var rise = t < 0.08f ? Mathf.Clamp(t / 0.08f, 0f, 1f) : 1f;
        var fadeOut = t > 0.74f ? Mathf.Clamp((1f - t) / 0.26f, 0f, 1f) : 1f;
        var envelope = rise * fadeOut;
        var breath = 0.85f + (0.15f * Mathf.Sin(t * Mathf.Tau * 3f));

        pillarMat.AlbedoColor = new Color(pillarBase.R, pillarBase.G, pillarBase.B, pillarBase.A * envelope * breath);
        if (IsInstanceValid(pillar)) {
          pillar.Position = new Vector3(0f, 0.80f * rise, 0f);
          pillar.Scale = new Vector3(breath, Math.Max(0.001f, rise), breath);
        }

        var wave = (t * 2f) % 1f;
        var ringScale = Mathf.Lerp(0.45f, 1.85f, wave);
        ringMat.AlbedoColor = new Color(ringBase.R, ringBase.G, ringBase.B, ringBase.A * (1f - wave) * envelope);
        if (IsInstanceValid(ring)) {
          ring.Scale = new Vector3(ringScale, 0.25f, ringScale);
        }

        beaconMat.AlbedoColor = new Color(beaconColor.R, beaconColor.G, beaconColor.B, beaconColor.A * envelope);
        if (IsInstanceValid(beacon)) {
          var bob = Mathf.Sin(t * Mathf.Tau * 3f) * 0.08f;
          beacon.Position = new Vector3(0f, 1.65f + bob, 0f);
          beacon.Rotation = new Vector3(0f, t * Mathf.Tau * 2.5f, 0f);
          var bs = Math.Max(0.001f, rise);
          beacon.Scale = new Vector3(bs, bs, bs);
        }
      }),
      0f,
      1f,
      2.6f);
    tween.TweenCallback(Callable.From(() => {
      if (IsInstanceValid(pingRoot)) pingRoot.QueueFree();
    }));
  }

  internal bool TryGetTileSurfaceY(Vector2I pos, out float topY) {
    if (_lastState != null && _lastState.IsInside(pos)) {
      topY = _lastState.IsTileExplored(pos) ? TileTopY(_lastState.Grid[pos].Kind) : LAND_TOP_Y;
      return true;
    }
    topY = LAND_TOP_Y;
    return false;
  }

  private void ShakeTroopNode(Vector2I tile) {
    if (_troopNodes.TryGetValue(tile, out var defenderNode) && IsInstanceValid(defenderNode)) {
      var basePos = defenderNode.Position;
      var shakeTween = CreateTween();
      shakeTween.TweenProperty(defenderNode, "position", basePos + new Vector3(0.08f, 0f, -0.06f), 0.05f);
      shakeTween.TweenProperty(defenderNode, "position", basePos + new Vector3(-0.07f, 0f, 0.06f), 0.05f);
      shakeTween.TweenProperty(defenderNode, "position", basePos, 0.06f);
    }
  }

  private void SpawnCombatDamageText(
    Vector2I from,
    Vector2I target,
    uint damageToDefender,
    uint damageToAttacker,
    bool defenderKilled) {
    if (damageToDefender > 0) {
      var label = defenderKilled ? $"-{damageToDefender}!" : $"-{damageToDefender}";
      SpawnFloatingText(target, label, new Color(1.0f, 0.32f, 0.34f));
    }

    if (damageToAttacker > 0) {
      SpawnFloatingText(from, $"-{damageToAttacker}", new Color(1.0f, 0.62f, 0.24f));
    }
  }

  private static void OrientAlongTangent(Node3D node, Vector3 tangent) {
    if (tangent.LengthSquared() <= 0.000001f) return;
    var dir = tangent.Normalized();
    var up = Math.Abs(dir.Y) > 0.98f ? Vector3.Forward : Vector3.Up;
    node.Basis = Basis.LookingAt(dir, up);
  }

  private Node3D CreateProjectileNode(TroopType attackerType) {
    var root = new Node3D();
    switch (attackerType) {
      case TroopType.Archer: {
        var shaft = CreateMesh(
          GetFacetedCylinderMesh(5, 0.012f, 0.012f, 0.28f),
          GetMaterial(_woodColor, roughness: 0.80f),
          Vector3.Zero,
          castShadow: false);
        shaft.RotationDegrees = new Vector3(90f, 0f, 0f);
        root.AddChild(shaft);

        var tip = CreateMesh(
          GetPyramidMesh(4, 0.024f, 0.08f),
          GetMaterial(_silverColor, roughness: 0.24f, metallic: 0.85f),
          new Vector3(0f, 0f, -0.17f),
          castShadow: false);
        tip.RotationDegrees = new Vector3(-90f, 45f, 0f);
        root.AddChild(tip);

        var featherMat = GetMaterial(_creamColor, roughness: 0.72f);
        var horizontalFin = CreateMesh(GetBoxMesh(0.068f, 0.008f, 0.068f), featherMat, new Vector3(0f, 0f, 0.12f), castShadow: false);
        var verticalFin = CreateMesh(GetBoxMesh(0.008f, 0.068f, 0.068f), featherMat, new Vector3(0f, 0f, 0.12f), castShadow: false);
        root.AddChild(horizontalFin);
        root.AddChild(verticalFin);
        break;
      }

      case TroopType.IceArcher: {
        var iceColor = new Color(0.56f, 0.90f, 1.0f);
        var iceShaft = CreateMesh(
          GetFacetedCylinderMesh(5, 0.012f, 0.012f, 0.28f),
          GetMaterial(iceColor, roughness: 0.18f, emission: new Color(0.32f, 0.80f, 1.0f), emissionEnergy: 0.85f),
          Vector3.Zero,
          castShadow: false);
        iceShaft.RotationDegrees = new Vector3(90f, 0f, 0f);
        root.AddChild(iceShaft);

        var iceTip = CreateMesh(
          GetPyramidMesh(4, 0.028f, 0.095f),
          GetMaterial(new Color(0.76f, 0.96f, 1.0f), roughness: 0.12f, emission: new Color(0.42f, 0.88f, 1.0f), emissionEnergy: 1.35f, unshaded: true),
          new Vector3(0f, 0f, -0.175f),
          castShadow: false);
        iceTip.RotationDegrees = new Vector3(-90f, 45f, 0f);
        root.AddChild(iceTip);

        var finMat = GetMaterial(new Color(0.72f, 0.94f, 1.0f, 0.82f), roughness: 0.22f, transparent: true, unshaded: true);
        root.AddChild(CreateMesh(GetBoxMesh(0.068f, 0.008f, 0.068f), finMat, new Vector3(0f, 0f, 0.12f), castShadow: false));
        root.AddChild(CreateMesh(GetBoxMesh(0.008f, 0.068f, 0.068f), finMat, new Vector3(0f, 0f, 0.12f), castShadow: false));
        break;
      }

      case TroopType.Tridention: {
        var goldMat = GetMaterial(new Color(0.96f, 0.80f, 0.24f), roughness: 0.20f, metallic: 0.90f);
        var shaft = CreateMesh(
          GetFacetedCylinderMesh(6, 0.013f, 0.013f, 0.30f),
          goldMat,
          new Vector3(0f, 0f, 0.01f),
          castShadow: false);
        shaft.RotationDegrees = new Vector3(90f, 0f, 0f);
        root.AddChild(shaft);

        // Crossbar uniting the three trident prongs
        root.AddChild(CreateMesh(GetBoxMesh(0.092f, 0.014f, 0.016f), goldMat, new Vector3(0f, 0f, -0.115f), castShadow: false));

        var centerProng = CreateMesh(GetPyramidMesh(4, 0.018f, 0.095f), goldMat, new Vector3(0f, 0f, -0.17f), castShadow: false);
        centerProng.RotationDegrees = new Vector3(-90f, 45f, 0f);
        root.AddChild(centerProng);

        var sideProngMesh = GetPyramidMesh(4, 0.013f, 0.072f);
        var leftProng = CreateMesh(sideProngMesh, goldMat, new Vector3(-0.042f, 0f, -0.156f), castShadow: false);
        leftProng.RotationDegrees = new Vector3(-90f, 45f, 0f);
        root.AddChild(leftProng);
        var rightProng = CreateMesh(sideProngMesh, goldMat, new Vector3(0.042f, 0f, -0.156f), castShadow: false);
        rightProng.RotationDegrees = new Vector3(-90f, 45f, 0f);
        root.AddChild(rightProng);
        break;
      }

      case TroopType.IceFortress:
        root.AddChild(CreateMesh(
          GetFacetedSphereMesh(0.092f, 6, 4),
          GetMaterial(new Color(0.62f, 0.92f, 1.0f), roughness: 0.14f, metallic: 0.08f, emission: new Color(0.32f, 0.80f, 1.0f), emissionEnergy: 0.65f),
          Vector3.Zero,
          castShadow: false));
        break;

      case TroopType.Catapult:
        root.AddChild(CreateMesh(
          GetFacetedSphereMesh(0.085f, 6, 4),
          GetMaterial(_stoneColor, roughness: 0.88f),
          Vector3.Zero,
          castShadow: false));
        break;

      case TroopType.Bomber:
      case TroopType.Juggernaut:
        root.AddChild(CreateMesh(
          GetFacetedSphereMesh(0.070f, 6, 4),
          GetMaterial(_slateColor.Darkened(0.45f), roughness: 0.36f, metallic: 0.82f),
          Vector3.Zero,
          castShadow: false));
        root.AddChild(CreateMesh(
          GetFacetedSphereMesh(0.036f, 5, 3),
          GetMaterial(_emberColor, roughness: 0.20f, emission: _emberColor, emissionEnergy: 1.85f, unshaded: true),
          new Vector3(0f, 0.02f, 0.056f),
          castShadow: false));
        break;

      default: {
        var boltShaft = CreateMesh(
          GetFacetedCylinderMesh(5, 0.014f, 0.014f, 0.24f),
          GetMaterial(_darkWoodColor, roughness: 0.78f),
          Vector3.Zero,
          castShadow: false);
        boltShaft.RotationDegrees = new Vector3(90f, 0f, 0f);
        root.AddChild(boltShaft);

        var boltTip = CreateMesh(
          GetPyramidMesh(4, 0.028f, 0.095f),
          GetMaterial(_silverColor, roughness: 0.22f, metallic: 0.88f),
          new Vector3(0f, 0f, -0.155f),
          castShadow: false);
        boltTip.RotationDegrees = new Vector3(-90f, 45f, 0f);
        root.AddChild(boltTip);
        break;
      }
    }
    return root;
  }

  private void EnsureInitialized() {
    if (_initialized) return;

    SetupEnvironment();
    SetupLighting();

    _boardBaseRoot = GetOrCreateGroup("BoardBase");
    _staticBatchesRoot = GetOrCreateGroup("StaticBatches");
    _tilesRoot = GetOrCreateGroup("Tiles");
    _troopsRoot = GetOrCreateGroup("Troops");
    _highlightsRoot = GetOrCreateGroup("Highlights");
    _hoverRoot = GetOrCreateGroup("Hover");
    _effectsRoot = GetOrCreateGroup("Effects");

    _badgeLayer = GetNodeOrNull<BadgeProjectionLayer>("BadgeProjectionLayer");
    if (_badgeLayer == null) {
      _badgeLayer = new BadgeProjectionLayer {
        Name = "BadgeProjectionLayer",
        Layer = 5,
      };
      AddChild(_badgeLayer);
    }

    ClearChildren(_hoverRoot);
    _hoverFrame = CreateBorderFrame(
      new Color(1f, 1f, 1f, 0.72f),
      0.036f,
      0.022f,
      0.96f,
      Colors.White,
      0.38f,
      transparent: true);
    _hoverFrame.Visible = false;
    _hoverRoot.AddChild(_hoverFrame);

    _initialized = true;
  }

  private void SetupEnvironment() {
    if (GetNodeOrNull<WorldEnvironment>("WorldEnvironment") != null) return;

    var skyMat = new ProceduralSkyMaterial {
      SkyTopColor = new Color(0.165f, 0.424f, 0.722f),       // #2A6CB8
      SkyHorizonColor = new Color(0.733f, 0.886f, 0.980f),   // #BBE2FA
      GroundHorizonColor = new Color(0.733f, 0.886f, 0.980f),
      GroundBottomColor = new Color(0.165f, 0.424f, 0.722f),
      SkyCurve = 0.22f,
      GroundCurve = 0.22f,
      SunAngleMax = 0f,
      UseDebanding = true,
    };
    var sky = new Sky {
      SkyMaterial = skyMat,
      RadianceSize = Sky.RadianceSizeEnum.Size32,
    };
    var env = new Godot.Environment {
      BackgroundMode = Godot.Environment.BGMode.Sky,
      Sky = sky,
      AmbientLightSource = Godot.Environment.AmbientSource.Color,
      AmbientLightColor = new Color(0.659f, 0.816f, 1.0f),   // #A8D0FF
      AmbientLightEnergy = 0.34f,
      TonemapMode = Godot.Environment.ToneMapper.Filmic,
      TonemapExposure = 1.02f,
      GlowEnabled = false,
      SsaoEnabled = false,
      SsilEnabled = false,
      SsrEnabled = false,
      SdfgiEnabled = false,
      FogEnabled = false,
      VolumetricFogEnabled = false,
      AdjustmentEnabled = false,
    };
    AddChild(new WorldEnvironment { Name = "WorldEnvironment", Environment = env });
  }

  private void SetupLighting() {
    var existingSun = GetNodeOrNull<DirectionalLight3D>("SunLight");
    if (existingSun == null) {
      existingSun = new DirectionalLight3D {
        Name = "SunLight",
        RotationDegrees = new Vector3(-44f, 38f, 0f),
        LightColor = new Color(1.0f, 0.941f, 0.824f),        // #FFF0D2
        LightEnergy = 0.96f,
        ShadowEnabled = true,
        ShadowOpacity = 0.50f,
        ShadowBlur = 1.6f,
        ShadowBias = 0.04f,
        ShadowNormalBias = 1.2f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
        DirectionalShadowMaxDistance = 40f,
      };
      AddChild(existingSun);
    }
    _sunLight = existingSun;

    if (GetNodeOrNull<DirectionalLight3D>("FillLight") == null) {
      var fill = new DirectionalLight3D {
        Name = "FillLight",
        RotationDegrees = new Vector3(-30f, -148f, 0f),
        LightColor = new Color(0.471f, 0.690f, 0.941f),      // #78B0F0
        LightEnergy = 0.26f,
        ShadowEnabled = false,
      };
      AddChild(fill);
    }
  }

  private Node3D GetOrCreateGroup(string name) {
    var existing = GetNodeOrNull<Node3D>(name);
    if (existing != null) return existing;
    var node = new Node3D { Name = name };
    AddChild(node);
    return node;
  }

  private void AppendBorderClouds(uint worldSize) {
    var mapSpan = worldSize * TILE_SIZE;
    var center = (worldSize - 1) * TILE_SIZE * 0.5f;
    var halfSpan = (mapSpan * 0.5f) + 1.05f;
    var cloudCountPerSide = Mathf.Clamp((int)worldSize / 3, 2, 4);

    var mainScale = new Vector3(1.45f, 0.56f, 0.96f) * 0.42f;
    var sideScale = new Vector3(1.25f, 0.55f, 0.92f) * 0.30f;
    var smallScale = new Vector3(1.20f, 0.52f, 0.90f) * 0.24f;
    var mainLocal = new Transform3D(Basis.Identity.ScaledLocal(mainScale), Vector3.Zero);
    var sideLocal = new Transform3D(Basis.Identity.ScaledLocal(sideScale), new Vector3(0.46f, -0.05f, 0.08f));
    var smallLocal = new Transform3D(Basis.Identity.ScaledLocal(smallScale), new Vector3(-0.44f, -0.07f, -0.06f));
    const float borderBobAmp = 0.09f;

    var idx = 0;
    for (var side = 0; side < 4; side++) {
      for (var i = 0; i < cloudCountPerSide; i++) {
        var h = HashTile(side * 19 + i, (int)worldSize);
        var along = Mathf.Lerp(-halfSpan * 0.78f, halfSpan * 0.78f, (i + 0.5f) / cloudCountPerSide);
        along += ((h & 15) - 7.5f) * 0.09f;
        var outDist = halfSpan + (((h >> 4) & 7) * 0.16f);
        var y = -0.25f + (((h >> 7) & 7) * 0.08f);

        var offset = side switch {
          0 => new Vector3(along, y, -outDist),
          1 => new Vector3(along, y, outDist),
          2 => new Vector3(-outDist, y, along),
          _ => new Vector3(outDist, y, along),
        };

        var rotYRad = Mathf.DegToRad((h % 8) * 45f);
        var clusterScale = 0.85f + (((h >> 10) & 3) * 0.16f);
        var clusterTransform = ComposeTransform(
          new Vector3(center, 0f, center) + offset,
          new Vector3(0f, rotYRad, 0f),
          Vector3.One * clusterScale);
        var phase = idx * 1.15f;
        var speed = 0.65f + ((h & 3) * 0.12f);

        _cloudInstances.Add(new CloudInstance(
          clusterTransform * mainLocal,
          _cloudColor,
          new Color(phase, speed, clusterScale * mainScale.Y, borderBobAmp)));
        _cloudInstances.Add(new CloudInstance(
          clusterTransform * sideLocal,
          _cloudColor,
          new Color(phase, speed, clusterScale * sideScale.Y, borderBobAmp)));
        _cloudInstances.Add(new CloudInstance(
          clusterTransform * smallLocal,
          _cloudColor,
          new Color(phase, speed, clusterScale * smallScale.Y, borderBobAmp)));

        idx++;
      }
    }
  }

  private void AppendFogTile(Vector3 tileOrigin, uint hash, float checker) {
    var topColor = AdjustBrightness(_fogTopColor, checker * 0.6f);

    // Lower cliff slab matching AppendLandBase so fog tiles sit flush with land
    AddBatchBox(
      0.985f,
      0.36f,
      0.985f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, -0.04f, 0f)),
      _fogCliffColor);

    // Thin bevel band
    AddBatchBox(
      0.982f,
      0.035f,
      0.982f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, 0.145f, 0f)),
      _fogBevelColor);

    // Beveled soft-blue top cap sharing the exact silhouette of explored land tiles
    AddBatchInstance(
      EnsureBeveledTileCapMesh(),
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, LAND_TOP_Y - 0.045f, 0f)),
      topColor);

    var phase = (hash & 63) * 0.10f;
    var speed = 0.55f + (((hash >> 6) & 3) * 0.09f);
    var rotYRad = Mathf.DegToRad(((hash >> 8) & 7) * 45f);
    var rotBasis = Basis.FromEuler(new Vector3(0f, rotYRad, 0f));
    var jitterX = (((hash >> 11) & 7) - 3.5f) * 0.018f;
    var jitterZ = (((hash >> 14) & 7) - 3.5f) * 0.018f;
    const float fogBobAmp = 0.036f;

    var mainScale = new Vector3(0.44f, 0.20f, 0.40f);
    _cloudInstances.Add(new CloudInstance(
      new Transform3D(rotBasis.ScaledLocal(mainScale), tileOrigin + new Vector3(jitterX, LAND_TOP_Y + 0.22f, jitterZ)),
      AdjustBrightness(_cloudColor, checker * 0.25f),
      new Color(phase, speed, mainScale.Y, fogBobAmp)));

    var sideScale = new Vector3(0.30f, 0.16f, 0.28f);
    var sideOffset = rotBasis * new Vector3(0.24f, 0f, 0.12f);
    _cloudInstances.Add(new CloudInstance(
      new Transform3D(rotBasis.ScaledLocal(sideScale), tileOrigin + sideOffset + new Vector3(jitterX, LAND_TOP_Y + 0.16f, jitterZ)),
      AdjustBrightness(_cloudColor, -0.04f),
      new Color(phase + 0.45f, speed, sideScale.Y, fogBobAmp)));

    if ((hash % 3) != 0) {
      var accentScale = new Vector3(0.26f, 0.15f, 0.25f);
      var accentOffset = rotBasis * new Vector3(-0.18f, 0f, -0.14f);
      _cloudInstances.Add(new CloudInstance(
        new Transform3D(rotBasis.ScaledLocal(accentScale), tileOrigin + accentOffset + new Vector3(jitterX, LAND_TOP_Y + 0.27f, jitterZ)),
        _cloudColor,
        new Color(phase + 0.90f, speed, accentScale.Y, fogBobAmp)));
    }
  }

  private void SyncCloudBatch(uint worldSize) {
    var count = _cloudInstances.Count;
    var cloudAabb = new Aabb(
      new Vector3(-6f, -3f, -6f),
      new Vector3((worldSize * TILE_SIZE) + 12f, 12f, (worldSize * TILE_SIZE) + 12f));

    if (_cloudMultiMeshNode == null || !IsInstanceValid(_cloudMultiMeshNode)) {
      if (count == 0) return;
      var mm = new MultiMesh {
        Mesh = _meshes[EnsureUnitSphereMesh(7, 4)],
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseColors = true,
        UseCustomData = true,
      };
      mm.InstanceCount = count + Math.Max(16, count / 4);
      mm.VisibleInstanceCount = count;

      _cloudMultiMeshNode = new MultiMeshInstance3D {
        Multimesh = mm,
        MaterialOverride = GetCloudShaderMaterial(),
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        CustomAabb = cloudAabb,
      };
      _boardBaseRoot.AddChild(_cloudMultiMeshNode);
    }

    var multimesh = _cloudMultiMeshNode.Multimesh;
    _cloudMultiMeshNode.CustomAabb = cloudAabb;
    if (count == 0) {
      multimesh.VisibleInstanceCount = 0;
      _cloudMultiMeshNode.Visible = false;
      return;
    }

    if (multimesh.InstanceCount < count) {
      multimesh.InstanceCount = count + Math.Max(16, count / 4);
    }
    multimesh.VisibleInstanceCount = count;
    for (var i = 0; i < count; i++) {
      var inst = _cloudInstances[i];
      multimesh.SetInstanceTransform(i, inst.Transform);
      multimesh.SetInstanceColor(i, inst.Color);
      multimesh.SetInstanceCustomData(i, inst.CustomData);
    }
    _cloudMultiMeshNode.Visible = true;
  }

  private void SpawnCloudParting(Vector2I pos) {
    var partRoot = new Node3D {
      Position = new Vector3(pos.X * TILE_SIZE, LAND_TOP_Y + 0.22f, pos.Y * TILE_SIZE),
    };
    _effectsRoot.AddChild(partRoot);

    var cloudMat = GetMaterial(_cloudColor, roughness: 0.90f, transparent: true);
    var startA = new Vector3(-0.13f, 0f, -0.09f);
    var startB = new Vector3(0.15f, 0.04f, 0.11f);
    var baseScaleA = new Vector3(1.18f, 0.54f, 1.06f);
    var baseScaleB = new Vector3(1.08f, 0.50f, 0.98f);
    var dirA = new Vector3(-1f, 0f, -0.7f).Normalized();
    var dirB = -dirA;

    var puffA = CreateMesh(GetFacetedSphereMesh(0.30f, 7, 4), cloudMat, startA, castShadow: false);
    puffA.Scale = baseScaleA;
    partRoot.AddChild(puffA);

    var puffB = CreateMesh(GetFacetedSphereMesh(0.22f, 6, 4), cloudMat, startB, castShadow: false);
    puffB.Scale = baseScaleB;
    partRoot.AddChild(puffB);

    var tween = CreateTween();
    tween.TweenMethod(
      Callable.From<float>(t => {
        if (!IsInstanceValid(partRoot)) return;
        var lift = 0.55f * (1f - ((1f - t) * (1f - t)));
        var drift = 0.24f * t;
        var s = t < 0.30f
          ? Mathf.Lerp(1.0f, 1.25f, t / 0.30f)
          : Mathf.Lerp(1.25f, 0.0f, (t - 0.30f) / 0.70f);
        s = Mathf.Max(0.001f, s);

        if (IsInstanceValid(puffA)) {
          puffA.Position = startA + new Vector3(dirA.X * drift, lift, dirA.Z * drift);
          puffA.Scale = baseScaleA * s;
        }
        if (IsInstanceValid(puffB)) {
          puffB.Position = startB + new Vector3(dirB.X * drift, lift, dirB.Z * drift);
          puffB.Scale = baseScaleB * s;
        }
      }),
      0f,
      1f,
      0.30f);
    tween.TweenCallback(Callable.From(() => {
      if (IsInstanceValid(partRoot)) partRoot.QueueFree();
    }));
  }

  private ShaderMaterial GetCloudShaderMaterial() {
    if (_cloudShaderMaterial != null && IsInstanceValid(_cloudShaderMaterial)) {
      return _cloudShaderMaterial;
    }

    _cloudShaderMaterial = new ShaderMaterial {
      Shader = new Shader {
        Code = CloudShaderCode,
      },
    };
    return _cloudShaderMaterial;
  }

  private ShaderMaterial GetPulsingReticleMaterial(Color color, float emissionBoost) {
    var key = (color.ToRgba32(), Quantize(emissionBoost));
    if (_pulsingMaterials.TryGetValue(key, out var cached) && IsInstanceValid(cached)) {
      return cached;
    }

    _pulsingReticleShader ??= new Shader {
      Code = PulsingReticleShaderCode,
    };
    var mat = new ShaderMaterial {
      Shader = _pulsingReticleShader,
    };
    mat.SetShaderParameter("tint_color", color);
    mat.SetShaderParameter("emission_boost", emissionBoost);
    _pulsingMaterials[key] = mat;
    return mat;
  }

  private StandardMaterial3D GetPropMaterial() {
    if (_propMaterial != null && IsInstanceValid(_propMaterial)) return _propMaterial;
    _propMaterial = new StandardMaterial3D {
      VertexColorUseAsAlbedo = true,
      VertexColorIsSrgb = true,
      AlbedoColor = Colors.White,
      Roughness = 0.72f,
      Metallic = 0.06f,
      DisableFog = true,
    };
    return _propMaterial;
  }

  private StandardMaterial3D GetTranslucentPropMaterial() {
    if (_translucentPropMaterial != null && IsInstanceValid(_translucentPropMaterial)) return _translucentPropMaterial;
    _translucentPropMaterial = new StandardMaterial3D {
      VertexColorUseAsAlbedo = true,
      VertexColorIsSrgb = true,
      AlbedoColor = new Color(1f, 1f, 1f, 0.56f),
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      Roughness = 0.16f,
      Metallic = 0.06f,
      DisableFog = true,
    };
    return _translucentPropMaterial;
  }

  private StandardMaterial3D GetFrozenCrystalMaterial() {
    if (_frozenCrystalMaterial != null && IsInstanceValid(_frozenCrystalMaterial)) return _frozenCrystalMaterial;
    _frozenCrystalMaterial = new StandardMaterial3D {
      AlbedoColor = new Color(0.58f, 0.90f, 1.0f, 0.46f),
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      Roughness = 0.14f,
      Metallic = 0.08f,
      EmissionEnabled = true,
      Emission = new Color(0.32f, 0.80f, 1.0f),
      EmissionEnergyMultiplier = 0.45f,
      DisableFog = true,
    };
    return _frozenCrystalMaterial;
  }

  private StandardMaterial3D GetUnitMaterial() {
    if (_unitMaterial != null && IsInstanceValid(_unitMaterial)) return _unitMaterial;
    _unitMaterial = new StandardMaterial3D {
      VertexColorUseAsAlbedo = true,
      VertexColorIsSrgb = true,
      AlbedoColor = Colors.White,
      Roughness = 0.62f,
      Metallic = 0.08f,
      DisableFog = true,
    };
    return _unitMaterial;
  }

  private StandardMaterial3D GetStealthUnitMaterial() {
    if (_stealthUnitMaterial != null && IsInstanceValid(_stealthUnitMaterial)) return _stealthUnitMaterial;
    _stealthUnitMaterial = new StandardMaterial3D {
      VertexColorUseAsAlbedo = true,
      VertexColorIsSrgb = true,
      AlbedoColor = new Color(0.84f, 0.88f, 1.0f, 0.68f),
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      Roughness = 0.52f,
      Metallic = 0.10f,
      RimEnabled = true,
      Rim = 0.55f,
      RimTint = 0.72f,
      DisableFog = true,
    };
    return _stealthUnitMaterial;
  }

  private void ClearStaticBatches() {
    foreach (var list in _batchLists.Values) {
      list.Clear();
    }
    foreach (var mmi in _batchNodes.Values) {
      if (!IsInstanceValid(mmi)) continue;
      mmi.Multimesh.VisibleInstanceCount = 0;
      mmi.Visible = false;
    }
    foreach (var list in _propBatchLists.Values) {
      list.Clear();
    }
    foreach (var mmi in _propBatchNodes.Values) {
      if (!IsInstanceValid(mmi)) continue;
      mmi.Multimesh.VisibleInstanceCount = 0;
      mmi.Visible = false;
    }
    _cloudInstances.Clear();
    if (_cloudMultiMeshNode != null && IsInstanceValid(_cloudMultiMeshNode)) {
      _cloudMultiMeshNode.Multimesh.VisibleInstanceCount = 0;
      _cloudMultiMeshNode.Visible = false;
    }
  }

  private void RebuildStaticBatches(ClientGameState state) {
    foreach (var list in _batchLists.Values) {
      list.Clear();
    }
    foreach (var list in _propBatchLists.Values) {
      list.Clear();
    }
    _tilesBuiltWithTroop.Clear();
    _cloudInstances.Clear();

    var worldSize = state.WorldSize;
    if (worldSize == 0) {
      ClearStaticBatches();
      return;
    }

    AppendBoardSlab(worldSize);
    AppendBorderClouds(worldSize);

    var cells = worldSize * worldSize;
    for (var i = 0u; i < cells; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      var tileOrigin = new Vector3(pos.X * TILE_SIZE, 0f, pos.Y * TILE_SIZE);
      var hash = HashTile(pos.X, pos.Y);
      var checker = ((pos.X + pos.Y) & 1) == 0 ? 0.015f : -0.015f;

      if (!state.IsTileExplored(pos)) {
        AppendFogTile(tileOrigin, hash, checker);
        continue;
      }

      var tile = state.Grid[i];
      var hasTroop = state.Troops[pos].IsValid();
      if (hasTroop) {
        _tilesBuiltWithTroop.Add(i);
      }

      var tileTransform = new Transform3D(Basis.Identity, tileOrigin);

      switch (tile.Kind) {
        case TileKind.Water:
          AppendWaterBase(tileOrigin, WATER_TOP_Y, 0.992f, AdjustBrightness(_waterColor, checker * 0.7f));
          AppendWaterFoam(state, pos, tileOrigin, WATER_TOP_Y);
          if (tile.Roads) AppendRoad(state, pos, tileOrigin, WATER_TOP_Y, isBridge: true);
          AppendWaterContent(tileTransform, state, pos, tile, hash, WATER_TOP_Y, hasTroop);
          break;

        case TileKind.Ocean:
          AppendWaterBase(tileOrigin, OCEAN_TOP_Y, 0.996f, AdjustBrightness(_oceanColor, checker * 0.5f));
          AppendOceanWaveCrest(tileOrigin, hash, OCEAN_TOP_Y);
          AppendOceanContent(tileTransform, state, pos, tile, hash, OCEAN_TOP_Y, hasTroop);
          break;

        case TileKind.Field:
          AppendLandBase(state, pos, tileOrigin, tile.Biome, checker);
          if (tile.Roads) AppendRoad(state, pos, tileOrigin, LAND_TOP_Y, isBridge: false);
          if (tile.GetTileBuilding<FieldTileBuilding>() == FieldTileBuilding.None &&
              tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Normal &&
              !hasTroop &&
              !tile.Roads) {
            AppendAmbientTufts(tileOrigin, tile.Biome, LAND_TOP_Y, hash);
          }
          AppendFieldContent(tileTransform, state, tile, hash, LAND_TOP_Y, hasTroop);
          break;

        case TileKind.Forest:
          AppendLandBase(state, pos, tileOrigin, tile.Biome, checker);
          if (tile.Roads) AppendRoad(state, pos, tileOrigin, LAND_TOP_Y, isBridge: false);
          AppendForestTrees(tile, tileOrigin, hash, LAND_TOP_Y, hasTroop);
          AppendForestContent(tileTransform, tile, hash, LAND_TOP_Y, hasTroop);
          break;

        case TileKind.Mountain:
          AppendLandBase(state, pos, tileOrigin, tile.Biome, checker);
          AppendMountainPeak(tile, tileOrigin, hash, LAND_TOP_Y, hasTroop);
          AppendMountainContent(tileTransform, tile, LAND_TOP_Y, hasTroop);
          break;

        case TileKind.Village:
          AppendLandBase(state, pos, tileOrigin, tile.Biome, checker);
          if (TroopMovement.IsRoad(tile)) {
            AppendCityRoadStubs(state, pos, tileOrigin, LAND_TOP_Y);
          }
          AppendVillageOrCity(state, tileOrigin, tile, LAND_TOP_Y);
          break;
      }

      var overlay = state.GetOverlay(pos);
      if (overlay != TileOverlay.None) {
        AppendTileOverlay(tileOrigin, tile.Kind, overlay, hash);
      }

      if (tile.Ruin && tile.Kind != TileKind.Village) {
        AppendRuinProp(tileTransform, TileTopY(tile.Kind), hash, hasTroop);
      }

      if (tile.Owner > 0) {
        AppendBorder(state, pos, tileOrigin, tile);
      }
    }

    SyncBatchNodes(worldSize);
    SyncPropBatchNodes(worldSize);
    SyncCloudBatch(worldSize);
  }

  private void SyncBatchNodes(uint worldSize) {
    var boardAabb = new Aabb(
      new Vector3(-4f, -3f, -4f),
      new Vector3((worldSize * TILE_SIZE) + 8f, 12f, (worldSize * TILE_SIZE) + 8f));

    foreach (var (key, list) in _batchLists) {
      var count = list.Count;
      if (!_batchNodes.TryGetValue(key, out var mmi) || !IsInstanceValid(mmi)) {
        if (count == 0) continue;
        var mm = new MultiMesh {
          Mesh = _meshes[key.Mesh],
          TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
          UseColors = true,
        };
        mm.InstanceCount = count + Math.Max(16, count / 4);
        mm.VisibleInstanceCount = count;

        mmi = new MultiMeshInstance3D {
          Multimesh = mm,
          MaterialOverride = GetBatchMaterial(key.Material),
          CastShadow = key.CastShadow
            ? GeometryInstance3D.ShadowCastingSetting.On
            : GeometryInstance3D.ShadowCastingSetting.Off,
          CustomAabb = boardAabb,
        };
        _staticBatchesRoot.AddChild(mmi);
        _batchNodes[key] = mmi;
      }

      var multimesh = mmi.Multimesh;
      mmi.CustomAabb = boardAabb;
      if (count == 0) {
        multimesh.VisibleInstanceCount = 0;
        mmi.Visible = false;
        continue;
      }

      if (multimesh.InstanceCount < count) {
        multimesh.InstanceCount = count + Math.Max(16, count / 4);
      }
      multimesh.VisibleInstanceCount = count;
      for (var i = 0; i < count; i++) {
        var inst = list[i];
        multimesh.SetInstanceTransform(i, inst.Transform);
        multimesh.SetInstanceColor(i, inst.Color);
      }
      mmi.Visible = true;
    }
  }

  private void SyncPropBatchNodes(uint worldSize) {
    var boardAabb = new Aabb(
      new Vector3(-4f, -3f, -4f),
      new Vector3((worldSize * TILE_SIZE) + 8f, 12f, (worldSize * TILE_SIZE) + 8f));

    foreach (var (key, list) in _propBatchLists) {
      var count = list.Count;
      if (!_propBatchNodes.TryGetValue(key, out var mmi) || !IsInstanceValid(mmi)) {
        if (count == 0) continue;
        var mm = new MultiMesh {
          Mesh = key.Mesh,
          TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
          UseColors = true,
        };
        mm.InstanceCount = count + Math.Max(8, count / 4);
        mm.VisibleInstanceCount = count;

        mmi = new MultiMeshInstance3D {
          Multimesh = mm,
          MaterialOverride = key.Translucent ? GetTranslucentPropMaterial() : GetPropMaterial(),
          CastShadow = key.CastShadow
            ? GeometryInstance3D.ShadowCastingSetting.On
            : GeometryInstance3D.ShadowCastingSetting.Off,
          CustomAabb = boardAabb,
        };
        _staticBatchesRoot.AddChild(mmi);
        _propBatchNodes[key] = mmi;
      }

      var multimesh = mmi.Multimesh;
      mmi.CustomAabb = boardAabb;
      if (count == 0) {
        multimesh.VisibleInstanceCount = 0;
        mmi.Visible = false;
        continue;
      }

      if (multimesh.InstanceCount < count) {
        multimesh.InstanceCount = count + Math.Max(8, count / 4);
      }
      multimesh.VisibleInstanceCount = count;
      for (var i = 0; i < count; i++) {
        multimesh.SetInstanceTransform(i, list[i]);
        multimesh.SetInstanceColor(i, Colors.White);
      }
      mmi.Visible = true;
    }
  }

  private void AddPropInstance(ArrayMesh mesh, bool castShadow, Transform3D transform, bool translucent = false) {
    var key = new PropBatchKey(mesh, castShadow, translucent);
    if (!_propBatchLists.TryGetValue(key, out var list)) {
      list = [];
      _propBatchLists[key] = list;
    }
    list.Add(transform);
  }

  private void AddBatchInstance(
    MeshKey meshKey,
    BatchMaterialKind material,
    bool castShadow,
    Transform3D transform,
    Color color) {
    var key = new BatchKey(meshKey, material, castShadow);
    if (!_batchLists.TryGetValue(key, out var list)) {
      list = [];
      _batchLists[key] = list;
    }
    list.Add(new BatchInstance(transform, color));
  }

  private void AddBatchBox(
    float x,
    float y,
    float z,
    BatchMaterialKind material,
    bool castShadow,
    Transform3D transform,
    Color color) =>
    AddBatchInstance(
      EnsureUnitBoxMesh(),
      material,
      castShadow,
      new Transform3D(transform.Basis.ScaledLocal(new Vector3(x, y, z)), transform.Origin),
      color);

  private void AddBatchPyramid(
    int sides,
    float bottomRadius,
    float height,
    BatchMaterialKind material,
    bool castShadow,
    Transform3D transform,
    Color color) =>
    AddBatchInstance(
      EnsureUnitPyramidMesh(sides),
      material,
      castShadow,
      new Transform3D(transform.Basis.ScaledLocal(new Vector3(bottomRadius, height, bottomRadius)), transform.Origin),
      color);

  private void AddBatchCylinder(
    int sides,
    float radius,
    float height,
    BatchMaterialKind material,
    bool castShadow,
    Transform3D transform,
    Color color) =>
    AddBatchInstance(
      EnsureUnitCylinderMesh(sides),
      material,
      castShadow,
      new Transform3D(transform.Basis.ScaledLocal(new Vector3(radius, height, radius)), transform.Origin),
      color);

  private void AppendBoardSlab(uint worldSize) {
    var mapSpan = worldSize * TILE_SIZE;
    var center = (worldSize - 1) * TILE_SIZE * 0.5f;
    var unitBox = EnsureUnitBoxMesh();

    // Upper ocean frame rim (uses unit box scaled per worldSize so changing map sizes creates zero stale batches)
    AddBatchInstance(
      unitBox,
      BatchMaterialKind.OpaqueSatin,
      castShadow: false,
      ComposeTransform(new Vector3(center, -0.07f, center), Vector3.Zero, new Vector3(mapSpan + 0.24f, 0.14f, mapSpan + 0.24f)),
      _slabRimColor);

    // Mid ocean slab skirt
    AddBatchInstance(
      unitBox,
      BatchMaterialKind.OpaqueSatin,
      castShadow: false,
      ComposeTransform(new Vector3(center, -0.34f, center), Vector3.Zero, new Vector3(mapSpan + 0.20f, 0.44f, mapSpan + 0.20f)),
      _slabOceanColor);

    // Deep floating-island underside block
    AddBatchInstance(
      unitBox,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      ComposeTransform(new Vector3(center, -0.82f, center), Vector3.Zero, new Vector3(mapSpan - 0.16f, 0.58f, mapSpan - 0.16f)),
      _slabDeepColor);
  }

  private static bool IsOceanTemple(Tile tile) =>
    (OceanTileBuilding)tile.Building == OceanTileBuilding.Temple;

  private static bool IsForestSanctuary(Tile tile) =>
    tile.GetTileBuilding<ForestTileBuilding>() == ForestTileBuilding.Sanctuary;

  private void AttachCityLabel(ClientGameState state, uint index, Vector2I pos, Tile tile, float topY) {
    var city = tile.City != 0 ? tile.GetCustomData<CityData>() : (CityData?)null;
    var anchorWorld = new Vector3(pos.X * TILE_SIZE, topY + 0.14f, (pos.Y * TILE_SIZE) + 0.44f);

    if (city is not { } c || c.Level == 0) {
      // Keep one hidden pooled Label3D per explored village/city so legacy scene queries stay intact at zero draw cost.
      var villageLabel = AcquireLabel("Village", new Color(1.0f, 0.96f, 0.84f), pixelSize: 0.0032f, noDepthTest: false, renderPriority: 4);
      villageLabel.Position = new Vector3((pos.X * TILE_SIZE) + 0.04f, topY + 0.15f, (pos.Y * TILE_SIZE) + 0.50f);
      villageLabel.Visible = false;
      _tilesRoot.AddChild(villageLabel);
      _cityLabels[index] = villageLabel;

      _badgeLayer?.SetCityBadge(index, anchorWorld, _sandColor, "Village", hasCity: false, population: 0, maxPopulation: 0, isConnected: false);
      return;
    }

    var ownerColor = TechCatalog.PlayerColor((uint)c.Owner);
    var cityName = CityNames.NameFor(tile.Biome, (uint)tile.City, pos);
    var hasPendingReward = (uint)c.Owner == state.MyPlayerId && c.PendingRewardLevel >= 2;
    var rewardSuffix = hasPendingReward ? " [Lv+!]" : "";
    var labelText = c.Connected
      ? $"{cityName} Lv.{c.Level} ★{c.Stars} ({c.Population}/{c.MaxPopulation}) ✦{rewardSuffix}"
      : $"{cityName} Lv.{c.Level} ★{c.Stars} ({c.Population}/{c.MaxPopulation}){rewardSuffix}";
    var cityLabel = AcquireLabel(labelText, ownerColor.Lightened(0.48f), pixelSize: 0.0030f, noDepthTest: false, renderPriority: 4);
    cityLabel.Position = new Vector3((pos.X * TILE_SIZE) + 0.04f, topY + 0.17f, (pos.Y * TILE_SIZE) + 0.50f);
    cityLabel.Visible = false;
    _tilesRoot.AddChild(cityLabel);
    _cityLabels[index] = cityLabel;

    var badgeText = c.Connected
      ? $"{cityName} • ★{c.Stars} ✦{rewardSuffix}"
      : $"{cityName} • ★{c.Stars}{rewardSuffix}";
    var teamId = state.GetPlayer((uint)c.Owner)?.TeamId ?? 0;
    _badgeLayer?.SetCityBadge(index, anchorWorld, ownerColor, badgeText, hasCity: true, c.Population, c.MaxPopulation, c.Connected, hasPendingReward, teamId);
  }

  private void AppendLandBase(ClientGameState state, Vector2I pos, Vector3 tileOrigin, TribeType biome, float checker) {
    var baseGround = TechCatalog.BiomeGroundColor(biome).Lerp(_landDesaturateTarget, 0.12f);
    var topColor = AdjustBrightness(baseGround, checker);
    var bevelColor = topColor.Darkened(0.22f).Lerp(_earthColor, 0.48f);
    var earthColor = topColor.Darkened(0.42f).Lerp(_darkEarthColor, 0.58f);

    // Lower earth cliff slab
    AddBatchBox(
      0.985f,
      0.36f,
      0.985f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, -0.04f, 0f)),
      earthColor);

    // Thin bevel soil band between cliff and turf cap
    AddBatchBox(
      0.982f,
      0.035f,
      0.982f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, 0.145f, 0f)),
      bevelColor);

    // Sculpted beveled turf top cap with subtle baked AO
    AddBatchInstance(
      EnsureBeveledTileCapMesh(),
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, LAND_TOP_Y - 0.045f, 0f)),
      topColor);

    // Warm sandy shoreline bevel where land meets explored water or ocean
    const float shoreH = 0.068f;
    foreach (var dir in _cardinalDirs) {
      var n = pos + dir;
      if (!state.IsInside(n) || !state.IsTileExplored(n)) continue;
      var nk = state.Grid[n].Kind;
      if (nk != TileKind.Water && nk != TileKind.Ocean) continue;

      if (dir.X != 0) {
        AddBatchBox(
          0.075f,
          shoreH,
          0.985f,
          BatchMaterialKind.OpaqueMatte,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.478f, WATER_TOP_Y + 0.024f, 0f)),
          _sandColor);
      } else {
        AddBatchBox(
          0.985f,
          shoreH,
          0.075f,
          BatchMaterialKind.OpaqueMatte,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, WATER_TOP_Y + 0.024f, dir.Y * 0.478f)),
          _sandColor);
      }
    }
  }

  private void AppendWaterBase(Vector3 tileOrigin, float topY, float width, Color color) {
    var height = topY + 0.16f;
    AddBatchBox(
      width,
      height,
      width,
      BatchMaterialKind.WaterSurface,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, topY - (height * 0.5f), 0f)),
      color);
  }

  private void AppendWaterFoam(ClientGameState state, Vector2I pos, Vector3 tileOrigin, float topY) {
    foreach (var dir in _cardinalDirs) {
      var n = pos + dir;
      if (!state.IsInside(n) || !state.IsTileExplored(n)) continue;
      if (!TroopMovement.IsGround(state.Grid[n])) continue;

      if (dir.X != 0) {
        AddBatchBox(
          0.055f,
          0.012f,
          0.96f,
          BatchMaterialKind.TransparentUnshaded,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.455f, topY + 0.006f, 0f)),
          _foamColor);
      } else {
        AddBatchBox(
          0.96f,
          0.012f,
          0.055f,
          BatchMaterialKind.TransparentUnshaded,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, topY + 0.006f, dir.Y * 0.455f)),
          _foamColor);
      }
    }
  }

  private void AppendOceanWaveCrest(Vector3 tileOrigin, uint hash, float topY) {
    if ((hash % 3) != 0) return;
    var ox = (((hash >> 2) & 7) - 3.5f) * 0.08f;
    var oz = (((hash >> 6) & 7) - 3.5f) * 0.08f;
    AddBatchBox(
      0.24f,
      0.008f,
      0.04f,
      BatchMaterialKind.TransparentUnshaded,
      castShadow: false,
      ComposeTransform(
        tileOrigin + new Vector3(ox, topY + 0.004f, oz),
        new Vector3(0f, Mathf.DegToRad(45f), 0f),
        Vector3.One),
      _oceanWaveCrestColor);
  }

  private void AppendTileOverlay(Vector3 tileOrigin, TileKind kind, TileOverlay overlay, uint hash) {
    var topY = TileTopY(kind);
    switch (overlay) {
      case TileOverlay.Ice:
        AddPropInstance(
          _propBuilder.GetOverlayMesh(TileOverlay.Ice),
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, topY + 0.002f, 0f)));
        break;

      case TileOverlay.Algae:
        AddPropInstance(
          _propBuilder.GetOverlayMesh(TileOverlay.Algae),
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, topY + 0.002f, 0f)));
        break;

      case TileOverlay.Flooded:
        AddPropInstance(
          _propBuilder.GetOverlayMesh(TileOverlay.Flooded),
          castShadow: false,
          ComposeTransform(tileOrigin + new Vector3(0f, topY + 0.001f, 0f), Vector3.Zero, new Vector3(1f, 0.45f, 1f)),
          translucent: true);
        break;

      case TileOverlay.Spores:
        AddPropInstance(
          _propBuilder.GetOverlayMesh(TileOverlay.Spores),
          castShadow: false,
          ComposeTransform(
            tileOrigin + new Vector3(0f, topY + 0.002f, 0f),
            new Vector3(0f, Mathf.DegToRad((hash % 4) * 90f), 0f),
            Vector3.One));
        break;
    }
  }

  private void AppendFieldContent(Transform3D tileTransform, ClientGameState state, Tile tile, uint hash, float topY, bool hasTroop) {
    var building = tile.GetTileBuilding<FieldTileBuilding>();
    if (building != FieldTileBuilding.None) {
      AppendFieldBuilding(tileTransform, state, tile, building, topY, hasTroop);
      return;
    }

    switch (tile.GetTileModifier<FieldTileModifier>()) {
      case FieldTileModifier.Fruit: {
        var fruitTransform = tileTransform * ComposeTransform(
          hasTroop ? new Vector3(-0.18f, topY, -0.16f) : new Vector3(0f, topY, 0f),
          new Vector3(0f, Mathf.DegToRad((hash % 8) * 45f), 0f),
          hasTroop ? Vector3.One * 0.75f : Vector3.One);
        AddPropInstance(_propBuilder.GetResourceMesh(PropResourceKind.Fruit), castShadow: true, fruitTransform);
        break;
      }

      case FieldTileModifier.Crop: {
        var cropTransform = tileTransform * ComposeTransform(
          hasTroop ? new Vector3(-0.18f, topY, -0.16f) : new Vector3(0f, topY, 0f),
          new Vector3(0f, Mathf.DegToRad((hash % 4) * 90f), 0f),
          hasTroop ? Vector3.One * 0.75f : Vector3.One);
        AddPropInstance(_propBuilder.GetResourceMesh(PropResourceKind.Crop), castShadow: false, cropTransform);
        break;
      }
    }
  }

  private void AppendForestTrees(Tile tile, Vector3 tileOrigin, uint hash, float topY, bool hasTroop) {
    var isSanctuary = IsForestSanctuary(tile);
    var building = tile.GetTileBuilding<ForestTileBuilding>();
    var hasBuilding = building != ForestTileBuilding.None || isSanctuary;
    AddPropInstance(
      _propBuilder.GetBiomeTreeClusterMesh(tile.Biome, (int)(hash % 3), hasBuilding, hasTroop),
      castShadow: true,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, topY, 0f)));
  }

  private void AppendForestContent(Transform3D tileTransform, Tile tile, uint hash, float topY, bool hasTroop) {
    var isSanctuary = IsForestSanctuary(tile);
    var building = tile.GetTileBuilding<ForestTileBuilding>();
    var hasBuilding = building != ForestTileBuilding.None || isSanctuary;
    var hasAnimal = !hasBuilding && tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal;

    if (hasBuilding) {
      var buildingTransform = tileTransform * ComposePropHolder(topY, hasTroop, -0.16f, -0.16f, 0.75f);
      if (isSanctuary) {
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Sanctuary), castShadow: true, buildingTransform);
      } else if (building == ForestTileBuilding.LumberHut) {
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.LumberHut), castShadow: true, buildingTransform);
      } else if (building == ForestTileBuilding.Temple) {
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.ForestTemple), castShadow: true, buildingTransform);
      }
    } else if (hasAnimal) {
      var animalTransform = tileTransform * ComposeTransform(
        hasTroop ? new Vector3(-0.18f, topY, -0.14f) : new Vector3(0f, topY, 0.02f),
        new Vector3(0f, Mathf.DegToRad(30f + ((hash % 4) * 28f)), 0f),
        hasTroop ? Vector3.One * 0.78f : Vector3.One);
      AddPropInstance(_propBuilder.GetAnimalMesh(tile.Biome), castShadow: true, animalTransform);
    }
  }

  private void AppendMountainPeak(Tile tile, Vector3 tileOrigin, uint hash, float topY, bool hasTroop) {
    AddPropInstance(
      _propBuilder.GetMountainMesh(tile.Biome, (int)(hash % 3), hasTroop),
      castShadow: true,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, topY, 0f)));
  }

  private void AppendMountainContent(Transform3D tileTransform, Tile tile, float topY, bool hasTroop) {
    var building = tile.GetTileBuilding<MountainTileBuilding>();
    var hasOre = building == MountainTileBuilding.None &&
      tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore;

    if (hasOre) {
      var oreTransform = tileTransform * ComposeTransform(
        hasTroop ? new Vector3(0.22f, topY, -0.14f) : new Vector3(0.14f, topY, 0.22f),
        Vector3.Zero,
        hasTroop ? Vector3.One * 0.75f : Vector3.One * 0.95f);
      AddPropInstance(_propBuilder.GetResourceMesh(PropResourceKind.Ore), castShadow: true, oreTransform);
    } else if (building == MountainTileBuilding.Mine) {
      var mineTransform = tileTransform * ComposeTransform(
        hasTroop ? new Vector3(0.20f, topY, -0.14f) : new Vector3(0.10f, topY, 0.16f),
        Vector3.Zero,
        hasTroop ? Vector3.One * 0.56f : Vector3.One * 0.72f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Mine), castShadow: true, mineTransform);
    } else if (building == MountainTileBuilding.Temple) {
      var templeTransform = tileTransform * (hasTroop
        ? ComposePropHolder(topY, true, 0.24f, -0.22f, 0.50f)
        : ComposePropHolder(topY + 0.02f, true, 0.22f, 0.22f, 0.60f));
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.MountainTemple), castShadow: true, templeTransform);
    }
  }

  private void AppendWaterContent(Transform3D tileTransform, ClientGameState state, Vector2I pos, Tile tile, uint hash, float topY, bool hasTroop) {
    var surfaceY = topY + OverlaySurfaceOffset(state.GetOverlay(pos));
    if (tile.Building == 6) {
      var iceBankTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.68f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.IceBank), castShadow: true, iceBankTransform);
      return;
    }
    var building = tile.GetTileBuilding<WaterTileBuilding>();
    if (building == WaterTileBuilding.Port) {
      var rotYRad = GetPortLandDirection(state, pos) is { } ld ? Mathf.Atan2(ld.X, ld.Y) : 0f;
      var portTransform = tileTransform * ComposeTransform(new Vector3(0f, topY, 0f), new Vector3(0f, rotYRad, 0f), Vector3.One);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Port), castShadow: true, portTransform);
      return;
    }
    if (building == WaterTileBuilding.Temple) {
      var templeTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.66f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.WaterTemple), castShadow: true, templeTransform);
      return;
    }
    if (building == WaterTileBuilding.Outpost) {
      var outpostTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.76f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Outpost), castShadow: true, outpostTransform);
      return;
    }
    if (building == WaterTileBuilding.Algae) {
      var algaeTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.74f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Algae), castShadow: true, algaeTransform);
      return;
    }
    if (tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Fish) {
      var fishTransform = tileTransform * ComposeTransform(new Vector3(0f, topY, 0f), new Vector3(0f, Mathf.DegToRad((hash % 8) * 45f), 0f), Vector3.One);
      AddPropInstance(_propBuilder.GetResourceMesh(PropResourceKind.Fish), castShadow: false, fishTransform);
    }
  }

  private void AppendOceanContent(Transform3D tileTransform, ClientGameState state, Vector2I pos, Tile tile, uint hash, float topY, bool hasTroop) {
    var surfaceY = topY + OverlaySurfaceOffset(state.GetOverlay(pos));
    if (tile.Building == 6) {
      var iceBankTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.68f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.IceBank), castShadow: true, iceBankTransform);
      return;
    }
    if (IsOceanTemple(tile)) {
      var templeTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.66f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.OceanTemple), castShadow: true, templeTransform);
      return;
    }
    var building = (OceanTileBuilding)tile.Building;
    if (building == OceanTileBuilding.Outpost) {
      var outpostTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.76f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Outpost), castShadow: true, outpostTransform);
      return;
    }
    if (building == OceanTileBuilding.Algae) {
      var algaeTransform = tileTransform * ComposePropHolder(surfaceY, hasTroop, -0.18f, -0.18f, 0.74f);
      AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Algae), castShadow: true, algaeTransform);
      return;
    }
    if (tile.GetTileModifier<OceanTileModifier>() == OceanTileModifier.Fish) {
      var fishTransform = tileTransform * ComposeTransform(new Vector3(0f, topY, 0f), new Vector3(0f, Mathf.DegToRad((hash % 8) * 45f), 0f), Vector3.One);
      AddPropInstance(_propBuilder.GetResourceMesh(PropResourceKind.Fish), castShadow: false, fishTransform);
    }
  }

  private static bool CapitalHasEmbassy(ClientGameState state, uint ownerId, out Color accentColor) {
    var owner = state.GetPlayer(ownerId);
    if (owner?.Embassies is { Count: > 0 } ownedEmbassies) {
      accentColor = TechCatalog.PlayerColor(ownedEmbassies[0]);
      return true;
    }

    var players = state.Players;
    for (var i = 0; i < players.Count; i++) {
      var other = players[i];
      if (other.PlayerId != ownerId && other.Embassies != null && other.Embassies.Contains(ownerId)) {
        accentColor = TechCatalog.PlayerColor(other.PlayerId);
        return true;
      }
    }

    accentColor = Colors.White;
    return false;
  }

  private void AppendVillageOrCity(ClientGameState state, Vector3 tileOrigin, Tile tile, float topY) {
    var city = tile.City != 0 ? tile.GetCustomData<CityData>() : (CityData?)null;
    var transform = new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, topY, 0f));

    if (city is not { } c || c.Level == 0) {
      AddPropInstance(
        _propBuilder.GetCityMesh(tile.Biome, Colors.White, 0, capital: false, wall: false, forge: false, neutralVillage: true),
        castShadow: true,
        transform);
      return;
    }

    var ownerColor = TechCatalog.PlayerColor((uint)c.Owner);
    AddPropInstance(
      _propBuilder.GetCityMesh(tile.Biome, ownerColor, c.Level, c.Capital, c.Wall, c.Forge, neutralVillage: false),
      castShadow: true,
      transform);

    if (c.Capital && CapitalHasEmbassy(state, (uint)c.Owner, out var embassyAccent)) {
      AddPropInstance(
        _propBuilder.GetEmbassyMesh(embassyAccent),
        castShadow: true,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0.30f, topY + PLAZA_SURFACE_OFFSET, 0.20f)));
    }
  }

  private void AppendRoad(ClientGameState state, Vector2I pos, Vector3 tileOrigin, float topY, bool isBridge) {
    var surfaceColor = isBridge ? _plankColor : _roadColor;
    var curbColor = isBridge ? _darkWoodColor : _roadCurbColor;
    var y = topY + (isBridge ? 0.018f : ROAD_SURFACE_OFFSET);
    var yCurb = topY + (isBridge ? 0.015f : ROAD_CURB_OFFSET);

    // Slim flush cobbled hub disc with darker stone curb
    AddBatchCylinder(
      12, ROAD_CURB_WIDTH * 0.68f, 0.004f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, yCurb, 0f)),
      curbColor);
    AddBatchCylinder(
      12, ROAD_SURFACE_WIDTH * 0.68f, 0.006f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, y, 0f)),
      surfaceColor);

    var connected = false;
    foreach (var dir in _allDirs) {
      var n = pos + dir;
      if (!state.IsInside(n) || !state.IsTileExplored(n)) continue;
      if (!IsRoadEndpoint(state.Grid[n])) continue;

      connected = true;
      AppendRoadArm(tileOrigin, dir, y, yCurb, surfaceColor, curbColor, isBridge);
    }

    if (!connected) {
      AddBatchBox(
        0.42f,
        0.006f,
        ROAD_SURFACE_WIDTH,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, y, 0f)),
        surfaceColor);
      AddBatchBox(
        ROAD_SURFACE_WIDTH,
        0.006f,
        0.42f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, y, 0f)),
        surfaceColor);
    }

    // Rounded cobble hub stepping stones
    var stoneColor = surfaceColor.Lightened(0.08f);
    AddBatchCylinder(
      6, 0.022f, 0.004f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(-0.028f, y + 0.003f, -0.022f)),
      stoneColor);
    AddBatchCylinder(
      6, 0.019f, 0.004f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0.030f, y + 0.003f, 0.024f)),
      stoneColor);
  }

  private void AppendCityRoadStubs(ClientGameState state, Vector2I pos, Vector3 tileOrigin, float topY) {
    var y = topY + ROAD_SURFACE_OFFSET;
    var yCurb = topY + ROAD_CURB_OFFSET;

    foreach (var dir in _allDirs) {
      var n = pos + dir;
      if (!state.IsInside(n) || !state.IsTileExplored(n)) continue;
      if (!IsRoadEndpoint(state.Grid[n])) continue;

      AppendRoadArm(tileOrigin, dir, y, yCurb, _roadColor, _roadCurbColor, isBridge: false);
    }
  }

  private void AppendRoadArm(
    Vector3 tileOrigin,
    Vector2I dir,
    float y,
    float yCurb,
    Color surfaceColor,
    Color curbColor,
    bool isBridge) {
    var isDiagonal = dir.X != 0 && dir.Y != 0;
    if (isDiagonal) {
      // Corner-to-corner diagonal road rotated 45 degrees (reaches past 0.5,0.5 so zero gaps)
      var angle = -Mathf.Atan2(dir.Y, dir.X);
      var midX = dir.X * 0.25f;
      var midZ = dir.Y * 0.25f;
      var rot = new Vector3(0f, angle, 0f);

      AddBatchBox(
        0.74f,
        0.004f,
        ROAD_CURB_WIDTH,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        ComposeTransform(tileOrigin + new Vector3(midX, yCurb, midZ), rot, Vector3.One),
        curbColor);
      AddBatchBox(
        0.72f,
        0.006f,
        ROAD_SURFACE_WIDTH,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        ComposeTransform(tileOrigin + new Vector3(midX, y, midZ), rot, Vector3.One),
        surfaceColor);

      if (!isBridge) {
        var pebbleColor = surfaceColor.Lightened(0.08f);
        var stepDir = new Vector3(dir.X, 0f, dir.Y);
        AddBatchCylinder(
          6, 0.022f, 0.004f,
          BatchMaterialKind.OpaqueMatte,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + (stepDir * 0.16f) + new Vector3(0f, y + 0.003f, 0f)),
          pebbleColor);
        AddBatchCylinder(
          6, 0.020f, 0.004f,
          BatchMaterialKind.OpaqueMatte,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + (stepDir * 0.34f) + new Vector3(0f, y + 0.003f, 0f)),
          pebbleColor);
      }
      return;
    }

    if (dir.X != 0) {
      AddBatchBox(
        0.54f,
        0.004f,
        ROAD_CURB_WIDTH,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.26f, yCurb, 0f)),
        curbColor);
      AddBatchBox(
        0.52f,
        0.006f,
        ROAD_SURFACE_WIDTH,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.26f, y, 0f)),
        surfaceColor);
    } else {
      AddBatchBox(
        ROAD_CURB_WIDTH,
        0.004f,
        0.54f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, yCurb, dir.Y * 0.26f)),
        curbColor);
      AddBatchBox(
        ROAD_SURFACE_WIDTH,
        0.006f,
        0.52f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, y, dir.Y * 0.26f)),
        surfaceColor);
    }
  }

  private static bool IsRoadEndpoint(Tile tile) =>
    TroopMovement.IsRoad(tile) ||
    (tile.Kind == TileKind.Water && tile.GetTileBuilding<WaterTileBuilding>() == WaterTileBuilding.Port);

  private static Transform3D ComposePropHolder(
    float topY,
    bool shifted,
    float shiftX,
    float shiftZ,
    float scale) => new(
    shifted ? Basis.Identity.ScaledLocal(Vector3.One * scale) : Basis.Identity,
    shifted ? new Vector3(shiftX, topY, shiftZ) : new Vector3(0f, topY, 0f));

  private static TribeType? ResolveTileOwnerTribe(ClientGameState state, Tile tile) =>
    tile.Owner > 0 && state.GetPlayer((uint)tile.Owner) is { } p ? (TribeType)p.Tribe : null;

  private static float OverlaySurfaceOffset(TileOverlay overlay) => overlay switch {
    TileOverlay.Ice => 0.036f,
    TileOverlay.Algae => 0.028f,
    _ => 0f,
  };

  private void AppendFieldBuilding(
    Transform3D tileTransform,
    ClientGameState state,
    Tile tile,
    FieldTileBuilding building,
    float topY,
    bool hasTroop) {
    if (building == FieldTileBuilding.Farm) {
      if (ResolveTileOwnerTribe(state, tile) == TribeType.Cymanti || tile.Biome == TribeType.Cymanti) {
        var fungiTransform = tileTransform * ComposePropHolder(topY, hasTroop, -0.16f, -0.16f, 0.78f);
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Fungi), castShadow: true, fungiTransform);
      } else {
        AddPropInstance(
          _propBuilder.GetBuildingMesh(PropBuildingKind.Farm),
          castShadow: true,
          tileTransform * new Transform3D(Basis.Identity, new Vector3(0f, topY, 0f)));
      }
      return;
    }

    var holderTransform = tileTransform * ComposePropHolder(topY, hasTroop, -0.16f, -0.16f, 0.76f);
    switch (building) {
      case FieldTileBuilding.Windmill:
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Windmill), castShadow: true, holderTransform);
        break;
      case FieldTileBuilding.Sawmill:
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Sawmill), castShadow: true, holderTransform);
        break;
      case FieldTileBuilding.Forge:
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Forge), castShadow: true, holderTransform);
        break;
      case FieldTileBuilding.Temple:
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.FieldTemple), castShadow: true, holderTransform);
        break;
      case FieldTileBuilding.Altar:
        var altarKind = ResolveTileOwnerTribe(state, tile) == TribeType.Polaris || tile.Biome == TribeType.Polaris
          ? PropBuildingKind.IceBank
          : PropBuildingKind.FieldTemple;
        AddPropInstance(_propBuilder.GetBuildingMesh(altarKind), castShadow: true, holderTransform);
        break;
      case FieldTileBuilding.Market:
        AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Market), castShadow: true, holderTransform);
        break;
    }
  }

  private void AppendAmbientTufts(Vector3 tileOrigin, TribeType biome, float topY, uint hash) {
    if ((hash % 3) != 0) return;
    var tuftColor = TechCatalog.BiomeGroundColor(biome).Darkened(0.16f);
    var ox = (((hash >> 3) & 7) - 3.5f) * 0.065f;
    var oz = (((hash >> 7) & 7) - 3.5f) * 0.065f;
    AddBatchPyramid(
      4, 0.042f, 0.085f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(ox, topY + 0.04f, oz)),
      tuftColor);
    AddBatchPyramid(
      4, 0.042f, 0.085f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(ox + 0.06f, topY + 0.032f, oz + 0.04f)),
      tuftColor);
  }

  private void AppendRuinProp(Transform3D tileTransform, float topY, uint hash, bool hasTroop) {
    var ruinTransform = tileTransform * ComposeTransform(
      hasTroop ? new Vector3(-0.16f, topY, -0.16f) : new Vector3(0f, topY, 0f),
      new Vector3(0f, Mathf.DegToRad((hash % 2) * 90f), 0f),
      hasTroop ? Vector3.One * 0.76f : Vector3.One);
    AddPropInstance(_propBuilder.GetBuildingMesh(PropBuildingKind.Ruin), castShadow: true, ruinTransform);
  }

  private static Vector2I? GetPortLandDirection(ClientGameState state, Vector2I pos) {
    foreach (var dir in _cardinalDirs) {
      var n = pos + dir;
      if (state.IsInside(n) && TroopMovement.IsGround(state.Grid[n])) {
        return dir;
      }
    }
    return null;
  }

  private void AppendBorder(ClientGameState state, Vector2I pos, Vector3 tileOrigin, Tile tile) {
    var edgeLeft = !state.IsInside(pos + new Vector2I(-1, 0)) || state.Grid[pos + new Vector2I(-1, 0)].Owner != tile.Owner;
    var edgeRight = !state.IsInside(pos + new Vector2I(1, 0)) || state.Grid[pos + new Vector2I(1, 0)].Owner != tile.Owner;
    var edgeBack = !state.IsInside(pos + new Vector2I(0, -1)) || state.Grid[pos + new Vector2I(0, -1)].Owner != tile.Owner;
    var edgeFront = !state.IsInside(pos + new Vector2I(0, 1)) || state.Grid[pos + new Vector2I(0, 1)].Owner != tile.Owner;

    if (!edgeLeft && !edgeRight && !edgeBack && !edgeFront) return;

    var baseColor = TechCatalog.PlayerColor((uint)tile.Owner);
    var color = new Color(baseColor.R, baseColor.G, baseColor.B, BORDER_ALPHA);
    var basePos = tileOrigin + new Vector3(0f, TileTopY(tile.Kind) + 0.009f, 0f);

    if (edgeRight) AppendDashedBorderEdge(basePos, new Vector3(BORDER_EDGE, 0f, 0f), alongX: false, color);
    if (edgeLeft) AppendDashedBorderEdge(basePos, new Vector3(-BORDER_EDGE, 0f, 0f), alongX: false, color);
    if (edgeFront) AppendDashedBorderEdge(basePos, new Vector3(0f, 0f, BORDER_EDGE), alongX: true, color);
    if (edgeBack) AppendDashedBorderEdge(basePos, new Vector3(0f, 0f, -BORDER_EDGE), alongX: true, color);

    // Crisp tiny rounded corner dots at every corner adjacent to a drawn border edge
    var cornerHeight = BORDER_HEIGHT + 0.002f;
    if (edgeLeft || edgeBack) {
      AddBatchCylinder(
        8, BORDER_CORNER_RADIUS, cornerHeight,
        BatchMaterialKind.TransparentUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(-BORDER_EDGE, 0f, -BORDER_EDGE)),
        color);
    }
    if (edgeRight || edgeBack) {
      AddBatchCylinder(
        8, BORDER_CORNER_RADIUS, cornerHeight,
        BatchMaterialKind.TransparentUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(BORDER_EDGE, 0f, -BORDER_EDGE)),
        color);
    }
    if (edgeLeft || edgeFront) {
      AddBatchCylinder(
        8, BORDER_CORNER_RADIUS, cornerHeight,
        BatchMaterialKind.TransparentUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(-BORDER_EDGE, 0f, BORDER_EDGE)),
        color);
    }
    if (edgeRight || edgeFront) {
      AddBatchCylinder(
        8, BORDER_CORNER_RADIUS, cornerHeight,
        BatchMaterialKind.TransparentUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(BORDER_EDGE, 0f, BORDER_EDGE)),
        color);
    }
  }

  private void AppendDashedBorderEdge(Vector3 basePos, Vector3 edgeOffset, bool alongX, Color color) {
    for (var i = -1; i <= 1; i++) {
      var slide = i * BORDER_DASH_SPACING;
      var pos = basePos + edgeOffset + (alongX ? new Vector3(slide, 0f, 0f) : new Vector3(0f, 0f, slide));
      var sx = alongX ? BORDER_DASH_LEN : BORDER_THICKNESS;
      var sz = alongX ? BORDER_THICKNESS : BORDER_DASH_LEN;
      AddBatchBox(
        sx, BORDER_HEIGHT, sz,
        BatchMaterialKind.TransparentUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, pos),
        color);
    }
  }

  private static Color TeamBadgeColor(byte teamId) => teamId switch {
    1 => new Color(0.220f, 0.741f, 0.973f), // T1 Cyan #38BDF8
    2 => new Color(0.961f, 0.620f, 0.043f), // T2 Amber #F59E0B
    3 => new Color(0.204f, 0.827f, 0.600f), // T3 Emerald #34D399
    4 => new Color(0.984f, 0.443f, 0.522f), // T4 Rose #FB7185
    _ => Colors.White,
  };

  private static TribeType ResolveTroopTribe(ClientGameState state, TroopData troop) =>
    state.GetPlayer(troop.Player) is { } player ? (TribeType)player.Tribe : TribeType.Imperius;

  private static bool IsTroopExhausted(ClientGameState state, Vector2I pos, TroopData troop) =>
    troop.Player == state.MyPlayerId && state.IsMyTurn && !state.CanUnitAct(pos);

  private void BuildTroopNode(
    ClientGameState state,
    Vector2I pos,
    TroopData troop,
    TribeType tribe,
    bool exhausted,
    bool readyRing,
    Vector3 worldPos,
    TroopVisualKey visualKey) {
    var baseColor = TechCatalog.PlayerColor(troop.Player);
    var isNaval = UnitMeshBuilder.IsNavalUnit(troop.Type);
    var isStealth = troop.Type is TroopType.Cloak or TroopType.Dinghy;
    var teamId = visualKey.TeamId;

    var node = new Node3D {
      Name = $"U_{pos.X}_{pos.Y}",
      Position = worldPos,
    };

    var model = new Node3D();
    if (isNaval) {
      var tile = state.Grid[pos];
      if (tile.Kind == TileKind.Water &&
          tile.GetTileBuilding<WaterTileBuilding>() == WaterTileBuilding.Port &&
          GetPortLandDirection(state, pos) is { } landDir) {
        model.Rotation = new Vector3(0f, Mathf.Atan2(-landDir.X, -landDir.Y), 0f);
      } else {
        model.RotationDegrees = new Vector3(0f, 35f, 0f);
      }
    } else {
      model.RotationDegrees = new Vector3(0f, 45f, 0f);
    }

    var unitMesh = _unitBuilder.GetUnitMesh(troop.Type, tribe, troop.Player, baseColor, exhausted);
    model.AddChild(CreateMesh(
      unitMesh,
      isStealth ? GetStealthUnitMaterial() : GetUnitMaterial(),
      Vector3.Zero,
      castShadow: !isStealth));

    if (isStealth) {
      var auraMat = GetMaterial(
        new Color(0.42f, 0.48f, 0.86f, 0.38f),
        roughness: 1.0f,
        transparent: true,
        unshaded: true);
      var auraRing = CreateMesh(GetTorusMesh(0.135f, 0.168f, 8, 20), auraMat, new Vector3(0f, 0.007f, 0f), castShadow: false);
      auraRing.Scale = new Vector3(1f, 0.20f, 1f);
      model.AddChild(auraRing);
    }

    if (teamId is >= 1 and <= 4) {
      var teamColor = TeamBadgeColor(teamId);
      var teamRingMat = GetMaterial(
        new Color(teamColor.R, teamColor.G, teamColor.B, 0.78f),
        roughness: 0.28f,
        transparent: true,
        unshaded: true);
      var teamRing = CreateMesh(GetTorusMesh(0.174f, 0.192f, 8, 20), teamRingMat, new Vector3(0f, 0.010f, 0f), castShadow: false);
      teamRing.Scale = new Vector3(1f, 0.22f, 1f);
      model.AddChild(teamRing);
    }

    if (!isNaval) {
      // Soft dark contact shadow disc grounding the sculpted figurine onto the tile surface
      var shadowScale = troop.Type is
        TroopType.Giant or TroopType.Knight or TroopType.Catapult or
        TroopType.Gaami or TroopType.Crab or TroopType.IceFortress or
        TroopType.Doomux or TroopType.Centipede ? 1.22f : 1.0f;
      var shadowMat = GetMaterial(_contactShadowColor, roughness: 1.0f, transparent: true, unshaded: true);
      var shadowDisc = CreateMesh(GetCylinderMesh(0.17f, 0.17f, 0.004f, 16), shadowMat, new Vector3(0f, 0.004f, 0f), castShadow: false);
      shadowDisc.Scale = new Vector3(shadowScale, 1f, shadowScale);
      model.AddChild(shadowDisc);
    } else {
      // Crisp translucent white V-foam wake flanking the stern
      var wakeMat = GetMaterial(_wakeFoamColor, roughness: 1.0f, transparent: true, unshaded: true);
      var wakeBar = GetBoxMesh(0.036f, 0.006f, 0.24f);
      var wakeL = CreateMesh(wakeBar, wakeMat, new Vector3(-0.145f, 0.008f, -0.17f), castShadow: false);
      wakeL.RotationDegrees = new Vector3(0f, 24f, 0f);
      model.AddChild(wakeL);
      var wakeR = CreateMesh(wakeBar, wakeMat, new Vector3(0.145f, 0.008f, -0.17f), castShadow: false);
      wakeR.RotationDegrees = new Vector3(0f, -24f, 0f);
      model.AddChild(wakeR);
    }

    if (readyRing) {
      var haloMat = GetMaterial(_readyHaloColor, roughness: 0.25f, transparent: true, unshaded: true);
      var halo = CreateMesh(GetTorusMesh(0.198f, 0.222f, 8, 22), haloMat, new Vector3(0f, 0.014f, 0f), castShadow: false);
      halo.Scale = new Vector3(1f, 0.25f, 1f);
      model.AddChild(halo);
    }

    var status = visualKey.Status;
    if (status.HasFlag(TroopStatusFlags.Frozen)) {
      var iceMat = GetFrozenCrystalMaterial();
      var cageH = Mathf.Clamp(UnitMeshBuilder.GetUnitTopY(troop.Type) * 0.92f, 0.48f, 0.88f);
      model.AddChild(CreateMesh(GetBoxMesh(0.36f, cageH, 0.36f), iceMat, new Vector3(0f, cageH * 0.5f, 0f), castShadow: false));
      var shardMesh = GetPyramidMesh(4, 0.075f, 0.24f);
      for (var i = 0; i < 4; i++) {
        var angle = Mathf.DegToRad(45f + (i * 90f));
        var shard = CreateMesh(
          shardMesh,
          iceMat,
          new Vector3(Mathf.Cos(angle) * 0.21f, 0.10f, Mathf.Sin(angle) * 0.21f),
          castShadow: false);
        shard.Rotation = new Vector3(0.34f, (Mathf.Pi * 0.5f) - angle, 0f);
        model.AddChild(shard);
      }
    }

    if (status.HasFlag(TroopStatusFlags.Poisoned)) {
      var venomMat = GetMaterial(
        new Color(0.46f, 1.0f, 0.16f, 0.86f),
        roughness: 0.25f,
        transparent: true,
        unshaded: true);
      var venomRing = CreateMesh(GetTorusMesh(0.155f, 0.178f, 8, 20), venomMat, new Vector3(0f, 0.016f, 0f), castShadow: false);
      venomRing.Scale = new Vector3(1f, 0.24f, 1f);
      model.AddChild(venomRing);

      var bubbleMesh = GetFacetedSphereMesh(0.026f, 6, 4);
      model.AddChild(CreateMesh(bubbleMesh, venomMat, new Vector3(0.18f, 0.16f, 0.16f), castShadow: false));
      model.AddChild(CreateMesh(bubbleMesh, venomMat, new Vector3(-0.18f, 0.24f, 0.16f), castShadow: false));
      model.AddChild(CreateMesh(bubbleMesh, venomMat, new Vector3(0.18f, 0.32f, -0.16f), castShadow: false));
      model.AddChild(CreateMesh(bubbleMesh, venomMat, new Vector3(-0.18f, 0.20f, -0.16f), castShadow: false));
    }

    if (status.HasFlag(TroopStatusFlags.Boosted)) {
      var boostMat = GetMaterial(
        new Color(0.90f, 1.0f, 0.28f, 0.88f),
        roughness: 0.22f,
        transparent: true,
        unshaded: true);
      var boostRing = CreateMesh(GetTorusMesh(0.226f, 0.248f, 8, 22), boostMat, new Vector3(0f, 0.012f, 0f), castShadow: false);
      boostRing.Scale = new Vector3(1f, 0.22f, 1f);
      model.AddChild(boostRing);

      var chevronMesh = GetPyramidMesh(4, 0.026f, 0.068f);
      for (var i = 0; i < 4; i++) {
        var angle = i * Mathf.Pi * 0.5f;
        model.AddChild(CreateMesh(
          chevronMesh,
          boostMat,
          new Vector3(Mathf.Cos(angle) * 0.238f, 0.06f, Mathf.Sin(angle) * 0.238f),
          castShadow: false));
      }
    }

    node.AddChild(model);
    _troopsRoot.AddChild(node);
    _troopNodes[pos] = node;
    _troopVisualKeys[pos] = visualKey;
    _lastTroopPlayers[pos] = troop.Player;
    _lastTroopTypes[pos] = troop.Type;

    var maxHp = state.Troops[troop.Type].MaxHp + (troop.Veteran ? 5u : 0u);
    var hpRatio = maxHp > 0 ? Mathf.Clamp((float)troop.Hp / maxHp, 0f, 1f) : 1f;
    var hpText = troop.Veteran ? $"★{troop.Hp}" : $"{troop.Hp}";
    var topOffsetY = UnitMeshBuilder.GetUnitTopY(troop.Type) + 0.12f;
    _badgeLayer?.SetUnitBadge(pos, node, topOffsetY, baseColor, hpText, hpRatio, exhausted, teamId);
  }

  private Node3D CreateBorderFrame(
    Color color,
    float thickness,
    float height,
    float size,
    Color? emission = null,
    float emissionEnergy = 0f,
    bool transparent = false) {
    var frame = new Node3D();
    var mat = GetMaterial(
      color,
      roughness: 0.30f,
      emission: emission,
      emissionEnergy: emissionEnergy,
      transparent: transparent || color.A < 0.99f,
      unshaded: true);

    var horiz = GetBoxMesh(size, height, thickness);
    var vert = GetBoxMesh(thickness, height, size);
    var offset = (size - thickness) * 0.5f;

    frame.AddChild(CreateMesh(horiz, mat, new Vector3(0f, 0f, offset), castShadow: false));
    frame.AddChild(CreateMesh(horiz, mat, new Vector3(0f, 0f, -offset), castShadow: false));
    frame.AddChild(CreateMesh(vert, mat, new Vector3(offset, 0f, 0f), castShadow: false));
    frame.AddChild(CreateMesh(vert, mat, new Vector3(-offset, 0f, 0f), castShadow: false));
    return frame;
  }

  private Node3D CreateCornerBracketFrame(
    Color color,
    Color emission,
    float emissionEnergy,
    float thickness,
    float armLength,
    float height,
    float size) {
    var frame = new Node3D();
    var mat = GetMaterial(
      color,
      roughness: 0.25f,
      emission: emission,
      emissionEnergy: emissionEnergy,
      transparent: color.A < 0.99f,
      unshaded: true);

    var barX = GetBoxMesh(armLength, height, thickness);
    var barZ = GetBoxMesh(thickness, height, armLength);
    var half = size * 0.5f;
    var edgeOffset = half - (thickness * 0.5f);
    var armOffset = half - (armLength * 0.5f);

    foreach (var sx in new[] { -1f, 1f }) {
      foreach (var sz in new[] { -1f, 1f }) {
        frame.AddChild(CreateMesh(barX, mat, new Vector3(sx * armOffset, 0f, sz * edgeOffset), castShadow: false));
        frame.AddChild(CreateMesh(barZ, mat, new Vector3(sx * edgeOffset, 0f, sz * armOffset), castShadow: false));
      }
    }

    return frame;
  }

  private Label3D AcquireLabel(
    string text,
    Color color,
    float pixelSize,
    bool noDepthTest,
    int renderPriority) {
    Label3D? label = null;
    while (_labelPool.Count > 0) {
      var candidate = _labelPool.Pop();
      if (IsInstanceValid(candidate)) {
        label = candidate;
        break;
      }
    }

    label ??= new Label3D {
      Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
      FixedSize = false,
      FontSize = LABEL_FONT_SIZE,
      OutlineSize = LABEL_OUTLINE_SIZE,
    };

    label.Text = text;
    label.PixelSize = pixelSize;
    label.NoDepthTest = noDepthTest;
    label.RenderPriority = renderPriority;
    label.Modulate = color;
    label.OutlineModulate = _labelOutlineColor;
    label.Position = Vector3.Zero;
    label.Rotation = Vector3.Zero;
    label.Scale = Vector3.One;
    label.Visible = true;
    return label;
  }

  private void ReleaseLabel(Label3D label) {
    if (!IsInstanceValid(label)) return;
    label.GetParent()?.RemoveChild(label);
    label.Visible = false;
    if (_initialized && _labelPool.Count < MAX_LABEL_POOL_SIZE) {
      _labelPool.Push(label);
    } else {
      label.QueueFree();
    }
  }

  private void ReleaseCityLabel(uint index) {
    if (_cityLabels.Remove(index, out var label)) {
      ReleaseLabel(label);
    }
    _badgeLayer?.RemoveCityBadge(index);
  }

  private void ReleaseAllCityLabels() {
    foreach (var label in _cityLabels.Values) {
      ReleaseLabel(label);
    }
    _cityLabels.Clear();
    _badgeLayer?.ClearCityBadges();
  }

  private void RemoveTroopNode(Vector2I pos) {
    _badgeLayer?.RemoveUnitBadge(pos);
    _troopVisualKeys.Remove(pos);
    if (_troopNodes.Remove(pos, out var existing) && IsInstanceValid(existing)) {
      existing.GetParent()?.RemoveChild(existing);
      existing.QueueFree();
    }
  }

  private static Vector3 TroopWorldPosition(ClientGameState? state, Vector2I pos) {
    var x = pos.X * TILE_SIZE;
    var z = pos.Y * TILE_SIZE;
    if (state == null || !state.IsInside(pos)) {
      return new Vector3(x, LAND_TOP_Y, z + 0.04f);
    }

    var tile = state.Grid[pos];
    var topY = TileTopY(tile.Kind);
    switch (tile.Kind) {
      case TileKind.Village:
        return new Vector3(x, topY + PLAZA_SURFACE_OFFSET, z + 0.18f);

      case TileKind.Mountain:
        return new Vector3(x, topY + MOUNTAIN_LEDGE_HEIGHT, z + 0.10f);

      case TileKind.Water: {
        var overlayY = topY + OverlaySurfaceOffset(state.GetOverlay(pos));
        var waterBuilding = tile.GetTileBuilding<WaterTileBuilding>();
        if (waterBuilding == WaterTileBuilding.Port && GetPortLandDirection(state, pos) is { } landDir) {
          return new Vector3(x - (landDir.X * 0.14f), overlayY, z - (landDir.Y * 0.14f));
        }
        if (waterBuilding is WaterTileBuilding.Temple or WaterTileBuilding.Outpost or WaterTileBuilding.Algae ||
            tile.Building == 6 ||
            tile.Ruin) {
          return new Vector3(x + 0.12f, overlayY, z + 0.14f);
        }
        return new Vector3(x, overlayY, z);
      }

      case TileKind.Ocean: {
        var overlayY = topY + OverlaySurfaceOffset(state.GetOverlay(pos));
        if (IsOceanTemple(tile) ||
            (OceanTileBuilding)tile.Building is OceanTileBuilding.Outpost or OceanTileBuilding.Algae ||
            tile.Building == 6 ||
            tile.Ruin) {
          return new Vector3(x + 0.12f, overlayY, z + 0.14f);
        }
        return new Vector3(x, overlayY, z);
      }

      case TileKind.Field when tile.GetTileBuilding<FieldTileBuilding>() == FieldTileBuilding.Farm:
        if (ResolveTileOwnerTribe(state, tile) == TribeType.Cymanti || tile.Biome == TribeType.Cymanti) {
          return new Vector3(x + 0.12f, topY, z + 0.16f);
        }
        return new Vector3(x, topY + FARM_TROOP_OFFSET, z + 0.04f);

      case TileKind.Field when tile.Building != 0 || tile.Ruin:
      case TileKind.Forest when tile.Building != 0 || tile.Ruin:
        return new Vector3(x + 0.12f, topY, z + 0.16f);

      default:
        return new Vector3(x, topY, z + 0.04f);
    }
  }

  private static float TileTopY(TileKind kind) => kind switch {
    TileKind.Water => WATER_TOP_Y,
    TileKind.Ocean => OCEAN_TOP_Y,
    _ => LAND_TOP_Y,
  };

  private static Color AdjustBrightness(Color color, float delta) =>
    new(
      Mathf.Clamp(color.R + delta, 0f, 1f),
      Mathf.Clamp(color.G + delta, 0f, 1f),
      Mathf.Clamp(color.B + delta, 0f, 1f),
      color.A);

  private static uint HashTile(int x, int y) =>
    unchecked((uint)((x * 73856093) ^ (y * 19349663) ^ 0x9E3779B9));

  private static void ClearChildren(Node parent) {
    foreach (var child in parent.GetChildren()) {
      parent.RemoveChild(child);
      child.QueueFree();
    }
  }

  private static MeshInstance3D CreateMesh(
    Mesh mesh,
    Material material,
    Vector3 position,
    bool castShadow = true) => new() {
    Mesh = mesh,
    MaterialOverride = material,
    Position = position,
    CastShadow = castShadow
      ? GeometryInstance3D.ShadowCastingSetting.On
      : GeometryInstance3D.ShadowCastingSetting.Off,
  };

  private StandardMaterial3D GetMaterial(
    Color color,
    float roughness = 0.8f,
    float metallic = 0f,
    Color? emission = null,
    float emissionEnergy = 0f,
    bool transparent = false,
    bool unshaded = false) {
    var key = new MaterialKey(
      color.ToRgba32(),
      Mathf.RoundToInt(roughness * 100f),
      Mathf.RoundToInt(metallic * 100f),
      emission?.ToRgba32() ?? 0u,
      Mathf.RoundToInt(emissionEnergy * 100f),
      transparent || color.A < 0.99f,
      unshaded);

    if (_materials.TryGetValue(key, out var cached)) return cached;

    var mat = new StandardMaterial3D {
      AlbedoColor = color,
      Roughness = roughness,
      Metallic = metallic,
    };

    if (unshaded) {
      mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
    }

    if (emission is { } em && emissionEnergy > 0f) {
      mat.EmissionEnabled = true;
      mat.Emission = em;
      mat.EmissionEnergyMultiplier = emissionEnergy;
    }

    if (key.Transparent) {
      mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
    }

    _materials[key] = mat;
    return mat;
  }

  private static void AddFlatTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 outward) {
    var n = (c - a).Cross(b - a);
    if (n.LengthSquared() < 1e-10f) return;
    if (n.Dot(outward) < 0f) {
      (b, c) = (c, b);
      n = -n;
    }
    n = n.Normalized();
    st.SetNormal(n);
    st.AddVertex(a);
    st.SetNormal(n);
    st.AddVertex(b);
    st.SetNormal(n);
    st.AddVertex(c);
  }

  private static int Quantize(float v) => Mathf.RoundToInt(v * 1000f);

  private static Transform3D ComposeTransform(Vector3 origin, Vector3 eulerRad, Vector3 scale) =>
    new(Basis.FromEuler(eulerRad).ScaledLocal(scale), origin);

  private StandardMaterial3D GetBatchMaterial(BatchMaterialKind kind) {
    if (_batchMaterials.TryGetValue(kind, out var cached)) return cached;

    var mat = kind switch {
      BatchMaterialKind.OpaqueMatte => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.86f,
        Metallic = 0f,
        SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        DisableFog = true,
      },
      BatchMaterialKind.OpaqueSatin => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.56f,
        Metallic = 0.08f,
        DisableFog = true,
      },
      BatchMaterialKind.OpaqueMetallic => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.24f,
        Metallic = 0.84f,
        DisableFog = true,
      },
      BatchMaterialKind.WaterSurface => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.18f,
        Metallic = 0.08f,
        DisableFog = true,
      },
      BatchMaterialKind.TransparentUnshaded => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.30f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        DisableFog = true,
      },
      BatchMaterialKind.BorderUnshaded => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.34f,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        DisableFog = true,
      },
      BatchMaterialKind.EmissiveUnshaded => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.25f,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        DisableFog = true,
      },
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Invalid batch material kind."),
    };

    _batchMaterials[kind] = mat;
    return mat;
  }

  private MeshKey EnsureUnitBoxMesh() => EnsureBoxMesh(1f, 1f, 1f);

  private MeshKey EnsureUnitPyramidMesh(int sides) => EnsurePyramidMesh(sides, 1f, 1f);

  private MeshKey EnsureUnitCylinderMesh(int sides) => EnsureFrustumMesh(sides, 1f, 1f, 1f);

  private MeshKey EnsureUnitSphereMesh(int segments, int rings) => EnsureFacetedSphereMesh(1f, segments, rings);

  private MeshKey EnsureBeveledTileCapMesh() {
    var key = new MeshKey(MeshKind.BeveledTileCap, 0, 0, 0, 0);
    if (_meshes.ContainsKey(key)) return key;
    _meshes[key] = MeshSculptor.CreateBeveledBoxMesh(new Vector3(0.985f, 0.09f, 0.985f), 0.020f, whiteVertexColors: true);
    return key;
  }

  private MeshKey EnsurePyramidMesh(int sides, float bottomRadius, float height) {
    var key = new MeshKey(MeshKind.Pyramid, sides, Quantize(bottomRadius), Quantize(height), 0);
    if (_meshes.ContainsKey(key)) return key;

    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);
    var apex = new Vector3(0f, height * 0.5f, 0f);
    var baseY = -height * 0.5f;
    var baseCenter = new Vector3(0f, baseY, 0f);

    for (var i = 0; i < sides; i++) {
      var a0 = Mathf.Tau * i / sides;
      var a1 = Mathf.Tau * (i + 1) / sides;
      var p0 = new Vector3(Mathf.Cos(a0) * bottomRadius, baseY, Mathf.Sin(a0) * bottomRadius);
      var p1 = new Vector3(Mathf.Cos(a1) * bottomRadius, baseY, Mathf.Sin(a1) * bottomRadius);
      var mid = (p0 + p1) * 0.5f;
      AddFlatTri(st, apex, p0, p1, new Vector3(mid.X, bottomRadius * 0.45f, mid.Z));
      AddFlatTri(st, baseCenter, p1, p0, Vector3.Down);
    }

    _meshes[key] = st.Commit();
    return key;
  }

  private Mesh GetPyramidMesh(int sides, float bottomRadius, float height) =>
    _meshes[EnsurePyramidMesh(sides, bottomRadius, height)];

  private MeshKey EnsureFrustumMesh(int sides, float topRadius, float bottomRadius, float height) {
    var key = new MeshKey(MeshKind.Frustum, sides, Quantize(topRadius), Quantize(bottomRadius), Quantize(height));
    if (_meshes.ContainsKey(key)) return key;

    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);
    var topY = height * 0.5f;
    var botY = -height * 0.5f;
    var topCenter = new Vector3(0f, topY, 0f);
    var botCenter = new Vector3(0f, botY, 0f);

    for (var i = 0; i < sides; i++) {
      var a0 = Mathf.Tau * i / sides;
      var a1 = Mathf.Tau * (i + 1) / sides;
      var t0 = new Vector3(Mathf.Cos(a0) * topRadius, topY, Mathf.Sin(a0) * topRadius);
      var t1 = new Vector3(Mathf.Cos(a1) * topRadius, topY, Mathf.Sin(a1) * topRadius);
      var b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, botY, Mathf.Sin(a0) * bottomRadius);
      var b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, botY, Mathf.Sin(a1) * bottomRadius);
      var mid = (b0 + b1) * 0.5f;
      var sideOut = new Vector3(mid.X, 0.05f, mid.Z);
      AddFlatTri(st, t0, b0, b1, sideOut);
      AddFlatTri(st, t0, b1, t1, sideOut);
      AddFlatTri(st, topCenter, t0, t1, Vector3.Up);
      AddFlatTri(st, botCenter, b1, b0, Vector3.Down);
    }

    _meshes[key] = st.Commit();
    return key;
  }

  private Mesh GetFacetedCylinderMesh(int sides, float topRadius, float bottomRadius, float height) =>
    _meshes[EnsureFrustumMesh(sides, topRadius, bottomRadius, height)];

  private MeshKey EnsureFacetedSphereMesh(float radius, int segments, int rings) {
    var key = new MeshKey(MeshKind.FacetedSphere, Quantize(radius), segments, rings, 0);
    if (_meshes.ContainsKey(key)) return key;

    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);

    for (var r = 0; r < rings; r++) {
      var phi0 = Mathf.Pi * r / rings;
      var phi1 = Mathf.Pi * (r + 1) / rings;
      for (var s = 0; s < segments; s++) {
        var theta0 = Mathf.Tau * s / segments;
        var theta1 = Mathf.Tau * (s + 1) / segments;

        var p00 = SpherePoint(radius, phi0, theta0);
        var p01 = SpherePoint(radius, phi0, theta1);
        var p10 = SpherePoint(radius, phi1, theta0);
        var p11 = SpherePoint(radius, phi1, theta1);

        if (r < rings - 1) {
          var outA = (p00 + p10 + p11) / 3f;
          AddFlatTri(st, p00, p10, p11, outA);
        }
        if (r > 0) {
          var outB = (p00 + p11 + p01) / 3f;
          AddFlatTri(st, p00, p11, p01, outB);
        }
      }
    }

    _meshes[key] = st.Commit();
    return key;
  }

  private Mesh GetFacetedSphereMesh(float radius, int segments, int rings) =>
    _meshes[EnsureFacetedSphereMesh(radius, segments, rings)];

  private static Vector3 SpherePoint(float r, float phi, float theta) => new(
    r * Mathf.Sin(phi) * Mathf.Cos(theta),
    r * Mathf.Cos(phi),
    r * Mathf.Sin(phi) * Mathf.Sin(theta));

  private MeshKey EnsureBoxMesh(float x, float y, float z) {
    var key = new MeshKey(MeshKind.Box, Quantize(x), Quantize(y), Quantize(z), 0);
    if (_meshes.ContainsKey(key)) return key;
    _meshes[key] = new BoxMesh { Size = new Vector3(x, y, z) };
    return key;
  }

  private Mesh GetBoxMesh(float x, float y, float z) =>
    _meshes[EnsureBoxMesh(x, y, z)];

  private Mesh GetCylinderMesh(float topRadius, float bottomRadius, float height, int radialSegments) {
    var key = new MeshKey(MeshKind.Cylinder, Quantize(topRadius), Quantize(bottomRadius), Quantize(height), radialSegments);
    if (_meshes.TryGetValue(key, out var cached)) return cached;
    var mesh = new CylinderMesh {
      TopRadius = topRadius,
      BottomRadius = bottomRadius,
      Height = height,
      RadialSegments = radialSegments,
    };
    _meshes[key] = mesh;
    return mesh;
  }

  private MeshKey EnsureTorusMesh(float innerRadius, float outerRadius, int ringSegments, int rings) {
    var key = new MeshKey(MeshKind.Torus, Quantize(innerRadius), Quantize(outerRadius), ringSegments, rings);
    if (_meshes.ContainsKey(key)) return key;
    var mesh = new TorusMesh {
      InnerRadius = innerRadius,
      OuterRadius = outerRadius,
      RingSegments = ringSegments,
      Rings = rings,
    };
    _meshes[key] = mesh;
    return key;
  }

  private Mesh GetTorusMesh(float innerRadius, float outerRadius, int ringSegments, int rings) =>
    _meshes[EnsureTorusMesh(innerRadius, outerRadius, ringSegments, rings)];

  private Mesh GetAttackReticleMesh() {
    var key = new MeshKey(MeshKind.AttackReticle, 0, 0, 0, 0);
    if (_meshes.TryGetValue(key, out var cached)) return cached;

    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);

    const float majorRadius = 0.35f;
    const float tubeRadius = 0.04f;
    const float ringY = 0.012f;
    const int rings = 24;
    const int tubeSegments = 8;

    for (var i = 0; i < rings; i++) {
      var t0 = Mathf.Tau * i / rings;
      var t1 = Mathf.Tau * (i + 1) / rings;
      var rad0 = new Vector3(Mathf.Cos(t0), 0f, Mathf.Sin(t0));
      var rad1 = new Vector3(Mathf.Cos(t1), 0f, Mathf.Sin(t1));
      var c0 = (rad0 * majorRadius) + new Vector3(0f, ringY, 0f);
      var c1 = (rad1 * majorRadius) + new Vector3(0f, ringY, 0f);

      for (var j = 0; j < tubeSegments; j++) {
        var p0 = Mathf.Tau * j / tubeSegments;
        var p1 = Mathf.Tau * (j + 1) / tubeSegments;

        var v00 = c0 + (rad0 * (Mathf.Cos(p0) * tubeRadius)) + (Vector3.Up * (Mathf.Sin(p0) * tubeRadius));
        var v01 = c0 + (rad0 * (Mathf.Cos(p1) * tubeRadius)) + (Vector3.Up * (Mathf.Sin(p1) * tubeRadius));
        var v10 = c1 + (rad1 * (Mathf.Cos(p0) * tubeRadius)) + (Vector3.Up * (Mathf.Sin(p0) * tubeRadius));
        var v11 = c1 + (rad1 * (Mathf.Cos(p1) * tubeRadius)) + (Vector3.Up * (Mathf.Sin(p1) * tubeRadius));

        AddFlatTri(st, v00, v10, v11, ((v00 + v10 + v11) / 3f) - ((c0 + c1) * 0.5f));
        AddFlatTri(st, v00, v11, v01, ((v00 + v11 + v01) / 3f) - ((c0 + c1) * 0.5f));
      }
    }

    var tickSize = new Vector3(0.055f, 0.026f, 0.14f);
    for (var i = 0; i < 4; i++) {
      var angle = i * Mathf.Pi * 0.5f;
      var tickTransform = ComposeTransform(
        new Vector3(Mathf.Sin(angle) * 0.36f, 0.016f, Mathf.Cos(angle) * 0.36f),
        new Vector3(0f, angle, 0f),
        Vector3.One);
      AddTransformedBox(st, tickSize, tickTransform);
    }

    var mesh = st.Commit();
    _meshes[key] = mesh;
    return mesh;
  }

  private static void AddTransformedBox(SurfaceTool st, Vector3 size, Transform3D transform) {
    var h = size * 0.5f;
    var p000 = transform * new Vector3(-h.X, -h.Y, -h.Z);
    var p001 = transform * new Vector3(-h.X, -h.Y, h.Z);
    var p010 = transform * new Vector3(-h.X, h.Y, -h.Z);
    var p011 = transform * new Vector3(-h.X, h.Y, h.Z);
    var p100 = transform * new Vector3(h.X, -h.Y, -h.Z);
    var p101 = transform * new Vector3(h.X, -h.Y, h.Z);
    var p110 = transform * new Vector3(h.X, h.Y, -h.Z);
    var p111 = transform * new Vector3(h.X, h.Y, h.Z);

    var nUp = transform.Basis * Vector3.Up;
    var nDown = transform.Basis * Vector3.Down;
    var nLeft = transform.Basis * Vector3.Left;
    var nRight = transform.Basis * Vector3.Right;
    var nFront = transform.Basis * Vector3.Back;
    var nBack = transform.Basis * Vector3.Forward;

    AddFlatTri(st, p010, p110, p111, nUp);
    AddFlatTri(st, p010, p111, p011, nUp);
    AddFlatTri(st, p001, p101, p100, nDown);
    AddFlatTri(st, p001, p100, p000, nDown);
    AddFlatTri(st, p000, p010, p011, nLeft);
    AddFlatTri(st, p000, p011, p001, nLeft);
    AddFlatTri(st, p101, p111, p110, nRight);
    AddFlatTri(st, p101, p110, p100, nRight);
    AddFlatTri(st, p001, p011, p111, nFront);
    AddFlatTri(st, p001, p111, p101, nFront);
    AddFlatTri(st, p100, p110, p010, nBack);
    AddFlatTri(st, p100, p010, p000, nBack);
  }

  /// <summary>Screen-space 2D overlay projecting crisp city nameplates, unit HP pills, and attack previews with zero idle work.</summary>
  private sealed partial class BadgeProjectionLayer : CanvasLayer {
    private const float VIEWPORT_MARGIN = 60f;
    private const float HP_BAR_WIDTH = 24f;
    private const float HP_BAR_HEIGHT = 3f;

    private static readonly Color _panelBg = new(0.047f, 0.075f, 0.133f, 0.85f);          // #0C1322D8
    private static readonly Color _panelBorder = new(1f, 1f, 1f, 0.16f);
    private static readonly Color _panelRewardBg = new(0.110f, 0.094f, 0.055f, 0.90f);
    private static readonly Color _panelRewardBorder = new(0.973f, 0.788f, 0.282f, 0.95f);
    private static readonly Color _previewBg = new(0.078f, 0.039f, 0.071f, 0.90f);        // #140A12E6
    private static readonly Color _titleWhite = new(0.957f, 0.973f, 1.0f);                // #F4F8FF
    private static readonly Color _titleGold = new(1.0f, 0.890f, 0.533f);                 // #FFE388
    private static readonly Color _hpWhite = Colors.White;
    private static readonly Color _hpExhausted = new(0.596f, 0.651f, 0.722f);             // #98A6B8
    private static readonly Color _textOutline = new(0.020f, 0.031f, 0.063f);             // #050810
    private static readonly Color _pipFilled = new(0.220f, 0.910f, 1.0f);                 // #38E8FF
    private static readonly Color _pipEmpty = new(0.145f, 0.188f, 0.278f);                // #253047
    private static readonly Color _hpTrackBg = new(0.102f, 0.133f, 0.200f);               // #1A2233
    private static readonly Color _hpHigh = new(0.204f, 0.827f, 0.600f);                  // #34D399
    private static readonly Color _hpMid = new(0.984f, 0.749f, 0.141f);                   // #FBBF24
    private static readonly Color _hpLow = new(0.973f, 0.443f, 0.443f);                   // #F87171
    private static readonly Color _teamTagDarkText = new(0.031f, 0.051f, 0.094f);         // #080D18

    private sealed class CityBadgeEntry {
      public required PanelContainer Panel { get; init; }
      public required ColorRect AccentBar { get; init; }
      public required PanelContainer TeamTagPanel { get; init; }
      public required StyleBoxFlat TeamTagStyle { get; init; }
      public required Label TeamTagLabel { get; init; }
      public required Label TitleLabel { get; init; }
      public required HBoxContainer PipRow { get; init; }
      public readonly List<ColorRect> Pips = [];
      public Vector3 WorldAnchor;
    }

    private sealed class UnitBadgeEntry {
      public required PanelContainer Panel { get; init; }
      public required StyleBoxFlat Style { get; init; }
      public required Label TeamTagLabel { get; init; }
      public required Label HpLabel { get; init; }
      public required ColorRect FillBar { get; init; }
      public Node3D? AnchorNode;
      public float TopOffsetY;
      public Vector3 LastWorldPos;
    }

    private readonly Dictionary<uint, CityBadgeEntry> _cityEntries = [];
    private readonly Dictionary<Vector2I, UnitBadgeEntry> _unitEntries = [];
    private readonly Stack<CityBadgeEntry> _cityPool = [];
    private readonly Stack<UnitBadgeEntry> _unitPool = [];

    private StyleBoxFlat? _cityPanelStyle;
    private StyleBoxFlat? _cityRewardPanelStyle;
    private FontVariation? _boldFont;
    private PanelContainer? _previewPanel;
    private StyleBoxFlat? _previewStyle;
    private Label? _previewLabel;
    private Vector3? _previewWorldAnchor;

    private Transform3D _lastCamTransform;
    private float _lastCamSize = -1f;
    private Vector2 _lastViewportSize = Vector2.Zero;
    private bool _dirty = true;
    private bool _allHidden;

    public override void _Ready() {
      EnsureSharedResources();
      SetProcess(true);
    }

    public override void _ExitTree() {
      _cityEntries.Clear();
      _unitEntries.Clear();
      _cityPool.Clear();
      _unitPool.Clear();
      _cityPanelStyle = null;
      _cityRewardPanelStyle = null;
      _boldFont = null;
      _previewPanel = null;
      _previewStyle = null;
      _previewLabel = null;
    }

    public void SetCityBadge(
      uint index,
      Vector3 worldAnchor,
      Color accentColor,
      string titleText,
      bool hasCity,
      int population,
      int maxPopulation,
      bool isConnected,
      bool hasPendingReward = false,
      byte teamId = 0) {
      EnsureSharedResources();
      if (!_cityEntries.TryGetValue(index, out var entry)) {
        entry = AcquireCityEntry();
        _cityEntries[index] = entry;
      }

      entry.WorldAnchor = worldAnchor;
      entry.AccentBar.Color = accentColor;
      entry.TitleLabel.Text = titleText;
      entry.Panel.AddThemeStyleboxOverride("panel", hasPendingReward ? _cityRewardPanelStyle : _cityPanelStyle);
      entry.TitleLabel.AddThemeColorOverride("font_color", hasPendingReward || isConnected ? _titleGold : _titleWhite);

      if (teamId is >= 1 and <= 4) {
        entry.TeamTagLabel.Text = $"T{teamId}";
        entry.TeamTagStyle.BgColor = TeamBadgeColor(teamId);
        entry.TeamTagPanel.Visible = true;
      } else {
        entry.TeamTagPanel.Visible = false;
      }

      if (hasCity) {
        var pipCount = Math.Clamp(maxPopulation, 1, 10);
        var filled = Math.Clamp(population, 0, pipCount);
        while (entry.Pips.Count < pipCount) {
          var pip = new ColorRect {
            CustomMinimumSize = new Vector2(8f, 4f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
          };
          entry.PipRow.AddChild(pip);
          entry.Pips.Add(pip);
        }
        for (var i = 0; i < entry.Pips.Count; i++) {
          var pip = entry.Pips[i];
          var show = i < pipCount;
          pip.Visible = show;
          if (show) {
            pip.Color = i < filled ? _pipFilled : _pipEmpty;
          }
        }
        entry.PipRow.Visible = true;
      } else {
        entry.PipRow.Visible = false;
      }

      entry.Panel.ResetSize();
      _dirty = true;
    }

    public void RemoveCityBadge(uint index) {
      if (!_cityEntries.Remove(index, out var entry)) return;
      entry.Panel.Visible = false;
      _cityPool.Push(entry);
      _dirty = true;
    }

    public void ClearCityBadges() {
      foreach (var entry in _cityEntries.Values) {
        entry.Panel.Visible = false;
        _cityPool.Push(entry);
      }
      _cityEntries.Clear();
      _dirty = true;
    }

    public void SetUnitBadge(
      Vector2I pos,
      Node3D anchorNode,
      float topOffsetY,
      Color teamColor,
      string text,
      float hpRatio,
      bool exhausted,
      byte teamId = 0) {
      EnsureSharedResources();
      if (!_unitEntries.TryGetValue(pos, out var entry)) {
        entry = AcquireUnitEntry();
        _unitEntries[pos] = entry;
      }

      entry.AnchorNode = anchorNode;
      entry.TopOffsetY = topOffsetY;
      entry.LastWorldPos = new Vector3(float.NaN, float.NaN, float.NaN);
      if (teamId is >= 1 and <= 4) {
        var badgeColor = TeamBadgeColor(teamId);
        entry.TeamTagLabel.Text = $"T{teamId}";
        entry.TeamTagLabel.AddThemeColorOverride("font_color", badgeColor);
        entry.TeamTagLabel.Visible = true;
        entry.Style.BorderColor = badgeColor;
        entry.Style.SetBorderWidthAll(2);
      } else {
        entry.TeamTagLabel.Visible = false;
        entry.Style.BorderColor = new Color(teamColor.R, teamColor.G, teamColor.B, 0.65f);
        entry.Style.SetBorderWidthAll(1);
      }
      entry.HpLabel.Text = text;
      entry.HpLabel.AddThemeColorOverride("font_color", exhausted ? _hpExhausted : _hpWhite);

      var ratio = Mathf.Clamp(hpRatio, 0f, 1f);
      entry.FillBar.Size = new Vector2(HP_BAR_WIDTH * ratio, HP_BAR_HEIGHT);
      entry.FillBar.Color = ratio > 0.55f ? _hpHigh : ratio > 0.25f ? _hpMid : _hpLow;

      entry.Panel.ResetSize();
      _dirty = true;
    }

    public void RemoveUnitBadge(Vector2I pos) {
      if (!_unitEntries.Remove(pos, out var entry)) return;
      entry.AnchorNode = null;
      entry.Panel.Visible = false;
      _unitPool.Push(entry);
      _dirty = true;
    }

    public void ClearUnitBadges() {
      foreach (var entry in _unitEntries.Values) {
        entry.AnchorNode = null;
        entry.Panel.Visible = false;
        _unitPool.Push(entry);
      }
      _unitEntries.Clear();
      _dirty = true;
    }

    public void SetAttackPreview(Vector3? worldAnchor, string text, Color accentColor) {
      EnsureSharedResources();
      _previewWorldAnchor = worldAnchor;
      if (_previewPanel == null || _previewStyle == null || _previewLabel == null) return;

      if (worldAnchor == null) {
        _previewPanel.Visible = false;
        _dirty = true;
        return;
      }

      _previewStyle.BorderColor = accentColor;
      _previewLabel.Text = text;
      _previewLabel.AddThemeColorOverride("font_color", accentColor);
      _previewPanel.ResetSize();
      _dirty = true;
    }

    public void ClearAll() {
      ClearCityBadges();
      ClearUnitBadges();
      SetAttackPreview(null, string.Empty, Colors.White);
    }

    public override void _Process(double delta) {
      var viewport = GetViewport();
      var cam = viewport?.GetCamera3D();
      if (viewport == null || cam == null) {
        if (!_allHidden) {
          HideAllPanels();
          _allHidden = true;
        }
        return;
      }
      _allHidden = false;

      var camTransform = cam.GlobalTransform;
      var camSize = cam.Projection == Camera3D.ProjectionType.Orthogonal ? cam.Size : cam.Fov;
      var vpSize = viewport.GetVisibleRect().Size;
      var cameraChanged = _dirty ||
        camTransform != _lastCamTransform ||
        !Mathf.IsEqualApprox(camSize, _lastCamSize) ||
        vpSize != _lastViewportSize;

      var unitsMoved = false;
      if (!cameraChanged) {
        foreach (var entry in _unitEntries.Values) {
          if (entry.AnchorNode == null || !IsInstanceValid(entry.AnchorNode)) continue;
          if (entry.AnchorNode.GlobalPosition != entry.LastWorldPos) {
            unitsMoved = true;
            break;
          }
        }
        if (!unitsMoved) return;
      }

      _lastCamTransform = camTransform;
      _lastCamSize = camSize;
      _lastViewportSize = vpSize;
      _dirty = false;

      if (cameraChanged) {
        foreach (var entry in _cityEntries.Values) {
          ProjectPanel(cam, vpSize, entry.Panel, entry.WorldAnchor);
        }

        if (_previewPanel != null) {
          if (_previewWorldAnchor is { } previewAnchor) {
            ProjectPanel(cam, vpSize, _previewPanel, previewAnchor);
          } else {
            _previewPanel.Visible = false;
          }
        }
      }

      foreach (var entry in _unitEntries.Values) {
        if (entry.AnchorNode == null || !IsInstanceValid(entry.AnchorNode)) {
          entry.Panel.Visible = false;
          continue;
        }

        var worldPos = entry.AnchorNode.GlobalPosition;
        if (!cameraChanged && worldPos == entry.LastWorldPos) continue;
        entry.LastWorldPos = worldPos;
        ProjectPanel(cam, vpSize, entry.Panel, worldPos + new Vector3(0f, entry.TopOffsetY, 0f));
      }
    }

    private static void ProjectPanel(Camera3D cam, Vector2 vpSize, PanelContainer panel, Vector3 worldPos) {
      if (cam.IsPositionBehind(worldPos)) {
        panel.Visible = false;
        return;
      }

      var screen = cam.UnprojectPosition(worldPos);
      if (screen.X < -VIEWPORT_MARGIN || screen.X > vpSize.X + VIEWPORT_MARGIN ||
          screen.Y < -VIEWPORT_MARGIN || screen.Y > vpSize.Y + VIEWPORT_MARGIN) {
        panel.Visible = false;
        return;
      }

      var minSize = panel.GetCombinedMinimumSize();
      panel.Size = minSize;
      panel.Position = new Vector2(screen.X - (minSize.X * 0.5f), screen.Y - minSize.Y);
      panel.Visible = true;
    }

    private void HideAllPanels() {
      foreach (var entry in _cityEntries.Values) {
        entry.Panel.Visible = false;
      }
      foreach (var entry in _unitEntries.Values) {
        entry.Panel.Visible = false;
      }
      if (_previewPanel != null) {
        _previewPanel.Visible = false;
      }
    }

    private void EnsureSharedResources() {
      if (_boldFont == null) {
        _boldFont = new FontVariation {
          BaseFont = ThemeDB.FallbackFont,
          VariationEmbolden = 0.55f,
        };
      }

      if (_cityPanelStyle == null) {
        _cityPanelStyle = new StyleBoxFlat {
          BgColor = _panelBg,
          BorderColor = _panelBorder,
          ContentMarginLeft = 6,
          ContentMarginRight = 6,
          ContentMarginTop = 3,
          ContentMarginBottom = 3,
        };
        _cityPanelStyle.SetCornerRadiusAll(6);
        _cityPanelStyle.SetBorderWidthAll(1);
      }

      if (_cityRewardPanelStyle == null) {
        _cityRewardPanelStyle = new StyleBoxFlat {
          BgColor = _panelRewardBg,
          BorderColor = _panelRewardBorder,
          ContentMarginLeft = 6,
          ContentMarginRight = 6,
          ContentMarginTop = 3,
          ContentMarginBottom = 3,
        };
        _cityRewardPanelStyle.SetCornerRadiusAll(6);
        _cityRewardPanelStyle.SetBorderWidthAll(2);
      }

      if (_previewPanel == null) {
        _previewStyle = new StyleBoxFlat {
          BgColor = _previewBg,
          BorderColor = _panelBorder,
          ContentMarginLeft = 7,
          ContentMarginRight = 7,
          ContentMarginTop = 3,
          ContentMarginBottom = 3,
        };
        _previewStyle.SetCornerRadiusAll(6);
        _previewStyle.SetBorderWidthAll(2);

        _previewLabel = new Label {
          HorizontalAlignment = HorizontalAlignment.Center,
          MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _previewLabel.AddThemeFontOverride("font", _boldFont);
        _previewLabel.AddThemeFontSizeOverride("font_size", 12);
        _previewLabel.AddThemeColorOverride("font_outline_color", _textOutline);
        _previewLabel.AddThemeConstantOverride("outline_size", 2);

        _previewPanel = new PanelContainer {
          Visible = false,
          MouseFilter = Control.MouseFilterEnum.Ignore,
          ZIndex = 10,
        };
        _previewPanel.AddThemeStyleboxOverride("panel", _previewStyle);
        _previewPanel.AddChild(_previewLabel);
        AddChild(_previewPanel);
      }
    }

    private CityBadgeEntry AcquireCityEntry() {
      while (_cityPool.Count > 0) {
        var pooled = _cityPool.Pop();
        if (IsInstanceValid(pooled.Panel)) return pooled;
      }

      var panel = new PanelContainer {
        Visible = false,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        ZIndex = 1,
      };
      panel.AddThemeStyleboxOverride("panel", _cityPanelStyle);

      var row = new HBoxContainer {
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      row.AddThemeConstantOverride("separation", 5);

      var accentBar = new ColorRect {
        CustomMinimumSize = new Vector2(4f, 0f),
        SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };

      var teamTagStyle = new StyleBoxFlat {
        BgColor = Colors.White,
        ContentMarginLeft = 3,
        ContentMarginRight = 3,
        ContentMarginTop = 0,
        ContentMarginBottom = 0,
      };
      teamTagStyle.SetCornerRadiusAll(3);

      var teamTagLabel = new Label {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      if (_boldFont != null) {
        teamTagLabel.AddThemeFontOverride("font", _boldFont);
      }
      teamTagLabel.AddThemeFontSizeOverride("font_size", 10);
      teamTagLabel.AddThemeColorOverride("font_color", _teamTagDarkText);

      var teamTagPanel = new PanelContainer {
        Visible = false,
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      teamTagPanel.AddThemeStyleboxOverride("panel", teamTagStyle);
      teamTagPanel.AddChild(teamTagLabel);

      var col = new VBoxContainer {
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      col.AddThemeConstantOverride("separation", 2);

      var title = new Label {
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      if (_boldFont != null) {
        title.AddThemeFontOverride("font", _boldFont);
      }
      title.AddThemeFontSizeOverride("font_size", 12);
      title.AddThemeColorOverride("font_color", _titleWhite);
      title.AddThemeColorOverride("font_outline_color", _textOutline);
      title.AddThemeConstantOverride("outline_size", 2);

      var pipRow = new HBoxContainer {
        Visible = false,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      pipRow.AddThemeConstantOverride("separation", 2);

      col.AddChild(title);
      col.AddChild(pipRow);
      row.AddChild(accentBar);
      row.AddChild(teamTagPanel);
      row.AddChild(col);
      panel.AddChild(row);
      AddChild(panel);

      return new CityBadgeEntry {
        Panel = panel,
        AccentBar = accentBar,
        TeamTagPanel = teamTagPanel,
        TeamTagStyle = teamTagStyle,
        TeamTagLabel = teamTagLabel,
        TitleLabel = title,
        PipRow = pipRow,
      };
    }

    private UnitBadgeEntry AcquireUnitEntry() {
      while (_unitPool.Count > 0) {
        var pooled = _unitPool.Pop();
        if (IsInstanceValid(pooled.Panel)) return pooled;
      }

      var style = new StyleBoxFlat {
        BgColor = _panelBg,
        BorderColor = _panelBorder,
        ContentMarginLeft = 5,
        ContentMarginRight = 5,
        ContentMarginTop = 2,
        ContentMarginBottom = 2,
      };
      style.SetCornerRadiusAll(5);
      style.SetBorderWidthAll(1);

      var panel = new PanelContainer {
        Visible = false,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        ZIndex = 3,
      };
      panel.AddThemeStyleboxOverride("panel", style);

      var col = new VBoxContainer {
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      col.AddThemeConstantOverride("separation", 2);

      var labelRow = new HBoxContainer {
        Alignment = BoxContainer.AlignmentMode.Center,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      labelRow.AddThemeConstantOverride("separation", 3);

      var teamTagLabel = new Label {
        Visible = false,
        HorizontalAlignment = HorizontalAlignment.Center,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      if (_boldFont != null) {
        teamTagLabel.AddThemeFontOverride("font", _boldFont);
      }
      teamTagLabel.AddThemeFontSizeOverride("font_size", 10);
      teamTagLabel.AddThemeColorOverride("font_outline_color", _textOutline);
      teamTagLabel.AddThemeConstantOverride("outline_size", 2);

      var hpLabel = new Label {
        HorizontalAlignment = HorizontalAlignment.Center,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      if (_boldFont != null) {
        hpLabel.AddThemeFontOverride("font", _boldFont);
      }
      hpLabel.AddThemeFontSizeOverride("font_size", 11);
      hpLabel.AddThemeColorOverride("font_color", _hpWhite);
      hpLabel.AddThemeColorOverride("font_outline_color", _textOutline);
      hpLabel.AddThemeConstantOverride("outline_size", 2);

      var barContainer = new Control {
        CustomMinimumSize = new Vector2(HP_BAR_WIDTH, HP_BAR_HEIGHT),
        SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };

      var track = new ColorRect {
        Color = _hpTrackBg,
        Position = Vector2.Zero,
        Size = new Vector2(HP_BAR_WIDTH, HP_BAR_HEIGHT),
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };

      var fill = new ColorRect {
        Color = _hpHigh,
        Position = Vector2.Zero,
        Size = new Vector2(HP_BAR_WIDTH, HP_BAR_HEIGHT),
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };

      barContainer.AddChild(track);
      barContainer.AddChild(fill);
      labelRow.AddChild(teamTagLabel);
      labelRow.AddChild(hpLabel);
      col.AddChild(labelRow);
      col.AddChild(barContainer);
      panel.AddChild(col);
      AddChild(panel);

      return new UnitBadgeEntry {
        Panel = panel,
        Style = style,
        TeamTagLabel = teamTagLabel,
        HpLabel = hpLabel,
        FillBar = fill,
      };
    }
  }
}
