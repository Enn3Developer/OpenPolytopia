using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Buildings;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>Those that stand in the water, with the waterline at y = 0, or on the ice.</summary>
public static partial class Temples {
  /// <summary>A spring in a basin, a moon that gets full, and in the end a sky of rings around it.</summary>
  private static Mesh Water(int level) {
    var k = At(level, .76, .90, 1.0, 1.06, 1.12);
    var m = Mesh.Of(Lathe(12, Granite, .010, (.330 * k, -.080), (.320 * k, .045)).Smooth(false), Lathe(12, Cream, .008, (.262 * k, .045), (.254 * k, .078)).Smooth(false), Lathe(14, Sea, 0, (.170 * k, .081), (0, .082)), Torus(.176 * k, level == 1 ? .019 : .013, level == 1 ? Tint : Teal, 16, 5).Lift(.080));
    if (level == 1) {
      // Only the spring, and a stone in the color of who has found it.
      m.Add(Lathe(9, Tint, .006, (.066, .070), (.056, .120), (.074, .134)).Smooth(false), Lathe(9, Cream, .004, (.080, .132), (.076, .146)).Smooth(false), Lathe(8, Sky.Light, 0, (.052, .147), (.018, .158), (.012, .196), (.026, .216), (0, .232)));
      for (var i = 0; i < 4; i++) m.Add(Tube(Curve(3, (0, .212, .010), (0, .226, .050), (0, .176, .088), (0, .090, .108)), Taper(10, .007, .010, .012, .010), Sky, 5).Turn((i * 90) + 45));
      return m.Add(LilyPad(.060, 30, true).Move(.200, .004, .290), LilyPad(.046, 250, false).Move(-.240, .004, .250)).Turn(45);
    }
    var (r, y) = (At(level, 0, .140, .170, .184, .196), At(level, 0, .236, .290, .312, .336));
    var tube = r * .20;
    if (level == 2) {
      // A crescent, open towards the sky.
      var path = Enumerable.Range(0, 13).Select(i => { var a = (-132 + (i * 22)) * Math.PI / 180; return new V3(Math.Sin(a) * r, y - (Math.Cos(a) * r), -.010); }).ToArray();
      var thin = Enumerable.Range(0, 13).Select(i => .006 + (tube * Math.Pow(Math.Sin(Math.PI * (i + .5) / 13), .8))).ToArray();
      m.Add(Tube(path, thin, Cream, 7), Tube([.. path.Select(p => p + new V3(0, 0, .026))], [.. thin.Select(t => t * .56)], Tint, 6));
    }
    else {
      m.Add(Torus(r, tube, Cream, 20, 6).Tip(90).Move(0, y, -.010), Torus(r, tube * .53, Tint, 20, 6).Tip(90).Move(0, y, .022));
      m.Add(Plate(Star(5, .044, .021), .026, Gold, .006).Move(0, y + r + .040, 0));
    }
    m.Add(Box(.110, y - r - .030, .090, Cream, .008).Move(0, .070, -.010));
    var heart = At(level, 0, .040, .054, .062, .072);
    m.Add(Rock(heart, heart, heart, 20, 5, GlowFrost, .003).Move(0, y, -.010), Torus(heart * 1.6, .007, Gold, 18, 5).Tip(66).Roll(20).Move(0, y, -.010));
    if (level >= 4) m.Add(Torus(r * 1.18, .010, Gold, 24, 5).Tip(90).Turn(At(level, 0, 0, 0, 64, 90)).Move(0, y, -.010));
    if (level == LEVELS) {
      // A third ring lies flat, and small moons go around on it.
      m.Add(Torus(r * 1.34, .011, Gold, 26, 5).Tip(20).Move(0, y, -.010));
      foreach (var (a, size, paint) in ((double, double, Paint)[])[(20, .026, GlowPearl), (150, .020, Tint), (262, .023, GlowSpirit)]) m.Add(Ball(size, paint, 9, 6).Move(new V3(0, 0, r * 1.34).Rotate((0, 1, 0), a).Rotate((1, 0, 0), 20) + new V3(0, y, -.010)));
      m.Add(Crystal(.034, .130, GlowFrost, 5).Move(0, y + r + .080, 0));
    }
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Column(level == 2 ? .110 : .150, .022).Move(s * .205 * k, .076, .100 * k), Flame(.52, 7 + s).Move(s * .205 * k, level == 2 ? .204 : .246, .100 * k));
      // Water arches into the sea on both sides: more of it every time.
      for (var jet = 0; jet < At(level, 0, 0, 1, 2, 3); jet++) {
        var turn = s * jet * -34;
        m.Add(Tube(Curve(3, (s * .205 * k, .105, -.105 * k), (s * .285 * k, .165 + (jet * .012), -.080 * k), (s * .335 * k, .060, -.050 * k), (s * .345 * k, -.030, -.045 * k)), Taper(10, .014, .018, .018, .014), Sky, 6).Turn(turn));
      }
    }
    m.Add(LilyPad(.070, 30, true).Move(.245, .004, .335), LilyPad(.052, 120, false).Move(.340, .004, .270));
    if (level >= 3) m.Add(LilyPad(.060, 250, false).Move(-.300, .004, .300));
    if (level >= 4) m.Add(LilyPad(.056, 80, true).Move(-.355, .004, .215), LilyPad(.044, 10, false).Move(.150, .004, .400));
    return m.Turn(45);
  }

  /// <summary>A shell on a rock. It opens, somebody leaves a trident next to it, and one day the whole reef has moved in.</summary>
  private static Mesh Ocean(int level) {
    var k = At(level, .74, .88, 1.0, 1.08, 1.14);
    var m = Mesh.Of(Rock(.330 * k, .110, .310 * k, 22, 4, Teal, .012, .1, -.080), Lathe(10, Granite, .008, (.215 * k, .050), (.205 * k, .098)).Smooth(false));
    // How far the shell is open, and how large it is.
    var (size, lean) = (At(level, .56, .80, 1.0, 1.18, 1.40), At(level, 30, 6, -12, -13, -14));
    var fan = new Mesh();
    var ribs = level >= 4 ? 4 : 3;
    for (var i = -ribs; i <= ribs; i++) {
      var h = .270 - (i * i * (level >= 4 ? .0068 : .010));
      fan.Add(Hull(i % 2 == 0 ? Cream : Tint, .010, (-.014, 0, 0), (.014, 0, 0), (-.014, 0, .024), (.014, 0, .024), (-.044, h, -.020), (.044, h, -.020), (-.036, h, .020), (.036, h, .020), (0, h + .042, 0)).Roll(i * -17).Move(i * .012, 0, 0));
    }
    m.Add(fan.Scale(size).Tip(lean).Move(0, .100, -.060 * size));
    if (level >= 4) foreach (var i in (int[])[-3, -1, 1, 3]) m.Add(Ball(.015, Gold, 7, 5).Move(new V3(0, (.300 - (i * i * .0068)) * size, 0).Rotate((0, 0, 1), i * -17).Rotate((1, 0, 0), lean) + new V3(i * .012 * size, .104, -.060 * size)));
    // The half that lies on the rock, scalloped at the edge.
    var tray = Enumerable.Range(0, 15).Select(i => { var a = (-98 + (i * 14)) * Math.PI / 180; var r = i % 2 == 0 ? .186 : .170; return (Math.Sin(a) * r, (Math.Cos(a) * r * .86) - .012); }).ToArray();
    m.Add(Slab(tray, .034, Cream, .010, top: Cream.Light).Scale(Math.Min(size, 1.14), 1, Math.Min(size, 1.14)).Tip(-5).Lift(.110));
    var pearl = At(level, .040, .058, .076, .090, .106);
    m.Add(Ball(pearl, GlowPearl, 16, 11).Move(0, .134 + pearl, .040));
    foreach (var s in level switch { < 3 => (int[])[], < 5 => [1], _ => [-1, 1] }) {
      var (x, z) = (s * .225 * k, -.080 * k);
      var up = At(level, 0, 0, .480, .560, .640);
      m.Add(Peg(.016, up, Gold, .003, 8).Move(x, .020, z), Block(.120, .022, .028, Gold, .006).Move(x, up + .005, z));
      foreach (var d in (double[])[-.050, 0, .050]) m.Add(Plate([(-.012, 0), (.012, 0), (.012, .060), (.021, .068), (0, d == 0 ? .140 : .112), (-.021, .068), (-.012, .060)], .022, Gold, .006).Move(x + d, up + .010, z));
      if (level >= 4) m.Add(Plate([(0, 0), (s * .110, -.016), (s * .096, -.050), (s * .112, -.086), (0, -.070)], .010, Tint, .003).Wind(p => Math.Abs(p.X) * 6).Move(x, up - .030, z));
    }
    (double X, double Z, double H, Paint P)[] corals = [(-.255, .060, .20, Coral), (-.215, -.150, .26, Magenta), (.245, .130, .14, Coral), (-.120, .245, .12, Magenta), (.110, .265, .10, Coral), (.300, .010, .20, Magenta), (-.310, -.040, .28, Coral)];
    foreach (var (x0, z0, h, p) in corals[..At(level, 1, 2, 3, 5, 7)]) {
      var (x, z) = (x0 * k, z0 * k);
      m.Add(Tube([(x, -.02, z), (x + .006, h, z)], [.022, .015], p, 7), Tube([(x, h * .45, z), (x + .050, h * .90, z)], [.015, .011], p, 6), Tube([(x, h * .55, z), (x - .040, h * 1.05, z + .01)], [.015, .011], p, 6), Ball(.018, p.Light, 7, 5).Move(x + .006, h, z), Ball(.015, p.Light, 7, 5).Move(x + .050, h * .92, z), Ball(.015, p.Light, 7, 5).Move(x - .040, h * 1.07, z + .01));
    }
    return m.Turn(45);
  }

  /// <summary>An organ of icicles around a frozen gate. The more pipes, the colder the feet of whoever listens.</summary>
  private static Mesh Ice(int level) {
    var k = At(level, .78, .90, 1.0, 1.06, 1.12);
    var m = Mesh.Of(Lathe(10, Snow, .010, (.350 * k, 0), (.330 * k, .032)).Smooth(false), Lathe(8, Paints.Ice, .008, (.272 * k, .032), (.262 * k, .060)).Smooth(false).Turn(22.5), Lathe(8, Tint, .004, (.240 * k, .060), (.238 * k, .072)).Smooth(false).Turn(22.5), Lathe(8, Snow, .008, (.226 * k, .072), (.216 * k, .094)).Smooth(false).Turn(22.5));
    // The pipes stand in a half circle, the tallest in the middle. Later there is a second row behind.
    var (pipes, tall) = (At(level, 1, 2, 4, 4, 5), At(level, .300, .400, .500, .560, .600));
    var spread = At(level, 34, 30, 23, 23, 20);
    for (var i = -pipes; i <= pipes; i++) {
      var h = tall - (Math.Pow(Math.Abs(i), 1.25) * .052);
      m.Add(Lathe(6, i % 2 == 0 ? Sky : Paints.Ice, .004, (.040, 0), (.043, h * .30), (.031, h * .74), (0, h)).Smooth(false).Zenith(.35, -.35).Move(0, .088, -.158 * k).Turn(i * spread));
      // Each has its mouth, and something inside that answers.
      if (i != 0) m.Add(Block(.016, .044, .012, GlowFrost, .002).Move(0, .088 + (h * .26), -.120 * k).Turn(i * spread));
    }
    if (level >= 4) {
      for (var i = 0; i < At(level, 0, 0, 0, 4, 6); i++) {
        var a = (i - ((At(level, 0, 0, 0, 4, 6) - 1) / 2.0)) * 23;
        var h = At(level, 0, 0, 0, .700, .860) - (Math.Pow(Math.Abs(a) / 23, 1.3) * .085);
        m.Add(Lathe(6, i % 2 == 0 ? Paints.Ice : Sky, .004, (.038, 0), (.041, h * .30), (.029, h * .78), (0, h)).Smooth(false).Zenith(.35, -.35).Move(0, .060, -.228 * k).Turn(a));
        // Their tips have caught some of the northern lights.
        if (level == LEVELS) m.Add(Lathe(6, i % 2 == 0 ? GlowFrost : GlowSpirit, 0, (.0245, h * .835), (.0310, h * .855), (0, h * 1.035)).Smooth(false).Move(0, .060, -.228 * k).Turn(a));
      }
    }
    // The gate, with a crystal of snow that never touches it.
    var (post, half, flake) = (At(level, .110, .150, .190, .200, .215), At(level, .084, .098, .112, .116, .122), At(level, 0, .74, 1.0, 1.12, 1.30));
    foreach (var s in (int[])[-1, 1]) m.Add(Box(.040, post, .046, Snow, .007, .034, .040).Move(s * half, .092, .080), Pyramid(.052, .046, .058, Tint, .005, .010).Move(s * half, .092 + post, .080), Ball(.012, Gold, 7, 5).Move(s * half, .144 + post, .080));
    if (level == 1) m.Add(Lathe(6, Paints.Ice, .004, (.044, .090), (.036, .124), (.050, .138)).Smooth(false).Move(0, 0, .060), Crystal(.030, .090, GlowFrost, 5).Move(0, .136, .060));
    else {
      var arch = .082 + post;
      m.Add(Tube(Curve(4, (-half, arch, .080), (-half * .59, arch + .080, .080), (0, arch + .108, .080), (half * .59, arch + .080, .080), (half, arch, .080)), [.017], Paints.Ice, 6, false));
      var middle = arch - .014 + (level >= 4 ? .010 : 0);
      for (var i = 0; i < 6; i++) m.Add(Mesh.Of(Block(.013, .078, .016, GlowFrost, .003).Lift(.040), Block(.010, .034, .014, GlowFrost, .002).Roll(48).Move(-.014, .058, 0), Block(.010, .034, .014, GlowFrost, .002).Roll(-48).Move(.014, .058, 0)).Scale(flake * .98).Roll(i * 60).Move(0, middle, .080));
      m.Add(Ball(.020 * flake, GlowPearl, 8, 5).Move(0, middle, .088));
    }
    foreach (var (x, z, r, h, tip) in (((double, double, double, double, double)[])[(-.290, .085, .034, .150, 9), (.296, .060, .030, .130, -10), (-.240, .205, .024, .090, 8), (.232, .212, .026, .100, -7)])[..At(level, 2, 3, 4)]) m.Add(Crystal(r, h * At(level, .8, .9, 1, 1.35, 1.7), Sky, 6).Zenith(.3, -.3).Roll(tip).Move(x * k, .012, z * k));
    if (level >= 2) foreach (var s in (int[])[-1, 1]) m.Add(Rock(.024, .034, .024, 13, 6 + s, GlowFrost, .002).Move(s * .172 * k, .118, .168 * k), Lathe(7, Slate, .003, (.024, .090), (.014, .100), (.027, .116)).Smooth(false).Move(s * .172 * k, 0, .168 * k));
    return m.Turn(45);
  }
}
