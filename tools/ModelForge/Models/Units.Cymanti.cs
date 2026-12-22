using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

public static partial class Units {
  /// <summary>The swarm: every insect carries the tool of its trade as a part of its body.</summary>
  private static IEnumerable<Model> Cymanti() {
    yield return Unit("kiton", Kiton());
    yield return Unit("phychi", Phychi());
    yield return Unit("exida", Exida());
    yield return Unit("mantis", Mantis());
    yield return Unit("moth", Moth());
    yield return Unit("larva", Larva());
    yield return Unit("insect_egg", InsectEgg());
    yield return Unit("boomchi", Boomchi());
    yield return Unit("living_island", LivingIsland());
  }

  /// <summary>Bent feeler with a glowing tip.</summary>
  private static Mesh Feeler(double s, double r, Paint tip, params V3[] path) {
    var line = Curve(3, [.. path.Select(p => new V3(p.X * s, p.Y, p.Z))]);
    return Mesh.Of(Tube(line, Taper(line.Length, r, r * .8, r * .55), Ink, 5), Ball(r * 1.9, tip, 7, 5).Move(line[^1]));
  }

  private static Mesh Kiton() {
    // The body hides behind its own shell, raised like a tower shield.
    var m = Mesh.Of(SixLegs(.095, .090, .140, .215, .026, Ink, .085).Move(0, 0, -.060),
      Hull(Ink, .018, (-.100, .110, -.200), (.100, .110, -.200), (-.120, .190, -.080), (.120, .190, -.080), (-.100, .110, .080), (.100, .110, .080), (-.080, .270, .050), (.080, .270, .050), (-.060, .240, -.190), (.060, .240, -.190)));
    for (var i = 0; i < 3; i++) m.Add(Lathe(12, i == 1 ? Tint.Light : Tint, .008, (.135 - (i * .020), 0, Tint.Shade), (.142 - (i * .021), .020), (.100 - (i * .018), .060), (.030, .078)).Scale(1, 1, .78).Tip(-20 - (i * 16)).Move(0, .220 - (i * .012), -.050 - (i * .070)));
    // Head peeping over the edge.
    m.Add(Hull(Ink, .012, (-.066, .420, .020), (.066, .420, .020), (-.076, .476, .030), (.076, .476, .030), (-.050, .520, .040), (.050, .520, .040), (-.054, .420, .100), (.054, .420, .100), (-.044, .488, .124), (.044, .488, .124)), Hull(Ink, .010, (-.050, .250, .000), (.050, .250, .000), (-.046, .440, .020), (.046, .440, .020), (-.046, .260, .070), (.046, .260, .070), (-.044, .440, .080), (.044, .440, .080)));
    m.Add(Eyes(.046, .490, .114, .029, GlowToxic, -20));
    // Its wing cases joined into one big shield: broad shoulders, a pointed foot, a chevron from edge to edge.
    (double R, double H)[] dome = [(0, .102), (.040, .100), (.104, .088), (.168, .060), (.200, .030)];
    V3 On(double x, double y, double lift = 0) {
      var r = Math.Sqrt(Math.Pow(x / .95, 2) + Math.Pow(y / 1.16, 2));
      var k = 1;
      while (k < dome.Length - 1 && dome[k].R < r) k++;
      var t = Math.Clamp((r - dome[k - 1].R) / (dome[k].R - dome[k - 1].R), 0, 1);
      return (x, y, dome[k - 1].H + ((dome[k].H - dome[k - 1].H) * t) + lift);
    }
    var shield = Lathe(22, Tint, .006, (.194, 0, Tint.Shade), (.206, .012, Cream), (.204, .032, Cream), (.192, .036, Tint), (.168, .060), (.104, .088), (.040, .100), (0, .102)).Tip(90).Scale(.95, 1.16, 1);
    shield.Add(Tube([.. Enumerable.Range(0, 9).Select(i => On(0, .212 - (i * .0530), -.002))], [.0085], Ink, 5), Hull(Ink, .004, On(-.030, .190, .014), On(.030, .190, .014), On(0, .112, .010), On(-.030, .190, -.010), On(.030, .190, -.010), On(0, .112, -.010), On(0, .196, .014)));
    foreach (var s in (int[])[-1, 1]) {
      shield.Add(Tube([.. Enumerable.Range(0, 6).Select(i => On(s * (.006 + (i * .036)), -.086 + (i * .030), -.004))], [.030, .030, .029, .028, .026, .022], Cream, 6));
      foreach (var (x, y, r) in ((double, double, double)[])[(.092, .132, .025), (.056, .040, .016), (.066, -.150, .021), (.112, -.092, .014)]) shield.Add(Ball(r, GlowToxic, 9, 5).Scale(1, 1, .45).Move(On(s * x, y)));
      foreach (var a in (double[])[32, 62, 92, 122, 148]) {
        var (sin, cos) = Math.SinCos(a * Math.PI / 180);
        shield.Add(Cone(.021, .068, Cream, 6).Aim((s * sin, cos * 1.05, .25)).Move(s * sin * .184, cos * .222, .010));
      }
      m.Add(Feeler(s, .0100, GlowToxic, (.032, .514, .050), (.074, .604, .040), (.146, .634, .080)), Tube([(s * .070, .250, .040), (s * .120, .225, .070), (s * .100, .215, .112)], [.026, .024, .020], Ink, 7));
    }
    return m.Add(shield.Map(p => (p.X * (p.Y < 0 ? 1 + (p.Y * 1.9) : 1 + (p.Y * .42)), p.Y > 0 ? p.Y * .92 : p.Y, p.Z)).Move(0, .250, .108));
  }

  /// <summary>Membrane wing pointing along +X, veined, with its root at the origin.</summary>
  private static Mesh InsectWing(double length, double width, Paint skin, Paint vein) => Mesh.Of(
    Plate([(0, -.010), (length * .30, -width * .42), (length * .72, -width * .50), (length * .96, -width * .20), (length, width * .12), (length * .80, width * .40), (length * .36, width * .34), (0, .012)], .010, skin, .003),
    Tube([(0, 0, 0), (length * .50, width * .12, 0), (length * .92, width * .06, 0)], [.0085, .007, .003], vein, 4), Tube([(length * .16, 0, 0), (length * .60, -width * .28, 0)], [.006, .003], vein, 4));

  private static Mesh Phychi() {
    var m = Mesh.Of(FlightStand(.420, .150),
      Ball(.066, Ink, 12, 8).Move(0, .450, -.010), Hull(Tint, .010, (-.052, .470, -.050), (.052, .470, -.050), (-.054, .480, .030), (.054, .480, .030), (-.030, .520, -.040), (.030, .520, -.040), (-.028, .518, .020), (.028, .518, .020)),
      // Striped abdomen hanging back, with a sting as long as an arrow.
      Lathe(12, Tint, .004, (.030, 0, Ink), (.060, .030, Tint), (.074, .066, Ink), (.075, .092, Tint), (.066, .130, Ink), (.056, .152, Tint), (.036, .188, Ink), (.012, .214)).Tip(-126).Move(0, .438, -.050), Cone(.0125, .092, GlowToxic, 6).Tip(-130).Move(0, .312, -.222),
      // Big-eyed head.
      Hull(Ink, .014, (-.066, .470, .050), (.066, .470, .050), (-.074, .530, .070), (.074, .530, .070), (-.044, .574, .050), (.044, .574, .050), (-.040, .462, .120), (.040, .462, .120), (-.044, .520, .140), (.044, .520, .140), (0, .490, .150)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.040, GlowToxic, 11, 7).Scale(.72, 1.15, .8).Turn(s * 30).Move(s * .062, .528, .104), Ball(.010, Snow.Edge, 6, 4).Move(s * .072, .552, .134));
      m.Add(Feeler(s, .0075, Lime, (.024, .570, .070), (.060, .640, .080), (.116, .656, .130)));
      m.Add(InsectWing(.300, .130, Paints.Ice, Teal).Scale(s, 1, 1).Roll(s * 30).Turn(s * 24).Tip(-24).Move(s * .034, .505, -.034), InsectWing(.220, .100, Mint, Teal).Scale(s, 1, 1).Roll(s * -2).Turn(s * 32).Tip(-24).Move(s * .036, .485, -.052));
      foreach (var (z, k) in ((double, double)[])[(-.030, .9), (-.064, .7)]) m.Add(Tube([(s * .040, .420, z), (s * .092, .384, z + .010), (s * .072, .384 - (.080 * k), z - .010)], [.011, .009, .003], Ink, 5));
    }
    // It draws the bow with its front legs.
    m.Add(Tube([(.046, .440, .030), (.116, .400, .080), (.176, .424, .158)], [.015, .013, .012], Ink, 6), Ball(.019, Ink, 8, 5).Move(.178, .426, .160), Tube([(-.046, .440, .030), (-.126, .388, .086), (-.100, .420, .156)], [.015, .013, .012], Ink, 6), Ball(.019, Ink, 8, 5).Move(-.100, .422, .158));
    m.Add(Mesh.Of(Bow(.360, Lime, GlowToxic), Cone(.014, .040, Cream, 5).Move(0, .170, -.040), Cone(.014, .040, Cream, 5).Tip(180).Move(0, -.170, -.040)).Turn(62).Roll(-6).Move(.140, .430, .140));
    m.Add(Arrow(GlowToxic).Tip(20).Roll(66).Move(-.040, .396, .134));
    return m;
  }

  private static Mesh Exida() {
    var m = Mesh.Of(SixLegs(.110, .110, .140, .200, .030, Ink, .080),
      Hull(Ink, .020, (-.115, .100, -.190), (.115, .100, -.190), (-.130, .175, -.150), (.130, .175, -.150), (-.120, .180, .110), (.120, .180, .110), (-.095, .090, .140), (.095, .090, .140), (-.080, .235, .080), (.080, .235, .080), (-.080, .235, -.140), (.080, .235, -.140)),
      Hull(Tint, .016, (-.134, .170, -.150), (.134, .170, -.150), (-.138, .175, .040), (.138, .175, .040), (-.080, .265, -.130), (.080, .265, -.130), (-.080, .262, .030), (.080, .262, .030), (0, .290, -.040)),
      // Head low, with nippers.
      Hull(Tint, .014, (-.074, .125, .120), (.074, .125, .120), (-.082, .205, .120), (.082, .205, .120), (-.052, .120, .220), (.052, .120, .220), (-.048, .186, .226), (.048, .186, .226)), Eyes(.050, .186, .214, .023, GlowFire, -24));
    // The tail is the throwing arm of a catapult: rings that get smaller, then a cup with something nasty in it.
    var arm = Curve(4, (0, .215, -.170), (0, .345, -.275), (0, .505, -.275), (0, .615, -.170), (0, .640, -.050));
    var radii = Taper(arm.Length, .066, .058, .048, .038, .030);
    for (var i = 0; i + 1 < arm.Length; i += 2) {
      V3 from = arm[i], to = arm[Math.Min(i + 2, arm.Length - 1)];
      var length = (to - from).Length;
      var paint = i % 4 == 0 ? Tint : Tint.Light;
      m.Add(Lathe(10, paint, .006, (radii[i] * .72, 0, Ink), (radii[i] * 1.06, length * .22, paint), (radii[i], length * .74, Ink), (radii[i] * .70, length * 1.02)).Aim(to - from).Move(from));
      // Spines along the outside of the curve.
      var outside = new V3(0, (to - from).Z, -(to - from).Y).Unit;
      if (i < 13) m.Add(Cone(.014, .046, Cream, 5).Aim(outside).Move(V3.Lerp(from, to, .5) + (outside * radii[i] * .92)));
    }
    m.Add(Lathe(12, Ink, .007, (.030, -.020, Ink), (.066, .016, Tint), (.094, .064, Cream), (.082, .066, Ink), (.050, .034)).Tip(-16).Move(0, .642, -.012), Ball(.074, GlowToxic, 13, 8).Move(0, .708, -.030));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.046, .745, .012, .017), (-.030, .762, .010, .014), (.010, .782, -.036, .015), (-.056, .728, -.020, .012)]) m.Add(Ball(r, Lime, 7, 4).Scale(1, .5, 1).Aim((x, y - .708, z + .030)).Move(x, y, z));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.040, .640, .072, .012), (.032, .604, .078, .008)]) m.Add(Ball(r, GlowToxic, 7, 5).Scale(1, 1.4, 1).Move(x, y, z));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube(Curve(3, (s * .050, .145, .200), (s * .112, .140, .270), (s * .034, .132, .330)), Taper(7, .026, .024, .003), Cream, 7));
      m.Add(Feeler(s, .0085, GlowToxic, (.036, .200, .190), (.080, .280, .230), (.150, .290, .290)));
      m.Add(Cone(.020, .054, Cream, 6).Roll(s * -58).Move(s * .124, .205, -.050));
    }
    return m;
  }

  private static Mesh Mantis() {
    var m = Mesh.Of(
      // Abdomen resting low behind, chest raised.
      Lathe(12, Lime, .007, (.018, 0, Leaf), (.060, .050, Lime), (.084, .130, Leaf), (.086, .150, Lime), (.070, .230, Leaf), (.056, .260, Lime), (.040, .300)).Tip(56).Move(0, .150, -.280),
      Tube(Curve(3, (0, .285, -.040), (0, .345, .010), (0, .440, .030), (0, .500, .040)), Taper(10, .062, .052, .044, .040), Lime, 10),
      Hull(Tint, .010, (-.060, .310, .000), (.060, .310, .000), (-.056, .310, .070), (.056, .310, .070), (-.050, .430, .000), (.050, .430, .000), (-.046, .430, .076), (.046, .430, .076), (0, .370, .098)));
    foreach (var s in (int[])[-1, 1]) {
      // Wings opened to look bigger than it is, in the color of its owner.
      m.Add(Mesh.Of(Plate([(-.016, 0), (.020, 0), (.070, .110), (.078, .230), (.040, .330), (.006, .345), (-.026, .180)], .016, Tint, .006),
        Plate([(.004, .040), (.044, .130), (.050, .225), (.026, .290), (.006, .200)], .024, Tint.Light, .004)).Scale(s, 1, 1).Roll(s * -34).Tip(-34).Move(s * .026, .330, -.040));
      // Walking legs.
      m.Add(Leg((s * .040, .270, -.020), (s * .170, .320, .040), (s * .225, .002, .110), .026, Leaf), Leg((s * .044, .250, -.080), (s * .190, .300, -.120), (s * .250, .002, -.190), .026, Leaf));
      // Raised arms ending in two scythes.
      m.Add(Tube([(s * .036, .415, .050), (s * .136, .372, .120), (s * .206, .470, .140)], [.030, .030, .024], Lime, 8), Ball(.031, Leaf, 9, 6).Move(s * .206, .474, .140));
      var blade = Plate([(-.026, -.016), (.028, -.016), (.066, .070), (.072, .170), (.036, .280), (-.046, .360), (.002, .262), (.018, .170), (.004, .080)], .028, Steel, .010);
      for (var i = 0; i < 4; i++) blade.Add(Cone(.011, .034, Cream, 4).Roll(74 - (i * 8)).Move(.010 + (i is 1 or 2 ? .010 : 0), .070 + (i * .048), 0));
      m.Add(blade.Scale(s, 1, 1).Roll(s * -4).Tip(8).Move(s * .206, .480, .140));
      m.Add(Feeler(s, .0075, Lime, (.020, .580, .050), (.050, .680, .060), (.104, .730, .100)));
    }
    // Triangular head, all eyes.
    m.Add(Hull(Lime, .012, (-.088, .580, .040), (.088, .580, .040), (-.076, .614, .060), (.076, .614, .060), (-.080, .556, .090), (.080, .556, .090), (0, .604, .110), (-.022, .474, .116), (.022, .474, .116), (-.018, .484, .060), (.018, .484, .060)));
    foreach (var s in (int[])[-1, 1]) m.Add(Ball(.044, GlowToxic, 12, 8).Scale(.8, 1.1, .9).Roll(s * -24).Move(s * .080, .588, .084), Ball(.012, Ink, 7, 5).Move(s * .080, .590, .124));
    return m.Add(Hull(Ink, .003, (-.014, .480, .114), (.014, .480, .114), (0, .454, .122), (0, .484, .130)));
  }

  private static Mesh Moth() {
    var m = Mesh.Of(FlightStand(.400, .155),
      // Woolly body.
      Ball(.058, Cream, 12, 8).Scale(1, 1.25, 1).Move(0, .488, -.006),
      Lathe(11, Cream, .004, (.022, 0, Tint), (.044, .034, Cream), (.052, .070, Tint), (.050, .092, Cream), (.040, .130, Tint), (.020, .166)).Tip(168).Move(0, .462, -.020),
      Ball(.062, Cream, 13, 9).Move(0, .580, .026));
    // Fur collar.
    for (var i = 0; i < 14; i++) m.Add(Rock(.028, .042, .021, 9, i + 2, i % 2 == 0 ? Snow : Cream, 0, .08).Tip(i % 2 == 0 ? 112 : 140).Move(0, i % 2 * -.020, .052).Turn((i * 360 / 14.0) + 12.9).Move(0, .528, .004));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.030, Ink, 10, 7).Scale(.8, 1.2, .7).Turn(s * 30).Move(s * .038, .588, .070), Ball(.008, Snow.Edge, 6, 4).Move(s * .042, .606, .090));
      // Feathered antennae.
      m.Add(Tube(Curve(3, (s * .020, .632, .030), (s * .060, .694, .040), (s * .124, .716, .070)), Taper(7, .008, .007, .003), Mud, 5));
      for (var i = 0; i < 4; i++) foreach (var up in (int[])[-1, 1]) m.Add(Block(.007, .040 - (i * .005), .005, Mud.Light, 0).Roll(s * (up < 0 ? 200 : -10)).Move(s * (.050 + (i * .022)), .684 + (i * .010) + (up * .016), .040 + (i * .010)));
      // Wings that look back at you.
      var wing = Mesh.Of(
        Plate([(0, .020), (.090, .150), (.220, .232), (.350, .226), (.372, .150), (.320, .060), (.200, -.010), (0, -.050)], .018, Tint, .006),
        Plate([(.060, .110), (.215, .204), (.330, .204), (.345, .150), (.300, .084), (.200, .030), (.070, .010)], .026, Tint.Light, .004),
        Plate([(0, -.020), (.140, -.020), (.252, -.070), (.262, -.160), (.180, -.232), (.080, -.200), (.016, -.110)], .018, Tint.Shade, .006).Move(0, 0, -.012),
        Lathe(14, Cream, .004, (.062, 0), (.058, .010)).Tip(90).Move(.232, .124, .010), Lathe(14, Ink, .003, (.044, 0), (.042, .010)).Tip(90).Move(.232, .124, .018), Lathe(12, GlowToxic, 0, (.026, 0), (.022, .008), (0, .010)).Tip(90).Move(.232, .124, .027),
        Lathe(12, Cream, .003, (.036, 0), (.033, .008)).Tip(90).Move(.166, -.128, -.006), Lathe(10, Ink, 0, (.022, 0), (0, .007)).Tip(90).Move(.166, -.128, .002));
      foreach (var (x, y) in ((double, double)[])[(.358, .186), (.350, .110), (.300, .046)]) wing.Add(Ball(.013, Cream, 6, 4).Scale(1, 1, .6).Move(x, y, .008));
      m.Add(wing.Scale(s, 1, 1).Turn(s * 16).Tip(-22).Move(s * .036, .500, -.030));
      foreach (var z in (double[])[.020, -.012]) m.Add(Tube([(s * .036, .450, z), (s * .066, .404, z + .030), (s * .046, .372, z + .024)], [.009, .008, .003], Mud, 5));
    }
    return m;
  }

  private static Mesh Larva() {
    // Five fat rings; the front ones rear up to look around.
    (double Y, double Z, double R, double Lean)[] rings = [(.082, -.290, .080, 0), (.110, -.190, .110, 0), (.132, -.066, .134, 0), (.162, .062, .136, -20), (.238, .160, .124, -40)];
    var m = new Mesh();
    foreach (var (y, z, r, lean) in rings) {
      var half = r * .80;
      // Lying on its side a lathe gives clean bands: the middle one belongs to the owner, the belly stays pale.
      m.Add(Lathe(16, Lime, 0, (0, -half), (r * .56, -half * .88), (r * .90, -half * .54), (r * .99, -half * .30, Tint.Shade), (r * 1.05, -half * .24, Tint), (r * 1.05, half * .24, Tint.Light), (r * .99, half * .30, Lime), (r * .90, half * .54), (r * .56, half * .88), (0, half))
        .Repaint((c, _, p) => c.Z > r * .42 ? Lime.Light : p).Tip(90 + lean).Move(0, y, z));
      if (r > .1) m.Add(Cone(r * .18, r * .48, Cream, 6).Tip(lean - 12).Move(0, y + (r * .98 * Math.Cos(lean * Math.PI / 180)), z + (r * .98 * Math.Sin(lean * Math.PI / 180))));
      foreach (var s in (int[])[-1, 1]) {
        m.Add(Ball(r * .14, GlowToxic, 8, 5).Scale(.5, 1, 1).Move(s * r * 1.02, y + (r * .08), z));
        if (r > .1) m.Add(Tube([(s * r * .62, y - (r * .42), z), (s * r * 1.06, y - (r * .56), z + .016), (s * r * 1.10, lean < -30 ? y - (r * .95) : .003, z + .022)], [.024, .020, .007], Ink, 6));
      }
    }
    // Baby face under a dark hood.
    m.Add(Ball(.116, Moss.Light, 16, 11).Repaint((c, _, p) => c.Y > .064 ? Ink : p).Move(0, .336, .222));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.032, Ink, 10, 7).Scale(1, 1.35, .5).Tip(-8).Turn(s * 26).Move(s * .052, .334, .322), Ball(.011, Snow.Edge, 6, 4).Move((s * .052) + .010, .354, .334));
      m.Add(Tube(Curve(3, (s * .042, .272, .304), (s * .076, .254, .356), (s * .018, .240, .384)), Taper(7, .022, .019, .003), Cream, 7));
      m.Add(Feeler(s, .0095, GlowToxic, (.036, .430, .214), (.070, .510, .220), (.124, .526, .270)));
    }
    return m;
  }

  private static Mesh InsectEgg() {
    // The clutch sits in a puddle of glowing slime.
    var m = Mesh.Of(Stand(.235), Slab([.. Enumerable.Range(0, 20).Select(i => {
      var a = i * Math.Tau / 20;
      var r = .186 + (.022 * Math.Sin(a * 3)) + (.014 * Math.Sin((a * 5) + 1));
      return (Math.Sin(a) * r, Math.Cos(a) * r);
    })], .020, GlowToxic, .006).Lift(.038));
    foreach (var (x, z, r, h, tilt, spin) in ((double, double, double, double, double, double)[])[
      (0, -.014, .112, .320, 0, 0), (-.112, .062, .084, .222, 20, -58), (.114, .046, .088, .232, 20, 66), (.036, -.130, .080, .226, 18, 168), (-.090, -.094, .076, .204, 20, -138)]) {
      // Pale shells blotched with the paint of the owner.
      var shell = Lathe(16, Cream, 0, (r * .40, 0), (r * .86, h * .16), (r, h * .40), (r * .86, h * .66), (r * .50, h * .90), (0, h));
      var turns = spin == 0 ? (int[])[70, -70, 125, -125, 180] : [0, 62, -62, 130, -130];
      for (var i = 0; i < turns.Length; i++) {
        double e = i % 2 == 0 ? .62 : .34, girth = e > .5 ? .895 : .975, size = r * (i % 2 == 0 ? .34 : .27);
        shell.Add(Ball(size, Tint, 9, 5).Scale(1, 1.15, .26).Tip(e > .5 ? -26 : 4).Move(0, h * e, r * girth).Turn(turns[i]));
      }
      shell.Add(Ball(r * .30, Tint, 9, 5).Scale(1, .26, 1).Move(r * .12, h * .955, -r * .14));
      m.Add(shell.Tip(tilt).Turn(spin).Move(x, .050, z));
    }
    // The biggest one is already looking out.
    m.Add(Plate([(-.062, -.034), (-.030, -.026), (-.006, -.044), (.024, -.024), (.060, -.036), (.066, .016), (.036, .010), (.020, .040), (-.010, .018), (-.034, .038), (-.066, .012)], .030, Ink, .004).Tip(-8).Move(0, .218, .086));
    foreach (var s in (int[])[-1, 1]) m.Add(Ball(.019, GlowToxic, 9, 6).Scale(1, 1.35, .5).Roll(s * 12).Move(s * .027, .214, .104), Ball(.006, Ink, 5, 4).Move(s * .026, .214, .114));
    // Bubbles in the slime.
    foreach (var (x, z, r) in ((double, double, double)[])[(.030, .180, .020), (-.010, .194, .012), (.190, -.050, .017), (-.186, -.020, .015), (.150, .130, .012)]) m.Add(Ball(r, Lime, 8, 5).Scale(1, .8, 1).Move(x, .058, z));
    return m;
  }

  private static Mesh Boomchi() {
    const double Y = .225;
    var m = Mesh.Of(Ball(.160, GlowLava, 16, 11).Move(0, Y, -.010), Ball(.120, GlowFire, 12, 8).Move(0, Y + .058, -.010));
    foreach (var s in (int[])[-1, 1]) {
      // The shell is coming apart at the seam.
      var half = Ball(.188, Tint, 18, 12);
      half.Polys.RemoveAll(p => p.Center.X < .010 || p.Center.Z > .108 || p.Center.Y < -.100);
      var inside = half.Copy().Scale(.90).Flip().Repaint(Tint.Shade);
      m.Add(Mesh.Of(half, inside).Scale(s, 1, 1).Roll(s * -13).Move(s * .030, Y + .004, -.022));
      foreach (var (a, e, r) in ((double, double, double)[])[(62, 40, .034), (104, 12, .030), (140, 46, .028), (70, -4, .022)]) {
        var (sa, ca) = Math.SinCos(a * Math.PI / 180);
        var (se, ce) = Math.SinCos(e * Math.PI / 180);
        m.Add(Ball(r, Ink, 9, 5).Scale(1, .35, 1).Aim((sa * ce, se, ca * ce)).Move(sa * ce * .187, se * .187, ca * ce * .187).Scale(s, 1, 1).Roll(s * -13).Move(s * .030, Y + .004, -.022));
      }
      // Big worried eyes and webbed feet.
      m.Add(Ball(.043, Snow, 12, 8).Move(s * .052, Y + .034, .142), Ball(.020, Ink, 9, 6).Scale(1, 1.2, .6).Move(s * .048, Y + .030, .180), Block(.056, .013, .016, Ink, .003).Roll(s * 24).Move(s * .058, Y + .090, .162));
      foreach (var z in (double[])[-.090, .060]) m.Add(Tube([(s * .080, .110, z), (s * .130, .080, z + .010), (s * .126, .030, z + .014)], [.022, .019, .016], Ink, 7), Hull(Mint, .005, (s * .100, .002, z - .014), (s * .150, .002, z - .014), (s * .080, .002, z + .062), (s * .180, .002, z + .058), (s * .130, .002, z + .082), (s * .112, .026, z + .004), (s * .142, .026, z + .004)));
    }
    // Clenched teeth: it knows what is coming.
    m.Add(Hull(Ink, .006, (-.046, Y - .060, .118), (.046, Y - .060, .118), (-.050, Y - .024, .124), (.050, Y - .024, .124), (-.038, Y - .066, .142), (.038, Y - .066, .142), (-.044, Y - .022, .154), (.044, Y - .022, .154), (0, Y - .070, .150), (0, Y - .020, .160)));
    for (var i = -1; i <= 1; i++) m.Add(Block(.022, .024, .012, Cream, .003).Tip(14).Move(i * .026, Y - .044, .152 - (Math.Abs(i) * .004)));
    // The feeler is a burning fuse.
    m.Add(Lathe(9, Iron, .005, (.034, 0), (.034, .034)).Move(0, Y + .172, -.004), Tube(Curve(3, (0, Y + .200, -.004), (.012, Y + .268, .000), (.066, Y + .300, .010), (.112, Y + .270, .030)), [.0115], Birch, 6));
    return m.Add(Plate(Star(7, .062, .028), .024, GlowFire, .005).Turn(20).Move(.120, Y + .272, .034), Plate(Star(5, .034, .016), .034, GlowPearl, .004).Turn(20).Move(.120, Y + .272, .034), Ball(.010, GlowLava, 6, 4).Move(.176, Y + .322, .040), Ball(.008, GlowFire, 6, 4).Move(.094, Y + .346, .040));
  }

  private static Mesh LivingIsland() {
    var m = Mesh.Of(
      // Shell: painted plates on the side, a meadow on top.
      Lathe(12, Tint, .014, (.250, -.004, Olive.Shade), (.330, .040, Tint), (.318, .104, Tint.Light), (.276, .168, Sand), (.232, .206, Leaf), (.170, .240, Leaf.Light), (.080, .262, Leaf), (0, .266)).Smooth(false).Scale(.96, 1, 1.16).Move(0, 0, -.030));
    for (var i = 0; i < 12; i++) m.Add(Hull(Cream, .005, (-.018, .058, 0), (.018, .058, 0), (-.012, .098, -.006), (.012, .098, -.006), (0, .078, .036), (0, .070, -.02)).Move(0, 0, .328).Turn((i * 30) + 15).Scale(.96, 1, 1.16).Move(0, 0, -.030));
    // Head, wrinkled neck, flippers.
    m.Add(Tube(Curve(3, (0, .050, .270), (0, .090, .360), (0, .150, .420)), Taper(7, .098, .080, .072), Olive, 10), Hull(Olive, .020, (-.080, .120, .380), (.080, .120, .380), (-.090, .200, .370), (.090, .200, .370), (-.056, .244, .390), (.056, .244, .390), (-.060, .110, .500), (.060, .110, .500), (-.054, .180, .520), (.054, .180, .520), (0, .140, .540)),
      Hull(Olive.Shade, .008, (-.064, .108, .400), (.064, .108, .400), (-.050, .094, .490), (.050, .094, .490), (-.066, .124, .400), (.066, .124, .400), (-.052, .116, .512), (.052, .116, .512)), Eyes(.066, .196, .468, .024, GlowToxic, -20));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(Olive, .010, (s * .060, .236, .400), (s * .100, .222, .400), (s * .066, .222, .470), (s * .098, .206, .470), (s * .080, .246, .430)));
      foreach (var (z, a, k) in ((double, double, double)[])[(.190, 26, 1), (-.250, -34, .78)]) m.Add(Plate([(0, -.046), (.090, -.058), (.190, -.020), (.244, .056), (.160, .070), (.070, .056), (0, .040)], .034, Olive, .010).Scale(s * k, k, k).Tip(70).Turn(s * -a).Move(s * .250, .012, z));
    }
    m.Add(Tube([(0, .030, -.370), (0, .020, -.460)], [.040, .006], Olive, 7));
    // The island: one big tree, toadstools, stones and the flag of whoever feeds it.
    m.Add(Tube(Curve(3, (-.030, .240, -.070), (-.052, .340, -.084), (-.020, .450, -.070), (-.034, .540, -.066)), Taper(10, .040, .030, .026, .024), Walnut, 8));
    foreach (var (x, y, z, r, seed) in ((double, double, double, double, int)[])[(-.034, .610, -.066, .130, 3), (.066, .560, -.030, .092, 8), (-.130, .556, -.050, .086, 12), (-.020, .548, -.166, .088, 5)]) m.Add(Rock(r, r * .78, r, 18, seed, seed % 2 == 0 ? Pine : Jungle, .007, .10).Soften().Move(x, y, z));
    m.Add(Toadstool(.066, .130, Magenta, Cream, 4).Move(.130, .188, .090), Toadstool(.040, .080, Magenta, Cream, 9).Move(.196, .150, .030), Toadstool(.034, .066, Plum, GlowToxic, 6, 4).Move(-.150, .172, .120));
    m.Add(Rock(.056, .044, .050, 14, 5, Stone, .006).Move(-.170, .176, .030), Rock(.036, .030, .036, 12, 9, Stone, .005).Move(-.120, .216, .080), Flag(.300, .150, .095).Move(.120, .200, -.170));
    foreach (var (a, r) in ((double, double)[])[(20, .20), (70, .16), (140, .19), (250, .20), (310, .15)]) m.Add(Frond(.060, .022, Lime, 260, .008).Turn(a * 3).Move(Math.Sin(a * Math.PI / 180) * r, .222 - ((r - .15) * .5), (Math.Cos(a * Math.PI / 180) * r) - .030));
    return m;
  }
}
