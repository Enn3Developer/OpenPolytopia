using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

public static partial class Units {
  private static IEnumerable<Model> Special() {
    // Polaris
    yield return Unit("mooni", Mooni());
    yield return Unit("ice_archer", IceArcher(), _neck);
    yield return Unit("battle_sled", BattleSled(), (0, .420, -.115), .86);
    yield return Unit("ice_fortress", IceFortress());
    yield return Unit("gaami", Gaami());
    // Aquarion
    yield return Unit("amphibian", Amphibian());
    yield return Unit("tridention", Tridention(), (0, .535, -.050), .86);
    yield return Unit("crab", Crab());
    // Cymanti
    yield return Unit("shaman", Shaman(), (0, .392, 0));
    yield return Unit("hexapod", Hexapod());
    yield return Unit("raychi", Raychi());
    yield return Unit("doomux", Doomux());
    yield return Unit("centipede", Centipede());
    yield return Unit("segment", Segment());
    yield return Unit("link", Link());
    yield return Unit("tail", Tail());
  }

  private static Mesh IceStand(double r = .215) => Lathe(20, Tint, .009, (r, 0, Tint), (r, .042, Ice));

  private static Mesh Eyes(double x, double y, double z, double r, Paint paint, double tilt = -14) {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) m.Add(Ball(r, paint, 9, 6).Scale(1, 1.4, .5).Tip(tilt).Turn(s * 18).Move(s * x, y, z));
    return m;
  }

  // Polaris -----------------------------------------------------------------------------------------------

  private static Mesh Mooni() {
    var m = Mesh.Of(IceStand(.19),
      Lathe(12, Snow, .006, (.080, .04, Ice), (.112, .075, Snow), (.118, .145), (.092, .235), (.050, .268)),
      Ball(.124, SkinFrost, 16, 10).Move(0, .365, 0), Eyes(.046, .372, .116, .020, Ink),
      Torus(.076, .024, Tint, 14, 6).Scale(1, .9, 1).Lift(.268),
      Plate([(0, 0), (.034, .004), (.048, -.13), (.006, -.12)], .016, Tint, .005).Turn(-24).Move(.050, .272, .060).Wind(p => Math.Clamp((.27 - p.Y) * 6, 0, 1)));
    // A crescent moon balanced on the head.
    static (double, double) Arc(double r, double degrees, double shift) => ((Math.Cos(degrees * Math.PI / 180) * r) + shift, Math.Sin(degrees * Math.PI / 180) * r);
    var moon = Enumerable.Range(0, 13).Select(i => Arc(.108, 54 + (i * 21), 0)).Concat(Enumerable.Range(1, 10).Select(i => Arc(.0885, 279.8 - (i * 18.15), .0486)));
    m.Add(Plate([.. moon], .044, GlowPearl, .009).Roll(-24).Tip(-12).Move(.012, .585, -.024));
    m.Add(Lathe(12, Snow, .005, (.075, 0), (.052, .030), (0, .040)).Tip(-10).Move(0, .470, -.018));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Arm((s * .085, .215, 0), (s * .170, .235, .060), Snow, .028), Ball(.012, Rose, 6, 4).Scale(1, .8, .3).Turn(s * 40).Move(s * .078, .345, .092));
    }
    m.Add(Crystal(.026, .11, GlowFrost).Move(-.176, .250, .066));
    return m;
  }

  private static Mesh IceArcher() => Mesh.Of(
    IceStand(), Torso(Tint, Mud, 1.02),
    Torus(.128, .024, Snow, 14, 6).Whittle(.004, 4).Lift(.075), Torus(.074, .024, Snow, 12, 6).Whittle(.003, 5).Lift(.372),
    Arm((-.105, .330, 0), (-.150, .215, .105), Tint.Shade), Arm((.105, .330, 0), (.200, .275, .125), Tint.Shade),
    Bow(.48, Sky, GlowFrost).Turn(72).Move(.190, .275, .118),
    Crystal(.024, .075, GlowFrost, 5).Move(.190, .500, .110), Crystal(.024, .075, GlowFrost, 5).Tip(180).Move(.190, .052, .110),
    Arrow(GlowFrost).Tip(62).Turn(-18).Move(-.148, .215, .060),
    Quiver(GlowFrost).Roll(-22).Tip(-10).Move(-.030, .200, -.128));

  private static Mesh BattleSled() {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube(Curve(4, (s * .120, .022, -.270), (s * .120, .018, .0), (s * .120, .022, .190), (s * .112, .085, .285), (s * .104, .170, .265)), [.017], Birch, 7));
      foreach (var z in (double[])[-.17, -.02, .13]) m.Add(Tube((s * .118, .022, z), (s * .100, .120, z), .013, Oak, 6));
      m.Add(Hull(Tint, .010, (s * .112, .125, -.235), (s * .112, .125, .150), (s * .136, .125, -.235), (s * .136, .125, .150), (s * .128, .225, -.250), (s * .150, .225, -.250), (s * .122, .175, .150), (s * .140, .175, .150)));
    }
    for (var i = 0; i < 4; i++) m.Add(Box(.052, .024, .43, i % 2 == 0 ? Oak : Birch, .006).Move(-.081 + (i * .054), .112, -.030));
    // Prow shield with a fur edge and an ice ram.
    m.Add(Hull(Tint, .012, (-.112, .110, .165), (.112, .110, .165), (-.128, .255, .205), (.128, .255, .205), (-.105, .110, .195), (.105, .110, .195), (-.118, .250, .232), (.118, .250, .232)));
    m.Add(Tube((-.130, .262, .220), (.130, .262, .220), .024, Snow, 7).Whittle(.004, 6), Plate(Star(6, .046, .016), .014, Cream, .004).Tip(-14).Move(0, .185, .224));
    foreach (var x in (double[])[-.065, 0, .065]) m.Add(Crystal(.024, x == 0 ? .17 : .12, GlowFrost, 5).Tip(78).Move(x, .105, .200));
    m.Add(Torso(Tint, Mud).Lift(-.04).Scale(.82).Move(0, .130, -.115), Torus(.062, .020, Snow, 12, 6).Whittle(.003, 5).Move(0, .418, -.115));
    m.Add(Arm((-.088, .375, -.11), (-.168, .320, -.015), Tint.Shade, .031), Arm((.088, .375, -.11), (.100, .300, -.005), Tint.Shade, .031));
    m.Add(Spear(.66, .28, GlowFrost).Tip(22).Roll(4).Move(-.170, .320, -.010), Rock(.090, .030, .060, 16, 3, Snow).Move(0, .140, -.215));
    return m;
  }

  private static Mesh IceFortress() {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(3, (s * .185, .026, -.285), (s * .185, .022, .180), (s * .178, .110, .300)), [.024], Birch, 7), Block(.034, .070, .40, Oak, .008).Move(s * .172, .072, -.030));
    m.Add(Box(.42, .055, .44, Walnut, .012).Move(0, .098, -.030));
    m.Add(Lathe(8, Ice, .014, (.200, .150), (.172, .420), (.198, .455, Snow), (.206, .505, Ice)).Smooth(false).Move(0, 0, -.030));
    for (var i = 0; i < 8; i++) {
      var (sin, cos) = Math.SinCos((i + .5) * Math.Tau / 8);
      m.Add(Box(.070, .070, .046, Snow, .010).Turn((i + .5) * 45).Move(sin * .180, .500, (cos * .180) - .030));
    }
    // Gate, windows, banners.
    m.Add(Plate([(-.050, 0), (.050, 0), (.050, .10), (0, .15), (-.050, .10)], .020, Ink, .005).Tip(-6).Move(0, .165, .148));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Plate([(-.034, .150), (.034, .150), (.034, .022), (0, -.010), (-.034, .022)], .014, Tint, .005).Tip(-6).Turn(s * 45).Move(s * .134, .262, .104));
      m.Add(Box(.030, .060, .012, GlowFrost, .003).Tip(-6).Turn(s * 90).Move(s * .184, .300, -.030));
    }
    // Ballista with a frost bolt.
    m.Add(Lathe(10, Walnut, .005, (.060, 0), (.050, .060)).Move(0, .505, -.030), Block(.036, .030, .30, Oak, .006).Tip(-12).Move(0, .590, .000));
    m.Add(Tube(Curve(4, (-.165, .600, -.030), (-.085, .612, .060), (0, .615, .082), (.085, .612, .060), (.165, .600, -.030)), [.012, .014, .015, .016, .017, .018, .018, .018, .018, .018, .018, .018, .017, .016, .015, .014, .012], Birch, 6));
    m.Add(Tube((-.165, .600, -.030), (0, .595, -.105), .004, Cream, 4), Tube((.165, .600, -.030), (0, .595, -.105), .004, Cream, 4), Crystal(.026, .30, GlowFrost, 5).Tip(78).Move(0, .590, -.100));
    m.Add(Flag(.34, .15, .095).Move(-.120, .520, -.150));
    foreach (var (x, z, h, t) in ((double, double, double, double)[])[(-.170, .120, .16, 14), (.185, .090, .13, -18), (.170, -.190, .15, -16)]) m.Add(Crystal(.036, h, Sky, 5).Roll(t).Move(x, .140, z));
    return m;
  }

  private static Mesh Gaami() {
    var m = Mesh.Of(IceStand(.31));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Rock(.088, .105, .095, 18, 20 + s, Sky, .010, .08, -.09).Move(s * .112, .135, .010));
      m.Add(Rock(.130, .118, .120, 22, 30 + s, Snow, .010).Move(s * .215, .520, 0));
      m.Add(Rock(.074, .100, .074, 18, 34 + s, Ice, .009).Roll(s * 14).Move(s * .278, .385, .040));
      m.Add(Rock(.104, .112, .108, 20, 37 + s, Sky, .010).Move(s * .295, .250, .105));
      foreach (var (x, y, z, h, t) in ((double, double, double, double, double)[])[(.215, .600, -.01, .16, -14), (.275, .575, -.03, .12, -34), (.180, .590, -.07, .13, -6)]) m.Add(Crystal(.034, h, GlowFrost, 5).Roll(s * t).Move(s * x, y, z));
    }
    m.Add(Rock(.190, .170, .145, 26, 41, Ice, .012).Move(0, .285, 0), Rock(.225, .175, .165, 28, 43, Ice, .012).Move(0, .455, 0));
    // Frozen heart and a loincloth in player colors.
    m.Add(Rock(.058, .070, .040, 16, 5, GlowFrost, .004).Move(0, .455, .150), Torus(.170, .026, Tint, 16, 6).Scale(1, 1, .82).Lift(.255));
    m.Add(Hull(Tint, .009, (-.075, .270, .125), (.075, .270, .125), (-.075, .270, .148), (.075, .270, .148), (-.060, .085, .150), (.060, .085, .150), (-.060, .085, .172), (.060, .085, .172), (0, .055, .165)));
    m.Add(Rock(.110, .098, .105, 22, 52, Sky, .009).Move(0, .640, .045), Hull(Snow, .008, (-.100, .690, .115), (.100, .690, .115), (-.092, .662, .135), (.092, .662, .135), (0, .672, .160), (-.09, .70, .06), (.09, .70, .06)));
    m.Add(Eyes(.040, .642, .142, .017, GlowFrost), Rock(.075, .052, .050, 16, 61, Snow, .006).Move(0, .572, .115));
    for (var i = 0; i < 5; i++) m.Add(Crystal(.027, i == 2 ? .175 : i % 2 == 1 ? .14 : .10, GlowFrost, 5).Tip(-10).Roll((i - 2) * -20).Move((i - 2) * .042, .705, .010));
    return m;
  }

  // Aquarion --------------------------------------------------------------------------------------------------

  private static Mesh Amphibian() {
    var m = Mesh.Of(Stand(.22),
      Lathe(14, SkinTide, .006, (.105, .05, SkinTide), (.146, .125), (.140, .215), (.108, .290), (.06, .325)).Scale(1, 1, .95),
      Hull(Cream, .012, (-.075, .270, .085), (.075, .270, .085), (-.098, .140, .110), (.098, .140, .110), (-.06, .075, .105), (.06, .075, .105), (0, .16, .150), (0, .24, .125)),
      // Wide frog head.
      Hull(SkinTide, .020, (-.150, .345, .030), (.150, .345, .030), (-.125, .345, .135), (.125, .345, .135), (-.095, .440, .050), (.095, .440, .050), (-.110, .400, -.075), (.110, .400, -.075), (0, .355, .170), (-.09, .300, .02), (.09, .300, .02), (0, .310, .120)),
      Hull(Cream, .008, (-.122, .342, .128), (.122, .342, .128), (0, .350, .172), (-.09, .312, .09), (.09, .312, .09), (0, .312, .135)),
      Block(.215, .009, .020, Ink, .002).Move(0, .350, .148));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.044, SkinTide, 10, 7).Move(s * .078, .442, .060), Ball(.036, Cream, 10, 7).Move(s * .082, .452, .078), Ball(.019, Ink, 8, 5).Scale(1, 1.3, .6).Move(s * .084, .460, .108));
      m.Add(Hull(SkinTide, .008, (s * .055, .044, .02), (s * .145, .044, .02), (s * .050, .044, .165), (s * .105, .044, .190), (s * .170, .044, .150), (s * .075, .085, .04), (s * .130, .085, .04)));
      m.Add(Arm((s * .125, .255, .01), (s * .190, .200, .105), SkinTide, .031), Dome(.052, Tint, 10, 3).Roll(s * -58).Move(s * .118, .268, .005));
      m.Add(Tube(Curve(3, (s * .110, .295, .030), (s * .060, .225, .125), (0, .150, .150)), [.014], Tint, 6));
      m.Add(Ball(.011, Mint, 6, 4).Move(s * .10, .425, -.02), Ball(.014, Mint, 6, 4).Move(s * .045, .435, -.045));
    }
    m.Add(Torus(.138, .016, Tint, 16, 6).Scale(1, 1, .96).Lift(.150), Plate(Star(5, .030, .014), .014, Gold, .004).Move(0, .152, .152));
    m.Add(Trident(.66, .26).Tip(-3).Roll(6).Move(-.194, .200, .110));
    return m;
  }

  private static Mesh Trident(double length, double grip) {
    var m = Mesh.Of(Peg(.0125, length, Teal, 0, 7).Lift(-grip), Block(.112, .020, .026, Gold, .006).Lift(length - grip));
    foreach (var x in (double[])[-.048, 0, .048]) m.Add(Plate([(-.011, 0), (.011, 0), (.011, .055), (.019, .062), (0, x == 0 ? .135 : .108), (-.019, .062), (-.011, .055)], .020, Gold, .006).Move(x, length - grip + .004, 0));
    return m;
  }

  private static Mesh Tridention() {
    // A seahorse carved from one curl of wood.
    var m = Mesh.Of(Stand(.225),
      Tube(Curve(4, (0, .080, .035), (0, .062, .095), (0, .115, .135), (0, .165, .080), (0, .160, -.010), (0, .240, -.030), (0, .345, .035), (0, .430, .090)),
        [.016, .020, .024, .028, .032, .037, .042, .047, .052, .060, .068, .074, .080, .085, .088, .090, .091, .090, .088, .085, .080, .073, .066, .060, .056, .053, .051, .050, .050], Coral, 11));
    m.Add(Hull(Coral, .012, (-.048, .480, .070), (.048, .480, .070), (-.050, .400, .065), (.050, .400, .065), (-.038, .470, .150), (.038, .470, .150), (-.030, .395, .160), (.030, .395, .160)));
    m.Add(Hull(Coral, .009, (-.022, .440, .150), (.022, .440, .150), (-.022, .402, .150), (.022, .402, .150), (-.024, .420, .265), (.024, .420, .265), (-.024, .376, .262), (.024, .376, .262)));
    for (var i = 0; i < 4; i++) m.Add(Hull(Gold, .005, (-.010, .475 - (i * .058), .055 - (i * .018)), (.010, .475 - (i * .058), .055 - (i * .018)), (-.010, .425 - (i * .058), .045 - (i * .020)), (.010, .425 - (i * .058), .045 - (i * .020)), (0, .480 - (i * .062), .005 - (i * .022))));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.017, Ink, 8, 5).Move(s * .046, .448, .118));
      m.Add(Plate([(0, 0), (.070, .035), (.120, .010), (.095, -.030), (.115, -.070), (.050, -.050)], .014, Gold, .005).Scale(s, 1, 1).Turn(s * 32).Move(s * .078, .245, -.030));
      m.Add(Tube([(s * .035, .300, -.050), (s * .092, .275, .010), (s * .100, .185, .010)], [.036, .034, .026], Tint.Shade, 8));
    }
    m.Add(Lathe(12, Tint, .006, (.078, 0, Gold), (.080, .028, Tint), (.088, .130), (.066, .190), (.042, .214)).Move(0, .305, -.050), Torus(.056, .012, Gold, 12, 5).Move(0, .512, -.050));
    m.Add(Arm((-.078, .465, -.045), (-.168, .400, .045), Tint.Shade, .030), Arm((.078, .465, -.045), (.075, .400, .055), Tint.Shade, .030));
    m.Add(Trident(.62, .28).Tip(8).Roll(7).Move(-.171, .400, .050));
    return m;
  }

  private static Mesh Leg(V3 hip, V3 knee, V3 foot, double r, Paint paint) => Tube([hip, knee, foot], [r, r * .92, .004], paint, 7);

  private static Mesh Crab() {
    var m = Mesh.Of(
      Lathe(14, Tint, .012, (.185, .130, Coral), (.285, .185, Tint), (.292, .222), (.250, .305), (.150, .368), (0, .392)).Scale(1, 1, .82),
      Lathe(14, Cream, .008, (.120, .095), (.250, .150), (.262, .180)).Scale(1, 1, .80));
    // Painted ridges on the shell.
    foreach (var (x, z, h) in ((double, double, double)[])[(0, -.045, .070), (-.105, -.030, .055), (.105, -.030, .055), (-.055, -.130, .050), (.055, -.130, .050)]) m.Add(Cone(.030, h, Cream, 7).Tip(z * 90).Roll(x * -160).Move(x, .378 - (Math.Abs(x) * .42) - (Math.Abs(z) * .20), z));
    foreach (var s in (int[])[-1, 1]) {
      for (var i = 0; i < 3; i++) {
        var z = -.150 + (i * .095);
        m.Add(Leg((s * .215, .175, z), (s * (.350 + (i * .008)), .235, z - .020 + (i * .012)), (s * (.415 + (i * .010)), .002, z - .045 + (i * .030)), .030, Coral));
      }
      // Claws held high.
      m.Add(Tube(Curve(3, (s * .205, .195, .130), (s * .305, .215, .215), (s * .290, .300, .285)), [.042, .044, .046, .048, .048, .046, .044], Coral, 8));
      var claw = Mesh.Of(
        Hull(Coral, .014, (-.070, 0, -.045), (.070, 0, -.045), (-.070, 0, .045), (.070, 0, .045), (-.105, .110, -.040), (-.105, .110, .040), (.060, .100, -.036), (.060, .100, .036), (-.045, .245, 0), (-.095, .180, -.022), (-.095, .180, .022)),
        Hull(Coral, .010, (.020, .070, -.032), (.085, .070, -.032), (.020, .070, .032), (.085, .070, .032), (.105, .135, -.022), (.105, .135, .022), (.050, .225, 0)),
        Hull(Cream, .003, (-.040, .130, -.022), (-.040, .130, .022), (-.028, .200, 0), (-.012, .150, 0)));
      m.Add(claw.Scale(s * 1.28, 1.28, 1.28).Tip(14).Roll(s * -10).Move(s * .300, .300, .275));
      m.Add(Tube([(s * .055, .270, .195), (s * .070, .385, .225)], [.017, .015], Coral, 7), Ball(.034, Snow, 10, 7).Move(s * .071, .405, .228), Ball(.019, Ink, 8, 5).Scale(1, 1.2, .7).Move(s * .073, .413, .254));
    }
    m.Add(Block(.100, .012, .020, Ink, .003).Move(0, .195, .232));
    foreach (var (x, z, r) in ((double, double, double)[])[(-.150, .070, .032), (.155, .060, .028), (-.075, .125, .020), (.085, .120, .024), (.02, .055, .018)]) m.Add(Ball(r, Cream, 9, 5).Scale(1, .4, 1).Aim((x * 1.3, .75, z * 1.6)).Move(x, .392 - ((x * x) + (z * z * 1.4)) * 1.72, z));
    return m;
  }

  // Cymanti ------------------------------------------------------------------------------------------------------

  private static Mesh Shaman() {
    var m = Mesh.Of(Stand(),
      Lathe(10, Moss, .007, (.150, .04, Olive), (.146, .075, Moss), (.108, .210, Tint), (.108, .245, Moss), (.106, .300), (.080, .364), (.05, .392)).Smooth(false),
      Hull(Tint, .006, (-.044, .240, .092), (.044, .240, .092), (-.044, .240, .070), (.044, .240, .070), (-.052, .070, .150), (.052, .070, .150), (-.052, .070, .125), (.052, .070, .125)));
    // Leaf mantle.
    for (var i = 0; i < 9; i++) m.Add(Hull(i % 2 == 0 ? Olive : Moss, .005, (-.036, .058, 0), (.036, .058, 0), (0, -.060, .046), (-.026, .02, .030), (.026, .02, .030), (0, .05, .022)).Move(0, .315, .072).Turn(i * 40));
    m.Add(Arm((-.105, .322, 0), (-.186, .250, .095), Olive), Arm((.105, .322, 0), (.182, .262, .110), Olive));
    // Gnarled staff growing a toadstool.
    m.Add(Tube(Curve(3, (-.200, .045, .110), (-.182, .250, .098), (-.205, .460, .092), (-.190, .600, .100)), [.017, .016, .015, .015, .016, .016, .015, .014, .014, .013], Walnut, 6));
    m.Add(Toadstool(.072, .105, Magenta, Cream, 4).Move(-.190, .585, .100), Ball(.020, GlowToxic, 8, 5).Move(-.236, .545, .110), Ball(.015, GlowToxic, 8, 5).Move(-.150, .520, .112));
    m.Add(Rock(.040, .040, .040, 18, 5, GlowToxic, .004).Move(.190, .345, .120));
    foreach (var (x, y, z) in ((double, double, double)[])[(.240, .400, .100), (.150, .420, .135), (.215, .455, .130)]) m.Add(Ball(.011, GlowToxic, 6, 4).Move(x, y, z));
    return m;
  }

  /// <summary>Six bent legs around a body of the given half size.</summary>
  private static Mesh SixLegs(double x, double z, double y, double span, double r, Paint paint, double lift = .10) {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) {
      for (var i = 0; i < 3; i++) {
        var k = i - 1;
        m.Add(Leg((s * x, y, k * z), (s * (x + (span * .52)), y + lift, k * z * 1.55), (s * (x + span), .002, k * z * 2.15), r, paint));
      }
    }
    return m;
  }

  private static Mesh Hexapod() {
    var m = Mesh.Of(SixLegs(.055, .085, .165, .235, .020, Ink, .105),
      // Abdomen, thorax, head.
      Lathe(12, Tint, .006, (.020, -.185), (.082, -.120, Tint), (.108, -.020, Ink), (.106, .012, Tint), (.078, .085), (.034, .125)).Tip(68).Move(0, .245, -.140),
      Ball(.076, Ink, 12, 8).Move(0, .200, .035), Hull(Tint, .010, (-.055, .235, -.010), (.055, .235, -.010), (-.050, .235, .085), (.050, .235, .085), (0, .305, .030), (-.03, .280, .070), (.03, .280, .070)),
      Hull(Tint, .014, (-.060, .215, .105), (.060, .215, .105), (-.074, .260, .130), (.074, .260, .130), (-.045, .305, .120), (.045, .305, .120), (-.034, .190, .205), (.034, .190, .205), (-.040, .255, .215), (.040, .255, .215)));
    m.Add(Eyes(.050, .262, .205, .024, GlowToxic, -20));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube(Curve(3, (s * .030, .300, .160), (s * .065, .385, .190), (s * .110, .400, .270)), [.0085, .008, .008, .007, .006, .005, .004], Ink, 5));
      m.Add(Hull(Cream, .003, (s * .012, .200, .200), (s * .036, .205, .200), (s * .024, .188, .205), (s * .014, .180, .262)));
      m.Add(Plate([(0, 0), (.060, -.02), (.110, -.13), (.070, -.200), (.012, -.12)], .010, Mint, .003).Scale(s, 1, 1).Tip(74).Turn(s * 10).Move(s * .012, .315, .020));
    }
    return m;
  }

  private static Mesh Raychi() {
    var m = Mesh.Of(
      Hull(Tint, .016, (0, .115, .270), (-.060, .150, .215), (.060, .150, .215), (-.345, .135, -.030), (.345, .135, -.030), (-.330, .110, -.055), (.330, .110, -.055), (0, .235, .040), (-.045, .215, -.120), (.045, .215, -.120), (0, .120, -.230), (0, .070, .040), (-.05, .085, .200), (.05, .085, .200)),
      Tube(Curve(4, (0, .140, -.200), (0, .150, -.330), (.030, .195, -.420)), [.030, .026, .022, .018, .014, .011, .008, .005, .002], Ink, 7),
      Hull(GlowToxic, .004, (.030, .175, -.415), (.030, .245, -.445), (.010, .205, -.470), (.050, .205, -.470), (.030, .200, -.400)),
      Hull(Ink, .010, (-.060, .175, .190), (.060, .175, .190), (-.030, .235, .060), (.030, .235, .060), (-.028, .215, -.140), (.028, .215, -.140), (0, .252, .020), (0, .140, .255)));
    m.Add(Eyes(.066, .182, .200, .026, GlowToxic, -30));
    foreach (var s in (int[])[-1, 1]) {
      foreach (var (x, z, r) in ((double, double, double)[])[(.120, .030, .026), (.185, -.010, .020), (.240, -.028, .015)]) m.Add(Ball(r, GlowToxic, 9, 5).Scale(1, .4, 1).Roll(s * -16).Move(s * x, .222 - (x * .20), z));
      m.Add(Hull(Cream, .004, (s * .040, .120, .235), (s * .066, .130, .215), (s * .062, .110, .215), (s * .030, .105, .325)));
      m.Add(Tube(Curve(3, (s * .055, .210, .180), (s * .095, .290, .205), (s * .150, .300, .260)), [.008, .008, .007, .007, .006, .005, .003], Ink, 5));
    }
    return m;
  }

  private static Mesh Doomux() {
    var m = Mesh.Of(SixLegs(.115, .115, .150, .200, .031, Ink, .075),
      Hull(Ink, .020, (-.130, .110, -.170), (.130, .110, -.170), (-.150, .190, -.120), (.150, .190, -.120), (-.140, .190, .130), (.140, .190, .130), (-.110, .100, .160), (.110, .100, .160), (-.10, .250, .10), (.10, .250, .10), (-.10, .250, -.12), (.10, .250, -.12)),
      // The sac about to burst.
      Ball(.172, GlowToxic, 16, 10).Scale(1, .98, 1).Move(0, .345, -.060));
    foreach (var (a, e, r) in ((double, double, double)[])[(20, 48, .036), (75, 30, .030), (-50, 34, .032), (140, 44, .034), (-120, 40, .030), (-10, 82, .034), (185, 20, .028), (40, 12, .024), (-25, 14, .026)]) {
      var (sa, ca) = Math.SinCos(a * Math.PI / 180);
      var (se, ce) = Math.SinCos(e * Math.PI / 180);
      m.Add(Ball(r, Lime, 8, 5).Scale(1, .4, 1).Aim((sa * ce, se, ca * ce)).Move(sa * ce * .166, .345 + (se * .163), (ca * ce * .166) - .060));
    }
    // Shell plates hugging the sac.
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(Tint, .014, (s * .110, .220, .100), (s * .190, .225, .040), (s * .205, .225, -.130), (s * .120, .200, -.250), (s * .165, .355, .040), (s * .190, .375, -.070), (s * .150, .345, -.190), (s * .130, .215, .06), (s * .13, .30, .07)));
      m.Add(Tube(Curve(3, (s * .070, .260, .200), (s * .125, .330, .270), (s * .085, .400, .335)), [.030, .029, .027, .023, .018, .011, .002], Cream, 8));
      m.Add(Hull(Cream, .005, (s * .025, .135, .250), (s * .070, .140, .245), (s * .050, .115, .245), (s * .030, .120, .335), (s * .055, .150, .27)));
    }
    m.Add(Hull(Tint, .016, (-.090, .165, .150), (.090, .165, .150), (-.080, .290, .140), (.080, .290, .140), (-.062, .165, .270), (.062, .165, .270), (-.050, .245, .275), (.050, .245, .275)), Eyes(.046, .232, .270, .022, GlowFire, -16));
    return m;
  }

  /// <summary>One armored ring of the centipede, running along Z.</summary>
  private static Mesh Ringed(double r, double length, Paint shell) => Mesh.Of(
    Lathe(12, Ink, .008, (r * .72, -length / 2), (r * .90, 0), (r * .72, length / 2)).Tip(90).Lift(r * .98),
    Lathe(12, shell, .012, (r * .82, -length * .40, shell), (r * 1.08, -length * .10), (r * 1.04, length * .30, Cream), (r * .98, length * .38, shell)).Tip(90).Lift(r));

  private static Mesh Centipede() {
    var m = Mesh.Of(Ringed(.150, .22, Tint).Move(0, .035, -.200), Ringed(.158, .22, Tint).Tip(-14).Move(0, .070, -.035), Ringed(.162, .20, Tint).Tip(-34).Move(0, .150, .110));
    foreach (var s in (int[])[-1, 1]) {
      foreach (var (z, y, reach) in ((double, double, double)[])[(-.235, .125, .17), (-.140, .130, .18), (-.035, .150, .18), (.070, .200, .16)]) {
        m.Add(Leg((s * .110, y, z), (s * (.120 + (reach * .62)), y + .075, z + .012), (s * (.125 + reach), .002, z + .030), .024, Ink));
      }
      // Mandibles.
      m.Add(Tube(Curve(3, (s * .085, .330, .265), (s * .165, .300, .370), (s * .045, .255, .430)), [.036, .036, .034, .030, .024, .015, .002], Cream, 8));
      m.Add(Tube(Curve(3, (s * .055, .485, .190), (s * .110, .600, .230), (s * .215, .615, .300)), [.011, .011, .010, .009, .008, .006, .004], Ink, 6), Ball(.016, GlowToxic, 7, 5).Move(s * .218, .617, .303));
    }
    m.Add(Hull(Tint, .022, (-.110, .300, .150), (.110, .300, .150), (-.135, .390, .165), (.135, .390, .165), (-.090, .490, .130), (.090, .490, .130), (-.075, .290, .285), (.075, .290, .285), (-.085, .400, .320), (.085, .400, .320), (-.055, .465, .280), (.055, .465, .280)));
    m.Add(Eyes(.074, .412, .312, .034, GlowToxic, -22), Hull(Cream, .008, (-.018, .490, .125), (.018, .490, .125), (-.016, .470, .270), (.016, .470, .270), (0, .565, .150), (0, .46, .20)));
    foreach (var (z, y) in ((double, double)[])[(-.200, .345), (-.040, .390)]) m.Add(Cone(.026, .075, Cream, 7).Tip(-14).Move(0, y - .012, z));
    return m;
  }

  private static Mesh Segment() {
    var m = Mesh.Of(Ringed(.150, .215, Tint).Move(0, .035, -.105), Ringed(.155, .215, Tint).Move(0, .040, .090));
    foreach (var s in (int[])[-1, 1]) {
      foreach (var z in (double[])[-.170, -.050, .060, .165]) m.Add(Leg((s * .110, .135, z), (s * .235, .205, z + .010), (s * .310, .002, z + .024), .024, Ink));
      foreach (var z in (double[])[-.110, .085]) m.Add(Cone(.022, .062, Cream, 7).Roll(s * -42).Move(s * .098, .300, z));
    }
    foreach (var z in (double[])[-.110, .085]) m.Add(Cone(.026, .080, Cream, 7).Move(0, .340, z), Ball(.030, GlowToxic, 9, 5).Scale(1, .4, 1).Move(0, .345, z + .062));
    return m;
  }

  /// <summary>One of the rings between two segments.</summary>
  private static Mesh Link() {
    var m = Ringed(.138, .205, Tint).Move(0, .036, 0);
    foreach (var s in (int[])[-1, 1]) m.Add(Leg((s * .100, .130, 0), (s * .215, .195, .010), (s * .285, .002, .022), .022, Ink));
    return m.Add(Cone(.021, .058, Cream, 7).Move(0, .312, 0));
  }

  /// <summary>What the last segment ends with, from the origin backwards.</summary>
  private static Mesh Tail() {
    var m = Mesh.Of(
      Lathe(12, Ink, .008, (.012, -.215), (.058, -.130), (.098, 0)).Tip(90).Lift(.160),
      Lathe(12, Tint, .010, (.030, -.185, Tint), (.082, -.120), (.120, -.030, Cream), (.112, 0, Tint)).Tip(90).Lift(.165));
    foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(4, (s * .030, .170, -.150), (s * .085, .200, -.235), (s * .150, .130, -.320)), Taper(9, .017, .013, .003), Ink, 7));
    return m;
  }
}
