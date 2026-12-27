using System.Numerics;

namespace ModelForge.Check;

/// <summary>
/// Finds what is wrong with a model. It turns the model in front of its eye like somebody at the table does, and says what one can see from
/// there: what is hidden inside doesn't interest anybody.
/// </summary>
public sealed class Inspector {
  /// <summary>How large a point of the picture is. A tile is one unit wide.</summary>
  private const float POINT = .004f;
  /// <summary>So close behind each other, two faces are one for the graphics card.</summary>
  private const float SAME = .0003f;
  /// <summary>Holes and flickers smaller than this across can't be seen, and most of them are none: a few points right on an edge.</summary>
  private const float SMALL = .008f;
  /// <summary>The same for what shows only from below, when a piece is lifted or tips over.</summary>
  private const float SMALL_BELOW = .016f;

  /// <summary>How high to look from, and how many times on the way around.</summary>
  private static readonly (float Above, int Times)[] _views = [(5, 6), (35, 6), (65, 3), (90, 1)], _below = [(-25, 3), (-70, 1)];

  /// <summary>Folders with things that always stand on something: nobody will ever see them from below, or what is under the ground.</summary>
  private static readonly string[] _planted = ["animals", "buildings", "cities", "crops", "fruit", "ground", "markers", "mountains", "occasions", "ore", "resources", "table", "terrain", "trees"];

  /// <summary>The tiles themselves: at the edge of the board one sees how thick they are.</summary>
  private static readonly string[] _tiles = ["terrain/land_", "terrain/fog_", "terrain/water", "terrain/shore"];

  /// <summary>Where players look from: like the camera of the game, and from above.</summary>
  private static readonly (float Around, float Above)[] _player = [(45, 40), (0, 90)];

  /// <summary>How far a face has to look up to be a floor. The slope at the edge of a mound isn't one, and roads may go in there.</summary>
  private const float LEVEL = .97f;
  /// <summary>How large a floor is at least. A road may also lie over a step or a board: they are only on the ground, and nobody lives on them.</summary>
  private const float ROOM = .03f;

  private readonly Eye _eye = new(), _other = new();
  /// <summary>What is wrong with every point of the picture.</summary>
  private Marks[] _marks = [];
  private readonly Stack<int> _next = new();

  [Flags]
  private enum Marks : byte { None, Hole = 1, Flicker = 2, Shade = 4, Road = 8 }

  /// <param name="model">What to look at.</param>
  /// <param name="roads">What may lie below it.</param>
  public List<Finding> Look(Carving model, IReadOnlyList<Roads.Bed> roads) {
    if (Numbers(model) is { } broken) return [broken];
    var found = new List<Finding>();
    var folder = model.Path.Split('/')[0];
    var planted = _planted.Contains(folder);
    Paint(model, found);
    Seams(model, found);
    Turn(model, planted, !planted || _tiles.Any(tile => model.Path.StartsWith(tile, StringComparison.Ordinal)) ? float.MinValue : 0, found);
    Stance(model, planted, folder == "units", found);
    Cross(model, roads, found);
    return found;
  }

  private static string At(Vector3 p) => FormattableString.Invariant($"({p.X:0.000} {p.Y:0.000} {p.Z:0.000})");

  // In the file --------------------------------------------------------------------------------------------------------------

  private static Finding? Numbers(Carving model) {
    if (model.Count == 0) return new Finding(Flaw.Broken, 1, "there is nothing in it");
    if (model.Normals.Length == 0 || model.Paints.Length == 0) return new Finding(Flaw.Broken, 1, "it has no normals, or no paint");
    if (Array.FindIndex(model.Points, p => !float.IsFinite(p.X + p.Y + p.Z)) is >= 0 and var corner) return new Finding(Flaw.Broken, 1, $"corner {corner} is nowhere");
    // A normal as long as nothing makes a face black.
    if (Array.FindIndex(model.Normals, n => !(MathF.Abs(n.Length() - 1) < .05f)) is >= 0 and var bad) return new Finding(Flaw.Broken, 1, $"the normal at {At(model.Points[bad])} isn't one long");
    return null;
  }

  /// <summary>The palette has sixteen colors in each of its sixteen rows. Whoever is in the middle of one of them keeps it also when the picture gets small.</summary>
  private static void Paint(Carving model, List<Finding> found) {
    static float Off(float v) => MathF.Abs((v * 16) - MathF.Floor(v * 16) - .5f);
    var off = Enumerable.Range(0, model.Paints.Length).Where(i => model.Paints[i] is var uv && (MathF.Max(Off(uv.X), Off(uv.Y)) > .4f || uv.X is < 0 or > 1 || uv.Y is < 0 or > 1)).ToList();
    if (off.Count > 0) found.Add(new Finding(Flaw.Paint, off.Count, $"{off.Count} corners aren't in the middle of a color, one at {At(model.Points[off[0]])}"));
  }

  /// <summary>At the same place everything has to sway alike, and the line of ink has to go the same way.</summary>
  private static void Seams(Carving model, List<Finding> found) {
    var spots = model.Spots;
    var first = new int[spots.Length];
    Array.Fill(first, -1);
    var (torn, tornAt, gaps, gapAt) = (0f, 0, 0, 0);
    for (var i = 0; i < spots.Length; i++) {
      var other = first[spots[i]];
      if (other < 0) {
        first[spots[i]] = i;
        continue;
      }
      if (MathF.Abs(model.Still[i] - model.Still[other]) is var apart && apart > torn) (torn, tornAt) = (apart, i);
      if (model.Ways.Length > 0 && Vector2.Distance(model.Ways[i], model.Ways[other]) > .02f && Vector3.Distance(Unfold(model.Ways[i]), Unfold(model.Ways[other])) > .1f) (gaps, gapAt) = (gaps + 1, i);
    }
    if (torn > .05f) found.Add(new Finding(Flaw.Seam, torn, $"the wind opens a seam at {At(model.Points[tornAt])}"));
    if (gaps > 0) found.Add(new Finding(Flaw.Ink, gaps, $"the ink goes two ways at {gaps} corners, one at {At(model.Points[gapAt])}"));
  }

  /// <summary>The same as in <c>outline.gdshader</c>.</summary>
  private static Vector3 Unfold(Vector2 way) {
    var (x, y) = ((way.X * 2) - 1, (way.Y * 2) - 1);
    var z = 1 - MathF.Abs(x) - MathF.Abs(y);
    if (z < 0) (x, y) = ((1 - MathF.Abs(y)) * (x < 0 ? -1 : 1), (1 - MathF.Abs(x)) * (y < 0 ? -1 : 1));
    return Vector3.Normalize(new Vector3(x, y, z));
  }

  // On the ground ------------------------------------------------------------------------------------------------------------

  /// <summary>Whether it holds together, and stands on its feet.</summary>
  private static void Stance(Carving model, bool planted, bool piece, List<Finding> found) {
    if (Joints.Loose(model, planted || piece) is { Count: > 0 and var count } loose)
      found.Add(new Finding(Flaw.Loose, count, $"{(count == 1 ? "a part touches" : $"{count} parts touch")} nothing, {(count == 1 ? "" : "the largest ")}{loose.Largest.Size:0.000} long, at {At(loose.Largest.Middle)}, {loose.Gap:0.000} away"));
    var lowest = model.Points.MinBy(p => p.Y);
    if ((planted || piece) && lowest.Y > Joints.GROUND) found.Add(new Finding(Flaw.Hovers, lowest.Y, $"it begins {lowest.Y:0.000} above the ground"));
    // Whatever is stuck into the stand of a piece mustn't come out below it. Only what goes on land has a stand: ships have no foam of their own.
    if (piece && lowest.Y < -.003f && model.Foam != null && Foot(model) > .05f) found.Add(new Finding(Flaw.Through, -lowest.Y, $"something goes through its stand, and comes out {-lowest.Y:0.000} below it, at {At(lowest)}"));
  }

  /// <summary>How much of it lies flat on the ground.</summary>
  private static float Foot(Carving model) {
    var area = 0f;
    for (var i = 0; i < model.Points.Length; i += 3) {
      Vector3 a = model.Points[i], b = model.Points[i + 1], c = model.Points[i + 2];
      if (MathF.Abs(a.Y) < .0005f && MathF.Abs(b.Y) < .0005f && MathF.Abs(c.Y) < .0005f) area += MathF.Max(0, -Vector3.Cross(b - a, c - a).Y / 2);
    }
    return area;
  }

  // From outside ---------------------------------------------------------------------------------------------------------------

  private void Turn(Carving model, bool planted, float ground, List<Finding> found) {
    var faces = new Vector3[model.Count];
    for (var f = 0; f < faces.Length; f++) faces[f] = Vector3.Normalize(Vector3.Cross(model.Points[(f * 3) + 1] - model.Points[f * 3], model.Points[(f * 3) + 2] - model.Points[f * 3]));
    (float Size, string Text) hole = default, flicker = default, shade = default;
    foreach (var (above, times) in planted ? _views : [.. _views, .. _below]) {
      for (var i = 0; i < times; i++) {
        // Not every round begins at the same side.
        var around = ((i + (above is 35 or -70 ? .5f : 0)) * 360 / times) + 10;
        _eye.Look(model.Points, Eye.From(around, above), POINT);
        var (holes, flickers, shades) = Mark(model, faces, ground);
        void Keep(ref (float Size, string Text) worst, Marks what, int count, string text) {
          var least = MathF.Max(worst.Size, above < 0 ? SMALL_BELOW : SMALL);
          if (MathF.Sqrt(count) * _eye.Size > least && Largest(what) is var (size, place) && size > least) worst = (size, $"{text}, {size:0.000} across, at {At(place)}, from {around:0}° around and {above:0}° above");
        }
        Keep(ref hole, Marks.Hole, holes, "one sees the inside of it");
        Keep(ref flicker, Marks.Flicker, flickers, "two paints in the same plane");
        Keep(ref shade, Marks.Shade, shades, "the light comes from behind");
      }
    }
    if (hole.Text != null) found.Add(new Finding(Flaw.Hole, hole.Size, hole.Text));
    if (flicker.Text != null) found.Add(new Finding(Flaw.Flicker, flicker.Size, flicker.Text));
    if (shade.Text != null) found.Add(new Finding(Flaw.Shade, shade.Size, shade.Text));
  }

  /// <summary>Looks at it twice, without a road and with one: where there was a floor before, there has to be a floor.</summary>
  private void Cross(Carving model, IReadOnlyList<Roads.Bed> roads, List<Finding> found) {
    if (roads.Count == 0) return;
    var floor = Floor(model);
    // Most of them are high enough, and one doesn't have to look.
    var lowest = Enumerable.Range(0, model.Points.Length).Where(i => floor[i / 3]).Select(i => model.Points[i].Y).DefaultIfEmpty(float.MaxValue).Min();
    (float Size, string Text) worst = default;
    foreach (var road in roads.Where(road => road.Top > lowest)) {
      var both = (Vector3[])[.. model.Points, .. road.Points];
      foreach (var (around, above) in _player) {
        _other.Look(both, Eye.From(around, above), POINT, drawn: model.Count);
        _eye.Look(both, Eye.From(around, above), POINT);
        var before = _other.Picture;
        var now = _eye.Picture;
        if (_marks.Length < now.Length) _marks = new Marks[now.Length];
        for (var i = 0; i < now.Length; i++) _marks[i] = now[i].FirstFace >= model.Count && before[i].FirstFace is >= 0 and var face && floor[face] ? Marks.Road : Marks.None;
        if (Largest(Marks.Road) is var (size, place) && size > MathF.Max(worst.Size, SMALL))
          worst = (size, $"{road.Text} comes out of its floor, {size:0.000} across, at {At(place)}, from {around:0}° around and {above:0}° above");
      }
    }
    if (worst.Text != null) found.Add(new Finding(Flaw.Road, worst.Size, worst.Text));
  }

  /// <summary>Which faces are part of a floor.</summary>
  private static bool[] Floor(Carving model) {
    var (joined, room, level) = (new Joints.Sets(model.Points.Length), new Dictionary<int, float>(), new float[model.Count]);
    for (var f = 0; f < level.Length; f++) {
      var (i, face) = (f * 3, Vector3.Cross(model.Points[(f * 3) + 1] - model.Points[f * 3], model.Points[(f * 3) + 2] - model.Points[f * 3]));
      if (face.Y <= face.Length() * LEVEL) continue;
      level[f] = face.Y / 2;
      joined.Join(model.Spots[i], model.Spots[i + 1]);
      joined.Join(model.Spots[i], model.Spots[i + 2]);
    }
    for (var f = 0; f < level.Length; f++) if (level[f] > 0) room[joined.Of(model.Spots[f * 3])] = room.GetValueOrDefault(joined.Of(model.Spots[f * 3])) + level[f];
    return [.. level.Select((size, f) => size > 0 && room[joined.Of(model.Spots[f * 3])] > ROOM)];
  }

  /// <summary>Marks all the points of the picture that something is wrong with, and counts them.</summary>
  private (int Holes, int Flickers, int Shades) Mark(Carving model, Vector3[] faces, float ground) {
    var picture = _eye.Picture;
    if (_marks.Length < picture.Length) _marks = new Marks[picture.Length];
    var (holes, flickers, shades) = (0, 0, 0);
    for (var i = 0; i < picture.Length; i++) {
      ref readonly var at = ref picture[i];
      _marks[i] = Marks.None;
      if (at.Hidden < at.First - .0015f) {
        if (at.HiddenFace >= model.Own || _eye.Place(i, at.Hidden).Y <= ground) continue;
        _marks[i] = Marks.Hole;
        holes++;
      }
      else if (at.FirstFace >= 0 && at.Hidden > at.First && _eye.Place(i, at.First).Y > ground) {
        if (at.Second - at.First < .004f && Flickers(model, faces, at)) {
          _marks[i] = Marks.Flicker;
          flickers++;
        }
        if (at.FirstFace < model.Own && Vector3.Dot(model.Normals[at.FirstFace * 3], _eye.Way) > .5f) {
          _marks[i] |= Marks.Shade;
          shades++;
        }
      }
    }
    return (holes, flickers, shades);
  }

  private bool Flickers(Carving model, Vector3[] faces, in Eye.Sight at) {
    var (first, second) = (at.FirstFace, at.SecondFace);
    // Away from the eye two faces can be further apart than they are across.
    return (first < model.Own || second < model.Own) && (at.Second - at.First) * -Vector3.Dot(faces[first], _eye.Way) < SAME && Vector3.Dot(faces[first], faces[second]) > .9995f
      && Vector2.Distance(model.Paints[first * 3], model.Paints[second * 3]) > .01f;
  }

  /// <summary>The largest spot of points that something is wrong with: how large it would be as a square, and the middle of it.</summary>
  private (float Size, Vector3 Place) Largest(Marks what) {
    var picture = _eye.Picture;
    (int Count, Vector3 Sum) best = default;
    for (var i = 0; i < picture.Length; i++) {
      if ((_marks[i] & what) == 0) continue;
      (int Count, Vector3 Sum) spot = default;
      _marks[i] &= ~what;
      _next.Push(i);
      while (_next.TryPop(out var at)) {
        spot = (spot.Count + 1, spot.Sum + _eye.Place(at, MathF.Min(picture[at].First, picture[at].Hidden)));
        foreach (var beside in (ReadOnlySpan<int>)[at - 1, at + 1, at - _eye.Wide, at + _eye.Wide]) {
          if ((_marks[beside] & what) == 0) continue;
          _marks[beside] &= ~what;
          _next.Push(beside);
        }
      }
      if (spot.Count > best.Count) best = spot;
    }
    return (MathF.Sqrt(best.Count) * _eye.Size, best.Sum / best.Count);
  }
}
