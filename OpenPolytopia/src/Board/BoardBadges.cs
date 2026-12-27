namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What the sign of a city says.</summary>
internal sealed record CityBadge(string Name, Color Color, int Level, bool Capital, bool Connected, bool RewardWaiting, byte TeamId);

/// <summary>
/// Signs floating over the board, kept to the few words that help to decide: names of the cities, and the outcome of the attack
/// under the pointer. How the pieces are is on their stands, where it covers nobody.
/// </summary>
internal sealed partial class BoardBadges : CanvasLayer {
  private const float REFERENCE_ZOOM = 9.5f;
  /// <summary>Signs shrink a little when the board is seen from far away, but they can always be read.</summary>
  private const float SMALLEST = 0.70f, LARGEST = 1.10f;
  /// <summary>Pixels of a tile below which pieces are too small to have a face.</summary>
  private const float FAR = 25f;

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
  /// <param name="Place">Where it stands once it has got there.</param>
  /// <param name="Height">How tall it is.</param>
  /// <param name="Ring">How wide its stand is, compared with the one of a warrior.</param>
  /// <param name="HasDial">Whether there is something to read at its feet.</param>
  internal readonly record struct Figure(Vector3 Place, float Height, float Ring, bool HasDial);

  private readonly Dictionary<uint, CityEntry> _cities = [];
  private readonly Dictionary<Vector2I, Spot?> _lastSpots = [];
  private readonly Dictionary<Vector2I, Figure> _pieces = [];
  private readonly Stack<CitySign> _signPool = [];
  private readonly List<(ForecastTag Tag, Vector2I Tile, Vector3 Anchor)> _forecasts = [];

  /// <summary>A city that people are moving to, as far as its sign is concerned.</summary>
  private sealed class Growth {
    /// <summary>All the people it is going to have, and how many of them are still on their way.</summary>
    public int People, Coming;
    /// <summary>How long the lower half of the sign stays out, how far it is, and how far the last one who has moved in is with a hop for joy.</summary>
    public float Left, Unfolded, Hop = 1f;

    /// <summary>What can be read on the sign now: the level, and the places that are taken on the way to the next one.</summary>
    public (int Level, int Taken) Now {
      get {
        var (here, level) = (People - Coming, 1);
        while (here >= Settlers.PeopleAt(level + 1)) level++;
        return (level, here - Settlers.PeopleAt(level));
      }
    }
  }

  private const float UNFOLD_TIME = 0.20f, HOP_TIME = 0.30f, CHEER_TIME = 0.75f;
  private readonly Dictionary<uint, Growth> _growing = [];
  /// <summary>Cities whose level has just gone up, and since when, on <see cref="_clock"/>.</summary>
  private readonly Dictionary<uint, double> _cheering = [];
  private double _clock;
  private readonly List<uint> _settledScratch = [];

  private Transform3D _lastCamera;
  private float _lastZoom = -1f;
  /// <summary>When there was a place for every sign the last time, and how close the camera was.</summary>
  private ulong _roomAt;
  private float _roomZoom = -1f;
  private Vector2 _lastViewport;
  private bool _dirty = true;
  private bool _sliding;
  private Vector2I? _lit;

  public override void _Ready() {
    SetProcess(true);
    // The camera has to be where it is going to be in this frame. A sign that looks for its city a frame later swims behind it.
    ProcessPriority = 1;
  }

  // Cities ----------------------------------------------------------------------------------------------------------

  /// <summary>What is written on all the signs.</summary>
  internal IEnumerable<(Vector2I City, CityBadge Badge)> Signs => _cities.Values.Select(entry => (entry.Tile, entry.Badge));
  /// <summary>What is on the sign of a city, and the sign itself.</summary>
  internal (CityBadge Badge, Control Sign)? SignAt(Vector2I city) => _cities.Values.FirstOrDefault(entry => entry.Tile == city) is { } known ? (known.Badge, known.Sign) : null;

  public void SetCityBadge(uint index, Vector2I tile, Vector3 anchor, CityBadge badge) {
    if (!_cities.TryGetValue(index, out var entry)) _cities[index] = entry = new CityEntry { Sign = Take(_signPool), Badge = badge, Now = _lastSpots.GetValueOrDefault(tile) };
    (entry.Badge, entry.Tile, entry.Anchor) = (badge, tile, anchor);
    entry.Sign.Show(badge);
    entry.Sign.Light(tile == _lit);
    entry.Sign.Fill(_growing.GetValueOrDefault(index));
    entry.Sign.Jump(JumpOf(index));
    _dirty = true;
  }

  /// <summary>
  /// Unfolds the lower half of a sign: there is a place for everybody that the city needs to grow. As long as people are on their way it
  /// says how things were before they came.
  /// </summary>
  /// <param name="index">Which city.</param>
  /// <param name="people">How many live there once everybody has arrived, see <see cref="Settlers.PeopleAt"/>.</param>
  /// <param name="coming">How many of them have just left.</param>
  /// <param name="open">How many seconds it stays open.</param>
  public void Expect(uint index, int people, int coming, float open) {
    if (!_growing.TryGetValue(index, out var growth)) _growing[index] = growth = new Growth();
    growth.People = people;
    growth.Coming += coming;
    growth.Left = Mathf.Max(growth.Left, open);
    if (_cities.TryGetValue(index, out var entry)) entry.Sign.Fill(growth);
  }

  /// <summary>Some of them have arrived.</summary>
  public void Arrive(uint index, int people) {
    if (!_growing.TryGetValue(index, out var growth)) return;
    growth.Coming = Math.Max(0, growth.Coming - people);
    growth.Hop = 0f;
  }

  /// <summary>The number on the sign of a city jumps for joy, because it has just gone up.</summary>
  public void Cheer(uint index) => _cheering[index] = _clock;

  /// <summary>How high the number of a city is right now, from 0 to 1: up in no time, and back at its ease.</summary>
  private float JumpOf(uint index) => _cheering.TryGetValue(index, out var start) && _clock - start < CHEER_TIME
    ? Mathf.Sin(Mathf.Pi * Mathf.Pow((float)(_clock - start) / CHEER_TIME, 0.55f)) : 0f;

  /// <summary>Goes on with the numbers that are in the air.</summary>
  private void Jump(double delta) {
    _clock += delta;
    if (_cheering.Count == 0) return;
    foreach (var (index, start) in _cheering) {
      if (_cities.TryGetValue(index, out var entry)) entry.Sign.Jump(JumpOf(index));
      if (_clock - start >= CHEER_TIME) _settledScratch.Add(index);
    }
    foreach (var index in _settledScratch) _cheering.Remove(index);
    _settledScratch.Clear();
  }

  /// <summary>Goes on with the signs that are being unfolded or folded.</summary>
  private void Unfold(float delta) {
    if (_growing.Count == 0) return;
    foreach (var (index, growth) in _growing) {
      growth.Left -= delta;
      growth.Unfolded = Mathf.MoveToward(growth.Unfolded, growth.Left <= 0f ? 0f : 1f, delta / UNFOLD_TIME);
      growth.Hop = Mathf.Min(1f, growth.Hop + (delta / HOP_TIME));
      var isDone = growth is { Left: <= 0f, Unfolded: <= 0f };
      if (_cities.TryGetValue(index, out var entry)) entry.Sign.Fill(isDone ? null : growth);
      if (isDone) _settledScratch.Add(index);
    }
    foreach (var index in _settledScratch) _growing.Remove(index);
    _settledScratch.Clear();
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
    _growing.Clear();
    _cheering.Clear();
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

  /// <summary>Tells where a piece stands, because the signs give way to it.</summary>
  public void SetPiece(Vector2I tile, Figure piece) {
    _pieces[tile] = piece;
    _dirty = true;
  }

  public void RemovePiece(Vector2I tile) => _dirty |= _pieces.Remove(tile);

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

  // All of them -----------------------------------------------------------------------------------------------------

  public void ClearAll() {
    ClearCityBadges();
    ClearForecast();
    _pieces.Clear();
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
    Unfold((float)delta);
    Jump(delta);
    var viewport = GetViewport();
    if (viewport?.GetCamera3D() is not { } camera) return;

    var (place, zoom, screen) = (camera.GlobalTransform, camera.Size, viewport.GetVisibleRect().Size);
    var changed = _dirty || screen != _lastViewport;
    var moved = changed || place != _lastCamera || zoom != _lastZoom;
    (_lastCamera, _lastZoom, _lastViewport, _dirty) = (place, zoom, screen, false);

    var hooks = new Hooks(camera, screen, Mathf.Clamp(Mathf.Pow(REFERENCE_ZOOM / zoom, 1f / 3f), SMALLEST, LARGEST), IsometricCamera.PixelsPerUnit(viewport));
    // How signs hang depends on what is around them. While the camera slides over the board that stays the same, and while it gets
    // closer it doesn't change much from one frame to the next.
    var now = Time.GetTicksMsec();
    if (changed || (zoom != _roomZoom && now - _roomAt >= ROOM_MS)) {
      FindRoom(hooks, far: hooks.Tile < FAR);
      (_roomZoom, _roomAt, moved) = (zoom, now, true);
    }
    if (moved || _sliding) HangCities(hooks, (float)delta);
    if (!moved) return;
    foreach (var (tag, _, anchor) in _forecasts) hooks.Hang(tag, anchor, 1f);
  }

  /// <summary>
  /// Hangs signs by the middle of their bottom from points of the board. All of them move by the same whole pixels while
  /// the camera does, and so does the board: they never tremble against each other, or against their cities. What counts are the pixels
  /// of the screen, which can be a lot smaller than the ones that the interface is measured in.
  /// </summary>
  private readonly record struct Hooks(Camera3D Camera, Vector2 Screen, float Scale, float Pixels) {
    private readonly Vector2 _origin = Camera.UnprojectPosition(Vector3.Zero);

    /// <summary>How large a tile is on the screen.</summary>
    public float Tile => Screen.Y / Camera.Size;

    /// <param name="sign">What to hang.</param>
    /// <param name="anchor">From which point of the board.</param>
    /// <param name="scale">How large.</param>
    /// <param name="lift">How far above it.</param>
    /// <param name="shift">How far to the right of it.</param>
    public void Hang(Control sign, Vector3 anchor, float scale, float lift = 0f, float shift = 0f) {
      var area = AreaOf(anchor, sign.Size * scale, lift, shift);
      sign.Visible = !Camera.IsPositionBehind(anchor) && area.Grow(EDGE).Intersects(new Rect2(Vector2.Zero, Screen));
      if (!sign.Visible) return;
      sign.Scale = new Vector2(scale, scale);
      sign.Position = Whole(area.Position - _origin) + Whole(_origin);
    }

    private Vector2 Whole(Vector2 place) => (place * Pixels).Round() / Pixels;

    /// <summary>What something as large as that covers when it hangs there.</summary>
    public Rect2 AreaOf(Vector3 anchor, Vector2 size, float lift = 0f, float shift = 0f) =>
      new(Camera.UnprojectPosition(anchor) - (size * new Vector2(0.5f, 1f)) + new Vector2(shift, -lift), size);

    /// <summary>What there is to see of a piece: its face, the rest of the body, and the dial at its feet.</summary>
    public (Rect2 Face, Rect2 Body, Rect2 Dial) Outline(Figure piece) {
      var (top, foot) = (Camera.UnprojectPosition(piece.Place + new Vector3(0f, piece.Height, 0f)), Camera.UnprojectPosition(piece.Place));
      var (width, neck, radius) = (Tile * FACE_WIDTH * piece.Ring, Mathf.Lerp(top.Y, foot.Y, FACE_SHARE), Tile * DIAL_WIDTH * piece.Ring);
      return (
        new Rect2(top.X - (width * 0.5f), top.Y, width, neck - top.Y), new Rect2(top.X - (width * 0.5f), neck, width, foot.Y - neck),
        new Rect2(foot.X - radius, foot.Y - (radius * DIAL_ENDS), radius * 2f, radius * (DIAL_DEPTH + DIAL_ENDS)));
    }
  }

  /// <summary>How often the signs look for another place while the camera gets closer or farther.</summary>
  private const ulong ROOM_MS = 80;
  /// <summary>Signs have a shadow, too: a sign has left the screen only when that has.</summary>
  private const float EDGE = 8f;
}
