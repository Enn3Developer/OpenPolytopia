using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Buildings;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// Temples get better on their own as time goes by, from level 1 to 5. The third is the one that everybody knows: before it they are places
/// where somebody has only just begun to believe in something, after it they are what others come to see from far away.
/// </summary>
public static partial class Temples {
  private const int LEVELS = 5;

  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<int, Mesh>)[])[("field_temple", Field), ("forest_temple", Forest), ("mountain_temple", Mountain), ("water_temple", Water), ("ocean_temple", Ocean), ("ice_temple", Ice)]) {
      var afloat = name is "water_temple" or "ocean_temple" or "ice_temple";
      for (var level = 1; level <= LEVELS; level++) yield return new Model($"buildings/{name}_{level}", build(level)) { Grounded = !afloat, Wades = !afloat && name != "mountain_temple" };
    }
  }

  /// <summary>Something for every level, from the first to the last.</summary>
  private static T At<T>(int level, params T[] values) => values[Math.Min(level, values.Length) - 1];

  private static double[] Taper(int points, params double[] keys) => [.. Enumerable.Range(0, points).Select(i => {
    var t = (double)i / (points - 1) * (keys.Length - 1);
    var k = Math.Min((int)t, keys.Length - 2);
    return keys[k] + ((keys[k + 1] - keys[k]) * (t - k));
  })];

  /// <summary>Two rocks of fire, one in the other.</summary>
  private static Mesh Flame(double k, int seed = 4, Paint? outside = null, Paint? inside = null) => Mesh.Of(
    Rock(.052 * k, .080 * k, .052 * k, 14, seed, outside ?? GlowFire, .002), Rock(.028 * k, .058 * k, .028 * k, 12, seed + 2, inside ?? GlowLava, .002).Move(.012 * k, .030 * k, .010 * k));

  // In the fields -----------------------------------------------------------------------------------------------------------------------

  /// <summary>A bowl of fire: first under the open sky, then under cloth, under a dome, and under two floors of columns.</summary>
  private static Mesh Field(int level) {
    var wide = At(level, .420, .540, .660, .690, .710);
    var m = Mesh.Of(Box(wide, .040, wide, Granite, .010), Box(wide - .100, .040, wide - .100, Cream, .009).Lift(.040));
    if (level >= 3) m.Add(Box(wide - .190, .036, wide - .190, Cream, .009).Lift(.080));
    var floor = level < 3 ? .080 : .116;
    for (var i = 0; i < At(level, 1, 2, 3); i++) m.Add(Box(At(level, .140, .170, .200, .230, .260), At(level, .040, .038) + (i * .038), .046, Granite.Light, .005).Move(0, 0, (wide / 2) + At(level, .022, .046, .070) - (i * .046)));

    // The fire that has been there from the first day.
    if (level == 1) m.Add(Box(.150, .090, .150, Cream, .010, .130, .130).Lift(floor), Box(.162, .010, .108, Tint, .003).Lift(floor + .088), Lathe(9, Brass, .003, (.022, floor + .096), (.052, floor + .122), (.046, floor + .126)), Flame(.72).Lift(floor + .162));
    else m.Add(Lathe(10, Brass, .004, (.036, floor), (.018, floor + .034), (.022, floor + .056), (.070, floor + .090), (.062, floor + .094)), Flame(level == 2 ? .85 : 1).Lift(floor + (level == 2 ? .128 : .139)));
    if (level == 1) {
      foreach (var (x, z, h) in ((double, double, double)[])[(-.150, -.150, .130), (.150, -.150, .090), (-.150, .150, .070)]) m.Add(Box(.070, .016, .070, Cream, .004).Move(x, floor - .002, z), Lathe(8, Cream, .003, (.024, floor + .012), (.022, floor + h)).Smooth(false).Move(x, 0, z));
      return m;
    }

    var (span, tall) = (At(level, 0, .155, .180, .185, .190), At(level, 0, .230, .330, .330, .310));
    foreach (var x in (int[])[-1, 1]) foreach (var z in (int[])[-1, 1]) m.Add(Column(tall, level == 2 ? .022 : .026).Move(x * span, floor - .002, z * span));
    var y = floor - .002 + tall;
    if (level == 2) {
      // A frame with a cloth over it, until there is money for a roof.
      foreach (var s in (int[])[-1, 1]) m.Add(Block(.380, .022, .030, Cream, .004).Move(0, y + .010, s * span), Block(.030, .022, .380, Cream, .004).Move(s * span, y + .010, 0));
      return m.Add(Box(.400, .070, .400, Tint, .010, .070, .070).Lift(y + .020), Ball(.018, Gold, 8, 5).Lift(y + .098));
    }
    m.Add(Box(.450, .040, .450, Cream, .010).Lift(y));
    y += .040;
    if (level >= 4) {
      // More columns at the sides, and a fire on every corner of the steps.
      foreach (var (x, z) in ((double, double)[])[(-span, 0), (span, 0), (0, -span)]) m.Add(Column(tall, .022).Move(x, floor - .002, z));
      foreach (var (x, z) in ((int, int)[])[(1, 1), (-1, 1), (1, -1), (-1, -1)]) m.Add(Box(.058, .070, .058, Granite.Light, .006, .048, .048).Move(x * .300, .038, z * .300), Lathe(7, Gold, .002, (.018, .106), (.036, .126), (.032, .130)).Move(x * .300, 0, z * .300), Flame(.46, 6 + x + (z * 2)).Move(x * .300, .150, z * .300));
      // Only a band at first, the whole roof when nobody counts any more.
      m.Add(Block(.464, .014, .464, Gold, .003).Lift(level == LEVELS ? y - .004 : y - .013));
    }
    if (level == LEVELS) {
      // The second floor: a ring of small columns, with a light in the middle that is never put out.
      m.Add(Lathe(16, Cream, .004, (.202, y), (.200, y + .020)), Lathe(12, GlowWindow, 0, (.105, y + .018), (.105, y + .136)).Smooth(false));
      for (var i = 0; i < 8; i++) m.Add(Lathe(7, Cream.Light, .002, (.016, y + .018), (.013, y + .132)).Smooth(false).Move(0, 0, .162).Turn((i * 45) + 22.5));
      m.Add(Lathe(16, Cream, .004, (.196, y + .130), (.200, y + .150)));
      y += .150;
    }
    m.Add(Lathe(16, Tint, .008, (.190, y), (.198, y + .018), (.180, y + .078), (.128, y + .132), (.058, y + .164), (0, y + .173)), Lathe(16, Gold, .004, (.202, y - .004), (.204, y + .012)));
    if (level >= 4) for (var i = 0; i < 8; i++) m.Add(Tube([(0, y + .018, .199), (0, y + .078, .182), (0, y + .132, .130), (0, y + .166, .058)], [.0065, .0065, .006, .005], Gold, 4).Turn(i * 45));
    if (level < LEVELS) return m.Add(Ball(.026, Gold, 9, 6).Lift(y + .185), Cone(.014, .060, Gold, 6).Lift(y + .201));
    return m.Add(Ball(.024, Gold, 9, 6).Lift(y + .184), Plate(Star(8, .060, .030), .020, Gold, .005).Turn(45).Lift(y + .258));
  }

  // In the woods ----------------------------------------------------------------------------------------------------------------------------

  /// <summary>Two trees that somebody has planted next to a stone that glows. They grow towards each other, and then above everything.</summary>
  private static Mesh Forest(int level) {
    var r = At(level, .270, .315, .350, .365, .385);
    var m = Mesh.Of(Lathe(10, Stone, .010, (r, 0), (r - .020, .038)).Smooth(false), Lathe(10, Stone, .008, (r * .715, .038), (r * .680, .070, Moss)).Smooth(false));
    var top = At(level, .0, .0, .455, .500, .600);
    foreach (var s in (int[])[-1, 1]) {
      if (level == 1) {
        m.Add(Tube(Curve(3, (s * .185, .040, 0), (s * .200, .130, .004), (s * .172, .225, 0)), Taper(7, .024, .017, .011), Mud, 6, smooth: false), Rock(.062, .050, .058, 14, 5 + s, Leaf, .005).Soften().Move(s * .168, .250, 0), Rock(.036, .030, .036, 11, 9 + s, Moss, .004).Soften().Move(s * .210, .190, .012));
        continue;
      }
      if (level == 2) {
        m.Add(Tube(Curve(4, (s * .200, .045, 0), (s * .228, .165, .008), (s * .186, .290, 0), (s * .104, .358, -.004)), Taper(13, .042, .034, .027, .016), Mud, 7, smooth: false), Rock(.092, .068, .084, 18, 5 + s, Leaf, .006).Soften().Move(s * .138, .375, -.006), Rock(.056, .044, .056, 14, 9 + s, Moss, .005).Soften().Move(s * .240, .285, .024));
        m.Add(Hull(Mud, .004, (s * .186, .038, .034), (s * .244, .038, .018), (s * .268, .037, .090), (s * .220, .037, .104), (s * .216, .086, .034)));
        continue;
      }
      var up = top / .455;
      m.Add(Tube(Curve(4, (s * .215, .050, 0), (s * .245, .200 * up, .010), (s * .185, .370 * up, 0), (s * .040, .455 * up, -.005), (s * -.060, .430 * up, 0)), [.. Taper(17, .056, .040, .034, .026, .004).Select(t => t * (level == LEVELS ? 1.25 : level == 4 ? 1.10 : 1))], Mud, 7, smooth: false));
      var crown = Mesh.Of(Rock(.110 * up, .080 * up, .100 * up, 20, 5 + s, Leaf, .006).Soften().Move(s * .200, .430 * up, -.010), Rock(.070 * up, .055 * up, .070 * up, 16, 9 + s, Moss, .005).Soften().Move(s * .275, .335 * up, .030));
        m.Add(crown);
      m.Add(Hull(Mud, .005, (s * .200, .040, .040), (s * .270, .040, .020), (s * .300, .038, .110), (s * .240, .038, .130), (s * .235, .100, .040)));
      m.Add(Tube([(s * .105, .440 * up, .010), (s * .110, (.440 * up) - .110, .015)], [.004], Walnut, 4), Lathe(6, Tint, .003, (.018, .268), (.030, .280, GlowWindow), (.030, .312, Tint), (.012, .332)).Smooth(false).Move(s * .110, (.440 * up) - .440, .015));
      if (level < 4) continue;
      // Two more lamps, blossoms, and a root to sit on.
      m.Add(Tube([(s * .212, .380 * up, .040), (s * .216, (.380 * up) - .090, .046)], [.0035], Walnut, 4), Lathe(6, Tint, .003, (.015, .240), (.025, .250, GlowWindow), (.025, .276, Tint), (.010, .292)).Smooth(false).Move(s * .216, (.380 * up) - .380, .046));
      foreach (var (x, y, z, p) in ((double, double, double, Paint)[])[(.170, .480, .075, Blossom), (.245, .440, .055, Rose), (.285, .372, .078, Blossom), (.120, .500, .060, Rose), (.225, .516, .020, Blossom)]) m.Add(Ball(.021, p, 6, 4).Move(s * x, y * up, z));
    }
    var stone = At(level, .034, .042, .050, .058, .070);
    var high = At(level, .150, .205, .262, .285, .325);
    if (level == 1) m.Add(Lathe(8, Mud, .005, (.058, .066), (.050, .112)).Smooth(false).Repaint((_, n, p) => n.Y > .9 ? Birch : p));
    else m.Add(Lathe(6, Stone, .006, (.060, .066), (.046, high - .112), (.066, high - .090)).Smooth(false));
    m.Add(Rock(stone, stone, stone, 18, 7, GlowSpirit, .003).Lift(high));
    if (level >= 2) m.Add(Torus(stone * 1.60, .007, Gold, 16, 5).Tip(18).Lift(high));
    if (level >= 3) m.Add(Rock(.130 * top / .455, .070 * top / .455, .115 * top / .455, 20, 13, Leaf, .006).Soften().Lift(top + .050));
    if (level >= 4) m.Add(Torus(stone * 1.95, .006, Gold, 18, 5).Tip(-24).Roll(30).Lift(high));
    if (level == 4) {
      // The two of them have begun to grow upwards together.
      foreach (var (x, y, z, k, seed) in ((double, double, double, double, int)[])[(-.082, .622, -.020, .104, 14), (.086, .606, -.024, .096, 15), (.004, .690, -.030, .088, 16)]) m.Add(Rock(k, k * .74, k * .94, 18, seed, seed % 2 == 0 ? Leaf : Moss, .006).Soften().Move(x, y, z));
      foreach (var (x, y, z, p) in ((double, double, double, Paint)[])[(.030, .700, .052, Blossom), (-.110, .640, .062, Rose), (.120, .615, .056, Blossom), (-.030, .600, .100, Blossom)]) m.Add(Ball(.021, p, 6, 4).Move(x, y, z));
    }
    if (level == LEVELS) {
      // The crown has become a wood of its own, and what glows has begun to wander.
      foreach (var (x, y, z, k, seed) in ((double, double, double, double, int)[])[(-.115, .735, -.030, .120, 14), (.115, .725, -.030, .115, 15), (0, .800, -.040, .125, 16), (0, .690, .070, .085, 17)]) m.Add(Rock(k, k * .74, k * .94, 18, seed, seed % 2 == 0 ? Leaf : Moss, .006).Soften().Move(x, y, z));
      foreach (var (x, y, z, p) in ((double, double, double, Paint)[])[(.020, .895, .010, Blossom), (-.120, .810, .050, Rose), (.121, .785, .044, Blossom), (.038, .757, .114, Rose), (-.050, .745, .140, Blossom)]) m.Add(Ball(.023, p, 6, 4).Move(x, y, z));
      foreach (var (x, y, z) in ((double, double, double)[])[(-.170, .240, .130), (.150, .200, .180), (.060, .430, .150), (-.080, .480, .120), (.250, .330, .150), (-.270, .180, .180)]) m.Add(Ball(.0125, GlowSpirit, 7, 5).Move(x, y, z));
    }
    foreach (var (x, z) in (((double, double)[])[(.120, .250), (-.150, .230), (.265, .150)])[..At(level, 1, 2, 3)]) m.Add(Toadstool(.028, .055, Crimson, Cream, (int)(x * 100) + 40, 4).Move(x * r / .350, .036, z * r / .350));
    for (var i = 0; i < At(level, 1, 2, 3); i++) m.Add(Box(.110, .018, .070, Granite, .005).Turn((i * 14) - 10).Move((i % 2 * .03) - .01, 0, r - .005 + (i * .048) - (level >= 4 ? .030 : 0)));
    return m.Turn(45);
  }

  // Up in the mountains ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>Stands on the ledge, so it can only grow upwards: a bell between two posts gets a roof, and another one, and another one.</summary>
  private static Mesh Mountain(int level) {
    var wide = At(level, .280, .320, .360, .370, .380);
    var m = Mesh.Of(Box(wide, .030, wide, Granite, .008), Box(wide - .080, .030, wide - .080, Granite.Light, .007).Lift(.030));
    var (posts, reach) = (At(level, .200, .230, .300, .310, .320), At(level, .078, .090, .100, .105, .110));
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(8, level == 1 ? Walnut : Brick, .003, (.022, .060), (.018, posts)).Move(s * reach, 0, 0), Lathe(8, Granite, .003, (.034, .058), (.028, .080)).Move(s * reach, 0, 0));
    if (level == 1) {
      // Two posts, a beam and a rag: one has to begin somewhere.
      m.Add(Block(.240, .026, .036, Walnut, .005).Lift(.200), Block(.212, .018, .026, Walnut, .004).Lift(.168));
      foreach (var s in (int[])[-1, 1]) m.Add(Plate([(-.020, 0), (.020, 0), (.018, -.056), (-.002, -.070), (-.018, -.052)], .008, Tint, .002).Move(s * .050, .190, .022));
      m.Add(Lathe(9, Brass, .003, (.034, .098), (.030, .106), (.024, .136), (.012, .154), (0, .158)), Ball(.009, Iron, 6, 4).Lift(.096));
      return m.Add(Rock(.040, .032, .036, 11, 3, Stone, .004, .1, 0).Move(-.105, .028, .095), Rock(.026, .022, .024, 10, 5, Stone.Light, .003, .1, 0).Move(-.102, .056, .092), Rock(.016, .014, .015, 9, 7, Stone, .002, .1, 0).Move(-.104, .076, .094)).Turn(45);
    }
    m.Add(Block(reach * 2.6, .026, .034, Brick, .005).Lift(posts - .048));
    (double W, double Y)[] roofs = level switch {
      2 => [(.330, .226)],
      3 => [(.370, .296), (.260, .362)],
      4 => [(.390, .306), (.300, .376), (.210, .446)],
      _ => [(.400, .316), (.330, .400), (.260, .484), (.190, .568)],
    };
    foreach (var ((w, y), i) in roofs.Select((roof, i) => (roof, i))) {
      // The last ones have rooms between them, and somebody lives there.
      if (level == LEVELS && i > 0) m.Add(Box(w * .62, .060, .084, Cream, .004).Lift(y - .034), Block(w * .30, .026, .092, GlowWindow, 0).Lift(y - .008));
      else if (i > 0) m.Add(Block(w * .52, .034, .056, Brick, 0).Lift(y));
      m.Add(Hull(Tint, .007, (-w * .5, y + .012, -.075), (w * .5, y + .012, -.075), (-w * .5, y + .012, .075), (w * .5, y + .012, .075), (-w * .36, y + .062, 0), (w * .36, y + .062, 0), (-w * .36, y, -.060), (w * .36, y, -.060), (-w * .36, y, .060), (w * .36, y, .060)));
      foreach (var s in (int[])[-1, 1]) m.Add(Tube([(s * w * .44, y + .018, 0), (s * w * .53, y + .036, 0)], [.014, .003], Gold, 6));
    }
    var ridge = roofs[^1].Y + .070;
    if (level < LEVELS) m.Add(Ball(.018, Gold, 8, 5).Lift(ridge));
    else m.Add(Lathe(8, Gold, .003, (.024, ridge - .010), (.012, ridge + .010), (.022, ridge + .026), (.009, ridge + .046), (.015, ridge + .060), (0, ridge + .110)));
    var bell = At(level, 0, .80, 1, 1.05, 1.10);
    m.Add(Tube((0, posts - .055, 0), (0, posts - .086, 0), .004, Walnut, 4), Mesh.Of(Lathe(10, Brass, .004, (.056, -.104), (.050, -.092), (.042, -.042), (.024, -.008), (0, 0)), Ball(.014, Iron, 7, 5).Lift(-.106)).Scale(bell).Lift(posts - .086));
    m.Add(Box(.130, .028, .050, Granite, .005).Move(0, 0, (wide / 2) + .020));
    var lamps = (wide / 2) - .035;
    foreach (var s in (int[])[-1, 1]) if (level >= 3 || s > 0) m.Add(Lathe(6, Granite, .003, (.022, .030), (.016, .080), (.030, .092, GlowFire), (.030, .122, Granite), (.008, .148)).Smooth(false).Move(s * lamps, 0, lamps));
    if (level >= 4) {
      // Paper lamps at both ends of the lowest roof, and of the next one when there are four.
      foreach (var (w, y) in level == LEVELS ? roofs[..2] : roofs[..1]) {
        foreach (var s in (int[])[-1, 1]) {
          var (x, hang) = (s * w * .47, y - .020);
          m.Add(Tube((x, y + .020, 0), (x, hang, 0), .0028, Walnut, 4), Lathe(7, Crimson, .002, (.010, hang - .046), (.019, hang - .037, GlowFire), (.019, hang - .012, Crimson), (.010, hang)).Smooth(false).Move(x, 0, 0));
        }
      }
    }
    return m.Turn(45);
  }
}
