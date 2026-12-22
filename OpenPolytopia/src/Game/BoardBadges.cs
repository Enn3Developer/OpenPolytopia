namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What the sign of a city says.</summary>
internal sealed record CityBadge(string Name, Color Color, int Level, bool Capital, bool RewardWaiting, byte TeamId);

/// <summary>
/// Signs floating over the board, kept to the few words that help to decide: names of the cities, health of the
/// pieces that lost some, and the outcome of the attack under the pointer.
/// </summary>
internal sealed partial class BoardBadges : CanvasLayer {
  private const float VIEWPORT_MARGIN = 60f;
  private const float REFERENCE_ZOOM = 9.5f;

  private sealed class CityEntry {
    public required CitySign Sign { get; init; }
    public Vector2I Tile;
    public Vector3 Anchor;
  }

  private sealed class UnitEntry {
    public required HealthTag Tag { get; init; }
    public Node3D? Piece;
    public float Height;
    public Vector3 LastPlace;
  }

  private readonly Dictionary<uint, CityEntry> _cities = [];
  private readonly Dictionary<Vector2I, UnitEntry> _units = [];
  private readonly HashSet<Vector2I> _occupied = [];
  private readonly Stack<CitySign> _signPool = [];
  private readonly Stack<HealthTag> _tagPool = [];
  private readonly List<(ForecastTag Tag, Vector2I Tile, Vector3 Anchor)> _forecasts = [];

  private Transform3D _lastCamera;
  private float _lastZoom = -1f;
  private Vector2 _lastViewport;
  private bool _dirty = true;

  public override void _Ready() => SetProcess(true);

  public void SetCityBadge(uint index, Vector2I tile, Vector3 anchor, CityBadge badge) {
    if (!_cities.TryGetValue(index, out var entry)) _cities[index] = entry = new CityEntry { Sign = Take(_signPool) };
    (entry.Tile, entry.Anchor) = (tile, anchor);
    entry.Sign.Show(badge, Crowded(tile));
    _dirty = true;
  }

  public void RemoveCityBadge(uint index) {
    if (!_cities.Remove(index, out var entry)) return;
    entry.Sign.Visible = false;
    _signPool.Push(entry.Sign);
  }

  public void ClearCityBadges() {
    foreach (var entry in _cities.Values) {
      entry.Sign.Visible = false;
      _signPool.Push(entry.Sign);
    }
    _cities.Clear();
  }

  /// <summary>Tells where pieces stand, because the signs give way to them.</summary>
  public void SetOccupied(Vector2I tile, bool occupied) {
    if (occupied ? !_occupied.Add(tile) : !_occupied.Remove(tile)) return;
    foreach (var entry in _cities.Values) {
      if (entry.Tile + Vector2I.Down != tile && entry.Tile + Vector2I.Right != tile) continue;
      entry.Sign.Shorten(Crowded(entry.Tile));
      _dirty = true;
    }
  }

  /// <summary>A long name would cover the head of a piece on either side of the corner it hangs from.</summary>
  private bool Crowded(Vector2I tile) => _occupied.Contains(tile + Vector2I.Down) || _occupied.Contains(tile + Vector2I.Right);

  public void SetHealth(Vector2I pos, Node3D piece, float height, uint health, float ratio) {
    if (!_units.TryGetValue(pos, out var entry)) _units[pos] = entry = new UnitEntry { Tag = Take(_tagPool) };
    entry.Piece = piece;
    entry.Height = height;
    entry.Tag.Show($"{health}", ratio);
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
    _occupied.Clear();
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

    // Signs shrink a little when the board is seen from far away, but they can always be read.
    var scale = Mathf.Clamp(REFERENCE_ZOOM / zoom, 0.84f, 1.12f);
    var anyMoved = moved;
    foreach (var (pos, entry) in _units) {
      if (entry.Piece == null || !IsInstanceValid(entry.Piece) || _forecasts.Exists(f => f.Tile == pos)) {
        entry.Tag.Visible = false;
        continue;
      }
      var at = entry.Piece.GlobalPosition;
      if (!moved && at == entry.LastPlace) continue;
      anyMoved = true;
      entry.LastPlace = at;
      Hang(camera, screen, entry.Tag, at + new Vector3(0f, entry.Height, 0f), scale);
    }

    if (!anyMoved) return;
    foreach (var entry in _cities.Values) {
      Hang(camera, screen, entry.Sign, entry.Anchor, scale);
      if (entry.Sign.Visible) MakeRoom(entry.Sign);
    }
    foreach (var (tag, _, anchor) in _forecasts) Hang(camera, screen, tag, anchor, 1f);
  }

  /// <summary>Centers the bottom of a sign on a point of the board.</summary>
  private static void Hang(Camera3D camera, Vector2 screen, Control sign, Vector3 anchor, float scale) {
    var at = camera.UnprojectPosition(anchor);
    var visible = !camera.IsPositionBehind(anchor) &&
      at.X > -VIEWPORT_MARGIN && at.X < screen.X + VIEWPORT_MARGIN && at.Y > -VIEWPORT_MARGIN && at.Y < screen.Y + VIEWPORT_MARGIN;
    sign.Visible = visible;
    if (!visible) return;
    sign.Scale = new Vector2(scale, scale);
    sign.Position = new Vector2(at.X - (sign.Size.X * scale * 0.5f), at.Y - (sign.Size.Y * scale)).Round();
  }

  /// <summary>The health of the piece in front of a city would cover its name: the sign moves up a bit.</summary>
  private void MakeRoom(Control sign) {
    var plate = new Rect2(sign.Position, sign.Size * sign.Scale);
    var lift = 0f;
    foreach (var entry in _units.Values) {
      if (!entry.Tag.Visible) continue;
      var tag = new Rect2(entry.Tag.Position, entry.Tag.Size * entry.Tag.Scale);
      if (tag.Position.Y > plate.Position.Y && tag.Intersects(plate)) lift = Mathf.Max(lift, plate.End.Y - tag.Position.Y);
    }
    if (lift > 0f) sign.Position -= new Vector2(0f, Mathf.Min(lift, plate.Size.Y));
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

  /// <summary>Name of a city on a sign painted like its owner, after the level; the short one leaves the name out.</summary>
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
      var width = FACE + (brief ? PAD : 5f + TextWidth(badge.Name, FONT) + PAD);
      if (badge.Capital) width += 21f;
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
      if (badge.Capital) {
        DrawTextureRect(UiTheme.Icon("crown"), new Rect2(x, middle - 8.5f, 17f, 17f), false, text);
        x += 21f;
      }
      if (!_short) x += Write(x, middle, badge.Name, FONT, text) + 6f;
      if (badge.TeamId is not (>= 1 and <= 4)) return;
      Plate(new Rect2(x, 4f, 26f, FACE - 7f), UiTheme.Ground(BoardRenderer.TeamColor(badge.TeamId)));
      Write(x + 4f, middle - 1f, $"T{badge.TeamId}", 15, UiTheme.Cream);
    }
  }

  /// <summary>Health left to a wounded piece.</summary>
  private sealed partial class HealthTag : Sign {
    private const int FONT = 17;

    private string _health = "";
    private float _ratio;

    public void Show(string health, float ratio) {
      (_health, _ratio) = (health, Mathf.Clamp(ratio, 0f, 1f));
      Size = new Vector2(38f, 30f);
      QueueRedraw();
    }

    public override void _Draw() {
      Plate(new Rect2(Vector2.Zero, Size), UiTheme.Walnut);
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
