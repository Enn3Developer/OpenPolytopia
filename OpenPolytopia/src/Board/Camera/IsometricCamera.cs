namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The camera over the table. It always looks at it from the same side; the player moves it over the board and brings it closer, and it knows which tile
/// they mean. Where it is and where it's going is up to its <see cref="CameraRig"/>, what the pointer holds on to is up to its <see cref="Grip"/>.
/// </summary>
public partial class IsometricCamera : Node3D {
  private const float DISTANCE = 36f, PITCH = -40f, YAW = 45f;
  /// <summary>Where it's looking when there is no board.</summary>
  private const float NO_BOARD_Y = 0.25f;
  /// <summary>Room for what stands tall on the board, or is up in the air for a moment.</summary>
  private const float HEADROOM = 2.4f;

  /// <summary>How fast it follows: usually, below a hand that drags it, when somebody turns the wheel, and when nobody is in a hurry.</summary>
  private const float PAN_SPEED = 12f, DRAG_SPEED = 26f, ZOOM_SPEED = 11f, STROLL_SPEED = 2.4f;
  private const float WHEEL_STEP = 1.12f, KEY_ZOOM = 1.45f, KEY_PAN = 1.05f, TRACKPAD_PAN = 20f, DRAG_THRESHOLD = 7f;
  /// <summary>
  /// How far a hand that rests on the mouse may move it, in pixels: clearly more than during a single click, or the second one would
  /// be somewhere else. When tiles are small it's this much of one, or whoever goes to the next tile would never get there.
  /// </summary>
  private const float STILL = 16f, STILL_ON_A_TILE = 0.25f;
  /// <summary>When a board is this close to its place, in pixels, nobody notices that it isn't there yet.</summary>
  private const float ALMOST_THERE = 4f;
  /// <summary>It takes this long to aim at where something is now, and not at where it was.</summary>
  private const ulong REACTION_MS = 200;
  private const float SHADOW_STEP = 0.05f;

  /// <summary>The heights that tiles have: whoever points at one means the highest that is there.</summary>
  private static readonly float[] _levels = [BoardSpace.LAND_TOP_Y, BoardSpace.WATER_TOP_Y, BoardSpace.OCEAN_TOP_Y];

  private readonly CameraShake _shake = new();
  private readonly Vector3 _rest;
  private uint _worldSize;
  private (Vector3 Place, float Size) _shown;
  private float _shadowsFor = -1f;
  private (BoardRenderer? Board, Vector3 Place, float Size, Vector2 Screen, bool Current) _told;

  private MouseButtonMask _pressed;
  private bool _isDragging, _isHand;
  private Vector2 _pressedAt, _draggedTo;
  /// <summary>Whether it's going somewhere on its own. Whoever moves it gets it back.</summary>
  private bool _isStrolling;
  /// <summary>Whether it goes where somebody has sent it.</summary>
  private bool _isSent;
  /// <summary>Whether it goes somewhere without having been asked, and when it was still on its way.</summary>
  private bool _slides;
  private ulong _slidAt;
  private Vector2I? _hovered;

  public Camera3D Camera { get; }
  internal CameraRig Rig { get; } = new();
  internal Grip Grip { get; } = new();

  /// <summary>The board below it. Without anybody else it takes the one next to it.</summary>
  public BoardRenderer? Board { get; set; }

  /// <summary>Which way it looks, always the same.</summary>
  public static Basis View { get; } = Basis.FromEuler(new Vector3(Mathf.DegToRad(PITCH), Mathf.DegToRad(YAW), 0f));

  /// <summary>Whether the arrows move the camera, as the letters do.</summary>
  public bool PansWithArrows { get; set; } = true;

  public event Action<Vector2I>? OnTileClicked;
  public event Action<Vector2I?>? OnTileHovered;

  /// <summary>Whether the board has moved by itself so recently that somebody can still be aiming at where things were before.</summary>
  public bool HasJustSlid => _slidAt != 0 && Time.GetTicksMsec() - _slidAt < REACTION_MS;

  /// <summary>Whether the pointer is a hand, because there is something to touch below it.</summary>
  internal bool IsHand => _isHand;

  public IsometricCamera() {
    _rest = new Vector3(0f, NO_BOARD_Y, 0f) + (View.Z * DISTANCE);
    AddChild(Camera = new Camera3D { Name = "Camera", Projection = Camera3D.ProjectionType.Orthogonal, Far = 90f, Basis = View, Position = _rest, Current = true });
  }

  public override void _Ready() {
    Board ??= GetParent()?.GetChildren().OfType<BoardRenderer>().FirstOrDefault();
    Rig.StartFrom(Position, Rig.Size);
    Rig.Goal = Position;
    Look();
  }

  public override void _ExitTree() => PointAt(null);

  // Where it looks -------------------------------------------------------------------------------------------------------------------

  /// <summary>Another board lies below it.</summary>
  public void ConfigureBounds(uint worldSize) {
    _worldSize = worldSize;
    Rig.Fit(worldSize);
    Look();
  }

  private static Vector3 PlaceOf(Vector2I tile) => new Vector3(tile.X, 0f, tile.Y) * BoardSpace.TILE_SIZE;

  public void FocusOnTile(Vector2I tile, bool instant = false) {
    if (Grip.Tile is { } held && held != tile) Grip.LetGo();
    (_slides, _isSent) = (false, true);
    Rig.Goal = PlaceOf(tile);
    if (!instant) return;
    Rig.StartFrom(Rig.Goal, Rig.Size);
    Look();
  }

  /// <summary>
  /// Goes slowly to where the whole board can be seen. If it's too big for that, the pieces on it would be too small: then it
  /// goes to a tile.
  /// </summary>
  public void StepBack(float above, float below, Vector2I tile) {
    var (size, middle) = WholeBoard(above, below);
    var most = Mathf.Min(size, CameraRig.FARTHEST);
    Rig.Allow(most);
    Rig.GoalSize = Mathf.Max(Rig.GoalSize, most);
    Rig.Goal = size <= CameraRig.FARTHEST ? middle : PlaceOf(tile);
    _isStrolling = true;
  }

  /// <summary>The other way round: from the whole board, or as much of it as makes sense, slowly closer to a tile.</summary>
  public void LeanIn(Vector2I tile) {
    var (size, middle) = WholeBoard(0.1f, 0.05f);
    var most = Mathf.Min(size, CameraRig.FARTHEST);
    Rig.Allow(most);
    Rig.StartFrom(size <= CameraRig.FARTHEST ? middle : PlaceOf(tile), most);
    (Rig.GoalSize, Rig.Goal) = (CameraRig.USUAL, PlaceOf(tile));
    (_isStrolling, _slides) = (true, true);
    Look();
  }

  /// <summary>Steps back until the whole board is on screen, with some room left free above and below it.</summary>
  public void ShowWholeBoard(float above, float below) {
    var (size, middle) = WholeBoard(above, below);
    Rig.Allow(size);
    (Rig.GoalSize, Rig.Goal) = (size, middle);
    Rig.Arrive();
    Look();
  }

  /// <summary>How big the view has to be for the whole board, and what has to be in its middle.</summary>
  private (float Size, Vector3 Middle) WholeBoard(float above, float below) {
    var screen = Screen;
    // From its corner a board looks like a diamond, as wide as its diagonal.
    var diagonal = ((_worldSize * BoardSpace.TILE_SIZE) + 1.2f) * Mathf.Sqrt2;
    var pitch = Mathf.Sin(Mathf.DegToRad(-PITCH));
    var size = Mathf.Max(diagonal * screen.Y / screen.X, ((diagonal * pitch) + 0.8f) / (1f - above - below));
    // The board goes up on screen when the camera looks at a point closer to it.
    var middle = ((_worldSize - 1f) * BoardSpace.TILE_SIZE * 0.5f) + ((below - above) * 0.5f * size / pitch / Mathf.Sqrt2);
    return (size, new Vector3(middle, 0f, middle));
  }

  /// <summary>Slides over the board until a tile comes out from below the card that has opened over it, as far as it has to and no more.</summary>
  /// <param name="tile">What somebody wants to see.</param>
  /// <param name="cards">What has opened.</param>
  /// <param name="others">Where else it couldn't be seen.</param>
  /// <returns>Whether the board moves.</returns>
  public bool Uncover(Vector2I tile, IReadOnlyCollection<Rect2> cards, IReadOnlyCollection<Rect2> others) {
    var screen = GetViewport().GetVisibleRect();
    var scale = screen.Size.Y / Rig.GoalSize;
    var middle = (screen.Size * 0.5f) + (ModelBatcher.OnScreen(View, PlaceOf(tile) - Rig.Goal) * new Vector2(scale, -scale));
    if (WayOut.Find(middle, scale, screen, cards, others) is not { } way) return false;
    var before = Rig.Goal;
    Pan(-way);
    if (Rig.Goal.IsEqualApprox(before)) return false;
    _slides = true;
    Grip.Follow();
    return true;
  }

  /// <summary>A blow that makes the table tremble.</summary>
  public void Shake(float strength = 0.08f, float duration = 0.16f) => _shake.Add(strength, duration);

  // Every frame ----------------------------------------------------------------------------------------------------------------------

  public override void _Process(double delta) {
    var seconds = (float)delta;
    if (seconds <= 0f) return;
    if (Input.IsAnythingPressed()) {
      _isStrolling = false;
      HearKeys(seconds);
    }
    Rig.GoOn(seconds, _isStrolling ? STROLL_SPEED : IsPanning ? DRAG_SPEED : PAN_SPEED, _isStrolling ? STROLL_SPEED : ZOOM_SPEED);
    if (_slides) {
      if (Rig.Left * Screen.Y / Rig.Size > ALMOST_THERE) _slidAt = Math.Max(1, Time.GetTicksMsec());
      else _slides = false;
    }
    Look(_shake.IsGoingOn ? _shake.GoOn(seconds) : null);
  }

  private bool IsPanning => _isDragging || (_pressed & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0;

  private Vector2 Screen => GetViewport().GetVisibleRect().Size;

  /// <summary>Brings the lens to where the rig is, and lets the board know what is on screen now.</summary>
  /// <param name="shake">How far it trembles to the side, if it does.</param>
  private void Look(Vector2? shake = null) {
    if (_shown != (Rig.Place, Rig.Size)) {
      _shown = (Rig.Place, Rig.Size);
      (Position, Camera.Size) = _shown;
      // A tight depth range gives the shadow map to what is actually on screen.
      Camera.Near = Mathf.Max(1f, DISTANCE - GroundDepth(Rig.Size) - HEADROOM);
    }
    if (!IsInsideTree()) return;
    Camera.Position = _rest + (shake is { } off ? Aside(off) : Aside(ToWholePixels()));
    TellBoard();
  }

  private static Vector3 Aside(Vector2 way) => (View.X * way.X) + (View.Y * way.Y);

  /// <summary>
  /// The board moves by whole pixels of the screen, however slowly somebody drags it: thin lines don't shimmer, and whatever hangs over
  /// it can keep up without a tremble. Nobody can see the difference to where it should be.
  /// </summary>
  private Vector2 ToWholePixels() {
    var pixels = Screen.Y * PixelsPerUnit(GetViewport());
    if (pixels < 1f) return Vector2.Zero;
    var (pixel, place) = (Rig.Size / pixels, ModelBatcher.OnScreen(View, GlobalPosition));
    return ((place / pixel).Round() * pixel) - place;
  }

  /// <summary>
  /// Lets the board know what is on screen whenever that changes, so that it can leave out the rest. If somebody else is
  /// filming, it must leave out nothing.
  /// </summary>
  private void TellBoard() {
    if (Board is not { } board || !IsInstanceValid(board)) return;
    if (_shadowsFor < 0f || Mathf.Abs(Rig.Size - _shadowsFor) > SHADOW_STEP) board.UpdateShadowFrustum(_shadowsFor = Rig.Size);
    var (place, screen) = (Camera.GlobalPosition, Screen);
    var now = (board, place, Rig.Size, screen, Camera.Current);
    if (_told == now || screen.Y < 1f) return;
    _told = now;
    var size = new Vector2(Rig.Size * screen.X / screen.Y, Rig.Size);
    board.ShowOnly(Camera.Current ? new Rect2(ModelBatcher.OnScreen(View, place) - (size * 0.5f), size) : null);
  }

  /// <summary>How many pixels of the screen there are for every unit that the interface is measured in.</summary>
  public static float PixelsPerUnit(Viewport viewport) => Mathf.Max(0.1f, viewport.GetStretchTransform().Scale.Y);

  /// <summary>How far from the lens the ground at the top edge of the screen is; nearer ground is at the bottom edge.</summary>
  public static float FarthestGround(float size) => DISTANCE + GroundDepth(size);
  private static float GroundDepth(float size) => (size * 0.5f / Mathf.Tan(Mathf.DegToRad(-PITCH))) + 2f;

  // Hands ------------------------------------------------------------------------------------------------------------------------------

  private float Still => Mathf.Min(STILL, STILL_ON_A_TILE * BoardSpace.TILE_SIZE * Screen.Y / Rig.Size);

  /// <summary>It has to know at once when the pointer goes away, before anything that lies over the board hears of it.</summary>
  public override void _Input(InputEvent @event) {
    if (@event is InputEventMouse mouse) Grip.Move(mouse.Position, Still);
  }

  public override void _UnhandledInput(InputEvent @event) {
    if (@event is InputEventMouseButton or InputEventGesture) _isStrolling = false;
    var isTaken = @event switch {
      InputEventMouseButton { Pressed: true } button => Press(button),
      InputEventMouseButton button => Release(button),
      InputEventMouseMotion motion => Move(motion.Position),
      InputEventMagnifyGesture { Factor: > 0.01f } pinch => Zoom(1f / Mathf.Clamp(pinch.Factor, 0.5f, 2.0f)),
      InputEventPanGesture pan => Slide(pan.Delta * TRACKPAD_PAN),
      _ => false,
    };
    if (isTaken) GetViewport().SetInputAsHandled();
  }

  /// <summary>Comes closer, or goes away: how much more of the table is on screen then.</summary>
  private bool Zoom(float factor) {
    Rig.GoalSize *= factor;
    return true;
  }

  private bool Slide(Vector2 way) {
    Pan(way);
    // Whoever moves the board that far below the pointer is aiming, too.
    Grip.Slip(way, Still);
    return true;
  }

  private bool Press(InputEventMouseButton button) {
    var notches = button.Factor > 0f ? button.Factor : 1f;
    switch (button.ButtonIndex) {
      case MouseButton.WheelUp: return Zoom(Mathf.Pow(WHEEL_STEP, -notches));
      case MouseButton.WheelDown: return Zoom(Mathf.Pow(WHEEL_STEP, notches));
      case MouseButton.Left when GetViewport().GuiIsDragging(): return false;
      case MouseButton.Left: (_isDragging, _pressedAt) = (false, button.Position); break;
      case not (MouseButton.Right or MouseButton.Middle): return false;
    }
    _pressed |= MaskOf(button.ButtonIndex);
    _draggedTo = button.Position;
    return false;
  }

  private static MouseButtonMask MaskOf(MouseButton button) => (MouseButtonMask)(1 << ((int)button - 1));

  private bool Release(InputEventMouseButton button) {
    var wasClick = button.ButtonIndex == MouseButton.Left && (_pressed & MouseButtonMask.Left) != 0 && !_isDragging && !GetViewport().GuiIsDragging();
    _pressed &= ~MaskOf(button.ButtonIndex);
    if (button.ButtonIndex == MouseButton.Left) _isDragging = false;
    if (!wasClick) return false;
    if (TileAt(button.Position) is not { } tile) return Board?.Things.Touch(Camera.ProjectRayOrigin(button.Position), Camera.ProjectRayNormal(button.Position)) == true;
    OnTileClicked?.Invoke(tile);
    return true;
  }

  private bool Move(Vector2 pointer) {
    if ((_pressed & MouseButtonMask.Left) != 0 && !_isDragging && pointer.DistanceTo(_pressedAt) > DRAG_THRESHOLD) _isDragging = true;
    var way = pointer - _draggedTo;
    _draggedTo = pointer;
    if (IsPanning) {
      Pan(-way);
      return true;
    }
    var hovered = TileAt(pointer);
    if (hovered != _hovered) {
      _hovered = hovered;
      OnTileHovered?.Invoke(hovered);
    }
    PointAt(hovered == null ? Board?.Things.ThingAt(Camera.ProjectRayOrigin(pointer), Camera.ProjectRayNormal(pointer)) : null);
    return false;
  }

  /// <summary>The pointer becomes a hand over what can be touched on the table, and an arrow again after it.</summary>
  private void PointAt(TableThing? thing) {
    if (thing != null == _isHand) return;
    _isHand = !_isHand;
    Input.SetDefaultCursorShape(_isHand ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
  }

  /// <summary>To the right and up on the screen, along the table: that way things look shorter than they are.</summary>
  private static Vector3 OnTheTable(Vector2 way) =>
    (new Vector3(View.X.X, 0f, View.X.Z).Normalized() * way.X) + (new Vector3(View.Y.X, 0f, View.Y.Z).Normalized() * way.Y);

  /// <summary>Moves the camera over the board, so many pixels to the right and down.</summary>
  internal void Pan(Vector2 pixels) {
    if (Screen.Y < 1f) return;
    Rig.Goal += OnTheTable(new Vector2(pixels.X, -pixels.Y / Mathf.Sin(Mathf.DegToRad(-PITCH))) * (Rig.Size / Screen.Y));
    _isSent = false;
  }

  private void HearKeys(float seconds) {
    if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit || Rulebook.IsOpen) return;
    float Pressed(Key letter, Key arrow) => Input.IsKeyPressed(letter) || (PansWithArrows && Input.IsKeyPressed(arrow)) ? 1f : 0f;
    var way = new Vector2(Pressed(Key.D, Key.Right) - Pressed(Key.A, Key.Left), Pressed(Key.W, Key.Up) - Pressed(Key.S, Key.Down));
    if (way != Vector2.Zero) {
      Grip.LetGo();
      _isSent = false;
      Rig.Goal += OnTheTable(way.Normalized()) * Rig.Size * KEY_PAN * seconds;
    }
    if (Input.IsKeyPressed(Key.Equal) || Input.IsKeyPressed(Key.KpAdd)) Zoom(Mathf.Exp(-KEY_ZOOM * seconds));
    else if (Input.IsKeyPressed(Key.Minus) || Input.IsKeyPressed(Key.KpSubtract)) Zoom(Mathf.Exp(KEY_ZOOM * seconds));
  }

  // Which tile -------------------------------------------------------------------------------------------------------------------------

  /// <summary>Which tile somebody means who points there.</summary>
  private Vector2I? TileAt(Vector2 place) => Grip.Covers(place, Still) ? Grip.Tile : PickTile(Ahead(place));

  /// <summary>
  /// Whoever sends the camera to the next unit and clicks at once can't aim at what is rushing past: they know where things are going
  /// to be. That's this place now.
  /// </summary>
  private Vector2 Ahead(Vector2 place) {
    if (!_isSent) return place;
    var way = ModelBatcher.OnScreen(View, Rig.Goal - Rig.Place) * Screen.Y / Rig.Size;
    return place + new Vector2(way.X, -way.Y);
  }

  /// <summary>The tile whose top is there or, at the edge of the land, whose side.</summary>
  internal Vector2I? PickTile(Vector2 place) {
    if (_worldSize == 0) return null;
    if (Board is not { } board) return TileOn(place, NO_BOARD_Y);
    var hits = _levels.Select(level => (Level: level, Tile: TileOn(place, level))).ToList();
    bool Is(Vector2I? tile, Func<float, bool> asHigh) => tile is { } at && board.Sight.TryGetSurface(at, out var top) && asHigh(top);
    return hits.Find(hit => Is(hit.Tile, top => Mathf.IsEqualApprox(top, hit.Level))).Tile
           ?? hits.Skip(1).FirstOrDefault(hit => Is(hit.Tile, top => top > hit.Level)).Tile
           ?? hits.Find(hit => hit.Tile != null).Tile;
  }

  private Vector2I? TileOn(Vector2 place, float height) {
    var (origin, way) = (Camera.ProjectRayOrigin(place), Camera.ProjectRayNormal(place));
    var far = (height - origin.Y) / way.Y;
    if (far < 0f) return null;
    var hit = (origin + (way * far)) / BoardSpace.TILE_SIZE;
    var tile = new Vector2I(Mathf.RoundToInt(hit.X), Mathf.RoundToInt(hit.Z));
    return tile.X >= 0 && tile.X < (int)_worldSize && tile.Y >= 0 && tile.Y < (int)_worldSize ? tile : null;
  }
}
