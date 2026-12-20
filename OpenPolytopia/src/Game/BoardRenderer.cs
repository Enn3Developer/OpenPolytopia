namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Procedural low-poly 3D isometric board renderer with caching, highlights, and animations.</summary>
public partial class BoardRenderer : Node3D {
  public const float TILE_SIZE = 1.0f;

  private const float LAND_TOP_Y = 0.25f;
  private const float WATER_TOP_Y = 0.08f;
  private const float OCEAN_TOP_Y = 0.02f;
  private const float MOUNTAIN_TROOP_Y = 0.44f;

  private readonly record struct MaterialKey(
    uint AlbedoRgba,
    int RoughnessQ,
    int MetallicQ,
    uint EmissionRgba,
    int EmissionEnergyQ,
    bool Transparent,
    bool Unshaded);

  private readonly Dictionary<MaterialKey, StandardMaterial3D> _materials = [];
  private readonly Dictionary<string, Mesh> _meshes = [];
  private readonly Dictionary<uint, Node3D> _tileNodes = [];
  private readonly Dictionary<uint, Node3D> _borderNodes = [];
  private readonly Dictionary<Vector2I, Node3D> _troopNodes = [];
  private readonly List<Node3D> _pulsingAttackMarkers = [];
  private readonly HashSet<uint> _refreshScratch = [];

  private Node3D _boardBaseRoot = null!;
  private Node3D _tilesRoot = null!;
  private Node3D _bordersRoot = null!;
  private Node3D _troopsRoot = null!;
  private Node3D _highlightsRoot = null!;
  private Node3D _hoverRoot = null!;
  private Node3D _effectsRoot = null!;

  private uint _renderedWorldSize;
  private float _pulseTime;
  private ClientGameState? _lastState;
  private Vector2I? _hoveredTile;
  private bool _initialized;

  private static readonly Vector2I[] _cardinalDirs = [
    new(1, 0),
    new(-1, 0),
    new(0, 1),
    new(0, -1),
  ];

  // Shared accent colors
  private static readonly Color _waterColor = new(0.22f, 0.74f, 0.97f);
  private static readonly Color _oceanColor = new(0.11f, 0.31f, 0.85f);
  private static readonly Color _earthColor = new(0.49f, 0.38f, 0.27f);
  private static readonly Color _woodColor = new(0.46f, 0.30f, 0.16f);
  private static readonly Color _darkWoodColor = new(0.32f, 0.20f, 0.11f);
  private static readonly Color _stoneColor = new(0.56f, 0.59f, 0.64f);
  private static readonly Color _darkStoneColor = new(0.36f, 0.39f, 0.45f);
  private static readonly Color _snowColor = new(0.95f, 0.97f, 1.0f);
  private static readonly Color _creamColor = new(0.94f, 0.90f, 0.80f);
  private static readonly Color _plazaColor = new(0.84f, 0.80f, 0.71f);
  private static readonly Color _roadColor = new(0.76f, 0.70f, 0.58f);
  private static readonly Color _goldColor = new(0.98f, 0.80f, 0.22f);
  private static readonly Color _silverColor = new(0.84f, 0.87f, 0.91f);
  private static readonly Color _wheatColor = new(0.94f, 0.78f, 0.24f);
  private static readonly Color _berryColor = new(0.90f, 0.18f, 0.44f);
  private static readonly Color _bushColor = new(0.18f, 0.56f, 0.24f);
  private static readonly Color _fishColor = new(0.72f, 0.94f, 1.0f);
  private static readonly Color _sailColor = new(0.96f, 0.94f, 0.88f);
  private static readonly Color _skinColor = new(0.93f, 0.76f, 0.60f);
  private static readonly Color _emberColor = new(1.0f, 0.48f, 0.10f);
  private static readonly Color _orbColor = new(0.36f, 0.88f, 1.0f);
  private static readonly Color _boardSlabColor = new(0.08f, 0.19f, 0.34f);

  public override void _Ready() {
    EnsureInitialized();
  }

  public override void _Process(double delta) {
    if (_pulsingAttackMarkers.Count == 0) return;
    _pulseTime += (float)delta;
    var scale = 1.0f + (Mathf.Sin(_pulseTime * 6.5f) * 0.08f);
    for (var i = 0; i < _pulsingAttackMarkers.Count; i++) {
      var marker = _pulsingAttackMarkers[i];
      if (IsInstanceValid(marker)) {
        marker.Scale = new Vector3(scale, 1f, scale);
      }
    }
  }

  public void RenderFull(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureInitialized();
    _lastState = state;
    _renderedWorldSize = state.WorldSize;

    ClearChildren(_boardBaseRoot);
    ClearChildren(_tilesRoot);
    ClearChildren(_bordersRoot);
    ClearChildren(_troopsRoot);
    ClearChildren(_highlightsRoot);
    ClearChildren(_hoverRoot);
    _tileNodes.Clear();
    _borderNodes.Clear();
    _troopNodes.Clear();
    _pulsingAttackMarkers.Clear();

    if (state.WorldSize == 0) return;

    BuildBoardSlab(state.WorldSize);

    var cells = state.WorldSize * state.WorldSize;
    for (var i = 0u; i < cells; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      BuildTileNode(state, i, pos);
      BuildBorderNode(state, i, pos);
    }

    foreach (var (index, troop) in state.Troops.Troops()) {
      var pos = state.Grid.IndexToGridPosition(index);
      BuildTroopNode(state, pos, troop);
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

    foreach (var idx in changedIndices) {
      if (idx >= cells) continue;
      _refreshScratch.Add(idx);
      var pos = state.Grid.IndexToGridPosition(idx);
      foreach (var dir in _cardinalDirs) {
        var neighbor = pos + dir;
        if (state.IsInside(neighbor)) {
          _refreshScratch.Add(state.Grid.GridPositionToIndex(neighbor));
        }
      }
    }

    foreach (var idx in _refreshScratch) {
      var pos = state.Grid.IndexToGridPosition(idx);
      ReplaceNode(_tileNodes, idx);
      ReplaceNode(_borderNodes, idx);
      BuildTileNode(state, idx, pos);
      BuildBorderNode(state, idx, pos);
    }

    // Rebuild troops incrementally across the board so moved/killed/exhausted states always match
    ClearChildren(_troopsRoot);
    _troopNodes.Clear();
    foreach (var (index, troop) in state.Troops.Troops()) {
      var pos = state.Grid.IndexToGridPosition(index);
      BuildTroopNode(state, pos, troop);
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

    if (selectedTile is { } sel && state.IsInside(sel)) {
      var topY = TileTopY(state.Grid[sel].Kind);
      var frame = CreateBorderFrame(
        new Color(1.0f, 0.91f, 0.45f, 0.96f),
        0.075f,
        0.04f,
        0.95f,
        new Color(1.0f, 0.85f, 0.25f),
        1.2f);
      frame.Position = new Vector3(sel.X * TILE_SIZE, topY + 0.032f, sel.Y * TILE_SIZE);
      _highlightsRoot.AddChild(frame);
    }

    var moveDiscMesh = GetCylinderMesh(0.24f, 0.24f, 0.03f, 18);
    var moveInnerMesh = GetCylinderMesh(0.11f, 0.11f, 0.035f, 14);
    var moveOuterMat = GetMaterial(
      new Color(0.18f, 0.84f, 1.0f, 0.58f),
      roughness: 0.35f,
      emission: new Color(0.15f, 0.80f, 1.0f),
      emissionEnergy: 0.95f,
      transparent: true,
      unshaded: true);
    var moveInnerMat = GetMaterial(
      new Color(0.86f, 0.98f, 1.0f, 0.90f),
      roughness: 0.25f,
      emission: new Color(0.75f, 0.96f, 1.0f),
      emissionEnergy: 1.15f,
      transparent: true,
      unshaded: true);

    foreach (var pos in reachableTiles) {
      if (!state.IsInside(pos)) continue;
      var topY = TileTopY(state.Grid[pos].Kind);
      var holder = new Node3D {
        Position = new Vector3(pos.X * TILE_SIZE, topY + 0.045f, pos.Y * TILE_SIZE),
      };
      holder.AddChild(CreateMesh(moveDiscMesh, moveOuterMat, Vector3.Zero, castShadow: false));
      holder.AddChild(CreateMesh(moveInnerMesh, moveInnerMat, new Vector3(0f, 0.004f, 0f), castShadow: false));
      _highlightsRoot.AddChild(holder);
    }

    var ringMesh = GetTorusMesh(0.32f, 0.42f, 10, 20);
    var attackMat = GetMaterial(
      new Color(1.0f, 0.22f, 0.28f, 0.92f),
      roughness: 0.3f,
      emission: new Color(1.0f, 0.18f, 0.22f),
      emissionEnergy: 1.5f,
      transparent: true,
      unshaded: true);
    var attackPadMesh = GetCylinderMesh(0.41f, 0.41f, 0.02f, 20);
    var attackPadMat = GetMaterial(
      new Color(1.0f, 0.18f, 0.24f, 0.28f),
      roughness: 0.4f,
      transparent: true,
      unshaded: true);

    foreach (var target in attackTargets) {
      if (!state.IsInside(target.Position)) continue;
      var topY = TileTopY(state.Grid[target.Position].Kind);
      var marker = new Node3D {
        Position = new Vector3(target.Position.X * TILE_SIZE, topY + 0.048f, target.Position.Y * TILE_SIZE),
      };
      marker.AddChild(CreateMesh(attackPadMesh, attackPadMat, Vector3.Zero, castShadow: false));
      marker.AddChild(CreateMesh(ringMesh, attackMat, new Vector3(0f, 0.015f, 0f), castShadow: false));
      _highlightsRoot.AddChild(marker);
      _pulsingAttackMarkers.Add(marker);
    }
  }

  public void SetHoveredTile(Vector2I? tile) {
    EnsureInitialized();
    _hoveredTile = tile;
    ClearChildren(_hoverRoot);

    if (tile is not { } pos || _lastState == null || !_lastState.IsInside(pos)) return;
    var topY = TileTopY(_lastState.Grid[pos].Kind);
    var frame = CreateBorderFrame(
      new Color(1f, 1f, 1f, 0.72f),
      0.042f,
      0.025f,
      0.96f,
      Colors.White,
      0.35f,
      transparent: true);
    frame.Position = new Vector3(pos.X * TILE_SIZE, topY + 0.024f, pos.Y * TILE_SIZE);
    _hoverRoot.AddChild(frame);
  }

  public void AnimateTroopMove(Vector2I from, Vector2I to) {
    EnsureInitialized();
    var fromWorld = TroopWorldPosition(from);
    var toWorld = TroopWorldPosition(to);

    Node3D? node = null;
    if (_troopNodes.TryGetValue(to, out var atTo) && IsInstanceValid(atTo)) {
      node = atTo;
      node.Position = fromWorld;
    } else if (_troopNodes.TryGetValue(from, out var atFrom) && IsInstanceValid(atFrom)) {
      node = atFrom;
    }

    if (node == null) return;

    var peakY = Mathf.Max(fromWorld.Y, toWorld.Y) + 0.24f;
    var tween = CreateTween();
    tween.SetParallel(false);
    tween.TweenMethod(
      Callable.From<float>(t => {
        if (!IsInstanceValid(node)) return;
        var pos = fromWorld.Lerp(toWorld, t);
        var arc = 4f * t * (1f - t);
        pos.Y = Mathf.Lerp(fromWorld.Y, toWorld.Y, t) + (arc * (peakY - Mathf.Lerp(fromWorld.Y, toWorld.Y, t)));
        node.Position = pos;
      }),
      0f,
      1f,
      0.18f)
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
      var targetWorld = TroopWorldPosition(target);
      var lunge = start.Lerp(targetWorld, 0.38f) + new Vector3(0f, 0.08f, 0f);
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
      SpawnFloatingText(target, label, new Color(1.0f, 0.30f, 0.32f));
    }

    if (damageToAttacker > 0) {
      SpawnFloatingText(from, $"-{damageToAttacker}", new Color(1.0f, 0.60f, 0.24f));
    }
  }

  public void SpawnFloatingText(Vector2I tile, string text, Color color) {
    EnsureInitialized();
    var startPos = TroopWorldPosition(tile) + new Vector3(0f, 1.05f, 0f);
    var label = new Label3D {
      Text = text,
      Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
      NoDepthTest = true,
      FixedSize = false,
      FontSize = 38,
      PixelSize = 0.0085f,
      OutlineSize = 10,
      Modulate = color,
      OutlineModulate = new Color(0.05f, 0.06f, 0.09f, 0.95f),
      Position = startPos,
    };
    _effectsRoot.AddChild(label);

    var tween = CreateTween();
    tween.SetParallel(true);
    tween.TweenProperty(label, "position", startPos + new Vector3(0f, 0.90f, 0f), 0.90f)
      .SetTrans(Tween.TransitionType.Cubic)
      .SetEase(Tween.EaseType.Out);
    tween.TweenProperty(label, "modulate:a", 0f, 0.90f)
      .SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.In);
    tween.TweenProperty(label, "outline_modulate:a", 0f, 0.90f)
      .SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.In);
    tween.Chain().TweenCallback(Callable.From(() => {
      if (IsInstanceValid(label)) label.QueueFree();
    }));
  }

  private void EnsureInitialized() {
    if (_initialized) return;

    SetupEnvironment();
    SetupLighting();

    _boardBaseRoot = GetOrCreateGroup("BoardBase");
    _tilesRoot = GetOrCreateGroup("Tiles");
    _bordersRoot = GetOrCreateGroup("Borders");
    _troopsRoot = GetOrCreateGroup("Troops");
    _highlightsRoot = GetOrCreateGroup("Highlights");
    _hoverRoot = GetOrCreateGroup("Hover");
    _effectsRoot = GetOrCreateGroup("Effects");

    _initialized = true;
  }

  private void SetupEnvironment() {
    if (GetNodeOrNull<WorldEnvironment>("WorldEnvironment") != null) return;

    var skyMat = new ProceduralSkyMaterial {
      SkyTopColor = new Color(0.38f, 0.68f, 0.96f),
      SkyHorizonColor = new Color(0.84f, 0.93f, 1.0f),
      GroundHorizonColor = new Color(0.76f, 0.86f, 0.95f),
      GroundBottomColor = new Color(0.45f, 0.62f, 0.78f),
    };
    var env = new Godot.Environment {
      BackgroundMode = Godot.Environment.BGMode.Sky,
      Sky = new Sky { SkyMaterial = skyMat },
      AmbientLightSource = Godot.Environment.AmbientSource.Color,
      AmbientLightColor = new Color(0.90f, 0.94f, 1.0f),
      AmbientLightEnergy = 0.56f,
      TonemapMode = Godot.Environment.ToneMapper.Filmic,
      TonemapExposure = 1.02f,
    };
    AddChild(new WorldEnvironment { Name = "WorldEnvironment", Environment = env });
  }

  private void SetupLighting() {
    if (GetNodeOrNull<DirectionalLight3D>("SunLight") == null) {
      var sun = new DirectionalLight3D {
        Name = "SunLight",
        RotationDegrees = new Vector3(-52f, 28f, 0f),
        LightColor = new Color(1.0f, 0.96f, 0.88f),
        LightEnergy = 1.15f,
        ShadowEnabled = true,
        ShadowOpacity = 0.36f,
        ShadowBlur = 1.4f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
        DirectionalShadowMaxDistance = 90f,
      };
      AddChild(sun);
    }

    if (GetNodeOrNull<DirectionalLight3D>("FillLight") == null) {
      var fill = new DirectionalLight3D {
        Name = "FillLight",
        RotationDegrees = new Vector3(-28f, -145f, 0f),
        LightColor = new Color(0.76f, 0.87f, 1.0f),
        LightEnergy = 0.30f,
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

  private void BuildBoardSlab(uint worldSize) {
    var span = (worldSize * TILE_SIZE) + 0.35f;
    var center = (worldSize - 1) * TILE_SIZE * 0.5f;
    var slabMesh = GetBoxMesh(span, 0.24f, span);
    var slabMat = GetMaterial(_boardSlabColor, roughness: 0.65f, metallic: 0.08f);
    var slab = CreateMesh(slabMesh, slabMat, new Vector3(center, -0.26f, center), castShadow: false);
    _boardBaseRoot.AddChild(slab);
  }

  private void BuildTileNode(ClientGameState state, uint index, Vector2I pos) {
    var tile = state.Grid[index];
    var node = new Node3D {
      Name = $"T_{pos.X}_{pos.Y}",
      Position = new Vector3(pos.X * TILE_SIZE, 0f, pos.Y * TILE_SIZE),
    };

    var hash = HashTile(pos.X, pos.Y);
    var checker = ((pos.X + pos.Y) & 1) == 0 ? 0.032f : -0.028f;

    switch (tile.Kind) {
      case TileKind.Water:
        AddWaterBase(node, WATER_TOP_Y, 0.985f, AdjustBrightness(_waterColor, checker), 0.16f, 0.06f);
        AddWaterContent(node, tile, hash, WATER_TOP_Y);
        break;
      case TileKind.Ocean:
        AddWaterBase(node, OCEAN_TOP_Y, 0.99f, AdjustBrightness(_oceanColor, checker), 0.20f, 0.08f);
        AddOceanContent(node, tile, hash, OCEAN_TOP_Y);
        break;
      case TileKind.Field:
        AddLandBase(node, tile.Biome, checker);
        if (tile.Roads) AddRoad(node, state, pos, LAND_TOP_Y);
        AddFieldContent(node, tile, hash, LAND_TOP_Y);
        break;
      case TileKind.Forest:
        AddLandBase(node, tile.Biome, checker);
        if (tile.Roads) AddRoad(node, state, pos, LAND_TOP_Y);
        AddForestContent(node, tile, hash, LAND_TOP_Y);
        break;
      case TileKind.Mountain:
        AddLandBase(node, tile.Biome, checker);
        AddMountainContent(node, tile, hash, LAND_TOP_Y);
        break;
      case TileKind.Village:
        AddLandBase(node, tile.Biome, checker);
        AddVillageOrCity(node, state, tile, pos, LAND_TOP_Y);
        break;
    }

    if (tile.Ruin && tile.Kind != TileKind.Village) {
      AddRuinProp(node, TileTopY(tile.Kind), hash);
    }

    _tilesRoot.AddChild(node);
    _tileNodes[index] = node;
  }

  private void AddLandBase(Node3D parent, TribeType biome, float checker) {
    var topColor = AdjustBrightness(TechCatalog.BiomeGroundColor(biome), checker);
    var sideColor = topColor.Darkened(0.36f).Lerp(_earthColor, 0.55f);

    var earthMesh = GetBoxMesh(0.955f, 0.26f, 0.955f);
    var earthMat = GetMaterial(sideColor, roughness: 0.90f);
    parent.AddChild(CreateMesh(earthMesh, earthMat, new Vector3(0f, 0.03f, 0f)));

    var capMesh = GetBoxMesh(0.96f, 0.09f, 0.96f);
    var capMat = GetMaterial(topColor, roughness: 0.80f);
    parent.AddChild(CreateMesh(capMesh, capMat, new Vector3(0f, LAND_TOP_Y - 0.045f, 0f)));
  }

  private void AddWaterBase(Node3D parent, float topY, float width, Color color, float roughness, float metallic) {
    var height = 0.22f;
    var mesh = GetBoxMesh(width, height, width);
    var mat = GetMaterial(color, roughness: roughness, metallic: metallic);
    parent.AddChild(CreateMesh(mesh, mat, new Vector3(0f, topY - (height * 0.5f), 0f), castShadow: false));
  }

  private void AddFieldContent(Node3D parent, Tile tile, uint hash, float topY) {
    var building = tile.GetTileBuilding<FieldTileBuilding>();
    if (building != FieldTileBuilding.None) {
      AddFieldBuilding(parent, building, topY);
      return;
    }

    switch (tile.GetTileModifier<FieldTileModifier>()) {
      case FieldTileModifier.Fruit:
        AddFruitBush(parent, topY, hash);
        break;
      case FieldTileModifier.Crop:
        AddCropPatch(parent, topY, hash);
        break;
      default:
        AddAmbientTufts(parent, tile.Biome, topY, hash);
        break;
    }
  }

  private void AddForestContent(Node3D parent, Tile tile, uint hash, float topY) {
    var building = tile.GetTileBuilding<ForestTileBuilding>();
    var hasBuilding = building != ForestTileBuilding.None;
    var hasAnimal = !hasBuilding && tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal;

    var forestColor = TechCatalog.BiomeForestColor(tile.Biome);
    var lightForest = forestColor.Lightened(0.14f);

    // Arrange trees around perimeter so units standing at center remain super legible
    var slots = new[] {
      new Vector3(-0.27f, 0f, -0.26f),
      new Vector3(0.28f, 0f, -0.24f),
      new Vector3(-0.26f, 0f, 0.25f),
      new Vector3(0.27f, 0f, 0.26f),
    };

    var treeCount = hasBuilding ? 2 : hasAnimal ? 3 : 4;
    for (var i = 0; i < treeCount; i++) {
      var slot = slots[(i + (int)(hash % 4)) % 4];
      var jitterX = (((hash >> (i * 3)) & 7) - 3.5f) * 0.012f;
      var jitterZ = (((hash >> (i * 3 + 5)) & 7) - 3.5f) * 0.012f;
      var scale = 0.85f + (((hash >> (i * 2 + 1)) & 3) * 0.11f);
      AddLowPolyTree(parent, new Vector3(slot.X + jitterX, topY, slot.Z + jitterZ), scale, forestColor, lightForest);
    }

    if (building == ForestTileBuilding.LumberHut) {
      AddLumberHut(parent, topY);
    } else if (building == ForestTileBuilding.Temple) {
      AddTemple(parent, topY, new Color(0.86f, 0.94f, 0.82f));
    } else if (hasAnimal) {
      AddForestAnimal(parent, topY, hash);
    }
  }

  private void AddMountainContent(Node3D parent, Tile tile, uint hash, float topY) {
    var building = tile.GetTileBuilding<MountainTileBuilding>();
    var hasOre = building == MountainTileBuilding.None &&
      tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore;

    var mainMat = GetMaterial(_stoneColor, roughness: 0.86f);
    var sideMat = GetMaterial(_darkStoneColor, roughness: 0.88f);
    var snowMat = GetMaterial(_snowColor, roughness: 0.65f);

    var peakGroup = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, (hash % 4) * 90f, 0f),
    };

    // Main peak
    var mainCone = GetCylinderMesh(0.0f, 0.34f, 0.56f, 6);
    peakGroup.AddChild(CreateMesh(mainCone, mainMat, new Vector3(-0.04f, 0.28f, -0.05f)));

    // Snow cap
    var snowCone = GetCylinderMesh(0.0f, 0.155f, 0.25f, 6);
    peakGroup.AddChild(CreateMesh(snowCone, snowMat, new Vector3(-0.04f, 0.44f, -0.05f)));

    // Secondary peak
    var sideCone = GetCylinderMesh(0.0f, 0.22f, 0.36f, 5);
    peakGroup.AddChild(CreateMesh(sideCone, sideMat, new Vector3(0.20f, 0.18f, 0.16f)));

    // Third small crag
    var smallCone = GetCylinderMesh(0.0f, 0.16f, 0.24f, 5);
    peakGroup.AddChild(CreateMesh(smallCone, sideMat, new Vector3(-0.22f, 0.12f, 0.20f)));

    parent.AddChild(peakGroup);

    if (hasOre) {
      AddOreCrystals(parent, topY);
    } else if (building == MountainTileBuilding.Mine) {
      AddMine(parent, topY);
    } else if (building == MountainTileBuilding.Temple) {
      AddTemple(parent, topY + 0.06f, new Color(0.95f, 0.94f, 0.90f));
    }
  }

  private void AddWaterContent(Node3D parent, Tile tile, uint hash, float topY) {
    var building = tile.GetTileBuilding<WaterTileBuilding>();
    if (building == WaterTileBuilding.Port) {
      AddPort(parent, topY);
      return;
    }
    if (building == WaterTileBuilding.Temple) {
      AddTemple(parent, topY, new Color(0.84f, 0.94f, 1.0f));
      return;
    }
    if (tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Fish) {
      AddFishProp(parent, topY, hash);
    }
  }

  private void AddOceanContent(Node3D parent, Tile tile, uint hash, float topY) {
    if (tile.GetTileBuilding<OceanTileBuilding>() == OceanTileBuilding.Temple) {
      AddTemple(parent, topY, new Color(0.82f, 0.92f, 1.0f));
      return;
    }
    if (tile.GetTileModifier<OceanTileModifier>() == OceanTileModifier.Fish) {
      AddFishProp(parent, topY, hash);
    }
  }

  private void AddVillageOrCity(Node3D parent, ClientGameState state, Tile tile, Vector2I pos, float topY) {
    var plazaMesh = GetBoxMesh(0.88f, 0.03f, 0.88f);
    var plazaMat = GetMaterial(_plazaColor, roughness: 0.82f);
    parent.AddChild(CreateMesh(plazaMesh, plazaMat, new Vector3(0f, topY + 0.015f, 0f)));

    var city = tile.City != 0 ? tile.GetCustomData<CityData>() : (CityData?)null;
    var labelY = topY + 1.15f;

    if (city is not { } c || c.Level == 0) {
      // Neutral village huts
      AddHouse(parent, new Vector3(-0.18f, topY + 0.03f, -0.10f), 0.24f, 0.19f, _creamColor, new Color(0.68f, 0.42f, 0.25f), 20f);
      AddHouse(parent, new Vector3(0.18f, topY + 0.03f, 0.16f), 0.21f, 0.17f, _creamColor, new Color(0.62f, 0.38f, 0.22f), -18f);

      var villageLabel = CreateBillboardLabel("Village", new Color(0.98f, 0.95f, 0.84f), 28, 0.007f);
      villageLabel.Position = new Vector3(0f, labelY, 0f);
      parent.AddChild(villageLabel);
      return;
    }

    var ownerColor = TechCatalog.PlayerColor((uint)c.Owner);
    var roofColor = ownerColor;
    var wallColor = _creamColor;

    // Central tower growing with city level
    var towerHeight = 0.26f + (Mathf.Min(c.Level, 6) * 0.075f);
    var towerWidth = 0.26f + (Mathf.Min(c.Level, 4) * 0.02f);
    AddHouse(parent, new Vector3(0f, topY + 0.03f, -0.04f), towerWidth, towerHeight, wallColor, roofColor, 0f);

    // Surrounding level houses
    var sideOffsets = new[] {
      (Pos: new Vector3(-0.24f, topY + 0.03f, 0.18f), Rot: 12f),
      (Pos: new Vector3(0.24f, topY + 0.03f, 0.16f), Rot: -15f),
      (Pos: new Vector3(-0.24f, topY + 0.03f, -0.22f), Rot: -8f),
      (Pos: new Vector3(0.25f, topY + 0.03f, -0.22f), Rot: 18f),
    };
    var extraHouses = Mathf.Clamp(c.Level, 1, 4);
    for (var i = 0; i < extraHouses; i++) {
      var (offset, rot) = sideOffsets[i];
      AddHouse(parent, offset, 0.19f, 0.16f + (i * 0.02f), wallColor, roofColor, rot);
    }

    // Capital crown spire
    if (c.Capital) {
      var crownMat = GetMaterial(_goldColor, roughness: 0.28f, metallic: 0.72f, emission: _goldColor, emissionEnergy: 0.25f);
      var spire = GetCylinderMesh(0.0f, 0.065f, 0.18f, 5);
      parent.AddChild(CreateMesh(spire, crownMat, new Vector3(0f, topY + 0.03f + towerHeight + 0.19f, -0.04f)));
      var crownBand = GetCylinderMesh(0.09f, 0.09f, 0.04f, 8);
      parent.AddChild(CreateMesh(crownBand, crownMat, new Vector3(0f, topY + 0.03f + towerHeight + 0.10f, -0.04f)));
      labelY += 0.16f;
    }

    // City defensive stone wall ring
    if (c.Wall) {
      AddCityWalls(parent, topY + 0.03f);
    }

    // City forge ember chimney
    if (c.Forge) {
      var chimneyMat = GetMaterial(_darkStoneColor, roughness: 0.8f);
      parent.AddChild(CreateMesh(GetBoxMesh(0.09f, 0.22f, 0.09f), chimneyMat, new Vector3(0.30f, topY + 0.14f, -0.02f)));
      var glowMat = GetMaterial(_emberColor, roughness: 0.3f, emission: _emberColor, emissionEnergy: 1.4f, unshaded: true);
      parent.AddChild(CreateMesh(GetSphereMesh(0.04f, 6, 4), glowMat, new Vector3(0.30f, topY + 0.27f, -0.02f), castShadow: false));
    }

    labelY = topY + 1.24f + (Mathf.Min(c.Level, 6) * 0.075f);
    var labelText = $"Lv.{c.Level}  ★{c.Stars}  [{c.Population}/{c.MaxPopulation}]";
    var labelColor = ownerColor.Lightened(0.45f);
    var cityLabel = CreateBillboardLabel(labelText, labelColor, 26, 0.0068f);
    cityLabel.Position = new Vector3(0f, labelY, 0f);
    parent.AddChild(cityLabel);
  }

  private void AddHouse(
    Node3D parent,
    Vector3 basePos,
    float width,
    float wallHeight,
    Color wallColor,
    Color roofColor,
    float rotY) {
    var group = new Node3D {
      Position = basePos,
      RotationDegrees = new Vector3(0f, rotY, 0f),
    };

    var wallMesh = GetBoxMesh(width, wallHeight, width);
    var wallMat = GetMaterial(wallColor, roughness: 0.82f);
    group.AddChild(CreateMesh(wallMesh, wallMat, new Vector3(0f, wallHeight * 0.5f, 0f)));

    var roofHeight = width * 0.62f;
    var roofMesh = GetCylinderMesh(0.0f, width * 0.78f, roofHeight, 4);
    var roofMat = GetMaterial(roofColor, roughness: 0.62f);
    var roof = CreateMesh(roofMesh, roofMat, new Vector3(0f, wallHeight + (roofHeight * 0.5f), 0f));
    roof.RotationDegrees = new Vector3(0f, 45f, 0f);
    group.AddChild(roof);

    parent.AddChild(group);
  }

  private void AddCityWalls(Node3D parent, float baseY) {
    var wallMat = GetMaterial(_stoneColor, roughness: 0.85f);
    var sideH = 0.14f;
    var offset = 0.41f;
    var longWall = GetBoxMesh(0.86f, sideH, 0.065f);
    var shortWall = GetBoxMesh(0.065f, sideH, 0.86f);
    var merlon = GetBoxMesh(0.09f, 0.19f, 0.09f);

    parent.AddChild(CreateMesh(longWall, wallMat, new Vector3(0f, baseY + (sideH * 0.5f), offset)));
    parent.AddChild(CreateMesh(longWall, wallMat, new Vector3(0f, baseY + (sideH * 0.5f), -offset)));
    parent.AddChild(CreateMesh(shortWall, wallMat, new Vector3(offset, baseY + (sideH * 0.5f), 0f)));
    parent.AddChild(CreateMesh(shortWall, wallMat, new Vector3(-offset, baseY + (sideH * 0.5f), 0f)));

    parent.AddChild(CreateMesh(merlon, wallMat, new Vector3(offset, baseY + 0.095f, offset)));
    parent.AddChild(CreateMesh(merlon, wallMat, new Vector3(-offset, baseY + 0.095f, offset)));
    parent.AddChild(CreateMesh(merlon, wallMat, new Vector3(offset, baseY + 0.095f, -offset)));
    parent.AddChild(CreateMesh(merlon, wallMat, new Vector3(-offset, baseY + 0.095f, -offset)));
  }

  private void AddRoad(Node3D parent, ClientGameState state, Vector2I pos, float topY) {
    var roadMat = GetMaterial(_roadColor, roughness: 0.86f);
    var y = topY + 0.012f;
    var center = GetBoxMesh(0.26f, 0.024f, 0.26f);
    parent.AddChild(CreateMesh(center, roadMat, new Vector3(0f, y, 0f), castShadow: false));

    var connected = false;
    var horizArm = GetBoxMesh(0.38f, 0.022f, 0.20f);
    var vertArm = GetBoxMesh(0.20f, 0.022f, 0.38f);

    foreach (var dir in _cardinalDirs) {
      var n = pos + dir;
      if (!state.IsInside(n)) continue;
      var nt = state.Grid[n];
      var isLink = nt.Roads || nt.Kind == TileKind.Village ||
        (nt.Kind == TileKind.Water && nt.GetTileBuilding<WaterTileBuilding>() == WaterTileBuilding.Port);
      if (!isLink) continue;

      connected = true;
      if (dir.X != 0) {
        parent.AddChild(CreateMesh(horizArm, roadMat, new Vector3(dir.X * 0.29f, y, 0f), castShadow: false));
      } else {
        parent.AddChild(CreateMesh(vertArm, roadMat, new Vector3(0f, y, dir.Y * 0.29f), castShadow: false));
      }
    }

    if (!connected) {
      parent.AddChild(CreateMesh(GetBoxMesh(0.56f, 0.022f, 0.16f), roadMat, new Vector3(0f, y, 0f), castShadow: false));
      parent.AddChild(CreateMesh(GetBoxMesh(0.16f, 0.022f, 0.56f), roadMat, new Vector3(0f, y, 0f), castShadow: false));
    }
  }

  private void AddFieldBuilding(Node3D parent, FieldTileBuilding building, float topY) {
    switch (building) {
      case FieldTileBuilding.Farm:
        AddFarm(parent, topY);
        break;
      case FieldTileBuilding.Windmill:
        AddWindmill(parent, topY);
        break;
      case FieldTileBuilding.Sawmill:
        AddSawmill(parent, topY);
        break;
      case FieldTileBuilding.Forge:
        AddForge(parent, topY);
        break;
      case FieldTileBuilding.Temple:
      case FieldTileBuilding.Altar:
        AddTemple(parent, topY, new Color(0.96f, 0.94f, 0.86f));
        break;
      case FieldTileBuilding.Market:
        AddHouse(parent, new Vector3(0f, topY, 0f), 0.34f, 0.20f, _creamColor, _goldColor, 0f);
        break;
    }
  }

  private void AddLowPolyTree(Node3D parent, Vector3 basePos, float scale, Color darkColor, Color lightColor) {
    var tree = new Node3D { Position = basePos, Scale = Vector3.One * scale };
    var trunkMat = GetMaterial(_woodColor, roughness: 0.90f);
    var lowerMat = GetMaterial(darkColor, roughness: 0.78f);
    var upperMat = GetMaterial(lightColor, roughness: 0.74f);

    tree.AddChild(CreateMesh(GetCylinderMesh(0.036f, 0.048f, 0.16f, 5), trunkMat, new Vector3(0f, 0.08f, 0f)));
    tree.AddChild(CreateMesh(GetCylinderMesh(0.0f, 0.17f, 0.24f, 6), lowerMat, new Vector3(0f, 0.24f, 0f)));
    tree.AddChild(CreateMesh(GetCylinderMesh(0.0f, 0.13f, 0.20f, 6), upperMat, new Vector3(0f, 0.37f, 0f)));
    parent.AddChild(tree);
  }

  private void AddFruitBush(Node3D parent, float topY, uint hash) {
    var bushMat = GetMaterial(_bushColor, roughness: 0.78f);
    var berryMat = GetMaterial(_berryColor, roughness: 0.28f, metallic: 0.10f);
    var group = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, (hash % 4) * 90f, 0f),
    };
    group.AddChild(CreateMesh(GetSphereMesh(0.18f, 7, 5), bushMat, new Vector3(0f, 0.11f, 0f)));
    group.AddChild(CreateMesh(GetSphereMesh(0.12f, 6, 4), bushMat, new Vector3(0.14f, 0.08f, 0.08f)));

    var berryMesh = GetSphereMesh(0.048f, 6, 4);
    group.AddChild(CreateMesh(berryMesh, berryMat, new Vector3(-0.07f, 0.23f, 0.09f)));
    group.AddChild(CreateMesh(berryMesh, berryMat, new Vector3(0.08f, 0.21f, -0.06f)));
    group.AddChild(CreateMesh(berryMesh, berryMat, new Vector3(0.15f, 0.15f, 0.13f)));
    parent.AddChild(group);
  }

  private void AddCropPatch(Node3D parent, float topY, uint hash) {
    var stalkMat = GetMaterial(_wheatColor, roughness: 0.72f);
    var tuftMesh = GetCylinderMesh(0.015f, 0.06f, 0.24f, 5);
    var offsets = new[] {
      new Vector3(-0.14f, 0f, -0.14f),
      new Vector3(0.14f, 0f, -0.12f),
      new Vector3(-0.12f, 0f, 0.14f),
      new Vector3(0.14f, 0f, 0.14f),
    };
    var group = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, (hash % 4) * 45f, 0f),
    };
    for (var i = 0; i < offsets.Length; i++) {
      var stalk = CreateMesh(tuftMesh, stalkMat, offsets[i] + new Vector3(0f, 0.11f, 0f));
      stalk.RotationDegrees = new Vector3((i % 2 == 0 ? 8f : -8f), i * 35f, 6f);
      group.AddChild(stalk);
    }
    parent.AddChild(group);
  }

  private void AddAmbientTufts(Node3D parent, TribeType biome, float topY, uint hash) {
    if ((hash % 3) != 0) return;
    var tuftColor = TechCatalog.BiomeGroundColor(biome).Darkened(0.14f);
    var tuftMat = GetMaterial(tuftColor, roughness: 0.85f);
    var ox = (((hash >> 3) & 7) - 3.5f) * 0.06f;
    var oz = (((hash >> 7) & 7) - 3.5f) * 0.06f;
    var tuft = GetCylinderMesh(0.0f, 0.045f, 0.08f, 4);
    parent.AddChild(CreateMesh(tuft, tuftMat, new Vector3(ox, topY + 0.04f, oz), castShadow: false));
  }

  private void AddForestAnimal(Node3D parent, float topY, uint hash) {
    var bodyMat = GetMaterial(new Color(0.92f, 0.85f, 0.72f), roughness: 0.80f);
    var snoutMat = GetMaterial(new Color(0.55f, 0.40f, 0.28f), roughness: 0.85f);
    var animal = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, 35f + ((hash % 3) * 20f), 0f),
    };
    animal.AddChild(CreateMesh(GetBoxMesh(0.14f, 0.10f, 0.22f), bodyMat, new Vector3(0f, 0.11f, 0f)));
    animal.AddChild(CreateMesh(GetBoxMesh(0.09f, 0.09f, 0.10f), bodyMat, new Vector3(0f, 0.19f, 0.12f)));
    animal.AddChild(CreateMesh(GetBoxMesh(0.05f, 0.04f, 0.04f), snoutMat, new Vector3(0f, 0.18f, 0.18f)));
    var legMesh = GetBoxMesh(0.03f, 0.07f, 0.03f);
    animal.AddChild(CreateMesh(legMesh, snoutMat, new Vector3(-0.045f, 0.035f, 0.07f)));
    animal.AddChild(CreateMesh(legMesh, snoutMat, new Vector3(0.045f, 0.035f, 0.07f)));
    animal.AddChild(CreateMesh(legMesh, snoutMat, new Vector3(-0.045f, 0.035f, -0.07f)));
    animal.AddChild(CreateMesh(legMesh, snoutMat, new Vector3(0.045f, 0.035f, -0.07f)));
    parent.AddChild(animal);
  }

  private void AddOreCrystals(Node3D parent, float topY) {
    var goldMat = GetMaterial(_goldColor, roughness: 0.22f, metallic: 0.85f, emission: _goldColor, emissionEnergy: 0.28f);
    var silverMat = GetMaterial(_silverColor, roughness: 0.26f, metallic: 0.82f);
    var shard = GetCylinderMesh(0.01f, 0.055f, 0.18f, 5);
    var s1 = CreateMesh(shard, goldMat, new Vector3(0.20f, topY + 0.12f, -0.16f));
    s1.RotationDegrees = new Vector3(-18f, 20f, 22f);
    parent.AddChild(s1);
    var s2 = CreateMesh(shard, silverMat, new Vector3(-0.18f, topY + 0.10f, 0.22f));
    s2.RotationDegrees = new Vector3(24f, -35f, -15f);
    parent.AddChild(s2);
    var s3 = CreateMesh(shard, goldMat, new Vector3(0.08f, topY + 0.14f, 0.25f));
    s3.RotationDegrees = new Vector3(14f, 15f, -20f);
    parent.AddChild(s3);
  }

  private void AddFishProp(Node3D parent, float topY, uint hash) {
    var rippleMat = GetMaterial(
      new Color(0.84f, 0.96f, 1.0f, 0.65f),
      roughness: 0.2f,
      transparent: true,
      unshaded: true);
    var fishMat = GetMaterial(_fishColor, roughness: 0.24f, metallic: 0.35f);
    var group = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, (hash % 6) * 60f, 0f),
    };
    group.AddChild(CreateMesh(GetTorusMesh(0.18f, 0.22f, 6, 14), rippleMat, new Vector3(0f, 0.012f, 0f), castShadow: false));
    var fish = CreateMesh(GetSphereMesh(0.07f, 6, 4), fishMat, new Vector3(0.0f, 0.055f, 0.0f));
    fish.Scale = new Vector3(0.65f, 0.85f, 1.55f);
    fish.RotationDegrees = new Vector3(-18f, 0f, 0f);
    group.AddChild(fish);
    parent.AddChild(group);
  }

  private void AddFarm(Node3D parent, float topY) {
    var soilMat = GetMaterial(_darkWoodColor, roughness: 0.92f);
    var cropMat = GetMaterial(_wheatColor, roughness: 0.72f);
    parent.AddChild(CreateMesh(GetBoxMesh(0.66f, 0.04f, 0.66f), soilMat, new Vector3(0f, topY + 0.02f, 0f)));
    var rowMesh = GetBoxMesh(0.56f, 0.09f, 0.10f);
    for (var i = -1; i <= 1; i++) {
      parent.AddChild(CreateMesh(rowMesh, cropMat, new Vector3(0f, topY + 0.08f, i * 0.20f)));
    }
  }

  private void AddMine(Node3D parent, float topY) {
    var timberMat = GetMaterial(_darkWoodColor, roughness: 0.85f);
    var holeMat = GetMaterial(new Color(0.08f, 0.09f, 0.12f), roughness: 0.95f);
    var goldMat = GetMaterial(_goldColor, roughness: 0.25f, metallic: 0.8f);
    var mine = new Node3D { Position = new Vector3(0.18f, topY, 0.24f) };
    mine.AddChild(CreateMesh(GetBoxMesh(0.24f, 0.22f, 0.06f), timberMat, new Vector3(0f, 0.11f, 0f)));
    mine.AddChild(CreateMesh(GetBoxMesh(0.14f, 0.16f, 0.08f), holeMat, new Vector3(0f, 0.08f, 0.02f)));
    mine.AddChild(CreateMesh(GetBoxMesh(0.10f, 0.06f, 0.08f), goldMat, new Vector3(0.0f, 0.04f, 0.14f)));
    parent.AddChild(mine);
  }

  private void AddLumberHut(Node3D parent, float topY) {
    AddHouse(parent, new Vector3(0.0f, topY, 0.04f), 0.28f, 0.20f, new Color(0.62f, 0.43f, 0.24f), _darkWoodColor, 15f);
    var logMat = GetMaterial(_woodColor, roughness: 0.88f);
    var logMesh = GetCylinderMesh(0.035f, 0.035f, 0.20f, 5);
    var l1 = CreateMesh(logMesh, logMat, new Vector3(-0.20f, topY + 0.035f, 0.14f));
    l1.RotationDegrees = new Vector3(0f, 0f, 90f);
    parent.AddChild(l1);
    var l2 = CreateMesh(logMesh, logMat, new Vector3(-0.20f, topY + 0.08f, 0.14f));
    l2.RotationDegrees = new Vector3(0f, 0f, 90f);
    parent.AddChild(l2);
  }

  private void AddPort(Node3D parent, float topY) {
    var woodMat = GetMaterial(_woodColor, roughness: 0.86f);
    var postMat = GetMaterial(_darkWoodColor, roughness: 0.90f);
    parent.AddChild(CreateMesh(GetBoxMesh(0.32f, 0.05f, 0.68f), woodMat, new Vector3(0f, topY + 0.07f, 0f)));
    var post = GetCylinderMesh(0.032f, 0.032f, 0.22f, 5);
    parent.AddChild(CreateMesh(post, postMat, new Vector3(-0.13f, topY + 0.08f, -0.26f)));
    parent.AddChild(CreateMesh(post, postMat, new Vector3(0.13f, topY + 0.08f, -0.26f)));
    parent.AddChild(CreateMesh(post, postMat, new Vector3(-0.13f, topY + 0.08f, 0.26f)));
    parent.AddChild(CreateMesh(post, postMat, new Vector3(0.13f, topY + 0.08f, 0.26f)));
  }

  private void AddWindmill(Node3D parent, float topY) {
    var towerMat = GetMaterial(_creamColor, roughness: 0.78f);
    var bladeMat = GetMaterial(_woodColor, roughness: 0.82f);
    var roofMat = GetMaterial(new Color(0.76f, 0.34f, 0.22f), roughness: 0.70f);
    parent.AddChild(CreateMesh(GetCylinderMesh(0.10f, 0.18f, 0.44f, 6), towerMat, new Vector3(0f, topY + 0.22f, 0f)));
    parent.AddChild(CreateMesh(GetCylinderMesh(0.0f, 0.14f, 0.14f, 6), roofMat, new Vector3(0f, topY + 0.50f, 0f)));
    var hub = new Node3D {
      Position = new Vector3(0f, topY + 0.36f, 0.13f),
      RotationDegrees = new Vector3(0f, 0f, 35f),
    };
    hub.AddChild(CreateMesh(GetBoxMesh(0.50f, 0.06f, 0.025f), bladeMat, Vector3.Zero));
    hub.AddChild(CreateMesh(GetBoxMesh(0.06f, 0.50f, 0.025f), bladeMat, Vector3.Zero));
    parent.AddChild(hub);
  }

  private void AddSawmill(Node3D parent, float topY) {
    AddHouse(parent, new Vector3(0f, topY, 0f), 0.34f, 0.22f, new Color(0.68f, 0.48f, 0.28f), new Color(0.42f, 0.28f, 0.16f), 0f);
    var wheelMat = GetMaterial(_silverColor, roughness: 0.32f, metallic: 0.75f);
    var wheel = CreateMesh(GetCylinderMesh(0.13f, 0.13f, 0.03f, 10), wheelMat, new Vector3(0.20f, topY + 0.14f, 0.0f));
    wheel.RotationDegrees = new Vector3(0f, 0f, 90f);
    parent.AddChild(wheel);
  }

  private void AddForge(Node3D parent, float topY) {
    var stoneMat = GetMaterial(_darkStoneColor, roughness: 0.85f);
    var emberMat = GetMaterial(_emberColor, roughness: 0.25f, emission: _emberColor, emissionEnergy: 1.5f, unshaded: true);
    parent.AddChild(CreateMesh(GetBoxMesh(0.36f, 0.22f, 0.32f), stoneMat, new Vector3(0f, topY + 0.11f, 0f)));
    parent.AddChild(CreateMesh(GetBoxMesh(0.12f, 0.32f, 0.12f), stoneMat, new Vector3(-0.10f, topY + 0.28f, -0.06f)));
    parent.AddChild(CreateMesh(GetBoxMesh(0.16f, 0.10f, 0.12f), emberMat, new Vector3(0.05f, topY + 0.08f, 0.14f), castShadow: false));
  }

  private void AddTemple(Node3D parent, float topY, Color marbleColor) {
    var marbleMat = GetMaterial(marbleColor, roughness: 0.58f);
    var goldMat = GetMaterial(_goldColor, roughness: 0.24f, metallic: 0.82f, emission: _goldColor, emissionEnergy: 0.2f);
    parent.AddChild(CreateMesh(GetBoxMesh(0.54f, 0.08f, 0.54f), marbleMat, new Vector3(0f, topY + 0.04f, 0f)));
    parent.AddChild(CreateMesh(GetBoxMesh(0.38f, 0.12f, 0.38f), marbleMat, new Vector3(0f, topY + 0.14f, 0f)));
    parent.AddChild(CreateMesh(GetCylinderMesh(0.0f, 0.22f, 0.26f, 4), goldMat, new Vector3(0f, topY + 0.33f, 0f)));
  }

  private void AddRuinProp(Node3D parent, float topY, uint hash) {
    var stoneMat = GetMaterial(new Color(0.76f, 0.75f, 0.70f), roughness: 0.84f);
    var glowMat = GetMaterial(_orbColor, roughness: 0.25f, emission: _orbColor, emissionEnergy: 1.1f, unshaded: true);
    var group = new Node3D {
      Position = new Vector3(0f, topY, 0f),
      RotationDegrees = new Vector3(0f, (hash % 4) * 90f, 0f),
    };
    group.AddChild(CreateMesh(GetCylinderMesh(0.045f, 0.055f, 0.28f, 6), stoneMat, new Vector3(-0.14f, 0.14f, -0.08f)));
    group.AddChild(CreateMesh(GetCylinderMesh(0.045f, 0.055f, 0.18f, 6), stoneMat, new Vector3(0.14f, 0.09f, 0.10f)));
    group.AddChild(CreateMesh(GetBoxMesh(0.32f, 0.05f, 0.10f), stoneMat, new Vector3(0f, 0.025f, -0.14f)));
    group.AddChild(CreateMesh(GetSphereMesh(0.055f, 6, 4), glowMat, new Vector3(0f, 0.22f, 0.02f), castShadow: false));
    parent.AddChild(group);
  }

  private void BuildBorderNode(ClientGameState state, uint index, Vector2I pos) {
    var tile = state.Grid[index];
    if (tile.Owner <= 0) return;

    var color = TechCatalog.PlayerColor((uint)tile.Owner);
    var borderMat = GetMaterial(color, roughness: 0.42f, emission: color, emissionEnergy: 0.35f);
    var y = TileTopY(tile.Kind) + 0.018f;
    var horizStrip = GetBoxMesh(0.98f, 0.036f, 0.058f);
    var vertStrip = GetBoxMesh(0.058f, 0.036f, 0.98f);
    const float edge = 0.468f;

    Node3D? holder = null;
    foreach (var dir in _cardinalDirs) {
      var neighbor = pos + dir;
      if (state.IsInside(neighbor) && state.Grid[neighbor].Owner == tile.Owner) continue;

      holder ??= new Node3D {
        Name = $"B_{pos.X}_{pos.Y}",
        Position = new Vector3(pos.X * TILE_SIZE, y, pos.Y * TILE_SIZE),
      };

      if (dir.X != 0) {
        holder.AddChild(CreateMesh(vertStrip, borderMat, new Vector3(dir.X * edge, 0f, 0f), castShadow: false));
      } else {
        holder.AddChild(CreateMesh(horizStrip, borderMat, new Vector3(0f, 0f, dir.Y * edge), castShadow: false));
      }
    }

    if (holder != null) {
      _bordersRoot.AddChild(holder);
      _borderNodes[index] = holder;
    }
  }

  private void BuildTroopNode(ClientGameState state, Vector2I pos, TroopData troop) {
    var tile = state.Grid[pos];
    var def = state.Troops[troop.Type];
    var canMove = !troop.Moved && (!troop.Attacked || def.Skills.HasSkill(Skill.Escape));
    var canAttack = !troop.Attacked && def.Attack > 0 && (!troop.Moved || def.Skills.HasSkill(Skill.Dash));
    var exhausted = troop.Player == state.MyPlayerId && state.IsMyTurn &&
      !canMove && (!canAttack || (troop.Moved && state.GetAttackableTargets(pos).Count == 0));

    var baseColor = TechCatalog.PlayerColor(troop.Player);
    var teamColor = exhausted ? baseColor.Darkened(0.42f) : baseColor;
    var skin = exhausted ? _skinColor.Darkened(0.28f) : _skinColor;
    var metal = exhausted ? _silverColor.Darkened(0.32f) : _silverColor;
    var wood = exhausted ? _woodColor.Darkened(0.28f) : _woodColor;

    var node = new Node3D {
      Name = $"U_{pos.X}_{pos.Y}",
      Position = TroopWorldPosition(pos, tile.Kind),
    };

    var model = new Node3D {
      RotationDegrees = new Vector3(0f, 45f, 0f),
    };

    // Pedestal shadow disc for strong contrast against biome colors
    var discMat = GetMaterial(teamColor.Darkened(0.55f), roughness: 0.7f);
    model.AddChild(CreateMesh(GetCylinderMesh(0.26f, 0.28f, 0.032f, 12), discMat, new Vector3(0f, 0.016f, 0f)));

    BuildTroopSilhouette(model, troop.Type, teamColor, skin, metal, wood);
    node.AddChild(model);

    var hpText = troop.Veteran ? $"★{troop.Hp}" : $"{troop.Hp}";
    var hpColor = exhausted
      ? new Color(0.76f, 0.79f, 0.84f)
      : troop.Veteran
        ? new Color(1.0f, 0.92f, 0.45f)
        : Colors.White;
    var labelOffset = troop.Type == TroopType.Giant ? 1.18f : 0.88f;
    var hpLabel = CreateBillboardLabel(hpText, hpColor, 30, 0.0072f);
    hpLabel.Position = new Vector3(0f, labelOffset, 0f);
    node.AddChild(hpLabel);

    _troopsRoot.AddChild(node);
    _troopNodes[pos] = node;
  }

  private void BuildTroopSilhouette(
    Node3D model,
    TroopType type,
    Color teamColor,
    Color skin,
    Color metal,
    Color wood) {
    var teamMat = GetMaterial(teamColor, roughness: 0.50f, metallic: 0.08f);
    var skinMat = GetMaterial(skin, roughness: 0.72f);
    var metalMat = GetMaterial(metal, roughness: 0.28f, metallic: 0.80f);
    var woodMat = GetMaterial(wood, roughness: 0.84f);

    switch (type) {
      case TroopType.Warrior:
        AddHumanoid(model, teamMat, skinMat, 1.0f);
        model.AddChild(CreateMesh(GetBoxMesh(0.04f, 0.34f, 0.06f), metalMat, new Vector3(0.18f, 0.36f, 0.08f)));
        model.AddChild(CreateMesh(GetCylinderMesh(0.13f, 0.13f, 0.04f, 8), teamMat, new Vector3(-0.16f, 0.26f, 0.12f)));
        break;

      case TroopType.Archer: {
        AddHumanoid(model, teamMat, skinMat, 0.95f);
        var bowGroup = new Node3D { Position = new Vector3(0.16f, 0.29f, 0.13f) };
        var topLimb = CreateMesh(GetBoxMesh(0.032f, 0.19f, 0.032f), woodMat, new Vector3(0f, 0.085f, -0.025f));
        topLimb.RotationDegrees = new Vector3(24f, 0f, 0f);
        bowGroup.AddChild(topLimb);
        var bottomLimb = CreateMesh(GetBoxMesh(0.032f, 0.19f, 0.032f), woodMat, new Vector3(0f, -0.085f, -0.025f));
        bottomLimb.RotationDegrees = new Vector3(-24f, 0f, 0f);
        bowGroup.AddChild(bottomLimb);
        bowGroup.AddChild(CreateMesh(GetBoxMesh(0.012f, 0.32f, 0.012f), metalMat, new Vector3(0f, 0f, -0.068f), castShadow: false));
        model.AddChild(bowGroup);
        model.AddChild(CreateMesh(GetCylinderMesh(0.03f, 0.03f, 0.26f, 5), woodMat, new Vector3(-0.08f, 0.34f, -0.11f)));
        break;
      }

      case TroopType.Defender:
        AddHumanoid(model, teamMat, skinMat, 1.05f);
        var helm = CreateMesh(GetBoxMesh(0.06f, 0.10f, 0.20f), metalMat, new Vector3(0f, 0.54f, 0f));
        model.AddChild(helm);
        model.AddChild(CreateMesh(GetBoxMesh(0.28f, 0.36f, 0.06f), teamMat, new Vector3(0f, 0.25f, 0.18f)));
        model.AddChild(CreateMesh(GetBoxMesh(0.12f, 0.12f, 0.07f), metalMat, new Vector3(0f, 0.27f, 0.19f)));
        break;

      case TroopType.Rider:
        AddMount(model, new Color(0.56f, 0.38f, 0.22f), teamMat, skinMat, isKnight: false);
        break;

      case TroopType.Knight:
        AddMount(model, new Color(0.88f, 0.88f, 0.92f), teamMat, metalMat, isKnight: true);
        break;

      case TroopType.Swordsman:
        AddHumanoid(model, teamMat, metalMat, 1.08f);
        model.AddChild(CreateMesh(GetBoxMesh(0.055f, 0.46f, 0.08f), metalMat, new Vector3(0.20f, 0.42f, 0.10f)));
        model.AddChild(CreateMesh(GetBoxMesh(0.18f, 0.04f, 0.05f), GetMaterial(_goldColor, roughness: 0.3f, metallic: 0.8f), new Vector3(0.20f, 0.24f, 0.10f)));
        break;

      case TroopType.Catapult:
        model.AddChild(CreateMesh(GetBoxMesh(0.32f, 0.10f, 0.40f), woodMat, new Vector3(0f, 0.13f, 0f)));
        var wheel = GetCylinderMesh(0.09f, 0.09f, 0.05f, 8);
        foreach (var wx in new[] { -0.18f, 0.18f }) {
          foreach (var wz in new[] { -0.13f, 0.13f }) {
            var w = CreateMesh(wheel, GetMaterial(_darkWoodColor, roughness: 0.9f), new Vector3(wx, 0.09f, wz));
            w.RotationDegrees = new Vector3(0f, 0f, 90f);
            model.AddChild(w);
          }
        }
        var arm = CreateMesh(GetBoxMesh(0.07f, 0.36f, 0.06f), teamMat, new Vector3(0f, 0.30f, -0.04f));
        arm.RotationDegrees = new Vector3(-32f, 0f, 0f);
        model.AddChild(arm);
        model.AddChild(CreateMesh(GetSphereMesh(0.085f, 6, 5), GetMaterial(_stoneColor, roughness: 0.85f), new Vector3(0f, 0.44f, -0.16f)));
        break;

      case TroopType.MindBender:
        model.AddChild(CreateMesh(GetCylinderMesh(0.08f, 0.20f, 0.42f, 7), teamMat, new Vector3(0f, 0.22f, 0f)));
        model.AddChild(CreateMesh(GetSphereMesh(0.11f, 7, 5), skinMat, new Vector3(0f, 0.48f, 0f)));
        var orbMat = GetMaterial(_orbColor, roughness: 0.2f, emission: _orbColor, emissionEnergy: 1.6f, unshaded: true);
        model.AddChild(CreateMesh(GetSphereMesh(0.08f, 7, 5), orbMat, new Vector3(0f, 0.65f, 0.12f), castShadow: false));
        break;

      case TroopType.Cloak:
      case TroopType.Dagger: {
        var darkMat = GetMaterial(teamColor.Darkened(0.55f), roughness: 0.85f);
        model.AddChild(CreateMesh(GetCylinderMesh(0.07f, 0.19f, 0.38f, 6), darkMat, new Vector3(0f, 0.20f, 0f)));
        model.AddChild(CreateMesh(GetCylinderMesh(0.0f, 0.13f, 0.20f, 6), darkMat, new Vector3(0f, 0.46f, 0f)));
        if (type == TroopType.Dagger) {
          model.AddChild(CreateMesh(GetBoxMesh(0.03f, 0.20f, 0.05f), metalMat, new Vector3(0.16f, 0.26f, 0.10f)));
          model.AddChild(CreateMesh(GetBoxMesh(0.03f, 0.20f, 0.05f), metalMat, new Vector3(-0.16f, 0.26f, 0.10f)));
        }
        break;
      }

      case TroopType.Giant:
        AddHumanoid(model, teamMat, skinMat, 1.48f);
        model.AddChild(CreateMesh(GetBoxMesh(0.12f, 0.56f, 0.12f), woodMat, new Vector3(0.28f, 0.48f, 0.12f)));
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
        AddBoat(model, GetMaterial(_darkWoodColor, roughness: 0.86f), GetMaterial(new Color(0.16f, 0.16f, 0.20f), roughness: 0.8f), 0.92f, hasSail: true, hasRam: false, hasCannons: false);
        break;

      default:
        AddHumanoid(model, teamMat, skinMat, 1.0f);
        break;
    }
  }

  private void AddHumanoid(Node3D model, StandardMaterial3D teamMat, StandardMaterial3D headMat, float scale) {
    var body = new Node3D { Scale = Vector3.One * scale };
    body.AddChild(CreateMesh(GetCylinderMesh(0.11f, 0.15f, 0.30f, 7), teamMat, new Vector3(0f, 0.18f, 0f)));
    body.AddChild(CreateMesh(GetSphereMesh(0.12f, 7, 5), headMat, new Vector3(0f, 0.42f, 0f)));
    body.AddChild(CreateMesh(GetCylinderMesh(0.10f, 0.13f, 0.08f, 7), teamMat, new Vector3(0f, 0.50f, 0f)));
    model.AddChild(body);
  }

  private void AddMount(
    Node3D model,
    Color horseColor,
    StandardMaterial3D teamMat,
    StandardMaterial3D gearMat,
    bool isKnight) {
    var horseMat = GetMaterial(horseColor, roughness: 0.78f);
    model.AddChild(CreateMesh(GetBoxMesh(0.18f, 0.16f, 0.36f), horseMat, new Vector3(0f, 0.22f, 0f)));
    model.AddChild(CreateMesh(GetBoxMesh(0.12f, 0.16f, 0.12f), horseMat, new Vector3(0f, 0.34f, 0.16f)));
    var legMesh = GetBoxMesh(0.045f, 0.16f, 0.045f);
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(-0.06f, 0.09f, 0.12f)));
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(0.06f, 0.09f, 0.12f)));
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(-0.06f, 0.09f, -0.12f)));
    model.AddChild(CreateMesh(legMesh, horseMat, new Vector3(0.06f, 0.09f, -0.12f)));

    // Rider
    model.AddChild(CreateMesh(GetCylinderMesh(0.08f, 0.10f, 0.22f, 6), teamMat, new Vector3(0f, 0.40f, -0.02f)));
    model.AddChild(CreateMesh(GetSphereMesh(0.09f, 6, 5), gearMat, new Vector3(0f, 0.56f, -0.02f)));

    // Lance
    var lance = CreateMesh(GetCylinderMesh(0.01f, 0.03f, isKnight ? 0.58f : 0.42f, 5), gearMat, new Vector3(0.13f, 0.40f, 0.18f));
    lance.RotationDegrees = new Vector3(72f, 0f, 0f);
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
    boat.AddChild(CreateMesh(GetBoxMesh(0.32f, 0.12f, 0.54f), hullMat, new Vector3(0f, 0.08f, 0f)));
    boat.AddChild(CreateMesh(GetBoxMesh(0.24f, 0.08f, 0.44f), teamMat, new Vector3(0f, 0.15f, 0f)));

    if (hasSail) {
      var mastMat = GetMaterial(_darkWoodColor, roughness: 0.85f);
      boat.AddChild(CreateMesh(GetCylinderMesh(0.022f, 0.028f, 0.52f, 5), mastMat, new Vector3(0f, 0.38f, -0.04f)));
      boat.AddChild(CreateMesh(GetBoxMesh(0.30f, 0.28f, 0.03f), GetMaterial(_sailColor, roughness: 0.72f), new Vector3(0f, 0.42f, 0.01f)));
      boat.AddChild(CreateMesh(GetBoxMesh(0.30f, 0.06f, 0.036f), teamMat, new Vector3(0f, 0.46f, 0.01f)));
    }

    if (hasRam) {
      var ram = CreateMesh(GetCylinderMesh(0.0f, 0.08f, 0.22f, 4), GetMaterial(_goldColor, roughness: 0.3f, metallic: 0.82f), new Vector3(0f, 0.10f, 0.34f));
      ram.RotationDegrees = new Vector3(90f, 0f, 0f);
      boat.AddChild(ram);
    }

    if (hasCannons) {
      var cannonMat = GetMaterial(_darkStoneColor, roughness: 0.4f, metallic: 0.7f);
      var cannon = GetCylinderMesh(0.035f, 0.04f, 0.18f, 6);
      var c1 = CreateMesh(cannon, cannonMat, new Vector3(-0.18f, 0.16f, 0.06f));
      c1.RotationDegrees = new Vector3(0f, 0f, 90f);
      boat.AddChild(c1);
      var c2 = CreateMesh(cannon, cannonMat, new Vector3(0.18f, 0.16f, 0.06f));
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
      roughness: 0.3f,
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

  private static Label3D CreateBillboardLabel(string text, Color color, int fontSize, float pixelSize) => new() {
    Text = text,
    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
    NoDepthTest = true,
    FixedSize = false,
    FontSize = fontSize,
    PixelSize = pixelSize,
    OutlineSize = 9,
    Modulate = color,
    OutlineModulate = new Color(0.05f, 0.06f, 0.10f, 0.92f),
  };

  private Vector3 TroopWorldPosition(Vector2I pos) {
    var kind = _lastState != null && _lastState.IsInside(pos) ? _lastState.Grid[pos].Kind : TileKind.Field;
    return TroopWorldPosition(pos, kind);
  }

  private static Vector3 TroopWorldPosition(Vector2I pos, TileKind kind) {
    var y = kind == TileKind.Mountain ? MOUNTAIN_TROOP_Y : TileTopY(kind);
    return new Vector3(pos.X * TILE_SIZE, y, pos.Y * TILE_SIZE);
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

  private Mesh GetBoxMesh(float x, float y, float z) {
    var key = $"box:{x:F3}:{y:F3}:{z:F3}";
    if (_meshes.TryGetValue(key, out var cached)) return cached;
    var mesh = new BoxMesh { Size = new Vector3(x, y, z) };
    _meshes[key] = mesh;
    return mesh;
  }

  private Mesh GetCylinderMesh(float topRadius, float bottomRadius, float height, int radialSegments) {
    var key = $"cyl:{topRadius:F3}:{bottomRadius:F3}:{height:F3}:{radialSegments}";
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

  private Mesh GetSphereMesh(float radius, int radialSegments, int rings) {
    var key = $"sph:{radius:F3}:{radialSegments}:{rings}";
    if (_meshes.TryGetValue(key, out var cached)) return cached;
    var mesh = new SphereMesh {
      Radius = radius,
      Height = radius * 2f,
      RadialSegments = radialSegments,
      Rings = rings,
    };
    _meshes[key] = mesh;
    return mesh;
  }

  private Mesh GetTorusMesh(float innerRadius, float outerRadius, int ringSegments, int rings) {
    var key = $"tor:{innerRadius:F3}:{outerRadius:F3}:{ringSegments}:{rings}";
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
