namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Signs floating over the board, kept to the few words that help to decide: names of the cities, and the outcome of the attack under the pointer. How
/// the pieces are is on their stands, where it covers nobody. Where the signs hang is up to <see cref="Elbowroom"/>.
/// </summary>
internal sealed partial class BoardBadges : CanvasLayer {
  private const float REFERENCE_ZOOM = 9.5f;
  /// <summary>Signs shrink a little when the board is seen from far away, but they can always be read.</summary>
  private const float SMALLEST = 0.70f, LARGEST = 1.10f;
  /// <summary>Pixels of a tile below which pieces are too small to have a face.</summary>
  private const float FAR = 25f;
  /// <summary>Farther than this, in tiles, a forecast doesn't get in the way of a sign.</summary>
  private const int NEAR = 3;
  /// <summary>How often the signs look for another place while the camera gets closer or farther.</summary>
  private const ulong ROOM_MS = 80;
  private const float SLIDE_SPEED = 11f, CHEER_TIME = 0.75f;

  private sealed class CityEntry {
    public required CitySign Sign { get; init; }
    public required CityBadge Badge;
    public Vector2I Tile;
    public Vector3 Anchor;
    /// <summary>How it should hang, and how it does: nothing until it has been hung for the first time.</summary>
    public SignSpot Goal;
    public SignSpot? Now;
  }

  private readonly record struct View(Transform3D Camera, float Zoom, Vector2 Screen);

  private readonly Dictionary<uint, CityEntry> _cities = [];
  /// <summary>Where the signs were that have been taken down.</summary>
  private readonly Dictionary<Vector2I, SignSpot?> _lastSpots = [];
  private readonly Stack<CitySign> _signPool = [];
  private readonly Dictionary<Vector2I, Bystander> _pieces = [];
  private readonly List<ForecastTag> _forecasts = [];
  private readonly Dictionary<uint, CityGrowth> _growing = [];
  /// <summary>Cities whose level has just gone up, and how long ago.</summary>
  private readonly Dictionary<uint, float> _cheering = [];
  private readonly Elbowroom _room = new();

  private View _view;
  /// <summary>When there was a place for every sign the last time, and how close the camera was.</summary>
  private ulong _roomAt;
  private float _roomZoom = -1f;
  private bool _dirty = true, _sliding;
  private Vector2I? _lit;

  /// <summary>Whether every sign is where it should be for a camera that sees that much of the board.</summary>
  internal bool IsSettled(float zoom) => _roomZoom == zoom && !_sliding;
  internal IReadOnlyDictionary<Vector2I, Bystander> Bystanders => _pieces;

  public override void _Ready() {
    SetProcess(true);
    // The camera has to be where it is going to be in this frame. A sign that looks for its city a frame later swims behind it.
    ProcessPriority = 1;
  }

  // Cities ----------------------------------------------------------------------------------------------------------

  /// <summary>What is written on all the signs.</summary>
  internal IEnumerable<(Vector2I City, CityBadge Badge)> Signs => _cities.Values.Select(entry => (entry.Tile, entry.Badge));
  /// <summary>What is on the sign of a city, and the sign itself.</summary>
  internal (CityBadge Badge, CitySign Sign)? SignAt(Vector2I city) => _cities.Values.FirstOrDefault(entry => entry.Tile == city) is { } known ? (known.Badge, known.Sign) : null;

  public void SetCityBadge(uint index, Vector2I tile, Vector3 anchor, CityBadge badge) {
    if (!_cities.TryGetValue(index, out var entry)) _cities[index] = entry = new CityEntry { Sign = TakeSign(), Badge = badge, Now = _lastSpots.GetValueOrDefault(tile) };
    (entry.Badge, entry.Tile, entry.Anchor) = (badge, tile, anchor);
    entry.Sign.Show(badge);
    entry.Sign.Light(tile == _lit);
    entry.Sign.Fill(_growing.GetValueOrDefault(index));
    entry.Sign.Jump(JumpOf(index));
    _dirty = true;
  }

  private CitySign TakeSign() {
    while (_signPool.TryPop(out var used)) if (IsInstanceValid(used)) return used;
    var fresh = new CitySign { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
    AddChild(fresh);
    return fresh;
  }

  private void PutAway(CitySign sign) {
    sign.Visible = false;
    _signPool.Push(sign);
  }

  public void RemoveCityBadge(uint index) {
    if (!_cities.Remove(index, out var entry)) return;
    // Signs are taken down and put up again at every change: the new one starts from where the old one was.
    _lastSpots[entry.Tile] = entry.Now;
    PutAway(entry.Sign);
    _dirty = true;
  }

  public void ClearCityBadges() {
    _lastSpots.Clear();
    _growing.Clear();
    _cheering.Clear();
    foreach (var entry in _cities.Values) PutAway(entry.Sign);
    _cities.Clear();
  }

  /// <summary>Lights up the sign of a city, and puts out the others.</summary>
  public void Light(Vector2I? tile) {
    if (_lit == tile) return;
    _lit = tile;
    foreach (var entry in _cities.Values) entry.Sign.Light(entry.Tile == tile);
    _dirty = true;
  }

  // Cities that grow ------------------------------------------------------------------------------------------------

  /// <summary>People have left for a city: its sign unfolds, see <see cref="CityGrowth.Expect"/>.</summary>
  public void Expect(uint index, int people, int coming, float open) {
    if (!_growing.TryGetValue(index, out var growth)) _growing[index] = growth = new CityGrowth();
    growth.Expect(people, coming, open);
    if (_cities.TryGetValue(index, out var entry)) entry.Sign.Fill(growth);
  }

  /// <summary>Some of them have arrived.</summary>
  public void Arrive(uint index, int people) => _growing.GetValueOrDefault(index)?.Arrive(people);

  /// <summary>The number on the sign of a city jumps for joy, because it has just gone up.</summary>
  public void Cheer(uint index) => _cheering[index] = 0f;

  /// <summary>How high the number of a city is right now, from 0 to 1: up in no time, and back at its ease.</summary>
  private float JumpOf(uint index) => _cheering.TryGetValue(index, out var time) && time < CHEER_TIME ? Mathf.Sin(Mathf.Pi * Mathf.Pow(time / CHEER_TIME, 0.55f)) : 0f;

  /// <summary>Goes on with the signs that unfold or fold, and with the numbers that are in the air.</summary>
  private void Grow(float delta) {
    foreach (var (index, growth) in _growing.ToList()) {
      growth.Move(delta);
      if (growth.IsOver) _growing.Remove(index);
      if (_cities.TryGetValue(index, out var entry)) entry.Sign.Fill(growth.IsOver ? null : growth);
    }
    foreach (var (index, time) in _cheering.ToList()) {
      _cheering[index] = time + delta;
      if (_cities.TryGetValue(index, out var entry)) entry.Sign.Jump(JumpOf(index));
      if (time + delta >= CHEER_TIME) _cheering.Remove(index);
    }
  }

  // Pieces and fights -----------------------------------------------------------------------------------------------

  /// <summary>Tells where a piece stands, because the signs give way to it.</summary>
  public void SetPiece(Vector2I tile, Bystander piece) {
    _pieces[tile] = piece;
    _dirty = true;
  }

  public void RemovePiece(Vector2I tile) => _dirty |= _pieces.Remove(tile);

  /// <summary>Writes the outcome of an attack over the pieces that take part in it.</summary>
  public void Forecast(Vector2I tile, Vector3 anchor, string text, Color color) {
    var tag = new ForecastTag(text, color) { Tile = tile, Anchor = anchor };
    AddChild(tag);
    _forecasts.Add(tag);
    _dirty = true;
  }

  public void ClearForecast() {
    if (_forecasts.Count == 0) return;
    foreach (var tag in _forecasts) tag.QueueFree();
    _forecasts.Clear();
    _dirty = true;
  }

  public void ClearAll() {
    ClearCityBadges();
    ClearForecast();
    _pieces.Clear();
  }

  // Where they hang -------------------------------------------------------------------------------------------------

  public override void _Process(double delta) {
    if (_growing.Count + _cheering.Count > 0) Grow((float)delta);
    var viewport = GetViewport();
    if (viewport?.GetCamera3D() is not { } camera) return;

    var view = new View(camera.GlobalTransform, camera.Size, viewport.GetVisibleRect().Size);
    var changed = _dirty || view.Screen != _view.Screen;
    var moved = changed || view != _view;
    (_view, _dirty) = (view, false);

    var hooks = new Hooks(camera, view.Screen, Mathf.Clamp(Mathf.Pow(REFERENCE_ZOOM / view.Zoom, 1f / 3f), SMALLEST, LARGEST), IsometricCamera.PixelsPerUnit(viewport));
    // How signs hang depends on what is around them. While the camera slides over the board that stays the same, and while it gets
    // closer it doesn't change much from one frame to the next.
    var now = Time.GetTicksMsec();
    if (changed || (view.Zoom != _roomZoom && now - _roomAt >= ROOM_MS)) {
      FindRoom(hooks);
      (_roomZoom, _roomAt, moved) = (view.Zoom, now, true);
    }
    if (moved || _sliding) HangCities(hooks, (float)delta);
    if (!moved) return;
    foreach (var tag in _forecasts) hooks.Hang(tag, tag.Anchor, 1f);
  }

  /// <summary>Decides how every sign should hang: first the cities that matter most, and the others where there is still room.</summary>
  private void FindRoom(Hooks hooks) {
    _room.Clear();
    foreach (var entry in _cities.Values.OrderByDescending(Importance).ThenBy(entry => entry.Tile.Y).ThenBy(entry => entry.Tile.X)) {
      _room.Turn();
      if (hooks.Tile >= FAR) {
        for (var y = -1; y <= 2; y++) {
          for (var x = -1; x <= 2; x++) if (_pieces.TryGetValue(entry.Tile + new Vector2I(x, y), out var piece)) _room.Avoid(piece, hooks);
        }
        foreach (var tag in _forecasts) if ((tag.Tile - entry.Tile).LengthSquared() <= NEAR * NEAR) _room.AvoidForecast(hooks.AreaOf(tag.Anchor, tag.Size));
      }
      entry.Goal = _room.Hang(entry.Goal, spot => hooks.AreaOf(entry.Anchor, entry.Sign.SizeWith(spot.Name) * hooks.Scale * spot.Size, spot.Lift * hooks.Tile, spot.Shift * hooks.Tile));
    }
  }

  private int Importance(CityEntry entry) => (entry.Tile == _lit ? 1000 : 0) + (entry.Badge.RewardWaiting ? 400 : 0) + (entry.Badge.Capital ? 200 : 0) + entry.Badge.Level;

  /// <summary>Hangs the signs where they should be. They slide there, unless they have just appeared.</summary>
  private void HangCities(Hooks hooks, float delta) {
    _sliding = false;
    var share = 1f - Mathf.Exp(-SLIDE_SPEED * delta);
    foreach (var entry in _cities.Values) {
      var now = entry.Now?.Towards(entry.Goal, share) ?? entry.Goal;
      entry.Now = now;
      _sliding |= now != entry.Goal;
      entry.Sign.Open(now.Name);
      hooks.Hang(entry.Sign, entry.Anchor, hooks.Scale * now.Size, now.Lift * hooks.Tile, now.Shift * hooks.Tile);
    }
  }
}
