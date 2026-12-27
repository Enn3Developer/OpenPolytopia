using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>Two trees per biome. The game plants several of them on a forest tile and turns them at random.</summary>
public static class Trees {
  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("imperius_a", ImperiusA), ("imperius_b", ImperiusB), ("bardur_a", () => Fir(4, 1, Pine)), ("bardur_b", () => Fir(3, .92, Pine)),
      ("oumaji_a", DatePalm), ("oumaji_b", Cactus), ("kickoo_a", CoconutPalm), ("kickoo_b", BananaPlant),
      ("vengir_a", DeadTree), ("vengir_b", Thorns), ("elyrion_a", DreamTree), ("elyrion_b", SpiralTree),
      ("xinxi_a", () => Cherry(1)), ("xinxi_b", () => Cherry(2)), ("zebasi_a", Acacia), ("zebasi_b", Baobab),
      ("hoodrick_a", MapleA), ("hoodrick_b", MapleB), ("aimo_a", () => Cypress(1)), ("aimo_b", () => Cypress(.74)),
      ("quetzali_a", Kapok), ("quetzali_b", Heliconia), ("yadakk_a", Poplar), ("yadakk_b", SteppeBush),
      ("polaris_a", () => Fir(4, .96, Ice)), ("polaris_b", IceCluster), ("aquarion_a", CoralTree), ("aquarion_b", Kelp),
      ("cymanti_a", GiantToadstools), ("cymanti_b", PodPlant), ("luxidoor_a", Topiary), ("luxidoor_b", Corkscrew),
    ]) yield return new Model("trees/" + name, build()) { Reach = .24, Wades = true };
  }

  private static Mesh Trunk(double height, double r, Paint bark, double lean = 0, double bow = 0) => Tube(
    Curve(3, (0, -.01, 0), ((lean * .4) + bow, height * .5, 0), (lean, height, 0)), [r * 1.35, r * 1.08, r, r * .94, r * .88, r * .82, r * .76], bark, 7, smooth: false);

  private static Mesh Crown(double rx, double ry, double rz, int seed, Paint leaf, int facets = 24) =>
    Rock(rx, ry, rz, facets, seed, leaf, .007, .10).Soften().Wind(p => .55 + (p.Y * 1.2));

  // Luxidoor: nothing grows there without a pot and a gardener.
  private static Mesh Planter(double r, double h) => Lathe(8, Cream, .005, (r * .70, 0, Cream), (r * .96, h * .70, Gold), (r * 1.10, h * .80, Gold), (r * 1.10, h, Mud), (r * .80, h * 1.02, Mud)).Smooth(false);
  private static Mesh Trimmed(double r, int seed, Paint leaf) => Rock(r, r * .92, r, 34, seed, leaf, .004, .03).Soften().Wind(p => .25);

  private static Mesh Topiary() => Mesh.Of(Planter(.074, .080), Peg(.013, .400, Mud, 0, 6).Lift(.060),
    Trimmed(.118, 3, Pine).Lift(.200), Trimmed(.086, 5, Jungle).Lift(.350), Trimmed(.054, 7, Pine).Lift(.462), Ball(.017, Gold, 8, 5).Lift(.524));

  private static Mesh Corkscrew() {
    var m = Mesh.Of(Planter(.066, .072), Peg(.012, .390, Mud, 0, 6).Lift(.055));
    const int STEPS = 26;
    var path = new V3[STEPS];
    var radii = new double[STEPS];
    for (var i = 0; i < STEPS; i++) {
      var t = i / (double)(STEPS - 1);
      var (sin, cos) = Math.SinCos(t * Math.Tau * 3.1);
      var r = .066 * (1 - (t * .80));
      path[i] = (sin * r, .112 + (t * .345), cos * r);
      radii[i] = i == 0 ? .020 : .050 * (1 - (t * .62));
    }
    return m.Add(Tube(path, radii, Jungle, 9).Wind(p => .25), Trimmed(.030, 9, Pine).Lift(.474), Ball(.013, Gold, 8, 5).Lift(.508));
  }

  private static Mesh ImperiusA() => Mesh.Of(Trunk(.22, .034, Oak),
    Crown(.155, .150, .155, 5, Leaf, 28).Lift(.340), Crown(.100, .092, .100, 9, Leaf).Move(.105, .235, .050), Crown(.082, .076, .082, 14, Moss).Move(-.092, .250, .030));
  private static Mesh ImperiusB() => Mesh.Of(Trunk(.20, .030, Oak), Crown(.125, .185, .125, 21, Leaf, 28).Lift(.350), Crown(.075, .070, .075, 24, Moss).Move(.080, .215, .055));

  /// <summary>Stacked carved cones with snow resting on every tier.</summary>
  private static Mesh Fir(int tiers, double k, Paint needles) {
    var frozen = needles == Ice;
    var m = Mesh.Of(Lathe(7, frozen ? Slate : Mud, 0, (.032, 0), (.024, .16)).Smooth(false));
    for (var i = 0; i < tiers; i++) {
      double r = (.178 - (i * .036)) * k, y = (.085 + (i * .102)) * k, h = .165 * k;
      m.Add(Lathe(8, needles, 0, (r * .30, y + .018), (r, y), (r * .93, y + .016), (r * .10, y + h)).Smooth(false).Turn(i * 21).Zenith(.45, -.1));
      // Snow settles as an eight-pointed drape.
      var snow = new Mesh();
      for (var s = 0; s < 8; s++) {
        var reach = s % 2 == 0 ? .80 : .58;
        var next = s % 2 == 0 ? .58 : .80;
        V3 P(double a, double f) => new(Math.Sin(a) * r * f, y + (h * (1 - f) * 1.03) + .014, Math.Cos(a) * r * f);
        double a0 = (s + .5) * Math.Tau / 8, a1 = (s + 1.5) * Math.Tau / 8;
        snow.Polys.Add(new Poly([P(a0, reach), P(a1, next), (0, y + (h * 1.06) + .012, 0)], frozen ? Snow.Light : Snow));
        snow.Polys.Add(new Poly([P(a0, reach) - new V3(0, .014, 0), P(a1, next) - new V3(0, .014, 0), P(a1, next), P(a0, reach)], Snow.Shade));
      }
      m.Add(snow.Turn(i * 21));
    }
    return m.Wind(p => p.Y * 1.1);
  }

  private static Mesh Palm(double height, double lean, double r, Paint bark, Paint leaf, int fronds, double length, double width) {
    var path = Curve(5, (0, -.01, 0), (lean * .22, height * .45, 0), (lean, height, 0));
    var m = new Mesh();
    // Ringed trunk: one tapered collar per year.
    for (var i = 0; i + 1 < path.Length; i++) {
      var d = path[i + 1] - path[i];
      var k = 1 - (i * .045);
      m.Add(Lathe(8, i % 2 == 0 ? bark : bark.Down, 0, (r * k * .86, 0), (r * k * 1.10, d.Length * 1.02)).Smooth(false).Aim(d).Move(path[i]));
    }
    for (var i = 0; i < fronds; i++) m.Add(Frond(length * (i % 2 == 0 ? 1 : .86), width, i % 2 == 0 ? leaf : leaf.Light, 250).Tip(38 + (i % 2 * 16)).Turn(i * 360.0 / fronds).Move(path[^1]));
    return m.Wind(p => Math.Clamp(p.Y - .10, 0, 1) * 1.5);
  }

  private static Mesh DatePalm() {
    var m = Palm(.36, .030, .034, Clay, Moss, 9, .215, .062);
    for (var i = 0; i < 5; i++) m.Add(Ball(.019, Pumpkin, 7, 5).Scale(1, 1.25, 1).Move(.03 + (Math.Sin(i * 1.25) * .038), .335 - (i % 2 * .020), Math.Cos(i * 1.25) * .038));
    return m;
  }

  private static Mesh Cactus() {
    static Mesh Column(double r, double h) => Lathe(8, Jungle, .008, (r * .86, 0, Jungle), (r, h * .3), (r, h * .78), (r * .72, h * .95), (r * .25, h)).Smooth(false);
    var m = Mesh.Of(Column(.050, .36));
    m.Add(Tube([(.03, .150, 0), (.105, .155, 0), (.115, .185, 0)], [.028, .030, .031], Jungle, 8, smooth: false), Column(.032, .125).Move(.116, .175, 0));
    m.Add(Tube([(-.03, .105, .01), (-.090, .108, .01), (-.100, .130, .01)], [.024, .026, .027], Jungle, 8, smooth: false), Column(.028, .095).Move(-.100, .122, .01));
    for (var i = 0; i < 5; i++) m.Add(Hull(Rose, .003, (0, 0, .004), (.012, .012, .024), (-.012, .012, .024), (0, .030, .030), (0, .01, .008)).Turn(i * 72).Move(0, .352, 0));
    foreach (var (x, y, z, a) in ((double, double, double, double)[])[(0, .24, .046, 0), (.0265, .10, .0388, 30), (-.034, .20, .032, -45), (.116, .25, .034, 10)]) m.Add(Cone(.006, .022, Cream, 4).Tip(90).Turn(a).Move(x, y, z));
    m.Add(Rock(.060, .026, .045, 12, 3, Adobe, .004, .1, 0).Move(.080, 0, .070));
    return m;
  }

  private static Mesh CoconutPalm() {
    var m = Palm(.44, .135, .030, Clay, Jungle, 8, .265, .080);
    for (var i = 0; i < 3; i++) m.Add(Ball(.027, Walnut, 8, 5).Move(.135 + (Math.Sin(i * 2.1) * .036), .412, Math.Cos(i * 2.1) * .036));
    return m;
  }

  private static Mesh BananaPlant() {
    var m = Mesh.Of(Lathe(8, Moss, 0, (.040, 0), (.030, .17)).Smooth(false));
    for (var i = 0; i < 7; i++) m.Add(Frond(.250 - (i % 2 * .035), .110, i % 2 == 0 ? Leaf : Jungle, 185, .013).Tip(18 + (i % 2 * 20)).Turn(i * 51.4).Lift(.150));
    for (var i = 0; i < 4; i++) m.Add(Tube(Curve(2, (0, 0, 0), (.018, -.028, 0), (.012, -.060, 0)), [.008, .013, .013, .010, .003], Mustard, 6).Move(.020, .185, 0).Turn((i * 32) - 10).Move(0, 0, .02));
    return m.Wind(p => Math.Clamp(p.Y - .08, 0, 1) * 2);
  }

  private static Mesh DeadTree() {
    var m = Mesh.Of(Tube(Curve(3, (0, -.01, 0), (.035, .14, .01), (-.030, .28, 0), (.020, .42, -.01)), [.046, .038, .034, .031, .028, .024, .020, .015, .010, .003], Basalt, 7, smooth: false));
    foreach (var (y, a, len, up) in ((double, double, double, double)[])[(.150, 40, .150, .10), (.215, 170, .165, .13), (.275, 285, .130, .12), (.320, 80, .100, .10)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      m.Add(Tube(Curve(3, (0, y, 0), (sin * len * .55, y + (up * .25), cos * len * .55), (sin * len * .80, y + up, cos * len * .80)), [.018, .016, .014, .012, .009, .006, .002], Basalt, 6, smooth: false));
      m.Add(Tube([(sin * len * .55, y + (up * .25), cos * len * .55), (sin * len * 1.15, y + (up * .45), cos * len * 1.15)], [.010, .002], Basalt, 5, smooth: false));
    }
    m.Add(Hull(GlowLava, .003, (.030, .100, .030), (.046, .140, .030), (.030, .175, .030), (.022, .138, .030), (.034, .138, .046)), Ball(.012, GlowFire, 6, 4).Move(-.030, .285, .026));
    m.Add(Rock(.070, .030, .060, 14, 8, Ink, .004, .12, 0).Move(-.055, 0, .040));
    return m;
  }

  private static Mesh Thorns() {
    var m = new Mesh();
    foreach (var (x, z, h, a, lean) in ((double, double, double, double, double)[])[(0, 0, .34, 20, .11), (.070, .030, .24, 100, .09), (-.065, .020, .27, 250, .10), (.010, -.070, .22, 180, .08), (-.02, .075, .17, 330, .07)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      m.Add(Tube(Curve(3, (x, -.01, z), (x + (sin * lean * .8), h * .55, z + (cos * lean * .8)), (x + (sin * lean * .1), h, z + (cos * lean * .1))), [h * .15, h * .135, h * .115, h * .09, h * .065, h * .035, .001], Basalt, 6, smooth: false));
    }
    m.Add(Rock(.105, .035, .100, 16, 5, Ink, .005, .12, 0), Rock(.045, .022, .040, 12, 9, GlowLava, .003).Move(.020, .034, .062), Rock(.028, .016, .026, 10, 4, GlowLava, .003).Move(-.052, .030, .050));
    return m;
  }

  private static Mesh DreamTree() {
    var m = Mesh.Of(Trunk(.26, .026, Birch, .030, -.030),
      Crown(.170, .062, .170, 3, Magenta, 26).Move(.02, .270, 0), Crown(.128, .060, .128, 7, Lilac).Move(.03, .355, 0), Crown(.082, .070, .082, 11, Violet).Move(.03, .435, 0));
    foreach (var (a, y, r) in ((double, double, double)[])[(30, .245, .150), (150, .240, .140), (265, .242, .142)]) m.Add(Ball(.018, GlowSpirit, 8, 5).Move(Math.Sin(a * Math.PI / 180) * r, y - .012, Math.Cos(a * Math.PI / 180) * r).Wind(_ => .6));
    return m;
  }

  private static Mesh SpiralTree() {
    var m = Mesh.Of(Trunk(.16, .024, Birch));
    m.Add(Lathe(7, Lilac, 0, (.030, .120), (.128, .175), (.118, .250), (.062, .360), (.024, .450), (0, .500)).Refine(.09).Smooth(false)
      .Map(p => { var t = Math.Max(0, p.Y - .12); return new V3(p.X + (t * t * .9), p.Y, p.Z).Rotate((0, 1, 0), t * 210); }).Zenith(.35, -.2).Wind(p => p.Y * 1.3));
    m.Add(Ball(.022, GlowSpirit, 8, 5).Move(.030, .480, -.122).Wind(_ => .6), Ball(.013, GlowSpirit, 7, 4).Move(.112, .205, .060));
    return m;
  }

  private static Mesh Cherry(int variant) {
    var m = Mesh.Of(Tube(Curve(3, (0, -.01, 0), (.045, .11, 0), (-.030, .22, 0), (.010, .31, 0)), [.038, .032, .028, .026, .024, .022, .020, .018, .016, .013], Walnut, 7, smooth: false));
    m.Add(Tube([(.012, .165, 0), (.095, .235, .020)], [.018, .010], Walnut, 6, smooth: false), Tube([(-.022, .205, 0), (-.095, .265, -.015)], [.016, .009], Walnut, 6, smooth: false));
    if (variant == 1) m.Add(Crown(.135, .066, .120, 4, Blossom, 24).Move(.01, .360, 0), Crown(.098, .052, .090, 8, Rose, 20).Move(.115, .255, .030), Crown(.092, .050, .088, 12, Blossom, 20).Move(-.110, .285, -.010));
    else m.Add(Crown(.115, .082, .110, 15, Blossom, 24).Move(-.02, .355, .01), Crown(.105, .060, .100, 18, Blossom, 20).Move(.095, .270, .020), Crown(.070, .045, .070, 22, Rose, 18).Move(-.105, .275, .030));
    foreach (var (x, z) in ((double, double)[])[(.13, .10), (-.10, .12), (.04, .16), (-.15, .02)]) m.Add(Hull(Blossom, .001, (x - .012, 0, z), (x + .012, 0, z), (x, 0, z + .014), (x, .005, z + .003)));
    return m;
  }

  private static Mesh Acacia() {
    var m = Mesh.Of(Tube(Curve(2, (0, -.01, 0), (.012, .12, 0), (.0, .17, 0)), [.036, .030, .027, .025, .023], Clay, 7, smooth: false));
    foreach (var (a, len) in ((double, double)[])[(20, .120), (140, .110), (260, .125)]) m.Add(Tube([(0, .155, 0), (Math.Sin(a * Math.PI / 180) * len, .300, Math.Cos(a * Math.PI / 180) * len)], [.021, .011], Clay, 6, smooth: false));
    return m.Add(Crown(.225, .046, .205, 6, Olive, 28).Lift(.325), Crown(.130, .040, .120, 9, Moss, 22).Move(-.02, .388, -.01));
  }

  private static Mesh Baobab() {
    var m = Mesh.Of(Lathe(9, Adobe, .008, (.105, 0), (.082, .050), (.090, .150), (.066, .245), (.040, .275)).Smooth(false).Whittle(.005, 6));
    foreach (var (a, len, y) in ((double, double, double)[])[(15, .115, .355), (105, .100, .335), (195, .110, .360), (290, .105, .340)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      m.Add(Tube([(sin * .02, .235, cos * .02), (sin * len * .7, .290, cos * len * .7), (sin * len, y, cos * len)], [.030, .020, .012], Adobe, 6, smooth: false), Crown(.062, .036, .058, (int)a, Olive, 18).Move(sin * len, y + .012, cos * len));
    }
    return m;
  }

  private static Mesh MapleA() => Mesh.Of(Trunk(.21, .034, Mud), Crown(.150, .140, .150, 31, Pumpkin, 28).Lift(.330), Crown(.098, .090, .098, 33, Mustard).Move(.102, .240, .045), Crown(.085, .078, .085, 35, Brick).Move(-.095, .255, .030));
  private static Mesh MapleB() => Mesh.Of(Trunk(.19, .030, Mud), Crown(.118, .175, .118, 41, Mustard, 28).Lift(.335), Crown(.078, .070, .078, 43, Pumpkin).Move(-.078, .205, .050));

  private static Mesh Cypress(double k) {
    var m = Mesh.Of(Lathe(7, Walnut, 0, (.026, 0), (.020, .10)).Smooth(false));
    m.Add(Lathe(8, Teal, 0, (.028, .055), (.092, .120), (.104, .210), (.080, .345), (.040, .460), (0, .560)).Refine(.12).Smooth(false)
      .Map(p => p.Rotate((0, 1, 0), p.Y * 130)).Zenith(.30, -.2).Wind(p => p.Y * 1.1));
    if (k < 1) m.Add(m.Copy().Scale(.72).Move(.125, 0, .040));
    return m.Scale(k, k, k);
  }

  private static Mesh Kapok() {
    var m = Mesh.Of(Trunk(.34, .038, Clay));
    for (var i = 0; i < 4; i++) m.Add(Hull(Clay, .006, (0, .150, .020), (-.010, 0, .02), (.010, 0, .02), (-.008, 0, .100), (.008, 0, .100), (0, .035, .085)).Turn((i * 90) + 20));
    m.Add(Crown(.205, .080, .195, 51, Jungle, 28).Lift(.375), Crown(.130, .068, .125, 53, Leaf, 22).Move(.03, .455, -.01), Crown(.080, .050, .080, 57, Jungle, 18).Move(-.130, .315, .060));
    foreach (var (x, z, len) in ((double, double, double)[])[(.120, .100, .140), (-.060, .150, .110), (.150, -.030, .120)]) m.Add(Tube(Curve(2, (x, .350, z), (x + .01, .350 - (len * .5), z), (x, .350 - len, z)), [.006], Moss, 4).Wind(p => .4 + ((.35 - p.Y) * 2)));
    return m;
  }

  private static Mesh Heliconia() {
    var m = new Mesh();
    for (var i = 0; i < 8; i++) m.Add(Frond(.270 - (i % 2 * .050), .118, i % 2 == 0 ? Jungle : Leaf, 200, .013).Tip(14 + (i % 2 * 26)).Turn(i * 45));
    for (var f = 0; f < 2; f++) {
      var flower = Mesh.Of(Tube((0, 0, 0), (0, .270, 0), .009, Moss, 5));
      for (var i = 0; i < 4; i++) flower.Add(Hull(i % 2 == 0 ? Crimson : Pumpkin, .003, (0, .150 + (i * .036), .004), (.012, .165 + (i * .036), .002), (-.012, .165 + (i * .036), .002), (0, .195 + (i * .036), .056), (0, .175 + (i * .036), -.006)).Turn(i % 2 * 180));
      m.Add(flower.Tip(8).Turn(40 + (f * 170)).Move(f * .04, 0, f * -.03));
    }
    return m.Wind(p => p.Y * 1.8);
  }

  private static Mesh Poplar() {
    var m = Mesh.Of(Lathe(8, Cream, 0, (.030, 0), (.022, .22)).Smooth(false));
    foreach (var (y, a) in ((double, double)[])[(.05, 20), (.09, 150), (.13, 70), (.165, 260), (.11, 320)]) m.Add(Block(.022, .008, .008, Ink, .002).Move(0, y, .027).Turn(a));
    return m.Add(Crown(.088, .200, .088, 61, Moss, 28).Lift(.365), Crown(.052, .075, .052, 63, Straw, 16).Move(.060, .235, .040));
  }

  private static Mesh SteppeBush() => Mesh.Of(Crown(.115, .080, .110, 71, Olive, 22).Lift(.060), Crown(.080, .062, .080, 73, Moss, 18).Move(.105, .045, .030), Crown(.070, .055, .068, 75, Straw, 18).Move(-.085, .042, .060),
    Tube((.02, .10, 0), (.045, .20, .01), .007, Straw, 4), Tube((-.02, .10, .02), (-.05, .19, .03), .007, Straw, 4), Ball(.014, Pumpkin, 6, 4).Move(.045, .205, .01), Ball(.014, Pumpkin, 6, 4).Move(-.05, .195, .03));

  private static Mesh IceCluster() {
    var m = new Mesh();
    foreach (var (x, z, r, h, tip, turn, paint) in ((double, double, double, double, double, double, Paint)[])[
      (0, 0, .055, .36, 4, 0, Ice), (.070, .035, .042, .25, 16, 60, Sky), (-.065, .030, .044, .28, 15, 300, Ice), (.015, -.070, .036, .21, 18, 180, Sky), (-.005, .080, .032, .17, 20, 10, GlowFrost)]) m.Add(Crystal(r, h, paint, 6).Zenith(.3, -.3).Tip(tip).Turn(turn).Move(x, -.01, z));
    return m.Add(Rock(.125, .030, .115, 16, 6, Snow, .005, .1, 0));
  }

  private static Mesh CoralTree() {
    var m = new Mesh();
    void Branch(V3 from, V3 dir, double r, double len, int depth, int seed) {
      var dice = new Dice(seed);
      var to = from + (dir.Unit * len);
      m.Add(Tube([from, V3.Lerp(from, to, .5) + (dice.Direction() * (len * .08)), to], [r, r * .90, r * .82], depth % 2 == 0 ? Coral : Coral.Light, 7));
      if (depth == 0) {
        m.Add(Ball(r * 1.25, Blossom, 7, 5).Move(to));
        return;
      }
      for (var i = 0; i < 2 + (depth == 2 ? 1 : 0); i++) {
        var a = (i * Math.Tau / (2 + (depth == 2 ? 1 : 0))) + dice.Range(0, 1.2);
        Branch(to, dir.Unit + new V3(Math.Sin(a) * .75, .25, Math.Cos(a) * .75), r * .74, len * .72, depth - 1, (seed * 7) + i + 1);
      }
    }
    Branch((0, -.01, 0), (.04, 1, 0), .036, .170, 2, 4);
    return m.Add(Rock(.085, .035, .080, 14, 12, Sand, .004, .1, 0));
  }

  private static Mesh Kelp() {
    var m = new Mesh();
    foreach (var (x, z, h, turn, paint) in ((double, double, double, double, Paint)[])[(0, 0, .42, 20, Teal), (.060, .030, .32, 80, Jungle), (-.055, .040, .36, 320, Teal), (.010, -.060, .28, 200, Jungle), (-.03, .09, .22, 120, Mint)]) {
      var side = Enumerable.Range(0, 9).Select(i => (.030 * (1 + (i % 2 * .55)) * (1 - (i / 9.0 * .55)), h * i / 8.0)).ToList();
      var outline = side.Concat([(0, h * 1.10)]).Concat(side.AsEnumerable().Reverse().Select(p => (-p.Item1, p.Item2))).ToArray();
      m.Add(Plate(outline, .014, paint, .004).Refine(h * .22).Map(p => new V3(p.X, p.Y, p.Z + (Math.Sin(p.Y * 17) * .022))).Turn(turn).Move(x, -.01, z));
    }
    m.Wind(p => p.Y * 2.2);
    return m.Add(Rock(.080, .030, .075, 14, 7, Sand, .004, .1, 0), Lathe(8, Magenta, .003, (.012, 0), (.030, .035), (.034, .060), (.026, .058)).Move(.085, 0, -.040));
  }

  private static Mesh GiantToadstools() => Mesh.Of(
    Toadstool(.150, .330, Plum, GlowToxic, 4, 6), Toadstool(.090, .190, Magenta, Cream, 8, 5).Turn(40).Move(.130, 0, .070), Toadstool(.065, .130, Plum, GlowToxic, 9, 4).Move(-.110, 0, .095));

  private static Mesh PodPlant() {
    var m = new Mesh();
    foreach (var (x, z, h, lean, turn) in ((double, double, double, double, double)[])[(0, 0, .30, .05, 20), (.080, .040, .20, .05, 95), (-.075, .035, .22, .05, 290)]) {
      var pod = Mesh.Of(Tube(Curve(2, (0, -.01, 0), (lean * .2, h * .5, 0), (lean, h * .72, 0)), [.016, .014, .012, .012, .012], Olive, 6),
        Lathe(8, Lime, .003, (.018, h * .66), (.052, h * .80), (.056, h * .93), (.036, h * 1.06, GlowToxic), (.026, h * 1.02, GlowToxic)).Move(lean, 0, 0));
      for (var i = 0; i < 5; i++) pod.Add(Hull(Moss, .002, (0, h * 1.02, .034), (.014, h * 1.05, .034), (-.014, h * 1.05, .034), (0, h * 1.20, .072), (0, h * 1.06, .046)).Turn(i * 72).Move(lean, 0, 0));
      m.Add(pod.Turn(turn).Move(x, 0, z));
    }
    for (var i = 0; i < 5; i++) m.Add(Frond(.120, .060, i % 2 == 0 ? Olive : Moss, 330, .012).Tip(48).Turn((i * 72) + 15));
    return m.Wind(p => p.Y);
  }
}
