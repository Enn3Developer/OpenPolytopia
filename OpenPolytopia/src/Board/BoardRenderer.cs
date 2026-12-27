namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// A match on the table: tray, tiles, scenery and pieces, all taken from the model files in <c>assets/models</c>. Light, table and room come from
/// <c>assets/stage/stage.tscn</c>.
/// <para>Every part looks after itself. This puts them together, tells them how the match is, and lets time go by.</para>
/// </summary>
public partial class BoardRenderer : Node3D {
  private const string STAGE_SCENE = "res://assets/stage/stage.tscn";
  private const float TABLE_SPAN = 4.4f;
  /// <summary>As many times faster than usual nobody can follow what happens any more.</summary>
  private const float BLUR = 8f;
  private const int BADGES_LAYER = 5;

  private readonly DirectionalLight3D _lamp;
  private readonly Node3D _table;
  private readonly ShaderMaterial _cloth;
  private readonly float _tableSize;
  private readonly HashSet<uint> _changed = [];
  private readonly ITileShow[] _shows;

  internal ClientGameState? State { get; private set; }
  /// <summary>The size of the board that lies there: not the one of the match any more, when another one begins.</summary>
  internal uint WorldSize { get; private set; }
  /// <summary>Seconds that have gone by on the board, as long as something was going on there.</summary>
  internal double Clock { get; private set; }

  /// <summary>How many times faster than usual everything moves. When it is too fast to read, nothing is written.</summary>
  public float Pace { get; set; } = 1f;
  internal bool IsTooFast => Pace >= BLUR;

  /// <summary>Something can be heard: what, and how much of it.</summary>
  internal event Action<Noise, float>? Heard;

  internal ModelLibrary Models { get; } = new();
  internal Materials Materials { get; } = new();
  internal RoomLight Room { get; }
  /// <summary>What there is on the table around the board.</summary>
  public TableTop Things { get; }
  internal BoardBadges Badges { get; } = new() { Name = "Badges", Layer = BADGES_LAYER };
  internal Node3D TroopsRoot { get; }

  internal Sight Sight { get; }
  internal Effects Effects { get; }
  internal Markers Markers { get; }
  internal CitySigns Signs { get; }

  internal Placer Placer { get; }
  internal Landscape Landscape { get; }
  internal Nature Nature { get; }
  internal Buildings Buildings { get; }
  internal Roads Roads { get; }
  internal TradeRoutes Trade { get; }

  internal Discovery Discovery { get; }
  internal Tides Tides { get; }
  internal Frost Frost { get; }
  internal Worksites Works { get; }
  internal Bellflowers Bells { get; }
  internal Smoke Smoke { get; }

  internal Pieces Pieces { get; }
  internal Figurines Figurines { get; }
  internal Dials Dials { get; }
  internal Moves Moves { get; }
  internal Fights Fights { get; }
  internal Centipedes Centipedes { get; }
  internal IceBreaker Ice { get; }
  internal Explorers Explorers { get; }
  internal Settlers Settlers { get; }
  internal Endings Endings { get; }

  public BoardRenderer() {
    Room = GD.Load<PackedScene>(STAGE_SCENE).Instantiate<RoomLight>();
    Room.Name = "Stage";
    AddChild(Room);
    _lamp = Room.GetNode<DirectionalLight3D>("Lamp");
    var surface = Room.GetNode<MeshInstance3D>("Table/surface");
    surface.MaterialOverride = Room.Cloth = _cloth = (ShaderMaterial)surface.MaterialOverride.Duplicate();
    (_table, _tableSize) = (Room.GetNode<Node3D>("Table"), surface.GetAabb().Size.X);

    ModelBatcher Batch(string name) => new(Group(name), Materials.Scenery, IsometricCamera.View, -_lamp.Transform.Basis.Z);
    var scenery = Batch("Scenery");
    TroopsRoot = Group("Troops");
    var (highlights, hover, effects) = (Group("Highlights"), Group("Hover"), Group("Effects"));
    Placer = new Placer(this, scenery, Batch("Moving"));
    AddChild(Things = new TableTop(Models, Room) { Name = "Things" });
    AddChild(Badges);

    (Sight, Effects, Markers, Signs) = (new Sight(this), new Effects(this, effects), new Markers(this, highlights, hover), new CitySigns(this));
    (Landscape, Nature, Buildings, Roads, Trade) = (new Landscape(this), new Nature(this), new Buildings(this), new Roads(this), new TradeRoutes(this));
    (Discovery, Tides, Frost, Works, Bells, Smoke) = (new Discovery(this), new Tides(this), new Frost(this), new Worksites(this), new Bellflowers(this), new Smoke(this));
    (Pieces, Figurines, Dials, Moves, Fights, Centipedes) = (new Pieces(this), new Figurines(this), new Dials(this), new Moves(this), new Fights(this), new Centipedes(this));
    (Ice, Explorers, Settlers, Endings) = (new IceBreaker(this), new Explorers(this), new Settlers(this), new Endings(this));
    _shows = [Discovery, Tides, Frost, Works, Bells, Smoke];
    Things.YearBegan += Endings.TossForEverybody;
  }

  private Node3D Group(string name) {
    var group = new Node3D { Name = name };
    AddChild(group);
    return group;
  }

  public override void _EnterTree() {
    Room.Turned += FollowLight;
    Room.Glanced += Things.Refresh;
    if (Settings.Instance is not { } settings) return;
    settings.Changed += FollowSettings;
    FollowSettings();
  }

  public override void _Ready() => SetProcess(false);

  public override void _ExitTree() {
    if (Settings.Instance is { } settings) settings.Changed -= FollowSettings;
    Room.Turned -= FollowLight;
    Room.Glanced -= Things.Refresh;
    Effects.Empty();
    Endings.Clear();
    Models.Clear();
    Materials.Clear();
    State = null;
  }

  // The room -----------------------------------------------------------------------------------------------------------------------------

  private void FollowSettings() {
    if (Settings.Instance is { } settings) _lamp.ShadowEnabled = !settings.Lighter;
  }

  /// <summary>Shadows fall on another side: somebody who isn't on screen may cast one there now.</summary>
  private void FollowLight() {
    foreach (var batch in (ModelBatcher[])[Placer.Scenery, Placer.Moving]) batch.TurnLight(Room.Direction);
    Buildings.LightTheLamps();
    if (State is { } state) Landscape.Rebuild(state);
  }

  /// <summary>Lays the cloth for a board. The table goes on until its light has died, however big the board is.</summary>
  internal void SetTheTable(uint worldSize) {
    var span = worldSize * BoardSpace.TILE_SIZE;
    var middle = (span - BoardSpace.TILE_SIZE) * 0.5f;
    _cloth.SetShaderParameter("center", new Vector2(middle, middle));
    _cloth.SetShaderParameter("reach", span * 0.7071f);
    var size = Mathf.Max(1f, span * TABLE_SPAN / _tableSize);
    _table.Transform = new Transform3D(Basis.FromScale(new Vector3(size, 1f, size)), new Vector3(middle, _table.Position.Y, middle));
    Things.Lay(worldSize);
  }

  /// <summary>
  /// Tells which part of the plane of an <see cref="IsometricCamera"/> is on screen: the rest of the board stays home. Until
  /// somebody does, all of it is drawn.
  /// </summary>
  internal void ShowOnly(Rect2? screen) {
    Placer.Scenery.ShowOnly(screen);
    Placer.Moving.ShowOnly(screen);
  }

  /// <summary>Keeps the shadows as sharp as possible: they only need to reach the far end of what is on screen.</summary>
  public void UpdateShadowFrustum(float cameraSize) => _lamp.DirectionalShadowMaxDistance = IsometricCamera.FarthestGround(cameraSize);

  /// <summary>Shows or hides everything written over the board.</summary>
  public void ShowLabels(bool isShown) => Badges.Visible = isShown;

  /// <summary>The paint of somebody in the match on the table.</summary>
  internal Color ColorOf(uint player) => State?.ColorOf(player) ?? TechCatalog.SeatColor(player);

  internal void Make(Noise noise, float value = 0f) => Heard?.Invoke(noise, value);

  // The match ----------------------------------------------------------------------------------------------------------------------------

  /// <summary>Lays the whole match, as if somebody had just come into the room.</summary>
  public void RenderFull(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    (State, WorldSize) = (state, state.WorldSize);

    Badges.ClearAll();
    TroopsRoot.RemoveChildren();
    Markers.Clear();
    Pieces.Clear();
    Centipedes.Clear();
    Tides.ForgetWhoBringsWater();
    Explorers.CallBack();
    Endings.Clear();
    Stop();

    Sight.Remember(state);
    Tides.Watch(state, animate: false);
    Bells.Grow(state);
    Smoke.Watch(state, animate: false);

    Landscape.Rebuild(state);
    if (IsProcessing()) LayMovingThings(state);
    for (var i = 0u; i < state.WorldSize * state.WorldSize; i++) Signs.Hang(state, i);
    Pieces.Sync(state, animateArrivals: false);
    Markers.HoverAgain();
  }

  /// <summary>Something has changed: whatever can be seen of it happens in front of the player.</summary>
  public void RefreshTiles(ClientGameState state, IEnumerable<uint> changedIndices) {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(changedIndices);
    if (state.WorldSize != WorldSize) {
      RenderFull(state);
      return;
    }

    State = state;
    _changed.Clear();
    _changed.UnionWith(changedIndices.Where(index => index < state.WorldSize * state.WorldSize));
    // Tiles that were face down until now are turned over in front of the player.
    var found = Sight.LookAgain(state, _changed);
    // Whoever gets to a tile that is still in the air needs it down now.
    foreach (var index in _changed) {
      if (state.Troops[index].IsValid()) Discovery.PutDown(index);
    }
    Discovery.TurnOver(state, found);
    Tides.Watch(state);
    Smoke.Watch(state);

    foreach (var index in _changed) Signs.Hang(state, index);

    Landscape.Rebuild(state);
    // Right now: what has just been picked up can't be missing until the next frame.
    if (IsProcessing()) LayMovingThings(state);
    Pieces.Sync(state, animateArrivals: true);
    Markers.HoverAgain();
  }

  // Time ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Something has begun to move.</summary>
  internal void Wake() => SetProcess(true);

  /// <summary>Whether somebody looks after a tile because it's moving.</summary>
  internal bool IsMoving(uint index) => Discovery.Holds(index) || Tides.Holds(index) || Frost.Holds(index) || Works.Holds(index);

  public override void _Process(double delta) {
    if (State is not { } state) {
      SetProcess(false);
      return;
    }
    Clock += delta * Pace;
    var isDone = false;
    foreach (var show in _shows) isDone |= show.GoOn(state);
    if (isDone) Landscape.Rebuild(state);
    LayMovingThings(state);
    if (!_shows.Any(show => show.IsBusy)) SetProcess(false);
  }

  /// <summary>Lays all the tiles that are moving, wherever they are now.</summary>
  internal void LayMovingThings(ClientGameState state) {
    Placer.Moving.Begin();
    foreach (var show in _shows) show.Lay(state);
    Placer.CommitMoving();
  }

  /// <summary>Stops everything where it is, without waiting for the end.</summary>
  private void Stop() {
    foreach (var show in _shows) show.Forget();
    Placer.Moving.Begin();
    Placer.CommitMoving();
    SetProcess(false);
  }
}
