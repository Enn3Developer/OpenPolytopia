namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// How a match went, on a page out of somebody's notebook: a line for everybody, drawn with a pencil in their color from the
/// first turn to the last. The pointer asks how things were at a turn.
/// </summary>
public sealed partial class ScoreStrip : Control {
  private const float SQUARE = 13f, LEFT = 15f, RIGHT = 35f, TOP = 20f, BOTTOM = 23f, TILT = -0.7f;
  /// <summary>Heads next to the lines, of those who are still there and of those who aren't.</summary>
  private const float HEAD = 27f, SMALL_HEAD = 20f;
  /// <summary>More players than these get smaller heads and thinner lines.</summary>
  private const int FEW = 6;
  /// <summary>With more players than these only the best and one's own stand out, or nobody would find anything.</summary>
  private const int MANY = 8, BEST = 3;
  private const int FONT = 12;
  /// <summary>Seconds that it takes to draw all the lines.</summary>
  private const double DRAWING = 1.3;
  /// <summary>How far a hand goes from a straight line, and how often.</summary>
  private const float SHAKE = 0.75f, STROKE = 7f;

  private static readonly Color _sheet = Color.FromHtml("#FEFCF5"), _squares = Color.FromHtml("#C9DCE4"), _tape = Color.FromHtml("#E9D9A8"), _pencil = Color.FromHtml("#8C8379");

  /// <param name="IsMine">Whether it's about whoever is looking.</param>
  /// <param name="IsFaint">Whether it's only there to show what the others were up to.</param>
  private sealed record Line(uint Player, Color Color, uint[] Scores, bool IsOut, bool IsMine, bool IsFaint, float Width, Vector2[] Points, Medallion Head);

  private readonly List<Line> _lines = [];
  private IReadOnlyDictionary<uint, string> _names = new Dictionary<uint, string>();
  private Tween? _tween;
  private float _drawn = 1f;
  private int _turns;
  private uint _best;

  /// <summary>Whether there is anything to see.</summary>
  public bool HasStory => _lines.Count > 0;

  public ScoreStrip() {
    CustomMinimumSize = new Vector2(340f, 200f);
    MouseFilter = MouseFilterEnum.Stop;
    TooltipText = " ";
    Resized += Plot;
  }

  /// <param name="tale">The match in numbers.</param>
  /// <param name="players">Who played it.</param>
  /// <param name="mine">Whose lines have to stand out.</param>
  /// <param name="winner">Who has won.</param>
  public void Show(MatchTale tale, IReadOnlyList<GamePlayerData> players, IReadOnlyCollection<uint> mine, uint winner) {
    ArgumentNullException.ThrowIfNull(tale);
    Clear();
    _names = players.ToDictionary(player => player.PlayerId, player => player.Name);
    _turns = tale.Players.Select(player => player.Scores.Length).DefaultIfEmpty().Max();
    _best = tale.Players.SelectMany(player => player.Scores).DefaultIfEmpty().Max();
    // A line takes two points, and some points.
    if (_turns < 3 || _best == 0) return;
    var isCrowded = tale.Players.Count > FEW;
    var best = tale.Players.Where(player => player.Scores.Length == _turns).OrderByDescending(player => player.Scores[^1]).Take(BEST).Select(player => player.PlayerId).Append(winner).ToHashSet();
    // Whoever matters is drawn last, over the others.
    foreach (var told in tale.Players.OrderBy(player => mine.Contains(player.PlayerId) ? 2 : best.Contains(player.PlayerId) ? 1 : 0)) {
      if (players.FirstOrDefault(player => player.PlayerId == told.PlayerId) is not { } player) continue;
      var (color, isMine) = (TechCatalog.ColorOf(player.PlayerId, player.Paint), mine.Contains(player.PlayerId));
      var head = new Medallion(isCrowded && !isMine ? SMALL_HEAD : HEAD, color, PortraitStudio.Head((TribeType)player.Tribe, color)) { Visible = false };
      AddChild(head);
      var isFaint = tale.Players.Count > MANY && !isMine && !best.Contains(player.PlayerId);
      _lines.Add(new Line(player.PlayerId, color, told.Scores, told.Scores.Length < _turns, isMine, isFaint, isMine ? 3f : isCrowded ? 1.5f : 2.1f, new Vector2[told.Scores.Length], head));
    }
    Plot();
    DrawUpTo(0f);
    _tween = CreateTween();
    _tween.TweenMethod(Callable.From<float>(DrawUpTo), 0f, 1f, DRAWING).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
  }

  private void Clear() {
    _tween?.Kill();
    foreach (var line in _lines) line.Head.QueueFree();
    _lines.Clear();
    _drawn = 1f;
    QueueRedraw();
  }

  /// <summary>Whoever is in a hurry gets all of it at once.</summary>
  public void Finish() {
    _tween?.Kill();
    DrawUpTo(1f);
  }

  /// <summary>Goes on drawing up to some point of the match, from 0 to 1.</summary>
  internal void DrawUpTo(float drawn) {
    _drawn = drawn;
    PlaceHeads();
    QueueRedraw();
  }

  /// <summary>Whether the pencil has already got to the place where somebody went out.</summary>
  private bool HasEnded(Line line) => line.IsOut && (line.Points.Length - 1f) / (_turns - 1f) <= _drawn;

  private Rect2 Area => new(LEFT, TOP, Size.X - LEFT - RIGHT, Size.Y - TOP - BOTTOM);
  private Vector2 PointOf(int turn, float score) => new(Area.Position.X + (Area.Size.X * turn / (_turns - 1)), Area.End.Y - (Area.Size.Y * score / _best));

  private void Plot() {
    PivotOffset = Size * 0.5f;
    RotationDegrees = TILT;
    if (_turns < 2) return;
    foreach (var line in _lines) for (var i = 0; i < line.Points.Length; i++) line.Points[i] = PointOf(i, line.Scores[i]);
    PlaceHeads();
    QueueRedraw();
  }

  /// <summary>Where a line has got to.</summary>
  private Vector2 TipOf(Line line) {
    var at = Mathf.Min(_drawn * (_turns - 1), line.Points.Length - 1);
    var turn = Mathf.Min((int)at, line.Points.Length - 1);
    return turn + 1 < line.Points.Length ? line.Points[turn].Lerp(line.Points[turn + 1], at - turn) : line.Points[turn];
  }

  /// <summary>Everybody's head is at the point of their pencil. The ones that would cover each other move apart, up or down.</summary>
  private void PlaceHeads() {
    foreach (var line in _lines.Where(HasEnded)) {
      // With a lot of people around, the ones that are gone make room for the others.
      line.Head.Visible = _lines.Count <= FEW || line.IsMine;
      line.Head.Size = new Vector2(SMALL_HEAD, SMALL_HEAD);
      line.Head.Position = line.Points[^1] + new Vector2(9f, -SMALL_HEAD * 0.5f);
    }
    var heads = _lines.Where(line => !HasEnded(line) && !line.IsFaint).Select(line => (line.Head, Tip: TipOf(line))).OrderBy(head => head.Tip.Y).ToList();
    if (heads.Count == 0) return;
    var places = heads.Select(head => head.Tip.Y).ToArray();
    var (top, bottom) = (HEAD * 0.4f, Size.Y - (HEAD * 0.6f));
    var apart = Mathf.Min(heads[0].Head.CustomMinimumSize.Y * 0.98f, (bottom - top) / Mathf.Max(1, heads.Count - 1));
    for (var round = 0; round < 40; round++) {
      for (var i = 0; i + 1 < places.Length; i++) {
        if (places[i + 1] - places[i] is var gap && gap >= apart) continue;
        var push = (apart - gap) * 0.5f;
        (places[i], places[i + 1]) = (places[i] - push, places[i + 1] + push);
      }
      for (var i = 0; i < places.Length; i++) places[i] = Mathf.Max(top + (apart * i), Mathf.Min(places[i], bottom - (apart * (places.Length - 1 - i))));
    }
    for (var i = 0; i < heads.Count; i++) {
      var head = heads[i].Head;
      (head.Visible, head.Size) = (true, head.CustomMinimumSize);
      head.Position = new Vector2(heads[i].Tip.X + 4f, places[i] - (head.Size.Y * 0.5f));
    }
  }

  public override void _Draw() {
    DrawPage();
    if (_lines.Count == 0) return;
    DrawNumbers();
    foreach (var line in _lines) DrawLine(line);
  }

  /// <summary>Squared paper, torn out along one side and stuck there with two pieces of tape.</summary>
  private void DrawPage() {
    var edge = new List<Vector2> { new(4f, 2f), new(Size.X - 2f, 0f), new(Size.X, Size.Y - 3f) };
    for (var x = Size.X - 12f; x > 8f; x -= 9f) edge.Add(new Vector2(x, Size.Y - (Mathf.Abs(Mathf.Sin(x * 12.9f)) * 4f) - 1f));
    edge.Add(new Vector2(0f, Size.Y - 2f));
    for (var i = 3; i > 0; i--) DrawColoredPolygon([.. edge.Select(p => p + new Vector2(i * 0.8f, i * 1.7f))], new Color(0.2f, 0.13f, 0.08f, 0.09f));
    DrawColoredPolygon([.. edge], _sheet);
    for (var x = SQUARE; x < Size.X - 3f; x += SQUARE) DrawLine(new Vector2(x, 3f), new Vector2(x, Size.Y - 6f), _squares, 1f, true);
    for (var y = SQUARE; y < Size.Y - 7f; y += SQUARE) DrawLine(new Vector2(3f, y), new Vector2(Size.X - 3f, y), _squares, 1f, true);
    foreach (var (x, turn) in ((float, float)[])[(24f, -0.12f), (Size.X - 24f, 0.09f)]) {
      DrawSetTransform(new Vector2(x, 1f), turn);
      DrawRect(new Rect2(-24f, -8f, 48f, 16f), new Color(_tape, 0.86f));
      DrawSetTransform(Vector2.Zero);
    }
  }

  /// <summary>A few turns below, and a round number of points: enough to know what one is looking at.</summary>
  private void DrawNumbers() {
    var font = GetThemeFont("font", "Label");
    var step = _turns <= 14 ? 2 : _turns <= 32 ? 5 : _turns <= 75 ? 10 : 25;
    void Write(string text, Vector2 at, HorizontalAlignment align) {
      var wide = font.GetStringSize(text, fontSize: FONT).X;
      DrawString(font, at - new Vector2(align == HorizontalAlignment.Center ? wide * 0.5f : 0f, 0f), text, fontSize: FONT, modulate: _pencil);
    }
    for (var turn = step; turn < _turns; turn += step) {
      var at = PointOf(turn - 1, 0f);
      DrawLine(at, at + new Vector2(0f, 4f), _pencil, 1.2f, true);
      Write($"{turn}", at + new Vector2(0f, 16f), HorizontalAlignment.Center);
    }
    Scribble([PointOf(0, 0f), PointOf(_turns - 1, 0f)], new Color(_pencil, 0.8f), 1.3f, 3);
    var unit = Mathf.Pow(10f, Mathf.Floor(Mathf.Log(_best) / Mathf.Log(10f)));
    var round = _best / unit >= 5f ? unit * 5f : _best / unit >= 2f ? unit * 2f : unit;
    var level = PointOf(0, round);
    for (var x = level.X; x < PointOf(_turns - 1, 0f).X; x += 9f) DrawLine(new Vector2(x, level.Y), new Vector2(x + 4f, level.Y), new Color(_pencil, 0.5f), 1f, true);
    Write($"{round}", level + new Vector2(2f, -4f), HorizontalAlignment.Left);
  }

  private void DrawLine(Line line) {
    var upTo = _drawn * (_turns - 1);
    var points = new List<Vector2>();
    for (var i = 0; i < line.Points.Length && i <= upTo; i++) points.Add(line.Points[i]);
    if (points.Count == 0) return;
    var tip = TipOf(line);
    if (points[^1] != tip) points.Add(tip);
    var ink = UiTheme.OnPaper(line.Color);
    if (points.Count > 1) {
      // A pencil never goes twice over the same place.
      if (!line.IsFaint) Scribble(points, new Color(ink, 0.35f), line.Width * 1.7f, (int)line.Player + 40);
      Scribble(points, new Color(ink, line.IsFaint ? 0.4f : 0.95f), line.Width, (int)line.Player);
    }
    if (!HasEnded(line)) return;
    // Here somebody went out.
    foreach (var way in (Vector2[])[new(4.5f, 4.5f), new(4.5f, -4.5f)]) Scribble([tip - way, tip + way], line.IsFaint ? new Color(ink, 0.5f) : ink, line.IsFaint ? 1.6f : 2.2f, (int)line.Player);
  }

  /// <summary>A line as a hand draws it: it knows where it's going, and gets there more or less straight.</summary>
  private void Scribble(IReadOnlyList<Vector2> points, Color color, float width, int hand) {
    var path = new List<Vector2> { points[0] };
    for (var i = 0; i + 1 < points.Count; i++) {
      var (from, to) = (points[i], points[i + 1]);
      var steps = Math.Max(1, Mathf.RoundToInt(from.DistanceTo(to) / STROKE));
      var across = (to - from).Orthogonal().Normalized();
      for (var step = 1; step <= steps; step++) {
        var at = from.Lerp(to, step / (float)steps);
        path.Add(at + (across * SHAKE * (Mathf.Sin((at.X * 0.21f) + (hand * 2.4f)) + (0.6f * Mathf.Sin((at.X * 0.53f) + (hand * 5.1f)))) * (step == steps && i + 2 == points.Count ? 0f : 1f)));
      }
    }
    if (path.Count > 1) DrawPolyline([.. path], color, width, antialiased: true);
  }

  /// <summary>How everybody was doing at the turn below the pointer; with a crowd, how the first ones were, and whoever is looking.</summary>
  public override string _GetTooltip(Vector2 atPosition) {
    if (_lines.Count == 0) return "";
    var turn = Mathf.Clamp(Mathf.RoundToInt((atPosition.X - Area.Position.X) / Area.Size.X * (_turns - 1)), 0, _turns - 1);
    var ranked = _lines.Where(line => line.Scores.Length > turn).OrderByDescending(line => line.Scores[turn]).ToList();
    var told = ranked.Select((line, i) => (line, i)).Where(place => ranked.Count <= MANY || place.i < MANY - 2 || place.line.IsMine)
      .Select(place => $"{place.i + 1}. {_names.GetValueOrDefault(place.line.Player, "")}: {place.line.Scores[turn]}");
    return string.Join("\n", told.Prepend(turn == _turns - 1 ? "At the end" : $"Turn {turn + 1}"));
  }
}
