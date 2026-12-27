using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// One head per tribe. The game plugs them into the "socket_head" of any piece, so changing a hat here
/// changes it on every unit of that tribe. Origin is the neck; faces look up at the player.
/// </summary>
public static class Heads {
  internal const double R = .138;
  internal static readonly V3 _center = (0, .120, 0);

  public static IEnumerable<Model> All() {
    yield return Head("imperius", Imperius());
    yield return Head("bardur", Bardur());
    yield return Head("oumaji", Oumaji());
    yield return Head("kickoo", Kickoo());
    yield return Head("vengir", Vengir());
    yield return Head("elyrion", Elyrion());
    yield return Head("xinxi", XinXi());
    yield return Head("zebasi", Zebasi());
    yield return Head("hoodrick", Hoodrick());
    yield return Head("aimo", AiMo());
    yield return Head("quetzali", Quetzali());
    yield return Head("yadakk", Yadakk());
    yield return Head("polaris", Polaris());
    yield return Head("aquarion", Aquarion());
    yield return Head("cymanti", Cymanti());
    yield return Head("luxidoor", Luxidoor());
  }

  internal static Model Head(string tribe, Mesh mesh) =>
    new("heads/" + tribe, mesh.Move(-_center).Tip(-17).Move(_center)) { Grounded = false, Reach = .16 };

  /// <summary>Point on the skull: azimuth 0 looks forward, positive towards the left hand (+X).</summary>
  internal static V3 On(double azimuth, double elevation, double r = R) {
    var (sa, ca) = Math.SinCos(azimuth * Math.PI / 180);
    var (se, ce) = Math.SinCos(elevation * Math.PI / 180);
    return _center + (new V3(sa * ce, se, ca * ce) * r);
  }

  /// <summary>Attaches a part modelled around the origin, front towards +Z, onto the skull.</summary>
  internal static Mesh Pin(Mesh part, double azimuth, double elevation, double r = R) => part.Tip(-elevation).Turn(azimuth).Move(On(azimuth, elevation, r));

  internal static Mesh Face(Paint skin, bool cheeks = true, double eye = 1, double spread = 22) {
    var m = Ball(R, skin, 18, 12).Move(_center);
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Pin(Ball(.0195 * eye, Ink, 9, 6).Scale(1, 1.55, .45), s * spread, 2));
      m.Add(Pin(Ball(.006 * eye, Snow.Edge, 5, 4), (s * spread) + 3.0, 9.5, R + (.0085 * eye)));
      if (cheeks) m.Add(Pin(Ball(.021, Rose, 8, 5).Scale(1, .8, .22), s * 43, -14));
    }
    return m;
  }

  /// <summary>Bowl hugging the skull from an elevation upwards, tilted back so it frames the face.</summary>
  internal static Mesh Bowl(Paint paint, double from, double gap, double tilt, double bevel = .006, int sides = 16) {
    var r = R + gap;
    var profile = new List<Ring>();
    for (var i = 0; i <= 5; i++) {
      var e = (from + ((90 - from) * i / 5)) * Math.PI / 180;
      profile.Add(new Ring(i == 5 ? 0 : r * Math.Cos(e), r * Math.Sin(e)));
    }
    return Lathe(sides, paint, bevel, [.. profile]).Tip(-tilt).Move(_center);
  }

  private static Mesh Imperius() => Face(SkinFair).Add(Bowl(Mud, -8, .008, 38)).Add(Galea());

  /// <summary>The helmet of a legionary, whoever is under it.</summary>
  internal static Mesh Galea() {
    var m = Bowl(Brass, 16, .018, 16);
    m.Add(Lathe(18, Brass, .006, (R + .018, 0), (R + .036, .006), (R + .034, .024), (R + .014, .030)).Tip(-16).Move(_center).Lift(.034));
    foreach (var s in (int[])[-1, 1]) m.Add(Pin(Plate([(-.026, .05), (.028, .05), (.022, -.035), (0, -.058), (-.018, -.03)], .022, Brass, .007), s * 72, -8, R + .010));
    // Crest from ear to ear, like a centurion's.
    var crest = new List<(double, double)>();
    for (var i = 0; i <= 10; i++) crest.Add((Math.Cos(Math.PI * i / 10) * .185, Math.Sin(Math.PI * i / 10) * .178));
    for (var i = 10; i >= 0; i--) crest.Add((Math.Cos(Math.PI * i / 10) * .125, .02 + (Math.Sin(Math.PI * i / 10) * .085)));
    m.Add(Plate([.. crest], .056, Tint, .014).Tip(-16).Move(0, .185, -.036));
    return m;
  }

  private static Mesh Bardur() {
    var m = Face(SkinFair);
    // A proper woodsman's beard: cheeks, chin and two ringed braids.
    m.Add(Hull(Pumpkin, .012, (-.122, .110, .040), (.122, .110, .040), (-.118, .060, .075), (.118, .060, .075), (-.060, .070, .150), (.060, .070, .150), (-.085, .000, .115), (.085, .000, .115), (0, -.045, .125), (-.09, .03, .0), (.09, .03, .0), (0, -.02, .05)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(Pumpkin.Light, .008, (s * .006, .092, .158), (s * .078, .066, .142), (s * .100, .092, .098), (s * .006, .066, .168), (s * .040, .052, .160), (s * .05, .09, .13)));
      m.Add(Lathe(7, Pumpkin, .004, (.010, -.085), (.022, -.050), (.026, .0), (.020, .03)).Tip(-8).Move(s * .046, -.020, .128), Torus(.021, .007, Brass, 9, 5).Move(s * .046, -.055, .132));
      m.Add(Pin(Block(.056, .018, .020, Pumpkin, .005).Roll(s * 9), s * 23, 18, R + .004));
    }
    // Fur hat with a cloth crown.
    m.Add(Bowl(Tint, 30, .030, 18, .010, 12));
    m.Add(Torus(.140, .038, Mud, 13, 7).Whittle(.007, 3).Scale(1, 1.15, 1).Tip(-19).Move(_center).Move(0, .076, -.022));
    m.Add(Pin(Hull(Brass, .004, (0, .026, 0), (.024, 0, 0), (-.024, 0, 0), (0, -.026, 0), (0, 0, .016)), 0, 43, R + .048));
    return m;
  }

  private static Mesh Oumaji() {
    var m = Face(SkinTan);
    m.Add(Bowl(Cream, 2, .014, 40));
    // Cloth falling over the shoulders.
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Cream, .009, (s * .105, .175, .055), (s * .155, .10, .03), (s * .165, -.03, .045), (s * .110, -.055, .085), (s * .10, .10, -.06), (s * .15, -.03, -.05)));
    m.Add(Hull(Cream, .010, (-.13, .14, -.05), (.13, .14, -.05), (-.15, -.06, -.07), (.15, -.06, -.07), (-.10, .10, -.145), (.10, .10, -.145), (-.10, -.07, -.155), (.10, -.07, -.155)));
    foreach (var lift in (double[])[0, .030]) m.Add(Torus(.140 - (lift * .35), .0145, Tint, 18, 6).Tip(-22).Move(_center).Move(0, .062 + lift, -.024));
    m.Add(Pin(Hull(Gold, .005, (0, .032, 0), (.022, 0, 0), (-.022, 0, 0), (0, -.032, 0), (0, 0, .022)), 0, 45, R + .034));
    return m;
  }

  private static Mesh Kickoo() {
    var m = Face(SkinBrown);
    m.Add(Bowl(Ink, 8, .012, 32));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Ink, .009, (s * .110, .160, .020), (s * .150, .150, -.030), (s * .120, .150, -.090), (s * .120, .010, .010), (s * .155, .015, -.040), (s * .115, .015, -.090), (s * .135, -.015, -.035)));
    // Crown of upright palm leaves.
    m.Add(Torus(.137, .014, Straw, 16, 5).Tip(-20).Move(_center).Move(0, .056, -.020));
    for (var i = 0; i < 11; i++) {
      var leaf = i % 2 == 0;
      m.Add(Plate([(-.018, 0), (.018, 0), (.034, .055), (.018, .115), (0, leaf ? .155 : .120), (-.018, .115), (-.034, .055)], .014, leaf ? Jungle : Leaf, .005).Tip(16).Move(0, 0, .132).Turn(i * 360.0 / 11).Tip(-20).Move(_center).Move(0, .058, -.020));
    }
    var flower = new Mesh();
    for (var i = 0; i < 5; i++) flower.Add(Lathe(8, Coral, .004, (.028, 0), (.036, .010), (.012, .018)).Scale(1, 1, 1.25).Tip(90).Move(0, .038, 0).Roll(i * 72));
    flower.Add(Ball(.018, Gold, 8, 5).Move(0, 0, .020));
    m.Add(Pin(flower, 40, 33, R + .030));
    m.Add(Torus(.088, .017, Tint, 14, 5).Lift(-.004));
    return m;
  }

  private static Mesh Vengir() {
    var m = Mesh.Of(Lathe(12, Iron, .008, (.118, .0), (.146, .045), (.150, .15), (.122, .222), (.070, .262), (0, .278)));
    // Slit of the visor with embers behind.
    m.Add(Pin(Block(.158, .040, .030, Ink, .006), 0, 5, R + .004));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Pin(Block(.040, .020, .020, GlowLava, .004).Roll(s * -10), s * 17, 5, R + .015));
      m.Add(Tube(Curve(4, (s * .125, .165, 0), (s * .200, .190, .0), (s * .235, .270, .010), (s * .205, .345, .030)), [.036, .036, .034, .032, .030, .027, .024, .021, .018, .014, .010, .006, .001], Cream, 8));
      m.Add(Lathe(10, Brass, .004, (.043, 0), (.043, .020)).Aim((s, .25, 0)).Move(s * .124, .163, 0));
    }
    m.Add(Pin(Block(.028, .12, .028, Iron.Shade, .006), 0, -24, R + .010));
    m.Add(Plate([(-.12, .0), (-.10, .070), (-.045, .038), (-.02, .098), (.035, .052), (.07, .090), (.10, .02), (.09, -.02), (-.09, -.03)], .030, Tint, .009).Turn(90).Move(0, .262, -.02));
    return m;
  }

  private static Mesh Elyrion() {
    var m = Face(SkinElf, cheeks: true);
    m.Add(Bowl(Lilac, 6, .012, 34));
    m.Add(Hull(Lilac, .010, (-.115, .16, -.06), (.115, .16, -.06), (-.085, .15, -.155), (.085, .15, -.155), (-.060, -.045, -.115), (.060, -.045, -.115), (0, -.07, -.165), (0, .03, -.19)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(SkinElf, .006, (s * .128, .150, .012), (s * .128, .090, .014), (s * .132, .120, -.022), (s * .235, .185, -.045), (s * .140, .120, .034)));
      // Twig antlers.
      m.Add(Tube(Curve(3, (s * .060, .222, -.01), (s * .095, .285, -.02), (s * .085, .352, -.035)), [.013, .012, .011, .010, .009, .007, .004], Birch, 6));
      m.Add(Tube([(s * .090, .277, -.02), (s * .145, .315, -.01)], [.010, .003], Birch, 6));
      m.Add(Tube([(s * .092, .315, -.027), (s * .055, .345, -.012)], [.008, .003], Birch, 6));
      m.Add(Ball(.013, GlowSpirit, 7, 5).Move(s * .147, .320, -.01));
      for (var i = 0; i < 3; i++) m.Add(Pin(Hull(Tint, .004, (0, .030, 0), (.017, 0, .006), (-.017, 0, .006), (0, -.018, 0), (0, 0, -.010)).Roll(s * -(28 + (i * 14))), s * (20 + (i * 22)), 40 - (i * 3), R + .014));
    }
    m.Add(Pin(Hull(GlowSpirit, .003, (0, .026, 0), (.017, 0, 0), (-.017, 0, 0), (0, -.026, 0), (0, 0, .017)), 0, 38, R + .007));
    return m;
  }

  private static Mesh XinXi() {
    var m = Face(SkinFair);
    m.Add(Bowl(Ink, 4, .012, 30));
    // Swept fringe and a high bun held by a golden crown with a long pin.
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Ink, .007, (0, .232, .108), (s * .070, .205, .118), (s * .128, .150, .072), (s * .134, .085, .036), (s * .118, .090, .075), (s * .060, .238, .075), (s * .12, .20, .03)));
    m.Add(Lathe(12, Ink, .006, (.050, 0), (.066, .030), (.060, .075), (.030, .104), (0, .110)).Tip(-16).Move(0, .262, -.040));
    m.Add(Lathe(10, Gold, .005, (.056, -.012), (.060, .012), (.054, .030)).Smooth(false).Tip(-16).Move(0, .262, -.040));
    m.Add(Plate([(-.040, 0), (.040, 0), (.052, .050), (.022, .034), (0, .075), (-.022, .034), (-.052, .050)], .014, Gold, .004).Tip(-16).Move(0, .270, .018));
    m.Add(Tube((-.165, .318, -.052), (.165, .318, -.052), .0075, Gold, 6), Ball(.017, Crimson, 8, 5).Move(-.170, .318, -.052), Ball(.017, Crimson, 8, 5).Move(.170, .318, -.052));
    // Cherry blossoms tucked over one ear and a ribbon falling behind.
    foreach (var (a, e, k) in ((double, double, double)[])[(62, 38, 1.0), (84, 24, .78), (70, 16, .62)]) {
      var flower = new Mesh();
      for (var i = 0; i < 5; i++) flower.Add(Lathe(7, Blossom, .003, (.020, 0), (.026, .008), (.008, .013)).Tip(90).Move(0, .026, 0).Roll(i * 72));
      m.Add(Pin(flower.Add(Ball(.011, Gold, 7, 4).Move(0, 0, .013)).Scale(k), a, e, R + .014));
    }
    foreach (var s in (int[])[-1, 1]) m.Add(Plate([(-.016, 0), (.016, 0), (.026, -.20), (0, -.175), (-.026, -.20)], .010, Tint, .003).Tip(20).Turn(180).Roll(s * 13).Move(s * .024, .285, -.095).Wind(p => Math.Clamp((.28 - p.Y) * 4, 0, 1)));
    return m;
  }

  private static Mesh Zebasi() {
    var m = Face(SkinDark, cheeks: false);
    m.Add(Bowl(Ink, 14, .010, 26));
    // Golden sun rising behind the head.
    m.Add(Plate(Star(13, .232, .168), .026, Gold, .009).Tip(-10).Move(0, .185, -.082), Lathe(20, Brass, .006, (.150, 0), (.150, .022)).Tip(80).Move(0, .185, -.080));
    m.Add(Plate(Circle(.118, 18), .020, Tint, .007).Tip(-10).Move(0, .190, -.052));
    // Rows of small braids drawn back into beads.
    for (var i = -3; i <= 3; i++) m.Add(Tube([On(i * 24, 30, R + .012), On(i * 26, 52, R + .020), On(i * 34, 74, R + .022)], [.013, .017, .013], Ink, 6), Ball(.013, i % 2 == 0 ? Gold : Tint, 7, 5).Move(On(i * 24, 29, R + .016)));
    m.Add(Torus(.137, .012, Tint, 18, 5).Tip(-12).Move(_center).Move(0, .040, -.012));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Torus(.027, .008, Gold, 12, 6).Tip(90).Turn(90).Move(s * .138, .058, .018));
      for (var i = 0; i < 3; i++) m.Add(Pin(Ball(.0075, Cream, 6, 4).Scale(1, 1, .5), s * (34 + (i * 8)), -13 + (i * 3), R + .001));
    }
    m.Add(Pin(Hull(Gold, .004, (0, .026, 0), (.018, 0, 0), (-.018, 0, 0), (0, -.022, 0), (0, 0, .016)), 0, 24, R + .012));
    return m;
  }

  /// <summary>A turban with a stone as big as an egg, a feather, and a moustache that takes an hour every morning.</summary>
  private static Mesh Luxidoor() {
    var m = Face(SkinTan);
    m.Add(Bowl(Cream, 18, .012, 24));
    // Yards of cloth, each turn a little askew from the one below.
    foreach (var (r, tube, lift, back, roll, cloth) in ((double, double, double, double, double, Paint)[])[(.128, .040, .070, -.024, 7, Tint), (.118, .042, .112, -.034, -9, Tint.Light), (.092, .043, .152, -.044, 6, Tint), (.056, .042, .184, -.052, -5, Tint.Light)])
      m.Add(Torus(r, tube, cloth, 20, 8).Roll(roll).Tip(-20).Move(_center).Move(0, lift, back));
    m.Add(Ball(.040, Gold, 10, 6).Move(_center).Move(0, .226, -.066));
    // The stone in front, in its setting, and the feather behind it.
    m.Add(Pin(Mesh.Of(Lathe(10, Gold, .004, (.046, 0), (.040, .014)).Smooth(false).Tip(90), Hull(GlowSpirit, .003, (0, .036, .006), (.026, .012, .012), (.026, -.012, .012), (0, -.036, .006), (-.026, -.012, .012), (-.026, .012, .012), (0, .016, .034), (0, -.016, .034))), 0, 50, R + .050));
    m.Add(Plate([(-.007, 0), (.007, 0), (.030, .070), (.040, .125), (.024, .172), (0, .188), (-.024, .172), (-.040, .125), (-.030, .070)], .012, Teal, .004).Tip(-14).Move(0, .292, .030));
    m.Add(Plate([(0, .098), (.020, .124), (.013, .150), (0, .160), (-.013, .150), (-.020, .124)], .020, Gold, .003).Tip(-14).Move(0, .292, .030), Ball(.012, Navy, 8, 5).Scale(1, 1.2, .9).Move(0, .418, .010));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube(Curve(3, (s * .004, .078, .142), (s * .050, .064, .134), (s * .088, .078, .112), (s * .092, .106, .108)), [.012, .012, .011, .010, .008, .006, .003], Ink, 7));
      m.Add(Pin(Block(.046, .014, .016, Ink, .004).Roll(s * -8), s * 23, 19, R + .004), Torus(.020, .007, Gold, 12, 6).Tip(90).Turn(90).Move(s * .142, .066, .010));
    }
    return m;
  }

  private static Mesh Hoodrick() {
    var m = Face(SkinFair);
    m.Add(Pin(Hull(Mud, .005, (-.075, .012, 0), (-.01, .026, .012), (.045, .010, .004), (-.03, -.012, .006), (0, 0, -.02)), 10, 34, R));
    m.Add(Bowl(Olive, -14, .018, 48));
    // Hood with a long tip falling back.
    m.Add(Tube(Curve(4, (0, .200, -.055), (0, .275, -.125), (0, .275, -.230), (0, .205, -.300)), [.128, .112, .096, .082, .068, .056, .046, .038, .030, .022, .014, .008, .001], Olive, 10));
    m.Add(Torus(.132, .021, Olive, 16, 6).Tip(68).Move(_center).Move(0, .032, .048));
    m.Add(Lathe(12, Olive, .007, (.158, -.045), (.150, -.010), (.100, .030)));
    // Feather.
    m.Add(Plate([(0, 0), (.024, .055), (.028, .13), (.006, .19), (-.018, .13), (-.016, .05)], .012, Tint, .004).Tip(-34).Turn(-28).Roll(-18).Move(.118, .195, .000));
    m.Add(Ball(.018, Brass, 8, 5).Move(.120, .195, .022));
    return m;
  }

  private static Mesh AiMo() {
    var m = Face(SkinTan);
    m.Add(Bowl(Tint, 24, .014, 20));
    m.Add(Lathe(14, Tint, .005, (.098, 0, Tint), (.062, .060, Cream), (.050, .078, Tint), (0, .150)).Tip(-20).Move(0, .232, -.044));
    // Zigzag band of triangles.
    for (var i = 0; i < 14; i++) m.Add(Hull(Cream, .003, (-.026, 0, 0), (.026, 0, 0), (0, .044, -.008), (-.02, 0, -.02), (.02, 0, -.02), (0, .02, .008)).Move(0, 0, R + .012).Turn(i * 360.0 / 14).Tip(-20).Move(_center).Move(0, .064, -.022));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(Tint, .007, (s * .134, .150, .045), (s * .134, .150, -.055), (s * .150, .150, 0), (s * .138, .055, .030), (s * .138, .055, -.030), (s * .156, .07, 0), (s * .140, .025, 0)));
      m.Add(Tube([(s * .146, .035, 0), (s * .152, -.045, .012)], [.007, .007], Cream, 5));
      m.Add(Lathe(7, Cream, .003, (.017, -.03), (.010, .012)).Move(s * .152, -.05, .012));
    }
    m.Add(Rock(.028, .028, .028, 14, 5, Cream, .003).Move(0, .382, -.098));
    return m;
  }

  private static Mesh Quetzali() {
    var m = Face(SkinBrown);
    m.Add(Bowl(Jungle, 22, .020, 24));
    // Toucan mask pushed up on the brow.
    var beak = Mesh.Of(Loft([
      [(-.054, -.034, 0), (.054, -.034, 0), (.046, .046, 0), (-.046, .046, 0)],
      [(-.044, -.032, .062), (.044, -.032, .062), (.032, .036, .060), (-.032, .036, .060)],
      [(-.028, -.040, .110), (.028, -.040, .110), (.018, .012, .112), (-.018, .012, .112)],
    ], Gold), Hull(Ink, .005, (-.028, -.040, .109), (.028, -.040, .109), (.018, .013, .111), (-.018, .013, .111), (0, -.062, .134), (0, -.034, .142)));
    m.Add(beak.Tip(-34).Move(0, .262, .070));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Lathe(12, Cream, .004, (.033, 0), (.030, .012)).Aim((s * .72, .42, .58)).Move(s * .083, .257, .045));
      m.Add(Ball(.016, Ink, 8, 5).Move(s * .094, .265, .055));
      m.Add(Lathe(10, Mint, .004, (.030, 0), (.030, .016)).Aim((s, 0, 0)).Move(s * .134, .080, .010));
      m.Add(Pin(Block(.030, .008, .008, Mint, .002).Roll(s * 20), s * 38, -12, R + .001));
    }
    Paint[] feathers = [Crimson, Tint, Gold, Tint, Crimson];
    for (var i = 0; i < 5; i++) {
      m.Add(Plate([(-.018, 0), (.018, 0), (.036, .12), (.024, .180), (0, .205), (-.024, .180), (-.036, .12)], .016, feathers[i], .006).Tip(-20).Roll((i - 2) * -26).Move((i - 2) * .034, .215, -.080));
    }
    return m;
  }

  private static Mesh Yadakk() {
    var m = Face(SkinTan);
    m.Add(Bowl(Ink, 0, .008, 34));
    m.Add(Torus(.139, .036, Mud, 14, 7).Whittle(.006, 7).Tip(-20).Move(_center).Move(0, .066, -.022));
    m.Add(Lathe(8, Tint, .006, (.118, 0), (.082, .075), (.038, .150), (.018, .172, Brass), (.024, .186, Brass), (0, .235)).Smooth(false).Tip(-20).Move(0, .200, -.032));
    m.Add(Plate([(0, .0), (.10, .012), (.17, -.012), (.10, .034), (0, .026)], .010, Crimson, .003).Turn(120).Move(0, .350, -.095).Wind(p => .6));
    // Long braid.
    for (var i = 0; i < 5; i++) m.Add(Ball(.030 - (i * .0025), Ink, 8, 5).Move(.0, .075 - (i * .040), -.148 - (i * .006)));
    foreach (var s in (int[])[-1, 1]) m.Add(Pin(Block(.046, .013, .016, Ink, .004).Roll(s * -6), s * 23, 18, R + .002));
    return m;
  }

  private static Mesh Polaris() {
    var m = Face(SkinFrost);
    m.Add(Bowl(Tint, -22, .022, 52));
    m.Add(Lathe(12, Tint, .007, (.150, -.050), (.142, 0), (.105, .040)));
    // Fur ring framing the face.
    for (var i = 0; i < 13; i++) {
      var a = i * Math.Tau / 13;
      m.Add(Rock(.040, .040, .036, 14, 40 + i, Snow, .003).Move(new V3(Math.Sin(a) * .130, Math.Cos(a) * .130, 0).Rotate((1, 0, 0), -24)).Move(_center).Move(0, .020, .052));
    }
    // Snow goggles pushed up on the hood.
    m.Add(Pin(Block(.150, .046, .030, Birch, .010), 0, 58, R + .034));
    m.Add(Pin(Block(.110, .011, .012, Ink, .002), 0, 58, R + .048));
    return m;
  }

  private static Mesh Aquarion() {
    var m = Face(SkinTide, cheeks: false, eye: 1.15, spread: 24);
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Plate([(0, -.045), (.055, -.055), (.095, -.010), (.066, .012), (.112, .062), (.062, .062), (.050, .112), (0, .050)], .016, Coral, .006).Scale(s, 1, 1).Turn(s * -28).Move(s * .118, .120, -.010));
      foreach (var (a, e, r) in ((double, double, double)[])[(43, -15, .010), (52, -8, .008), (48, -26, .007)]) m.Add(Pin(Ball(r, Mint.Light, 6, 4).Scale(1, 1, .5), s * a, e, R));
    }
    // Living crown: coral branches growing from a golden diadem.
    m.Add(Bowl(Teal, 34, .008, 22), Torus(.137, .013, Gold, 18, 5).Tip(-22).Move(_center).Move(0, .052, -.022));
    for (var i = -3; i <= 3; i++) {
      var tall = i % 2 == 0;
      var branch = Mesh.Of(Tube(Curve(2, (0, 0, 0), (.008, .060, 0), (0, tall ? .150 : .105, 0)), [.017, .016, .015, .014, .013], Coral, 6), Ball(.017, Coral.Light, 7, 5).Lift(tall ? .152 : .106),
        Tube([(.004, .055, 0), (.040, tall ? .108 : .082, .006)], [.012, .010], Coral, 6), Ball(.014, Coral.Light, 7, 5).Move(.041, tall ? .110 : .084, .006));
      m.Add(branch.Scale(i < 0 ? -1 : 1, 1, 1).Roll(i * -15).Move(Math.Sin(i * .62) * .115, Math.Abs(i) == 3 ? .204 : .215, (Math.Cos(i * .62) * .100) - .030));
    }
    m.Add(Pin(Ball(.024, GlowPearl, 10, 6), 0, 36, R + .012));
    foreach (var s in (int[])[-1, 1]) m.Add(Pin(Hull(Tint, .004, (0, .030, 0), (.018, 0, 0), (-.018, 0, 0), (0, -.024, 0), (0, 0, .014)), s * 20, 36, R + .014));
    return m;
  }

  private static Mesh Cymanti() {
    var m = Face(SkinSpore, cheeks: false, eye: 1.45, spread: 26);
    // Mushroom cap.
    m.Add(Lathe(16, Plum, .008, (.10, -.012, Cream.Shade), (.196, -.004, Plum), (.214, .034), (.182, .098), (.110, .146), (0, .164)).Whittle(.003, 2).Tip(-21).Move(0, .192, -.034));
    (double A, double E, double R)[] spots = [(0, 34, .036), (52, 26, .028), (-50, 40, .030), (115, 34, .030), (-118, 28, .034), (175, 50, .030), (20, 70, .026)];
    foreach (var (a, e, r) in spots) {
      var (sa, ca) = Math.SinCos(a * Math.PI / 180);
      var (se, ce) = Math.SinCos(e * Math.PI / 180);
      m.Add(Ball(r, Lime, 9, 5).Scale(1, .35, 1).Aim((sa * ce * .8, se, ca * ce * .8)).Move(sa * ce * .207, .004 + (se * .157), ca * ce * .207).Tip(-21).Move(0, .192, -.034));
    }
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube(Curve(3, (s * .052, .232, .098), (s * .092, .262, .205), (s * .140, .335, .228)), [.0075, .0075, .007, .007, .006, .006, .005], Ink, 5));
      m.Add(Ball(.019, GlowToxic, 8, 5).Move(s * .142, .340, .229));
    }
    m.Add(Torus(.085, .020, Tint, 12, 5).Lift(.004));
    return m;
  }
}
