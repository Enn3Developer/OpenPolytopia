using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

public static partial class Units {
  private static IEnumerable<Model> Naval() {
    yield return Unit("raft", Raft(), (0, .298, .100), .80);
    yield return Unit("scout", Scout(), (0, .314, .070), .64);
    yield return Unit("rammer", Rammer(), (0, .332, .165), .66);
    yield return Unit("bomber", Bomber(), (.075, .358, -.070), .66, (12, 0, 0));
    yield return Unit("juggernaut", Juggernaut(), (0, .640, -.318), .84);
    yield return Unit("dinghy", Dinghy());
    yield return Unit("pirate", Pirate());
  }

  /// <summary>Carved hull with a sweeping sheer line, a plank deck and a painted gunwale. Waterline at y = 0.</summary>
  internal static Mesh Boat(double length, double width, double height, Paint side, Paint stripe, double bow = .10, double stern = .05) {
    const int STATIONS = 10;
    (double W, double Top, double Keel) Station(double t) {
      var taper = t > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(t, 2.3)), .72) : 1 - (.42 * Math.Pow(-t, 2.6));
      var top = height + (t > 0 ? bow * Math.Pow(t, 2.4) : stern * Math.Pow(-t, 2.2));
      var keel = -.055 + (t > 0 ? (.050 * Math.Pow(t, 3)) : .012 * t * t);
      return (Math.Max(.006, width * taper), top, keel);
    }
    V3 At(double t, double x, double y) => new(x, y, t * length / 2);
    var rings = new List<V3[]>();
    var deck = new List<V3[]>();
    for (var i = 0; i <= STATIONS; i++) {
      var t = -1 + (2.0 * i / STATIONS);
      var (w, top, keel) = Station(t);
      var band = top - (height * .30);
      rings.Add([At(t, -w, top), At(t, -w * .985, band), At(t, -w * .80, keel * .1), At(t, -w * .30, keel), At(t, w * .30, keel), At(t, w * .80, keel * .1), At(t, w * .985, band), At(t, w, top)]);
      deck.Add([At(t, -w, top), At(t, w, top)]);
    }
    var hull = Loft(rings, side).Repaint((c, n, p) => n.Y > .75 ? Birch.Shade : c.Y > height * .72 && Math.Abs(n.Y) < .5 ? stripe : p);
    var rails = new Mesh();
    foreach (var s in (int[])[0, 1]) rails.Add(Tube([.. deck.Select(d => d[s] + new V3(0, .008, 0))], [.0145], stripe.Light, 6));
    return hull.Add(rails);
  }

  /// <summary>Square sail full of wind, bulging towards +Z. Origin at the middle of its foot.</summary>
  internal static Mesh Sail(double w, double h, double belly, Paint cloth, Func<double, double, bool>? stripe = null, Paint? second = null, double taper = .88) {
    const int NX = 8;
    const int NY = 5;
    var rings = new List<V3[]>();
    for (var j = 0; j <= NY; j++) {
      var v = (double)j / NY;
      var half = w / 2 * (1 - ((1 - taper) * v));
      V3 P(int i, double off) {
        var u = -1 + (2.0 * i / NX);
        return new V3(u * half, (v * h) - (.10 * h * (1 - v) * (1 - (u * u)) * .35), Bulge(u, v, belly) + off);
      }
      rings.Add([.. Enumerable.Range(0, NX + 1).Select(i => P(i, 0)), .. Enumerable.Range(0, NX + 1).Reverse().Select(i => P(i, -.016))]);
    }
    var sail = Loft(rings, cloth);
    if (stripe != null) sail.Repaint((c, _, p) => stripe(c.X / (w / 2), c.Y / h) ? second ?? Cream : p);
    return sail.Wind(p => Flutter(p, h));
  }

  /// <summary>How far the wind pushes a sail out: across it from -1 to 1, and from its foot at 0 to its head at 1.</summary>
  private static double Bulge(double u, double v, double belly) => belly * (1 - (u * u * .85)) * Math.Sin(Math.PI * ((v * .86) + .07));
  private static double Flutter(V3 p, double h) => .22 * Math.Sin(Math.PI * Math.Clamp(p.Y / h, 0, 1));

  /// <summary>
  /// Sews something flat on a <see cref="Sail"/>, whose measures one has to know: heights count from the foot of the sail, and what was at a depth of
  /// zero lies on the cloth, and moves with it.
  /// </summary>
  internal static Mesh OnSail(this Mesh what, double w, double h, double belly, double taper = .88) =>
    what.Refine(h * .22).Wind(p => Flutter(p, h)).Map(p => p + new V3(0, 0, Bulge(p.X / (w / 2 * (1 - ((1 - taper) * p.Y / h))), p.Y / h, belly)));

  internal static Mesh Mast(double height, double r = .016) => Mesh.Of(Lathe(8, Walnut, .003, (r, 0), (r * .7, height)), Ball(r * 1.2, Brass, 8, 5).Lift(height));
  internal static Mesh Yard(double w, double r = .011) => Peg(r, w, Walnut, .003, 7).Lift(-w / 2).Roll(90);

  /// <summary>Helmsman peg; the tribe head goes on top.</summary>
  internal static Mesh Sailor(double scale = .62) => Mesh.Of(Torso(Tint, Walnut).Lift(-.04), Torus(.066, .013, Cream, 12, 5).Lift(.334),
    Arm((-.10, .290, 0), (-.110, .190, .105), Tint.Shade), Arm((.10, .290, 0), (.110, .190, .105), Tint.Shade)).Scale(scale);

  private static Mesh Raft() {
    var m = new Mesh();
    double[] lengths = [.44, .50, .47, .51, .43];
    for (var i = 0; i < 5; i++) {
      var x = (i - 2) * .078;
      m.Add(Lathe(9, Oak, .006, (.040, -lengths[i] / 2, Oak), (.043, 0, Oak), (.040, lengths[i] / 2, Birch)).Tip(90).Move(x, .012, 0));
    }
    foreach (var z in (double[])[-.155, .155]) m.Add(Block(.40, .024, .036, Walnut, .007).Move(0, .058, z));
    // The mast is as far back as it goes: some hats need the room.
    m.Add(Mast(.56).Move(0, .050, -.190), Yard(.34).Move(0, .560, -.180), Yard(.30, .009).Move(0, .238, -.180));
    m.Add(Sail(.31, .315, .036, Tint, (u, _) => Math.Abs(u) < .30).Move(0, .240, -.170));
    m.Add(Torso(Tint, Walnut).Lift(-.04).Scale(.76).Move(0, .048, .100), Torus(.052, .011, Cream, 12, 5).Move(0, .302, .100));
    m.Add(Arm((-.080, .262, .100), (-.150, .205, .165), Tint.Shade, .029), Arm((.080, .262, .100), (.060, .200, .190), Tint.Shade, .029));
    // The paddle goes through the right hand, and ends below the chin.
    m.Add(Mesh.Of(Peg(.011, .32, Birch, 0, 6), Plate([(-.018, 0), (.018, 0), (.034, -.055), (.024, -.125), (-.024, -.125), (-.034, -.055)], .018, Birch, .006)).Roll(-38).Tip(8).Move(-.279, .040, .143));
    m.Add(Barrel(.036, .085).Move(.135, .058, -.075), Pennant(.12, .07).Move(.006, .585, -.190));
    return m;
  }

  private static Mesh Scout() {
    var m = Boat(.60, .125, .100, Oak, Tint, .12, .07);
    m.Add(Mast(.62).Move(0, .08, -.070));
    // Lateen sail swung out to port, with a painted stripe.
    var sail = Mesh.Of(Plate([(.020, .010), (.300, .055), (.190, .235), (.020, .470)], .018, Tint, .006), Plate([(.055, .085), (.262, .098), (.205, .190), (.058, .182)], .026, Cream, .004));
    m.Add(sail.Turn(62).Move(0, .160, -.070).Wind(p => .18), Tube((0, .172, -.070), (.147, .215, -.3466), .0115, Walnut, 6));
    m.Add(Plate([(-.018, .020), (-.210, .000), (-.018, .330)], .016, Cream, .005).Turn(78).Move(0, .175, -.055).Wind(p => .12));
    m.Add(Lathe(9, Walnut, .004, (.030, 0), (.046, .040), (.036, .042)).Move(0, .580, -.070), Pennant(.16, .075).Turn(35).Move(.0, .695, -.070));
    m.Add(Sailor(.64).Move(0, .088, .070), Barrel(.030, .070).Move(.050, .088, -.170));
    return m;
  }

  private static Mesh Rammer() {
    var m = Boat(.70, .140, .110, Walnut, Tint, .15, .13);
    // Bronze ram.
    m.Add(Hull(Brass, .010, (-.052, -.02, .265), (.052, -.02, .265), (-.046, .070, .275), (.046, .070, .275), (0, .024, .465), (0, -.01, .440), (0, .058, .430)));
    m.Add(Lathe(9, Iron, .004, (.064, 0), (.064, .022)).Tip(90).Move(0, .024, .282));
    m.Add(Mast(.58, .018).Move(0, .09, -.140), Yard(.40).Move(0, .600, -.126));
    m.Add(Sail(.38, .330, .060, Tint, (u, _) => Math.Abs(u) is > .24 and < .55).Move(0, .270, -.118));
    for (var i = 0; i < 4; i++) {
      var z = -.185 + (i * .098);
      foreach (var s in (int[])[-1, 1]) {
        m.Add(Lathe(10, i % 2 == 0 ? Tint : Cream, .005, (.041, 0), (.036, .016)).Roll(s * -90).Move(s * (.139 - (.030 * Math.Pow((z + .02) / .3, 2))), .118, z));
        if (i < 3) m.Add(Tube((s * .118, .078, z + .049), (s * .262, -.028, z + .010), .0075, Birch, 5), Block(.056, .010, .032, Birch, .003).Roll(s * -36).Move(s * .278, -.036, z + .006));
      }
    }
    m.Add(Pennant(.17, .08).Move(.006, .680, -.140), Sailor(.66).Move(0, .100, .165));
    // Carved stern curl.
    m.Add(Tube(Curve(4, (0, .215, -.318), (0, .320, -.360), (0, .375, -.312), (0, .325, -.280)), [.026, .025, .024, .023, .022, .020, .018, .016, .014, .012, .010, .009, .008], Tint.Light, 7));
    return m;
  }

  private static Mesh Bomber() {
    var m = Boat(.66, .178, .130, Oak, Tint, .10, .09);
    // Mortar on a turntable.
    m.Add(Lathe(14, Walnut, .007, (.108, 0), (.100, .030)).Move(0, .128, .105));
    m.Add(Lathe(12, Iron, .008, (.052, -.05), (.066, 0, Iron), (.056, .090, Brass), (.058, .112, Iron), (.064, .185, Brass), (.070, .200, Iron), (.070, .225, Ink), (.046, .223, Ink), (.044, .150, Ink)).Tip(38).Move(0, .190, .080));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Walnut, .007, (s * .058, .150, .040), (s * .058, .150, .155), (s * .082, .150, .040), (s * .082, .150, .155), (s * .058, .240, .080), (s * .082, .240, .080), (s * .058, .240, .115), (s * .082, .240, .115)));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.105, .158, .000), (-.060, .158, -.020), (-.082, .196, -.010), (-.112, .158, -.052)]) m.Add(Ball(.026, Ink, 9, 6).Move(x, y, z));
    // Far enough back that nobody's hat is in the sail.
    m.Add(Mast(.56, .017).Move(0, .11, -.290), Yard(.34).Move(0, .605, -.277));
    m.Add(Sail(.32, .290, .032, Tint, (_, v) => v is > .36 and < .62).Move(0, .315, -.271));
    m.Add(Sailor(.68).Move(.075, .122, -.070), Pennant(.15, .075).Move(.006, .665, -.290), Barrel(.034, .080).Move(-.095, .130, -.150));
    return m;
  }

  private static Mesh Juggernaut() {
    var m = Boat(.88, .215, .185, Iron, Tint, .15, .10);
    // Iron belt with rivets, bronze ram.
    m.Add(Hull(Brass, .013, (-.075, -.03, .335), (.075, -.03, .335), (-.066, .105, .350), (.066, .105, .350), (0, .035, .575), (0, -.015, .540), (0, .090, .530)));
    foreach (var s in (int[])[-1, 1]) {
      for (var i = 0; i < 6; i++) {
        var z = -.29 + (i * .105);
        var w = .212 * (z > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(z / .44, 2.3)), .72) : 1 - (.42 * Math.Pow(-z / .44, 2.6)));
        m.Add(Ball(.013, Brass, 6, 4).Move(s * w * .97, .085, z));
      }
      // Side cannons.
      foreach (var z in (double[])[-.08, .07]) m.Add(Lathe(8, Ink, .004, (.026, 0), (.022, .070), (.028, .085)).Roll(s * -90).Move(s * .175, .160, z));
    }
    // Stern castle.
    m.Add(Box(.290, .175, .215, Walnut, .014, .310, .235).Move(0, .190, -.318), Box(.325, .034, .252, Tint, .010).Move(0, .352, -.318));
    for (var i = 0; i < 5; i++) m.Add(Box(.036, .044, .030, Walnut, .006).Move(-.140 + (i * .070), .384, -.206), Box(.036, .044, .030, Walnut, .006).Move(-.140 + (i * .070), .384, -.430));
    foreach (var x in (double[])[-.085, 0, .085]) m.Add(Box(.040, .066, .012, GlowWindow, .004).Move(x, .245, -.206));
    m.Add(Sailor(.84).Move(0, .384, -.318));
    // Two masts and the banners of the castle.
    m.Add(Mast(.52, .024).Move(0, .16, .010), Yard(.48, .014).Move(0, .610, .030));
    m.Add(Sail(.45, .300, .095, Tint, (u, _) => Math.Abs(u) < .22).Move(0, .310, .040));
    m.Add(Mast(.40, .018).Move(0, .17, .245), Yard(.30, .011).Move(0, .520, .260), Sail(.27, .220, .058, Cream).Move(0, .300, .266));
    m.Add(Pennant(.18, .09).Move(.006, .665, .010), Pennant(.15, .075).Move(.006, .570, .245));
    foreach (var s in (int[])[-1, 1]) m.Add(Flag(.30, .16, .10).Move(s * .150, .384, -.415));
    return m;
  }

  private static Mesh Dinghy() {
    var m = Boat(.46, .118, .072, Walnut, Tint, .055, .030);
    m.Add(Block(.215, .018, .055, Birch, .005).Move(0, .082, .070), Hooded(Basalt).Lift(-.04).Scale(.70).Move(0, .066, -.045));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Arm((s * .076, .235, -.030), (s * .110, .165, .050), Basalt.Shade, .026));
      m.Add(Tube((s * .070, .175, .040), (s * .285, -.020, .115), .0085, Birch, 5), Hull(Birch, .004, (s * .262, .004, .100), (s * .270, .010, .124), (s * .345, -.075, .112), (s * .352, -.068, .142), (s * .268, -.004, .104), (s * .350, -.080, .126)));
    }
    return m;
  }

  private static Mesh Pirate() {
    var m = Boat(.64, .140, .110, Ink, Tint, .13, .12);
    m.Add(Mast(.60, .017).Move(0, .09, -.120), Yard(.38).Move(0, .610, -.106));
    // Torn black sail with a painted eye.
    m.Add(Sail(.36, .330, .075, Ink).Move(0, .275, -.100));
    m.Add(Mesh.Of(Plate([(-.085, 0), (-.045, .036), (0, .048), (.045, .036), (.085, 0), (.045, -.036), (0, -.048), (-.045, -.036)], .016, Tint, .005), Plate(Circle(.024, 8), .018, Ink, .004).Move(0, 0, .004)).Move(0, .205, 0).OnSail(.36, .330, .075).Move(0, .275, -.100));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .280, -.076), (x + .034, .280, -.076), (x, .215, -.082), (x - .03, .285, -.090), (x + .03, .285, -.090)));
    m.Add(Hooded(Basalt).Lift(-.04).Scale(.64).Move(0, .100, .124), Pennant(.17, .085).Move(.006, .690, -.120));
    m.Add(Tube(Curve(3, (0, .225, .300), (0, .290, .360), (0, .275, .420)), [.020, .018, .016, .013, .010, .006, .002], Cream, 6));
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(8, Iron, .004, (.022, 0), (.018, .055), (.023, .068)).Roll(s * -90).Move(s * .112, .120, .100), Lathe(8, Iron, .004, (.022, 0), (.018, .055), (.023, .068)).Roll(s * -90).Move(s * .118, .120, -.070));
    return m;
  }
}
