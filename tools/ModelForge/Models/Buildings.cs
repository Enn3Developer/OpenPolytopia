using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// Buildings and temples, about 0.8 tiles wide, main front towards +Z and side front towards +X (the two sides
/// the player sees). Tinted parts take the owner's color. Things on water have the waterline at y = 0.
/// </summary>
public static class Buildings {
  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("farm", Farm), ("windmill", Windmill), ("windmill_sails", WindmillSails), ("lumber_hut", LumberHut), ("sawmill", Sawmill), ("mine", Mine), ("forge", Forge),
      ("market", Market), ("sanctuary", Sanctuary), ("field_temple", FieldTemple), ("forest_temple", ForestTemple), ("mountain_temple", MountainTemple),
      ("ruin", Ruin), ("ice_bank", IceBank), ("fungi_1", () => Fungi(1)), ("fungi_2", () => Fungi(2)), ("fungi_3", () => Fungi(3)), ("mycelium", Mycelium), ("embassy", Embassy), ("village", Village),
    ]) yield return new Model("buildings/" + name, build()) { Grounded = name != "windmill_sails", Wades = name is not ("windmill_sails" or "mine" or "mountain_temple" or "embassy" or "village") };
    foreach (var (name, build) in ((string, Func<Mesh>)[])[("port", Port), ("water_temple", WaterTemple), ("ocean_temple", OceanTemple), ("ice_temple", IceTemple), ("outpost", Outpost), ("algae", Algae), ("clathrus", Clathrus), ("aqua_farm", AquaFarm), ("atoll", Atoll)])
      yield return new Model("buildings/" + name, build()) { Grounded = false };
  }

  internal static Mesh Door(double w, double h, Paint? frame = null) => Mesh.Of(Box(w * 1.4, h * 1.12, .018, frame ?? Walnut, .004), Box(w, h, .026, Mud.Shade, .004), Ball(.007, Brass, 6, 4).Move(w * .28, h * .48, .015));
  internal static Mesh Window(double w = .044, double h = .052, Paint? glass = null) => Mesh.Of(Block(w * 1.42, h * 1.36, .014, Walnut, .003), Block(w, h, .022, glass ?? GlowWindow, .003), Block(w * .16, h, .026, Walnut, .001));

  private static Mesh LogPile(int rows, double length = .16, double r = .026) {
    var m = new Mesh();
    for (var row = 0; row < rows; row++) {
      for (var i = 0; i < rows - row; i++) {
        m.Add(Lathe(8, Oak, .003, (r, -length / 2, Birch), (r * .99, (-length / 2) + .004, Oak), (r, length / 2)).Repaint((_, n, p) => Math.Abs(n.Y) > .9 ? Birch : p).Tip(90).Move((i - ((rows - row - 1) / 2.0)) * r * 2.02, r + (row * r * 1.75), 0));
      }
    }
    return m;
  }

  private static Mesh Fence(double length, int posts, Paint? wood = null) {
    var w = wood ?? Birch;
    var m = Mesh.Of(Block(length, .018, .012, w, .003).Lift(.060), Block(length, .018, .012, w, .003).Lift(.030));
    for (var i = 0; i < posts; i++) m.Add(Box(.022, .090, .022, w.Shade, .005, .014, .014).Move(-(length / 2) + (length * i / (posts - 1)), 0, 0));
    return m;
  }

  private static Mesh Farm() {
    // Ploughed bed; the crop of the biome is planted on it by the game.
    var m = Box(.86, .030, .86, Mud, .010);
    for (var i = 0; i < 6; i++) m.Add(Hull(Mud.Light, .004, (-.345 + (i * .138) - .040, .028, -.385), (-.345 + (i * .138) + .040, .028, -.385), (-.345 + (i * .138) - .040, .028, .385), (-.345 + (i * .138) + .040, .028, .385), (-.345 + (i * .138), .052, -.370), (-.345 + (i * .138), .052, .370)));
    m.Add(Fence(.86, 6).Move(0, .02, -.430), Fence(.86, 6).Turn(90).Move(-.430, .02, 0));
    // Scarecrow wearing the owner's shirt.
    var crow = Mesh.Of(Peg(.012, .30, Walnut, 0, 6), Block(.230, .018, .018, Walnut, .003).Lift(.205),
      Lathe(8, Tint, .005, (.060, .115), (.046, .180), (.040, .230), (.018, .240)).Smooth(false), Tube((-.105, .205, 0), (.105, .205, 0), .026, Tint, 7),
      Ball(.046, Straw, 10, 7).Lift(.280), Lathe(12, Mustard, .004, (.080, .300, Mustard), (.080, .308, Mustard), (.040, .316, Brick), (.038, .335, Mustard), (.022, .365)).Tip(-8));
    foreach (var s in (int[])[-1, 1]) crow.Add(Ball(.007, Ink, 6, 4).Move(s * .016, .287, .043), Cone(.020, .050, Straw, 6).Roll(s * -90).Move(s * .100, .205, 0));
    return m.Add(crow.Turn(45).Move(-.275, .03, -.275));
  }

  private static Mesh Windmill() {
    var m = Mesh.Of(Lathe(8, Granite, .008, (.215, 0), (.205, .050)).Smooth(false),
      Lathe(8, Cream, .010, (.170, .050), (.118, .420)).Smooth(false), Lathe(8, Walnut, .005, (.172, .195), (.176, .218)).Smooth(false),
      Lathe(8, Tint, .010, (.158, .412), (.150, .432), (.020, .585)).Smooth(false), Ball(.020, Brass, 8, 5).Lift(.590));
    m.Add(Door(.058, .105).Move(0, .052, .152), Window().Tip(-8).Move(0, .285, .134), Window().Tip(-8).Move(0, .285, .134).Turn(-90), Window().Tip(-8).Move(0, .140, .148).Turn(-45));
    // Hub shaft; the turning sails are a separate model.
    m.Add(Lathe(8, Walnut, .003, (.022, 0), (.020, .070)).Tip(90).Move(0, .425, .115));
    foreach (var (x, z, k) in ((double, double, double)[])[(.130, .175, 1.0), (.175, .120, .85), (-.150, .165, .9)]) m.Add(Lathe(7, Birch, .003, (.030 * k, 0), (.038 * k, .028 * k), (.026 * k, .055 * k), (.012 * k, .062 * k), (.020 * k, .074 * k)).Smooth(false).Move(x, .0, z));
    return m.Turn(45);
  }

  /// <summary>Four cloth sails spinning around Z, origin in the hub.</summary>
  private static Mesh WindmillSails() {
    var m = Mesh.Of(Lathe(8, Brass, .004, (.034, 0), (.026, .026)).Tip(90));
    for (var i = 0; i < 4; i++) {
      var sail = Mesh.Of(Block(.016, .310, .014, Walnut, .003).Lift(.170), Plate([(.006, .070), (.078, .070), (.086, .310), (.006, .310)], .010, Cream, .003).Move(0, 0, .004));
      foreach (var y in (double[])[.085, .165, .245, .305]) sail.Add(Block(.088, .009, .012, Walnut, .002).Move(.046, y, .010));
      sail.Add(Plate([(.010, .185), (.082, .185), (.084, .235), (.010, .235)], .013, Tint, .002).Move(0, 0, .0045));
      m.Add(sail.Turn(6).Roll(i * 90).Move(0, 0, .016));
    }
    return m;
  }

  private static Mesh LogWall(double w, double d, int courses, double r = .021) {
    var m = new Mesh();
    for (var i = 0; i < courses; i++) {
      var y = r + (i * r * 1.8);
      foreach (var s in (int[])[-1, 1]) {
        m.Add(Lathe(7, Oak, 0, (r, -(w / 2) - .022), (r, (w / 2) + .022)).Repaint((_, n, p) => Math.Abs(n.Y) > .9 ? Birch : p).Roll(90).Move(0, y, s * d / 2));
        m.Add(Lathe(7, Oak.Shade, 0, (r, -(d / 2) - .022), (r, (d / 2) + .022)).Repaint((_, n, p) => Math.Abs(n.Y) > .9 ? Birch : p).Tip(90).Move(s * w / 2, y + (r * .9), 0));
      }
    }
    return m;
  }

  private static Mesh LumberHut() {
    var m = Mesh.Of(LogWall(.300, .240, 5), Box(.290, .185, .230, Walnut, .004),
      Hull(Oak, .008, (-.150, .190, -.120), (-.150, .190, .120), (-.150, .325, 0), (.150, .190, -.120), (.150, .190, .120), (.150, .325, 0)),
      Gable(.390, .165, .350, Tint, .014).Lift(.192), Block(.400, .022, .034, Walnut, .005).Lift(.352));
    // Plank lines on the roof.
    foreach (var x in (double[])[-.130, -.045, .045, .130]) foreach (var s in (int[])[-1, 1]) m.Add(Hull(Tint.Shade, .001, (x - .005, .200, s * .172), (x + .005, .200, s * .172), (x - .005, .344, s * .012), (x + .005, .344, s * .012), (x, .190, s * .160)));
    m.Add(Door(.070, .125).Move(.040, .0, .142), Window().Move(-.080, .115, .144), Box(.055, .130, .055, Granite, .008).Move(-.085, .270, -.060), Box(.066, .020, .066, Granite.Shade, .005).Move(-.085, .395, -.060));
    m.Move(-.115, 0, -.130);
    m.Add(LogPile(3, .190).Turn(90).Move(.230, 0, -.110));
    // Stump, axe, chips.
    m.Add(Lathe(9, Mud, .006, (.062, 0), (.054, .062)).Smooth(false).Repaint((_, n, p) => n.Y > .9 ? Birch : p).Move(.120, 0, .200), Axe(.20).Roll(-32).Tip(12).Move(.160, .130, .205));
    foreach (var (x, z, a) in ((double, double, double)[])[(.045, .235, 20), (.190, .255, 70), (.070, .140, 130)]) m.Add(Box(.036, .010, .018, Birch, .002).Turn(a).Move(x, 0, z));
    return m;
  }

  private static Mesh Sawmill() {
    var m = Box(.660, .028, .480, Granite, .008).Move(-.030, 0, -.090);
    foreach (var x in (double[])[-.270, .210]) foreach (var z in (double[])[-.260, .080]) m.Add(Box(.036, .300, .036, Walnut, .006).Move(x, .020, z), Hull(Walnut, .004, (x, .250, z - .012), (x, .250, z + .012), (x + (x < 0 ? .070 : -.070), .315, z - .012), (x + (x < 0 ? .070 : -.070), .315, z + .012), (x, .285, z - .012), (x, .285, z + .012)));
    m.Add(Block(.560, .030, .034, Walnut, .005).Move(-.030, .325, .080), Block(.560, .030, .034, Walnut, .005).Move(-.030, .325, -.260));
    m.Add(Gable(.640, .150, .470, Tint, .014).Move(-.030, .335, -.090), Block(.650, .024, .036, Walnut, .005).Move(-.030, .482, -.090));
    foreach (var x in (double[])[-.250, -.105, .045, .190]) foreach (var s in (int[])[-1, 1]) m.Add(Hull(Cream, .001, (x - .030, .343, (s * .229) - .090), (x + .030, .343, (s * .229) - .090), (x - .030, .476, (s * .018) - .090), (x + .030, .476, (s * .018) - .090), (x, .338, (s * .20) - .090)));
    // Bench, blade and the log being cut.
    m.Add(Box(.330, .075, .130, Oak, .008).Move(-.050, .028, -.060), Lathe(9, Oak, .003, (.040, -.170), (.040, .110)).Repaint((_, n, p) => Math.Abs(n.Y) > .9 ? Birch : p).Roll(90).Move(-.070, .140, -.060));
    m.Add(Plate(Star(12, .096, .078), .012, Steel, .003).Move(.075, .130, -.060), Lathe(8, Brass, .003, (.022, 0), (.022, .022)).Tip(90).Move(.075, .130, -.062));
    for (var i = 0; i < 4; i++) m.Add(Box(.300, .020, .075, i % 2 == 0 ? Birch : Birch.Light, .004).Turn((i % 2 * 5) - 2).Move(.010, i * .021, .285));
    m.Add(LogPile(3, .180, .029).Move(-.320, .0, .220), Rock(.062, .030, .056, 12, 4, Birch, .004, .1, 0).Move(.255, .028, -.010));
    return m;
  }

  /// <summary>Entrance at the foot of the mountain, sitting where the climbing ledge is.</summary>
  private static Mesh Mine() {
    var m = Mesh.Of(Rock(.250, .250, .205, 24, 6, Stone, .012, .08, 0).Move(.020, 0, -.030));
    // Timber portal with darkness behind.
    m.Add(Plate([(-.092, 0), (.092, 0), (.080, .175), (-.080, .175)], .030, Ink.Shade, .003).Move(0, 0, .150));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Oak, .007, (s * .086, 0, .148), (s * .124, 0, .148), (s * .086, 0, .192), (s * .124, 0, .192), (s * .070, .185, .148), (s * .106, .185, .148), (s * .070, .185, .192), (s * .106, .185, .192)));
    m.Add(Block(.262, .042, .050, Oak, .008).Move(0, .202, .172), Block(.300, .018, .064, Walnut, .005).Move(0, .232, .172));
    m.Add(Plate([(-.040, 0), (.040, 0), (.040, -.058), (0, -.082), (-.040, -.058)], .012, Tint, .004).Move(0, .222, .206), Plate(Star(4, .020, .007), .008, Gold, .002).Move(0, .188, .213));
    // Lantern, rails and the cart full of ore.
    m.Add(Lathe(6, Brass, .002, (.014, .130), (.017, .138, GlowFire), (.017, .166, Brass), (.006, .180)).Smooth(false).Move(.118, 0, .205));
    foreach (var s in (int[])[-1, 1]) m.Add(Block(.012, .012, .240, Iron, .003).Move(s * .048, .014, .285));
    for (var i = 0; i < 5; i++) m.Add(Box(.135, .010, .022, Walnut, .002).Move(0, 0, .190 + (i * .046)));
    var cart = Mesh.Of(Hull(Iron, .008, (-.050, .034, -.062), (.050, .034, -.062), (-.050, .034, .062), (.050, .034, .062), (-.066, .100, -.082), (.066, .100, -.082), (-.066, .100, .082), (.066, .100, .082)), Box(.140, .012, .172, Walnut, .003).Lift(.096));
    foreach (var x in (double[])[-.050, .050]) foreach (var z in (double[])[-.040, .040]) cart.Add(Lathe(9, Ink, .002, (.022, 0), (.022, .010)).Roll(90).Move(x + .005, .032, z));
    foreach (var (x, z, r, seed) in ((double, double, double, int)[])[(-.022, -.030, .034, 1), (.026, -.010, .031, 2), (-.010, .035, .033, 3), (.028, .042, .024, 4), (0, 0, .036, 5)]) cart.Add(Rock(r, r, r, 12, seed, seed % 2 == 0 ? Stone : Gold, .003).Move(x, .112 + (seed == 5 ? .022 : 0), z));
    return m.Add(cart.Move(0, .016, .300)).Turn(45).Move(.060, 0, .060);
  }

  private static Mesh Forge() {
    var m = Box(.640, .032, .560, Granite, .009);
    // Furnace: tapered stone mass with a glowing mouth.
    m.Add(Box(.300, .230, .270, Stone, .016, .235, .205).Move(-.130, .030, -.120), Box(.130, .280, .120, Stone, .012, .105, .098).Move(-.130, .250, -.120), Box(.150, .030, .140, Granite.Shade, .007).Move(-.130, .515, -.120));
    m.Add(Lathe(8, GlowLava, 0, (.040, .546), (.026, .552)).Move(-.130, 0, -.120));
    m.Add(Plate([(-.062, 0), (.062, 0), (.062, .070), (.036, .112), (-.036, .112), (-.062, .070)], .024, GlowFire, .003).Tip(-6).Move(-.130, .062, .010), Plate([(-.086, -.012), (-.062, -.012), (-.062, .070), (-.036, .112), (.036, .112), (.062, .070), (.062, -.012), (.086, -.012), (.086, .082), (.050, .140), (-.050, .140), (-.086, .082)], .034, Iron, .005).Tip(-6).Move(-.130, .062, .012));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.250, .110, -.030), (-.020, .160, -.060), (-.235, .185, -.080), (-.028, .085, -.020)]) m.Add(Rock(.030, .024, .026, 10, (int)(y * 100), Stone.Light, .004).Move(x, y, z));
    // Awning in the owner's colors over the workbench, anvil out front in the open.
    foreach (var (x, z) in ((double, double)[])[(.300, .060), (.300, -.250), (.075, .060)]) m.Add(Peg(.013, x > .2 ? .285 : .320, Walnut, 0, 6).Move(x, .030, z));
    m.Add(Hull(Tint, .009, (.045, .345, -.270), (.045, .345, .090), (.045, .365, -.270), (.045, .365, .090), (.335, .290, -.270), (.335, .290, .090), (.335, .310, -.270), (.335, .310, .090)));
    foreach (var z in (double[])[-.200, -.090, .020]) m.Add(Hull(Cream, .002, (.050, .368, z - .026), (.050, .368, z + .026), (.337, .313, z - .026), (.337, .313, z + .026), (.19, .334, z)));
    m.Add(Box(.160, .110, .090, Oak, .007).Move(.200, .030, -.120), Sword(.18, .036).Tip(86).Turn(70).Move(.150, .152, -.120));
    m.Add(Lathe(9, Mud, .005, (.062, .030), (.054, .100)).Move(.060, 0, .185));
    m.Add(Hull(Iron, .007, (-.036, .100, -.026), (.036, .100, -.026), (-.036, .100, .026), (.036, .100, .026), (-.026, .128, -.020), (.026, .128, -.020), (-.026, .128, .020), (.026, .128, .020)).Move(.060, 0, .185), Hull(Iron.Light, .006, (-.062, .128, -.030), (-.062, .128, .030), (.050, .128, -.030), (.050, .128, .030), (-.062, .158, -.030), (-.062, .158, .030), (.050, .158, -.030), (.050, .158, .030), (.112, .152, 0)).Move(.060, 0, .185));
    m.Add(Block(.026, .012, .130, GlowFire, .002).Turn(35).Move(.050, .166, .185), Barrel(.046, .105).Move(-.255, .030, .190), Lathe(9, Sea, 0, (.038, .134), (.0, .136)).Move(-.255, 0, .190));
    m.Add(Mesh.Of(Peg(.009, .130, Oak, 0, 6), Block(.066, .036, .036, Iron, .005).Lift(.130)).Roll(-38).Move(.180, .036, .215));
    return m;
  }

  internal static Mesh Stall(Paint cloth, double w = .270, double d = .200) {
    var m = Box(w, .085, d * .62, Oak, .007).Move(0, 0, d * .10);
    foreach (var x in (double[])[-.5, .5]) foreach (var z in (double[])[-.5, .5]) m.Add(Peg(.010, z > 0 ? .205 : .250, Walnut, 0, 6).Move(x * w * .96, 0, z * d));
    var stripes = 5;
    for (var i = 0; i < stripes; i++) {
      double x0 = (-.54 + (1.08 * i / stripes)) * w, x1 = (-.54 + (1.08 * (i + 1) / stripes)) * w;
      var paint = i % 2 == 0 ? cloth : Cream;
      m.Add(Hull(paint, .004, (x0, .250, -d * .56), (x1, .250, -d * .56), (x0, .266, -d * .56), (x1, .266, -d * .56), (x0, .198, d * .62), (x1, .198, d * .62), (x0, .214, d * .62), (x1, .214, d * .62)));
      // Scalloped edge.
      m.Add(Plate([(x0 + .002, .206), (x0 + .002, .182), ((x0 + x1) / 2, .164), (x1 - .002, .182), (x1 - .002, .206)], .010, paint, .003).Move(0, 0, d * .62));
    }
    return m;
  }

  private static Mesh Market() {
    var m = Box(.820, .022, .740, Sand, .007);
    foreach (var (x, z) in ((double, double)[])[(-.27, .24), (-.10, .30), (.05, .20), (.22, .29), (.32, .08), (.18, .10), (.05, -.02), (-.30, .06)]) m.Add(Box(.100, .006, .080, Sand.Light, .003).Turn(x * 40).Move(x, .021, z));
    var left = Stall(Tint).Move(-.215, .022, -.175);
    foreach (var (x, p) in ((double, Paint)[])[(-.085, Crimson), (0, Mustard), (.085, Leaf)]) {
      left.Add(Box(.066, .024, .062, Birch, .004).Move(-.215 + x, .107, -.130));
      foreach (var (dx, dz) in ((double, double)[])[(-.014, -.012), (.014, -.010), (0, .014)]) left.Add(Ball(.016, p, 7, 5).Move(-.215 + x + dx, .138, -.130 + dz));
    }
    var right = Stall(Tint, .240, .190);
    right.Add(Lathe(8, Violet, .003, (.022, .085), (.032, .105), (.020, .135), (.012, .142), (.018, .152)).Move(-.060, 0, .040), Lathe(8, Teal, .003, (.018, .085), (.026, .100), (.016, .122), (.022, .136)).Move(.005, 0, .045), Lathe(8, Coral, .003, (.022, .085), (.030, .110), (.014, .130), (.020, .148)).Move(.066, 0, .040));
    m.Add(left, right.Turn(90).Move(.225, .022, -.130));
    // Giant star coin on a post: this is where the money is.
    m.Add(Peg(.014, .345, Walnut, .003, 7).Move(.045, .022, -.300), Lathe(16, Gold, .008, (.082, -.014), (.082, .014)).Tip(90).Turn(45).Move(.045, .420, -.300), Plate(Star(5, .052, .025), .044, Brass, .006).Turn(45).Move(.045, .420, -.300));
    m.Add(Crate(.090).Turn(12).Move(-.330, .022, .110), Crate(.075).Turn(-20).Move(-.255, .022, .170), Barrel(.046, .110).Move(.310, .022, .160), Barrel(.040, .095).Move(.225, .022, .215));
    return m.Add(Lathe(9, Birch, .003, (.045, .022), (.060, .048), (.046, .080)).Move(-.030, 0, .215), Ball(.022, Pumpkin, 7, 5).Move(-.045, .088, .215), Ball(.022, Crimson, 7, 5).Move(-.010, .090, .225), Ball(.020, Leaf, 7, 5).Move(-.028, .092, .190));
  }

  private static Mesh Sanctuary() {
    var m = Mesh.Of(Lathe(12, Stone, .008, (.400, 0), (.385, .030, Moss)).Smooth(false), Lathe(12, Granite, .006, (.215, .030), (.205, .052)).Smooth(false), Lathe(14, GlowSpirit, 0, (.150, .054), (0, .055)));
    m.Add(Torus(.158, .014, Granite.Light, 16, 5).Lift(.054));
    // Curved standing stones bowing towards the light.
    for (var i = 0; i < 6; i++) {
      var tall = i is 0 or 1 or 5 ? .22 : .33;
      m.Add(Mesh.Of(Hull(Birch, .012, (-.038, 0, -.026), (.038, 0, -.026), (-.034, 0, .026), (.034, 0, .026), (-.030, tall * .6, .000), (.030, tall * .6, .000), (-.026, tall * .6, .040), (.026, tall * .6, .040), (-.012, tall, .070), (.012, tall, .070), (0, tall * 1.04, .092)),
        Hull(GlowSpirit, .001, (-.008, tall * .30, .029), (.008, tall * .30, .029), (0, tall * .46, .036), (0, tall * .22, .029), (0, tall * .32, .036))).Move(0, .026, -.310).Turn((i * 60) + 45));
    }
    m.Add(Crystal(.050, .190, GlowMagic, 6).Move(0, .190, 0), Torus(.095, .008, Gold, 18, 5).Tip(20).Roll(12).Lift(.290));
    foreach (var (a, y) in ((double, double)[])[(20, .160), (140, .200), (260, .140)]) m.Add(Crystal(.014, .046, GlowSpirit, 5).Move(Math.Sin(a * Math.PI / 180) * .130, y, Math.Cos(a * Math.PI / 180) * .130));
    return m.Add(Toadstool(.040, .075, Lilac, GlowSpirit, 3, 4).Move(.290, .028, .190), Toadstool(.028, .055, Magenta, Cream, 4, 4).Move(.330, .028, .110), Flag(.30, .13, .085).Move(-.300, .028, .190));
  }

  internal static Mesh Column(double h, double r = .026, Paint? paint = null) {
    var p = paint ?? Cream;
    return Mesh.Of(Box(r * 2.7, .020, r * 2.7, p, .004), Lathe(8, p, .003, (r, .020), (r * .84, h - .026)).Smooth(false), Lathe(8, p, .003, (r * .9, h - .030), (r * 1.30, h - .014)), Box(r * 2.9, .016, r * 2.9, p, .003).Lift(h - .016));
  }

  private static Mesh FieldTemple() {
    var m = Mesh.Of(Box(.660, .040, .660, Granite, .010), Box(.560, .040, .560, Cream, .009).Lift(.040), Box(.470, .036, .470, Cream, .009).Lift(.080));
    foreach (var x in (double[])[-.180, .180]) foreach (var z in (double[])[-.180, .180]) m.Add(Column(.330).Move(x, .114, z));
    m.Add(Box(.450, .040, .450, Cream, .010).Lift(.444), Lathe(16, Tint, .008, (.190, .484), (.198, .502), (.180, .562), (.128, .616), (.058, .648), (0, .657)), Lathe(16, Gold, .004, (.202, .480), (.204, .496)));
    m.Add(Ball(.026, Gold, 9, 6).Lift(.669), Cone(.014, .060, Gold, 6).Lift(.685));
    // Eternal flame in a brass bowl.
    m.Add(Lathe(10, Brass, .004, (.036, .116), (.018, .150), (.022, .172), (.070, .206), (.062, .210)), Rock(.052, .080, .052, 14, 4, GlowFire, .002).Lift(.255), Rock(.028, .058, .028, 12, 6, GlowLava, .002).Move(.012, .285, .010));
    for (var i = 0; i < 3; i++) m.Add(Box(.200, .038 + (i * .038), .046, Granite.Light, .005).Move(0, 0, .400 - (i * .046)));
    return m;
  }

  private static Mesh ForestTemple() {
    var m = Mesh.Of(Lathe(10, Stone, .010, (.350, 0), (.330, .038)).Smooth(false), Lathe(10, Stone, .008, (.250, .038), (.238, .070, Moss)).Smooth(false));
    // Two living trunks grown into an arch.
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube(Curve(4, (s * .215, .050, 0), (s * .245, .200, .010), (s * .185, .370, 0), (s * .040, .455, -.005), (s * -.060, .430, 0)), [.056, .050, .046, .043, .040, .038, .036, .034, .032, .030, .028, .026, .024, .021, .018, .012, .004], Mud, 7, smooth: false));
      m.Add(Rock(.110, .080, .100, 20, 5 + s, Leaf, .006).Soften().Move(s * .200, .430, -.010), Rock(.070, .055, .070, 16, 9 + s, Moss, .005).Soften().Move(s * .275, .335, .030));
      m.Add(Hull(Mud, .005, (s * .200, .040, .040), (s * .270, .040, .020), (s * .300, .038, .110), (s * .240, .038, .130), (s * .235, .100, .040)));
      m.Add(Tube([(s * .105, .440, .010), (s * .110, .330, .015)], [.004], Walnut, 4), Lathe(6, Tint, .003, (.018, .268), (.030, .280, GlowWindow), (.030, .312, Tint), (.012, .332)).Smooth(false).Move(s * .110, 0, .015));
    }
    m.Add(Rock(.130, .070, .115, 20, 13, Leaf, .006).Soften().Lift(.505), Lathe(6, Stone, .006, (.060, .066), (.046, .150), (.066, .172)).Smooth(false), Rock(.050, .050, .050, 18, 7, GlowSpirit, .003).Lift(.262));
    m.Add(Torus(.080, .007, Gold, 16, 5).Tip(18).Lift(.262));
    foreach (var (x, z) in ((double, double)[])[(.120, .250), (-.150, .230), (.265, .150)]) m.Add(Toadstool(.028, .055, Crimson, Cream, (int)(x * 100) + 40, 4).Move(x, .036, z));
    for (var i = 0; i < 3; i++) m.Add(Box(.110, .018, .070, Granite, .005).Turn(i * 14 - 10).Move((i % 2 * .03) - .01, 0, .345 + (i * .048)));
    return m.Turn(45);
  }

  /// <summary>Stands on the mountain ledge, so it is smaller than the others.</summary>
  private static Mesh MountainTemple() {
    var m = Mesh.Of(Box(.360, .030, .360, Granite, .008), Box(.280, .030, .280, Granite.Light, .007).Lift(.030));
    // Gate with a double roof and a great bell.
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(8, Brick, .003, (.022, .060), (.018, .300)).Move(s * .100, 0, 0), Lathe(8, Granite, .003, (.034, .058), (.028, .080)).Move(s * .100, 0, 0));
    m.Add(Block(.260, .026, .034, Brick, .005).Lift(.252));
    foreach (var (w, y) in ((double, double)[])[(.370, .296), (.260, .362)]) {
      m.Add(Hull(Tint, .007, (-w * .5, y + .012, -.075), (w * .5, y + .012, -.075), (-w * .5, y + .012, .075), (w * .5, y + .012, .075), (-w * .36, y + .062, 0), (w * .36, y + .062, 0), (-w * .36, y, -.060), (w * .36, y, -.060), (-w * .36, y, .060), (w * .36, y, .060)));
      foreach (var s in (int[])[-1, 1]) m.Add(Tube([(s * w * .44, y + .018, 0), (s * w * .53, y + .036, 0)], [.014, .003], Gold, 6));
    }
    m.Add(Ball(.018, Gold, 8, 5).Lift(.432), Tube((0, .245, 0), (0, .215, 0), .004, Walnut, 4), Lathe(10, Brass, .004, (.056, .110), (.050, .122), (.042, .172), (.024, .206), (0, .214)), Ball(.014, Iron, 7, 5).Lift(.108));
    m.Add(Box(.130, .028, .050, Granite, .005).Move(0, 0, .200));
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(6, Granite, .003, (.022, .030), (.016, .080), (.030, .092, GlowFire), (.030, .122, Granite), (.008, .148)).Smooth(false).Move(s * .145, 0, .145));
    return m.Turn(45);
  }

  private static Mesh Ruin() {
    var m = Mesh.Of(Lathe(9, Granite, .010, (.360, -.030), (.335, .024)).Smooth(false).Whittle(.010, 3), Rock(.120, .030, .100, 14, 5, Moss, .004, .1, .0).Move(-.170, .015, .200));
    // Broken columns of different heights.
    foreach (var (x, z, h, tilt) in ((double, double, double, double)[])[(-.215, -.165, .340, 3), (.010, -.250, .230, -4), (.215, -.170, .130, 2)]) {
      m.Add(Mesh.Of(Box(.094, .026, .094, Granite, .005), Lathe(8, Cream.Shade, .004, (.036, .026), (.032, h)).Smooth(false).Map(p => p.Y > h - .001 ? p + new V3(0, (p.X * .8) - (p.Z * .5), 0) : p)).Roll(tilt).Move(x, .020, z));
    }
    m.Add(Hull(Granite.Light, .010, (-.290, .352, -.215), (-.290, .352, -.115), (.000, .372, -.230), (.000, .372, -.140), (-.290, .402, -.215), (-.290, .402, -.115), (-.010, .415, -.230), (-.010, .415, -.140)));
    m.Add(Lathe(8, Cream.Shade, .004, (.036, -.100), (.034, .100)).Smooth(false).Roll(90).Tip(8).Turn(28).Move(.190, .055, .115), Rock(.050, .034, .040, 12, 8, Granite, .005, .1, 0).Move(-.030, .020, .275), Rock(.036, .026, .030, 12, 9, Granite, .004, .1, 0).Move(.290, .015, .000));
    // Half-buried chest spilling light.
    var chest = Mesh.Of(Box(.170, .082, .115, Oak, .007), Block(.180, .014, .122, Gold, .003).Lift(.078), Box(.026, .084, .122, Gold, .003).Lift(.001), Block(.150, .010, .092, GlowFire, .001).Lift(.088),
      Hull(Oak, .008, (-.085, 0, 0), (.085, 0, 0), (-.085, 0, .112), (.085, 0, .112), (-.085, .046, .020), (.085, .046, .020), (-.085, .046, .092), (.085, .046, .092)).Tip(-62).Move(0, .086, -.058));
    foreach (var (x, z, y) in ((double, double, double)[])[(-.045, .012, .104), (.030, -.015, .106), (.050, .026, .100), (-.010, .034, .102), (.0, .0, .116)]) chest.Add(Lathe(8, Gold, .002, (.020, -.004), (.020, .004)).Tip(x * 500).Roll(z * 700).Move(x, y, z));
    m.Add(chest.Roll(-7).Turn(38).Move(-.030, .026, .055), StarToken(.040, .020).Tip(-70).Move(.120, .036, .235));
    return m.Add(Tube(Curve(3, (-.240, .040, -.110), (-.180, .180, -.115), (-.225, .330, -.110)), [.008, .008, .007, .006, .005], Leaf, 5), Hull(Leaf, .002, (-.190, .200, -.112), (-.160, .215, -.100), (-.175, .240, -.105), (-.178, .215, -.090)), Hull(Moss, .002, (-.245, .130, -.105), (-.215, .140, -.095), (-.235, .165, -.100), (-.232, .142, -.085)));
  }

  private static Mesh IceBank() {
    var m = Mesh.Of(Lathe(10, Snow, .010, (.340, 0), (.320, .034)).Smooth(false));
    // Vault dome of ice blocks.
    for (var ring = 0; ring < 4; ring++) {
      double e0 = ring * 20 * Math.PI / 180, e1 = (ring + 1) * 20 * Math.PI / 180;
      m.Add(Lathe(10, ring % 2 == 0 ? Ice : Snow, .006, (.232 * Math.Cos(e0), (.232 * Math.Sin(e0)) + .034), (.232 * Math.Cos(e1) + .004, (.232 * Math.Sin(e1)) + .030)).Smooth(false).Turn(ring * 18));
    }
    m.Add(Lathe(10, Tint, .006, (.088, .244), (.070, .276), (.018, .300)).Smooth(false), Crystal(.030, .120, GlowFrost, 5).Lift(.280));
    // Round vault door with a star.
    m.Add(Lathe(14, Iron, .007, (.112, 0), (.108, .040)).Tip(90).Move(0, .138, .205), Lathe(14, Steel, .005, (.088, 0), (.084, .052)).Tip(90).Move(0, .138, .205), Plate(Star(5, .056, .027), .018, Gold, .005).Move(0, .138, .264));
    for (var i = 0; i < 6; i++) m.Add(Ball(.010, Brass, 6, 4).Move(Math.Sin(i * 1.047) * .099, .138 + (Math.Cos(i * 1.047) * .099), .246));
    foreach (var (x, z, r, h, t) in ((double, double, double, double, double)[])[(-.245, .050, .042, .26, 12), (-.200, -.170, .036, .20, 10), (.250, -.040, .040, .23, -12), (.175, -.205, .034, .18, -10)]) m.Add(Crystal(r, h, Sky, 6).Zenith(.3, -.3).Roll(t).Move(x, .015, z));
    foreach (var (x, z) in ((double, double)[])[(.145, .275), (-.155, .268)]) for (var i = 0; i < 3; i++) m.Add(Lathe(10, Gold, .003, (.032, 0), (.032, .013)).Move(x + (i % 2 * .005), .032 + (i * .0135), z));
    return m.Turn(45);
  }

  /// <summary>A patch of mushrooms that gets taller, and more crowded, at every level.</summary>
  private static Mesh Fungi(int level) {
    var m = Mesh.Of(Lathe(10, Mud, .008, (.370, 0), (.345, .024, Olive)).Smooth(false).Whittle(.010, 6), Tuft(Moss, .080, 5, 3).Move(.040, .020, .080));
    var k = level switch { 1 => .62, 2 => .82, _ => 1 };
    (double R, double H, Paint Cap, Paint Spots, int Seed, int Dots, double X, double Z)[] patch = [
      (.165, .320, Plum, GlowToxic, 11, 7, -.120, -.120), (.115, .220, Magenta, Cream, 12, 6, .150, -.170), (.100, .180, Plum, GlowToxic, 13, 5, -.215, .110),
      (.072, .125, Magenta, Cream, 14, 5, .235, .050), (.056, .095, Plum, GlowToxic, 15, 4, -.050, .245), (.044, .075, Magenta, Cream, 16, 4, .110, .215),
    ];
    foreach (var (r, h, cap, spots, seed, dots, x, z) in patch[..(level * 2)]) m.Add(Toadstool(r * k, h * k, cap, spots, seed, dots).Move(x, .015, z));
    // Where the others are going to come up there are only buttons.
    foreach (var (_, _, cap, _, _, _, x, z) in patch[(level * 2)..]) m.Add(Dome(.030, cap, 9, 4).Move(x, .014, z));
    (double X, double Y, double Z)[] spores = [(.030, .320, .020), (.200, .310, -.060), (-.260, .270, .020), (.090, .250, .080), (-.010, .210, .120)];
    foreach (var (x, y, z) in spores[..((level * 2) - 1)]) m.Add(Ball(.012, GlowToxic, 7, 5).Move(x, y * k, z));
    return m;
  }

  /// <summary>The heart of a web of roots, which join the cities around and soothe whoever rests on them.</summary>
  private static Mesh Mycelium() {
    var m = Mesh.Of(Lathe(12, Mud, .010, (.350, 0), (.300, .030, Olive), (.190, .075), (.150, .085)).Smooth(false).Whittle(.010, 9));
    // Roots climbing out of the ground and holding the bulb.
    for (var i = 0; i < 6; i++) {
      var k = i % 2 == 0 ? 1 : .84;
      m.Add(Tube(Curve(4, (0, .006, .420 * k), (.030, .060, .285), (-.020, .165, .175), (.010, .275 * k, .125), (.035, .345 * k, .060)), Taper(17, .024, .030, .028, .020, .008), i % 2 == 0 ? Plum : Plum.Light, 7).Turn(i * 60));
      m.Add(Ball(.014, GlowToxic, 7, 5).Move(.030, .070, .295).Turn((i * 60) + 8));
    }
    m.Add(Ball(.118, GlowSpirit, 16, 11).Scale(1, 1.12, 1).Lift(.215), Ball(.034, GlowPearl, 8, 6).Scale(1, .5, 1).Aim((.5, .8, .5)).Move(.055, .302, .055));
    foreach (var (r, h, x, z, seed) in ((double, double, double, double, int)[])[(.062, .115, .245, .140, 21), (.046, .085, .150, .275, 22), (.050, .095, -.270, .110, 23), (.038, .070, -.180, -.250, 24), (.042, .080, .245, -.190, 25)]) m.Add(Toadstool(r, h, Cream, GlowSpirit, seed, 4).Move(x, .018, z));
    foreach (var (x, y, z) in ((double, double, double)[])[(.110, .400, .040), (-.080, .440, -.030), (.020, .480, .060)]) m.Add(Ball(.012, GlowSpirit, 7, 5).Move(x, y, z));
    return m;
  }

  private static double[] Taper(int points, params double[] keys) => [.. Enumerable.Range(0, points).Select(i => {
    var t = (double)i / (points - 1) * (keys.Length - 1);
    var k = Math.Min((int)t, keys.Length - 2);
    return keys[k] + ((keys[k + 1] - keys[k]) * (t - k));
  })];

  /// <summary>The red cage of a stinkhorn. It lives on the mushrooms around it, and pays them back in gold.</summary>
  private static Mesh Clathrus() {
    var m = Mesh.Of(Lathe(11, Mud, .008, (.350, 0), (.315, .022, Olive)).Smooth(false).Whittle(.010, 4), Tuft(Moss, .070, 5, 8).Move(-.250, .016, .070));
    foreach (var (r, h, x, z, seed) in ((double, double, double, double, int)[])[(.052, .092, .255, .120, 31), (.036, .064, .175, .255, 32), (.046, .080, -.240, -.160, 33), (.032, .056, .220, -.210, 34)]) m.Add(Toadstool(r, h, Magenta, Cream, seed, 4).Move(x, .014, z));
    // What the others have paid for the smell.
    foreach (var (x, z, turn) in ((double, double, double)[])[(-.110, .255, 0), (-.052, .285, 30), (-.140, .205, 60)]) m.Add(Lathe(10, Gold, .003, (.030, 0), (.030, .012)).Turn(turn).Move(x, .022, z));
    m.Add(Lathe(10, Gold.Light, .003, (.030, 0), (.030, .012)).Tip(16).Move(-.100, .036, .250));
    m.Add(Lathe(10, Cream, .006, (.120, .018), (.135, .050), (.112, .082, Cream.Shade)).Smooth(false), Ball(.090, GlowToxic, 13, 9).Lift(.245));
    // Ribs that cross each other around the core.
    foreach (var way in (int[])[-1, 1]) {
      for (var i = 0; i < 5; i++) {
        var path = Enumerable.Range(0, 11).Select(k => { var t = k / 10.0; var e = (-1.12 + (t * 2.50)); var a = (i * Math.Tau / 5) + (way * t * 1.9); var r = .188 * Math.Cos(e); return new V3(Math.Sin(a) * r, .245 + (Math.Sin(e) * .192), Math.Cos(a) * r); }).ToArray();
        m.Add(Tube(path, Taper(11, .020, .027, .024, .016), way > 0 ? Coral : Crimson, 7));
      }
    }
    m.Add(Ball(.034, Crimson, 9, 6).Lift(.435));
    foreach (var (x, y, z) in ((double, double, double)[])[(.190, .300, .120), (-.170, .360, .100), (.060, .470, .050)]) m.Add(Ball(.013, GlowToxic, 7, 5).Move(x, y, z));
    return m;
  }

  /// <summary>Kelp in rows, tied to a raft of logs that floats on barrels; the farmer lives in a shell.</summary>
  private static Mesh AquaFarm() {
    const double DECK = .052;
    var m = new Mesh();
    // Two long logs and three across, all on barrels.
    foreach (var x in (double[])[-.330, .330]) m.Add(Tube((x, .040, -.350), (x, .040, .350), .024, Birch, 8));
    foreach (var z in (double[])[-.310, .010, .330]) m.Add(Tube((-.360, .056, z), (.360, .056, z), .018, Oak, 7));
    foreach (var (x, z) in ((double, double)[])[(-.330, -.335), (.330, -.335), (-.330, .335), (.330, .335)]) {
      m.Add(Barrel(.050, .125, Mustard).Tip(90).Move(x, .012, z + .060), Torus(.074, .009, Snow, 12, 5).Scale(.8, .6, 1.2).Move(x, .002, z));
    }
    // The rows: a rope between the logs, and what grows on it.
    foreach (var (z, count, seed) in ((double, int, int)[])[(-.150, 3, 20), (.110, 6, 40), (.235, 6, 60)]) {
      var from = count == 3 ? .010 : -.290;
      m.Add(Tube(Curve(2, (-.330, .052, z), (0, .026, z), (.330, .052, z)), [.007, .007, .007, .007, .007], Cream, 5));
      for (var i = 0; i < count; i++) {
        m.Add(Nature.KelpPlant(.165 + (((i * 7) + seed) % 5 * .012), (i + seed) % 2 == 0 ? Moss : Olive, seed + i).Wind(p => p.Y * 2.4).Move(from + (i * .116), .006, z));
      }
    }
    // Deck and house.
    for (var i = 0; i < 4; i++) m.Add(Box(.066, .020, .270, i % 2 == 0 ? Oak : Oak.Light, .004).Move(-.290 + (i * .070), DECK, -.195));
    m.Add(Lathe(9, Cream, .006, (.088, 0), (.092, .050), (.084, .096)).Smooth(false).Move(-.200, DECK + .020, -.215), Door(.044, .070).Move(-.200, DECK + .020, -.126), Window(.030, .034).Turn(90).Move(-.110, DECK + .075, -.215));
    m.Add(Lathe(11, Tint, .005, (.128, 0), (.120, .028), (.084, .078), (.036, .108), (.010, .118)).Smooth(false).Repaint((c, _, p) => ((int)Math.Floor((Math.Atan2(c.X, c.Z) + Math.PI) / Math.Tau * 11) & 1) == 0 ? Cream : p).Move(-.200, DECK + .112, -.215), Ball(.020, GlowPearl, 9, 6).Move(-.200, DECK + .238, -.215));
    // The harvest: a rack where it dries, a crate that is already full.
    foreach (var x in (double[])[.115, .285]) m.Add(Tube((x, .040, -.305), (x, .250, -.305), .009, Walnut, 6));
    m.Add(Tube((.095, .240, -.305), (.305, .240, -.305), .008, Walnut, 6));
    for (var i = 0; i < 4; i++) m.Add(Block(.034, .118 - (i % 2 * .026), .010, i % 2 == 0 ? Olive : Moss, .003).Move(.134 + (i * .044), .182 + (i % 2 * .013), -.305));
    m.Add(Crate(.066).Turn(12).Move(-.060, DECK + .020, -.140), Ball(.026, Moss, 8, 5, .7).Move(-.060, DECK + .092, -.140), Flag(.300, .130, .085).Move(.330, .050, .300));
    return m;
  }

  /// <summary>A ring of sand and coral around quiet water, where everybody who goes from a city to another has to pass.</summary>
  private static Mesh Atoll() {
    var m = Mesh.Of(Lathe(18, Sky.Light, 0, (.262, .007), (.190, .0075, Sky), (0, .008)), Torus(.392, .010, Snow, 28, 5).Scale(1, .6, 1).Lift(.002));
    // The ring is open towards the front, where the boats come in.
    for (var i = 0; i < 13; i++) {
      var a = (52 + (i * 21.4)) * Math.PI / 180;
      var k = 1 - (Math.Abs(i - 6) * .045);
      m.Add(Rock(.092 * (.80 + (.20 * k)), .046 + (.030 * k), .080, 14, 60 + i, i % 3 == 1 ? Sand.Light : Sand, .004, .10, 0).Turn(-a * 180 / Math.PI).Move(Math.Sin(a) * .315, -.006, Math.Cos(a) * .315));
    }
    // A shell with a pearl keeps the light on.
    Mesh Half(Paint p) {
      var outline = Enumerable.Range(0, 13).Select(i => { var a = (-84 + (i * 14)) * Math.PI / 180; var r = i % 2 == 0 ? .172 : .152; return (Math.Sin(a) * r, Math.Cos(a) * r); }).Append((.030, -.022)).Append((-.030, -.022)).ToArray();
      return Plate(outline, .036, p, .012);
    }
    m.Add(Half(Tint).Tip(-14).Move(0, .092, -.320), Half(Cream).Tip(74).Move(0, .078, -.290), Rock(.070, .020, .058, 14, 4, Blossom, .003, .1, 0).Move(0, .090, -.205), Ball(.056, GlowPearl, 13, 9).Move(0, .148, -.205));
    // Corals on both arms.
    foreach (var (x, z, h, p) in ((double, double, double, Paint)[])[(-.300, -.120, .22, Coral), (.302, -.110, .19, Magenta), (-.318, .060, .14, Magenta), (.318, .060, .16, Coral), (-.205, .262, .10, Coral), (.214, .256, .12, Coral)]) {
      m.Add(Tube(Curve(2, (x, .030, z), (x * 1.03, .040 + (h * .5), z), (x * 1.01, .040 + h, z)), [.021, .020, .018, .017, .015], p, 7), Ball(.019, p.Light, 8, 5).Move(x * 1.01, .042 + h, z));
      m.Add(Tube([(x, .040 + (h * .40), z), (x + .044, .040 + (h * .78), z + .010)], [.015, .011], p, 6), Ball(.015, p.Light, 7, 5).Move(x + .044, .042 + (h * .78), z + .010));
      m.Add(Tube([(x, .040 + (h * .55), z), (x - .036, .040 + (h * .86), z + .014)], [.013, .010], p, 6), Ball(.013, p.Light, 7, 5).Move(x - .036, .042 + (h * .86), z + .014));
    }
    // Buoys show the way in, and there is always somebody already moored.
    foreach (var (x, z) in ((double, double)[])[(-.110, .335), (.120, .330)]) m.Add(Lathe(9, Cream, .004, (.030, -.010), (.036, .018), (.020, .052, Tint), (.007, .096, Tint)).Move(x, 0, z), Ball(.012, GlowFire, 7, 5).Move(x, .104, z));
    m.Add(Hull(Oak, .005, (-.030, .040, -.075), (.030, .040, -.075), (-.040, .044, 0), (.040, .044, 0), (0, .054, .095), (-.018, .006, -.060), (.018, .006, -.060), (0, .006, .050)).Turn(-38).Move(-.060, 0, .080), Crate(.044).Turn(-30).Move(-.066, .038, .070));
    return m.Add(Flag(.330, .140, .090).Move(.205, .050, -.245));
  }

  private static Mesh Tuft(Paint paint, double h, int blades, int seed) {
    var dice = new Dice(seed);
    var m = new Mesh();
    for (var i = 0; i < blades; i++) m.Add(Hull(paint, 0, (-.008, 0, 0), (.008, 0, 0), (0, 0, .010), (0, h * dice.Range(.7, 1.1), h * .35)).Turn((i * 360.0 / blades) + dice.Jitter(20)));
    return m.Wind(p => p.Y * 5);
  }

  /// <summary>Small guest house flying the colors of the visiting player.</summary>
  private static Mesh Embassy() => Mesh.Of(
    Box(.200, .022, .180, Granite, .006), Box(.150, .110, .130, Cream, .009).Lift(.022), Box(.166, .016, .146, Walnut, .004).Lift(.078), Pyramid(.200, .085, .180, Tint, .010, .02).Lift(.130), Ball(.013, Gold, 7, 5).Lift(.220),
    Door(.034, .064).Move(0, .022, .066), Window(.026, .030).Turn(90).Move(.076, .098, 0),
    Peg(.007, .300, Walnut, 0, 6).Move(.090, .010, .085), Ball(.012, Gold, 7, 5).Move(.090, .314, .085), Banner(.130, .085).Move(.096, .218, .085));

  /// <summary>Free village: a campfire, tents of undyed cloth and a question about who comes first.</summary>
  private static Mesh Village() {
    var m = Mesh.Of(Lathe(12, Sand, .008, (.390, 0), (.372, .018)).Smooth(false));
    static Mesh Tent(double k, Paint cloth) {
      // Round pavilion: striped wall, pointed roof with a scalloped edge.
      var t = Mesh.Of(Lathe(10, cloth, 0, (.108, 0), (.104, .092)).Smooth(false).Repaint((c, _, p) => ((int)Math.Floor((Math.Atan2(c.X, c.Z) + Math.PI) / Math.Tau * 10) & 1) == 0 ? Birch : p),
        Lathe(10, cloth, .006, (.138, .086), (.132, .096), (.050, .165), (.014, .222)).Smooth(false), Ball(.016, Oak, 7, 5).Lift(.228), Peg(.005, .060, Walnut, 0, 5).Lift(.230), Pennant(.070, .036, Birch).Move(.003, .250, 0));
      t.Add(Hull(Mud.Shade, .003, (-.030, .002, .096), (.030, .002, .096), (-.012, .078, .100), (.012, .078, .100), (-.030, .002, .112), (.030, .002, .112), (0, .080, .108)));
      return t.Scale(k);
    }
    m.Add(Tent(1.12, Cream).Turn(30).Move(-.170, .016, -.170), Tent(.92, Birch).Turn(55).Move(.130, .016, -.225), Tent(.86, Cream).Turn(10).Move(-.235, .016, .115));
    // Campfire.
    for (var i = 0; i < 7; i++) m.Add(Rock(.022, .018, .022, 10, i, Stone, .003).Move(Math.Sin(i * .898) * .072, .022, Math.Cos(i * .898) * .072).Move(.080, 0, .070));
    foreach (var a in (double[])[0, 60, 120]) m.Add(Block(.100, .018, .018, Walnut, .003).Turn(a).Move(.080, .034, .070));
    m.Add(Rock(.030, .050, .030, 14, 4, GlowFire, .002).Move(.080, .078, .070), Rock(.016, .034, .016, 12, 5, GlowLava, .002).Move(.088, .092, .078));
    return m.Add(Barrel(.036, .085).Move(.280, .016, .040), Crate(.072).Turn(20).Move(.250, .016, -.055), Tube([(-.030, .016, .275), (-.030, .165, .275)], [.007], Walnut, 5), Tube([(.120, .016, .300), (.120, .165, .300)], [.007], Walnut, 5), Tube([(-.030, .160, .275), (.045, .140, .288), (.120, .160, .300)], [.003], Cream, 4),
      Hull(Brick, .002, (-.005, .152, .277), (.030, .144, .283), (.010, .100, .282), (.014, .13, .290)), Hull(Mustard, .002, (.050, .141, .288), (.085, .149, .295), (.070, .100, .293), (.070, .13, .300)));
  }

  // On the water ----------------------------------------------------------------------------------------------------

  /// <summary>Pier: the shore is towards -Z, the crane looks at the open water (+Z).</summary>
  private static Mesh Port() {
    const double DECK = .150;
    var m = new Mesh();
    for (var i = 0; i < 9; i++) m.Add(Box(.300, .024, .078, i % 2 == 0 ? Oak : Oak.Light, .005).Move(-.060, DECK - .024, -.440 + (i * .084)));
    foreach (var x in (double[])[-.185, .065]) {
      m.Add(Block(.026, .030, .760, Walnut, .005).Move(x, DECK - .038, -.100));
      foreach (var z in (double[])[-.360, -.100, .200]) m.Add(Lathe(8, Walnut, .005, (.026, -.080), (.024, DECK + (z > .1 ? .070 : .030))).Move(x + (x < 0 ? -.016 : .016), 0, z), Torus(.027, .007, Birch, 9, 5).Move(x + (x < 0 ? -.016 : .016), DECK + .018, z));
    }
    // Boat house on the landing stage.
    m.Add(Box(.290, .024, .270, Oak, .005).Move(.215, DECK - .024, -.300));
    foreach (var (x, z) in ((double, double)[])[(.330, -.190), (.330, -.410), (.105, -.410)]) m.Add(Lathe(8, Walnut, .004, (.022, -.080), (.020, DECK - .010)).Move(x, 0, z));
    m.Add(Box(.190, .130, .170, Cream, .010).Move(.225, DECK, -.315), Gable(.250, .100, .230, Tint, .012).Turn(90).Move(.225, DECK + .128, -.315), Door(.048, .088).Move(.225, DECK, -.228), Window(.036, .042).Turn(90).Move(.322, DECK + .075, -.315));
    // Crane with a hanging crate.
    m.Add(Lathe(8, Walnut, .004, (.024, 0), (.018, .300)).Move(.010, DECK, .105), Tube((.010, DECK + .280, .105), (.170, DECK + .330, .235), .014, Walnut, 6), Tube((.010, DECK + .130, .105), (.110, DECK + .300, .186), .010, Walnut, 6));
    m.Add(Tube((.168, DECK + .325, .233), (.168, DECK + .125, .233), .004, Cream, 4), Crate(.082).Move(.168, DECK + .040, .233));
    m.Add(Crate(.076).Turn(14).Move(-.140, DECK, -.040), Crate(.060).Turn(-18).Move(-.130, DECK + .080, -.045), Barrel(.038, .090).Move(-.135, DECK, .085), Flag(.330, .150, .095).Move(-.185, DECK, .250));
    m.Add(Lathe(6, Brass, .002, (.016, DECK + .070), (.020, DECK + .080, GlowFire), (.020, DECK + .112, Brass), (.006, DECK + .128)).Smooth(false).Move(.081, 0, .200));
    return m;
  }

  private static Mesh LilyPad(double r, double turn, bool flower) {
    var outline = Enumerable.Range(0, 11).Select(i => { var a = (20 + (i * 32)) * Math.PI / 180; return (Math.Sin(a) * r, Math.Cos(a) * r); }).Append((0, 0)).ToArray();
    var m = Slab(outline, .012, Leaf, .004);
    if (flower) for (var i = 0; i < 6; i++) m.Add(Hull(Blossom, .002, (0, .012, .004), (.012, .024, .020), (-.012, .024, .020), (0, .046, .030), (0, .02, .008)).Turn(i * 60));
    return m.Turn(turn);
  }

  private static Mesh WaterTemple() {
    var m = Mesh.Of(Lathe(12, Granite, .010, (.330, -.080), (.320, .045)).Smooth(false), Lathe(12, Cream, .008, (.262, .045), (.254, .078)).Smooth(false), Lathe(14, Sea, 0, (.170, .081), (0, .082)), Torus(.176, .013, Teal, 16, 5).Lift(.080));
    // Moon gate.
    m.Add(Torus(.170, .034, Cream, 20, 6).Tip(90).Move(0, .290, -.010), Torus(.170, .018, Tint, 20, 6).Tip(90).Move(0, .290, .022), Box(.110, .090, .090, Cream, .008).Move(0, .070, -.010));
    m.Add(Rock(.054, .054, .054, 20, 5, GlowFrost, .003).Move(0, .290, -.010), Torus(.086, .007, Gold, 18, 5).Tip(66).Roll(20).Move(0, .290, -.010), Plate(Star(5, .044, .021), .026, Gold, .006).Move(0, .500, .0));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Column(.150, .022).Move(s * .205, .076, .100), Rock(.028, .040, .028, 14, 7 + s, GlowFire, .002).Move(s * .205, .252, .100));
      m.Add(Tube(Curve(3, (s * .205, .105, -.105), (s * .285, .165, -.080), (s * .335, .060, -.050), (s * .345, -.03, -.045)), [.014, .015, .016, .017, .018, .018, .018, .018, .016, .014], Sky, 6));
    }
    m.Add(LilyPad(.070, 30, true).Move(.245, .004, .335), LilyPad(.052, 120, false).Move(.340, .004, .270), LilyPad(.060, 250, false).Move(-.300, .004, .300));
    return m.Turn(45);
  }

  private static Mesh OceanTemple() {
    var m = Mesh.Of(Rock(.330, .110, .310, 22, 4, Teal, .012, .1, -.080), Lathe(10, Granite, .008, (.215, .050), (.205, .098)).Smooth(false));
    // Colossal shell cradling a pearl, guarded by a trident.
    for (var i = -3; i <= 3; i++) m.Add(Hull(i % 2 == 0 ? Cream : Tint, .010, (-.014, 0, 0), (.014, 0, 0), (-.014, 0, .024), (.014, 0, .024), (-.044, .270 - (i * i * .010), -.020), (.044, .270 - (i * i * .010), -.020), (-.036, .270 - (i * i * .010), .020), (.036, .270 - (i * i * .010), .020), (0, .312 - (i * i * .010), 0)).Roll(i * -17).Tip(-12).Move(i * .012, .100, -.060));
    m.Add(Hull(Cream, .012, (-.150, .098, -.050), (.150, .098, -.050), (-.110, .098, .120), (.110, .098, .120), (-.170, .135, .000), (.170, .135, .000), (-.110, .130, .145), (.110, .130, .145), (0, .098, .150)), Ball(.076, GlowPearl, 16, 11).Move(0, .195, .040));
    m.Add(Peg(.016, .480, Gold, .003, 8).Move(.225, .020, -.080), Block(.120, .022, .028, Gold, .006).Move(.225, .485, -.080));
    foreach (var x in (double[])[-.050, 0, .050]) m.Add(Plate([(-.012, 0), (.012, 0), (.012, .060), (.021, .068), (0, x == 0 ? .140 : .112), (-.021, .068), (-.012, .060)], .022, Gold, .006).Move(.225 + x, .490, -.080));
    foreach (var (x, z, h, p) in ((double, double, double, Paint)[])[(-.255, .060, .20, Coral), (-.215, -.150, .26, Magenta), (.245, .130, .14, Coral)]) {
      m.Add(Tube([(x, -.02, z), (x + .006, h, z)], [.022, .015], p, 7), Tube([(x, h * .45, z), (x + .050, h * .90, z)], [.015, .011], p, 6), Tube([(x, h * .55, z), (x - .040, h * 1.05, z + .01)], [.015, .011], p, 6), Ball(.018, p.Light, 7, 5).Move(x + .006, h, z), Ball(.015, p.Light, 7, 5).Move(x + .050, h * .92, z), Ball(.015, p.Light, 7, 5).Move(x - .040, h * 1.07, z + .01));
    }
    return m.Turn(45);
  }

  /// <summary>An organ of icicles that grew around a frozen gate. The wind plays it, and whoever listens gets cold feet.</summary>
  private static Mesh IceTemple() {
    var m = Mesh.Of(Lathe(10, Snow, .010, (.350, 0), (.330, .032)).Smooth(false), Lathe(8, Ice, .008, (.272, .032), (.262, .060)).Smooth(false).Turn(22.5), Lathe(8, Tint, .004, (.240, .060), (.238, .072)).Smooth(false).Turn(22.5), Lathe(8, Snow, .008, (.226, .072), (.216, .094)).Smooth(false).Turn(22.5));
    // The pipes stand in a half circle, the tallest in the middle.
    const int PIPES = 4;
    for (var i = -PIPES; i <= PIPES; i++) {
      var h = .500 - (Math.Pow(Math.Abs(i), 1.25) * .052);
      m.Add(Lathe(6, i % 2 == 0 ? Sky : Ice, .004, (.040, 0), (.043, h * .30), (.031, h * .74), (0, h)).Smooth(false).Zenith(.35, -.35).Move(0, .088, -.158).Turn(i * 23));
      // Each has its mouth, and something inside that answers.
      if (i != 0) m.Add(Block(.016, .044, .012, GlowFrost, .002).Move(0, .088 + (h * .26), -.120).Turn(i * 23));
    }
    // The gate, with a crystal of snow that never touches it.
    foreach (var s in (int[])[-1, 1]) m.Add(Box(.040, .190, .046, Snow, .007, .034, .040).Move(s * .112, .092, .080), Pyramid(.052, .046, .058, Tint, .005, .010).Move(s * .112, .282, .080), Ball(.012, Gold, 7, 5).Move(s * .112, .334, .080));
    m.Add(Tube(Curve(4, (-.112, .272, .080), (-.066, .352, .080), (0, .380, .080), (.066, .352, .080), (.112, .272, .080)), [.017], Ice, 6, false));
    for (var i = 0; i < 6; i++) {
      m.Add(Mesh.Of(Block(.013, .078, .016, GlowFrost, .003).Lift(.040), Block(.010, .034, .014, GlowFrost, .002).Roll(48).Move(-.014, .058, 0), Block(.010, .034, .014, GlowFrost, .002).Roll(-48).Move(.014, .058, 0)).Roll(i * 60).Move(0, .258, .080));
    }
    m.Add(Ball(.020, GlowPearl, 8, 5).Move(0, .258, .088));
    foreach (var (x, z, r, h, tip) in ((double, double, double, double, double)[])[(-.290, .085, .034, .150, 9), (.296, .060, .030, .130, -10), (-.240, .205, .024, .090, 8), (.232, .212, .026, .100, -7)]) m.Add(Crystal(r, h, Sky, 6).Zenith(.3, -.3).Roll(tip).Move(x, .012, z));
    foreach (var s in (int[])[-1, 1]) m.Add(Rock(.024, .034, .024, 13, 6 + s, GlowFrost, .002).Move(s * .172, .118, .168), Lathe(7, Slate, .003, (.024, .090), (.014, .100), (.027, .116)).Smooth(false).Move(s * .172, 0, .168));
    return m.Turn(45);
  }

  private static Mesh Outpost() {
    var m = Mesh.Of(Lathe(10, Snow, .008, (.330, 0), (.310, .026)).Smooth(false));
    // Igloo of stacked blocks.
    for (var ring = 0; ring < 4; ring++) {
      double e0 = ring * 21 * Math.PI / 180, e1 = (ring + 1) * 21 * Math.PI / 180;
      m.Add(Lathe(9, ring % 2 == 0 ? Snow : Ice, .006, (.170 * Math.Cos(e0), (.170 * Math.Sin(e0)) + .024), ((.170 * Math.Cos(e1)) + .003, (.170 * Math.Sin(e1)) + .020)).Smooth(false).Turn(ring * 20).Move(-.090, 0, -.060));
    }
    m.Add(Lathe(9, Snow, .006, (.040, .172), (0, .196)).Move(-.090, 0, -.060));
    m.Add(Tube([(-.090, .070, .060), (-.090, .064, .165)], [.074, .070], Snow, 9, smooth: false), Lathe(9, Ink.Shade, 0, (.048, 0), (.048, .006)).Tip(90).Move(-.090, .064, .164));
    // Watchtower.
    foreach (var (x, z) in ((double, double)[])[(.120, -.200), (.230, -.200), (.120, -.090), (.230, -.090)]) m.Add(Tube((x, .015, z), (.175 + ((x - .175) * .7), .270, -.145 + ((z + .145) * .7)), .011, Birch, 6));
    m.Add(Box(.150, .020, .150, Oak, .005).Move(.175, .262, -.145), Fence(.140, 3, Oak).Scale(1, .75, 1).Move(.175, .280, -.075), Fence(.140, 3, Oak).Scale(1, .75, 1).Turn(90).Move(.245, .280, -.145));
    m.Add(Pyramid(.190, .080, .190, Tint, .009, .012).Move(.175, .395, -.145));
    foreach (var (x, z) in ((double, double)[])[(.115, -.205), (.235, -.205), (.115, -.085), (.235, -.085)]) m.Add(Peg(.008, .120, Birch, 0, 5).Move(x, .280, z));
    m.Add(Ball(.022, GlowFrost, 8, 6).Move(.175, .335, -.145), Flag(.300, .140, .090).Move(.080, .020, .130), Crystal(.030, .120, GlowFrost, 5).Tip(10).Move(.240, .010, .120), Crystal(.022, .080, Sky, 5).Roll(-14).Move(.275, .010, .080));
    return m.Add(Barrel(.034, .080).Move(.150, .020, .045), Rock(.060, .024, .050, 12, 4, Snow, .004, .1, 0).Move(-.240, .012, .110));
  }

  private static Mesh Algae() {
    var m = new Mesh();
    foreach (var (x, z, r, turn, flower) in ((double, double, double, double, bool)[])[(-.150, -.130, .140, 10, true), (.160, -.180, .115, 80, false), (-.250, .130, .105, 200, false), (.060, .060, .130, 300, false), (.270, .090, .100, 140, true), (-.060, .270, .110, 40, false), (.200, .290, .085, 260, false), (-.310, -.290, .075, 160, false)]) {
      m.Add(LilyPad(r, turn, flower).Repaint((_, _, p) => p.Ramp == Leaf.Ramp ? Lime with { Step = Math.Max(0, p.Step - 1) } : p.Ramp == Blossom.Ramp ? GlowToxic : p).Move(x, .012, z));
    }
    foreach (var (x, z, h) in ((double, double, double)[])[(.330, -.060, .16), (-.030, -.300, .19), (-.340, .010, .15), (.110, .200, .13)]) for (var i = 0; i < 3; i++) m.Add(Hull(Moss, .001, (-.010, 0, 0), (.010, 0, 0), (0, 0, .010), (0, h * (1 - (i * .15)), h * .25)).Turn(i * 120).Move(x, 0, z).Wind(p => p.Y * 4));
    foreach (var (x, z, r) in ((double, double, double)[])[(.040, -.090, .020), (.150, .010, .014), (-.120, .080, .017), (.260, .220, .013), (-.200, .300, .015)]) m.Add(Ball(r, GlowToxic, 8, 5).Move(x, r * .5, z));
    return m;
  }
}
