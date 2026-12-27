namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Smooth Polytopia-style orthographic isometric camera rig with pan, zoom, and tile picking.</summary>
public partial class IsometricCamera : Node3D {
  private const float CAMERA_DISTANCE = 36f;
  private const float CAMERA_PITCH_DEGREES = -40f;
  private const float CAMERA_YAW_DEGREES = 45f;
  private const float PICK_PLANE_Y = 0.25f;
  private const float MIN_ZOOM = 4.0f;
  private const float DEFAULT_ZOOM = 9.5f;
  private const float ZOOM_STEP_FACTOR = 1.12f;
  private const float KEY_ZOOM_SPEED = 1.45f;
  private const float ZOOM_LERP_SPEED = 11f;
  private const float PAN_LERP_SPEED = 12f;
  private const float DRAG_PAN_LERP_SPEED = 26f;
  /// <summary>How fast it goes when nobody is in a hurry.</summary>
  private const float STROLL_SPEED = 2.4f;
  /// <summary>From farther away than this the pieces are too small to be looked at.</summary>
  private const float FARTHEST = 26f;
  private const float KEY_PAN_SPEED_FACTOR = 1.05f;
  private const float TRACKPAD_PAN_SCALE = 20f;
  private const float DRAG_THRESHOLD_PX = 7f;
  /// <summary>Room between a tile and what has just covered it.</summary>
  private const float BESIDE = 10f;
  /// <summary>
  /// How far a hand that rests on the mouse may move it, in pixels: clearly more than during a single click, or the second one would
  /// be somewhere else. When tiles are small it's this much of one, or whoever goes to the next tile would never get there.
  /// </summary>
  private const float STILL = 16f, STILL_ON_A_TILE = 0.25f;
  /// <summary>When a board is this close to its place, in pixels, nobody notices that it isn't there yet.</summary>
  private const float ALMOST_THERE = 4f;
  /// <summary>It takes this long to aim at where something is now, and not at where it was.</summary>
  private const ulong REACTION_MS = 200;
  /// <summary>Two clicks in the same place that are closer to each other than this are a double click.</summary>
  private const ulong DOUBLE_CLICK_MS = 400;
  private const float CONVERGENCE_EPSILON = 0.0005f;
  private const float CONVERGENCE_EPSILON_SQ = CONVERGENCE_EPSILON * CONVERGENCE_EPSILON;
  private const float SHADOW_ZOOM_EPSILON = 0.05f;
  /// <summary>Room for what stands tall on the board, or is up in the air for a moment.</summary>
  private const float HEADROOM = 2.4f;

  private uint _worldSize;
  private float _tileSize = BoardRenderer.TILE_SIZE;
  private float _minZoom = MIN_ZOOM;
  private float _maxZoom = 18f;
  private float _targetSize = DEFAULT_ZOOM;
  private float _cachedSize = DEFAULT_ZOOM;
  private float _lastNotifiedShadowZoom = -1f;
  private (BoardRenderer? Board, Vector3 Place, float Size, Vector2 Screen, bool Current) _told;
  private Vector3 _targetPosition;
  private Vector3 _cachedPosition;
  private Vector2 _minBound;
  private Vector2 _maxBound;

  private bool _leftPressed;
  private bool _rightPressed;
  private bool _middlePressed;
  private bool _isDragging;
  private bool _isHand;
  /// <summary>Whether it's going somewhere on its own. Whoever moves it gets it back.</summary>
  private bool _isStrolling;
  private Vector2 _leftDownPos;
  private Vector2 _lastPointerPos;
  /// <summary>Where the pointer is, also when there is something between it and the board.</summary>
  private Vector2 _pointer;
  /// <summary>
  /// The tile that has been clicked, and where the pointer was. As long as it stays there it means this tile, and not whatever is
  /// below it now: nobody aims at something else without moving. A hand can slip over the edge of a tile, and the board can move
  /// without anybody wanting it: it slides out from below a card, at the beginning of a match the camera is on its way for a while,
  /// and so it is when fingers rest on a trackpad.
  /// </summary>
  private (Vector2I Tile, Vector2 At)? _held;
  /// <summary>Where and when the last click was that has given an order.</summary>
  private (Vector2 At, ulong When)? _counted;
  /// <summary>Whether it goes where somebody has sent it.</summary>
  private bool _isSent;
  /// <summary>Whether it goes somewhere without having been asked, and when it was still on its way.</summary>
  private bool _slides;
  private ulong _slidAt;
  private Vector2I? _hoveredTile;
  private BoardRenderer? _boardRenderer;
  private bool _initialized;

  private Vector3 _baseCameraLocalPos;
  private float _shakeIntensity;
  private float _shakeDuration;
  private float _shakeTimeRemaining;
  private float _shakePhase;
  private bool _shakeActive;

  public Camera3D Camera { get; private set; } = null!;

  /// <summary>Which way it looks, always the same.</summary>
  public static Basis View { get; } = Basis.FromEuler(new Vector3(Mathf.DegToRad(CAMERA_PITCH_DEGREES), Mathf.DegToRad(CAMERA_YAW_DEGREES), 0f));

  /// <summary>Whether the arrows move the camera, as the letters do.</summary>
  public bool PansWithArrows { get; set; } = true;

  public event Action<Vector2I>? OnTileClicked;
  public event Action<Vector2I?>? OnTileHovered;
  /// <summary>The pointer doesn't mean the tile any more that it had clicked.</summary>
  public event Action? OnLetGo;
  public event Action<float>? OnZoomChanged;

  private float Still => Mathf.Min(STILL, STILL_ON_A_TILE * _tileSize * GetViewport().GetVisibleRect().Size.Y / _cachedSize);

  /// <summary>Whether the board has moved by itself so recently that somebody can still be aiming at where things were before.</summary>
  public bool HasJustSlid => _slidAt != 0 && Time.GetTicksMsec() - _slidAt < REACTION_MS;

  public override void _Ready() {
    EnsureInitialized();
  }

  /// <summary>From now on the pointer means this tile, until it moves.</summary>
  public void Hold(Vector2I tile) => _held = (tile, _pointer);

  /// <summary>The click that has just been made was an order.</summary>
  public void CountClick() => _counted = (_pointer, Math.Max(1, Time.GetTicksMsec()));

  /// <summary>Whether a click now would be the other half of the one that has just given an order.</summary>
  public bool IsSameClick => _counted is { } counted && Time.GetTicksMsec() - counted.When < DOUBLE_CLICK_MS;

  public void LetGo() {
    if (_held == null) return;
    _held = null;
    OnLetGo?.Invoke();
  }

  private void LetGoFromAfar() {
    if (_counted is { } counted && _pointer.DistanceTo(counted.At) > Still) _counted = null;
    if (_held is { } held && _pointer.DistanceTo(held.At) > Still) LetGo();
  }

  /// <summary>Which tile somebody means who points there.</summary>
  private Vector2I? TileAt(Vector2 place) => _held is { } held && place.DistanceTo(held.At) <= Still ? held.Tile : PickTile(Ahead(place));

  /// <summary>
  /// Whoever sends the camera to the next unit and clicks at once can't aim at what is rushing past: they know where things are going
  /// to be. That's this place now.
  /// </summary>
  private Vector2 Ahead(Vector2 place) {
    if (!_isSent) return place;
    var way = ModelBatcher.OnScreen(View, _targetPosition - _cachedPosition) * GetViewport().GetVisibleRect().Size.Y / _cachedSize;
    return place + new Vector2(way.X, -way.Y);
  }

  public void ConfigureBounds(uint worldSize, float tileSize) {
    _worldSize = worldSize;
    _tileSize = tileSize > 0f ? tileSize : BoardRenderer.TILE_SIZE;
    _minZoom = MIN_ZOOM;
    _maxZoom = Mathf.Max(18f, _worldSize * _tileSize * 1.15f);
    _targetSize = Mathf.Clamp(_targetSize, _minZoom, _maxZoom);

    if (_worldSize == 0) {
      _minBound = Vector2.Zero;
      _maxBound = Vector2.Zero;
    } else {
      var margin = _tileSize * 1.35f;
      _minBound = new Vector2(-margin, -margin);
      _maxBound = new Vector2(((_worldSize - 1) * _tileSize) + margin, ((_worldSize - 1) * _tileSize) + margin);
    }

    _targetPosition = ClampPosition(_targetPosition);
    var clampedPosition = ClampPosition(_initialized ? _cachedPosition : Position);
    Position = clampedPosition;
    _cachedPosition = clampedPosition;

    if (_initialized) {
      var clampedSize = Mathf.Clamp(_cachedSize, _minZoom, _maxZoom);
      if (clampedSize != _cachedSize) {
        SetCameraSize(clampedSize);
      }
      TellBoard();
    }
  }

  public void FocusOnTile(Vector2I tilePos, bool instant = false) {
    if (_held is { } held && held.Tile != tilePos) LetGo();
    (_slides, _isSent) = (false, true);
    _targetPosition = ClampPosition(new Vector3(tilePos.X * _tileSize, 0f, tilePos.Y * _tileSize));
    if (instant) {
      Position = _targetPosition;
      _cachedPosition = _targetPosition;
      TellBoard();
    }
  }

  /// <summary>Slides over the board until a tile comes out from below the card that has opened over it, as far as it has to and no more.</summary>
  /// <param name="tile">What somebody wants to see.</param>
  /// <param name="cards">What has opened.</param>
  /// <param name="others">Where else it couldn't be seen.</param>
  /// <returns>Whether the board moves.</returns>
  public bool Uncover(Vector2I tile, IReadOnlyCollection<Rect2> cards, IReadOnlyCollection<Rect2> others) {
    EnsureInitialized();
    var screen = GetViewport().GetVisibleRect();
    var scale = screen.Size.Y / _targetSize;
    var middle = (screen.Size * 0.5f) + (ModelBatcher.OnScreen(View, new Vector3(tile.X * _tileSize, 0f, tile.Y * _tileSize) - _targetPosition) * new Vector2(scale, -scale));
    // The middle of the tile and whoever stands on it. A card that only touches the edge isn't worth moving everything.
    var heart = new Rect2(middle - (new Vector2(0.28f, 0.60f) * scale), new Vector2(0.56f, 0.78f) * scale);
    if (!cards.Any(card => card.Intersects(heart))) return false;

    // What is off the screen already doesn't have to get in.
    var seen = new Rect2(middle - (new Vector2(0.72f, 0.95f) * scale), new Vector2(1.44f, 1.45f) * scale).Intersection(screen);
    List<Rect2> covers = [.. cards, .. others];
    Vector2? best = null;
    foreach (var cover in covers) {
      foreach (var way in (Vector2[])[new(0f, cover.Position.Y - seen.End.Y - BESIDE), new(0f, cover.End.Y - seen.Position.Y + BESIDE), new(cover.End.X - seen.Position.X + BESIDE, 0f), new(cover.Position.X - seen.End.X - BESIDE, 0f)]) {
        var there = new Rect2(seen.Position + way, seen.Size);
        if ((best == null || way.LengthSquared() < best.Value.LengthSquared()) && screen.Encloses(there) && !covers.Any(other => other.Intersects(there))) best = way;
      }
    }
    if (best is not { } shift) return false;
    var before = _targetPosition;
    PanByScreenVector(-shift);
    if (_targetPosition.IsEqualApprox(before)) return false;
    _slides = true;
    if (_held is { } held) _held = held with { At = _pointer };
    return true;
  }

  /// <summary>
  /// Goes slowly to where the whole board can be seen. If it's too big for that, the pieces on it would be too small: then it
  /// goes to a tile.
  /// </summary>
  public void StepBack(float above, float below, Vector2I tile) {
    EnsureInitialized();
    var (size, middle) = WholeBoard(above, below);
    _maxZoom = Mathf.Max(_maxZoom, Mathf.Min(size, FARTHEST));
    _targetSize = Mathf.Max(_targetSize, Mathf.Min(size, FARTHEST));
    _targetPosition = ClampPosition(size <= FARTHEST ? new Vector3(middle, 0f, middle) : new Vector3(tile.X * _tileSize, 0f, tile.Y * _tileSize));
    _isStrolling = true;
  }

  /// <summary>The other way round: from the whole board, or as much of it as makes sense, slowly closer to a tile.</summary>
  public void LeanIn(Vector2I tile) {
    EnsureInitialized();
    var (size, middle) = WholeBoard(0.1f, 0.05f);
    var target = new Vector3(tile.X * _tileSize, 0f, tile.Y * _tileSize);
    _maxZoom = Mathf.Max(_maxZoom, Mathf.Min(size, FARTHEST));
    SetCameraSize(Mathf.Min(size, FARTHEST));
    Position = _cachedPosition = ClampPosition(size <= FARTHEST ? new Vector3(middle, 0f, middle) : target);
    (_targetSize, _targetPosition, _isStrolling, _slides) = (DEFAULT_ZOOM, ClampPosition(target), true, true);
    TellBoard();
  }

  /// <summary>Steps back until the whole board is on screen, with some room left free above and below it.</summary>
  public void ShowWholeBoard(float above, float below) {
    EnsureInitialized();
    var (size, middle) = WholeBoard(above, below);
    _maxZoom = Mathf.Max(_maxZoom, size);
    _targetSize = size;
    SetCameraSize(size);
    _targetPosition = ClampPosition(new Vector3(middle, 0f, middle));
    Position = _targetPosition;
    _cachedPosition = _targetPosition;
    TellBoard();
  }

  /// <summary>How big the view has to be for the whole board, and the point on its diagonal that has to be in the middle.</summary>
  private (float Size, float Middle) WholeBoard(float above, float below) {
    var view = GetViewport().GetVisibleRect().Size;
    // From its corner a board looks like a diamond, as wide as its diagonal.
    var diagonal = ((_worldSize * _tileSize) + 1.2f) * Mathf.Sqrt2;
    var pitch = Mathf.Sin(Mathf.DegToRad(-CAMERA_PITCH_DEGREES));
    var size = Mathf.Max(diagonal * view.Y / view.X, ((diagonal * pitch) + 0.8f) / (1f - above - below));
    // The board goes up on screen when the camera looks at a point closer to it.
    return (size, ((_worldSize - 1f) * _tileSize * 0.5f) + ((below - above) * 0.5f * size / pitch / Mathf.Sqrt2));
  }

  public void Shake(float intensity = 0.08f, float duration = 0.16f) {
    if (intensity <= 0f || duration <= 0f) return;
    EnsureInitialized();

    _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
    _shakeDuration = Mathf.Max(_shakeDuration, duration);
    _shakeTimeRemaining = Mathf.Max(_shakeTimeRemaining, duration);
    _shakeActive = true;
  }

  public override void _Process(double delta) {
    EnsureInitialized();
    var dt = (float)delta;
    if (dt <= 0f) return;

    if (Input.IsAnythingPressed()) {
      _isStrolling = false;
      HandleKeyboardControls(dt);
    }

    _targetSize = Mathf.Clamp(_targetSize, _minZoom, _maxZoom);
    if (Mathf.Abs(_cachedSize - _targetSize) > CONVERGENCE_EPSILON) {
      var zoomAlpha = 1f - Mathf.Exp(-(_isStrolling ? STROLL_SPEED : ZOOM_LERP_SPEED) * dt);
      SetCameraSize(Mathf.Lerp(_cachedSize, _targetSize, zoomAlpha));
    } else if (_cachedSize != _targetSize) {
      SetCameraSize(_targetSize);
    }

    _targetPosition = ClampPosition(_targetPosition);
    if (_cachedPosition.DistanceSquaredTo(_targetPosition) > CONVERGENCE_EPSILON_SQ) {
      var panLerpSpeed = _isStrolling ? STROLL_SPEED : (_isDragging || _rightPressed || _middlePressed) ? DRAG_PAN_LERP_SPEED : PAN_LERP_SPEED;
      var panAlpha = 1f - Mathf.Exp(-panLerpSpeed * dt);
      var nextPosition = _cachedPosition.Lerp(_targetPosition, panAlpha);
      Position = nextPosition;
      _cachedPosition = nextPosition;
    } else if (_cachedPosition != _targetPosition) {
      Position = _targetPosition;
      _cachedPosition = _targetPosition;
    }

    if (_slides) {
      var left = Mathf.Max(_cachedPosition.DistanceTo(_targetPosition), Mathf.Abs(_cachedSize - _targetSize)) * GetViewport().GetVisibleRect().Size.Y / _cachedSize;
      if (left > ALMOST_THERE) _slidAt = Math.Max(1, Time.GetTicksMsec());
      else _slides = false;
    }

    if (_shakeActive) {
      _shakeTimeRemaining -= dt;
      _shakePhase += dt;
      if (_shakeTimeRemaining <= 0f) {
        _shakeTimeRemaining = 0f;
        _shakeDuration = 0f;
        _shakeIntensity = 0f;
        _shakePhase = 0f;
        _shakeActive = false;
        Camera.Position = _baseCameraLocalPos;
      } else {
        var progress = Mathf.Clamp(_shakeTimeRemaining / _shakeDuration, 0f, 1f);
        var amp = _shakeIntensity * progress * progress;
        var offsetX = Mathf.Sin(_shakePhase * 53f) * amp;
        var offsetY = Mathf.Cos(_shakePhase * 67f) * amp * 0.85f;
        var camBasis = Camera.Basis;
        Camera.Position = _baseCameraLocalPos + (camBasis.X * offsetX) + (camBasis.Y * offsetY);
      }
    }
    TellBoard();
  }

  /// <summary>How many pixels of the screen there are for every unit that the interface is measured in.</summary>
  public static float PixelsPerUnit(Viewport viewport) => Mathf.Max(0.1f, viewport.GetStretchTransform().Scale.Y);

  /// <summary>
  /// The board moves by whole pixels of the screen, however slowly somebody drags it: thin lines don't shimmer, and whatever hangs over
  /// it can keep up without a tremble. Nobody can see the difference to where it should be.
  /// </summary>
  private void StepByWholePixels() {
    var pixels = GetViewport().GetVisibleRect().Size.Y * PixelsPerUnit(GetViewport());
    if (pixels < 1f || _shakeActive) return;
    var (pixel, place) = (_cachedSize / pixels, ModelBatcher.OnScreen(View, GlobalPosition));
    var off = (place / pixel).Round() * pixel - place;
    Camera.Position = _baseCameraLocalPos + (View.X * off.X) + (View.Y * off.Y);
  }

  /// <summary>
  /// Lets the board know what is on screen whenever that changes, so that it can leave out the rest. If somebody else is
  /// filming, it must leave out nothing.
  /// </summary>
  private void TellBoard() {
    if (!IsInsideTree()) return;
    StepByWholePixels();
    if (ResolveBoardRenderer() is not { } board) return;
    var (place, screen) = (Camera.GlobalPosition, GetViewport().GetVisibleRect().Size);
    var now = (board, place, _cachedSize, screen, Camera.Current);
    if (_told == now || screen.Y < 1f) return;
    _told = now;
    var size = new Vector2(_cachedSize * screen.X / screen.Y, _cachedSize);
    board.ShowOnly(Camera.Current ? new Rect2(ModelBatcher.OnScreen(View, place) - (size * 0.5f), size) : null);
  }

  /// <summary>It has to know at once when the pointer goes away, before anything that lies over the board hears of it.</summary>
  public override void _Input(InputEvent @event) {
    if (@event is not InputEventMouse mouse) return;
    _pointer = mouse.Position;
    LetGoFromAfar();
  }

  public override void _UnhandledInput(InputEvent @event) {
    EnsureInitialized();
    if (@event is InputEventMouseButton or InputEventGesture) _isStrolling = false;

    switch (@event) {
      case InputEventMouseButton button:
        HandleMouseButton(button);
        break;
      case InputEventMouseMotion motion:
        HandleMouseMotion(motion);
        break;
      case InputEventMagnifyGesture magnify:
        if (magnify.Factor > 0.01f) {
          var clampedFactor = Mathf.Clamp(magnify.Factor, 0.5f, 2.0f);
          _targetSize = Mathf.Clamp(_targetSize / clampedFactor, _minZoom, _maxZoom);
          GetViewport().SetInputAsHandled();
        }
        break;
      case InputEventPanGesture pan: {
        var way = pan.Delta * TRACKPAD_PAN_SCALE;
        PanByScreenVector(way);
        // Whoever moves the board that far below the pointer is aiming, too.
        if (_held is { } held) _held = held with { At = held.At - way };
        LetGoFromAfar();
        GetViewport().SetInputAsHandled();
        break;
      }
    }
  }

  private void EnsureInitialized() {
    if (_initialized) return;

    Camera = GetNodeOrNull<Camera3D>("Camera") ?? new Camera3D { Name = "Camera" };
    if (Camera.GetParent() != this) {
      AddChild(Camera);
    }

    Camera.Projection = Camera3D.ProjectionType.Orthogonal;
    Camera.Near = 1.0f;
    Camera.Far = 90f;
    Camera.Basis = View;
    Camera.Position = new Vector3(0f, PICK_PLANE_Y, 0f) + (Camera.Basis.Z * CAMERA_DISTANCE);
    _baseCameraLocalPos = Camera.Position;
    Camera.Current = true;

    _targetPosition = ClampPosition(Position);
    Position = _targetPosition;
    _cachedPosition = _targetPosition;
    _initialized = true;
    SetCameraSize(_targetSize);
  }

  /// <summary>How far from the lens the ground at the top edge of the screen is; nearer ground is at the bottom edge.</summary>
  public static float FarthestGround(float size) => CAMERA_DISTANCE + GroundDepth(size);

  private static float GroundDepth(float size) => (size * 0.5f / Mathf.Tan(Mathf.DegToRad(-CAMERA_PITCH_DEGREES))) + 2f;

  private void SetCameraSize(float size) {
    Camera.Size = size;
    // A tight depth range gives the shadow map to what is actually on screen.
    Camera.Near = Mathf.Max(1f, CAMERA_DISTANCE - GroundDepth(size) - HEADROOM);
    _cachedSize = size;
    OnZoomChanged?.Invoke(_cachedSize);
    NotifyShadowFrustum(_cachedSize);
    TellBoard();
  }

  private void NotifyShadowFrustum(float zoom) {
    if (_lastNotifiedShadowZoom >= 0f && Mathf.Abs(zoom - _lastNotifiedShadowZoom) <= SHADOW_ZOOM_EPSILON) {
      return;
    }
    var board = ResolveBoardRenderer();
    if (board == null) return;
    board.UpdateShadowFrustum(zoom);
    _lastNotifiedShadowZoom = zoom;
  }

  private void HandleKeyboardControls(float dt) {
    if (IsTextInputFocused() || Rulebook.IsOpen) return;

    var input = Vector2.Zero;
    bool Pressed(Key letter, Key arrow) => Input.IsKeyPressed(letter) || (PansWithArrows && Input.IsKeyPressed(arrow));
    if (Pressed(Key.W, Key.Up)) input.Y += 1f;
    if (Pressed(Key.S, Key.Down)) input.Y -= 1f;
    if (Pressed(Key.D, Key.Right)) input.X += 1f;
    if (Pressed(Key.A, Key.Left)) input.X -= 1f;

    if (input != Vector2.Zero) {
      LetGo();
      _isSent = false;
      input = input.Normalized();
      var basis = Camera.GlobalTransform.Basis;
      var right = new Vector3(basis.X.X, 0f, basis.X.Z).Normalized();
      var up = new Vector3(basis.Y.X, 0f, basis.Y.Z).Normalized();
      var speed = _cachedSize * KEY_PAN_SPEED_FACTOR;
      _targetPosition = ClampPosition(_targetPosition + (((right * input.X) + (up * input.Y)) * speed * dt));
    }

    if (Input.IsKeyPressed(Key.Equal) || Input.IsKeyPressed(Key.KpAdd)) {
      _targetSize = Mathf.Clamp(_targetSize / Mathf.Exp(KEY_ZOOM_SPEED * dt), _minZoom, _maxZoom);
    } else if (Input.IsKeyPressed(Key.Minus) || Input.IsKeyPressed(Key.KpSubtract)) {
      _targetSize = Mathf.Clamp(_targetSize * Mathf.Exp(KEY_ZOOM_SPEED * dt), _minZoom, _maxZoom);
    }
  }

  private void HandleMouseButton(InputEventMouseButton button) {
    if (button.Pressed) {
      switch (button.ButtonIndex) {
        case MouseButton.WheelUp: {
          var factor = button.Factor > 0f ? button.Factor : 1f;
          _targetSize = Mathf.Clamp(_targetSize / Mathf.Pow(ZOOM_STEP_FACTOR, factor), _minZoom, _maxZoom);
          GetViewport().SetInputAsHandled();
          break;
        }
        case MouseButton.WheelDown: {
          var factor = button.Factor > 0f ? button.Factor : 1f;
          _targetSize = Mathf.Clamp(_targetSize * Mathf.Pow(ZOOM_STEP_FACTOR, factor), _minZoom, _maxZoom);
          GetViewport().SetInputAsHandled();
          break;
        }
        case MouseButton.Left:
          if (!GetViewport().GuiIsDragging()) {
            _leftPressed = true;
            _isDragging = false;
            _leftDownPos = button.Position;
            _lastPointerPos = button.Position;
          }
          break;
        case MouseButton.Right:
          _rightPressed = true;
          _lastPointerPos = button.Position;
          break;
        case MouseButton.Middle:
          _middlePressed = true;
          _lastPointerPos = button.Position;
          break;
      }
      return;
    }

    switch (button.ButtonIndex) {
      case MouseButton.Left: {
        var wasClick = _leftPressed && !_isDragging && !GetViewport().GuiIsDragging();
        _leftPressed = false;
        _isDragging = false;
        if (wasClick) {
          var tile = TileAt(button.Position);
          if (tile is { } tilePos) {
            OnTileClicked?.Invoke(tilePos);
            GetViewport().SetInputAsHandled();
          }
          else if (ResolveBoardRenderer()?.Things.Touch(Camera.ProjectRayOrigin(button.Position), Camera.ProjectRayNormal(button.Position)) == true) {
            GetViewport().SetInputAsHandled();
          }
        }
        break;
      }
      case MouseButton.Right:
        _rightPressed = false;
        break;
      case MouseButton.Middle:
        _middlePressed = false;
        break;
    }
  }

  private void HandleMouseMotion(InputEventMouseMotion motion) {
    if (_leftPressed && !_isDragging && (motion.Position - _leftDownPos).Length() > DRAG_THRESHOLD_PX) {
      _isDragging = true;
    }

    var shouldPan = _rightPressed || _middlePressed || (_leftPressed && _isDragging);
    if (shouldPan) {
      PanBetweenScreenPositions(_lastPointerPos, motion.Position);
      _lastPointerPos = motion.Position;
      GetViewport().SetInputAsHandled();
      return;
    }

    _lastPointerPos = motion.Position;
    var hovered = TileAt(motion.Position);
    if (hovered != _hoveredTile) {
      _hoveredTile = hovered;
      OnTileHovered?.Invoke(_hoveredTile);
    }
    PointAt(hovered == null ? ResolveBoardRenderer()?.Things.ThingAt(Camera.ProjectRayOrigin(motion.Position), Camera.ProjectRayNormal(motion.Position)) : null);
  }

  /// <summary>The pointer becomes a hand over what can be touched on the table, and an arrow again after it.</summary>
  private void PointAt(TableThing? thing) {
    if (thing != null == _isHand) return;
    _isHand = !_isHand;
    Input.SetDefaultCursorShape(_isHand ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
  }

  public override void _ExitTree() => PointAt(null);

  private void PanBetweenScreenPositions(Vector2 fromScreen, Vector2 toScreen) {
    var viewportRect = GetViewport().GetVisibleRect();
    if (viewportRect.Size.Y < 1f) return;

    var deltaPx = toScreen - fromScreen;
    var unitsPerPixel = _cachedSize / viewportRect.Size.Y;
    var pitchSin = Mathf.Max(0.0001f, Mathf.Sin(Mathf.DegToRad(Mathf.Abs(CAMERA_PITCH_DEGREES))));
    var basis = Camera.GlobalTransform.Basis;
    var right = new Vector3(basis.X.X, 0f, basis.X.Z).Normalized();
    var up = new Vector3(basis.Y.X, 0f, basis.Y.Z).Normalized();
    var delta = (right * (-deltaPx.X * unitsPerPixel)) + (up * (deltaPx.Y * unitsPerPixel / pitchSin));
    _targetPosition = ClampPosition(_targetPosition + delta);
    _isSent = false;
  }

  private void PanByScreenVector(Vector2 deltaPx) {
    var rectSize = GetViewport().GetVisibleRect().Size;
    if (rectSize.X < 1f || rectSize.Y < 1f) return;
    var center = rectSize * 0.5f;
    PanBetweenScreenPositions(center, center - deltaPx);
  }

  private Vector2I? PickTile(Vector2 screenPos) {
    if (_worldSize == 0) return null;

    var board = ResolveBoardRenderer();
    if (board != null) {
      var landHit = PickTileOnPlane(screenPos, BoardRenderer.LAND_TOP_Y);
      if (landHit is { } landTile &&
          board.TryGetTileSurfaceY(landTile, out var landY) &&
          Mathf.IsEqualApprox(landY, BoardRenderer.LAND_TOP_Y)) {
        return landTile;
      }

      var waterHit = PickTileOnPlane(screenPos, BoardRenderer.WATER_TOP_Y);
      if (waterHit is { } waterTile &&
          board.TryGetTileSurfaceY(waterTile, out var waterY) &&
          Mathf.IsEqualApprox(waterY, BoardRenderer.WATER_TOP_Y)) {
        return waterTile;
      }

      var oceanHit = PickTileOnPlane(screenPos, BoardRenderer.OCEAN_TOP_Y);
      if (oceanHit is { } oceanTile &&
          board.TryGetTileSurfaceY(oceanTile, out var oceanY) &&
          Mathf.IsEqualApprox(oceanY, BoardRenderer.OCEAN_TOP_Y)) {
        return oceanTile;
      }

      // Clicking a coastal land cliff face: pick the land tile whose vertical edge was hit
      if (waterHit is { } cliffTile &&
          board.TryGetTileSurfaceY(cliffTile, out var cliffY) &&
          cliffY > BoardRenderer.WATER_TOP_Y) {
        return cliffTile;
      }
      if (oceanHit is { } deepCliffTile &&
          board.TryGetTileSurfaceY(deepCliffTile, out var deepCliffY) &&
          deepCliffY > BoardRenderer.OCEAN_TOP_Y) {
        return deepCliffTile;
      }

      return landHit ?? waterHit ?? oceanHit;
    }

    return PickTileOnPlane(screenPos, PICK_PLANE_Y);
  }

  private Vector2I? PickTileOnPlane(Vector2 screenPos, float planeY) {
    var hit = ProjectToPickPlane(screenPos, planeY);
    if (hit is not { } worldPos) return null;

    var x = Mathf.RoundToInt(worldPos.X / _tileSize);
    var y = Mathf.RoundToInt(worldPos.Z / _tileSize);
    if (x < 0 || x >= (int)_worldSize || y < 0 || y >= (int)_worldSize) return null;
    return new Vector2I(x, y);
  }

  private BoardRenderer? ResolveBoardRenderer() {
    if (_boardRenderer != null && IsInstanceValid(_boardRenderer)) return _boardRenderer;
    _boardRenderer = null;

    var parent = GetParent();
    if (parent == null) return null;
    var named = parent.GetNodeOrNull<BoardRenderer>("BoardRenderer");
    if (named != null) {
      _boardRenderer = named;
      return _boardRenderer;
    }

    foreach (var child in parent.GetChildren()) {
      if (child is BoardRenderer found) {
        _boardRenderer = found;
        return _boardRenderer;
      }
    }
    return null;
  }

  private Vector3? ProjectToPickPlane(Vector2 screenPos, float planeY = PICK_PLANE_Y) {
    var origin = Camera.ProjectRayOrigin(screenPos);
    var normal = Camera.ProjectRayNormal(screenPos);
    if (Mathf.Abs(normal.Y) < 0.0001f) return null;

    var t = (planeY - origin.Y) / normal.Y;
    if (t < 0f) return null;
    return origin + (normal * t);
  }

  private Vector3 ClampPosition(Vector3 pos) =>
    new(
      Mathf.Clamp(pos.X, _minBound.X, _maxBound.X),
      0f,
      Mathf.Clamp(pos.Z, _minBound.Y, _maxBound.Y));

  private bool IsTextInputFocused() {
    var focus = GetViewport().GuiGetFocusOwner();
    return focus is LineEdit or TextEdit;
  }
}
