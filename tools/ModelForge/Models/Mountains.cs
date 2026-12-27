using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// Two mountains per biome. The peak sits at the back of the tile and a low shoulder at the front
/// (center +0.15, +0.15, height <see cref="LEDGE"/>) gives climbing units a place to stand.
/// </summary>
public static class Mountains {
  public const double LEDGE = .14;

  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("imperius_a", () => Alpine(3, Stone, Snow, .56, .62)), ("imperius_b", () => Alpine(11, Stone, Snow, .60, .56)),
      ("bardur_a", () => Alpine(5, Slate, Snow, .34, .66)), ("bardur_b", () => Alpine(17, Slate, Snow, .38, .60)),
      ("oumaji_a", () => Mesa(4, Terracotta, Adobe)), ("oumaji_b", () => Mesa(9, Terracotta, Adobe)),
      ("kickoo_a", () => Karst(6, Granite, Jungle)), ("kickoo_b", () => Karst(13, Granite, Jungle)),
      ("vengir_a", () => Volcano(2)), ("vengir_b", () => Volcano(8)),
      ("elyrion_a", () => Geode(3, Violet, Lilac, GlowMagic)), ("elyrion_b", () => Geode(7, Violet, Lilac, GlowSpirit)),
      ("xinxi_a", () => Pillars(5, Slate, Leaf, Blossom)), ("xinxi_b", () => Pillars(12, Slate, Leaf, Blossom)),
      ("zebasi_a", () => Mesa(21, Clay, Mustard)), ("zebasi_b", () => Kopje(3)),
      ("hoodrick_a", () => Alpine(23, Mud, Pumpkin, .62, .56)), ("hoodrick_b", () => Alpine(29, Mud, Mustard, .62, .52)),
      ("aimo_a", () => Terraces(4)), ("aimo_b", () => Terraces(10)),
      ("quetzali_a", () => Karst(31, Stone, Leaf)), ("quetzali_b", () => Karst(37, Stone, Leaf)),
      ("yadakk_a", () => Mesa(41, Sand, Olive)), ("yadakk_b", () => Mesa(47, Sand, Olive)),
      ("polaris_a", () => Geode(13, Sky, Ice, GlowFrost)), ("polaris_b", () => Alpine(43, Sky, Snow, .22, .62)),
      ("aquarion_a", () => SeaStack(3)), ("aquarion_b", () => SeaStack(8)),
      ("cymanti_a", () => Hive(2)), ("cymanti_b", () => Hive(9)),
      ("luxidoor_a", () => Belvedere(4)), ("luxidoor_b", () => Belvedere(11)),
    ]) yield return new Model("mountains/" + name, build()) { Reach = .30 };
  }

  private static List<Cut> PeakCuts(double r, double h, int seed, Paint rock, int sides, double skirt = .82) {
    var dice = new Dice(seed);
    var cuts = new List<Cut> { new((0, -1, 0), 0, rock.Shade) };
    for (var i = 0; i < sides; i++) {
      var a = ((i + dice.Jitter(.24)) * Math.Tau / sides) + (seed * .7);
      var lean = Math.Atan2(h, r) + dice.Jitter(.11);
      var reach = r * (1 + dice.Jitter(.12));
      cuts.Add(Cut.Through((Math.Sin(a) * Math.Sin(lean), Math.Cos(lean), Math.Cos(a) * Math.Sin(lean)), (Math.Sin(a) * reach, 0, Math.Cos(a) * reach), rock));
      if (i % 2 == 0) cuts.Add(new Cut(new V3(Math.Sin(a + .5), .18, Math.Cos(a + .5)).Unit, r * (skirt + dice.Jitter(.05)), rock));
    }
    cuts.Add(Cut.Through((dice.Jitter(.2), 1, dice.Jitter(.2)), (0, h * .94, 0), rock));
    return cuts;
  }

  private static Mesh Peak(double x, double z, double r, double h, int seed, Paint rock, Paint? cap = null, double line = .5, int sides = 7) {
    var cuts = PeakCuts(r, h, seed, rock, sides);
    var m = Carve(cuts, .016, corners: false, seed: seed, rough: .6).Zenith(.70, -.2);
    if (cap is { } c) {
      // Snow, moss or leaves: the same cuts pushed out a little and sawn off along a jagged line.
      var dice = new Dice(seed + 99);
      var shell = cuts.Skip(1).Select(k => k with { D = k.D + .013, P = c }).ToList();
      for (var i = 0; i < 3; i++) {
        var a = (i * 2.1) + dice.Range(0, 1);
        shell.Add(Cut.Through((Math.Sin(a) * .62, -1, Math.Cos(a) * .62), (0, h * (line + dice.Jitter(.03)), 0), c.Shade));
      }
      m.Add(Carve(shell, .011, corners: false, seed: seed, rough: .4).Zenith(.62, -.2));
    }
    return m.Move(x, 0, z);
  }

  /// <summary>Rocky shoulder with a level top where a unit can stand, plus a lower step beside it.</summary>
  private static Mesh Ledge(int seed, Paint rock, Paint? grass = null) {
    var dice = new Dice(seed + 7);
    var top = grass ?? rock.Light;
    Mesh Step(double x, double z, double r, double h, int sides, double spread) {
      var cuts = new List<Cut> { new((0, -1, 0), 0, rock.Shade), new((0, 1, 0), h, top) };
      var spin = dice.Range(0, 1);
      for (var i = 0; i < sides; i++) {
        var a = (i + spin + dice.Jitter(.30)) * Math.Tau / sides;
        cuts.Add(new Cut(new V3(Math.Sin(a), .55 + dice.Jitter(.25), Math.Cos(a)).Unit, r * (1 + dice.Jitter(spread)), rock));
      }
      return Carve(cuts, .013, corners: false, seed: seed, rough: .7).Repaint((_, n, p) => p.Step == 3 ? p : n.Y > .95 ? top : n.Y > .55 ? rock.Light : rock).Move(x, 0, z);
    }
    var side = seed % 2 == 0 ? 1 : -1;
    return Mesh.Of(Step(.145, .145, .285, LEDGE, 9, .10), Step(.145 + (side * .175), .145 - (side * .175), .185, LEDGE * .58, 7, .14));
  }

  private static Mesh Rubble(int seed, Paint rock, int count = 4) {
    var dice = new Dice(seed + 31);
    var m = new Mesh();
    for (var i = 0; i < count; i++) {
      double a = dice.Range(0, Math.Tau), d = dice.Range(.39, .45), r = dice.Range(.028, .052);
      m.Add(Rock(r, r * .8, r, 12, seed + i, rock, .005, .12, 0).Move(Math.Sin(a) * d, 0, Math.Cos(a) * d));
    }
    return m;
  }

  private static Mesh Alpine(int seed, Paint rock, Paint cap, double line, double h) => Mesh.Of(
    Peak(-.105, -.105, .385, h * 1.16, seed, rock, cap, line), Peak(-.290, .150, .205, h * .60, seed + 1, rock, cap, line + .10, 6), Peak(.160, -.285, .200, h * .70, seed + 2, rock, cap, line + .08, 6),
    Ledge(seed, rock), Rubble(seed, rock));

  private static Mesh Butte(double x, double z, double r, double h, int seed, Paint rock, Paint band, int sides = 8) {
    var dice = new Dice(seed);
    var m = new Mesh();
    // Strata: alternating bands, each a slab slightly smaller than the one below.
    var layers = 4;
    for (var l = 0; l < layers; l++) {
      double y0 = h * l / layers, y1 = h * (l + 1) / layers;
      var cuts = new List<Cut> { new((0, -1, 0), -y0, rock.Shade), new((0, 1, 0), y1, l == layers - 1 ? band : rock) };
      var k = r * (1 - (l * .085)) * (l % 2 == 0 ? 1 : .955);
      var side = new Dice(seed);
      for (var i = 0; i < sides; i++) {
        var a = ((i + side.Jitter(.25)) * Math.Tau / sides) + (seed * .5);
        cuts.Add(new Cut(new V3(Math.Sin(a), .12, Math.Cos(a)).Unit, k * (1 + side.Jitter(.10)) + (y0 * .12), l % 2 == 0 ? rock : band));
      }
      m.Add(Carve(cuts, .011, corners: false, seed: seed + l, rough: .5));
    }
    return m.Move(x + dice.Jitter(.005), 0, z);
  }

  private static Mesh Mesa(int seed, Paint rock, Paint band) => Mesh.Of(
    Butte(-.140, -.140, .285, .60, seed, rock, band), Butte(.170, -.285, .155, .39, seed + 1, rock, band, 7), Butte(-.305, .150, .145, .28, seed + 2, rock, band, 7),
    Ledge(seed, rock, band), Rubble(seed, rock));

  private static Mesh Kopje(int seed) {
    var m = Mesh.Of(Ledge(seed, Clay, Mustard), Rubble(seed, Clay));
    // Balanced boulders of the savanna.
    foreach (var (x, y, z, r, k) in ((double, double, double, double, double)[])[(-.13, .165, -.13, .255, .86), (.15, .120, -.28, .170, .86), (-.30, .105, .13, .155, .84), (-.11, .410, -.15, .175, .80), (.02, .320, -.29, .125, .84), (-.125, .580, -.130, .108, .78)])
      m.Add(Rock(r, r * k, r, 22, seed + (int)(r * 1000), r < .13 ? Adobe : Clay, .011, .10, y > r ? null : -y).Move(x, y, z));
    return m;
  }

  private static Mesh Karst(int seed, Paint rock, Paint green) {
    var m = Mesh.Of(Ledge(seed, rock, green), Rubble(seed, rock, 3));
    var dice = new Dice(seed);
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(-.135, -.135, .225, .66), (.130, -.285, .165, .48), (-.300, .125, .155, .38)]) {
      m.Add(Rock(r, h * .62, r, 26, seed + (int)(h * 100), rock, .012, .08, h * -.40).Move(x, h * .40, z));
      // A bush of jungle on every top.
      m.Add(Rock(r * .92, r * .42, r * .92, 22, seed + (int)(h * 200), green, .008, .10).Soften().Move(x, h * .955, z));
      m.Add(Tube(Curve(2, (x + (r * .75), h * .95, z + (r * .35)), (x + (r * 1.02), h * .70, z + (r * .45)), (x + (r * 1.04), h * (.42 + dice.Jitter(.08)), z + (r * .45))), [.009], green.Shade, 5));
    }
    return m;
  }

  private static Mesh Volcano(int seed) {
    // Cone cut open at the top, with lava inside and running down.
    var m = Mesh.Of(Lathe(9, Basalt, .010, (.385, 0), (.235, .300), (.128, .580), (.092, .560, Ink), (.085, .490, GlowLava)).Smooth(false).Whittle(.012, seed).Zenith(.60, -.2)
      .Repaint((c, n, p) => p.Ramp == GlowLava.Ramp ? GlowLava : c.Y > .485 && new V3(c.X, 0, c.Z).Length < .092 ? GlowLava : p).Turn(seed * 25).Move(-.105, 0, -.105));
    foreach (var (a, len) in ((double, double)[])[(38, 1.0), (72, .62), (8, .70)]) {
      var flow = new List<V3>();
      for (var i = 0; i <= 5; i++) {
        var t = i / 5.0 * len;
        var r = .126 + (.232 * t);
        var b = (a + (Math.Sin((i * 1.7) + seed) * 6)) * Math.PI / 180;
        flow.Add((-.105 + (Math.Sin(b) * r), .580 - (.545 * t), -.105 + (Math.Cos(b) * r)));
      }
      m.Add(Tube([.. flow], [.026, .024, .022, .024, .020, .008], GlowLava, 6));
    }
    m.Add(Peak(-.290, .180, .150, .24, seed + 3, Basalt, sides: 6), Peak(.190, -.285, .155, .28, seed + 4, Basalt, sides: 6), Ledge(seed, Basalt), Rubble(seed, Ink));
    return m.Add(Rock(.040, .020, .036, 12, 3, GlowLava, .003).Move(-.02, .02, .375), Rock(.030, .016, .028, 12, 4, GlowLava, .003).Move(.375, .015, -.03));
  }

  private static Mesh Geode(int seed, Paint rock, Paint crystal, Paint glow) {
    var m = Mesh.Of(Peak(-.120, -.120, .340, .38, seed, rock, sides: 8), Ledge(seed, rock), Rubble(seed, rock, 3), Peak(-.300, .170, .140, .17, seed + 1, rock, sides: 6), Peak(.180, -.290, .145, .19, seed + 2, rock, sides: 6));
    foreach (var (x, y, z, r, h, tip, turn, bright) in ((double, double, double, double, double, double, double, bool)[])[
      (-.120, .160, -.120, .100, .60, 3, 0, false), (-.015, .140, -.160, .070, .43, 20, 80, false), (-.195, .140, -.040, .072, .45, 19, 300, false), (-.190, .150, -.215, .062, .40, 20, 215, false),
      (-.045, .140, -.030, .044, .25, 24, 35, true), (-.300, .050, .170, .046, .24, 8, 300, false), (.180, .050, -.290, .048, .26, 10, 100, false), (-.255, .040, .235, .028, .13, 26, 20, true), (.250, .040, -.215, .028, .13, 26, 40, true)])
      m.Add(Crystal(r, h, bright ? glow : crystal, 6).Zenith(.32, -.3).Tip(tip).Turn(turn + (seed * 11 % 30)).Move(x, y, z));
    return m;
  }

  private static Mesh Pillars(int seed, Paint rock, Paint moss, Paint bloom) {
    var dice = new Dice(seed);
    var m = Mesh.Of(Ledge(seed, rock, moss), Rubble(seed, rock, 3));
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(-.150, -.110, .135, .74), (.010, -.215, .108, .58), (-.290, .090, .100, .47), (.185, -.300, .100, .42), (-.270, -.260, .090, .54)]) {
      var cuts = new List<Cut> { new((0, -1, 0), 0, rock.Shade), Cut.Through((dice.Jitter(.15), 1, dice.Jitter(.15)), (0, h, 0), moss) };
      for (var i = 0; i < 7; i++) {
        var a = (i + dice.Jitter(.25)) * Math.Tau / 7;
        cuts.Add(new Cut(new V3(Math.Sin(a), i % 2 == 0 ? .10 : -.03, Math.Cos(a)).Unit, r * (1 + dice.Jitter(.10)), rock));
      }
      m.Add(Carve(cuts, .011, corners: false, seed: seed, rough: .6).Move(x, 0, z));
      m.Add(Rock(r * .85, r * .36, r * .85, 16, seed + (int)(h * 100), h > .45 ? bloom : moss, .006, .1).Soften().Move(x, h + .012, z));
    }
    // Mist wrapped around the feet of the pillars.
    foreach (var (x, z, w) in ((double, double, double)[])[(-.080, -.010, .135), (-.300, -.020, .105), (.100, -.225, .110)]) m.Add(Rock(w, .026, w * .62, 18, seed + (int)(w * 1000), Snow, .005).Soften().Move(x, .170, z));
    return m;
  }

  /// <summary>Marble that somebody has been cutting for centuries: terraces, a garden on each, stairs, and a place to have tea on top.</summary>
  private static Mesh Belvedere(int seed) {
    var side = seed % 2 == 0 ? 1 : -1;
    var m = Mesh.Of(Ledge(seed, Cream, Moss), Rubble(seed, Cream, 3));
    var dice = new Dice(seed);
    double[] sizes = [.340, .245, .150], heights = [.170, .330, .470];
    for (var l = 0; l < 3; l++) {
      double y0 = l == 0 ? 0 : heights[l - 1], y1 = heights[l], r = sizes[l];
      var cuts = new List<Cut> { new((0, -1, 0), -y0, Cream.Shade), new((0, 1, 0), y1, Cream.Light) };
      for (var i = 0; i < 8; i++) {
        var a = ((i + .5 + dice.Jitter(.10)) * Math.Tau / 8) + (l * .12);
        cuts.Add(new Cut(new V3(Math.Sin(a), .07, Math.Cos(a)).Unit, r * (1 + dice.Jitter(.05)) + (y0 * .07), i % 3 == 1 ? Granite.Light : Cream));
      }
      m.Add(Carve(cuts, .009, corners: false, seed: seed + l, rough: .35).Move(-.115, 0, -.115));
      // A band of gold where one block rests on the other, and green that hangs over the edge.
      m.Add(Lathe(8, Gold, .002, (r * .80, y1 - .002), (r * .80, y1 + .010)).Smooth(false).Turn(22.5).Move(-.115, 0, -.115));
      if (l == 2) continue;
      for (var i = 0; i < 6; i++) {
        var a = (i * 60) + (l * 25) + dice.Jitter(10);
        var (sin, cos) = Math.SinCos(a * Math.PI / 180);
        m.Add(Rock(.052, .034, .044, 10, seed + (l * 10) + i, i % 2 == 0 ? Jungle : Moss, 0, .1).Soften().Turn(a).Move(-.115 + (sin * r * .90), y1 + .006, -.115 + (cos * r * .90)));
        if (i % 2 == 0) m.Add(Ball(.014, Magenta, 6, 4).Move(-.115 + (sin * r * .93), y1 + .036, -.115 + (cos * r * .93)));
      }
    }
    // Stairs up the front, in front of the walls. The last step is a little lower than the terrace.
    for (var i = 0; i < 6; i++) {
      m.Add(Box(.072, (i + 1) * .0272, .020, Granite.Light, .003).Move(-.115 + (side * .02), 0, .2955 - (i * .014)));
      m.Add(Box(.060, .008 + ((i + 1) * .0255), .021, Granite.Light, .003).Move(-.115 - (side * .03), .162, .2125 - (i * .0165)));
    }
    // The gazebo.
    var tea = Mesh.Of(Lathe(8, Cream.Light, .003, (.092, 0), (.088, .014)).Smooth(false), Lathe(9, Gold, .002, (.088, .112), (.092, .124), (.074, .152), (.040, .178), (.012, .192), (0, .236)));
    for (var i = 0; i < 6; i++) tea.Add(Peg(.007, .104, Cream.Light, 0, 5).Move(.070, .012, 0).Turn(i * 60));
    return m.Add(tea.Move(-.115, .468, -.115));
  }

  private static Mesh Terraces(int seed) {
    var m = Mesh.Of(Ledge(seed, Stone, Mint), Rubble(seed, Stone));
    var dice = new Dice(seed);
    for (var l = 0; l < 4; l++) {
      double y0 = l * .118, y1 = (l + 1) * .118, r = .365 - (l * .070);
      var cuts = new List<Cut> { new((0, -1, 0), -y0, Stone.Shade), new((0, 1, 0), y1, Mint) };
      for (var i = 0; i < 8; i++) {
        var a = ((i + dice.Jitter(.22)) * Math.Tau / 8) + (l * .3);
        cuts.Add(new Cut(new V3(Math.Sin(a), .16, Math.Cos(a)).Unit, r * (1 + dice.Jitter(.06)) + (y0 * .16), Stone));
      }
      m.Add(Carve(cuts, .010, corners: false, seed: seed + l, rough: .5).Move(-.105 - (l * .006), 0, -.105 - (l * .006)));
    }
    m.Add(Peak(-.135, -.135, .135, .265, seed + 5, Stone, Snow, .36, 6).Lift(.462));
    // Prayer flags between two poles.
    m.Add(Peg(.007, .245, Walnut, 0, 5).Move(.105, .305, -.120), Peg(.007, .215, Walnut, 0, 5).Move(-.125, .305, .115));
    Paint[] flags = [Crimson, Gold, Cream, Teal, Pumpkin];
    for (var i = 0; i < 5; i++) {
      var t = (i + .5) / 5;
      var at = V3.Lerp((.105, .549, -.120), (-.125, .519, .115), t) - new V3(0, Math.Sin(Math.PI * t) * .030, 0);
      m.Add(Hull(flags[i], .002, at + new V3(.016, 0, -.017), at + new V3(-.016, 0, .017), at + new V3(.001, -.044, .001), at + new V3(.006, -.01, .006)).Wind(_ => .5));
    }
    return m.Add(Tube([(.105, .548, -.120), (-.010, .500, -.003), (-.125, .518, .115)], [.003], Cream, 4));
  }

  private static Mesh SeaStack(int seed) {
    var m = Mesh.Of(Ledge(seed, Teal, Sand), Rubble(seed, Teal, 3));
    // Natural arch, shells and corals.
    m.Add(Peak(-.240, -.050, .200, .58, seed, Teal, Mint, .62, 6), Peak(.050, -.250, .180, .50, seed + 1, Teal, Mint, .62, 6));
    m.Add(Tube(Curve(3, (-.215, .390, -.065), (-.110, .515, -.155), (.030, .375, -.240)), [.056, .068, .072, .070, .070, .068, .056], Teal, 8, smooth: false).Whittle(.008, seed));
    foreach (var (x, z, h, p) in ((double, double, double, Paint)[])[(-.310, .200, .20, Coral), (-.255, .260, .14, Magenta), (.260, -.290, .19, Coral), (.310, -.215, .12, Magenta), (-.05, -.03, .16, Coral)]) {
      m.Add(Tube([(x, -.01, z), (x + .008, h * .6, z)], [.024, .018], p, 7), Tube([(x, h * .4, z), (x + .045, h * .82, z + .010)], [.016, .012], p, 6), Tube([(x, h * .5, z), (x - .035, h, z + .012)], [.016, .012], p, 6));
      foreach (var (dx, dy) in ((double, double)[])[(.008, .62), (.045, .84), (-.035, 1.02)]) m.Add(Ball(dx == .008 ? .0215 : .019, p.Light, 7, 5).Move(x + dx, h * dy, z + (dx == .008 ? 0 : .011)));
    }
    return m.Add(Lathe(9, Cream, .003, (.040, 0), (.034, .012), (.018, .030), (0, .040)).Move(.02, .0, .375));
  }

  private static Mesh Hive(int seed) {
    var m = Mesh.Of(Ledge(seed, Olive, Moss), Rubble(seed, Olive, 3));
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(-.140, -.130, .235, .70), (.155, -.300, .145, .43), (-.310, .140, .135, .35)]) {
      var profile = new List<Ring>();
      for (var i = 0; i <= 6; i++) {
        var t = i / 6.0;
        var bulge = Math.Sqrt(Math.Max(0, 1 - Math.Pow(t, 2.4)));
        profile.Add(new Ring((r * bulge) + (i < 6 ? .012 : 0), h * t, i % 2 == 0 ? Olive : Mud));
        if (i < 6) profile.Add(new Ring((r * bulge) - .006, (h * t) + .012, i % 2 == 0 ? Olive : Mud));
      }
      m.Add(Lathe(10, Olive, 0, [.. profile]).Smooth(false).Whittle(.006, seed).Move(x, 0, z));
      foreach (var (a, y, k) in ((double, double, double)[])[(38, .42, 1), (70, .62, .8), (10, .66, .7), (55, .20, .75)]) {
        var (sin, cos) = Math.SinCos((a + (seed * 3)) * Math.PI / 180);
        var reach = (r * Math.Sqrt(1 - Math.Pow(y, 2.4))) + .003;
        m.Add(Lathe(7, Plum, .003, (.040 * k * (r / .2), 0, Plum), (.032 * k * (r / .2), .014, GlowToxic), (.028 * k * (r / .2), .008, GlowToxic)).Aim((sin, .35, cos)).Move(x + (sin * reach), h * y, z + (cos * reach)));
      }
    }
    return m.Add(Toadstool(.060, .100, Plum, GlowToxic, seed, 4).Move(.02, 0, .370), Toadstool(.042, .070, Magenta, Cream, seed + 1, 4).Move(.360, 0, .02));
  }
}
