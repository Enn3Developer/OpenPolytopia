using ModelForge.Kit;
using static ModelForge.Kit.Cutout;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using Outline = (double X, double Y)[];

namespace ModelForge.Models;

/// <summary>
/// Coats of arms to put together: a body, something inlaid in it, and a figure on top. All parts have the same origin, the middle of the back
/// of the plaque, are one unit wide and look towards +Z, so they only have to be laid on each other. Each is painted with a single color of
/// its own; the rim of the body is what stands are painted with.
/// </summary>
public static partial class Crests {
  /// <summary>How far from the back the face is, the rim around it, and what is inlaid in the face.</summary>
  private const double FACE = .070, RIM = .108, INLAY = .013;
  private const double WIDE = .074;

  public static IEnumerable<Model> All() {
    // No washes on any of them: they have to be bold and flat, and the light of wherever they hang does the rest.
    foreach (var (shape, outline) in _shapes) {
      yield return new Model($"crest/{shape}", Body(outline)) { Grounded = false, Wash = 0 };
      foreach (var (pattern, inlay) in Patterns(outline)) yield return new Model($"crest/{shape}_{pattern}", inlay) { Grounded = false, Wash = 0 };
    }
    foreach (var (name, build, size) in _symbols) yield return new Model($"crest/symbol_{name}", Fitted(build(), size * ROOM).Move(0, 0, FACE)) { Grounded = false, Wash = 0 };
  }

  // Bodies ------------------------------------------------------------------------------------------------------------------------------

  private static readonly (string Name, Outline Outline)[] _shapes = [
    ("shield", Shield()), ("round", Circle(.520, 32)), ("banner", [(.470, .520), (-.470, .520), (-.470, -.680), (0, -.484), (.470, -.680)]),
    ("hexagon", [.. Enumerable.Range(0, 6).Select(i => { var (sin, cos) = Math.SinCos(((i * 60) + 90) * Math.PI / 180); return (cos * .580, sin * .580); })]),
    ("square", [(.500, .380), (.380, .500), (-.380, .500), (-.500, .380), (-.500, -.380), (-.380, -.500), (.380, -.500), (.500, -.380)]),
  ];

  /// <summary>Straight above, and below it two arcs that meet in a point.</summary>
  private static Outline Shield() {
    var right = new List<(double X, double Y)> { (.500, .500), (.500, .060) };
    for (var i = 1; i <= 8; i++) {
      var a = i * 58.0 / 8 * Math.PI / 180;
      right.Add((.500 - (1.064 * (1 - Math.Cos(a))), .060 - (.846 * Math.Sin(a))));
    }
    right[^1] = (0, right[^1].Y);
    return [(0, .528), .. right.SkipLast(1).Select(p => (-p.X, p.Y)), right[^1], .. right.SkipLast(1).Reverse()];
  }

  /// <summary>A board with a raised rim around its face.</summary>
  private static Mesh Body(Outline outline) {
    if (Area(outline) < 0) outline = [.. outline.Reverse()];
    const double B = .014;
    var m = Face(FACE, Tint, Shrink(outline, WIDE - .002));
    (double In, double Z, Paint P)[] rim = [(.010, 0, Base.Shade), (0, .010, Base), (0, RIM - B, Base.Edge), (B, RIM, Base), (WIDE - B, RIM, Base.Edge), (WIDE, RIM - B, Base.Shade), (WIDE, FACE - .002, Base)];
    for (var k = 0; k + 1 < rim.Length; k++) {
      var (a, b) = (Shrink(outline, rim[k].In), Shrink(outline, rim[k + 1].In));
      for (var i = 0; i < a.Length; i++) {
        var j = (i + 1) % a.Length;
        m.Polys.Add(new Poly([(a[i].X, a[i].Y, rim[k].Z), (a[j].X, a[j].Y, rim[k].Z), (b[j].X, b[j].Y, rim[k + 1].Z), (b[i].X, b[i].Y, rim[k + 1].Z)], rim[k].P, smooth: true));
      }
    }
    // The back, which nobody has painted twice.
    return m.Add(Face(0, Base.Shade, Shrink(outline, .010)).Flip());
  }

  // Patterns ----------------------------------------------------------------------------------------------------------------------------------

  private static Outline Strip(double x0, double y0, double x1, double y1) => [(x0, y0), (x1, y0), (x1, y1), (x0, y1)];

  /// <summary>What is let into the face. It goes a little under the rim, so that nobody sees where it ends.</summary>
  private static IEnumerable<(string Name, Mesh Inlay)> Patterns(Outline outline) {
    if (Area(outline) < 0) outline = [.. outline.Reverse()];
    var face = Shrink(outline, WIDE - .006);
    var (wide, low, high) = (face.Max(p => p.X), face.Min(p => p.Y), face.Max(p => p.Y));
    const double FAR = 2;
    // Six fields from one side to the other, every second one is covered. A hair off the middle, or corners would lie on edges.
    var (across, up) = (wide * 2 / 6, (high - low) / 6);
    foreach (var (name, regions) in ((string, Outline[])[])[
      ("half", [Strip(-FAR, -FAR, .0003, FAR)]),
      ("split", [Strip(-FAR, -FAR, FAR, .0203)]),
      ("slant", [[(-FAR, -FAR + .0007), (FAR, -FAR + .0007), (FAR, FAR + .0007)]]),
      ("quarters", [Strip(-FAR, .0203, .0003, FAR), Strip(.0003, -FAR, FAR, .0203)]),
      ("stripes", [.. Enumerable.Range(0, 3).Select(i => Strip(-wide + (((i * 2) + .5) * across) + .0003, -FAR, -wide + (((i * 2) + 1.5) * across) + .0003, FAR))]),
      ("bars", [.. Enumerable.Range(0, 3).Select(i => Strip(-FAR, low + (((i * 2) + .5) * up) + .0007, FAR, low + (((i * 2) + 1.5) * up) + .0007))]),
      ("chevron", [[(.0003, .420), (-FAR, .420 - (FAR * .92)), (-FAR, .180 - (FAR * .92)), (.0003, .180), (FAR, .180 - (FAR * .92)), (FAR, .420 - (FAR * .92))]]),
      ("cross", [[(-.115, FAR), (-.115, .135), (-FAR, .135), (-FAR, -.095), (-.115, -.095), (-.115, -FAR), (.115, -FAR), (.115, -.095), (FAR, -.095), (FAR, .135), (.115, .135), (.115, FAR)]]),
    ]) {
      var m = new Mesh();
      foreach (var piece in regions.SelectMany(region => Common(face, region))) m.Add(Cut(INLAY, .0035, Tint, Tint.Shade, piece));
      yield return (name, m.Move(0, 0, FACE));
    }
    yield return ("border", Cut(INLAY, .0035, Tint, Tint.Shade, face, Shrink(outline, WIDE + .078)).Move(0, 0, FACE));
  }
}
