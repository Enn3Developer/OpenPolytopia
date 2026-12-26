using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// What Elyrion see over a ruin that nobody has uncovered yet: the wooden rainbow of every nursery, six arches that fit into each other, with
/// a cloud at each foot. It has been played with a lot. The edges glow in the color of their arch, so that it's still there at night.
/// <para>
/// It comes as a whole and in pieces that all have the same origin, from the outer arch to the inner one, for when somebody puts it together.
/// It looks at the player.
/// </para>
/// </summary>
public static class Rainbow {
  /// <summary>Half of its width, how high its feet are before it bends, how deep it is, and how thick an arch with the gap to the next one.</summary>
  private const double R = .378, FOOT = .078, DEEP = .150, THICK = .050, STEP = .0545;

  private static readonly (Paint Body, Paint Glow)[] _colors = [(Crimson, GlowLava), (Pumpkin, GlowFire), (Gold, GlowWindow), (Leaf, GlowToxic), (Sea, GlowFrost), (Violet, GlowMagic)];

  public static IEnumerable<Model> All() {
    // The pieces are shaded as if all the others were there already, so that nobody sees when the whole takes their place.
    yield return new Model("terrain/ruin_rainbow", Whole().Turn(45)) { Reach = .12, Wash = .8 };
    for (var i = 0; i < _colors.Length; i++) yield return new Model($"fx/rainbow_{i + 1}", Arch(i).Turn(45)) { Reach = .12, Wash = .8, Neighbor = Whole(without: i).Turn(45) };
    yield return new Model("fx/rainbow_clouds", Clouds().Turn(45)) { Reach = .12, Wash = .8, Neighbor = Whole(clouds: false).Turn(45) };
  }

  private static Mesh Whole(int without = -1, bool clouds = true) {
    var m = clouds ? Clouds() : new Mesh();
    for (var i = 0; i < _colors.Length; i++) if (i != without) m.Add(Arch(i));
    return m;
  }

  /// <summary>One arch, sawn out of a plank and rounded by hand. Here and there the paint has come off.</summary>
  private static Mesh Arch(int index) {
    var (outer, inner) = (R - (index * STEP), R - (index * STEP) - THICK);
    var (body, glow) = _colors[index];
    var dice = new Dice(20 + index);
    const double CUT = .0095;
    // Its section, from the outside in: how far from the middle of the circle, and how far to the front.
    const double Z = DEEP / 2;
    (double Out, double Z, Paint P)[] section = [
      (outer, Z - CUT, body.Light), (outer, -Z + CUT, glow), (outer - CUT, -Z, body), (inner + CUT, -Z, glow), (inner, -Z + CUT, body.Shade), (inner, Z - CUT, glow), (inner + CUT, Z, body), (outer - CUT, Z, glow),
    ];
    var bends = Math.Max(9, 17 - (index * 2));
    // Straight feet, and a half circle in between.
    var path = new List<(double Angle, double Lift)> { (-90, 0) };
    for (var i = 0; i <= bends; i++) path.Add((-90 + (180.0 * i / bends), FOOT));
    path.Add((90, 0));

    V3 At((double Angle, double Lift) way, (double Out, double Z, Paint P) corner) {
      var (sin, cos) = Math.SinCos(way.Angle * Math.PI / 180);
      return new V3(sin * corner.Out, (cos * corner.Out) + way.Lift, corner.Z);
    }
    var m = new Mesh();
    for (var i = 0; i + 1 < path.Count; i++) {
      for (var k = 0; k < section.Length; k++) {
        var (a, b) = (section[k], section[(k + 1) % section.Length]);
        // Where children hold it, the edge is bare wood.
        var paint = k % 2 == 1 && dice.Next() < .045 ? Birch : a.P;
        m.Polys.Add(new Poly([At(path[i], a), At(path[i], b), At(path[i + 1], b), At(path[i + 1], a)], paint, smooth: true));
      }
    }
    foreach (var end in (int[])[0, path.Count - 1]) m.Polys.Add(new Poly([.. (end == 0 ? section.Reverse() : section).Select(corner => At(path[end], corner))], Birch));
    m = m.Outward();
    // A knock or two, on the front.
    for (var i = 0; i < 1 + (index % 2); i++) {
      var (a, size) = (dice.Range(-70, 70), dice.Range(.007, .011));
      var way = At((a, FOOT), (inner + (THICK * dice.Range(.3, .7)), Z, body));
      m.Add(Slab([(-size, -size * .5), (size * .3, -size * .7), (size, size * .3), (-size * .2, size * .7)], .0018, Birch, 0).Tip(90).Roll(dice.Range(0, 180)).Move(way.X, way.Y, way.Z - .0006));
    }
    return m;
  }

  /// <summary>Two little clouds, turned balls glued together and planed flat below.</summary>
  private static Mesh Clouds() {
    var m = new Mesh();
    foreach (var (side, k) in ((int, double)[])[(-1, 1.0), (1, .90)]) {
      foreach (var (x, z, r) in ((double, double, double)[])[(0, 0, .082), (.078, .012, .058), (-.074, .010, .054), (.020, .050, .050)]) {
        m.Add(Ball(r * k, Snow, 12, 7).Scale(1, .92, 1).Move(side * (.318 + (x * k)), r * k * .42, .105 + (z * k)).Map(p => p with { Y = Math.Max(0, p.Y) }));
      }
    }
    return m.Repaint((c, n, p) => c.Y < .020 ? Sky.Light : n.Y < .18 ? Snow : Snow.Light);
  }
}
