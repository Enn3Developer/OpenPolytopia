using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Special.Handiwork;

namespace ModelForge.Models.Special;

/// <summary>What animals are made of, whoever they work for.</summary>
internal static class Bestiary {
  /// <summary>A block that is the same on both sides: only the corners of one half have to be given.</summary>
  internal static Mesh Twin(Paint paint, double bevel, params V3[] half) => Hull(paint, bevel, Both(half));

  internal static V3[] Both(params V3[] half) => [.. half.SelectMany(p => p.X == 0 ? (V3[])[p] : [p, p with { X = -p.X }])];

  /// <summary>The same block on the right and on the left, each of them by itself.</summary>
  internal static Mesh Pair(Paint paint, double bevel, params V3[] corners) => Hull(paint, bevel, corners).Both();

  /// <summary>The eye that everybody on the board has, for heads that aren't balls: where it is, and which way it looks.</summary>
  internal static Mesh Eye(V3 at, double azimuth, double elevation = 0, double size = 1, double glint = 1) => Mesh.Of(
    Ball(.0195 * size, Ink, 9, 6).Scale(1, 1.5, .45), Ball(.0062 * size, Snow.Edge, 5, 4).Move(.0065 * size * glint, .0140 * size, .0070 * size)).Tip(-elevation).Turn(azimuth).Move(at);

  /// <summary>Both of them, with the light on the side where the nose is.</summary>
  internal static Mesh SideEyes(V3 left, double azimuth, double elevation = 0, double size = 1) => Mesh.Of(Eye(left, azimuth, elevation, size, -1), Eye(left with { X = -left.X }, -azimuth, elevation, size));

  /// <summary>Goes where it would be on the head that the game puts on this neck.</summary>
  internal static Mesh OnTheHead(this Mesh part, V3 neck, double size = 1, V3 look = default) =>
    part.Move(-_center).Tip(-17).Move(_center).Scale(size).Roll(look.Z).Tip(look.X).Turn(look.Y).Move(neck);

  /// <summary>A ring around an arm, a leg or a tail, at some point between its two ends.</summary>
  internal static Mesh Cuff(V3 from, V3 to, double t, double r, Paint paint, double wide = .022, int sides = 9) =>
    Spun(sides, paint.Edge, (r * .84, -wide / 2), (r, -wide * .3, paint), (r, wide * .3, paint.Edge), (r * .84, wide / 2)).Aim(to - from).Move(V3.Lerp(from, to, t));

  /// <summary>An arm with something at the wrist.</summary>
  internal static Mesh Sleeve(V3 shoulder, V3 hand, Paint cloth, Paint cuff, Paint skin, double r = .036, V3? elbow = null, double wide = 1.22) {
    var bend = elbow ?? (V3.Lerp(shoulder, hand, .5) + new V3(Math.Sign(shoulder.X) * .022, .004, -.012));
    return Limb(shoulder, hand, cloth, skin, r, bend).Add(Cuff(bend, hand, .62, r * wide, cuff, r * .72));
  }

  /// <summary>The same for those who are large enough for a real elbow.</summary>
  internal static Mesh BigArm(V3 shoulder, V3 elbow, V3 hand, Paint cloth, Paint cuff, Paint skin, double r, double wide = 1.18) =>
    Mesh.Of(Tube(Curve(3, shoulder, elbow, V3.Lerp(elbow, hand, .88)), [r * 1.14, r * 1.10, r * 1.05, r, r * .97, r * .95, r * .94], cloth, 9), Cuff(elbow, hand, .66, r * wide, cuff, r * .60, 10), Ball(r, skin, 10, 7).Move(hand));

  /// <summary>Paints a border that runs along a line around something turned: <paramref name="height"/> gets the angle from the front.</summary>
  internal static Mesh Border(this Mesh turned, Func<double, double> height, double wide, Paint paint) =>
    turned.Stencil(p => (wide / 2) - Math.Abs(p.Y - height(Math.Atan2(p.X, p.Z) * 180 / Math.PI)), _ => paint);

  /// <summary>Teeth of a saw around something turned.</summary>
  internal static double Saw(double degrees, int teeth, double depth) => depth * Math.Abs((((degrees * teeth / 360) + 100) % 1) - .5) * 2;

  /// <summary>Beads on a string: a point and a paint for each.</summary>
  internal static Mesh Beads(IEnumerable<V3> at, double r, params Paint[] paints) {
    var m = new Mesh();
    foreach (var (p, i) in at.Select((p, i) => (p, i))) m.Add(Ball(r, paints[i % paints.Length], 7, 4).Move(p));
    return m;
  }

  /// <summary>Points around the vertical axis, starting in front.</summary>
  internal static IEnumerable<V3> Around(int n, double r, double y, double phase = 0, double squash = 1) =>
    Enumerable.Range(0, n).Select(i => { var (sin, cos) = Math.SinCos((i + phase) * Math.Tau / n); return new V3(sin * r, y, cos * r * squash); });

  /// <summary>A strip of cloth that hangs, for tassels, tails of a scarf and ribbons.</summary>
  internal static Mesh Ribbon(double w, double h, Paint paint, double wind = 3) =>
    Plate([(-w * .42, 0), (w * .42, 0), (w * .58, -h), (0, -h * .84), (-w * .58, -h)], .010, paint, .003).Wind(p => Math.Clamp(-p.Y * wind, 0, 1));

  /// <summary>Takes a round bite out of something. It has to be divided finely enough.</summary>
  internal static Mesh Bite(this Mesh mesh, V3 center, double r, Paint paint) => mesh.Stencil(p => r - (p - center).Length, _ => paint).Map(p => (p - center).Length < r ? center + ((p - center).Unit * r) : p);

  /// <summary>Paints a tube in rings: one paint after the other from its beginning, a ring for every step of its path.</summary>
  internal static Mesh Banded(this Mesh tube, int sides, params Paint[] paints) {
    var rings = (tube.Polys.Count - (tube.Polys.Count % sides)) / sides;
    for (var i = 0; i < rings * sides && i < tube.Polys.Count; i++) if (tube.Polys[i].V.Length == 4) tube.Polys[i].P = paints[i / sides % paints.Length];
    return tube;
  }

  /// <summary>A small one, sitting. Wherever something large is, one of them isn't afraid of it.</summary>
  internal static Mesh Bird(Paint coat, double k = 1) => Mesh.Of(Ball(.020, coat, 8, 5).Scale(.9, .9, 1.35).Tip(-24).Lift(.022), Ball(.0135, coat.Light, 7, 5).Move(0, .042, .016), Cone(.0055, .020, Pumpkin, 5).Tip(96).Move(0, .041, .027), Hull(coat.Shade, 0, (-.007, .018, -.018), (.007, .018, -.018), (0, .026, -.016), (-.008, .010, -.046), (.008, .010, -.046)),
    Ball(.0032, Ink, 4, 3).Move(-.0085, .046, .024), Ball(.0032, Ink, 4, 3).Move(.0085, .046, .024), Tube((-.006, 0, .002), (-.006, .010, .002), .0022, Walnut, 4), Tube((.006, 0, .002), (.006, .010, .002), .0022, Walnut, 4)).Scale(k);

  /// <summary>A square roof with corners that look up, for those who have come in from the forest.</summary>
  internal static Mesh Eaves(double w, double d, double h, Paint roof, double curl = .030, double top = .30) {
    var rings = new List<V3[]>();
    foreach (var (k, y, c) in ((double, double, double)[])[(.96, -.010, curl), (1.0, 0, curl), (.80, h * .22, curl * .35), (.55, h * .60, 0), (top, h, 0)]) {
      var ring = new List<V3>();
      for (var side = 0; side < 4; side++) {
        for (var i = 0; i < 4; i++) {
          var u = -1 + (i * .5);
          var p = new V3(u / 2 * k, y + (Math.Pow(Math.Abs(u), 3) * c), .5 * k * (1 + (.05 * Math.Abs(u)))).Rotate((0, 1, 0), side * 90);
          ring.Add(new V3(p.X * w, p.Y, p.Z * d));
        }
      }
      rings.Add([.. ring]);
    }
    var m = Loft(rings, roof).Repaint((_, n, p) => n.Y < -.5 ? p.Shade : p);
    for (var i = 0; i < 16; i++) m.Polys[i].P = roof.Edge;
    return m;
  }

  /// <summary>Bamboo, with a knot wherever it had to think about how to go on.</summary>
  internal static Mesh Bamboo(V3[] path, double r, double tip, int every = 3, Paint? paint = null) {
    var c = paint ?? Birch.Shade;
    var m = Tube(path, [.. path.Select((_, i) => r + ((tip - r) * i / (path.Length - 1)))], c, 8);
    for (var i = every; i < path.Length - 1; i += every) m.Add(Cuff(path[i] - (path[i + 1] - path[i - 1]), path[i] + (path[i + 1] - path[i - 1]), .5, (r + ((tip - r) * i / (path.Length - 1))) * 1.18, c.Light, .012, 8));
    return m;
  }

  internal static Mesh Bamboo(V3 from, V3 to, double r, int knots = 3, Paint? paint = null) => Bamboo([.. Enumerable.Range(0, (knots * 2) + 1).Select(i => V3.Lerp(from, to, i / (knots * 2.0)))], r, r, 2, paint);
}
