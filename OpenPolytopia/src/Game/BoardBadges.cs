namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What the sign of a city says.</summary>
internal sealed record CityBadge(string Name, Color Color, int Level, bool Capital, bool Connected, bool RewardWaiting, byte TeamId);

/// <summary>
/// Signs floating over the board, kept to the few words that help to decide: names of the cities, health of the
/// pieces that lost some, and the outcome of the attack under the pointer.
/// </summary>
internal sealed partial class BoardBadges : CanvasLayer {
  private const float VIEWPORT_MARGIN = 60f;
  private const float REFERENCE_ZOOM = 9.5f;
  /// <summary>Pixels of a tile below which names would cover each other, and health would only be noise.</summary>
  private const float FAR = 25f;
  private const float BREATH = 3f;
  private const float LIFT_SPEED = 14f;
  /// <summary>The part of a piece that tells what it is: signs may cover its feet, never its face.</summary>
  private const float FACE_SHARE = 0.42f;
  private const float FACE_WIDTH = 0.36f;
  /// <summary>How much worse it is to move a sign down than up.</summary>
  private const float DOWNWARDS = 4f;

  private sealed class CityEntry {
    public required CitySign Sign { get; init; }
    public Vector2I Tile;
    public Vector3 Anchor;
    /// <summary>How far the sign has moved to make room; nothing until it has been hung for the first time.</summary>
    public float? Lift;
  }

  private sealed class UnitEntry {
    public required HealthTag Tag { get; init; }
    public Node3D? Piece;
    public float Height;
    public Vector3 LastPlace;
  }

  private readonly Dictionary<uint, CityEntry> _cities = [];
  private readonly Dictionary<Vector2I, float?> _lastLifts = [];
  private readonly Dictionary<Vector2I, UnitEntry> _units = [];
  private readonly Dictionary<Vector2I, (Node3D Root, float Height)> _pieces = [];
  private readonly Stack<CitySign> _signPool = [];
  private readonly Stack<HealthTag> _tagPool = [];
  private readonly List<(ForecastTag Tag, Vector2I Tile, Vector3 Anchor)> _forecasts = [];

  private Transform3D _lastCamera;
  private float _lastZoom = -1f;
  private Vector2 _lastViewport;
  private bool _dirty = true;
  private bool _far;

  public override void _Ready() => SetProcess(true);

  public void SetCityBadge(uint index, Vector2I tile, Vector3 anchor, CityBadge badge) {
    if (!_cities.TryGetValue(index, out var entry)) _cities[index] = entry = new CityEntry { Sign = Take(_signPool), Lift = _lastLifts.GetValueOrDefault(tile) };
    (entry.Tile, entry.Anchor) = (tile, anchor);
    entry.Sign.Show(badge, _far || Crowded(tile));
    _dirty = true;
  }

  public void RemoveCityBadge(uint index) {
    if (!_cities.Remove(index, out var entry)) return;
    // Signs are taken down and put up again at every change: the new one starts from where the old one was.
    _lastLifts[entry.Tile] = entry.Lift;
    entry.Sign.Visible = false;
    _signPool.Push(entry.Sign);
  }

  public void ClearCityBadges() {
    _lastLifts.Clear();
    foreach (var entry in _cities.Values) {
      entry.Sign.Visible = false;
      _signPool.Push(entry.Sign);
    }
    _cities.Clear();
  }

  /// <summary>Tells where a piece stands, because the signs give way to it.</summary>
  public void SetPiece(Vector2I tile, Node3D root, float height) {
    var isNew = !_pieces.ContainsKey(tile);
    _pieces[tile] = (root, height);
    _dirty = true;
    if (isNew) ShortenAround(tile);
  }

  public void RemovePiece(Vector2I tile) {
    if (!_pieces.Remove(tile)) return;
    _dirty = true;
    ShortenAround(tile);
  }

  private void ShortenAround(Vector2I tile) {
    foreach (var entry in _cities.Values) {
      if (entry.Tile + Vector2I.Down == tile || entry.Tile + Vector2I.Right == tile) entry.Sign.Shorten(_far || Crowded(entry.Tile));
    }
  }

  /// <summary>A long name would cover the head of a piece on either side of the corner it hangs from.</summary>
  private bool Crowded(Vector2I tile) => _pieces.ContainsKey(tile + Vector2I.Down) || _pieces.ContainsKey(tile + Vector2I.Right);

  public void SetHealth(Vector2I pos, Node3D piece, float height, uint health, float ratio, bool poisoned) {
    if (!_units.TryGetValue(pos, out var entry)) _units[pos] = entry = new UnitEntry { Tag = Take(_tagPool) };
    entry.Piece = piece;
    entry.Height = height;
    entry.Tag.Show($"{health}", ratio, poisoned);
    _dirty = true;
  }

  public void RemoveHealth(Vector2I pos) {
    if (!_units.Remove(pos, out var entry)) return;
    entry.Tag.Visible = false;
    _tagPool.Push(entry.Tag);
  }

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

  public void ClearAll() {
    ClearCityBadges();
    ClearForecast();
    foreach (var entry in _units.Values) {
      entry.Tag.Visible = false;
      _tagPool.Push(entry.Tag);
    }
    _units.Clear();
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
    var viewport = GetViewport();
    if (viewport?.GetCamera3D() is not { } camera) return;

    var (place, zoom, screen) = (camera.GlobalTransform, camera.Size, viewport.GetVisibleRect().Size);
    var moved = _dirty || place != _lastCamera || !Mathf.IsEqualApprox(zoom, _lastZoom) || screen != _lastViewport;
    (_lastCamera, _lastZoom, _lastViewport, _dirty) = (place, zoom, screen, false);

    var far = screen.Y / zoom < FAR;
    if (far != _far) {
      _far = far;
      foreach (var entry in _cities.Values) entry.Sign.Shorten(far || Crowded(entry.Tile));
    }

    // Signs shrink a little when the board is seen from far away, but they can always be read.
    var hooks = new Hooks(camera, screen, Mathf.Clamp(REFERENCE_ZOOM / zoom, far ? 0.70f : 0.84f, 1.12f));
    var anyMoved = moved;
    foreach (var (pos, entry) in _units) {
      if (far || entry.Piece == null || !IsInstanceValid(entry.Piece) || HasForecast(pos)) {
        entry.Tag.Visible = false;
        continue;
      }
      var at = entry.Piece.GlobalPosition;
      if (!moved && at == entry.LastPlace) continue;
      anyMoved = true;
      entry.LastPlace = at;
      hooks.Hang(entry.Tag, at + new Vector3(0f, entry.Height, 0f));
    }

    if (!anyMoved) return;
    foreach (var entry in _cities.Values) {
      hooks.Hang(entry.Sign, entry.Anchor);
      if (!entry.Sign.Visible) continue;
      // It slides to its place, unless it has just appeared.
      var room = RoomFor(entry, hooks);
      var lift = entry.Lift is { } now && Mathf.Abs(room - now) > 0.5f ? Mathf.Lerp(now, room, 1f - Mathf.Exp(-LIFT_SPEED * (float)delta)) : room;
      _dirty |= lift != room;
      entry.Lift = lift;
      entry.Sign.Position -= new Vector2(0f, Mathf.Round(lift));
    }
    foreach (var (tag, _, anchor) in _forecasts) (hooks with { Scale = 1f }).Hang(tag, anchor);
  }

  private bool HasForecast(Vector2I tile) {
    foreach (var (_, at, _) in _forecasts) {
      if (at == tile) return true;
    }
    return false;
  }

  /// <summary>
  /// Hangs signs by the middle of their bottom from points of the board. All of them move by the same whole pixels while
  /// the camera does, so that they never tremble against each other.
  /// </summary>
  private readonly record struct Hooks(Camera3D Camera, Vector2 Screen, float Scale) {
    private readonly Vector2 _origin = Camera.UnprojectPosition(Vector3.Zero);

    public void Hang(Control sign, Vector3 anchor) {
      var at = Camera.UnprojectPosition(anchor);
      sign.Visible = !Camera.IsPositionBehind(anchor) &&
        at.X > -VIEWPORT_MARGIN && at.X < Screen.X + VIEWPORT_MARGIN && at.Y > -VIEWPORT_MARGIN && at.Y < Screen.Y + VIEWPORT_MARGIN;
      if (!sign.Visible) return;
      sign.Scale = new Vector2(Scale, Scale);
      sign.Position = (at - (sign.Size * Scale * new Vector2(0.5f, 1f)) - _origin).Round() + _origin.Round();
    }

    /// <summary>The upper part of a piece, in the same whole pixels.</summary>
    public Rect2 FaceOf(Vector3 foot, float height) {
      var (top, bottom) = (Camera.UnprojectPosition(foot + new Vector3(0f, height, 0f)), Camera.UnprojectPosition(foot + new Vector3(0f, height * (1f - FACE_SHARE), 0f)));
      var width = Screen.Y / Camera.Size * FACE_WIDTH;
      return new Rect2((top - new Vector2(width * 0.5f, 0f) - _origin).Round() + _origin.Round(), new Vector2(width, bottom.Y - top.Y));
    }
  }

  /// <summary>
  /// How much the sign of a city has to go up, or down when negative, to cover neither the health of a piece nor the face
  /// of the ones that stand in the city and in front of it: as little as possible.
  /// </summary>
  private float RoomFor(CityEntry entry, in Hooks hooks) {
    var plate = new Rect2(entry.Sign.Position, entry.Sign.Size * entry.Sign.Scale);
    var taken = new List<Rect2>();
    foreach (var unit in _units.Values) {
      if (unit.Tag.Visible) Take(new Rect2(unit.Tag.Position, unit.Tag.Size * unit.Tag.Scale).Grow(BREATH));
    }
    foreach (var tile in (Vector2I[])[entry.Tile, entry.Tile + Vector2I.One]) {
      if (_pieces.TryGetValue(tile, out var piece) && IsInstanceValid(piece.Root)) Take(hooks.FaceOf(piece.Root.GlobalPosition, piece.Height));
    }

    void Take(Rect2 area) {
      if (area.Position.X < plate.End.X && area.End.X > plate.Position.X && Mathf.Abs(area.GetCenter().Y - plate.GetCenter().Y) < plate.Size.Y * 6f) taken.Add(area);
    }

    // Above everything it still belongs to the city; below, it would look like the name of whoever stands in front.
    var (best, least) = (0f, float.PositiveInfinity);
    void Try(float lift) {
      var trouble = lift < 0f ? lift * -DOWNWARDS : lift;
      if (trouble >= least) return;
      var there = new Rect2(plate.Position - new Vector2(0f, lift), plate.Size);
      if (!taken.Exists(area => area.Intersects(there))) (best, least) = (lift, trouble);
    }
    Try(0f);
    foreach (var area in taken) {
      Try(plate.End.Y - area.Position.Y + 0.5f);
      Try(plate.Position.Y - area.End.Y - 0.5f);
    }
    return best;
  }

  // The signs ---------------------------------------------------------------------------------------------------

  private abstract partial class Sign : Control {
    protected float TextWidth(string text, int size) => GetThemeFont("font", "BadgeLabel").GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>Writes centered on the given height and returns the width.</summary>
    protected float Write(float x, float middle, string text, int size, Color color) {
      var font = GetThemeFont("font", "BadgeLabel");
      DrawString(font, new Vector2(x, middle + ((font.GetAscent(size) - font.GetDescent(size)) * 0.5f)), text, HorizontalAlignment.Left, -1, size, color);
      return TextWidth(text, size);
    }

    protected void Plate(Rect2 area, Color color) => DrawStyleBox(UiTheme.Sign(color), area);
  }

  /// <summary>
  /// Name of a city on a sign painted like its owner, after the level and a crown, or the mark of the cities that trade
  /// with the capital; the short one leaves the name out.
  /// </summary>
  private sealed partial class CitySign : Sign {
    private const int FONT = 17;
    private const float HEIGHT = 32f;
    private const float FACE = HEIGHT - 3f;
    private const float PAD = 9f;

    private CityBadge? _badge;
    private bool _short;

    public void Shorten(bool brief) {
      if (_badge != null) Show(_badge, brief);
    }

    public void Show(CityBadge badge, bool brief) {
      if (_badge == badge && _short == brief) return;
      (_badge, _short) = (badge, brief);
      var width = FACE + (brief ? PAD + 4f : 5f + TextWidth(badge.Name, FONT) + PAD);
      if (badge.Capital || badge.Connected) width += 21f;
      if (badge.TeamId is >= 1 and <= 4) width += 30f;
      Size = new Vector2(Mathf.Ceil(width), HEIGHT);
      QueueRedraw();
    }

    public override void _Draw() {
      if (_badge is not { } badge) return;
      var ground = UiTheme.Ground(badge.Color);
      var text = UiTheme.TextOn(ground);
      const float middle = FACE * 0.5f;
      Plate(new Rect2(0f, 0f, Size.X, HEIGHT), ground);
      Plate(new Rect2(-3f, -3f, FACE + 1f, HEIGHT + 3f), badge.RewardWaiting ? UiTheme.BrassLight : UiTheme.Paper);
      var level = badge.RewardWaiting ? "!" : $"{badge.Level}";
      Write((FACE * 0.5f) - 2.5f - (TextWidth(level, FONT + 2) * 0.5f), middle - 1f, level, FONT + 2, UiTheme.InkDeep);

      var x = FACE + 5f;
      if (badge.Capital || badge.Connected) {
        DrawTextureRect(UiTheme.Icon(badge.Capital ? "crown" : "link"), new Rect2(x, middle - 8.5f, 17f, 17f), false, text);
        x += 21f;
      }
      if (!_short) x += Write(x, middle, badge.Name, FONT, text) + 6f;
      if (badge.TeamId is not (>= 1 and <= 4)) return;
      Plate(new Rect2(x, 4f, 26f, FACE - 7f), UiTheme.Ground(BoardRenderer.TeamColor(badge.TeamId)));
      Write(x + 4f, middle - 1f, $"T{badge.TeamId}", 15, UiTheme.Cream);
    }
  }

  /// <summary>Health left to a wounded piece, green when it is poisoned.</summary>
  private sealed partial class HealthTag : Sign {
    private const int FONT = 17;

    private static readonly Color _venom = Color.FromHtml("#4F6E17");

    private string _health = "";
    private float _ratio;
    private bool _poisoned;

    public void Show(string health, float ratio, bool poisoned) {
      (_health, _ratio, _poisoned) = (health, Mathf.Clamp(ratio, 0f, 1f), poisoned);
      Size = new Vector2(38f, 30f);
      QueueRedraw();
    }

    public override void _Draw() {
      Plate(new Rect2(Vector2.Zero, Size), _poisoned ? _venom : UiTheme.Walnut);
      Write((Size.X - TextWidth(_health, FONT)) * 0.5f, 10.5f, _health, FONT, UiTheme.Cream);
      var bar = new Rect2(6f, Size.Y - 10f, Size.X - 12f, 4f);
      DrawRect(bar, new Color(UiTheme.Paper, 0.25f));
      DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * _ratio, bar.Size.Y)), GameHud.HealthColor(_ratio).Lightened(0.25f));
    }
  }

  /// <summary>Health before and after the attack under the pointer.</summary>
  private sealed partial class ForecastTag : Sign {
    private const int FONT = 21;

    private string _text = "";
    private Color _color;

    public void Show(string text, Color color) {
      (_text, _color) = (text, color);
      Size = new Vector2(Mathf.Ceil(TextWidth(text, FONT)) + 24f, 34f);
      QueueRedraw();
    }

    public override void _Draw() {
      Plate(new Rect2(Vector2.Zero, Size), _color);
      Write(12f, (Size.Y * 0.5f) - 2f, _text, FONT, UiTheme.Cream);
    }
  }
}
