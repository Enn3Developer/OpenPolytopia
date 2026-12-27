using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Special.Handiwork;

namespace ModelForge.Models.Special;

/// <summary>Things that turn up in more than one legend: smoke, rope, small trees, and hats that have to stay on somebody's head.</summary>
internal static class Props {
  /// <summary>Puts something that was made for the skull at the origin onto the head that the game plugs in at <paramref name="neck"/>: it looks up a little.</summary>
  internal static Mesh OnHead(this Mesh part, V3 neck, double size = 1, double tip = -17) => part.Move(-_center).Tip(tip).Move(_center).Scale(size).Move(neck);

  /// <summary>Puffs of smoke or steam that have run into each other. What is inside of a neighbor isn't there.</summary>
  internal static Mesh Puffs(Paint paint, params (V3 At, double R)[] puffs) {
    var m = new Mesh();
    foreach (var (at, r) in puffs) {
      var one = Ball(r, paint, 9, 6).Turn(at.Y * 900).Move(at);
      one.Polys.RemoveAll(p => puffs.Any(o => o.At != at && p.V.All(v => (v - o.At).Length < o.R * .96)));
      m.Add(one);
    }
    return m;
  }

  /// <summary>A young fir in the shape of a peg with three skirts. The snow on it doesn't melt before June.</summary>
  internal static Mesh Fir(double h, int tiers = 3, bool snow = true, int sides = 7) {
    var m = Lathe(6, Mud, 0, (h * .070, 0), (h * .050, h * .34)).Smooth(false);
    for (var i = 0; i < tiers; i++) {
      double r = h * (.300 - (i * .175 / tiers)), y = h * (.20 + (i * .56 / tiers)), up = h * .36;
      m.Add(Lathe(sides, i % 2 == 0 ? Pine : Pine.Light, 0, (r * .30, y + (h * .04)), (r, y), (r * .90, y + (h * .035)), (r * .06, y + up)).Smooth(false).Turn(i * 25));
      if (snow) m.Add(Lathe(sides, Snow, 0, (r * .46, y + (up * .52)), (r * .57, y + (up * .49)), (r * .07, y + (up * 1.06))).Smooth(false).Turn(i * 25));
    }
    return m;
  }

  /// <summary>Red with white dots: everybody knows this one, and nobody eats it twice.</summary>
  internal static Mesh Shroom(double r, double h, int seed = 3, int dots = 4) {
    var m = Mesh.Of(Lathe(6, Cream, 0, (r * .36, 0), (r * .30, h * .72)), Lathe(9, Brick, 0, (r * .42, h * .66, Cream.Shade), (r * .98, h * .68, Brick), (r, h * .78), (r * .74, h * 1.02), (0, h * 1.16)));
    var dice = new Dice(seed);
    for (var i = 0; i < dots; i++) {
      double a = (i * Math.Tau / dots) + dice.Jitter(.4), k = i % 2 == 0 ? .72 : .42;
      m.Add(Drop(r * .17, Cream, 6, 1, .5).Tip(-90).Aim((Math.Sin(a) * k * .7, 1, Math.Cos(a) * k * .7)).Move(Math.Sin(a) * r * k, h * (1.18 - (k * .24)), Math.Cos(a) * r * k));
    }
    return m;
  }

  /// <summary>A rope between two points, wound around whatever is at both ends.</summary>
  internal static Mesh Rope(V3[] path, double r = .0055, Paint? paint = null) => Tube(path, [r], paint ?? Straw, 5);

  /// <summary>A few leaves that grow out of a point, all around the direction <paramref name="way"/>.</summary>
  internal static Mesh Sprig(V3 way, double size, int leaves, Paint paint, double open = 48) {
    var m = new Mesh();
    for (var i = 0; i < leaves; i++) m.Add(Plate(Petal(size * .62, size, .48), size * .16, i % 2 == 0 ? paint : paint.Light, size > .075 ? size * .05 : 0).Tip(i == 0 && leaves % 2 == 1 ? 0 : open).Turn(i * 360.0 / leaves));
    return m.Aim(way);
  }

  /// <summary>
  /// A hollow log, half a nut, a shoe: whatever is long, open at the top and swims. <paramref name="shape"/> says for every point from the stern (-1)
  /// to the bow (1) how wide it is, how high its rim is there and how low its keel.
  /// </summary>
  internal static Mesh Dugout(double length, Func<double, (double Wide, double Rim, double Keel)> shape, Paint outside, Paint rim, Paint inside, double thick = .020, double deep = .34, int stations = 10, int facets = 8) {
    V3[] Section(double t) {
      var (w, top, keel) = shape(t);
      var (z, wall) = (t * length / 2, Math.Min(thick, w * .45));
      var floor = top - ((top - keel) * deep);
      return [
        .. Enumerable.Range(0, facets + 1).Select(k => { var (sin, cos) = Math.SinCos(Math.PI * k / facets); return new V3(-w * cos, top - ((top - keel) * Math.Pow(sin, .8)), z); }),
        (w - wall, top, z), (w - (wall * 1.3), floor, z), (-w + (wall * 1.3), floor, z), (-w + wall, top, z)];
    }
    var m = Loft([.. Enumerable.Range(0, stations + 1).Select(i => Section(-1 + (2.0 * i / stations)))], outside);
    for (var i = 0; i < stations * (facets + 5); i++) {
      var k = i % (facets + 5);
      if (k >= facets) m.Polys[i].P = k == facets || k == facets + 4 ? rim : k == facets + 2 ? inside : inside.Shade;
    }
    return m;
  }

  /// <summary>Rows of shingles on a cone, each row over the one below it, from a wide edge to a narrow top.</summary>
  internal static Mesh Shingles(double r0, double y0, double r1, double y1, int rows, int around, Paint paint, double bevel = .004, double thick = .014) {
    var m = Lathe(around, paint.Shade, 0, (r0 * .97, y0), (r1 * .95, y1)).Smooth(false);
    var (lean, step) = (Math.Atan2(r0 - r1, y1 - y0) * 180 / Math.PI, Math.Sqrt(Math.Pow(r0 - r1, 2) + Math.Pow(y1 - y0, 2)) / rows);
    for (var row = 0; row < rows; row++) {
      double t = (double)row / rows, r = r0 + ((r1 - r0) * t), y = y0 + ((y1 - y0) * t);
      var many = Math.Max(5, (int)Math.Round(around * (r / r0)));
      var (w, up) = (Math.Tau * r / many * 1.04, step * (row == rows - 1 ? .96 : 1.2));
      for (var i = 0; i < many; i++) {
        var tone = (i + row) % 3 == 0 ? paint.Light : paint;
        var one = bevel > 0
          ? Plate([(-w * .5, up), (w * .5, up), (w * .5, step * .16), (w * .26, -step * .10), (-w * .26, -step * .10), (-w * .5, step * .16)], thick, tone, bevel)
          : Hull(tone, 0, (-w * .40, up, 0), (w * .40, up, 0), (-w * .5, step * .1, 0), (w * .5, step * .1, 0), (-w * .5, step * .1, thick), (w * .5, step * .1, thick), (0, -step * .12, thick), (0, -step * .12, 0));
        m.Add(one.Move(0, 0, thick * .4).Tip(-lean).Move(0, y, r).Turn((i + (row % 2 * .5)) * 360.0 / many));
      }
    }
    return m;
  }

  /// <summary>A round window with a ring around it, looking towards +Z.</summary>
  internal static Mesh Porthole(double r, Paint ring, Paint? bars = null) {
    var m = Mesh.Of(Lathe(10, ring, 0, (r * 1.45, -.006), (r * 1.40, .010), (r * 1.02, .013), (r, .004)).Open().Tip(90), Lathe(10, GlowWindow, 0, (r * 1.04, .001), (r * 1.04, .006)).Tip(90));
    if (bars is { } wood) m.Add(Block(r * .20, r * 2.05, .006, wood, 0).Move(0, 0, .009), Block(r * 2.05, r * .20, .006, wood, 0).Move(0, 0, .0095));
    return m;
  }

  /// <summary>
  /// Cloth around somebody, whose lower edge has been cut into <paramref name="points"/>: a skirt, a cowl or an awning, from <paramref name="r"/> at the
  /// hem to <paramref name="top"/>. Every other fold is a little lighter, and it's lined, because one can look into it between the points.
  /// </summary>
  /// <param name="belted">Whether there is something around its upper edge, so that nobody ever sees that one.</param>
  internal static Mesh Dagged(double r, double low, double top, double high, int points, Paint paint, double deep = .016, double belly = .35, bool belted = false) {
    var sides = points * 2;
    int At(V3 p, double shift) => (int)Math.Round((((Math.Atan2(p.X, p.Z) / Math.Tau) + 1) * sides) - shift);
    var m = Lathe(sides, paint, (r, low), (r + ((top - r) * belly), low + ((high - low) * .5)), (top, high)).Open().Smooth(false).Repaint((c, _, _) => At(c, 0) % 2 == 0 ? paint : paint.Up)
      .Map(p => Math.Abs(p.Y - low) > 1e-6 ? p : At(p, .5) % 2 == 0 ? p with { Y = low - deep } : new V3(p.X * .975, low + deep, p.Z * .975));
    var thin = 1 - (.007 / r);
    m.Lined(p => new V3(p.X * thin, p.Y, p.Z * thin), p => p.Up, _ => paint.Shade);
    if (belted) m.Polys.RemoveAll(p => p.V.All(v => v.Y > high - 1e-6));
    return m;
  }
}
