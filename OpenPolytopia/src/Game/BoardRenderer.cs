namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// Lays the match out on the table: tray, tiles, scenery and pieces, all taken from the model files in
/// <c>assets/models</c>. Light, table and room come from <c>assets/stage/stage.tscn</c>.
/// </summary>
public partial class BoardRenderer : Node3D {
  public const float TILE_SIZE = 1.0f;

  internal const float LAND_TOP_Y = 0.25f;
  internal const float WATER_TOP_Y = 0.09f;
  internal const float OCEAN_TOP_Y = 0.02f;

  private const string STAGE_SCENE = "res://assets/stage/stage.tscn";
  private const string SCENERY_MATERIAL = "res://assets/materials/paint_scenery.tres";
  /// <summary>
  /// The same paint as the scenery, for the flat ground: it waits for what stands on it to be drawn, and the table waits for
  /// both, so that nobody works on pixels that end up covered.
  /// </summary>
  private const string GROUND_MATERIAL = "res://assets/materials/paint_ground.tres";
  private const string WATER_MATERIAL = "res://assets/materials/water.tres";
  private const string FLOOD_MATERIAL = "res://assets/materials/flood.tres";
  private const string DIAL_MATERIAL = "res://assets/materials/dial.tres";
  private const string TURNING_MATERIAL = "res://assets/materials/paint_turning.tres";
  private const string STEALTH_MATERIAL = "res://assets/materials/paint_stealth.tres";
  private const string FIGURINE_MATERIAL = "res://assets/materials/paint_figurine.tres";
  private const string MARK_MATERIAL = "res://assets/materials/mark.tres";
  private const string BUBBLE_MATERIAL = "res://assets/materials/bubble.tres";
  private const string MARKER_MATERIALS = "res://assets/materials/marker_";
  private const float MARKER_OFFSET = 0.012f;
  private const float LAND_MARK_RISE = 0.006f;

  private static readonly Color _selectColor = Color.FromHtml("#F2BF4A");
  private static readonly Color _landColor = Color.FromHtml("#FFF0B8");
  private static readonly Color _hoverColor = Color.FromHtml("#FFF6E0");
  private static readonly Color _moveColor = Color.FromHtml("#F7EBCB");
  private static readonly Color _embarkColor = Color.FromHtml("#5CD3C2");
  private static readonly Color _disembarkColor = Color.FromHtml("#A5D95C");
  private static readonly Color _attackColor = Color.FromHtml("#E5433D");
  /// <summary>Where somebody else could go.</summary>
  private static readonly Color _threatColor = Color.FromHtml("#E98A78");
  private static readonly Color _magicColor = Color.FromHtml("#B55CE0");
  private static readonly Color _waterColor = Color.FromHtml("#4DB4D6");
  private static readonly Color _iceColor = Color.FromHtml("#8FE3F5");

  private static readonly Vector2I[] _cardinalDirs = [new(0, 1), new(1, 0), new(0, -1), new(-1, 0)];
  private static readonly Vector2I[] _allDirs = [
    new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(-1, 1), new(1, -1), new(-1, -1),
  ];

  private readonly ModelLibrary _models = new();
  private readonly Dictionary<string, Material> _materials = [];
  private readonly HashSet<uint> _refreshScratch = [];

  private Node3D _sceneryRoot = null!;
  private Node3D _tilesRoot = null!;
  private Node3D _troopsRoot = null!;
  private Node3D _highlightsRoot = null!;
  private Node3D _hoverRoot = null!;
  private Node3D _effectsRoot = null!;
  private ModelBatcher _scenery = null!;
  /// <summary>Somewhat more than the whole board.</summary>
  private Aabb _everywhere;
  private BoardBadges? _badges;
  /// <summary>What there is on the table around the board.</summary>
  public TableTop Things { get; private set; } = null!;
  private RoomLight? _room;
  private DirectionalLight3D? _lamp;
  private Node3D? _table;
  private float _tableSize = 1f;
  private ShaderMaterial? _tableMaterial;
  private Node3D? _hoverFrame;

  private uint _renderedWorldSize;
  private ClientGameState? _lastState;
  private bool[] _lastShown = [];
  private Vector2I? _hoveredTile;
  private Vector2I? _selectedTile;
  private bool _initialized;

  public override void _Ready() {
    EnsureInitialized();
    SetProcess(false);
  }

  /// <summary>
  /// Tells which part of the plane of an <see cref="IsometricCamera"/> is on screen: the rest of the board stays home. Until
  /// somebody does, all of it is drawn.
  /// </summary>
  internal void ShowOnly(Rect2? screen) {
    EnsureInitialized();
    _scenery.ShowOnly(screen);
    _moving.ShowOnly(screen);
  }

  public override void _ExitTree() {
    if (Settings.Instance is { } settings) settings.Changed -= FollowSettings;
    while (_labelPool.Count > 0) {
      var label = _labelPool.Pop();
      if (IsInstanceValid(label)) label.QueueFree();
    }

    _badges?.ClearAll();
    _badges = null;
    _models.Clear();
    _materials.Clear();
    _cityLabels.Clear();
    _pieces.Clear();
    _links.Clear();
    _fallen.Clear();
    _traced.Clear();
    _veiled.Clear();
    _turning.Clear();
    _waiting.Clear();
    _tilesBuiltWithTroop.Clear();
    _refreshScratch.Clear();
    if (_room != null && IsInstanceValid(_room)) {
      _room.Turned -= FollowLight;
      _room.Glanced -= Things.Refresh;
    }
    if (_act != null && IsInstanceValid(_act)) _act.Clear();
    (_room, _lamp) = (null, null);
    (_table, _tableMaterial) = (null, null);
    _hoverFrame = null;
    _lastState = null;
    _lastShown = [];
    _selectedTile = null;
    _initialized = false;
  }

  private void FollowSettings() {
    if (_lamp != null && IsInstanceValid(_lamp) && Settings.Instance is { } settings) _lamp.ShadowEnabled = !settings.Lighter;
  }

  /// <summary>Shadows fall on another side: somebody who isn't on screen may cast one there now.</summary>
  private void FollowLight() {
    foreach (var batch in (ModelBatcher[])[_scenery, _moving]) batch.TurnLight(_room!.Direction);
    LightTheLamps();
    if (_lastState is { } state) RebuildScenery(state);
  }

  /// <summary>Keeps the shadows as sharp as possible: they only need to reach the far end of what is on screen.</summary>
  public void UpdateShadowFrustum(float cameraSize) {
    if (_lamp == null || !IsInstanceValid(_lamp)) return;
    _lamp.DirectionalShadowMaxDistance = IsometricCamera.FarthestGround(cameraSize);
  }

  /// <summary>Shows or hides everything written over the board.</summary>
  public void ShowLabels(bool shown) {
    EnsureInitialized();
    if (_badges != null) _badges.Visible = shown;
  }

  public void RenderFull(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureInitialized();
    _lastState = state;
    _renderedWorldSize = state.WorldSize;
    _selectedTile = null;

    ReleaseAllCityLabels();
    _badges?.ClearAll();
    ClearChildren(_tilesRoot);
    ClearChildren(_troopsRoot);
    ClearChildren(_highlightsRoot);
    _pieces.Clear();
    _links.Clear();
    _fallen.Clear();
    _stillDry.Clear();
    CallExplorerBack();
    _act?.Clear();
    ForgetDiscoveries();

    var cells = state.WorldSize * state.WorldSize;
    if (_lastShown.Length != (int)cells) _lastShown = new bool[cells];
    for (var i = 0u; i < cells; i++) _lastShown[i] = IsShown(state, state.Grid.IndexToGridPosition(i));
    WatchWater(state, animate: false);
    RaiseRainbows(state);

    RebuildScenery(state);
    if (IsProcessing()) LayMovingThings(state);
    for (var i = 0u; i < cells; i++) AttachCityLabel(state, i);
    SyncPieces(state, animateArrivals: false);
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
    foreach (var index in changedIndices) {
      if (index < cells) _refreshScratch.Add(index);
    }

    if (_lastShown.Length != (int)cells) {
      _lastShown = new bool[cells];
      for (var i = 0u; i < cells; i++) _lastShown[i] = IsShown(state, state.Grid.IndexToGridPosition(i));
    }

    // Tiles that were face down until now are turned over in front of the player.
    var found = new List<uint>();
    for (var i = 0u; i < cells; i++) {
      var shown = IsShown(state, state.Grid.IndexToGridPosition(i));
      if (shown == _lastShown[i]) continue;
      _lastShown[i] = shown;
      _refreshScratch.Add(i);
      if (shown) found.Add(i);
    }
    // Whoever gets to a tile that is still in the air needs it down now.
    foreach (var index in _refreshScratch) {
      if (state.Troops[index].IsValid()) PutDown(index);
    }
    TurnOver(state, found);
    WatchWater(state);

    foreach (var index in _refreshScratch) {
      ReleaseCityLabel(index);
      AttachCityLabel(state, index);
    }

    RebuildScenery(state);
    // Right now: what has just been picked up can't be missing until the next frame.
    if (IsProcessing()) LayMovingThings(state);
    SyncPieces(state, animateArrivals: true);
    SetHoveredTile(_hoveredTile);
  }

  public void UpdateHighlights(
    ClientGameState state,
    Vector2I? selectedTile,
    HashSet<Vector2I> reachableTiles,
    List<AttackTargetInfo> attackTargets,
    uint selectedCity = 0,
    Threat? threat = null,
    IReadOnlyCollection<Vector2I>? aims = null) {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(reachableTiles);
    ArgumentNullException.ThrowIfNull(attackTargets);
    EnsureInitialized();
    _lastState = state;
    _selectedTile = selectedTile;
    ClearChildren(_highlightsRoot);
    _waiting.Clear();
    // With the ground selected the piece on it stays down.
    var picked = selectedCity == 0 ? selectedTile : null;
    LiftPiece(picked);
    ShowFamily(state, picked, selectedCity != 0 ? selectedTile : null, [.. attackTargets.Select(target => target.Position), .. threat?.Targets ?? []]);
    if (selectedCity != 0) OutlineTerritory(state, selectedCity);

    var selected = selectedTile is { } at && state.IsInside(at) ? state.Troops[at] : default;
    var naval = selected.IsValid() && ModelLibrary.IsNavalUnit(selected.Type);
    var converts = selected.IsValid() && state.Troops[selected.Type].Skills.HasSkill(Skill.Convert);

    if (selectedTile is { } sel && state.IsInside(sel)) {
      LayMarker("markers/select", "select", _selectColor, TileTop(state, sel), sel);
    }

    foreach (var pos in reachableTiles) {
      if (!state.IsInside(pos)) continue;
      var tile = state.Grid[pos];
      var place = StandingPlace(state, pos, naval);
      if (selected.IsValid() && state.EmbarksAt((int)selected.Player, selected.Type, pos)) {
        LayMarker("markers/embark", "move", _embarkColor, StandingPlace(state, pos, naval: true), pos);
      }
      else {
        LayMarker("markers/move", "move", naval && TroopMovement.IsLanding(tile, state.GetOverlay(pos)) ? _disembarkColor : _moveColor, place, pos);
      }
    }

    foreach (var target in attackTargets) {
      if (!state.IsInside(target.Position)) continue;
      var place = StandingPlace(state, target.Position);
      if (target.Drenches) {
        LayMarker("markers/drench", "still", _waterColor, place, target.Position);
      }
      else if (IsInfiltration(state, selected)) {
        LayMarker("markers/infiltrate", "dagger", _magicColor, TileTop(state, target.Position), target.Position);
      }
      else {
        LayMarker(converts ? "markers/convert" : "markers/attack", "target", converts ? _magicColor : _attackColor, place, target.Position);
      }
    }

    foreach (var pos in aims ?? []) LayMarker("markers/attack", "target", _iceColor, StandingPlace(state, pos), pos);
    if (threat == null) return;
    foreach (var pos in threat.Reach) LayMarker("markers/move", "move", _threatColor, StandingPlace(state, pos, naval), pos);
    foreach (var pos in threat.Targets) LayMarker(converts ? "markers/convert" : "markers/attack", "target", converts ? _magicColor : _attackColor, StandingPlace(state, pos), pos);
  }

  public void SetHoveredTile(Vector2I? tile) {
    EnsureInitialized();
    if (tile is { } next && next != _hoveredTile && _lastState is { } state) Strum(state, next);
    _hoveredTile = tile;
    if (_hoverFrame == null || !IsInstanceValid(_hoverFrame)) return;

    _hoverFrame.Visible = tile is { } pos && _lastState != null && _lastState.IsInside(pos);
    if (_hoverFrame.Visible) _hoverFrame.Position = TileTop(_lastState!, tile!.Value) + new Vector3(0f, MARKER_OFFSET, 0f);
  }

  public void SetAttackPreview(ClientGameState state, AttackTargetInfo? preview) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureInitialized();
    if (_badges == null) return;

    _badges.ClearForecast();
    if (preview is not { Drenches: false } info || !state.IsInside(info.Position)) return;

    var from = _selectedTile is { } sel && state.IsInside(sel) ? sel : (Vector2I?)null;
    var attacker = from is { } a ? state.Troops[a] : default;
    if (IsInfiltration(state, attacker)) {
      Forecast(state, info.Position, "Infiltrate", UiTheme.Magic);
      return;
    }
    if (info is { Converts: true, ExpectedDamage: 0 }) {
      Forecast(state, info.Position, "Convert", info.Imagined ? UiTheme.Sea : UiTheme.Magic);
      return;
    }

    // Red is for what a click would do, blue for what is only a thought.
    var loss = Loss(state.Troops[info.Position].Hp, info.ExpectedDamage, info.KillsTarget);
    Forecast(state, info.Position, info.Converts ? $"{loss}, converted" : loss, info.Imagined ? UiTheme.Sea : info.Converts ? UiTheme.Magic : UiTheme.Danger);
    if (from is { } mine && (info.RetaliationDamage > 0 || info.Imagined)) Forecast(state, mine, Loss(attacker.Hp, info.RetaliationDamage, info.KillsAttacker), UiTheme.Walnut);
  }

  private static string Loss(uint health, uint damage, bool dies) => damage == 0 && !dies ? $"{health}" : $"{health} → {(dies || damage >= health ? 0 : health - damage)}";

  private void Forecast(ClientGameState state, Vector2I pos, string text, Color color) =>
    _badges?.Forecast(pos, StandingPlace(state, pos) + new Vector3(0f, PieceTop(state, pos) + 0.12f, 0f), text, color);

  internal bool TryGetTileSurfaceY(Vector2I pos, out float topY) {
    var known = _lastState != null && _lastState.IsInside(pos);
    topY = known ? TileTop(_lastState!, pos).Y : LAND_TOP_Y;
    return known;
  }

  // Setup -----------------------------------------------------------------------------------------------------

  private void EnsureInitialized() {
    if (_initialized) return;

    var stage = GetNodeOrNull<RoomLight>("Stage");
    if (stage == null) {
      stage = GD.Load<PackedScene>(STAGE_SCENE).Instantiate<RoomLight>();
      stage.Name = "Stage";
      AddChild(stage);
    }
    (_room, _lamp) = (stage, stage.GetNode<DirectionalLight3D>("Lamp"));
    if (Settings.Instance is { } settings) {
      settings.Changed += FollowSettings;
      FollowSettings();
    }
    if (stage.GetNode<MeshInstance3D>("Table/surface") is { MaterialOverride: ShaderMaterial cloth } table) {
      _tableMaterial = (ShaderMaterial)cloth.Duplicate();
      table.MaterialOverride = _tableMaterial;
      _room.Cloth = _tableMaterial;
      (_table, _tableSize) = (stage.GetNode<Node3D>("Table"), table.GetAabb().Size.X);
    }

    _sceneryRoot = EmptyGroup("Scenery");
    _tilesRoot = EmptyGroup("Tiles");
    _troopsRoot = EmptyGroup("Troops");
    _highlightsRoot = EmptyGroup("Highlights");
    _hoverRoot = EmptyGroup("Hover");
    _effectsRoot = EmptyGroup("Effects");
    _scenery = new ModelBatcher(_sceneryRoot, LoadMaterial(SCENERY_MATERIAL), IsometricCamera.View, -_lamp.Transform.Basis.Z);
    _moving = new ModelBatcher(EmptyGroup("Moving"), LoadMaterial(SCENERY_MATERIAL), IsometricCamera.View, -_lamp.Transform.Basis.Z);
    _room.Turned += FollowLight;
    Things = GetNodeOrNull<TableTop>("Things") ?? new TableTop(_models, _room) { Name = "Things" };
    if (Things.GetParent() == null) AddChild(Things);
    _room.Glanced += Things.Refresh;
    Things.YearBegan += TossForEverybody;

    _badges = GetNodeOrNull<BoardBadges>("Badges");
    if (_badges == null) {
      _badges = new BoardBadges { Name = "Badges", Layer = 5 };
      AddChild(_badges);
    }

    _hoverFrame = _models["markers/hover"].Place(_hoverColor, material: MarkerMaterial("still"), castShadow: false);
    _hoverFrame.Visible = false;
    _hoverRoot.AddChild(_hoverFrame);
    _initialized = true;
  }

  private Node3D EmptyGroup(string name) {
    var group = GetNodeOrNull<Node3D>(name);
    if (group == null) {
      group = new Node3D { Name = name };
      AddChild(group);
    }
    ClearChildren(group);
    return group;
  }

  private static void ClearChildren(Node parent) {
    foreach (var child in parent.GetChildren()) {
      parent.RemoveChild(child);
      child.QueueFree();
    }
  }

  private Material LoadMaterial(string path) {
    if (!_materials.TryGetValue(path, out var material)) _materials[path] = material = GD.Load<Material>(path);
    return material;
  }

  private Material MarkerMaterial(string motion) => LoadMaterial($"{MARKER_MATERIALS}{motion}.tres");

  private void LayMarker(string model, string motion, Color color, Vector3 place, Vector2I tile) {
    var marker = _models[model].Place(color, material: MarkerMaterial(motion), castShadow: false);
    marker.Position = place + new Vector3(0f, MARKER_OFFSET, 0f);
    _highlightsRoot.AddChild(marker);
    if (_lastState is not { } state || !IsInTheAir(state.Grid.GridPositionToIndex(tile))) return;
    marker.Visible = false;
    _waiting.Add((state.Grid.GridPositionToIndex(tile), marker));
  }

  /// <summary>
  /// Colors the land of one city and runs a golden rail around it, so that it can be told from the cities next to it
  /// even when they have the same owner.
  /// </summary>
  private void OutlineTerritory(ClientGameState state, uint cityId) {
    bool Belongs(Vector2I pos) => state.IsInside(pos) && IsShown(state, pos) && state.Grid[pos].City == (int)cityId && state.Grid[pos].Owner > 0;
    foreach (var pos in state.TerritoryOf(cityId)) {
      if (!IsShown(state, pos)) continue;
      LayLandMark("markers/land", "land", TileTop(state, pos) + new Vector3(0f, LAND_MARK_RISE, 0f), color: _landColor);
      LayRails(state, pos, Belongs);
    }
  }

  /// <summary>
  /// Golden rails on the sides of a tile where something ends, with posts at the corners. Whatever stands in front covers them: they
  /// don't shine through it, or they would go across the faces of the pieces.
  /// </summary>
  private void LayRails(ClientGameState state, Vector2I pos, Func<Vector2I, bool> belongs) {
    var top = TileTop(state, pos);
    for (var i = 0; i < 4; i++) {
      var (dir, side) = (_cardinalDirs[i], _cardinalDirs[(i + 1) % 4]);
      var (edge, next) = (!belongs(pos + dir), !belongs(pos + side));
      if (edge) LayLandMark("markers/land_edge", "solid", top, i * 90f);
      if ((edge && next) || (!edge && !next && !belongs(pos + dir + side)))
        LayLandMark("markers/land_post", "solid", top + new Vector3((dir.X + side.X) * RAIL, 0f, (dir.Y + side.Y) * RAIL));
    }
  }

  private void LayLandMark(string model, string look, Vector3 place, float yaw = 0f, Color? color = null) {
    var mark = _models[model].Place(color ?? _selectColor, material: MarkerMaterial(look), castShadow: false);
    mark.Position = place;
    mark.RotationDegrees = new Vector3(0f, yaw, 0f);
    _highlightsRoot.AddChild(mark);
  }

  // Where things are -------------------------------------------------------------------------------------------

  /// <summary>The paint of somebody in the match on the table.</summary>
  private Color ColorOf(uint player) => _lastState?.ColorOf(player) ?? TechCatalog.SeatColor(player);

  private static Vector3 TileOrigin(Vector2I pos) => new(pos.X * TILE_SIZE, 0f, pos.Y * TILE_SIZE);

  /// <summary>How high a tile is: the sea is as high above flooded land as everywhere else.</summary>
  private float TopY(ClientGameState state, Vector2I pos) => IsWet(state, pos) ? WATER_TOP_Y : TileTopY(state.Grid[pos].Kind);

  private static float TileTopY(TileKind kind) => kind switch {
    TileKind.Water => WATER_TOP_Y,
    TileKind.Ocean => OCEAN_TOP_Y,
    _ => LAND_TOP_Y,
  };

  /// <summary>Whether a tile has been turned over: known tiles wait for the explorer who is on its way to them.</summary>
  private bool IsShown(ClientGameState state, Vector2I pos) =>
    state.IsTileExplored(pos) && !_veiled.Contains(state.Grid.GridPositionToIndex(pos));

  private Vector3 TileTop(ClientGameState state, Vector2I pos) =>
    TileOrigin(pos) + new Vector3(0f, IsShown(state, pos) ? TopY(state, pos) : LAND_TOP_Y, 0f);

  private static bool IsSea(TileKind kind) => kind is TileKind.Water or TileKind.Ocean;

  /// <summary>Agents slip into enemy cities instead of attacking them.</summary>
  private static bool IsInfiltration(ClientGameState state, TroopData attacker) =>
    attacker.IsValid() && state.Troops[attacker.Type].Skills.HasSkill(Skill.Infiltrate);

  /// <summary>Where the pier of a port begins: on dry land, or on whatever land there is.</summary>
  private static Vector2I? PortLandDirection(ClientGameState state, Vector2I pos) {
    Vector2I? wet = null;
    foreach (var dir in _cardinalDirs) {
      var next = pos + dir;
      if (!state.IsInside(next) || !TroopMovement.IsGround(state.Grid[next])) continue;
      if (state.GetOverlay(next) != TileOverlay.Flooded) return dir;
      wet ??= dir;
    }
    return wet;
  }

  /// <summary>Rotation that turns the model's +Z towards a direction of the grid.</summary>
  private static float YawTowards(Vector2I dir) => Mathf.Atan2(dir.X, dir.Y);

  private static uint HashTile(int x, int y) {
    var hash = unchecked((uint)((x * 73856093) ^ (y * 19349663)) ^ 0x9E3779B9u);
    hash = unchecked((hash ^ (hash >> 15)) * 0x85EB_CA77u);
    return hash ^ (hash >> 13);
  }

  /// <summary>Repeatable random number between 0 and 1 for a tile.</summary>
  private static float Chance(uint hash, int salt) {
    var mixed = unchecked((hash + ((uint)salt * 0x27D4EB2Du)) * 0x9E3779B1u);
    mixed = unchecked((mixed ^ (mixed >> 15)) * 0x85EB_CA77u);
    mixed ^= mixed >> 13;
    return (mixed & 0xFFFFFFu) / 16777216f;
  }
}
