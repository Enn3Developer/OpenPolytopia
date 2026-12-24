using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// What players throw at each other when they have no words: thick painted discs with a face on them, and the coaster they
/// land on. The faces look towards +Z like the other tokens, and have something carved on the back too: they flip in the air.
/// </summary>
public static class Faces {
  private const double R = .200, FRONT = .066;

  public static IEnumerable<Model> All() {
    foreach (var (name, paint, features) in ((string, Paint, Func<Mesh>)[])[("laugh", Gold, Laugh), ("cry", Sky, Cry), ("angry", Coral, Angry), ("wow", Lilac, Wow)])
      yield return new Model("tokens/face_" + name, Coin(paint).Add(features())) { Grounded = false, Wash = .35 };
    yield return new Model("table/coaster", Coaster()) { Reach = .2 };
  }

  /// <summary>A slice of a branch: painted in front, bare behind.</summary>
  private static Mesh Coin(Paint paint) => Mesh.Of(
    Lathe(20, Birch, .012, (R, 0), (R, .052)).Smooth(false).Tip(90),
    Lathe(20, paint, .008, (R - .014, .044), (R - .014, FRONT)).Smooth(false).Tip(90),
    Plate(Shapes.Star(5, .115, .050), .016, Oak, .004).Move(0, -.004, -.004));

  private static Mesh Line(double r, params (double X, double Y)[] points) =>
    Tube(Curve(5, [.. points.Select(p => new V3(p.X, p.Y, FRONT + .004))]), r, Ink);

  private static Mesh Tube(V3[] path, double r, Paint paint) => Shapes.Tube(path, [.. path.Select(_ => r)], paint, 6);

  private static Mesh Flat(Paint paint, double height, params (double, double)[] outline) => Plate(outline, height * 2, paint, .003).Move(0, 0, FRONT);

  /// <summary>Half a circle hanging from a straight line.</summary>
  private static (double, double)[] Bowl(double r, double top, double depth = 1) =>
    [.. Enumerable.Range(0, 9).Select(i => Math.PI + (i * Math.PI / 8)).Select(a => (r * Math.Cos(a), top + (r * depth * Math.Sin(a))))];

  private static (double, double)[] Circle(double r, double x, double y) =>
    [.. Enumerable.Range(0, 12).Select(i => i * Math.PI / 6).Select(a => (x + (r * Math.Cos(a)), y + (r * Math.Sin(a))))];

  private static Mesh Laugh() => Mesh.Of(
    Line(.013, (-.118, .036), (-.078, .086), (-.038, .036)), Line(.013, (.038, .036), (.078, .086), (.118, .036)),
    Flat(Ink, .008, Bowl(.122, -.004)), Flat(Crimson, .011, Bowl(.066, -.062, .85)), Flat(Cream, .012, (-.104, -.030), (.104, -.030), (.110, -.006), (-.110, -.006)));

  private static Mesh Cry() => Mesh.Of(
    Line(.013, (-.118, .062), (-.078, .022), (-.038, .062)), Line(.013, (.038, .062), (.078, .022), (.118, .062)), Line(.014, (-.062, -.118), (0, -.066), (.062, -.118)),
    Drop(-.092), Drop(.092));

  private static Mesh Drop(double x) => Mesh.Of(
    Flat(Deep, .012, (x, .012), (x + .034, -.052), (x + .030, -.084), (x, -.100), (x - .030, -.084), (x - .034, -.052)),
    Flat(Snow, .015, (x - .006, -.040), (x - .012, -.066), (x - .020, -.060)));

  private static Mesh Angry() => Mesh.Of(
    Flat(Ink, .012, (-.140, .098), (-.030, .044), (-.034, .014), (-.146, .066)), Flat(Ink, .012, (.140, .098), (.146, .066), (.034, .014), (.030, .044)),
    Flat(Ink, .009, Circle(.022, -.078, .008)), Flat(Ink, .009, Circle(.022, .078, .008)),
    Flat(Ink, .008, (-.088, -.122), (.088, -.122), (.094, -.060), (-.094, -.060)),
    Flat(Cream, .011, (-.080, -.112), (-.044, -.112), (-.044, -.070), (-.084, -.070)), Flat(Cream, .011, (-.038, -.112), (-.003, -.112), (-.003, -.070), (-.038, -.070)),
    Flat(Cream, .011, (.003, -.112), (.038, -.112), (.038, -.070), (.003, -.070)), Flat(Cream, .011, (.044, -.112), (.080, -.112), (.084, -.070), (.044, -.070)));

  private static Mesh Wow() => Mesh.Of(
    Flat(Snow, .009, Circle(.048, -.074, .036)), Flat(Snow, .009, Circle(.048, .074, .036)), Flat(Ink, .012, Circle(.020, -.074, .036)), Flat(Ink, .012, Circle(.020, .074, .036)),
    Line(.010, (-.112, .112), (-.074, .128), (-.040, .112)), Line(.010, (.040, .112), (.074, .128), (.112, .112)), Flat(Ink, .009, Circle(.040, 0, -.088)), Flat(Crimson, .012, Circle(.018, 0, -.104)));

  /// <summary>Cork in a ring of walnut, with a stripe in the color of whoever it belongs to.</summary>
  private static Mesh Coaster() => Mesh.Of(
    Lathe(28, Walnut, .008, (.400, 0), (.400, .046)), Lathe(28, Tint, .002, (.366, .044), (.366, .050)), Lathe(28, Clay.Light, .002, (.318, .046), (.318, .053)));
}
