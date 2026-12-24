namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What the sign of a city says.</summary>
internal sealed record CityBadge(string Name, Color Color, int Level, bool Capital, bool Connected, bool RewardWaiting, byte TeamId);

/// <summary>
/// Signs floating over the board, kept to the few words that help to decide: names of the cities, the outcome of the attack
/// under the pointer, and the exact health of the pieces for those who ask.
/// </summary>
internal sealed partial class BoardBadges : CanvasLayer {
  private const float REFERENCE_ZOOM = 9.5f;
  /// <summary>Signs shrink a little when the board is seen from far away, but they can always be read.</summary>
  private const float SMALLEST = 0.70f, LARGEST = 1.10f;
  /// <summary>Pixels of a tile below which pieces are too small to have a face, and their health in numbers would only be noise.</summary>
  private const float FAR = 25f;
  /// <summary>Where on a piece its health is written: below the face, above the dial.</summary>
  private const float CHEST = 0.05f;
  /// <summary>Below this share of the health somebody should do something about it. The dials turn red there too.</summary>
  private const float LOW = 0.34f;

  private sealed class CityEntry {
    public required CitySign Sign { get; init; }
    public required CityBadge Badge;
    public Vector2I Tile;
    public Vector3 Anchor;
    /// <summary>How it should hang, and how it does: nothing until it has been hung for the first time.</summary>
    public Spot Goal;
    public Spot? Now;
  }

  /// <summary>A piece, as far as the signs are concerned.</summary>
  /// <param name="Root">The piece: its tag goes where it goes.</param>
  /// <param name="Place">Where it stands once it has got there.</param>
  /// <param name="Height">How tall it is.</param>
  /// <param name="Ring">How wide its stand is, compared with the one of a warrior.</param>
  /// <param name="Health">What it has left.</param>
  /// <param name="Share">The same, from 0 to 1.</param>
  internal sealed record PieceEntry(Node3D Root, Vector3 Place, float Height, float Ring, uint Health, float Share) {
    /// <summary>Written on its chest, when somebody wants to know.</summary>
    internal Control? Tag { get; set; }
    internal Vector3 LastPlace { get; set; }
  }

  private readonly Dictionary<uint, CityEntry> _cities = [];
  private readonly Dictionary<Vector2I, Spot?> _lastSpots = [];
  private readonly Dictionary<Vector2I, PieceEntry> _pieces = [];
  private readonly HashSet<Vector2I> _asked = [];
  private readonly Stack<CitySign> _signPool = [];
  private readonly Stack<HealthTag> _tagPool = [];
  private readonly List<(ForecastTag Tag, Vector2I Tile, Vector3 Anchor)> _forecasts = [];

  private Transform3D _lastCamera;
  private float _lastZoom = -1f;
  private Vector2 _lastViewport;
  private bool _dirty = true;
  private bool _sliding;
  /// <summary>Whether everybody says how they are, and whether that's only for a moment.</summary>
  private bool _everybody, _glancing;
  /// <summary>How well the signs of the cities can be seen.</summary>
  private float _strength = 1f;
  private Vector2I? _lit;

  public override void _Ready() => SetProcess(true);

  // Cities ----------------------------------------------------------------------------------------------------------

  public void SetCityBadge(uint index, Vector2I tile, Vector3 anchor, CityBadge badge) {
    if (!_cities.TryGetValue(index, out var entry)) _cities[index] = entry = new CityEntry { Sign = Take(_signPool), Badge = badge, Now = _lastSpots.GetValueOrDefault(tile) };
    (entry.Badge, entry.Tile, entry.Anchor) = (badge, tile, anchor);
    entry.Sign.Show(badge);
    entry.Sign.Light(tile == _lit);
    _dirty = true;
  }

  public void RemoveCityBadge(uint index) {
    if (!_cities.Remove(index, out var entry)) return;
    // Signs are taken down and put up again at every change: the new one starts from where the old one was.
    _lastSpots[entry.Tile] = entry.Now;
    entry.Sign.Visible = false;
    _signPool.Push(entry.Sign);
    _dirty = true;
  }

  public void ClearCityBadges() {
    _lastSpots.Clear();
    foreach (var entry in _cities.Values) {
      entry.Sign.Visible = false;
      _signPool.Push(entry.Sign);
    }
    _cities.Clear();
  }

  /// <summary>Lights up the sign of a city, and puts out the others.</summary>
  public void Light(Vector2I? tile) {
    if (_lit == tile) return;
    _lit = tile;
    foreach (var entry in _cities.Values) entry.Sign.Light(entry.Tile == tile);
    _dirty = true;
  }

  // Pieces ----------------------------------------------------------------------------------------------------------

  /// <summary>Tells where a piece stands, because the signs give way to it, and how it is.</summary>
  public void SetPiece(Vector2I tile, PieceEntry piece) {
    if (_pieces.Remove(tile, out var old)) PutAway(old);
    _pieces[tile] = piece;
    _dirty = true;
  }

  public void RemovePiece(Vector2I tile) {
    if (!_pieces.Remove(tile, out var piece)) return;
    PutAway(piece);
    _dirty = true;
  }

  private void PutAway(PieceEntry piece) {
    if (piece.Tag is not HealthTag tag) return;
    tag.Visible = false;
    _tagPool.Push(tag);
    piece.Tag = null;
  }

  /// <summary>Writes the exact health on the pieces that matter for what the player is thinking about.</summary>
  public void Ask(IEnumerable<Vector2I> tiles) {
    _asked.Clear();
    _asked.UnionWith(tiles);
    _dirty = true;
  }

  /// <summary>Whether somebody holds Alt to read how everybody is, and isn't writing something with it.</summary>
  private bool IsGlancing() => Input.IsKeyPressed(Key.Alt) && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit);

  /// <summary>Writes how they are on the chest of whoever has been asked, and nothing on the others.</summary>
  private void WriteHealth(in Hooks hooks, bool far, bool moved) {
    foreach (var (tile, piece) in _pieces) {
      if (far || !IsInstanceValid(piece.Root) || !(_everybody || _asked.Contains(tile)) || HasForecast(tile)) {
        PutAway(piece);
        continue;
      }
      var at = piece.Root.GlobalPosition;
      if (piece.Tag != null && !moved && at == piece.LastPlace) continue;
      if (piece.Tag == null) {
        var tag = Take(_tagPool);
        tag.ZIndex = 5;
        tag.Show(piece.Health, piece.Share <= LOW);
        piece.Tag = tag;
      }
      piece.LastPlace = at;
      hooks.Hang(piece.Tag, at + new Vector3(0f, piece.Height * CHEST, 0f), hooks.Scale);
    }
  }

  // Fights ----------------------------------------------------------------------------------------------------------

  /// <summary>Writes the outcome of an attack over the pieces that take part in it.</summary>
  public void Forecast(Vector2I tile, Vector3 anchor, string text, Color color) {
    var tag = new ForecastTag { MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 10, Visible = false };
    AddChild(tag);
    tag.Show(text, color);
    _forecasts.Add((tag, tile, anchor));
    _dirty = true;
  }

  public void ClearForecast() {
    if (_forecasts.Count == 0) return;
    foreach (var (tag, _, _) in _forecasts) tag.QueueFree();
    _forecasts.Clear();
    _dirty = true;
  }

  private bool HasForecast(Vector2I tile) {
    foreach (var (_, at, _) in _forecasts) {
      if (at == tile) return true;
    }
    return false;
  }

  // All of them -----------------------------------------------------------------------------------------------------

  public void ClearAll() {
    ClearCityBadges();
    ClearForecast();
    foreach (var piece in _pieces.Values) PutAway(piece);
    _pieces.Clear();
    _asked.Clear();
  }

  private T Take<T>(Stack<T> pool) where T : Control, new() {
    while (pool.Count > 0) {
      if (pool.Pop() is var used && IsInstanceValid(used)) return used;
    }
    var fresh = new T { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
    AddChild(fresh);
    return fresh;
  }

  public override void _Process(double delta) {
    var viewport = GetViewport();
    if (viewport?.GetCamera3D() is not { } camera) return;

    var (place, zoom, screen, glancing) = (camera.GlobalTransform, camera.Size, viewport.GetVisibleRect().Size, IsGlancing());
    var everybody = glancing || Settings.Instance is { Numbers: true };
    // How signs hang depends on what is around them. While the camera only slides over the board that stays the same.
    var changed = _dirty || !Mathf.IsEqualApprox(zoom, _lastZoom) || screen != _lastViewport || everybody != _everybody || glancing != _glancing;
    var moved = changed || place != _lastCamera;
    (_lastCamera, _lastZoom, _lastViewport, _everybody, _glancing, _dirty) = (place, zoom, screen, everybody, glancing, false);

    var far = screen.Y / zoom < FAR;
    var hooks = new Hooks(camera, screen, Mathf.Clamp(Mathf.Pow(REFERENCE_ZOOM / zoom, 1f / 3f), SMALLEST, LARGEST));
    if (everybody || _asked.Count > 0 || changed) WriteHealth(hooks, far, moved);
    if (changed) FindRoom(hooks, far);
    if (moved || _sliding) HangCities(hooks, (float)delta);
    if (!moved) return;
    foreach (var (tag, _, anchor) in _forecasts) hooks.Hang(tag, anchor, 1f);
  }

  /// <summary>
  /// Hangs signs by the middle of their bottom from points of the board. All of them move by the same whole pixels while
  /// the camera does, so that they never tremble against each other.
  /// </summary>
  private readonly record struct Hooks(Camera3D Camera, Vector2 Screen, float Scale) {
    private readonly Vector2 _origin = Camera.UnprojectPosition(Vector3.Zero);

    /// <summary>How large a tile is on the screen.</summary>
    public float Tile => Screen.Y / Camera.Size;

    /// <param name="sign">What to hang.</param>
    /// <param name="anchor">From which point of the board.</param>
    /// <param name="scale">How large.</param>
    /// <param name="lift">How far above it.</param>
    public void Hang(Control sign, Vector3 anchor, float scale, float lift = 0f) {
      var area = AreaOf(anchor, sign.Size * scale, lift);
      sign.Visible = !Camera.IsPositionBehind(anchor) && area.Grow(EDGE).Intersects(new Rect2(Vector2.Zero, Screen));
      if (!sign.Visible) return;
      sign.Scale = new Vector2(scale, scale);
      sign.Position = (area.Position - _origin).Round() + _origin.Round();
    }

    /// <summary>What something as large as that covers when it hangs there.</summary>
    public Rect2 AreaOf(Vector3 anchor, Vector2 size, float lift = 0f) =>
      new(Camera.UnprojectPosition(anchor) - (size * new Vector2(0.5f, 1f)) - new Vector2(0f, lift), size);

    /// <summary>What there is to see of a piece: its face, the rest of the body, and the dial at its feet.</summary>
    public (Rect2 Face, Rect2 Body, Rect2 Dial) Outline(PieceEntry piece) {
      var (top, foot) = (Camera.UnprojectPosition(piece.Place + new Vector3(0f, piece.Height, 0f)), Camera.UnprojectPosition(piece.Place));
      var (width, neck, radius) = (Tile * FACE_WIDTH * piece.Ring, Mathf.Lerp(top.Y, foot.Y, FACE_SHARE), Tile * DIAL_WIDTH * piece.Ring);
      return (
        new Rect2(top.X - (width * 0.5f), top.Y, width, neck - top.Y), new Rect2(top.X - (width * 0.5f), neck, width, foot.Y - neck),
        new Rect2(foot.X - radius, foot.Y - (radius * DIAL_ENDS), radius * 2f, radius * (DIAL_DEPTH + DIAL_ENDS)));
    }
  }

  /// <summary>Signs have a shadow, too: a sign has left the screen only when that has.</summary>
  private const float EDGE = 8f;
}
