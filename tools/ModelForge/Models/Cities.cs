using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// City kit. Every tribe has a house (about 0.22 tiles) and a hall (about 0.34 tiles); the game lays them out on
/// the plaza according to the level of the city. Roofs take the owner's color.
/// </summary>
public static class Cities {
  public static IEnumerable<Model> All() {
    foreach (var (tribe, house, hall) in ((string, Func<Mesh>, Func<Mesh>)[])[
      ("imperius", ImperiusHouse, ImperiusHall), ("bardur", BardurHouse, BardurHall), ("oumaji", OumajiHouse, OumajiHall), ("kickoo", KickooHouse, KickooHall),
      ("vengir", VengirHouse, VengirHall), ("elyrion", ElyrionHouse, ElyrionHall), ("xinxi", XinXiHouse, XinXiHall), ("zebasi", ZebasiHouse, ZebasiHall),
      ("hoodrick", HoodrickHouse, HoodrickHall), ("aimo", AiMoHouse, AiMoHall), ("quetzali", QuetzaliHouse, QuetzaliHall), ("yadakk", YadakkHouse, YadakkHall),
      ("polaris", PolarisHouse, PolarisHall), ("aquarion", AquarionHouse, AquarionHall), ("cymanti", CymantiHouse, CymantiHall),
      ("luxidoor", LuxidoorHouse, LuxidoorHall),
    ]) {
      yield return new Model($"cities/{tribe}_house", house()) { Reach = .22 };
      yield return new Model($"cities/{tribe}_hall", hall()) { Reach = .26 };
    }
    yield return new Model("cities/plaza", Plaza()) { Grounded = false };
    yield return new Model("cities/wall", Wall());
    yield return new Model("cities/workshop", Workshop()) { Reach = .2 };
    yield return new Model("cities/park", Park()) { Reach = .2 };
    yield return CrestPole("cities/capital_pole", CREST_LEAN);
    // On the workbench it stands up straight: there it turns around itself.
    yield return CrestPole("table/crest_pole", 0);
  }

  private static Model CrestPole(string path, double lean) => new Model(path, CapitalPole(lean)) { Reach = .2 }.Socket("crest", Leaning(0, .0165, lean).Rotate((0, 1, 0), 45), CREST_SIZE);

  // Shared joinery ----------------------------------------------------------------------------------------------

  internal static Mesh Door(double w, double h, Paint? wood = null, Paint? frame = null) =>
    Mesh.Of(Box(w * 1.45, h * 1.12, .014, frame ?? Walnut, .003), Box(w, h, .022, wood ?? Mud.Shade, .003));
  internal static Mesh Arch(double w, double h, Paint fill, Paint frame) {
    static (double, double)[] Outline(double w, double h) => [(-w / 2, 0), (w / 2, 0), (w / 2, h * .62), (w * .32, h * .88), (0, h), (-w * .32, h * .88), (-w / 2, h * .62)];
    return Mesh.Of(Plate(Outline(w * 1.42, h * 1.16), .014, frame, .003), Plate(Outline(w, h), .022, fill, .002));
  }
  internal static Mesh Pane(double w = .030, double h = .036, Paint? glow = null, Paint? frame = null) => Mesh.Of(Block(w * 1.5, h * 1.42, .010, frame ?? Walnut, .002), Block(w, h, .017, glow ?? GlowWindow, .002));

  /// <summary>Repeats a front decoration on the +Z and +X faces, the two the player sees.</summary>
  internal static Mesh Fronts(Func<Mesh> part, double z, double y = 0, double x = 0) => Mesh.Of(part().Move(x, y, z), part().Move(x, y, z).Turn(90));

  // Imperius: marble and columns ----------------------------------------------------------------------------------

  private static Mesh ImperiusHouse() => Mesh.Of(
    Box(.230, .020, .230, Granite, .006), Box(.180, .125, .180, Cream, .009).Lift(.020), Gable(.235, .085, .225, Tint, .011).Lift(.143), Block(.240, .012, .020, Tint.Shade, .003).Lift(.228),
    Door(.042, .078).Move(.030, .020, .092), Pane().Move(-.042, .092, .092), Pane().Turn(90).Move(.092, .092, .010),
    Lathe(8, Cream.Light, .002, (.011, .020), (.009, .143)).Move(-.080, 0, .102), Lathe(8, Cream.Light, .002, (.011, .020), (.009, .143)).Move(.080, 0, .102));

  private static Mesh ImperiusHall() {
    var m = Mesh.Of(Box(.360, .026, .360, Granite, .008), Box(.320, .024, .320, Cream, .007).Lift(.026), Box(.230, .240, .230, Cream, .010).Move(-.020, .050, -.020));
    foreach (var i in (double[])[-.120, -.040, .040, .120]) foreach (var turned in (bool[])[false, true]) m.Add(Lathe(8, Cream.Light, .002, (.017, .050), (.014, .270), (.020, .284)).Move(turned ? .130 : i, 0, turned ? i : .130));
    m.Add(Box(.320, .032, .320, Cream, .008).Lift(.284), Box(.330, .010, .330, Gold, .003).Lift(.312), Gable(.350, .115, .340, Tint, .013).Lift(.318), Block(.360, .015, .026, Tint.Shade, .004).Lift(.432));
    m.Add(Plate(Star(5, .040, .019), .014, Gold, .004).Move(.0, .362, .150), Arch(.070, .150, Walnut, Granite).Move(-.020, .050, .096));
    return m.Add(Lathe(8, Gold, .004, (.020, .436), (.012, .452), (.026, .470), (.0, .520)));
  }

  // Bardur: logs and snow -------------------------------------------------------------------------------------------

  private static Mesh Aframe(double w, double h, double d, Paint roof) {
    // Steep roof reaching the ground, gable towards +Z.
    var m = Hull(Oak, .008, (-w * .40, 0, -d * .44), (w * .40, 0, -d * .44), (0, h * .86, -d * .44), (-w * .40, 0, d * .44), (w * .40, 0, d * .44), (0, h * .86, d * .44));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(roof, .008, (s * w * .50, 0, -d / 2), (s * w * .50, 0, d / 2), (s * w * .40, 0, -d / 2), (s * w * .40, 0, d / 2), (0, h, -d / 2), (0, h, d / 2), (0, h * .88, -d / 2), (0, h * .88, d / 2)));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Snow, .005, (s * w * .24, (h * .52) + .010, -d * .47), (s * w * .28, (h * .44) + .010, d * .10), (s * w * .20, (h * .60) + .010, d * .47), (0, h + .012, -d * .49), (0, h + .012, d * .49), (0, h - .01, -d * .49), (0, h - .01, d * .49), (s * w * .22, h * .52, 0)));
    return m;
  }

  private static Mesh BardurHouse() => Mesh.Of(
    Box(.240, .014, .230, Slate, .005), Aframe(.225, .225, .210, Tint).Lift(.012), Door(.042, .080).Move(0, .012, .094), Pane(.022, .026).Move(0, .135, .096),
    Tube([(-.031, .186, .104), (.020, .290, .110)], [.009, .006], Birch, 5), Tube([(.031, .186, .104), (-.020, .290, .110)], [.009, .006], Birch, 5));

  private static Mesh BardurHall() {
    var m = Mesh.Of(Box(.360, .022, .360, Slate, .008), Box(.270, .120, .290, Oak, .008).Lift(.022));
    for (var i = 0; i < 4; i++) m.Add(Block(.282, .010, .300, Walnut, .003).Lift(.040 + (i * .028)));
    m.Add(Aframe(.350, .290, .330, Tint).Lift(.120), Aframe(.190, .170, .360, Tint).Lift(.300));
    m.Add(Arch(.066, .115, Mud.Shade, Walnut).Move(0, .022, .148), Pane(.028, .036).Move(0, .240, .150));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Lathe(7, Walnut, .003, (.016, .022), (.013, .150)).Move(s * .100, 0, .160), Pane().Turn(90).Move(.137, .090, s * .070));
      // Crossed prows on the ridge.
      m.Add(Tube(Curve(2, (s * .046, .388, .178), (s * -.020, .515, .190), (s * -.052, .545, .210)), [.012, .011, .010, .008, .003], Birch, 6));
    }
    return m.Add(Box(.050, .110, .050, Stone, .007).Move(.085, .270, -.090), Box(.060, .016, .060, Snow, .004).Move(.085, .378, -.090), Lathe(6, Brass, .002, (.012, .125), (.015, .132, GlowFire), (.015, .156, Brass), (.004, .170)).Smooth(false).Move(.060, 0, .162));
  }

  // Oumaji: adobe and domes --------------------------------------------------------------------------------------------

  private static Mesh Onion(double r, Paint paint) => Mesh.Of(
    Lathe(12, paint, .004, (r * .92, 0), (r * 1.08, r * .38), (r * .98, r * .78), (r * .56, r * 1.18), (r * .18, r * 1.46), (0, r * 1.70)), Ball(r * .16, Gold, 7, 5).Lift(r * 1.72), Lathe(12, Gold, .002, (r * .98, -.006), (r * .98, .006)));

  private static Mesh OumajiHouse() {
    var m = Mesh.Of(Box(.220, .140, .200, Adobe, .013, .206, .186), Box(.120, .085, .110, Adobe, .010, .112, .102).Move(-.040, .140, -.034), Onion(.048, Tint).Move(-.040, .226, -.034));
    foreach (var (x, z) in ((double, double)[])[(.092, .082), (.092, -.082), (-.092, .082)]) m.Add(Box(.026, .026, .026, Adobe.Light, .005).Move(x, .140, z));
    m.Add(Arch(.046, .088, Mud.Shade, Cream).Move(.030, .0, .098), Pane(.024, .032, null, Cream).Move(-.050, .090, .098), Pane(.024, .032, null, Cream).Turn(90).Move(.106, .085, 0));
    // Rug airing on the parapet.
    return m.Add(Hull(Tint, .003, (.020, .142, .084), (.070, .142, .084), (.020, .142, .101), (.070, .142, .101), (.020, .110, .1045), (.070, .110, .1045)), Tube((-.070, .120, .112), (-.070, .120, .070), .006, Walnut, 5));
  }

  private static Mesh OumajiHall() {
    var m = Mesh.Of(Box(.360, .022, .360, Sand, .008), Box(.270, .180, .270, Adobe, .014, .254, .254).Move(-.020, .022, -.020), Box(.180, .060, .180, Adobe.Light, .010).Move(-.020, .200, -.020), Onion(.098, Tint).Move(-.020, .262, -.020));
    foreach (var (x, z) in ((double, double)[])[(.140, -.140), (-.140, .140)]) m.Add(Lathe(8, Cream, .004, (.034, .020), (.026, .290), (.040, .302, Adobe), (.040, .320), (.024, .324, Cream), (.022, .372)).Smooth(false).Move(x, 0, z), Onion(.027, Tint).Move(x, .374, z));
    m.Add(Arch(.086, .150, Mud.Shade, Cream).Move(-.020, .022, .118), Arch(.040, .080, GlowWindow, Cream).Move(-.105, .070, .116), Arch(.040, .080, GlowWindow, Cream).Move(.065, .070, .116));
    foreach (var z in (double[])[-.090, 0, .065]) m.Add(Arch(.034, .074, GlowWindow, Cream).Turn(90).Move(.116, .080, z - .015));
    return m.Add(Hull(Tint, .004, (-.090, .188, .112), (.050, .188, .112), (-.090, .196, .112), (.050, .196, .112), (-.090, .160, .178), (.050, .160, .178), (-.090, .168, .178), (.050, .168, .178)), Peg(.005, .150, Walnut, 0, 5).Move(-.086, .015, .172), Peg(.005, .150, Walnut, 0, 5).Move(.046, .015, .172));
  }

  // Kickoo: stilts and thatch -----------------------------------------------------------------------------------------------

  private static Mesh Thatch(double w, double h, double d, Paint roof) => Mesh.Of(
    Hull(roof, .010, (-w * .5, 0, -d * .5), (w * .5, 0, -d * .5), (-w * .5, 0, d * .5), (w * .5, 0, d * .5), (-w * .36, h * .55, -d * .27), (w * .36, h * .55, -d * .27), (-w * .36, h * .55, d * .27), (w * .36, h * .55, d * .27), (-w * .42, h, 0), (w * .42, h, 0)),
    Box(w * 1.04, h * .12, d * 1.04, Straw, .005).Lift(-h * .03), Tube([(-w * .50, h * 1.06, 0), (0, h * .98, 0), (w * .50, h * 1.06, 0)], [.014, .016, .014], Straw, 6));

  private static Mesh Stilts(double w, double d, double h) {
    var m = new Mesh();
    foreach (var x in (int[])[-1, 1]) foreach (var z in (int[])[-1, 1]) m.Add(Peg(.012, h, Walnut, 0, 6).Move(x * w / 2, 0, z * d / 2));
    return m;
  }

  private static Mesh KickooHouse() => Mesh.Of(
    Stilts(.170, .150, .060), Box(.220, .016, .200, Oak, .004).Lift(.052), Box(.160, .090, .140, Birch, .007).Lift(.066), Thatch(.240, .120, .220, Tint).Lift(.152),
    Door(.040, .066, Mud).Move(.020, .066, .071), Pane().Turn(90).Move(.082, .110, 0), Hull(Oak, .003, (-.010, .050, .100), (.050, .050, .100), (-.010, .060, .100), (.050, .060, .100), (-.010, 0, .150), (.050, 0, .150), (-.010, .008, .154), (.050, .008, .154)),
    Lathe(6, Leaf, 0, (.014, .066), (.020, .082), (.0, .115)).Smooth(false).Move(-.085, 0, .080));

  private static Mesh KickooHall() {
    var m = Mesh.Of(Stilts(.280, .270, .070), Stilts(.280, .01, .070), Box(.350, .018, .340, Oak, .005).Lift(.062), Box(.250, .120, .240, Birch, .008).Move(-.010, .078, -.015), Thatch(.370, .135, .350, Tint).Move(-.010, .192, -.015), Box(.130, .050, .120, Birch, .006).Move(-.010, .290, -.015), Thatch(.230, .130, .210, Tint).Move(-.010, .332, -.015));
    foreach (var x in (double[])[-.090, -.045, .045, .090]) m.Add(Block(.010, .115, .010, Oak, .002).Move(x - .010, .136, .106));
    m.Add(Arch(.058, .098, Mud.Shade, Oak).Move(-.010, .078, .106), Pane(.036, .040).Turn(90).Move(.116, .136, .040), Pane(.036, .040).Turn(90).Move(.116, .136, -.060));
    m.Add(Hull(Oak, .003, (-.055, .060, .165), (.035, .060, .165), (-.055, .072, .165), (.035, .072, .165), (-.055, 0, .220), (.035, 0, .220), (-.055, .010, .226), (.035, .010, .226)));
    foreach (var x in (double[])[-.135, .120]) m.Add(Peg(.009, .130, Walnut, 0, 6).Move(x, .078, .145), Lathe(7, Brass, .002, (.010, .205), (.022, .222)).Move(x, 0, .145), Rock(.020, .032, .020, 12, 3, GlowFire, .002).Move(x, .244, .145));
    // Carved mask over the door.
    return m.Add(Lathe(7, Crimson, .005, (.034, 0), (.026, .012)).Smooth(false).Scale(1, 1, 1.3).Tip(90).Move(-.010, .232, .156), Ball(.007, Cream, 6, 4).Move(-.021, .240, .170), Ball(.007, Cream, 6, 4).Move(.001, .240, .170));
  }

  // Vengir: basalt and spikes -----------------------------------------------------------------------------------------------------

  private static Mesh Spire(double r, double y, double h, Paint roof, int sides = 6) => Mesh.Of(Lathe(sides, roof, .005, (r * 1.22, y), (r * 1.14, y + .012), (r * .42, y + (h * .55)), (0, y + h)).Smooth(false));

  private static Mesh VengirHouse() {
    var m = Mesh.Of(Box(.190, .130, .180, Basalt, .010, .165, .155), Hull(Tint, .009, (-.110, .126, -.105), (.110, .126, -.105), (-.110, .126, .105), (.110, .126, .105), (0, .300, -.070), (0, .300, .070)));
    m.Add(Lathe(6, Basalt, .006, (.046, 0), (.038, .200)).Smooth(false).Move(.092, 0, .070), Spire(.040, .196, .140, Tint).Move(.092, 0, .070), Arch(.040, .080, GlowLava, Ink).Move(-.022, 0, .088), Block(.016, .036, .012, GlowFire, .002).Move(.092, .130, .108));
    foreach (var s in (int[])[-1, 1]) m.Add(Tube([(0, .286, s * .072), (0, .340, s * .100)], [.009, .002], Iron, 5));
    return m;
  }

  private static Mesh VengirHall() {
    var m = Mesh.Of(Box(.360, .024, .360, Ink, .008), Box(.220, .270, .220, Basalt, .014, .186, .186).Move(-.020, .020, -.020));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.140, -.140, .330), (.115, -.135, .270), (-.135, .115, .270), (.115, .115, .200)]) m.Add(Lathe(6, Basalt, .007, (.058, .020), (.046, h)).Smooth(false).Move(x, 0, z), Lathe(6, Ink, .004, (.056, h - .006), (.060, h + .018)).Smooth(false).Move(x, 0, z), Spire(.048, h + .014, h * .62, Tint).Move(x, 0, z), Block(.014, .050, .110, GlowFire, .002).Move(x, h * .72, z));
    m.Add(Hull(Tint, .010, (-.125, .285, -.125), (.085, .285, -.125), (-.125, .285, .085), (.085, .285, .085), (-.045, .420, -.045), (.005, .420, -.045), (-.045, .420, .005), (.005, .420, .005), (-.020, .490, -.020)));
    m.Add(Arch(.074, .130, GlowLava, Ink).Move(-.020, .022, .088));
    for (var i = -1; i <= 1; i++) m.Add(Cone(.009, .036, Iron, 5).Tip(180).Move(-.020 + (i * .022), .142, .100));
    foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(3, (-.020 + (s * .055), .170, .086), (-.020 + (s * .105), .195, .110), (-.020 + (s * .095), .255, .125)), [.015, .015, .014, .012, .009, .005, .001], Cream, 6));
    return m.Add(Block(.036, .052, .012, GlowFire, .003).Turn(90).Move(.078, .200, -.020));
  }

  // Elyrion: petals and bulbs ---------------------------------------------------------------------------------------------------------

  private static Mesh PetalRoof(double r, double h, Paint paint, double y) {
    var m = Lathe(8, paint, .004, (r * 1.18, 0), (r * 1.02, h * .10), (r * .62, h * .42), (r * .24, h * .78), (0, h)).Smooth(false)
      .Map(p => p.Y < h * .06 ? p + new V3(0, Math.Abs(Math.Sin((Math.Atan2(p.X, p.Z) * 4) + .4)) * h * .10, 0) : p)
      .Map(p => { var t = Math.Max(0, (p.Y / h) - .45); return new V3(p.X + (t * t * r * 1.3), p.Y, p.Z); });
    return m.Lift(y);
  }

  private static Mesh ElyrionHouse() => Mesh.Of(
    Lathe(10, Cream, .006, (.070, 0), (.092, .045), (.086, .110), (.060, .142)), PetalRoof(.108, .195, Tint, .110), Ball(.014, GlowSpirit, 7, 5).Move(.050, .302, 0),
    Arch(.038, .074, Violet.Shade, Lilac).Move(0, 0, .086), Lathe(8, GlowSpirit, 0, (.017, 0), (.014, .006)).Tip(90).Turn(62).Move(.080, .080, .043), Lathe(8, Lilac, 0, (.024, -.002), (.022, .003)).Tip(90).Turn(62).Move(.080, .080, .043),
    Toadstool(.022, .045, Magenta, Cream, 3, 3).Move(-.095, 0, .070), Lathe(8, Moss, .004, (.118, -.004), (.110, .010)).Smooth(false));

  private static Mesh ElyrionHall() {
    // A tree that was asked nicely to become a palace.
    var m = Mesh.Of(Lathe(10, Moss, .006, (.180, 0), (.170, .016)).Smooth(false), Tube(Curve(3, (0, .0, 0), (.022, .160, 0), (-.020, .320, 0), (.0, .430, 0)), [.110, .092, .080, .072, .066, .060, .056, .050, .046, .044], Birch, 10, smooth: false));
    foreach (var a in (double[])[20, 95, 170, 245, 320]) m.Add(Hull(Birch, .005, (-.020, .100, .060), (.020, .100, .060), (-.018, .0, .120), (.018, .0, .120), (0, 0, .172), (0, .040, .120)).Turn(a));
    m.Add(PetalRoof(.120, .190, Tint, .405), Ball(.018, GlowSpirit, 8, 5).Move(.060, .592, 0));
    foreach (var (a, y, k) in ((double, double, double)[])[(40, .175, 1.0), (165, .255, .82), (-60, .275, .78)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      m.Add(Mesh.Of(Lathe(9, Cream, .005, (.030, -.030), (.062, .0), (.060, .055), (.044, .075)), PetalRoof(.074, .125, Tint, .060), Lathe(7, GlowSpirit, 0, (.015, 0), (.012, .006)).Tip(90).Move(0, .032, .060)).Scale(k).Turn(a).Move(sin * (a == 165 ? .110 : .125), y, cos * (a == 165 ? .110 : .125)));
    }
    m.Add(Arch(.054, .105, Violet.Shade, Lilac).Turn(45).Move(.078, .014, .078), Lathe(8, GlowSpirit, 0, (.020, 0), (.016, .008)).Tip(90).Turn(45).Move(.0215, .345, .0380));
    return m.Add(Toadstool(.030, .060, Lilac, GlowSpirit, 5, 4).Move(.150, .012, -.060));
  }

  // XinXi: pagodas -----------------------------------------------------------------------------------------------------------------------

  /// <summary>Square roof whose corners sweep upwards. The steeper they do, the more it needs an edge, or its underside comes out on top.</summary>
  private static Mesh Eaves(double w, double h, Paint roof, double curl = .030, double top = .30, double edge = 0) {
    var rings = new List<V3[]>();
    foreach (var (k, y, c) in ((double, double, double)[])[.. edge > 0 ? [(.95, -edge, curl)] : (IEnumerable<(double, double, double)>)[], (1.0, 0, curl), (.80, h * .22, curl * .35), (.55, h * .60, 0), (top, h, 0)]) {
      var ring = new List<V3>();
      for (var side = 0; side < 4; side++) {
        for (var i = 0; i < 4; i++) {
          var t = -1 + (i * .5);
          ring.Add(new V3(t * w / 2 * k, y + (Math.Pow(Math.Abs(t), 3) * c), w / 2 * k * (1 + (.05 * Math.Abs(t)))).Rotate((0, 1, 0), side * 90));
        }
      }
      rings.Add([.. ring]);
    }
    return Loft(rings, roof).Repaint((_, n, p) => n.Y < -.5 ? p.Shade : p);
  }

  private static Mesh XinXiHouse() {
    var m = Mesh.Of(Box(.210, .018, .210, Granite, .005), Box(.140, .100, .140, Cream, .006).Lift(.018), Eaves(.260, .090, Tint).Lift(.112), Block(.090, .016, .090, Tint.Shade, .004).Lift(.204));
    foreach (var (x, z) in ((double, double)[])[(.072, .072), (-.072, .072), (.072, -.072)]) m.Add(Peg(.010, .100, Brick, 0, 6).Move(x, .016, z));
    m.Add(Fronts(() => Block(.146, .010, .010, Brick, .002), .072, .062), Lathe(10, GlowWindow, 0, (.026, 0), (.024, .008)).Tip(90).Turn(90).Move(.070, .080, 0), Door(.042, .070, Brick.Shade, Brick).Move(0, .018, .070));
    return m.Add(Ball(.014, Gold, 7, 5).Lift(.222));
  }

  private static Mesh XinXiHall() {
    var m = Mesh.Of(Box(.360, .024, .360, Granite, .008), Box(.300, .018, .300, Granite.Light, .006).Lift(.024));
    double y = .042;
    foreach (var (w, h, r) in ((double, double, double)[])[(.210, .105, .355), (.160, .080, .285), (.110, .066, .215)]) {
      m.Add(Box(w, h, w, Cream, .007).Lift(y));
      foreach (var (x, z) in ((int, int)[])[(1, 1), (-1, 1), (1, -1)]) m.Add(Peg(.012, h, Brick, 0, 6).Move(x * w * .5, y, z * w * .5));
      m.Add(Fronts(() => Block(w + .01, .011, .011, Brick, .002), w * .505, y + (h * .55)));
      foreach (var x in (int[])[-1, 1]) m.Add(Fronts(() => Pane(.024, .034, null, Brick), w * .5, y + (h * .62), x * w * .27));
      m.Add(Eaves(r, .075, Tint, .034, .40, .010).Lift(y + h - .004));
      y += h + .060;
    }
    m.Add(Arch(.060, .090, Brick.Shade, Brick).Move(0, .042, .108), Lathe(8, Gold, .003, (.026, y - .002), (.014, y + .020), (.022, y + .034), (.008, y + .060), (.014, y + .074), (0, y + .120)));
    foreach (var x in (int[])[-1, 1]) m.Add(Tube((x * .150, .176, .160), (x * .150, .130, .160), .003, Walnut, 4), Lathe(7, Crimson, .002, (.010, .092), (.018, .100, GlowFire), (.018, .122, Crimson), (.010, .132)).Move(x * .150, 0, .160));
    return m;
  }

  // Zebasi: round clay houses ----------------------------------------------------------------------------------------------------------------

  private static Mesh Rondavel(double r, double h, double roof, Paint band) {
    var m = Mesh.Of(Lathe(12, Clay, .005, (r * 1.02, 0, Clay), (r, h * .30, band), (r * .99, h * .46, Clay), (r * .97, h)), Lathe(12, Tint, .007, (r * 1.38, h - .012), (r * 1.34, h), (r * .72, h + (roof * .52)), (r * .10, h + roof)), Lathe(12, Straw, .003, (r * 1.40, h - .020), (r * 1.40, h - .008)), Lathe(8, Straw, .003, (r * .20, h + (roof * .86)), (r * .15, h + roof + .010), (0, h + roof + .040)));
    for (var i = 0; i < 12; i++) m.Add(Hull(Cream, 0, (-r * .12, h * .33, 0), (r * .12, h * .33, 0), (0, h * .44, 0), (0, h * .36, .004)).Move(0, 0, r * .966).Turn(i * 30));
    return m;
  }

  private static Mesh ZebasiHouse() => Mesh.Of(Rondavel(.082, .100, .120, Brick), Arch(.040, .072, Mud.Shade, Cream).Move(0, 0, .083), Lathe(8, Clay, .003, (.018, 0), (.026, .018), (.018, .040), (.022, .048)).Move(.100, 0, .070), Lathe(8, Adobe, .002, (.013, 0), (.020, .014), (.012, .030)).Move(.070, 0, .112));

  private static Mesh ZebasiHall() {
    var m = Mesh.Of(Lathe(12, Sand, .006, (.190, 0), (.182, .016)).Smooth(false), Rondavel(.130, .150, .185, Brick).Move(-.030, .012, -.030), Rondavel(.055, .180, .090, Mustard).Move(.115, .012, -.100), Rondavel(.050, .130, .080, Mustard).Move(-.115, .012, .110));
    m.Add(Arch(.060, .105, Mud.Shade, Cream).Turn(45).Move(.064, .012, .064));
    // Sun disc above the entrance.
    return m.Add(Plate(Star(11, .056, .040), .016, Gold, .004).Turn(45).Move(.098, .182, .098), Lathe(12, Brass, .002, (.034, 0), (.030, .008)).Tip(90).Turn(45).Move(.103, .182, .103), Lathe(8, Clay, .003, (.020, .014), (.030, .036), (.020, .060), (.025, .070)).Move(.140, 0, .030), Lathe(8, Adobe, .003, (.016, .014), (.024, .030), (.014, .050)).Move(.030, 0, .150));
  }

  // Luxidoor: domes, and gold wherever it stays on ----------------------------------------------------------------------------------------------------

  private static Mesh Onion(double r, Paint paint, int sides = 12) => Mesh.Of(
    Lathe(sides, paint, .003, (r * .78, 0), (r, r * .30), (r * 1.04, r * .60), (r * .88, r * .98), (r * .52, r * 1.34), (r * .20, r * 1.62), (0, r * 1.90)),
    Lathe(sides, Gold, .002, (r * .84, -.010), (r * .84, .004)).Smooth(false), Lathe(8, Gold, .001, (r * .10, r * 1.70), (r * .20, r * 1.90), (r * .08, r * 2.06), (0, r * 2.50)));

  private static Mesh Keyhole(double w, double h, Paint fill) {
    static (double, double)[] Outline(double w, double h) => [(-w * .40, 0), (w * .40, 0), (w * .40, h * .46), (w * .52, h * .62), (w * .40, h * .82), (0, h), (-w * .40, h * .82), (-w * .52, h * .62), (-w * .40, h * .46)];
    return Mesh.Of(Plate(Outline(w * 1.40, h * 1.16), .014, Gold, .003), Plate(Outline(w, h), .022, fill, .002));
  }

  private static Mesh Minaret(double h, double r = .026) => Mesh.Of(Lathe(8, Cream, .003, (r, 0), (r * .86, h * .74)).Smooth(false), Lathe(8, Gold, .002, (r * 1.30, h * .74), (r * 1.30, h * .78)).Smooth(false), Lathe(8, Cream.Light, .002, (r * .78, h * .78), (r * .74, h)).Smooth(false), Onion(r * 1.02, Tint, 8).Lift(h));

  private static Mesh LuxidoorHouse() => Mesh.Of(
    Box(.225, .018, .225, Granite, .005), Box(.180, .112, .180, Cream, .009).Lift(.018), Box(.194, .016, .194, Gold, .003).Lift(.128), Lathe(10, Cream, .003, (.066, .142), (.064, .166)).Smooth(false), Onion(.074, Tint).Lift(.166),
    Keyhole(.044, .078, Violet.Shade).Move(.034, .018, .092), Keyhole(.026, .046, GlowWindow).Move(-.044, .066, .092), Keyhole(.030, .052, GlowWindow).Turn(90).Move(.092, .062, -.010),
    // The awning of a shop: there is always something for sale.
    Hull(Tint, .003, (.020, .118, .090), (-.086, .118, .090), (.020, .092, .150), (-.086, .092, .150), (.020, .112, .090), (-.086, .112, .090), (.020, .086, .150), (-.086, .086, .150)).Move(-.006, 0, 0), Crate(.034).Move(-.046, .018, .124), Ball(.012, Pumpkin, 7, 5).Move(-.056, .058, .122), Ball(.012, Crimson, 7, 5).Move(-.036, .058, .128));

  private static Mesh LuxidoorHall() {
    var m = Mesh.Of(Box(.360, .024, .360, Granite, .007), Box(.330, .016, .330, Cream.Light, .004).Lift(.024), Box(.240, .165, .240, Cream, .010).Move(-.014, .040, -.014), Box(.256, .018, .256, Gold, .004).Move(-.014, .200, -.014));
    m.Add(Lathe(12, Cream, .004, (.100, .216), (.096, .256)).Smooth(false).Move(-.014, 0, -.014), Onion(.112, Tint, 16).Move(-.014, .256, -.014));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.142, -.142, .330), (.142, -.142, .300), (-.142, .142, .300), (.142, .142, .250)]) m.Add(Minaret(h).Move(x, .038, z));
    foreach (var turned in (bool[])[false, true]) {
      var front = Mesh.Of(Keyhole(.070, .124, Violet.Shade).Move(0, .040, .121));
      foreach (var s in (int[])[-1, 1]) front.Add(Keyhole(.028, .050, GlowWindow).Move(s * .078, .100, .121));
      m.Add(front.Turn(turned ? 90 : 0).Move(-.014, 0, -.014));
    }
    // A pool in front of the door, because there was room for one.
    return m.Add(Box(.100, .012, .046, Cream.Light, .003).Move(-.014, .038, .142), Box(.084, .004, .030, Sea.Light, .001).Move(-.014, .049, .142));
  }

  // Hoodrick: half-timbered -----------------------------------------------------------------------------------------------------------------------

  private static Mesh Timbered(double w, double h, double d) {
    var m = Box(w, h, d, Cream, .006);
    foreach (var turned in (bool[])[false, true]) {
      double span = turned ? d : w, face = (turned ? w : d) / 2;
      var frame = Mesh.Of(Block(span, .013, .010, Walnut, .002).Lift(.008), Block(span, .013, .010, Walnut, .002).Lift(h - .008));
      foreach (var x in (double[])[-.5, 0, .5]) frame.Add(Block(.014, h, .010, Walnut, .002).Move(x * (span - .012), h / 2, 0));
      foreach (var s in (int[])[-1, 1]) frame.Add(Hull(Walnut, .001, (s * span * .08, .010, -.004), (s * span * .08, .010, .004), (s * span * .15, .010, .004), (s * span * .15, .010, -.004), (s * span * .38, h - .012, -.004), (s * span * .38, h - .012, .004), (s * span * .45, h - .012, .004), (s * span * .45, h - .012, -.004)));
      m.Add(frame.Move(0, 0, face).Turn(turned ? 90 : 0));
    }
    return m;
  }

  private static Mesh HoodrickHouse() => Mesh.Of(
    Box(.190, .070, .170, Stone, .008), Timbered(.205, .080, .185).Lift(.068), Gable(.250, .140, .235, Tint, .011).Lift(.146), Block(.256, .012, .022, Walnut, .003).Lift(.284),
    Door(.044, .062).Move(-.035, 0, .087), Pane().Move(.050, .108, .096), Pane().Turn(90).Move(.106, .108, .042), Box(.038, .110, .038, Brick, .005).Move(.060, .210, -.045), Box(.046, .014, .046, Stone, .003).Move(.060, .318, -.045));

  private static Mesh HoodrickHall() {
    var m = Mesh.Of(Box(.360, .020, .360, Stone, .007), Box(.260, .090, .230, Stone, .010).Move(-.030, .018, -.040), Timbered(.280, .100, .250).Move(-.030, .106, -.040), Gable(.330, .170, .305, Tint, .013).Move(-.030, .204, -.040), Block(.338, .015, .026, Walnut, .004).Move(-.030, .374, -.040));
    // Round lookout tower with a conical hat.
    m.Add(Lathe(9, Stone, .006, (.066, .018), (.058, .240)).Smooth(false).Move(.115, 0, .095), Lathe(9, Walnut, .003, (.070, .236), (.074, .252)).Smooth(false).Move(.115, 0, .095), Lathe(9, Cream, .004, (.066, .250), (.064, .310)).Smooth(false).Move(.115, 0, .095), Lathe(9, Tint, .006, (.094, .304), (.088, .316), (.030, .420), (0, .485)).Smooth(false).Move(.115, 0, .095));
    m.Add(Pane(.024, .034).Turn(45).Move(.160, .282, .140), Pane(.024, .040, null, Stone.Shade).Turn(45).Move(.158, .140, .138), Arch(.062, .092, Mud.Shade, Walnut).Move(-.060, .018, .076), Pane().Move(-.115, .158, .088), Pane().Move(-.005, .158, .088), Pane().Turn(90).Move(.113, .158, -.100));
    return m.Add(Box(.050, .130, .050, Brick, .006).Move(-.105, .290, -.090), Box(.060, .016, .060, Stone, .003).Move(-.105, .418, -.090), Peg(.006, .070, Walnut, 0, 5).Move(.115, .480, .095), Pennant(.085, .045).Move(.118, .505, .095));
  }

  // AiMo: high monasteries --------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Cloister(double w, double h, double d, int windows) {
    var m = Mesh.Of(Box(w, h, d, Snow, .009, w * .90, d * .90), Box(w * .95, h * .20, d * .95, Brick, .006).Lift(h * .84), Box(w * 1.02, .014, d * 1.02, Gold, .004).Lift(h * 1.03));
    for (var i = 0; i < windows; i++) {
      var t = windows == 1 ? 0 : -.32 + (.64 * i / (windows - 1));
      m.Add(Pane(.018, .032, null, Ink).Move(t * w, h * .50, d * .476), Pane(.018, .032, null, Ink).Turn(90).Move(w * .476, h * .50, t * d));
    }
    return m;
  }

  private static Mesh AiMoHouse() => Mesh.Of(Cloister(.200, .130, .190, 2), Eaves(.220, .080, Tint, .018, .12).Lift(.142), Ball(.014, Gold, 7, 5).Lift(.228), Door(.036, .062, Brick, Ink).Move(0, 0, .096));

  private static Mesh AiMoHall() {
    var m = Mesh.Of(Box(.360, .040, .360, Stone, .010, .345, .345), Cloister(.300, .130, .290, 4).Lift(.036), Cloister(.215, .110, .205, 3).Move(-.020, .180, -.020), Eaves(.265, .055, Tint, .022, .56).Move(-.020, .300, -.020), Cloister(.120, .060, .115, 1).Move(-.020, .350, -.020), Eaves(.190, .100, Tint, .026, .10).Move(-.020, .418, -.020));
    m.Add(Lathe(8, Gold, .003, (.020, .514), (.010, .532), (.018, .548), (0, .585)).Move(-.020, 0, -.020), Door(.052, .088, Brick, Gold).Move(0, .036, .146));
    foreach (var x in (int[])[-1, 1]) m.Add(Lathe(8, Gold, .003, (.018, .176), (.018, .206), (.010, .222)).Move(x * .125, 0, .120));
    for (var i = 0; i < 3; i++) m.Add(Box(.120 - (i * .012), .014, .030, Granite, .004).Move(0, i * .0122, .196 - (i * .016)));
    return m;
  }

  // Quetzali: step pyramids -----------------------------------------------------------------------------------------------------------------------------------

  private static Mesh QuetzaliHouse() => Mesh.Of(Box(.220, .036, .210, Stone, .008, .205, .195), Box(.165, .095, .155, Adobe, .009, .152, .142).Lift(.036), Box(.172, .016, .162, Mint, .004).Lift(.092),
    Hull(Tint, .011, (-.115, .126, -.108), (.115, .126, -.108), (-.115, .126, .108), (.115, .126, .108), (-.058, .236, -.010), (.058, .236, -.010), (-.058, .236, .010), (.058, .236, .010)), Block(.128, .018, .030, Straw, .005).Lift(.238),
    Arch(.040, .066, Mud.Shade, Jungle).Move(0, .034, .076), Pane(.022, .030, null, Jungle).Turn(90).Move(.080, .088, 0));

  private static Mesh QuetzaliHall() {
    var m = new Mesh();
    for (var i = 0; i < 4; i++) {
      var w = .360 - (i * .066);
      m.Add(Box(w, .062, w, Adobe, .009, w * .94, w * .94).Lift(i * .060), Box(w * .955, .012, w * .955, Jungle, .003).Lift((i * .060) + .0485));
    }
    // Stairs on the two visible sides.
    foreach (var turned in (bool[])[false, true]) {
      var stairs = Hull(Cream, .003, (-.038, 0, .205), (.038, 0, .205), (-.034, .240, .085), (.034, .240, .085), (-.038, 0, .080), (.038, 0, .080));
      for (var i = 0; i < 7; i++) stairs.Add(Block(.070, .014, .020, Granite.Light, .003).Move(0, .018 + (i * .033), .194 - (i * .0165)));
      foreach (var s in (int[])[-1, 1]) stairs.Add(Hull(Stone, .004, (s * .040, 0, .212), (s * .054, 0, .212), (s * .036, .252, .086), (s * .050, .252, .086), (s * .040, 0, .080), (s * .054, 0, .080)));
      m.Add(stairs.Turn(turned ? 90 : 0));
    }
    m.Add(Box(.125, .080, .125, Cream, .007).Lift(.240), Hull(Tint, .009, (-.090, .316, -.090), (.090, .316, -.090), (-.090, .316, .090), (.090, .316, .090), (-.052, .390, -.024), (.052, .390, -.024), (-.052, .390, .024), (.052, .390, .024)));
    m.Add(Arch(.044, .062, GlowFire, Jungle).Move(0, .240, .062), Arch(.044, .062, GlowFire, Jungle).Turn(90).Move(.062, .240, 0));
    // Feather crest on the roof.
    for (var i = 0; i < 5; i++) m.Add(Plate([(-.011, 0), (.011, 0), (.018, .060), (0, .095), (-.018, .060)], i % 2 == 0 ? .010 : .0125, i % 2 == 0 ? Tint.Light : Gold, .003).Roll((i - 2) * -20).Turn(45).Move((i - 2) * .009, .384, (i - 2) * -.009));
    return m;
  }

  // Yadakk: yurts -------------------------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Yurt(double r, double h, double roof) {
    var m = Mesh.Of(Lathe(12, Cream, .005, (r, 0, Cream), (r, h * .60, Tint), (r, h * .84, Cream), (r * .99, h)), Lathe(12, Tint, .006, (r * 1.10, h - .006), (r * 1.06, h + .006), (r * .56, h + (roof * .66), Cream), (r * .22, h + roof)), Lathe(10, Oak, .003, (r * .24, h + roof - .004), (r * .24, h + roof + .012), (r * .12, h + roof + .020)));
    for (var i = 0; i < 12; i++) m.Add(Hull(Gold, 0, (0, h * .80, 0), (r * .09, h * .72, 0), (0, h * .64, 0), (-r * .09, h * .72, 0), (0, h * .72, .004)).Move(0, 0, r * 1.0).Turn((i * 30) + 15));
    return m;
  }

  private static Mesh YadakkHouse() => Mesh.Of(Yurt(.100, .080, .085), Door(.044, .068, Pumpkin, Walnut).Move(0, 0, .097), Peg(.007, .170, Walnut, 0, 5).Move(.110, 0, .060), Pennant(.070, .040, Tint).Move(.113, .128, .060), Crate(.036).Move(-.098, 0, .080));

  private static Mesh YadakkHall() {
    var m = Mesh.Of(Lathe(14, Oak, .005, (.195, 0), (.190, .028)).Smooth(false), Yurt(.158, .125, .130).Move(-.015, .026, -.015), Yurt(.062, .055, .055).Move(-.015, .280, -.015));
    m.Add(Door(.062, .096, Pumpkin, Gold).Turn(45).Move(.095, .026, .095), Hull(Oak, .003, (-.050, 0, .200), (.050, 0, .200), (-.050, .028, .165), (.050, .028, .165), (-.050, 0, .165), (.050, 0, .165)).Turn(45));
    // Spirit banners of horsehair.
    foreach (var (x, z) in ((double, double)[])[(.175, -.030), (-.030, .175)]) m.Add(Peg(.008, .330, Walnut, 0, 6).Move(x, .010, z), Lathe(8, Gold, .003, (.024, .328), (.018, .340), (0, .372)).Move(x, 0, z), Lathe(8, Ink, 0, (.030, .240), (.022, .300), (.014, .330)).Smooth(false).Move(x, 0, z).Wind(p => .3), Pennant(.090, .055).Move(x + .004, .160, z));
    return m;
  }

  // Polaris: ice ---------------------------------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Igloo(double r, double lift = 0) {
    var m = new Mesh();
    for (var ring = 0; ring < 4; ring++) {
      double e0 = ring * 20 * Math.PI / 180, e1 = (ring + 1) * 20 * Math.PI / 180;
      m.Add(Lathe(9, ring % 2 == 0 ? Snow : Ice, .005, (r * Math.Cos(e0), r * Math.Sin(e0)), ((r * Math.Cos(e1)) + .003, (r * Math.Sin(e1)) - .003)).Smooth(false).Turn(ring * 20));
    }
    return m.Add(Lathe(9, Tint, .004, (r * .30, r * .955), (r * .20, r * 1.10), (0, r * 1.22)).Smooth(false)).Lift(lift);
  }

  private static Mesh PolarisHouse() => Mesh.Of(Lathe(9, Snow, .004, (.122, 0), (.114, .010)).Smooth(false), Igloo(.100, .006), Tube([(0, .040, .060), (0, .037, .128)], [.044, .042], Snow, 8, smooth: false), Lathe(8, Ink.Shade, 0, (.029, 0), (.029, .004)).Tip(90).Move(0, .037, .127), Hull(Tint, .003, (-.034, .066, .124), (.034, .066, .124), (-.034, .084, .114), (.034, .084, .114), (0, .058, .136), (0, .080, .132)), Crystal(.016, .070, GlowFrost, 5).Move(.100, 0, .060), Crystal(.012, .050, Sky, 5).Roll(-16).Move(.122, 0, .038));

  private static Mesh PolarisHall() {
    var m = Mesh.Of(Lathe(8, Snow, .007, (.198, 0), (.186, .026)).Smooth(false));
    foreach (var (x, z, r, h, tint) in ((double, double, double, double, bool)[])[(-.020, -.020, .092, .330, true), (.090, -.105, .056, .240, true), (-.110, .085, .056, .240, true), (.105, .050, .040, .150, false), (-.130, -.120, .046, .280, false)]) {
      m.Add(Lathe(7, Ice, .007, (r, .020), (r * .80, h * .70), (r * .92, h * .74, Snow), (r * .92, h * .80, Ice)).Smooth(false).Move(x, 0, z));
      m.Add(Lathe(7, tint ? Tint : Sky, .005, (r * 1.02, h * .79), (r * .62, h * 1.06), (0, h * 1.62)).Smooth(false).Move(x, 0, z), Block(.014, .040, .012, GlowFrost, .002).Turn(45).Move(x + (r * .62), h * .55, z + (r * .62)));
    }
    m.Add(Arch(.062, .105, GlowFrost, Snow).Turn(45).Move(.050, .024, .050), Hull(Snow, .004, (-.050, .024, .070), (.050, .024, .070), (-.050, 0, .160), (.050, 0, .160), (-.050, 0, .070), (.050, 0, .070)).Turn(45));
    return m.Add(Crystal(.024, .110, GlowFrost, 5).Move(.150, .010, -.030), Crystal(.020, .090, Sky, 5).Roll(12).Move(-.040, .010, .160));
  }

  // Aquarion: shells and coral ----------------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Turret shell: rings shrinking around a leaning axis.</summary>
  private static Mesh Turret(double r, double h, Paint shell, Paint tip) {
    var profile = new List<Ring>();
    for (var i = 0; i < 6; i++) {
      var k = 1 - (i / 6.4);
      profile.Add(new Ring(r * k * .90, h * i / 6, i >= 4 ? tip : shell));
      profile.Add(new Ring(r * k, (h * i / 6) + (h * .085), i >= 4 ? tip : shell));
    }
    profile.Add(new Ring(0, h * 1.08));
    return Lathe(10, shell, 0, [.. profile]).Smooth(false).Map(p => new V3(p.X + (p.Y * p.Y * .35), p.Y, p.Z).Rotate((0, 1, 0), p.Y * 120));
  }

  private static Mesh AquarionHouse() => Mesh.Of(Lathe(10, Sand, .004, (.120, 0), (.112, .010)).Smooth(false), Turret(.100, .240, Cream, Tint).Lift(.006), Arch(.044, .072, Teal.Shade, Tint).Move(0, .006, .092), Lathe(8, GlowPearl, 0, (.015, 0), (.012, .007)).Tip(90).Turn(70).Move(.0785, .075, .0292),
    Tube([(-.100, 0, .060), (-.104, .060, .062)], [.012, .009], Coral, 6), Ball(.012, Coral.Light, 6, 4).Move(-.104, .064, .062), Tube([(-.100, .020, .060), (-.126, .050, .064)], [.009, .007], Coral, 5), Ball(.009, GlowPearl, 6, 4).Move(.095, .012, .080));

  private static Mesh AquarionHall() {
    var m = Mesh.Of(Lathe(12, Teal, .006, (.195, 0), (.184, .024)).Smooth(false), Turret(.135, .400, Cream, Tint).Move(-.030, .020, -.030));
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(.095, -.095, .052, .210), (-.110, .100, .050, .180)]) m.Add(Lathe(10, Mint, .004, (r, .020), (r * .84, h * .72)).Move(x, 0, z), Lathe(10, Tint, .004, (r * 1.02, h * .70), (r * 1.06, h * .80), (r * .80, h * 1.02), (r * .30, h * 1.16), (0, h * 1.20)).Move(x, 0, z), Ball(.014, GlowPearl, 7, 5).Move(x, h * 1.23, z), Block(.014, .036, .012, GlowPearl, .002).Turn(45).Move(x + (r * .68), h * .48, z + (r * .68)));
    m.Add(Arch(.066, .108, Teal.Shade, Gold).Turn(45).Move(.064, .022, .064));
    // Scallop fan over the door.
    for (var i = -2; i <= 2; i++) m.Add(Hull(i % 2 == 0 ? Tint : Cream, .004, (-.008, 0, 0), (.008, 0, 0), (-.020, .072, 0), (.020, .072, 0), (-.018, .070, .014), (.018, .070, .014), (0, .084, .004), (0, 0, .012)).Roll(i * -26).Tip(8).Move(0, 0, i % 2 == 0 ? .0015 : 0).Turn(45).Move(.068, .132, .068));
    foreach (var (x, z, h) in ((double, double, double)[])[(.150, .040, .11), (.030, .155, .09), (-.160, -.050, .13)]) m.Add(Tube([(x, .010, z), (x + .004, h, z)], [.014, .010], Coral, 6), Tube([(x, h * .45, z), (x + .030, h * .88, z)], [.010, .008], Coral, 5), Ball(.013, Coral.Light, 6, 4).Move(x + .004, h, z), Ball(.010, Coral.Light, 6, 4).Move(x + .031, h * .90, z));
    return m;
  }

  // Cymanti: gourds and caps -----------------------------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Gourd(double r, double h, int seed) {
    var m = Mesh.Of(Lathe(9, Olive, .005, (r * .72, 0, Olive), (r, h * .28), (r * .90, h * .60, Mud), (r * .70, h * .82)).Smooth(false).Whittle(r * .04, seed), Lathe(10, Tint, .006, (r * .66, h * .78, Cream.Shade), (r * 1.34, h * .80, Tint), (r * 1.36, h * .90), (r * .96, h * 1.14), (r * .42, h * 1.30), (0, h * 1.34)));
    foreach (var (a, k) in ((double, double)[])[(20, .82), (95, .70), (165, .85), (240, .72), (310, .80)]) m.Add(Ball(r * .17, GlowToxic, 7, 4).Scale(1, .4, 1).Aim((Math.Sin(a * Math.PI / 180) * k, .9, Math.Cos(a * Math.PI / 180) * k)).Move(Math.Sin(a * Math.PI / 180) * r * 1.30 * k, h * (1.345 - (k * k * .42)), Math.Cos(a * Math.PI / 180) * r * 1.30 * k));
    return m;
  }

  private static Mesh CymantiHouse() => Mesh.Of(Lathe(9, Moss, .004, (.116, 0), (.108, .008)).Smooth(false), Gourd(.084, .170, 3).Lift(.004), Arch(.040, .066, GlowToxic, Plum).Move(0, .006, .080), Lathe(7, GlowToxic, 0, (.015, 0), (.012, .006)).Tip(90).Turn(68).Move(.076, .080, .031), Toadstool(.024, .044, Magenta, Cream, 5, 3).Move(-.092, .004, .072));

  private static Mesh CymantiHall() {
    var m = Mesh.Of(Lathe(10, Moss, .006, (.199, -.008), (.184, .018)).Smooth(false).Whittle(.005, 4), Gourd(.122, .340, 7).Move(-.020, .012, -.020), Gourd(.060, .190, 9).Move(.115, .012, -.090), Gourd(.056, .160, 11).Move(-.115, .012, .105));
    m.Add(Arch(.062, .105, GlowToxic, Plum).Turn(45).Move(.062, .014, .062));
    foreach (var (a, y, r) in ((double, double, double)[])[(20, .180, .112), (75, .205, .106), (48, .245, .099)]) m.Add(Lathe(7, Plum, 0, (.024, 0), (.020, .008, GlowToxic), (.016, .006, GlowToxic)).Smooth(false).Tip(90).Turn(a).Move((Math.Sin(a * Math.PI / 180) * r) - .020, y, (Math.Cos(a * Math.PI / 180) * r) - .020));
    // Stinger horns guarding the gate.
    foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(3, (s * .062, .006, .135), (s * .092, .080, .150), (s * .050, .150, .165)), [.018, .017, .015, .013, .010, .006, .001], Cream, 6).Turn(45));
    return m.Add(Toadstool(.034, .060, Magenta, Cream, 6, 4).Move(.140, .014, .060));
  }

  // Ground, walls and rewards -----------------------------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Paved square with a rim in the owner's color. Replaces the grass of the tile.</summary>
  private static Mesh Plaza() {
    static (double, double)[] Square(double s, double c) => [(s, c), (c, s), (-c, s), (-s, c), (-s, -c), (-c, -s), (c, -s), (s, -c)];
    var m = Mesh.Of(Slab(Square(.462, .40), .014, Tint, .005), Slab(Square(.424, .37), .020, Granite, .005));
    var dice = new Dice(6);
    var laid = new List<(double X, double Z, double W, double D, int Up)>();
    for (var i = 0; i < 30; i++) {
      double x = dice.Range(-.37, .37), z = dice.Range(-.37, .37);
      if (Math.Abs(x) + Math.Abs(z) > .70) continue;
      double w = dice.Range(.05, .10), d = dice.Range(.04, .07);
      var straight = dice.Next() < .5;
      // Whoever has laid them wasn't in the mood for measuring: where there is one already, the next one lies on top of it.
      var (wide, deep) = straight ? (w, d) : (d, w);
      var up = laid.Where(o => Math.Abs(o.X - x) < (o.W + wide) / 2 && Math.Abs(o.Z - z) < (o.D + deep) / 2).Select(o => o.Up + 1).DefaultIfEmpty(0).Max();
      laid.Add((x, z, wide, deep, up));
      m.Add(Box(w, .0045, d, i % 3 == 0 ? Granite.Shade : Granite.Light, .002).Turn(straight ? 0 : 90).Move(x, .0195 + (up * .0012), z));
    }
    return m;
  }

  private static Mesh Wall() {
    var m = new Mesh();
    const double E = .462;
    for (var side = 0; side < 4; side++) {
      var wall = Mesh.Of(Box(.840, .110, .046, Stone, .008, .840, .038), Block(.840, .014, .056, Granite, .004).Lift(.108));
      for (var i = 0; i < 7; i++) wall.Add(Box(.062, .038, .040, Stone.Light, .007).Move(-.348 + (i * .116), .112, 0));
      foreach (var (x, y) in ((double, double)[])[(-.30, .050), (-.12, .072), (.09, .040), (.27, .066), (.18, .085), (-.22, .030)]) wall.Add(Block(.050, .020, .048, Stone.Light, .004).Move(x, y, 0));
      m.Add(wall.Move(0, 0, E).Turn(side * 90));
      m.Add(Mesh.Of(Lathe(8, Stone, .008, (.076, 0), (.064, .175)).Smooth(false), Lathe(8, Granite, .004, (.076, .172), (.078, .190)).Smooth(false), Lathe(8, Tint, .007, (.092, .188), (.086, .200), (.020, .300)).Smooth(false), Ball(.012, Gold, 7, 5).Lift(.306)).Move(E - .012, 0, E - .012).Turn(side * 90));
    }
    // Gate in the middle of the two visible sides.
    foreach (var turned in (bool[])[false, true]) m.Add(Mesh.Of(Box(.150, .165, .070, Stone, .008), Arch(.080, .115, Walnut, Granite).Move(0, 0, .036), Box(.166, .018, .082, Granite, .004).Lift(.160), Plate([(-.026, 0), (.026, 0), (.026, -.050), (0, -.068), (-.026, -.050)], .010, Tint, .003).Move(0, .168, .046)).Move(0, 0, E).Turn(turned ? 90 : 0));
    return m;
  }

  /// <summary>Workshop reward: a gear, a chimney and lots of hammering.</summary>
  private static Mesh Workshop() {
    var gear = Enumerable.Range(0, 32).Select(i => { var a = (i + .5) * Math.Tau / 32; var r = i % 4 < 2 ? .060 : .046; return (Math.Sin(a) * r, Math.Cos(a) * r); }).ToArray();
    return Mesh.Of(Box(.190, .100, .150, Brick, .008), Gable(.220, .075, .190, Tint, .010).Lift(.098), Box(.040, .160, .040, Stone, .005).Move(-.060, .080, -.040), Lathe(8, GlowFire, 0, (.012, .241), (0, .243)).Move(-.060, 0, -.040),
      Plate(gear, .022, Brass, .004).Turn(90).Move(.104, .100, .010), Lathe(8, Iron, .002, (.018, 0), (.015, .018)).Tip(90).Turn(90).Move(.108, .100, .010), Arch(.050, .070, GlowFire, Stone).Move(.0, 0, .076));
  }

  private static Mesh Bloom(Paint petals) => Lathe(6, Moss, 0, (.0040, .010, Moss), (.0030, .0225, petals), (.012, .024, petals), (.009, .030));

  private static Mesh Park() => Mesh.Of(Lathe(12, Granite, .005, (.120, 0), (.114, .014, Leaf)).Smooth(false), Lathe(10, Granite.Light, .004, (.052, .012), (.048, .034), (.040, .034, Sea), (.038, .028)), Lathe(8, Granite.Light, .003, (.012, .026), (.010, .064), (.026, .074), (.024, .080)), Ball(.012, Sky, 7, 5).Lift(.090),
    Peg(.007, .050, Mud, 0, 5).Move(-.075, .012, -.040), Rock(.040, .038, .040, 16, 3, Leaf, .003).Soften().Move(-.075, .085, -.040), Peg(.006, .040, Mud, 0, 5).Move(.070, .012, -.055), Rock(.032, .034, .032, 16, 5, Moss, .003).Soften().Move(.070, .072, -.055),
    Bloom(Rose).Move(.070, 0, .050), Bloom(Gold).Move(-.060, 0, .065), Bloom(Crimson).Move(.020, 0, .092));

  /// <summary>How high the middle of the coat of arms is on the pole of the capital, how large it is there, and how far it leans back.</summary>
  private const double CREST_UP = .465, CREST_SIZE = .300, CREST_LEAN = 28;

  /// <summary>
  /// A point on the part of the pole that leans back: so far above the middle of the coat of arms, and so far in front of the wood. The knee is
  /// hidden behind the plaque.
  /// </summary>
  private static V3 Leaning(double up, double front, double lean) {
    var (sin, cos) = Math.SinCos(lean * Math.PI / 180);
    const double KNEE = -.170;
    return (0, CREST_UP + (up * cos) + (front * sin), ((KNEE - up) * sin) + (front * cos));
  }

  /// <summary>
  /// Golden star on a pole: this city is the capital, and whose it is hangs below the star. The game puts the plaque there. It leans back, because
  /// the player looks down on it. The pole is only as high as the gap that it has to fit into: at the left edge of the square nothing covers the
  /// crest, and it covers nobody who stands on the tiles behind. Behind the hall it would hang in front of them like an apron.
  /// </summary>
  private static Mesh CapitalPole(double lean) {
    const double BAR = .186, TOP = .236;
    var knee = Leaning(-.170, 0, lean);
    var m = Mesh.Of(
      Lathe(8, Granite, .005, (.052, 0), (.040, .030)).Smooth(false),
      Tube([(0, .020, 0), (0, knee.Y - .030, 0), Leaning(-.140, 0, lean), Leaning(TOP, 0, lean)], [.0165, .0155, .0150, .0135], Walnut, 8));
    // A yoke with two cords: the plaque hangs from it.
    var top = Mesh.Of(Block(.250, .019, .019, Walnut, .004).Move(0, BAR, .010), Lathe(8, Gold, .002, (.020, TOP - .010), (.020, TOP + .006)).Smooth(false), Peg(.0085, .050, Gold, 0, 6).Lift(TOP), Plate(Star(5, .080, .039), .034, Gold, .009).Lift(TOP + .072));
    foreach (var s in (int[])[-1, 1]) top.Add(Ball(.0140, Gold, 7, 5).Move(s * .128, BAR, .010), Tube([(s * .088, BAR - .004, .012), (s * .088, .108, .015)], [.0045], Cream, 4));
    // On an upright pole a peg holds the lower end of the plaque away from the wood: it still looks up to the player.
    if (lean == 0) top.Add(Tube([(0, -.032, 0), (0, -.032, .058)], [.0085], Walnut, 7), Ball(.0120, Walnut.Light, 7, 5).Move(0, -.032, .056));
    m.Add(top.Tip(-lean).Move(Leaning(0, 0, lean)));
    return m.Turn(45);
  }
}
