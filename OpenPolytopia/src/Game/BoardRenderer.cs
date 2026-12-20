namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Procedural low-poly 3D isometric diorama renderer with diagonal roads, faceted meshes, highlights, and animations.</summary>
public partial class BoardRenderer : Node3D {
  public const float TILE_SIZE = 1.0f;

  internal const float LAND_TOP_Y = 0.25f;
  internal const float WATER_TOP_Y = 0.09f;
  internal const float OCEAN_TOP_Y = 0.02f;
  private const float PLAZA_SURFACE_OFFSET = 0.022f;
  private const float MOUNTAIN_LEDGE_HEIGHT = 0.34f;
  private const float FARM_TROOP_OFFSET = 0.03f;
  private const float BORDER_HEIGHT = 0.018f;
  private const float BORDER_THICKNESS = 0.056f;
  private const float BORDER_EDGE = 0.46f;

  private const int LABEL_FONT_SIZE = 28;
  private const int LABEL_OUTLINE_SIZE = 8;
  private const int MAX_LABEL_POOL_SIZE = 256;

  private enum MeshKind : byte {
    Box, Cylinder, Torus, Pyramid, Frustum, FacetedSphere, BoatHull, CurvedSail
  }

  private enum BatchMaterialKind : byte {
    OpaqueMatte,
    OpaqueSatin,
    WaterSurface,
    TransparentUnshaded,
    CloudMatte,
    BorderUnshaded,
  }

  private readonly record struct MeshKey(MeshKind Kind, int P1, int P2, int P3, int P4);

  private readonly record struct BatchKey(MeshKey Mesh, BatchMaterialKind Material, bool CastShadow);

  private readonly record struct BatchInstance(Transform3D Transform, Color Color);

  private readonly record struct TroopVisualKey(uint RawTroop, bool Exhausted, Vector3 WorldPos);

  private readonly record struct MaterialKey(
    uint AlbedoRgba,
    int RoughnessQ,
    int MetallicQ,
    uint EmissionRgba,
    int EmissionEnergyQ,
    bool Transparent,
    bool Unshaded);

  private readonly record struct CloudPuffAnchor(
    MultiMesh MultiMesh,
    int InstanceIndex,
    Transform3D BaseTransform,
    float Phase,
    float Speed);

  private readonly Dictionary<MaterialKey, StandardMaterial3D> _materials = [];
  private readonly Dictionary<BatchMaterialKind, StandardMaterial3D> _batchMaterials = [];
  private readonly Dictionary<MeshKey, Mesh> _meshes = [];
  private readonly Dictionary<BatchKey, MultiMeshInstance3D> _batchNodes = [];
  private readonly Dictionary<BatchKey, List<BatchInstance>> _batchLists = [];
  private readonly Dictionary<uint, Node3D> _tileNodes = [];
  private readonly Dictionary<uint, Label3D> _cityLabels = [];
  private readonly Dictionary<Vector2I, Node3D> _troopNodes = [];
  private readonly Dictionary<Vector2I, Label3D> _troopLabels = [];
  private readonly Dictionary<Vector2I, TroopVisualKey> _troopVisualKeys = [];
  private readonly Stack<Label3D> _labelPool = [];
  private readonly List<Node3D> _pulsingAttackMarkers = [];
  private readonly List<CloudPuffAnchor> _cloudPuffs = [];
  private readonly HashSet<uint> _refreshScratch = [];
  private readonly HashSet<uint> _tilesBuiltWithTroop = [];
  private readonly List<Vector2I> _troopRemoveScratch = [];

  private Node3D _boardBaseRoot = null!;
  private Node3D _staticBatchesRoot = null!;
  private Node3D _tilesRoot = null!;
  private Node3D _troopsRoot = null!;
  private Node3D _highlightsRoot = null!;
  private Node3D _hoverRoot = null!;
  private Node3D _effectsRoot = null!;
  private Node3D? _hoverFrame;

  private uint _renderedWorldSize;
  private float _animTime;
  private ClientGameState? _lastState;
  private Vector2I? _hoveredTile;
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

  private static readonly Vector3[] _forestSlotsWithBuilding = [
    new(0.32f, 0f, -0.32f),
    new(-0.34f, 0f, 0.26f),
  ];

  private static readonly Vector3[] _forestSlotsOpen = [
    new(-0.32f, 0f, -0.30f),
    new(0.30f, 0f, -0.28f),
    new(-0.32f, 0f, 0.28f),
  ];

  private static readonly Color _labelOutlineColor = new(0.05f, 0.08f, 0.14f, 0.96f);
  private static readonly Color _oceanWaveCrestColor = new(0.32f, 0.56f, 0.96f, 0.55f);

  // Vibrant Polytopia diorama palette
  private static readonly Color _waterColor = new(0.220f, 0.741f, 0.973f);      // #38BDF8
  private static readonly Color _oceanColor = new(0.118f, 0.227f, 0.541f);      // #1E3A8A
  private static readonly Color _foamColor = new(0.92f, 0.98f, 1.0f, 0.74f);
  private static readonly Color _sandColor = new(0.92f, 0.83f, 0.58f);
  private static readonly Color _earthColor = new(0.49f, 0.36f, 0.24f);
  private static readonly Color _darkEarthColor = new(0.36f, 0.25f, 0.16f);
  private static readonly Color _woodColor = new(0.50f, 0.32f, 0.17f);
  private static readonly Color _darkWoodColor = new(0.31f, 0.19f, 0.10f);
  private static readonly Color _plankColor = new(0.60f, 0.41f, 0.23f);
  private static readonly Color _stoneColor = new(0.62f, 0.67f, 0.74f);
  private static readonly Color _darkStoneColor = new(0.32f, 0.37f, 0.45f);
  private static readonly Color _slateColor = new(0.26f, 0.30f, 0.38f);
  private static readonly Color _snowColor = new(0.97f, 0.99f, 1.0f);
  private static readonly Color _creamColor = new(0.96f, 0.93f, 0.85f);
  private static readonly Color _plazaColor = new(0.86f, 0.82f, 0.73f);
  private static readonly Color _plazaRimColor = new(0.72f, 0.68f, 0.59f);
  private static readonly Color _roadColor = new(0.86f, 0.79f, 0.65f);
  private static readonly Color _roadCurbColor = new(0.55f, 0.48f, 0.38f);
  private static readonly Color _goldColor = new(0.99f, 0.79f, 0.18f);
  private static readonly Color _amberColor = new(0.96f, 0.62f, 0.08f);
  private static readonly Color _silverColor = new(0.85f, 0.89f, 0.94f);
  private static readonly Color _wheatColor = new(0.96f, 0.79f, 0.22f);
  private static readonly Color _berryColor = new(0.90f, 0.14f, 0.44f);
  private static readonly Color _bushColor = new(0.17f, 0.58f, 0.25f);
  private static readonly Color _bushLightColor = new(0.28f, 0.72f, 0.32f);
  private static readonly Color _fishColor = new(0.78f, 0.95f, 1.0f);
  private static readonly Color _fishFinColor = new(0.45f, 0.78f, 0.96f);
  private static readonly Color _sailColor = new(0.98f, 0.96f, 0.91f);
  private static readonly Color _skinColor = new(0.95f, 0.78f, 0.62f);
  private static readonly Color _emberColor = new(1.0f, 0.46f, 0.08f);
  private static readonly Color _emeraldGlowColor = new(0.18f, 0.92f, 0.54f);
  private static readonly Color _crimsonColor = new(0.84f, 0.18f, 0.22f);
  private static readonly Color _outlineColor = new(0.10f, 0.12f, 0.16f);
  private static readonly Color _magentaOrbColor = new(0.95f, 0.22f, 0.86f);
  private static readonly Color _slabOceanColor = new(0.06f, 0.23f, 0.48f);
  private static readonly Color _slabDeepColor = new(0.04f, 0.14f, 0.29f);
  private static readonly Color _slabRimColor = new(0.16f, 0.45f, 0.78f);
  private static readonly Color _cloudColor = new(0.97f, 0.98f, 1.0f, 0.94f);

  public override void _Ready() {
    EnsureInitialized();
  }

  public override void _ExitTree() {
    while (_labelPool.Count > 0) {
      var label = _labelPool.Pop();
      if (IsInstanceValid(label)) label.QueueFree();
    }

    _materials.Clear();
    _batchMaterials.Clear();
    _meshes.Clear();
    _batchNodes.Clear();
    _batchLists.Clear();
    _tileNodes.Clear();
    _cityLabels.Clear();
    _troopNodes.Clear();
    _troopLabels.Clear();
    _troopVisualKeys.Clear();
    _tilesBuiltWithTroop.Clear();
    _pulsingAttackMarkers.Clear();
    _cloudPuffs.Clear();
    _refreshScratch.Clear();
    _troopRemoveScratch.Clear();
    _lastState = null;
    _hoverFrame = null;
    _initialized = false;
  }

  public override void _Process(double delta) {
    if (_pulsingAttackMarkers.Count == 0 && _cloudPuffs.Count == 0) return;
    _animTime += (float)delta;

    if (_pulsingAttackMarkers.Count > 0) {
      var scale = 1.0f + (Mathf.Sin(_animTime * 6.5f) * 0.085f);
      for (var i = 0; i < _pulsingAttackMarkers.Count; i++) {
        var marker = _pulsingAttackMarkers[i];
        if (IsInstanceValid(marker)) {
          marker.Scale = new Vector3(scale, 1f, scale);
        }
      }
    }

    for (var i = 0; i < _cloudPuffs.Count; i++) {
      var puff = _cloudPuffs[i];
      if (!IsInstanceValid(puff.MultiMesh)) continue;
      var transform = puff.BaseTransform;
      transform.Origin.Y = puff.BaseTransform.Origin.Y + (Mathf.Sin((_animTime * puff.Speed) + puff.Phase) * 0.09f);
      puff.MultiMesh.SetInstanceTransform(puff.InstanceIndex, transform);
    }
  }

  public void RenderFull(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureInitialized();
    _lastState = state;
    _renderedWorldSize = state.WorldSize;

    ReleaseAllCityLabels();
    ReleaseAllTroopLabels();

    ClearChildren(_boardBaseRoot);
    ClearChildren(_tilesRoot);
    ClearChildren(_troopsRoot);
    ClearChildren(_highlightsRoot);
    _tileNodes.Clear();
    _troopNodes.Clear();
    _troopVisualKeys.Clear();
    _pulsingAttackMarkers.Clear();
    _cloudPuffs.Clear();
    _tilesBuiltWithTroop.Clear();

    if (state.WorldSize == 0) {
      ClearStaticBatches();
      SetHoveredTile(_hoveredTile);
      return;
    }

    BuildClouds(state.WorldSize);
    RebuildStaticBatches(state);

    var cells = state.WorldSize * state.WorldSize;
    for (var i = 0u; i < cells; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      BuildTilePropNode(state, i, pos);
    }

    foreach (var (index, troop) in state.Troops.Troops()) {
      var pos = state.Grid.IndexToGridPosition(index);
      var exhausted = IsTroopExhausted(state, pos, troop);
      var worldPos = TroopWorldPosition(state, pos);
      var key = new TroopVisualKey(troop.Raw, exhausted, worldPos);
      BuildTroopNode(state, pos, troop, exhausted, worldPos, key);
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

    foreach (var idx in _refreshScratch) {
      var pos = state.Grid.IndexToGridPosition(idx);
      ReleaseCityLabel(idx);
      ReplaceNode(_tileNodes, idx);
      BuildTilePropNode(state, idx, pos);
    }

    RebuildStaticBatches(state);

    // Diff-based troop refresh: remove gone troops and rebuild only changed ones
    _troopRemoveScratch.Clear();
    foreach (var pos in _troopNodes.Keys) {
      if (!state.IsInside(pos) || !state.Troops[pos].IsValid()) {
        _troopRemoveScratch.Add(pos);
      }
    }
    for (var i = 0; i < _troopRemoveScratch.Count; i++) {
      RemoveTroopNode(_troopRemoveScratch[i]);
    }

    foreach (var (index, troop) in state.Troops.Troops()) {
      var pos = state.Grid.IndexToGridPosition(index);
      var exhausted = IsTroopExhausted(state, pos, troop);
      var worldPos = TroopWorldPosition(state, pos);
      var key = new TroopVisualKey(troop.Raw, exhausted, worldPos);
      if (_troopVisualKeys.TryGetValue(pos, out var prev) &&
          prev == key &&
          _troopNodes.TryGetValue(pos, out var existing) &&
          IsInstanceValid(existing)) {
        continue;
      }

      RemoveTroopNode(pos);
      BuildTroopNode(state, pos, troop, exhausted, worldPos, key);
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

    ClearChildren(_highlightsRoot);
    _pulsingAttackMarkers.Clear();

    var selectedPlayer = 0u;
    var selectedIsLandUnit = false;
    var selectedIsNavalUnit = false;
    var isConvertAttacker = false;
    if (selectedTile is { } sel && state.IsInside(sel)) {
      var selTroop = state.Troops[sel];
      if (selTroop.IsValid()) {
        selectedPlayer = selTroop.Player;
        selectedIsNavalUnit = IsNavalUnit(selTroop.Type);
        selectedIsLandUnit = !selectedIsNavalUnit;
        isConvertAttacker = selTroop.Type == TroopType.MindBender ||
          state.Troops[selTroop.Type].Skills.HasSkill(Skill.Convert);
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

    var reticleMesh = GetTorusMesh(0.31f, 0.39f, 10, 24);
    var tickMesh = GetBoxMesh(0.055f, 0.026f, 0.14f);
    var attackColor = isConvertAttacker
      ? new Color(0.88f, 0.24f, 0.98f, 0.95f)
      : new Color(1.0f, 0.20f, 0.26f, 0.95f);
    var attackEmission = isConvertAttacker
      ? new Color(0.88f, 0.24f, 0.98f)
      : new Color(1.0f, 0.16f, 0.22f);
    var attackMat = GetMaterial(
      attackColor,
      roughness: 0.25f,
      emission: attackEmission,
      emissionEnergy: 1.45f,
      transparent: true,
      unshaded: true);
    var attackPadMesh = GetCylinderMesh(0.37f, 0.37f, 0.016f, 22);
    var attackPadColor = isConvertAttacker
      ? new Color(0.88f, 0.24f, 0.98f, 0.28f)
      : new Color(1.0f, 0.16f, 0.22f, 0.28f);
    var attackPadMat = GetMaterial(
      attackPadColor,
      roughness: 0.35f,
      transparent: true,
      unshaded: true);

    foreach (var target in attackTargets) {
      if (!state.IsInside(target.Position)) continue;
      var topY = TileTopY(state.Grid[target.Position].Kind);
      var marker = new Node3D {
        Position = new Vector3(target.Position.X * TILE_SIZE, topY + 0.026f, target.Position.Y * TILE_SIZE),
      };
      marker.AddChild(CreateMesh(attackPadMesh, attackPadMat, Vector3.Zero, castShadow: false));
      marker.AddChild(CreateMesh(reticleMesh, attackMat, new Vector3(0f, 0.012f, 0f), castShadow: false));

      for (var i = 0; i < 4; i++) {
        var tick = CreateMesh(tickMesh, attackMat, new Vector3(0f, 0.016f, 0f), castShadow: false);
        var angle = i * Mathf.Pi * 0.5f;
        tick.Position = new Vector3(Mathf.Sin(angle) * 0.36f, 0.016f, Mathf.Cos(angle) * 0.36f);
        tick.Rotation = new Vector3(0f, angle, 0f);
        marker.AddChild(tick);
      }

      _highlightsRoot.AddChild(marker);
      _pulsingAttackMarkers.Add(marker);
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

    var topY = TileTopY(_lastState.Grid[pos].Kind);
    _hoverFrame.Position = new Vector3(pos.X * TILE_SIZE, topY + 0.036f, pos.Y * TILE_SIZE);
    _hoverFrame.Visible = true;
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

    if (_troopNodes.TryGetValue(target, out var defenderNode) && IsInstanceValid(defenderNode)) {
      var basePos = defenderNode.Position;
      var shakeTween = CreateTween();
      shakeTween.TweenProperty(defenderNode, "position", basePos + new Vector3(0.08f, 0f, -0.06f), 0.05f);
      shakeTween.TweenProperty(defenderNode, "position", basePos + new Vector3(-0.07f, 0f, 0.06f), 0.05f);
      shakeTween.TweenProperty(defenderNode, "position", basePos, 0.06f);
    }

    if (damageToDefender > 0) {
      var label = defenderKilled ? $"-{damageToDefender}!" : $"-{damageToDefender}";
      SpawnFloatingText(target, label, new Color(1.0f, 0.32f, 0.34f));
    }

    if (damageToAttacker > 0) {
      SpawnFloatingText(from, $"-{damageToAttacker}", new Color(1.0f, 0.62f, 0.24f));
    }
  }

  public void SpawnFloatingText(Vector2I tile, string text, Color color) {
    EnsureInitialized();
    var unitOffset = 0.88f;
    if (_lastState != null && _lastState.IsInside(tile)) {
      var troop = _lastState.Troops[tile];
      if (troop.IsValid()) unitOffset = GetUnitTopY(troop.Type) + 0.36f;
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
      SkyTopColor = new Color(0.376f, 0.647f, 0.980f),       // #60A5FA
      SkyHorizonColor = new Color(0.729f, 0.902f, 0.992f),   // #BAE6FD
      GroundHorizonColor = new Color(0.729f, 0.902f, 0.992f),
      GroundBottomColor = new Color(0.376f, 0.647f, 0.980f),
      SkyCurve = 0.14f,
      GroundCurve = 0.14f,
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
      AmbientLightColor = new Color(0.86f, 0.94f, 1.0f),
      AmbientLightEnergy = 0.62f,
      TonemapMode = Godot.Environment.ToneMapper.Filmic,
      TonemapExposure = 1.04f,
    };
    AddChild(new WorldEnvironment { Name = "WorldEnvironment", Environment = env });
  }

  private void SetupLighting() {
    if (GetNodeOrNull<DirectionalLight3D>("SunLight") == null) {
      var sun = new DirectionalLight3D {
        Name = "SunLight",
        RotationDegrees = new Vector3(-48f, 32f, 0f),
        LightColor = new Color(1.0f, 0.965f, 0.89f),
        LightEnergy = 1.18f,
        ShadowEnabled = true,
        ShadowOpacity = 0.34f,
        ShadowBlur = 1.4f,
        ShadowBias = 0.04f,
        ShadowNormalBias = 1.2f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
        DirectionalShadowMaxDistance = 95f,
      };
      AddChild(sun);
    }

    if (GetNodeOrNull<DirectionalLight3D>("FillLight") == null) {
      var fill = new DirectionalLight3D {
        Name = "FillLight",
        RotationDegrees = new Vector3(-30f, -148f, 0f),
        LightColor = new Color(0.75f, 0.86f, 1.0f),
        LightEnergy = 0.32f,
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

  private void BuildClouds(uint worldSize) {
    var mapSpan = worldSize * TILE_SIZE;
    var center = (worldSize - 1) * TILE_SIZE * 0.5f;
    var halfSpan = (mapSpan * 0.5f) + 1.05f;
    var cloudCountPerSide = Mathf.Clamp((int)worldSize / 3, 2, 4);
    var totalClusters = 4 * cloudCountPerSide;

    var mainMm = CreateCloudMultiMesh(GetFacetedSphereMesh(0.42f, 7, 4), totalClusters);
    var sideMm = CreateCloudMultiMesh(GetFacetedSphereMesh(0.30f, 6, 4), totalClusters);
    var smallMm = CreateCloudMultiMesh(GetFacetedSphereMesh(0.24f, 6, 3), totalClusters);

    var mainLocal = new Transform3D(Basis.Identity.ScaledLocal(new Vector3(1.45f, 0.56f, 0.96f)), Vector3.Zero);
    var sideLocal = new Transform3D(Basis.Identity.ScaledLocal(new Vector3(1.25f, 0.55f, 0.92f)), new Vector3(0.46f, -0.05f, 0.08f));
    var smallLocal = new Transform3D(Basis.Identity.ScaledLocal(new Vector3(1.20f, 0.52f, 0.90f)), new Vector3(-0.44f, -0.07f, -0.06f));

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

        var tMain = clusterTransform * mainLocal;
        mainMm.SetInstanceTransform(idx, tMain);
        mainMm.SetInstanceColor(idx, _cloudColor);
        _cloudPuffs.Add(new CloudPuffAnchor(mainMm, idx, tMain, phase, speed));

        var tSide = clusterTransform * sideLocal;
        sideMm.SetInstanceTransform(idx, tSide);
        sideMm.SetInstanceColor(idx, _cloudColor);
        _cloudPuffs.Add(new CloudPuffAnchor(sideMm, idx, tSide, phase, speed));

        var tSmall = clusterTransform * smallLocal;
        smallMm.SetInstanceTransform(idx, tSmall);
        smallMm.SetInstanceColor(idx, _cloudColor);
        _cloudPuffs.Add(new CloudPuffAnchor(smallMm, idx, tSmall, phase, speed));

        idx++;
      }
    }
  }

  private MultiMesh CreateCloudMultiMesh(Mesh mesh, int count) {
    var mm = new MultiMesh {
      Mesh = mesh,
      TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
      UseColors = true,
    };
    mm.InstanceCount = count;
    mm.VisibleInstanceCount = count;

    var mmi = new MultiMeshInstance3D {
      Multimesh = mm,
      MaterialOverride = GetBatchMaterial(BatchMaterialKind.CloudMatte),
      CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };
    _boardBaseRoot.AddChild(mmi);
    return mm;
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
  }

  private void RebuildStaticBatches(ClientGameState state) {
    foreach (var list in _batchLists.Values) {
      list.Clear();
    }

    var worldSize = state.WorldSize;
    if (worldSize == 0) {
      SyncBatchNodes();
      return;
    }

    AppendBoardSlab(worldSize);

    var cells = worldSize * worldSize;
    for (var i = 0u; i < cells; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      var tile = state.Grid[i];
      var hasTroop = state.Troops[pos].IsValid();
      var tileOrigin = new Vector3(pos.X * TILE_SIZE, 0f, pos.Y * TILE_SIZE);
      var hash = HashTile(pos.X, pos.Y);
      var checker = ((pos.X + pos.Y) & 1) == 0 ? 0.034f : -0.032f;

      switch (tile.Kind) {
        case TileKind.Water:
          AppendWaterBase(tileOrigin, WATER_TOP_Y, 0.992f, AdjustBrightness(_waterColor, checker * 0.7f));
          AppendWaterFoam(state, pos, tileOrigin, WATER_TOP_Y);
          if (tile.Roads) AppendRoad(state, pos, tileOrigin, WATER_TOP_Y, isBridge: true);
          break;

        case TileKind.Ocean:
          AppendWaterBase(tileOrigin, OCEAN_TOP_Y, 0.996f, AdjustBrightness(_oceanColor, checker * 0.5f));
          AppendOceanWaveCrest(tileOrigin, hash, OCEAN_TOP_Y);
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
          break;

        case TileKind.Forest:
          AppendLandBase(state, pos, tileOrigin, tile.Biome, checker);
          if (tile.Roads) AppendRoad(state, pos, tileOrigin, LAND_TOP_Y, isBridge: false);
          AppendForestTrees(tile, tileOrigin, hash, LAND_TOP_Y, hasTroop);
          break;

        case TileKind.Mountain:
          AppendLandBase(state, pos, tileOrigin, tile.Biome, checker);
          AppendMountainPeak(tileOrigin, hash, LAND_TOP_Y, hasTroop);
          break;

        case TileKind.Village:
          AppendLandBase(state, pos, tileOrigin, tile.Biome, checker);
          if (TroopMovement.IsRoad(tile)) {
            AppendCityRoadStubs(state, pos, tileOrigin, LAND_TOP_Y);
          }
          break;
      }

      if (tile.Owner > 0) {
        AppendBorder(state, pos, tileOrigin, tile);
      }
    }

    SyncBatchNodes();
  }

  private void SyncBatchNodes() {
    foreach (var (key, list) in _batchLists) {
      var count = list.Count;
      if (!_batchNodes.TryGetValue(key, out var mmi) || !IsInstanceValid(mmi)) {
        if (count == 0) continue;
        var mm = new MultiMesh {
          Mesh = _meshes[key.Mesh],
          TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
          UseColors = true,
        };
        mm.InstanceCount = count;
        mm.VisibleInstanceCount = count;

        mmi = new MultiMeshInstance3D {
          Multimesh = mm,
          MaterialOverride = GetBatchMaterial(key.Material),
          CastShadow = key.CastShadow
            ? GeometryInstance3D.ShadowCastingSetting.On
            : GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _staticBatchesRoot.AddChild(mmi);
        _batchNodes[key] = mmi;
      }

      var multimesh = mmi.Multimesh;
      if (count == 0) {
        multimesh.VisibleInstanceCount = 0;
        mmi.Visible = false;
        continue;
      }

      if (multimesh.InstanceCount != count) {
        multimesh.InstanceCount = count;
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
    AddBatchInstance(EnsureBoxMesh(x, y, z), material, castShadow, transform, color);

  private void AppendBoardSlab(uint worldSize) {
    var mapSpan = worldSize * TILE_SIZE;
    var center = (worldSize - 1) * TILE_SIZE * 0.5f;
    var unitBox = EnsureBoxMesh(1f, 1f, 1f);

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

  private static bool TileHasUniqueProp(Tile tile) {
    if (tile.Ruin && tile.Kind != TileKind.Village) return true;
    return tile.Kind switch {
      TileKind.Water =>
        tile.GetTileBuilding<WaterTileBuilding>() is WaterTileBuilding.Port or WaterTileBuilding.Temple ||
        (tile.GetTileBuilding<WaterTileBuilding>() == WaterTileBuilding.None &&
         tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Fish),
      TileKind.Ocean =>
        IsOceanTemple(tile) ||
        tile.GetTileModifier<OceanTileModifier>() == OceanTileModifier.Fish,
      TileKind.Field =>
        tile.GetTileBuilding<FieldTileBuilding>() != FieldTileBuilding.None ||
        tile.GetTileModifier<FieldTileModifier>() is FieldTileModifier.Fruit or FieldTileModifier.Crop,
      TileKind.Forest =>
        tile.GetTileBuilding<ForestTileBuilding>() != ForestTileBuilding.None ||
        IsForestSanctuary(tile) ||
        tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal,
      TileKind.Mountain =>
        tile.GetTileBuilding<MountainTileBuilding>() != MountainTileBuilding.None ||
        tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore,
      TileKind.Village => true,
      _ => false,
    };
  }

  private void BuildTilePropNode(ClientGameState state, uint index, Vector2I pos) {
    var tile = state.Grid[index];
    var hasTroop = state.Troops[pos].IsValid();
    if (hasTroop) {
      _tilesBuiltWithTroop.Add(index);
    } else {
      _tilesBuiltWithTroop.Remove(index);
    }

    if (!TileHasUniqueProp(tile)) return;

    var node = new Node3D {
      Name = $"T_{pos.X}_{pos.Y}",
      Position = new Vector3(pos.X * TILE_SIZE, 0f, pos.Y * TILE_SIZE),
    };

    var hash = HashTile(pos.X, pos.Y);

    switch (tile.Kind) {
      case TileKind.Water:
        AddWaterContent(node, state, pos, tile, hash, WATER_TOP_Y, hasTroop);
        break;

      case TileKind.Ocean:
        AddOceanContent(node, tile, hash, OCEAN_TOP_Y, hasTroop);
        break;

      case TileKind.Field:
        AddFieldContent(node, tile, hash, LAND_TOP_Y, hasTroop);
        break;

      case TileKind.Forest:
        AddForestContent(node, tile, hash, LAND_TOP_Y, hasTroop);
        break;

      case TileKind.Mountain:
        AddMountainContent(node, tile, hash, LAND_TOP_Y, hasTroop);
        break;

      case TileKind.Village:
        AddVillageOrCity(node, index, tile, LAND_TOP_Y);
        break;
    }

    if (tile.Ruin && tile.Kind != TileKind.Village) {
      AddRuinProp(node, TileTopY(tile.Kind), hash, hasTroop);
    }

    _tilesRoot.AddChild(node);
    _tileNodes[index] = node;
  }

  private void AppendLandBase(ClientGameState state, Vector2I pos, Vector3 tileOrigin, TribeType biome, float checker) {
    var topColor = AdjustBrightness(TechCatalog.BiomeGroundColor(biome), checker);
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

    // Crisp grass top cap
    AddBatchBox(
      0.985f,
      0.09f,
      0.985f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, LAND_TOP_Y - 0.045f, 0f)),
      topColor);

    // Warm sandy shoreline bevel where land meets water or ocean
    const float shoreH = 0.068f;
    var horizShoreKey = EnsureBoxMesh(0.985f, shoreH, 0.075f);
    var vertShoreKey = EnsureBoxMesh(0.075f, shoreH, 0.985f);
    foreach (var dir in _cardinalDirs) {
      var n = pos + dir;
      if (!state.IsInside(n)) continue;
      var nk = state.Grid[n].Kind;
      if (nk != TileKind.Water && nk != TileKind.Ocean) continue;

      if (dir.X != 0) {
        AddBatchInstance(
          vertShoreKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.478f, WATER_TOP_Y + 0.024f, 0f)),
          _sandColor);
      } else {
        AddBatchInstance(
          horizShoreKey,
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
    var horizFoamKey = EnsureBoxMesh(0.96f, 0.012f, 0.055f);
    var vertFoamKey = EnsureBoxMesh(0.055f, 0.012f, 0.96f);

    foreach (var dir in _cardinalDirs) {
      var n = pos + dir;
      if (!state.IsInside(n)) continue;
      if (!TroopMovement.IsGround(state.Grid[n])) continue;

      if (dir.X != 0) {
        AddBatchInstance(
          vertFoamKey,
          BatchMaterialKind.TransparentUnshaded,
          castShadow: false,
          new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.455f, topY + 0.006f, 0f)),
          _foamColor);
      } else {
        AddBatchInstance(
          horizFoamKey,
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

  private void AddFieldContent(Node3D parent, Tile tile, uint hash, float topY, bool hasTroop) {
    var building = tile.GetTileBuilding<FieldTileBuilding>();
    if (building != FieldTileBuilding.None) {
      AddFieldBuilding(parent, building, topY, hasTroop);
      return;
    }

    switch (tile.GetTileModifier<FieldTileModifier>()) {
      case FieldTileModifier.Fruit:
        AddFruitBush(parent, topY, hash, hasTroop);
        break;
      case FieldTileModifier.Crop:
        AddCropPatch(parent, topY, hash, hasTroop);
        break;
    }
  }

  private void AppendForestTrees(Tile tile, Vector3 tileOrigin, uint hash, float topY, bool hasTroop) {
    var isSanctuary = IsForestSanctuary(tile);
    var building = tile.GetTileBuilding<ForestTileBuilding>();
    var hasBuilding = building != ForestTileBuilding.None || isSanctuary;

    var baseForest = TechCatalog.BiomeForestColor(tile.Biome);
    var darkForest = baseForest.Darkened(0.12f);
    var lightForest = baseForest.Lightened(0.16f);
    var snowyTips = tile.Biome == TribeType.Bardur;

    // Strict perimeter/corner ring leaving center clearing and occupied zones completely clear
    var slots = hasBuilding ? _forestSlotsWithBuilding : _forestSlotsOpen;
    var troopScaleFactor = hasTroop ? 0.74f : 1.0f;

    var canopyTrunkKey = EnsureFrustumMesh(5, 0.036f, 0.052f, 0.22f);
    var canopyMainKey = EnsureFacetedSphereMesh(0.155f, 6, 4);
    var canopyLightKey = EnsureFacetedSphereMesh(0.105f, 6, 3);
    var canopyDarkKey = EnsureFacetedSphereMesh(0.095f, 6, 3);
    var canopyMainLocal = new Transform3D(Basis.Identity.ScaledLocal(new Vector3(1.12f, 0.90f, 1.08f)), new Vector3(0f, 0.30f, 0f));

    var pineTrunkKey = EnsureFrustumMesh(5, 0.032f, 0.048f, 0.16f);
    var pineBotKey = EnsurePyramidMesh(6, 0.18f, 0.23f);
    var pineMidKey = EnsurePyramidMesh(6, 0.145f, 0.20f);
    var pineTopKey = EnsurePyramidMesh(6, 0.105f, 0.17f);

    for (var i = 0; i < slots.Length; i++) {
      var slot = slots[i];
      var jitterX = (((hash >> (i * 3)) & 7) - 3.5f) * 0.006f;
      var jitterZ = (((hash >> (i * 3 + 5)) & 7) - 3.5f) * 0.006f;
      var scale = (0.76f + (((hash >> (i * 2 + 1)) & 3) * 0.08f)) * troopScaleFactor;
      var rotYRad = Mathf.DegToRad(((hash >> (i * 4)) & 15) * 24f);
      var tiltRad = Mathf.DegToRad((((hash >> (i * 2 + 7)) & 3) - 1.5f) * 1.8f);
      var useCanopy = tile.Biome == TribeType.Kickoo || (tile.Biome == TribeType.Elyrion && (i & 1) == 0);

      var treeTransform = ComposeTransform(
        tileOrigin + new Vector3(slot.X + jitterX, topY, slot.Z + jitterZ),
        new Vector3(tiltRad, rotYRad, tiltRad * 0.5f),
        Vector3.One * scale);

      if (useCanopy) {
        AddBatchInstance(
          canopyTrunkKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * new Transform3D(Basis.Identity, new Vector3(0f, 0.11f, 0f)),
          _woodColor);
        AddBatchInstance(
          canopyMainKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * canopyMainLocal,
          baseForest);
        AddBatchInstance(
          canopyLightKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * new Transform3D(Basis.Identity, new Vector3(0.08f, 0.35f, 0.05f)),
          lightForest);
        AddBatchInstance(
          canopyDarkKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * new Transform3D(Basis.Identity, new Vector3(-0.08f, 0.27f, -0.04f)),
          darkForest);
      } else {
        AddBatchInstance(
          pineTrunkKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * new Transform3D(Basis.Identity, new Vector3(0f, 0.08f, 0f)),
          _woodColor);
        AddBatchInstance(
          pineBotKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * new Transform3D(Basis.Identity, new Vector3(0f, 0.22f, 0f)),
          darkForest);
        AddBatchInstance(
          pineMidKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * new Transform3D(Basis.Identity, new Vector3(0f, 0.33f, 0f)),
          baseForest);
        AddBatchInstance(
          pineTopKey,
          BatchMaterialKind.OpaqueMatte,
          castShadow: true,
          treeTransform * new Transform3D(Basis.Identity, new Vector3(0f, 0.43f, 0f)),
          snowyTips ? _snowColor : lightForest);
      }
    }
  }

  private void AddForestContent(Node3D parent, Tile tile, uint hash, float topY, bool hasTroop) {
    var isSanctuary = IsForestSanctuary(tile);
    var building = tile.GetTileBuilding<ForestTileBuilding>();
    var hasBuilding = building != ForestTileBuilding.None || isSanctuary;
    var hasAnimal = !hasBuilding && tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal;

    if (hasBuilding) {
      var buildingHolder = CreatePropHolder(parent, topY, hasTroop, -0.16f, -0.16f, 0.75f);
      if (isSanctuary) {
        AddSanctuary(buildingHolder, 0f);
      } else if (building == ForestTileBuilding.LumberHut) {
        AddLumberHut(buildingHolder, 0f);
      } else if (building == ForestTileBuilding.Temple) {
        AddTemple(buildingHolder, 0f, new Color(0.88f, 0.96f, 0.85f));
      }
    } else if (hasAnimal) {
      AddForestAnimal(parent, topY, hash, hasTroop);
    }
  }

  private void AppendMountainPeak(Vector3 tileOrigin, uint hash, float topY, bool hasTroop) {
    var rotYRad = Mathf.DegToRad((hash % 6) * 60f);

    if (hasTroop) {
      // Shift bold single peak back-left so climbing unit sits cleanly on flat front rocky ledge
      var backPeakTransform = ComposeTransform(
        tileOrigin + new Vector3(-0.15f, topY, -0.20f),
        new Vector3(0f, rotYRad, 0f),
        Vector3.One);
      const float backRadius = 0.22f;
      const float backHeight = 0.54f;

      AddBatchInstance(
        EnsureFrustumMesh(6, 0.22f, 0.28f, 0.08f),
        BatchMaterialKind.OpaqueMatte,
        castShadow: true,
        backPeakTransform * new Transform3D(Basis.Identity, new Vector3(0f, 0.04f, 0f)),
        _darkStoneColor);
      AddBatchInstance(
        EnsurePyramidMesh(6, backRadius, backHeight),
        BatchMaterialKind.OpaqueMatte,
        castShadow: true,
        backPeakTransform * new Transform3D(Basis.Identity, new Vector3(0f, backHeight * 0.5f, 0f)),
        _stoneColor);

      const float capHeight = backHeight * 0.42f;
      const float capRadius = (backRadius * 0.42f) + 0.006f;
      AddBatchInstance(
        EnsurePyramidMesh(6, capRadius, capHeight),
        BatchMaterialKind.OpaqueMatte,
        castShadow: true,
        backPeakTransform * new Transform3D(Basis.Identity, new Vector3(0f, backHeight - (capHeight * 0.5f) + 0.004f, 0f)),
        _snowColor);

      // Flat-topped rocky front ledge whose top sits exactly at Y = topY + 0.34f
      AddBatchInstance(
        EnsureFrustumMesh(6, 0.24f, 0.36f, MOUNTAIN_LEDGE_HEIGHT),
        BatchMaterialKind.OpaqueMatte,
        castShadow: true,
        ComposeTransform(
          tileOrigin + new Vector3(0f, topY + (MOUNTAIN_LEDGE_HEIGHT * 0.5f), 0.10f),
          new Vector3(0f, Mathf.DegToRad(30f), 0f),
          Vector3.One),
        _slateColor);
    } else {
      // One bold iconic Polytopia mountain peak
      var mainPeakTransform = ComposeTransform(
        tileOrigin + new Vector3(0f, topY, -0.02f),
        new Vector3(0f, rotYRad, 0f),
        Vector3.One);
      const float peakRadius = 0.36f;
      const float peakHeight = 0.60f;

      AddBatchInstance(
        EnsureFrustumMesh(6, 0.34f, 0.43f, 0.10f),
        BatchMaterialKind.OpaqueMatte,
        castShadow: true,
        mainPeakTransform * new Transform3D(Basis.Identity, new Vector3(0f, 0.05f, 0f)),
        _darkStoneColor);
      AddBatchInstance(
        EnsurePyramidMesh(6, peakRadius, peakHeight),
        BatchMaterialKind.OpaqueMatte,
        castShadow: true,
        mainPeakTransform * new Transform3D(Basis.Identity, new Vector3(0f, peakHeight * 0.5f, 0f)),
        _stoneColor);

      const float capHeight = peakHeight * 0.42f;
      const float capRadius = (peakRadius * 0.42f) + 0.006f;
      AddBatchInstance(
        EnsurePyramidMesh(6, capRadius, capHeight),
        BatchMaterialKind.OpaqueMatte,
        castShadow: true,
        mainPeakTransform * new Transform3D(Basis.Identity, new Vector3(0f, peakHeight - (capHeight * 0.5f) + 0.004f, 0f)),
        _snowColor);
    }
  }

  private void AddMountainContent(Node3D parent, Tile tile, uint hash, float topY, bool hasTroop) {
    var building = tile.GetTileBuilding<MountainTileBuilding>();
    var hasOre = building == MountainTileBuilding.None &&
      tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore;

    if (hasOre) {
      AddOreCrystals(parent, topY, hasTroop);
    } else if (building == MountainTileBuilding.Mine) {
      AddMine(parent, topY, hasTroop);
    } else if (building == MountainTileBuilding.Temple) {
      var holder = hasTroop
        ? CreatePropHolder(parent, topY, true, 0.24f, -0.22f, 0.52f)
        : CreatePropHolder(parent, topY + 0.02f, true, 0.22f, 0.22f, 0.62f);
      AddTemple(holder, 0f, new Color(0.96f, 0.95f, 0.91f));
    }
  }

  private void AddWaterContent(Node3D parent, ClientGameState state, Vector2I pos, Tile tile, uint hash, float topY, bool hasTroop) {
    var building = tile.GetTileBuilding<WaterTileBuilding>();
    if (building == WaterTileBuilding.Port) {
      AddPort(parent, state, pos, topY);
      return;
    }
    if (building == WaterTileBuilding.Temple) {
      var holder = CreatePropHolder(parent, topY, hasTroop, -0.18f, -0.18f, 0.68f);
      AddTemple(holder, 0f, new Color(0.86f, 0.95f, 1.0f));
      return;
    }
    if (tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Fish) {
      AddFishProp(parent, topY, hash);
    }
  }

  private void AddOceanContent(Node3D parent, Tile tile, uint hash, float topY, bool hasTroop) {
    if (IsOceanTemple(tile)) {
      var holder = CreatePropHolder(parent, topY, hasTroop, -0.18f, -0.18f, 0.68f);
      AddTemple(holder, 0f, new Color(0.84f, 0.93f, 1.0f));
      return;
    }
    if (tile.GetTileModifier<OceanTileModifier>() == OceanTileModifier.Fish) {
      AddFishProp(parent, topY, hash);
    }
  }

  private void AddVillageOrCity(Node3D parent, uint index, Tile tile, float topY) {
    var surfaceY = topY + PLAZA_SURFACE_OFFSET;

    // Base courtyard plaza with subtle rim (top sits exactly at topY + 0.022f)
    var rimMat = GetMaterial(_plazaRimColor, roughness: 0.86f);
    var plazaMat = GetMaterial(_plazaColor, roughness: 0.80f);
    parent.AddChild(CreateMesh(GetBoxMesh(0.90f, 0.014f, 0.90f), rimMat, new Vector3(0f, topY + 0.007f, 0f), castShadow: false));
    parent.AddChild(CreateMesh(GetBoxMesh(0.82f, 0.014f, 0.82f), plazaMat, new Vector3(0f, topY + 0.015f, 0f), castShadow: false));

    var city = tile.City != 0 ? tile.GetCustomData<CityData>() : (CityData?)null;

    if (city is not { } c || c.Level == 0) {
      // Neutral cozy huts strictly in back/sides leaving front courtyard wide open for capturing units
      var thatchColor = new Color(0.74f, 0.44f, 0.25f);
      var thatchDark = new Color(0.62f, 0.36f, 0.20f);
      AddHouse(parent, new Vector3(-0.22f, surfaceY, -0.22f), 0.18f, 0.13f, _creamColor, thatchColor, 14f, hasDoor: true);
      AddHouse(parent, new Vector3(0.20f, surfaceY, -0.22f), 0.17f, 0.12f, _creamColor, thatchDark, -12f, hasDoor: true);
      AddHouse(parent, new Vector3(0.28f, surfaceY, -0.06f), 0.13f, 0.10f, _creamColor, thatchColor, 6f, hasDoor: false);
      AddCampfire(parent, new Vector3(-0.24f, surfaceY, -0.02f));

      var villageLabel = AcquireCityBadge("Village", new Color(1.0f, 0.96f, 0.84f));
      villageLabel.Position = new Vector3(0.04f, topY + 0.15f, 0.50f);
      parent.AddChild(villageLabel);
      _cityLabels[index] = villageLabel;
      return;
    }

    var ownerColor = TechCatalog.PlayerColor((uint)c.Owner);
    var roofColor = ownerColor;
    var wallColor = _creamColor;

    // Subtle team-colored plaza inner border ring
    var accentFrame = CreateBorderFrame(ownerColor, 0.026f, 0.008f, 0.83f);
    accentFrame.Position = new Vector3(0f, surfaceY + 0.004f, 0f);
    parent.AddChild(accentFrame);

    // Compact central citadel keep positioned cleanly at back (front eave <= -0.075f)
    var levelClamped = Mathf.Min(c.Level, 6);
    var towerHeight = 0.22f + (levelClamped * 0.050f);
    var towerWidth = 0.22f + (Mathf.Min(c.Level, 4) * 0.0075f);
    var keepPos = new Vector3(-0.04f, surfaceY, -0.22f);
    AddHouse(parent, keepPos, towerWidth, towerHeight, wallColor, roofColor, 0f, hasDoor: true);

    // Flag flying proudly from keep roof corner
    AddFlagPole(parent, new Vector3(keepPos.X + (towerWidth * 0.36f), surfaceY + towerHeight + 0.02f, keepPos.Z), ownerColor, 0.17f);

    // Up to 4 compact townhouses strictly at back & far sides (Z <= 0.00f, |X| >= 0.26f)
    var sideOffsets = new[] {
      (Pos: new Vector3(-0.30f, surfaceY, -0.24f), Width: 0.135f, Height: 0.15f, Rot: -6f),
      (Pos: new Vector3(0.28f, surfaceY, -0.24f), Width: 0.135f, Height: 0.16f, Rot: 8f),
      (Pos: new Vector3(-0.33f, surfaceY, -0.06f), Width: 0.125f, Height: 0.13f, Rot: 0f),
      (Pos: new Vector3(0.32f, surfaceY, -0.06f), Width: 0.125f, Height: 0.14f, Rot: 0f),
    };
    var extraHouses = Mathf.Clamp(c.Level, 1, 4);
    for (var i = 0; i < extraHouses; i++) {
      var (offset, width, height, rot) = sideOffsets[i];
      AddHouse(parent, offset, width, height, wallColor, roofColor, rot, hasDoor: i >= 2);
    }

    // Capital golden crown & spire
    if (c.Capital) {
      var crownMat = GetMaterial(_goldColor, roughness: 0.24f, metallic: 0.80f, emission: _goldColor, emissionEnergy: 0.28f);
      var roofPeakY = surfaceY + towerHeight + (towerWidth * 0.64f);
      parent.AddChild(CreateMesh(GetFacetedCylinderMesh(8, 0.076f, 0.076f, 0.034f), crownMat, new Vector3(keepPos.X, roofPeakY + 0.008f, keepPos.Z)));
      parent.AddChild(CreateMesh(GetPyramidMesh(5, 0.054f, 0.145f), crownMat, new Vector3(keepPos.X, roofPeakY + 0.090f, keepPos.Z)));
    }

    if (c.Wall) {
      AddCityWalls(parent, surfaceY);
    }

    if (c.Forge) {
      var chimneyMat = GetMaterial(_slateColor, roughness: 0.82f);
      parent.AddChild(CreateMesh(GetBoxMesh(0.068f, 0.18f, 0.068f), chimneyMat, new Vector3(0.14f, surfaceY + 0.09f, -0.32f)));
      var glowMat = GetMaterial(_emberColor, roughness: 0.25f, emission: _emberColor, emissionEnergy: 1.45f, unshaded: true);
      parent.AddChild(CreateMesh(GetFacetedSphereMesh(0.032f, 6, 3), glowMat, new Vector3(0.14f, surfaceY + 0.20f, -0.32f), castShadow: false));
    }

    var baseLabelColor = ownerColor.Lightened(0.45f);
    var labelColor = c.Connected ? baseLabelColor.Lerp(_goldColor, 0.48f) : ownerColor.Lightened(0.48f);
    var labelText = c.Connected
      ? $"Lv.{c.Level} ★{c.Stars} ({c.Population}/{c.MaxPopulation}) ✦"
      : $"Lv.{c.Level} ★{c.Stars} ({c.Population}/{c.MaxPopulation})";
    var cityLabel = AcquireCityBadge(labelText, labelColor);
    cityLabel.Position = new Vector3(0.04f, topY + 0.15f, 0.50f);
    parent.AddChild(cityLabel);
    _cityLabels[index] = cityLabel;
  }

  private void AddCampfire(Node3D parent, Vector3 pos) {
    var stoneMat = GetMaterial(_darkStoneColor, roughness: 0.90f);
    var flameMat = GetMaterial(_emberColor, roughness: 0.25f, emission: _emberColor, emissionEnergy: 1.55f, unshaded: true);
    var group = new Node3D { Position = pos };
    group.AddChild(CreateMesh(GetFacetedCylinderMesh(6, 0.075f, 0.085f, 0.028f), stoneMat, new Vector3(0f, 0.014f, 0f), castShadow: false));
    group.AddChild(CreateMesh(GetPyramidMesh(5, 0.045f, 0.095f), flameMat, new Vector3(0f, 0.062f, 0f), castShadow: false));
    parent.AddChild(group);
  }

  private void AddFlagPole(Node3D parent, Vector3 basePos, Color teamColor, float poleHeight) {
    var poleMat = GetMaterial(_silverColor, roughness: 0.35f, metallic: 0.72f);
    var flagMat = GetMaterial(teamColor, roughness: 0.55f, emission: teamColor, emissionEnergy: 0.22f);
    var group = new Node3D { Position = basePos };
    group.AddChild(CreateMesh(GetFacetedCylinderMesh(5, 0.012f, 0.014f, poleHeight), poleMat, new Vector3(0f, poleHeight * 0.5f, 0f), castShadow: false));
    var flag = CreateMesh(GetBoxMesh(0.14f, 0.085f, 0.014f), flagMat, new Vector3(0.07f, poleHeight - 0.055f, 0f), castShadow: false);
    group.AddChild(flag);
    parent.AddChild(group);
  }

  private void AddHouse(
    Node3D parent,
    Vector3 basePos,
    float width,
    float wallHeight,
    Color wallColor,
    Color roofColor,
    float rotY,
    bool hasDoor = false) {
    var group = new Node3D {
      Position = basePos,
      RotationDegrees = new Vector3(0f, rotY, 0f),
    };

    var wallMesh = GetBoxMesh(width, wallHeight, width);
    var wallMat = GetMaterial(wallColor, roughness: 0.80f);
    group.AddChild(CreateMesh(wallMesh, wallMat, new Vector3(0f, wallHeight * 0.5f, 0f)));

    // Crisp pitched four-sided faceted roof with slight overhang
    var roofHeight = width * 0.64f;
    var roofMesh = GetPyramidMesh(4, width * 0.82f, roofHeight);
    var roofMat = GetMaterial(roofColor, roughness: 0.58f);
    var roof = CreateMesh(roofMesh, roofMat, new Vector3(0f, wallHeight + (roofHeight * 0.46f), 0f));
    roof.RotationDegrees = new Vector3(0f, 45f, 0f);
    group.AddChild(roof);

    if (hasDoor) {
      var doorMat = GetMaterial(_darkWoodColor, roughness: 0.88f);
      group.AddChild(CreateMesh(GetBoxMesh(width * 0.28f, wallHeight * 0.44f, 0.02f), doorMat, new Vector3(0f, wallHeight * 0.22f, width * 0.50f), castShadow: false));
    }

    parent.AddChild(group);
  }

  private void AddCityWalls(Node3D parent, float baseY) {
    var wallMat = GetMaterial(_stoneColor, roughness: 0.82f);
    var capMat = GetMaterial(_creamColor, roughness: 0.78f);
    const float wallHeight = 0.095f;
    const float offset = 0.455f;
    const float thickness = 0.046f;

    var backWall = GetBoxMesh(0.92f, wallHeight, thickness);
    var sideWall = GetBoxMesh(thickness, wallHeight, 0.92f);
    var frontSegment = GetBoxMesh(0.19f, wallHeight, thickness);
    var gatePillar = GetBoxMesh(0.056f, 0.13f, 0.056f);
    var cornerTower = GetBoxMesh(0.088f, 0.145f, 0.088f);
    var cornerCap = GetBoxMesh(0.104f, 0.024f, 0.104f);

    // Back, left, and right walls
    parent.AddChild(CreateMesh(backWall, wallMat, new Vector3(0f, baseY + (wallHeight * 0.5f), -offset)));
    parent.AddChild(CreateMesh(sideWall, wallMat, new Vector3(offset, baseY + (wallHeight * 0.5f), 0f)));
    parent.AddChild(CreateMesh(sideWall, wallMat, new Vector3(-offset, baseY + (wallHeight * 0.5f), 0f)));

    // Front (+Z) wall with wide open gateway from X = -0.24f to +0.24f
    parent.AddChild(CreateMesh(frontSegment, wallMat, new Vector3(-0.36f, baseY + (wallHeight * 0.5f), offset)));
    parent.AddChild(CreateMesh(frontSegment, wallMat, new Vector3(0.36f, baseY + (wallHeight * 0.5f), offset)));
    parent.AddChild(CreateMesh(gatePillar, capMat, new Vector3(-0.265f, baseY + 0.065f, offset)));
    parent.AddChild(CreateMesh(gatePillar, capMat, new Vector3(0.265f, baseY + 0.065f, offset)));

    // Subtle battlements along back and side walls
    var merlon = GetBoxMesh(0.062f, 0.032f, 0.062f);
    foreach (var m in new[] { -0.20f, 0.20f }) {
      parent.AddChild(CreateMesh(merlon, capMat, new Vector3(m, baseY + wallHeight + 0.016f, -offset)));
      parent.AddChild(CreateMesh(merlon, capMat, new Vector3(offset, baseY + wallHeight + 0.016f, m)));
      parent.AddChild(CreateMesh(merlon, capMat, new Vector3(-offset, baseY + wallHeight + 0.016f, m)));
    }

    // Compact corner towers
    foreach (var sx in new[] { -1f, 1f }) {
      foreach (var sz in new[] { -1f, 1f }) {
        parent.AddChild(CreateMesh(cornerTower, wallMat, new Vector3(sx * offset, baseY + 0.0725f, sz * offset)));
        parent.AddChild(CreateMesh(cornerCap, capMat, new Vector3(sx * offset, baseY + 0.155f, sz * offset)));
      }
    }
  }

  private void AppendRoad(ClientGameState state, Vector2I pos, Vector3 tileOrigin, float topY, bool isBridge) {
    var surfaceColor = isBridge ? _plankColor : _roadColor;
    var curbColor = isBridge ? _darkWoodColor : _roadCurbColor;
    var y = topY + (isBridge ? 0.018f : 0.006f);
    var yCurb = topY + (isBridge ? 0.015f : 0.004f);

    // Thin flush cobbled hub disc with darker stone curb (zero z-fighting)
    AddBatchInstance(
      EnsureFrustumMesh(12, 0.168f, 0.168f, 0.004f),
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, yCurb, 0f)),
      curbColor);
    AddBatchInstance(
      EnsureFrustumMesh(12, 0.142f, 0.142f, 0.006f),
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, y, 0f)),
      surfaceColor);

    var connected = false;
    foreach (var dir in _allDirs) {
      var n = pos + dir;
      if (!state.IsInside(n)) continue;
      if (!IsRoadEndpoint(state.Grid[n])) continue;

      connected = true;
      AppendRoadArm(tileOrigin, dir, y, yCurb, surfaceColor, curbColor);
    }

    if (!connected) {
      AddBatchBox(
        0.46f,
        0.006f,
        0.14f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, y, 0f)),
        surfaceColor);
      AddBatchBox(
        0.14f,
        0.006f,
        0.46f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, y, 0f)),
        surfaceColor);
    }

    // Subtle cobble accent stones slightly raised above road surface
    var stoneColor = surfaceColor.Lightened(0.08f);
    AddBatchBox(
      0.052f,
      0.004f,
      0.042f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(-0.04f, y + 0.004f, -0.03f)),
      stoneColor);
    AddBatchBox(
      0.042f,
      0.004f,
      0.048f,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(0.045f, y + 0.004f, 0.035f)),
      stoneColor);
  }

  private void AppendCityRoadStubs(ClientGameState state, Vector2I pos, Vector3 tileOrigin, float topY) {
    var y = topY + 0.006f;
    var yCurb = topY + 0.004f;

    foreach (var dir in _allDirs) {
      var n = pos + dir;
      if (!state.IsInside(n)) continue;
      if (!IsRoadEndpoint(state.Grid[n])) continue;

      AppendRoadArm(tileOrigin, dir, y, yCurb, _roadColor, _roadCurbColor);
    }
  }

  private void AppendRoadArm(
    Vector3 tileOrigin,
    Vector2I dir,
    float y,
    float yCurb,
    Color surfaceColor,
    Color curbColor) {
    var isDiagonal = dir.X != 0 && dir.Y != 0;
    if (isDiagonal) {
      // Corner-to-corner diagonal road rotated 45 degrees (reaches past 0.5,0.5 so zero gaps)
      var angle = -Mathf.Atan2(dir.Y, dir.X);
      var midX = dir.X * 0.25f;
      var midZ = dir.Y * 0.25f;
      var rot = new Vector3(0f, angle, 0f);

      AddBatchBox(
        0.75f,
        0.004f,
        0.192f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        ComposeTransform(tileOrigin + new Vector3(midX, yCurb, midZ), rot, Vector3.One),
        curbColor);
      AddBatchBox(
        0.73f,
        0.006f,
        0.148f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        ComposeTransform(tileOrigin + new Vector3(midX, y, midZ), rot, Vector3.One),
        surfaceColor);
      return;
    }

    if (dir.X != 0) {
      AddBatchBox(
        0.54f,
        0.004f,
        0.200f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.26f, yCurb, 0f)),
        curbColor);
      AddBatchBox(
        0.52f,
        0.006f,
        0.156f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(dir.X * 0.26f, y, 0f)),
        surfaceColor);
    } else {
      AddBatchBox(
        0.200f,
        0.004f,
        0.54f,
        BatchMaterialKind.OpaqueMatte,
        castShadow: false,
        new Transform3D(Basis.Identity, tileOrigin + new Vector3(0f, yCurb, dir.Y * 0.26f)),
        curbColor);
      AddBatchBox(
        0.156f,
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

  private static Node3D CreatePropHolder(
    Node3D parent,
    float topY,
    bool shifted,
    float shiftX,
    float shiftZ,
    float scale) {
    var holder = new Node3D {
      Position = shifted ? new Vector3(shiftX, topY, shiftZ) : new Vector3(0f, topY, 0f),
      Scale = shifted ? Vector3.One * scale : Vector3.One,
    };
    parent.AddChild(holder);
    return holder;
  }

  private void AddFieldBuilding(Node3D parent, FieldTileBuilding building, float topY, bool hasTroop) {
    if (building == FieldTileBuilding.Farm) {
      AddFarm(parent, topY);
      return;
    }

    var holder = CreatePropHolder(parent, topY, hasTroop, -0.16f, -0.16f, 0.78f);
    switch (building) {
      case FieldTileBuilding.Windmill:
        AddWindmill(holder, 0f);
        break;
      case FieldTileBuilding.Sawmill:
        AddSawmill(holder, 0f);
        break;
      case FieldTileBuilding.Forge:
        AddForge(holder, 0f);
        break;
      case FieldTileBuilding.Temple:
      case FieldTileBuilding.Altar:
        AddTemple(holder, 0f, new Color(0.97f, 0.95f, 0.88f));
        break;
      case FieldTileBuilding.Market:
        AddMarket(holder, 0f);
        break;
    }
  }

  private void AppendAmbientTufts(Vector3 tileOrigin, TribeType biome, float topY, uint hash) {
    if ((hash % 3) != 0) return;
    var tuftColor = TechCatalog.BiomeGroundColor(biome).Darkened(0.16f);
    var ox = (((hash >> 3) & 7) - 3.5f) * 0.065f;
    var oz = (((hash >> 7) & 7) - 3.5f) * 0.065f;
    var tuftKey = EnsurePyramidMesh(4, 0.042f, 0.085f);
    AddBatchInstance(
      tuftKey,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(ox, topY + 0.04f, oz)),
      tuftColor);
    AddBatchInstance(
      tuftKey,
      BatchMaterialKind.OpaqueMatte,
      castShadow: false,
      new Transform3D(Basis.Identity, tileOrigin + new Vector3(ox + 0.06f, topY + 0.032f, oz + 0.04f)),
      tuftColor);
  }

  private void AddFruitBush(Node3D parent, float topY, uint hash, bool hasTroop) {
    var bushMat = GetMaterial(_bushColor, roughness: 0.78f);
    var bushLightMat = GetMaterial(_bushLightColor, roughness: 0.74f);
    var berryMat = GetMaterial(_berryColor, roughness: 0.22f, metallic: 0.08f);

    var group = new Node3D {
      Position = hasTroop ? new Vector3(-0.18f, topY, -0.16f) : new Vector3(0f, topY, 0f),
      Scale = hasTroop ? Vector3.One * 0.75f : Vector3.One,
      RotationDegrees = new Vector3(0f, (hash % 8) * 45f, 0f),
    };
    group.AddChild(CreateMesh(GetFacetedSphereMesh(0.185f, 7, 4), bushMat, new Vector3(-0.02f, 0.11f, -0.01f)));
    group.AddChild(CreateMesh(GetFacetedSphereMesh(0.135f, 6, 4), bushLightMat, new Vector3(0.14f, 0.09f, 0.08f)));
    group.AddChild(CreateMesh(GetFacetedSphereMesh(0.11f, 6, 3), bushMat, new Vector3(-0.14f, 0.075f, 0.10f)));

    // 4 bright ruby-magenta berries
    var berryMesh = GetFacetedSphereMesh(0.052f, 6, 4);
    group.AddChild(CreateMesh(berryMesh, berryMat, new Vector3(-0.08f, 0.23f, 0.10f)));
    group.AddChild(CreateMesh(berryMesh, berryMat, new Vector3(0.09f, 0.22f, -0.07f)));
    group.AddChild(CreateMesh(berryMesh, berryMat, new Vector3(0.17f, 0.16f, 0.13f)));
    group.AddChild(CreateMesh(berryMesh, berryMat, new Vector3(-0.14f, 0.15f, -0.10f)));
    parent.AddChild(group);
  }

  private void AddCropPatch(Node3D parent, float topY, uint hash, bool hasTroop) {
    var soilMat = GetMaterial(_darkEarthColor, roughness: 0.92f);
    var stalkMat = GetMaterial(_wheatColor, roughness: 0.70f);
    var group = new Node3D {
      Position = hasTroop ? new Vector3(-0.18f, topY, -0.16f) : new Vector3(0f, topY, 0f),
      Scale = hasTroop ? Vector3.One * 0.75f : Vector3.One,
      RotationDegrees = new Vector3(0f, (hash % 4) * 90f, 0f),
    };
    group.AddChild(CreateMesh(GetBoxMesh(0.56f, 0.022f, 0.50f), soilMat, new Vector3(0f, 0.011f, 0f), castShadow: false));

    var rowMesh = GetBoxMesh(0.46f, 0.075f, 0.072f);
    for (var i = -1; i <= 1; i++) {
      var row = CreateMesh(rowMesh, stalkMat, new Vector3(0f, 0.055f, i * 0.15f), castShadow: false);
      group.AddChild(row);
    }

    var tuftMesh = GetPyramidMesh(4, 0.042f, 0.14f);
    foreach (var tx in new[] { -0.16f, 0f, 0.16f }) {
      var tuft = CreateMesh(tuftMesh, stalkMat, new Vector3(tx, 0.11f, -0.15f), castShadow: false);
      tuft.RotationDegrees = new Vector3(8f, 20f, 6f);
      group.AddChild(tuft);
    }
    parent.AddChild(group);
  }

  private void AddForestAnimal(Node3D parent, float topY, uint hash, bool hasTroop) {
    var furMat = GetMaterial(new Color(0.76f, 0.56f, 0.36f), roughness: 0.80f);
    var lightFurMat = GetMaterial(new Color(0.95f, 0.89f, 0.78f), roughness: 0.82f);
    var darkMat = GetMaterial(_darkWoodColor, roughness: 0.86f);
    var animal = new Node3D {
      Position = hasTroop ? new Vector3(-0.18f, topY, -0.14f) : new Vector3(0f, topY, 0.02f),
      Scale = hasTroop ? Vector3.One * 0.78f : Vector3.One,
      RotationDegrees = new Vector3(0f, 30f + ((hash % 4) * 28f), 0f),
    };

    // Body + fluffy tail
    animal.AddChild(CreateMesh(GetBoxMesh(0.14f, 0.11f, 0.24f), furMat, new Vector3(0f, 0.15f, 0f)));
    animal.AddChild(CreateMesh(GetFacetedSphereMesh(0.042f, 5, 3), lightFurMat, new Vector3(0f, 0.17f, -0.13f)));

    // Legs
    var legMesh = GetBoxMesh(0.028f, 0.11f, 0.028f);
    animal.AddChild(CreateMesh(legMesh, darkMat, new Vector3(-0.046f, 0.055f, 0.08f)));
    animal.AddChild(CreateMesh(legMesh, darkMat, new Vector3(0.046f, 0.055f, 0.08f)));
    animal.AddChild(CreateMesh(legMesh, darkMat, new Vector3(-0.046f, 0.055f, -0.08f)));
    animal.AddChild(CreateMesh(legMesh, darkMat, new Vector3(0.046f, 0.055f, -0.08f)));

    // Neck + head + snout
    var neck = CreateMesh(GetBoxMesh(0.07f, 0.14f, 0.08f), furMat, new Vector3(0f, 0.23f, 0.11f));
    neck.RotationDegrees = new Vector3(18f, 0f, 0f);
    animal.AddChild(neck);
    animal.AddChild(CreateMesh(GetBoxMesh(0.085f, 0.075f, 0.11f), furMat, new Vector3(0f, 0.30f, 0.15f)));
    animal.AddChild(CreateMesh(GetBoxMesh(0.048f, 0.04f, 0.05f), darkMat, new Vector3(0f, 0.29f, 0.22f)));

    // Tiny branched antlers
    var antlerMain = GetBoxMesh(0.018f, 0.11f, 0.018f);
    var antlerBranch = GetBoxMesh(0.014f, 0.06f, 0.014f);
    foreach (var side in new[] { -1f, 1f }) {
      var a = CreateMesh(antlerMain, lightFurMat, new Vector3(side * 0.048f, 0.38f, 0.13f));
      a.RotationDegrees = new Vector3(-16f, 0f, side * -26f);
      animal.AddChild(a);
      var b = CreateMesh(antlerBranch, lightFurMat, new Vector3(side * 0.082f, 0.40f, 0.15f));
      b.RotationDegrees = new Vector3(18f, 0f, side * -42f);
      animal.AddChild(b);
    }

    parent.AddChild(animal);
  }

  private void AddOreCrystals(Node3D parent, float topY, bool hasTroop) {
    var goldMat = GetMaterial(_amberColor, roughness: 0.20f, metallic: 0.85f, emission: _goldColor, emissionEnergy: 0.35f);
    var brightGoldMat = GetMaterial(_goldColor, roughness: 0.18f, metallic: 0.90f, emission: _goldColor, emissionEnergy: 0.42f);
    var silverMat = GetMaterial(_silverColor, roughness: 0.26f, metallic: 0.82f);

    var tallShard = GetPyramidMesh(5, 0.052f, 0.19f);
    var smallShard = GetPyramidMesh(5, 0.038f, 0.13f);

    var holder = new Node3D { Position = new Vector3(0f, topY, 0f) };
    if (hasTroop) {
      // Tuck crystals neatly beside the back peak and front-right base away from the climbing ledge
      var s1 = CreateMesh(tallShard, brightGoldMat, new Vector3(0.24f, 0.11f, -0.18f));
      s1.RotationDegrees = new Vector3(-16f, 22f, -24f);
      holder.AddChild(s1);

      var s2 = CreateMesh(smallShard, goldMat, new Vector3(0.30f, 0.08f, -0.06f));
      s2.RotationDegrees = new Vector3(14f, -15f, -30f);
      holder.AddChild(s2);

      var s3 = CreateMesh(smallShard, silverMat, new Vector3(-0.30f, 0.08f, 0.02f));
      s3.RotationDegrees = new Vector3(12f, 25f, 24f);
      holder.AddChild(s3);
    } else {
      var s1 = CreateMesh(tallShard, brightGoldMat, new Vector3(0.22f, 0.12f, 0.14f));
      s1.RotationDegrees = new Vector3(18f, 22f, -22f);
      holder.AddChild(s1);

      var s2 = CreateMesh(smallShard, goldMat, new Vector3(0.28f, 0.08f, 0.22f));
      s2.RotationDegrees = new Vector3(22f, -12f, -30f);
      holder.AddChild(s2);

      var s3 = CreateMesh(tallShard, goldMat, new Vector3(-0.20f, 0.11f, 0.22f));
      s3.RotationDegrees = new Vector3(24f, -30f, 18f);
      holder.AddChild(s3);

      var s4 = CreateMesh(smallShard, silverMat, new Vector3(0.06f, 0.09f, 0.28f));
      s4.RotationDegrees = new Vector3(26f, 12f, -12f);
      holder.AddChild(s4);
    }

    parent.AddChild(holder);
  }

  private void AddFishProp(Node3D parent, float topY, uint hash) {
    var rippleMat = GetMaterial(
      new Color(0.88f, 0.97f, 1.0f, 0.72f),
      roughness: 0.2f,
      transparent: true,
      unshaded: true);
    var fishMat = GetMaterial(_fishColor, roughness: 0.22f, metallic: 0.32f);
    var finMat = GetMaterial(_fishFinColor, roughness: 0.26f, metallic: 0.25f);

    var group = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, (hash % 8) * 45f, 0f),
    };

    // Concentric white water ripple rings
    group.AddChild(CreateMesh(GetTorusMesh(0.21f, 0.245f, 6, 16), rippleMat, new Vector3(0f, 0.010f, 0f), castShadow: false));
    group.AddChild(CreateMesh(GetTorusMesh(0.11f, 0.135f, 6, 14), rippleMat, new Vector3(0f, 0.011f, 0f), castShadow: false));

    // Curved leaping fish body + tail fin
    var fishBody = new Node3D {
      Position = new Vector3(0f, 0.065f, 0f),
      RotationDegrees = new Vector3(-24f, 0f, 0f),
    };
    var body = CreateMesh(GetFacetedSphereMesh(0.072f, 6, 4), fishMat, Vector3.Zero);
    body.Scale = new Vector3(0.58f, 0.85f, 1.55f);
    fishBody.AddChild(body);
    var tail = CreateMesh(GetPyramidMesh(4, 0.055f, 0.095f), finMat, new Vector3(0f, -0.01f, -0.125f));
    tail.RotationDegrees = new Vector3(90f, 0f, 0f);
    tail.Scale = new Vector3(0.45f, 1.0f, 1.0f);
    fishBody.AddChild(tail);
    group.AddChild(fishBody);

    parent.AddChild(group);
  }

  private void AddFarm(Node3D parent, float topY) {
    var soilMat = GetMaterial(_darkEarthColor, roughness: 0.92f);
    var cropMat = GetMaterial(_wheatColor, roughness: 0.70f);
    var postMat = GetMaterial(_woodColor, roughness: 0.86f);
    // Keep farm flat and low (<= 0.08f) so standing units clear the crop rows cleanly at topY + 0.03f
    parent.AddChild(CreateMesh(GetBoxMesh(0.70f, 0.016f, 0.70f), soilMat, new Vector3(0f, topY + 0.008f, 0f), castShadow: false));
    var rowMesh = GetBoxMesh(0.58f, 0.016f, 0.105f);
    for (var i = -1; i <= 1; i++) {
      parent.AddChild(CreateMesh(rowMesh, cropMat, new Vector3(0f, topY + 0.021f, i * 0.20f), castShadow: false));
    }
    var post = GetBoxMesh(0.030f, 0.072f, 0.030f);
    foreach (var sx in new[] { -0.34f, 0.34f }) {
      foreach (var sz in new[] { -0.34f, 0.34f }) {
        parent.AddChild(CreateMesh(post, postMat, new Vector3(sx, topY + 0.036f, sz), castShadow: false));
      }
    }
  }

  private void AddMine(Node3D parent, float topY, bool hasTroop) {
    var timberMat = GetMaterial(_woodColor, roughness: 0.85f);
    var holeMat = GetMaterial(new Color(0.08f, 0.09f, 0.12f), roughness: 0.95f);
    var goldMat = GetMaterial(_goldColor, roughness: 0.22f, metallic: 0.85f);
    var railMat = GetMaterial(_silverColor, roughness: 0.35f, metallic: 0.75f);
    var mine = new Node3D {
      Position = hasTroop ? new Vector3(0.24f, topY, -0.14f) : new Vector3(0.14f, topY, 0.26f),
      Scale = hasTroop ? Vector3.One * 0.78f : Vector3.One,
    };
    mine.AddChild(CreateMesh(GetBoxMesh(0.24f, 0.20f, 0.065f), timberMat, new Vector3(0f, 0.10f, 0f)));
    mine.AddChild(CreateMesh(GetBoxMesh(0.13f, 0.14f, 0.08f), holeMat, new Vector3(0f, 0.07f, 0.018f)));
    mine.AddChild(CreateMesh(GetBoxMesh(0.018f, 0.016f, 0.16f), railMat, new Vector3(-0.042f, 0.012f, 0.10f), castShadow: false));
    mine.AddChild(CreateMesh(GetBoxMesh(0.018f, 0.016f, 0.16f), railMat, new Vector3(0.042f, 0.012f, 0.10f), castShadow: false));
    mine.AddChild(CreateMesh(GetFacetedSphereMesh(0.046f, 5, 3), goldMat, new Vector3(0.075f, 0.036f, 0.13f)));
    parent.AddChild(mine);
  }

  private void AddLumberHut(Node3D parent, float topY) {
    AddHouse(parent, new Vector3(0.02f, topY, 0f), 0.26f, 0.18f, new Color(0.66f, 0.46f, 0.26f), _darkWoodColor, 14f, hasDoor: true);
    var logMat = GetMaterial(_woodColor, roughness: 0.88f);
    var logMesh = GetFacetedCylinderMesh(6, 0.032f, 0.032f, 0.20f);
    var l1 = CreateMesh(logMesh, logMat, new Vector3(-0.19f, topY + 0.032f, 0.14f));
    l1.RotationDegrees = new Vector3(0f, 0f, 90f);
    parent.AddChild(l1);
    var l2 = CreateMesh(logMesh, logMat, new Vector3(-0.19f, topY + 0.078f, 0.14f));
    l2.RotationDegrees = new Vector3(0f, 0f, 90f);
    parent.AddChild(l2);
  }

  private void AddSanctuary(Node3D parent, float topY) {
    var stoneMat = GetMaterial(_stoneColor, roughness: 0.82f);
    var darkStoneMat = GetMaterial(_darkStoneColor, roughness: 0.88f);
    var emeraldMat = GetMaterial(
      _emeraldGlowColor,
      roughness: 0.20f,
      emission: _emeraldGlowColor,
      emissionEnergy: 1.35f,
      unshaded: true);
    var crystalMat = GetMaterial(
      _magentaOrbColor,
      roughness: 0.18f,
      emission: _magentaOrbColor,
      emissionEnergy: 1.55f,
      unshaded: true);

    var shrine = new Node3D { Position = new Vector3(0f, topY, 0f) };

    // Weathered low stone altar ring + glowing emerald rune floor accents
    shrine.AddChild(CreateMesh(GetFacetedCylinderMesh(8, 0.26f, 0.28f, 0.032f), darkStoneMat, new Vector3(0f, 0.016f, 0f), castShadow: false));
    shrine.AddChild(CreateMesh(GetTorusMesh(0.165f, 0.215f, 6, 16), stoneMat, new Vector3(0f, 0.042f, 0f)));
    shrine.AddChild(CreateMesh(GetTorusMesh(0.105f, 0.132f, 6, 16), emeraldMat, new Vector3(0f, 0.034f, 0f), castShadow: false));
    shrine.AddChild(CreateMesh(GetFacetedCylinderMesh(8, 0.068f, 0.076f, 0.042f), emeraldMat, new Vector3(0f, 0.036f, 0f), castShadow: false));

    // Four small runic pillars framing the stone ring
    var pillarMesh = GetBoxMesh(0.052f, 0.16f, 0.052f);
    var runeCapMesh = GetBoxMesh(0.056f, 0.022f, 0.056f);
    for (var i = 0; i < 4; i++) {
      var angle = (Mathf.Pi * 0.25f) + (i * Mathf.Pi * 0.5f);
      var px = Mathf.Cos(angle) * 0.19f;
      var pz = Mathf.Sin(angle) * 0.19f;
      shrine.AddChild(CreateMesh(pillarMesh, stoneMat, new Vector3(px, 0.095f, pz)));
      shrine.AddChild(CreateMesh(runeCapMesh, emeraldMat, new Vector3(px, 0.184f, pz), castShadow: false));
    }

    // Floating faceted magenta crystal above center
    var topShard = CreateMesh(GetPyramidMesh(4, 0.072f, 0.115f), crystalMat, new Vector3(0f, 0.275f, 0f), castShadow: false);
    shrine.AddChild(topShard);
    var bottomShard = CreateMesh(GetPyramidMesh(4, 0.072f, 0.095f), crystalMat, new Vector3(0f, 0.17f, 0f), castShadow: false);
    bottomShard.RotationDegrees = new Vector3(180f, 0f, 0f);
    shrine.AddChild(bottomShard);

    parent.AddChild(shrine);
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

  private void AddPort(Node3D parent, ClientGameState state, Vector2I pos, float topY) {
    // Orient shore-hugging pier toward adjacent land tile so open harbor basin stays clear for ships
    var rotY = 0f;
    if (GetPortLandDirection(state, pos) is { } landDir) {
      rotY = Mathf.RadToDeg(Mathf.Atan2(landDir.X, landDir.Y));
    }

    var dock = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, rotY, 0f),
    };

    var woodMat = GetMaterial(_plankColor, roughness: 0.82f);
    var darkWoodMat = GetMaterial(_darkWoodColor, roughness: 0.90f);
    var beamMat = GetMaterial(_woodColor, roughness: 0.85f);
    var lanternMat = GetMaterial(
      new Color(1.0f, 0.84f, 0.36f),
      roughness: 0.2f,
      emission: new Color(1.0f, 0.72f, 0.18f),
      emissionEnergy: 1.5f,
      unshaded: true);

    // Compact wooden pier hugged tightly to shore edge (+Z in [0.27, 0.50]) so ships never clip planks
    dock.AddChild(CreateMesh(GetBoxMesh(0.040f, 0.028f, 0.23f), beamMat, new Vector3(-0.14f, 0.018f, 0.385f), castShadow: false));
    dock.AddChild(CreateMesh(GetBoxMesh(0.040f, 0.028f, 0.23f), beamMat, new Vector3(0.14f, 0.018f, 0.385f), castShadow: false));

    var plank = GetBoxMesh(0.36f, 0.018f, 0.068f);
    for (var i = 0; i < 3; i++) {
      dock.AddChild(CreateMesh(plank, woodMat, new Vector3(0f, 0.034f, 0.305f + (i * 0.080f)), castShadow: false));
    }

    // Compact shore-edge pilings
    var post = GetFacetedCylinderMesh(6, 0.024f, 0.028f, 0.11f);
    dock.AddChild(CreateMesh(post, darkWoodMat, new Vector3(-0.15f, 0.020f, 0.295f)));
    dock.AddChild(CreateMesh(post, darkWoodMat, new Vector3(0.15f, 0.020f, 0.295f)));
    dock.AddChild(CreateMesh(post, darkWoodMat, new Vector3(-0.15f, 0.020f, 0.465f)));
    dock.AddChild(CreateMesh(post, darkWoodMat, new Vector3(0.15f, 0.020f, 0.465f)));

    // Harbor lantern mounted cleanly on the shore end of the pier
    var lanternPost = new Node3D { Position = new Vector3(0.22f, 0f, 0.44f) };
    lanternPost.AddChild(CreateMesh(GetFacetedCylinderMesh(6, 0.032f, 0.040f, 0.07f), darkWoodMat, new Vector3(0f, 0.018f, 0f)));
    lanternPost.AddChild(CreateMesh(GetFacetedCylinderMesh(5, 0.014f, 0.018f, 0.22f), darkWoodMat, new Vector3(0f, 0.145f, 0f)));
    lanternPost.AddChild(CreateMesh(GetFacetedSphereMesh(0.034f, 6, 3), lanternMat, new Vector3(0f, 0.275f, 0f), castShadow: false));
    dock.AddChild(lanternPost);

    parent.AddChild(dock);
  }

  private void AddWindmill(Node3D parent, float topY) {
    var towerMat = GetMaterial(_creamColor, roughness: 0.78f);
    var bladeMat = GetMaterial(_sailColor, roughness: 0.72f);
    var woodMat = GetMaterial(_woodColor, roughness: 0.84f);
    var roofMat = GetMaterial(new Color(0.80f, 0.34f, 0.22f), roughness: 0.66f);

    // Slim iconic windmill kept <= 0.42f total height
    parent.AddChild(CreateMesh(GetFrustumMesh(8, 0.085f, 0.145f, 0.32f), towerMat, new Vector3(0f, topY + 0.16f, 0f)));
    parent.AddChild(CreateMesh(GetPyramidMesh(8, 0.115f, 0.10f), roofMat, new Vector3(0f, topY + 0.37f, 0f)));

    var hub = new Node3D {
      Position = new Vector3(0f, topY + 0.27f, 0.115f),
      RotationDegrees = new Vector3(0f, 0f, 35f),
    };
    hub.AddChild(CreateMesh(GetBoxMesh(0.38f, 0.034f, 0.018f), woodMat, Vector3.Zero));
    hub.AddChild(CreateMesh(GetBoxMesh(0.034f, 0.38f, 0.018f), woodMat, Vector3.Zero));
    hub.AddChild(CreateMesh(GetBoxMesh(0.13f, 0.056f, 0.012f), bladeMat, new Vector3(0.12f, 0.022f, 0.008f)));
    hub.AddChild(CreateMesh(GetBoxMesh(0.13f, 0.056f, 0.012f), bladeMat, new Vector3(-0.12f, -0.022f, 0.008f)));
    hub.AddChild(CreateMesh(GetBoxMesh(0.056f, 0.13f, 0.012f), bladeMat, new Vector3(-0.022f, 0.12f, 0.008f)));
    hub.AddChild(CreateMesh(GetBoxMesh(0.056f, 0.13f, 0.012f), bladeMat, new Vector3(0.022f, -0.12f, 0.008f)));
    parent.AddChild(hub);
  }

  private void AddSawmill(Node3D parent, float topY) {
    AddHouse(parent, new Vector3(-0.02f, topY, 0f), 0.26f, 0.17f, new Color(0.68f, 0.48f, 0.28f), new Color(0.42f, 0.28f, 0.16f), 0f, hasDoor: true);
    var wheelMat = GetMaterial(_silverColor, roughness: 0.28f, metallic: 0.82f);
    var wheel = CreateMesh(GetFacetedCylinderMesh(10, 0.115f, 0.115f, 0.024f), wheelMat, new Vector3(0.16f, topY + 0.12f, 0f));
    wheel.RotationDegrees = new Vector3(0f, 0f, 90f);
    parent.AddChild(wheel);
  }

  private void AddForge(Node3D parent, float topY) {
    var stoneMat = GetMaterial(_slateColor, roughness: 0.84f);
    var emberMat = GetMaterial(_emberColor, roughness: 0.22f, emission: _emberColor, emissionEnergy: 1.55f, unshaded: true);
    parent.AddChild(CreateMesh(GetBoxMesh(0.32f, 0.19f, 0.28f), stoneMat, new Vector3(0f, topY + 0.095f, 0f)));
    parent.AddChild(CreateMesh(GetBoxMesh(0.105f, 0.28f, 0.105f), stoneMat, new Vector3(-0.09f, topY + 0.20f, -0.05f)));
    parent.AddChild(CreateMesh(GetBoxMesh(0.14f, 0.085f, 0.09f), emberMat, new Vector3(0.045f, topY + 0.07f, 0.12f), castShadow: false));
  }

  private void AddMarket(Node3D parent, float topY) {
    var woodMat = GetMaterial(_woodColor, roughness: 0.85f);
    var crateMat = GetMaterial(_plankColor, roughness: 0.84f);
    var crimsonMat = GetMaterial(_crimsonColor, roughness: 0.62f);
    var creamMat = GetMaterial(_creamColor, roughness: 0.68f);
    var goldMat = GetMaterial(_goldColor, roughness: 0.36f, metallic: 0.42f);

    var stall = new Node3D { Position = new Vector3(0f, topY, 0f) };
    // Wooden platform base + four corner timber posts
    stall.AddChild(CreateMesh(GetBoxMesh(0.46f, 0.032f, 0.36f), woodMat, new Vector3(0f, 0.016f, 0f)));
    var postMesh = GetBoxMesh(0.032f, 0.22f, 0.032f);
    foreach (var px in new[] { -0.19f, 0.19f }) {
      stall.AddChild(CreateMesh(postMesh, woodMat, new Vector3(px, 0.14f, -0.13f)));
      stall.AddChild(CreateMesh(GetBoxMesh(0.032f, 0.18f, 0.032f), woodMat, new Vector3(px, 0.12f, 0.13f)));
    }

    // Alternating bright crimson/cream & golden striped awning roof slanted forward
    var awning = new Node3D {
      Position = new Vector3(0f, 0.245f, 0f),
      RotationDegrees = new Vector3(14f, 0f, 0f),
    };
    var stripeMesh = GetBoxMesh(0.092f, 0.028f, 0.36f);
    Material[] stripeMats = [crimsonMat, creamMat, goldMat, creamMat, crimsonMat];
    for (var i = 0; i < 5; i++) {
      awning.AddChild(CreateMesh(stripeMesh, stripeMats[i], new Vector3(-0.184f + (i * 0.092f), 0f, 0f)));
    }
    stall.AddChild(awning);

    // Tiny trade crates and barrel tucked beneath the awning
    stall.AddChild(CreateMesh(GetBoxMesh(0.095f, 0.085f, 0.095f), crateMat, new Vector3(-0.11f, 0.074f, 0.02f)));
    stall.AddChild(CreateMesh(GetBoxMesh(0.075f, 0.068f, 0.075f), goldMat, new Vector3(0.02f, 0.066f, 0.05f)));
    stall.AddChild(CreateMesh(GetFacetedCylinderMesh(8, 0.042f, 0.046f, 0.095f), woodMat, new Vector3(0.12f, 0.078f, -0.02f)));

    parent.AddChild(stall);
  }

  private void AddTemple(Node3D parent, float topY, Color marbleColor) {
    var marbleMat = GetMaterial(marbleColor, roughness: 0.56f);
    var goldMat = GetMaterial(_goldColor, roughness: 0.22f, metallic: 0.84f, emission: _goldColor, emissionEnergy: 0.22f);
    parent.AddChild(CreateMesh(GetBoxMesh(0.46f, 0.06f, 0.46f), marbleMat, new Vector3(0f, topY + 0.03f, 0f)));
    parent.AddChild(CreateMesh(GetBoxMesh(0.32f, 0.10f, 0.32f), marbleMat, new Vector3(0f, topY + 0.11f, 0f)));
    var cap = CreateMesh(GetPyramidMesh(4, 0.18f, 0.18f), goldMat, new Vector3(0f, topY + 0.25f, 0f));
    cap.RotationDegrees = new Vector3(0f, 45f, 0f);
    parent.AddChild(cap);
  }

  private void AddRuinProp(Node3D parent, float topY, uint hash, bool hasTroop) {
    var stoneMat = GetMaterial(new Color(0.76f, 0.76f, 0.70f), roughness: 0.84f);
    var weatheredMat = GetMaterial(new Color(0.58f, 0.59f, 0.55f), roughness: 0.88f);
    var brazierMat = GetMaterial(
      new Color(1.0f, 0.80f, 0.22f),
      roughness: 0.20f,
      emission: new Color(1.0f, 0.74f, 0.18f),
      emissionEnergy: 1.45f,
      unshaded: true);

    var group = new Node3D {
      Position = hasTroop ? new Vector3(-0.16f, topY, -0.16f) : new Vector3(0f, topY, 0f),
      Scale = hasTroop ? Vector3.One * 0.80f : Vector3.One,
      RotationDegrees = new Vector3(0f, (hash % 2) * 90f, 0f),
    };

    // Cracked ancient base plinth
    group.AddChild(CreateMesh(GetBoxMesh(0.38f, 0.045f, 0.18f), weatheredMat, new Vector3(-0.02f, 0.0225f, 0f)));
    group.AddChild(CreateMesh(GetBoxMesh(0.14f, 0.032f, 0.12f), stoneMat, new Vector3(0.16f, 0.016f, 0.05f)));

    // Two fluted pillars + arch lintel across the top
    var pillarMesh = GetFacetedCylinderMesh(8, 0.044f, 0.052f, 0.25f);
    group.AddChild(CreateMesh(pillarMesh, stoneMat, new Vector3(-0.13f, 0.168f, 0f)));
    group.AddChild(CreateMesh(pillarMesh, stoneMat, new Vector3(0.13f, 0.168f, 0f)));
    group.AddChild(CreateMesh(GetBoxMesh(0.36f, 0.056f, 0.115f), stoneMat, new Vector3(0f, 0.305f, 0f)));
    group.AddChild(CreateMesh(GetBoxMesh(0.085f, 0.044f, 0.095f), weatheredMat, new Vector3(-0.105f, 0.265f, 0f)));
    group.AddChild(CreateMesh(GetBoxMesh(0.085f, 0.044f, 0.095f), weatheredMat, new Vector3(0.105f, 0.265f, 0f)));
    group.AddChild(CreateMesh(GetBoxMesh(0.22f, 0.038f, 0.095f), weatheredMat, new Vector3(-0.04f, 0.348f, 0f)));

    // Warm golden glowing brazier orb inside the arch
    group.AddChild(CreateMesh(GetFacetedCylinderMesh(6, 0.044f, 0.032f, 0.055f), weatheredMat, new Vector3(0f, 0.072f, 0f)));
    group.AddChild(CreateMesh(GetFacetedSphereMesh(0.056f, 6, 4), brazierMat, new Vector3(0f, 0.145f, 0f), castShadow: false));

    parent.AddChild(group);
  }

  private void AppendBorder(ClientGameState state, Vector2I pos, Vector3 tileOrigin, Tile tile) {
    var edgeLeft = !state.IsInside(pos + new Vector2I(-1, 0)) || state.Grid[pos + new Vector2I(-1, 0)].Owner != tile.Owner;
    var edgeRight = !state.IsInside(pos + new Vector2I(1, 0)) || state.Grid[pos + new Vector2I(1, 0)].Owner != tile.Owner;
    var edgeBack = !state.IsInside(pos + new Vector2I(0, -1)) || state.Grid[pos + new Vector2I(0, -1)].Owner != tile.Owner;
    var edgeFront = !state.IsInside(pos + new Vector2I(0, 1)) || state.Grid[pos + new Vector2I(0, 1)].Owner != tile.Owner;

    if (!edgeLeft && !edgeRight && !edgeBack && !edgeFront) return;

    var color = TechCatalog.PlayerColor((uint)tile.Owner);
    var basePos = tileOrigin + new Vector3(0f, TileTopY(tile.Kind) + 0.016f, 0f);
    var horizKey = EnsureBoxMesh(BORDER_EDGE * 2f, BORDER_HEIGHT, BORDER_THICKNESS);
    var vertKey = EnsureBoxMesh(BORDER_THICKNESS, BORDER_HEIGHT, BORDER_EDGE * 2f);
    var cornerKey = EnsureFrustumMesh(8, BORDER_THICKNESS * 0.56f, BORDER_THICKNESS * 0.56f, BORDER_HEIGHT + 0.004f);

    if (edgeRight) {
      AddBatchInstance(
        vertKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(BORDER_EDGE, 0f, 0f)),
        color);
    }
    if (edgeLeft) {
      AddBatchInstance(
        vertKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(-BORDER_EDGE, 0f, 0f)),
        color);
    }
    if (edgeFront) {
      AddBatchInstance(
        horizKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(0f, 0f, BORDER_EDGE)),
        color);
    }
    if (edgeBack) {
      AddBatchInstance(
        horizKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(0f, 0f, -BORDER_EDGE)),
        color);
    }

    // Rounded corner posts at every corner adjacent to a drawn border edge
    if (edgeLeft || edgeBack) {
      AddBatchInstance(
        cornerKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(-BORDER_EDGE, 0f, -BORDER_EDGE)),
        color);
    }
    if (edgeRight || edgeBack) {
      AddBatchInstance(
        cornerKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(BORDER_EDGE, 0f, -BORDER_EDGE)),
        color);
    }
    if (edgeLeft || edgeFront) {
      AddBatchInstance(
        cornerKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(-BORDER_EDGE, 0f, BORDER_EDGE)),
        color);
    }
    if (edgeRight || edgeFront) {
      AddBatchInstance(
        cornerKey,
        BatchMaterialKind.BorderUnshaded,
        castShadow: false,
        new Transform3D(Basis.Identity, basePos + new Vector3(BORDER_EDGE, 0f, BORDER_EDGE)),
        color);
    }
  }

  private static bool IsTroopExhausted(ClientGameState state, Vector2I pos, TroopData troop) =>
    troop.Player == state.MyPlayerId && state.IsMyTurn && !state.CanUnitAct(pos);

  private void BuildTroopNode(
    ClientGameState state,
    Vector2I pos,
    TroopData troop,
    bool exhausted,
    Vector3 worldPos,
    TroopVisualKey visualKey) {
    var baseColor = TechCatalog.PlayerColor(troop.Player);
    var teamColor = exhausted
      ? baseColor.Lerp(new Color(0.38f, 0.41f, 0.46f), 0.48f).Darkened(0.22f)
      : baseColor;
    var skin = exhausted ? _skinColor.Darkened(0.24f) : _skinColor;
    var metal = exhausted ? _silverColor.Darkened(0.28f) : _silverColor;
    var wood = exhausted ? _woodColor.Darkened(0.24f) : _woodColor;

    var node = new Node3D {
      Name = $"U_{pos.X}_{pos.Y}",
      Position = worldPos,
    };

    var model = new Node3D {
      RotationDegrees = new Vector3(0f, 45f, 0f),
    };

    // High-contrast team-colored pedestal base with dark charcoal outline rim
    model.AddChild(CreateMesh(
      GetFacetedCylinderMesh(16, 0.195f, 0.195f, 0.020f),
      GetMaterial(_outlineColor, roughness: 0.55f),
      new Vector3(0f, 0.010f, 0f),
      castShadow: false));
    model.AddChild(CreateMesh(
      GetFacetedCylinderMesh(16, 0.168f, 0.168f, 0.028f),
      GetMaterial(teamColor, roughness: 0.42f, metallic: 0.12f),
      new Vector3(0f, 0.014f, 0f),
      castShadow: false));

    if (!exhausted) {
      var highlightColor = teamColor.Lightened(0.42f);
      model.AddChild(CreateMesh(
        GetTorusMesh(0.154f, 0.172f, 6, 18),
        GetMaterial(highlightColor, roughness: 0.30f, emission: highlightColor, emissionEnergy: 0.26f),
        new Vector3(0f, 0.027f, 0f),
        castShadow: false));
    }

    BuildTroopSilhouette(model, troop.Type, teamColor, skin, metal, wood);
    node.AddChild(model);

    var hpText = troop.Veteran ? $"★{troop.Hp}" : $"{troop.Hp}";
    var hpColor = exhausted
      ? new Color(0.70f, 0.74f, 0.80f, 0.88f)
      : troop.Veteran
        ? new Color(1.0f, 0.92f, 0.42f)
        : Colors.White;
    var unitTopY = GetUnitTopY(troop.Type);
    var hpLabel = AcquireUnitBadge(hpText, hpColor);
    hpLabel.Position = new Vector3(0.03f, unitTopY + 0.18f, 0.03f);
    node.AddChild(hpLabel);

    _troopsRoot.AddChild(node);
    _troopNodes[pos] = node;
    _troopLabels[pos] = hpLabel;
    _troopVisualKeys[pos] = visualKey;
  }

  private void BuildTroopSilhouette(
    Node3D model,
    TroopType type,
    Color teamColor,
    Color skin,
    Color metal,
    Color wood) {
    var teamMat = GetMaterial(teamColor, roughness: 0.48f, metallic: 0.10f);
    var skinMat = GetMaterial(skin, roughness: 0.72f);
    var metalMat = GetMaterial(metal, roughness: 0.26f, metallic: 0.82f);
    var woodMat = GetMaterial(wood, roughness: 0.82f);

    switch (type) {
      case TroopType.Warrior:
        AddHumanoid(model, teamMat, skinMat, 1.0f);
        // Broadsword
        model.AddChild(CreateMesh(GetBoxMesh(0.036f, 0.32f, 0.062f), metalMat, new Vector3(0.18f, 0.35f, 0.08f)));
        model.AddChild(CreateMesh(GetBoxMesh(0.11f, 0.03f, 0.045f), GetMaterial(_goldColor, roughness: 0.3f, metallic: 0.8f), new Vector3(0.18f, 0.21f, 0.08f)));
        // Round bossed shield
        var shield = CreateMesh(GetFacetedCylinderMesh(10, 0.125f, 0.125f, 0.036f), teamMat, new Vector3(-0.16f, 0.25f, 0.12f));
        shield.RotationDegrees = new Vector3(90f, 0f, 0f);
        model.AddChild(shield);
        model.AddChild(CreateMesh(GetFacetedSphereMesh(0.042f, 6, 3), metalMat, new Vector3(-0.16f, 0.25f, 0.145f)));
        break;

      case TroopType.Archer: {
        AddHumanoid(model, teamMat, skinMat, 0.96f);
        var bowGroup = new Node3D { Position = new Vector3(0.16f, 0.29f, 0.13f) };
        var topLimb = CreateMesh(GetBoxMesh(0.030f, 0.19f, 0.030f), woodMat, new Vector3(0f, 0.082f, -0.025f));
        topLimb.RotationDegrees = new Vector3(24f, 0f, 0f);
        bowGroup.AddChild(topLimb);
        var bottomLimb = CreateMesh(GetBoxMesh(0.030f, 0.19f, 0.030f), woodMat, new Vector3(0f, -0.082f, -0.025f));
        bottomLimb.RotationDegrees = new Vector3(-24f, 0f, 0f);
        bowGroup.AddChild(bottomLimb);
        bowGroup.AddChild(CreateMesh(GetBoxMesh(0.012f, 0.31f, 0.012f), metalMat, new Vector3(0f, 0f, -0.068f), castShadow: false));
        model.AddChild(bowGroup);
        // Back quiver + arrow feathers
        model.AddChild(CreateMesh(GetFacetedCylinderMesh(5, 0.034f, 0.030f, 0.25f), woodMat, new Vector3(-0.08f, 0.34f, -0.11f)));
        model.AddChild(CreateMesh(GetPyramidMesh(4, 0.028f, 0.06f), GetMaterial(_creamColor, roughness: 0.7f), new Vector3(-0.08f, 0.48f, -0.11f)));
        break;
      }

      case TroopType.Defender:
        AddHumanoid(model, teamMat, skinMat, 1.05f);
        // Crested helm
        model.AddChild(CreateMesh(GetBoxMesh(0.055f, 0.10f, 0.20f), metalMat, new Vector3(0f, 0.54f, 0f)));
        // Big kite shield
        model.AddChild(CreateMesh(GetBoxMesh(0.26f, 0.30f, 0.055f), teamMat, new Vector3(-0.02f, 0.27f, 0.18f)));
        var shieldTip = CreateMesh(GetPyramidMesh(4, 0.15f, 0.13f), teamMat, new Vector3(-0.02f, 0.085f, 0.18f));
        shieldTip.RotationDegrees = new Vector3(180f, 45f, 0f);
        model.AddChild(shieldTip);
        model.AddChild(CreateMesh(GetBoxMesh(0.11f, 0.11f, 0.065f), metalMat, new Vector3(-0.02f, 0.28f, 0.19f)));
        // Upright spear
        model.AddChild(CreateMesh(GetFacetedCylinderMesh(5, 0.016f, 0.018f, 0.58f), woodMat, new Vector3(0.20f, 0.32f, 0.05f)));
        model.AddChild(CreateMesh(GetPyramidMesh(4, 0.036f, 0.12f), metalMat, new Vector3(0.20f, 0.65f, 0.05f)));
        break;

      case TroopType.Rider:
        AddMount(model, new Color(0.58f, 0.38f, 0.21f), teamMat, skinMat, isKnight: false);
        break;

      case TroopType.Knight:
        AddMount(model, new Color(0.92f, 0.92f, 0.96f), teamMat, metalMat, isKnight: true);
        break;

      case TroopType.Swordsman:
        AddHumanoid(model, teamMat, metalMat, 1.08f);
        // Armored shoulders
        model.AddChild(CreateMesh(GetFacetedSphereMesh(0.082f, 6, 4), metalMat, new Vector3(-0.15f, 0.34f, 0f)));
        model.AddChild(CreateMesh(GetFacetedSphereMesh(0.082f, 6, 4), metalMat, new Vector3(0.15f, 0.34f, 0f)));
        // Broad greatsword
        model.AddChild(CreateMesh(GetBoxMesh(0.052f, 0.48f, 0.088f), metalMat, new Vector3(0.21f, 0.43f, 0.10f)));
        model.AddChild(CreateMesh(GetBoxMesh(0.18f, 0.042f, 0.052f), GetMaterial(_goldColor, roughness: 0.28f, metallic: 0.82f), new Vector3(0.21f, 0.23f, 0.10f)));
        break;

      case TroopType.Catapult:
        model.AddChild(CreateMesh(GetBoxMesh(0.26f, 0.085f, 0.34f), woodMat, new Vector3(0f, 0.115f, 0f)));
        var wheel = GetFacetedCylinderMesh(8, 0.078f, 0.078f, 0.042f);
        foreach (var wx in new[] { -0.145f, 0.145f }) {
          foreach (var wz in new[] { -0.11f, 0.11f }) {
            var w = CreateMesh(wheel, GetMaterial(_darkWoodColor, roughness: 0.9f), new Vector3(wx, 0.080f, wz));
            w.RotationDegrees = new Vector3(0f, 0f, 90f);
            model.AddChild(w);
          }
        }
        var arm = CreateMesh(GetBoxMesh(0.060f, 0.34f, 0.052f), teamMat, new Vector3(0f, 0.28f, -0.03f));
        arm.RotationDegrees = new Vector3(-32f, 0f, 0f);
        model.AddChild(arm);
        model.AddChild(CreateMesh(GetFacetedSphereMesh(0.078f, 6, 4), GetMaterial(_stoneColor, roughness: 0.84f), new Vector3(0f, 0.41f, -0.14f)));
        break;

      case TroopType.MindBender:
        model.AddChild(CreateMesh(GetFrustumMesh(7, 0.075f, 0.195f, 0.43f), teamMat, new Vector3(0f, 0.23f, 0f)));
        model.AddChild(CreateMesh(GetFacetedSphereMesh(0.11f, 7, 5), skinMat, new Vector3(0f, 0.48f, 0f)));
        model.AddChild(CreateMesh(GetPyramidMesh(6, 0.13f, 0.14f), teamMat, new Vector3(0f, 0.56f, 0f)));
        // Floating glowing magenta orb
        var magentaMat = GetMaterial(_magentaOrbColor, roughness: 0.18f, emission: _magentaOrbColor, emissionEnergy: 1.75f, unshaded: true);
        model.AddChild(CreateMesh(GetFacetedSphereMesh(0.082f, 7, 5), magentaMat, new Vector3(0f, 0.67f, 0.13f), castShadow: false));
        break;

      case TroopType.Cloak:
      case TroopType.Dagger: {
        var darkMat = GetMaterial(teamColor.Darkened(0.56f), roughness: 0.84f);
        model.AddChild(CreateMesh(GetFrustumMesh(6, 0.07f, 0.19f, 0.39f), darkMat, new Vector3(0f, 0.21f, 0f)));
        model.AddChild(CreateMesh(GetPyramidMesh(6, 0.13f, 0.21f), darkMat, new Vector3(0f, 0.47f, 0f)));
        // Twin glinting daggers
        model.AddChild(CreateMesh(GetBoxMesh(0.026f, 0.20f, 0.048f), metalMat, new Vector3(0.16f, 0.26f, 0.10f)));
        model.AddChild(CreateMesh(GetBoxMesh(0.026f, 0.20f, 0.048f), metalMat, new Vector3(-0.16f, 0.26f, 0.10f)));
        break;
      }

      case TroopType.Giant:
        AddHumanoid(model, teamMat, skinMat, 1.32f);
        model.AddChild(CreateMesh(GetBoxMesh(0.112f, 0.52f, 0.112f), woodMat, new Vector3(0.24f, 0.44f, 0.10f)));
        model.AddChild(CreateMesh(GetBoxMesh(0.130f, 0.050f, 0.130f), metalMat, new Vector3(0.24f, 0.61f, 0.10f)));
        break;

      case TroopType.Raft:
        AddBoat(model, woodMat, teamMat, 0.78f, hasSail: false, hasRam: false, hasCannons: false);
        break;
      case TroopType.Scout:
      case TroopType.Dinghy:
        AddBoat(model, woodMat, teamMat, 0.88f, hasSail: true, hasRam: false, hasCannons: false);
        break;
      case TroopType.Rammer:
        AddBoat(model, woodMat, teamMat, 0.94f, hasSail: true, hasRam: true, hasCannons: false);
        break;
      case TroopType.Bomber:
        AddBoat(model, GetMaterial(_darkWoodColor, roughness: 0.82f), teamMat, 1.02f, hasSail: true, hasRam: false, hasCannons: true);
        break;
      case TroopType.Juggernaut:
        AddBoat(model, metalMat, teamMat, 1.12f, hasSail: true, hasRam: true, hasCannons: true);
        break;
      case TroopType.Pirate:
        AddBoat(model, GetMaterial(_darkWoodColor, roughness: 0.86f), GetMaterial(new Color(0.18f, 0.18f, 0.22f), roughness: 0.80f), 0.92f, hasSail: true, hasRam: false, hasCannons: false);
        break;

      default:
        AddHumanoid(model, teamMat, skinMat, 1.0f);
        break;
    }
  }

  private void AddHumanoid(Node3D model, StandardMaterial3D teamMat, StandardMaterial3D headMat, float scale) {
    var body = new Node3D { Scale = Vector3.One * scale };
    var trimMat = GetMaterial(_outlineColor, roughness: 0.72f);
    // Tapered tunic torso + dark belt trim + rounded head + iconic tribe helmet
    body.AddChild(CreateMesh(GetFrustumMesh(7, 0.105f, 0.15f, 0.30f), teamMat, new Vector3(0f, 0.19f, 0f)));
    body.AddChild(CreateMesh(GetFacetedCylinderMesh(7, 0.138f, 0.142f, 0.042f), trimMat, new Vector3(0f, 0.135f, 0f)));
    body.AddChild(CreateMesh(GetFacetedSphereMesh(0.118f, 7, 5), headMat, new Vector3(0f, 0.42f, 0f)));
    body.AddChild(CreateMesh(GetFrustumMesh(7, 0.095f, 0.134f, 0.088f), teamMat, new Vector3(0f, 0.50f, 0f)));
    model.AddChild(body);
  }

  private void AddMount(
    Node3D model,
    Color horseColor,
    StandardMaterial3D teamMat,
    StandardMaterial3D gearMat,
    bool isKnight) {
    var horseMat = GetMaterial(horseColor, roughness: 0.76f);
    var legMesh = GetBoxMesh(0.040f, 0.15f, 0.040f);
    model.AddChild(CreateMesh(GetBoxMesh(0.16f, 0.145f, 0.30f), horseMat, new Vector3(0f, 0.205f, 0f)));
    model.AddChild(CreateMesh(GetBoxMesh(0.105f, 0.155f, 0.11f), horseMat, new Vector3(0f, 0.315f, 0.13f)));
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(-0.054f, 0.090f, 0.10f)));
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(0.054f, 0.090f, 0.10f)));
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(-0.054f, 0.090f, -0.10f)));
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(0.054f, 0.090f, -0.10f)));

    // Rider
    model.AddChild(CreateMesh(GetFrustumMesh(6, 0.074f, 0.100f, 0.22f), teamMat, new Vector3(0f, 0.375f, -0.02f)));
    model.AddChild(CreateMesh(GetFacetedSphereMesh(0.088f, 6, 4), gearMat, new Vector3(0f, 0.53f, -0.02f)));
    if (isKnight) {
      model.AddChild(CreateMesh(GetBoxMesh(0.038f, 0.11f, 0.12f), teamMat, new Vector3(0f, 0.615f, -0.03f)));
    }

    // Angled lance kept compact so it never pokes into adjacent walls or keeps
    var lance = CreateMesh(GetPyramidMesh(5, 0.024f, isKnight ? 0.48f : 0.38f), gearMat, new Vector3(0.12f, 0.38f, 0.14f));
    lance.RotationDegrees = new Vector3(68f, 0f, 0f);
    model.AddChild(lance);
  }

  private void AddBoat(
    Node3D model,
    StandardMaterial3D hullMat,
    StandardMaterial3D teamMat,
    float scale,
    bool hasSail,
    bool hasRam,
    bool hasCannons) {
    var boat = new Node3D { Scale = Vector3.One * scale };

    // Faceted tapered wooden boat hull seated cleanly onto pedestal with zero hover gap
    boat.AddChild(CreateMesh(GetBoatHullMesh(0.30f, 0.135f, 0.52f), hullMat, new Vector3(0f, 0.024f, 0f)));
    boat.AddChild(CreateMesh(GetBoxMesh(0.22f, 0.044f, 0.32f), teamMat, new Vector3(0f, 0.15f, -0.02f)));

    if (hasSail) {
      var mastMat = GetMaterial(_darkWoodColor, roughness: 0.85f);
      boat.AddChild(CreateMesh(GetFacetedCylinderMesh(5, 0.020f, 0.026f, 0.54f), mastMat, new Vector3(0f, 0.40f, -0.04f)));
      // Billowing white sail + bold player-colored stripe + masthead pennant
      boat.AddChild(CreateMesh(GetCurvedSailMesh(0.34f, 0.30f, 0.072f), GetMaterial(_sailColor, roughness: 0.70f), new Vector3(0f, 0.43f, 0.01f)));
      boat.AddChild(CreateMesh(GetBoxMesh(0.344f, 0.068f, 0.095f), teamMat, new Vector3(0f, 0.44f, 0.048f), castShadow: false));
      boat.AddChild(CreateMesh(GetBoxMesh(0.16f, 0.06f, 0.016f), teamMat, new Vector3(0.08f, 0.65f, -0.04f), castShadow: false));
    } else {
      // Raft little team flag
      boat.AddChild(CreateMesh(GetFacetedCylinderMesh(5, 0.015f, 0.018f, 0.24f), hullMat, new Vector3(0f, 0.26f, -0.06f)));
      boat.AddChild(CreateMesh(GetBoxMesh(0.14f, 0.075f, 0.014f), teamMat, new Vector3(0.07f, 0.34f, -0.06f), castShadow: false));
    }

    if (hasRam) {
      var ram = CreateMesh(GetPyramidMesh(4, 0.072f, 0.22f), GetMaterial(_silverColor, roughness: 0.28f, metallic: 0.86f), new Vector3(0f, 0.11f, 0.36f));
      ram.RotationDegrees = new Vector3(90f, 0f, 0f);
      boat.AddChild(ram);
    }

    if (hasCannons) {
      var cannonMat = GetMaterial(_slateColor, roughness: 0.36f, metallic: 0.78f);
      var cannon = GetFacetedCylinderMesh(6, 0.036f, 0.042f, 0.18f);
      var c1 = CreateMesh(cannon, cannonMat, new Vector3(-0.18f, 0.17f, 0.05f));
      c1.RotationDegrees = new Vector3(0f, 0f, 90f);
      boat.AddChild(c1);
      var c2 = CreateMesh(cannon, cannonMat, new Vector3(0.18f, 0.17f, 0.05f));
      c2.RotationDegrees = new Vector3(0f, 0f, 90f);
      boat.AddChild(c2);
    }

    model.AddChild(boat);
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
  }

  private void ReleaseAllCityLabels() {
    foreach (var label in _cityLabels.Values) {
      ReleaseLabel(label);
    }
    _cityLabels.Clear();
  }

  private void ReleaseTroopLabel(Vector2I pos) {
    if (_troopLabels.Remove(pos, out var label)) {
      ReleaseLabel(label);
    }
  }

  private void ReleaseAllTroopLabels() {
    foreach (var label in _troopLabels.Values) {
      ReleaseLabel(label);
    }
    _troopLabels.Clear();
  }

  private void RemoveTroopNode(Vector2I pos) {
    ReleaseTroopLabel(pos);
    _troopVisualKeys.Remove(pos);
    if (_troopNodes.Remove(pos, out var existing) && IsInstanceValid(existing)) {
      existing.GetParent()?.RemoveChild(existing);
      existing.QueueFree();
    }
  }

  private Label3D AcquireCityBadge(string text, Color color) =>
    AcquireLabel(text, color, pixelSize: 0.0032f, noDepthTest: false, renderPriority: 4);

  private Label3D AcquireUnitBadge(string text, Color color) =>
    AcquireLabel(text, color, pixelSize: 0.0038f, noDepthTest: false, renderPriority: 8);

  private static float GetUnitTopY(TroopType type) => type switch {
    TroopType.Warrior or TroopType.Archer or TroopType.Cloak or TroopType.Dagger => 0.56f,
    TroopType.Defender => 0.66f,
    TroopType.Swordsman => 0.62f,
    TroopType.Rider => 0.64f,
    TroopType.Knight => 0.70f,
    TroopType.MindBender => 0.74f,
    TroopType.Catapult => 0.59f,
    TroopType.Giant => 0.90f,
    TroopType.Raft => 0.38f,
    TroopType.Scout or TroopType.Dinghy or TroopType.Rammer or TroopType.Pirate => 0.64f,
    TroopType.Bomber => 0.70f,
    TroopType.Juggernaut => 0.76f,
    _ => 0.58f,
  };

  internal bool TryGetTileSurfaceY(Vector2I pos, out float topY) {
    if (_lastState != null && _lastState.IsInside(pos)) {
      topY = TileTopY(_lastState.Grid[pos].Kind);
      return true;
    }
    topY = LAND_TOP_Y;
    return false;
  }

  private static bool IsNavalUnit(TroopType type) => type is
    TroopType.Raft or
    TroopType.Scout or
    TroopType.Rammer or
    TroopType.Bomber or
    TroopType.Juggernaut or
    TroopType.Dinghy or
    TroopType.Pirate;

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
        var waterBuilding = tile.GetTileBuilding<WaterTileBuilding>();
        if (waterBuilding == WaterTileBuilding.Port && GetPortLandDirection(state, pos) is { } landDir) {
          return new Vector3(x - (landDir.X * 0.14f), topY, z - (landDir.Y * 0.14f));
        }
        if (waterBuilding == WaterTileBuilding.Temple || tile.Ruin) {
          return new Vector3(x + 0.12f, topY, z + 0.14f);
        }
        return new Vector3(x, topY, z);
      }

      case TileKind.Ocean:
        if (IsOceanTemple(tile) || tile.Ruin) {
          return new Vector3(x + 0.12f, topY, z + 0.14f);
        }
        return new Vector3(x, topY, z);

      case TileKind.Field when tile.GetTileBuilding<FieldTileBuilding>() == FieldTileBuilding.Farm:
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

  private static void ReplaceNode(Dictionary<uint, Node3D> map, uint index) {
    if (map.Remove(index, out var existing) && IsInstanceValid(existing)) {
      existing.GetParent()?.RemoveChild(existing);
      existing.QueueFree();
    }
  }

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

  // Faceted flat-shaded geometry helpers for crisp Polytopia low-poly lighting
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
      },
      BatchMaterialKind.OpaqueSatin => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.56f,
        Metallic = 0.08f,
      },
      BatchMaterialKind.WaterSurface => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.18f,
        Metallic = 0.08f,
      },
      BatchMaterialKind.TransparentUnshaded => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.30f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      },
      BatchMaterialKind.CloudMatte => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.90f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      },
      BatchMaterialKind.BorderUnshaded => new StandardMaterial3D {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        AlbedoColor = Colors.White,
        Roughness = 0.34f,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      },
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Invalid batch material kind."),
    };

    _batchMaterials[kind] = mat;
    return mat;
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

  private Mesh GetFrustumMesh(int sides, float topRadius, float bottomRadius, float height) =>
    _meshes[EnsureFrustumMesh(sides, topRadius, bottomRadius, height)];

  private Mesh GetFacetedCylinderMesh(int sides, float topRadius, float bottomRadius, float height) =>
    GetFrustumMesh(sides, topRadius, bottomRadius, height);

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

  private Mesh GetBoatHullMesh(float width, float height, float length) {
    var key = new MeshKey(MeshKind.BoatHull, Quantize(width), Quantize(height), Quantize(length), 0);
    if (_meshes.TryGetValue(key, out var cached)) return cached;

    var hw = width * 0.5f;
    var bw = width * 0.34f;
    var hl = length * 0.5f;
    var sternZ = -hl;
    var midBackZ = -hl * 0.45f;
    var midFrontZ = hl * 0.42f;
    var bowZ = hl * 1.15f;

    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);

    // Top deck outline
    var tSternL = new Vector3(-bw, height, sternZ);
    var tSternR = new Vector3(bw, height, sternZ);
    var tMidBL = new Vector3(-hw, height, midBackZ);
    var tMidBR = new Vector3(hw, height, midBackZ);
    var tMidFL = new Vector3(-hw, height, midFrontZ);
    var tMidFR = new Vector3(hw, height, midFrontZ);
    var tBow = new Vector3(0f, height + 0.04f, bowZ);

    // Bottom keel outline
    var bSternL = new Vector3(-bw * 0.72f, 0f, sternZ + 0.05f);
    var bSternR = new Vector3(bw * 0.72f, 0f, sternZ + 0.05f);
    var bMidBL = new Vector3(-hw * 0.68f, 0f, midBackZ);
    var bMidBR = new Vector3(hw * 0.68f, 0f, midBackZ);
    var bMidFL = new Vector3(-hw * 0.68f, 0f, midFrontZ);
    var bMidFR = new Vector3(hw * 0.68f, 0f, midFrontZ);
    var bBow = new Vector3(0f, 0.02f, bowZ * 0.86f);

    // Deck
    AddFlatTri(st, tSternL, tMidBL, tMidBR, Vector3.Up);
    AddFlatTri(st, tSternL, tMidBR, tSternR, Vector3.Up);
    AddFlatTri(st, tMidBL, tMidFL, tMidFR, Vector3.Up);
    AddFlatTri(st, tMidBL, tMidFR, tMidBR, Vector3.Up);
    AddFlatTri(st, tMidFL, tBow, tMidFR, Vector3.Up);

    // Hull sides + stern (-Z = Vector3.Forward) + bow (+Z = Vector3.Back)
    AddFlatTri(st, tSternL, bSternL, bSternR, Vector3.Forward);
    AddFlatTri(st, tSternL, bSternR, tSternR, Vector3.Forward);

    AddFlatTri(st, tMidBL, bMidBL, bSternL, Vector3.Left);
    AddFlatTri(st, tMidBL, bSternL, tSternL, Vector3.Left);
    AddFlatTri(st, tMidFL, bMidFL, bMidBL, Vector3.Left);
    AddFlatTri(st, tMidFL, bMidBL, tMidBL, Vector3.Left);
    AddFlatTri(st, tBow, bBow, bMidFL, new Vector3(-1f, 0f, 0.8f));
    AddFlatTri(st, tBow, bMidFL, tMidFL, new Vector3(-1f, 0f, 0.8f));

    AddFlatTri(st, tSternR, bSternR, bMidBR, Vector3.Right);
    AddFlatTri(st, tSternR, bMidBR, tMidBR, Vector3.Right);
    AddFlatTri(st, tMidBR, bMidBR, bMidFR, Vector3.Right);
    AddFlatTri(st, tMidBR, bMidFR, tMidFR, Vector3.Right);
    AddFlatTri(st, tMidFR, bMidFR, bBow, new Vector3(1f, 0f, 0.8f));
    AddFlatTri(st, tMidFR, bBow, tBow, new Vector3(1f, 0f, 0.8f));

    var mesh = st.Commit();
    _meshes[key] = mesh;
    return mesh;
  }

  private Mesh GetCurvedSailMesh(float width, float height, float billow) {
    var key = new MeshKey(MeshKind.CurvedSail, Quantize(width), Quantize(height), Quantize(billow), 0);
    if (_meshes.TryGetValue(key, out var cached)) return cached;

    var hw = width * 0.5f;
    var hh = height * 0.5f;
    var thick = 0.018f;
    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);

    const int rows = 3;
    for (var r = 0; r < rows; r++) {
      var t0 = (float)r / rows;
      var t1 = (float)(r + 1) / rows;
      var y0 = Mathf.Lerp(-hh, hh, t0);
      var y1 = Mathf.Lerp(-hh, hh, t1);
      var z0 = Mathf.Sin(t0 * Mathf.Pi) * billow;
      var z1 = Mathf.Sin(t1 * Mathf.Pi) * billow;

      // Front face (+Z side = Vector3.Back in Godot)
      var fl0 = new Vector3(-hw, y0, z0);
      var fr0 = new Vector3(hw, y0, z0);
      var fl1 = new Vector3(-hw, y1, z1);
      var fr1 = new Vector3(hw, y1, z1);
      AddFlatTri(st, fl0, fr0, fr1, Vector3.Back);
      AddFlatTri(st, fl0, fr1, fl1, Vector3.Back);

      // Back face (-Z side = Vector3.Forward in Godot) so sail renders solidly from every angle
      var bl0 = new Vector3(-hw, y0, z0 - thick);
      var br0 = new Vector3(hw, y0, z0 - thick);
      var bl1 = new Vector3(-hw, y1, z1 - thick);
      var br1 = new Vector3(hw, y1, z1 - thick);
      AddFlatTri(st, br0, bl0, bl1, Vector3.Forward);
      AddFlatTri(st, br0, bl1, br1, Vector3.Forward);
    }

    var mesh = st.Commit();
    _meshes[key] = mesh;
    return mesh;
  }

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

  private Mesh GetTorusMesh(float innerRadius, float outerRadius, int ringSegments, int rings) {
    var key = new MeshKey(MeshKind.Torus, Quantize(innerRadius), Quantize(outerRadius), ringSegments, rings);
    if (_meshes.TryGetValue(key, out var cached)) return cached;
    var mesh = new TorusMesh {
      InnerRadius = innerRadius,
      OuterRadius = outerRadius,
      RingSegments = ringSegments,
      Rings = rings,
    };
    _meshes[key] = mesh;
    return mesh;
  }
}
