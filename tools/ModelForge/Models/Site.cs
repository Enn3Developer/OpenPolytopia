using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// What there is around a building that isn't finished: poles and planks that are put up and fall down again one by one, and whatever flies
/// around while somebody works. Everything has its origin where it stands or where one holds it.
/// </summary>
public static class Site {
  /// <summary>How long a pole and a plank are: four poles this far apart carry one.</summary>
  private const double POLE = .62, PLANK = .56, LADDER = .50;

  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("scaffold_pole", Pole), ("scaffold_plank", Plank), ("scaffold_ladder", Ladder), ("dust", Dust), ("shaving", Shaving), ("mallet", Mallet),
    ]) yield return new Model("fx/" + name, build()) { Grounded = false, Wash = .5 };
  }

  /// <summary>Peeled trunk with a rope around it where the planks go. It stands on its origin.</summary>
  private static Mesh Pole() {
    var m = Lathe(7, Birch, .003, (.0165, 0, Birch), (.0150, POLE * .5), (.0130, POLE)).Repaint((_, n, p) => n.Y > .9 ? Birch.Edge : p);
    foreach (var y in (double[])[.200, .400]) m.Add(Lathe(7, Oak, 0, (.0195, y - .014), (.0215, y - .006), (.0195, y), (.0215, y + .006), (.0190, y + .014)).Smooth(false).Turn(y * 200));
    return m;
  }

  /// <summary>It lies along X, its origin in the middle of its underside.</summary>
  private static Mesh Plank() {
    var m = Box(PLANK, .016, .078, Birch, .004);
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(5, Iron, 0, (.0055, .015), (.004, .0185)).Move(s * PLANK * .42, 0, -.018), Lathe(5, Iron, 0, (.0055, .015), (.004, .0185)).Move(s * PLANK * .42, 0, .020));
    // Somebody has stood here with wet paint.
    return m.Add(Lathe(7, Tint, 0, (.014, .0155), (.010, .0172)).Smooth(false).Scale(1.3, 1, .8).Move(-.090, 0, .012), Lathe(6, Tint, 0, (.007, .0155), (.005, .0170)).Smooth(false).Move(-.058, 0, -.010));
  }

  /// <summary>It stands on its origin and is as deep as a hand; the rungs go along X.</summary>
  private static Mesh Ladder() {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) m.Add(Box(.016, LADDER, .020, Oak, .003).Move(s * .044, 0, 0));
    for (var i = 0; i < 6; i++) m.Add(Block(.090, .013, .015, i == 3 ? Birch : Oak.Light, 0).Lift(.052 + (i * .079)));
    return m;
  }

  /// <summary>Sawdust in the air: a small warm puff.</summary>
  private static Mesh Dust() {
    var m = new Mesh();
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(0, 0, 0, .066), (.058, -.012, .018, .044), (-.054, -.016, .024, .040), (.010, .044, -.020, .042), (.006, -.020, .056, .034)]) m.Add(Ball(r, Sand, 9, 6).Move(x, y, z));
    return m.Repaint((_, n, _) => n.Y > .35 ? Cream : n.Y < -.35 ? Sand : Sand.Light);
  }

  /// <summary>A curl from the plane: thin, pale, and wound up around X.</summary>
  private static Mesh Shaving() {
    const int STEPS = 14;
    var m = new Mesh();
    V3 At(int i, double side) {
      var t = i / (double)STEPS;
      var (sin, cos) = Math.SinCos(t * Math.PI * 3.1);
      var r = .046 - (.024 * t);
      return new V3((side * .018 * (1 - (.35 * t))) + (t * .020) - .010, cos * r, sin * r);
    }
    // So thin that both sides are at the same place: one only ever sees one of them.
    for (var i = 0; i < STEPS; i++) {
      m.Polys.Add(new Poly([At(i, -1), At(i + 1, -1), At(i + 1, 1), At(i, 1)], i % 5 == 4 ? Birch : Cream, smooth: true));
      m.Polys.Add(new Poly([At(i, -1), At(i, 1), At(i + 1, 1), At(i + 1, -1)], Birch, smooth: true));
    }
    return m;
  }

  /// <summary>Carpenter's mallet. One holds it at the origin, the head is up there and strikes towards +Z.</summary>
  private static Mesh Mallet() => Mesh.Of(
    Lathe(8, Oak, .003, (.0135, -.020, Oak), (.0125, .060), (.0150, .150), (.0140, .235)), Lathe(8, Walnut, .003, (.0170, -.030), (.0165, .004)),
    Hull(Birch, .009, (-.036, .182, -.074), (.036, .182, -.074), (-.036, .182, .074), (.036, .182, .074), (-.041, .268, -.064), (.041, .268, -.064), (-.041, .268, .064), (.041, .268, .064)),
    Block(.086, .020, .016, Tint, .003).Move(0, .226, -.038), Block(.086, .020, .016, Tint, .003).Move(0, .226, .038), Box(.030, .012, .026, Walnut, .002).Lift(.264));
}
