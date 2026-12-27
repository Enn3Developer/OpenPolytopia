using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// From a box on a post that has to be pushed into the wind to a tower with a gallery, a granary, a silo and a little sister. It looks at the
/// player, so it's drawn from the front: +Z is towards the table's edge, and everything is turned by 45 degrees in the end.
/// </summary>
public static partial class Workshops {
  private static Mesh Windmill(int level, Model plan) {
    var m = new Mesh();
    // How high the hub is, how far in front, and how large the sails are: they have to pass over the gallery.
    var hub = At(level, .96 * HUB, .368, .436, .520, .560, .585, .610, .690);
    var sails = At(level, .62, .80, 1.0, 1.06, .90, .93, .97, 1.12);
    void Place(string name, V3 at, double scale) => plan.Socket(name, at.Rotate((0, 1, 0), 45), scale);

    if (level < 3) {
      var k = level == 1 ? .96 : 1.06;
      m.Add(PostMill(k, hub - (k * HUB), stairs: true));
      Place("sails", (0, hub, k * SHAFT), sails);
    }
    else {
      var stage = level >= 4 ? .130 : 0;
      var (foot, neck) = (At(level, 0, 0, .168, .166, .172, .176, .180, .188), At(level, 0, 0, .116, .116, .120, .122, .124, .132));
      m.Add(Lathe(8, Granite, .008, (.212, 0), (.204, .046)).Smooth(false));
      if (level >= 4) m.Add(Lathe(8, Granite.Light, .006, (.196, .040), (.188, stage)).Smooth(false), Gallery(.252, stage));
      var bottom = Math.Max(stage, .046);
      m.Add(Lathe(8, Cream.Light, .010, (foot, bottom), (neck, hub - .004)).Smooth(false));
      double Wall(double y) => (foot + ((neck - foot) * (y - bottom) / (hub - .004 - bottom))) * Math.Cos(Math.PI / 8);
      // A belt in the middle, and one more for the pride of it.
      foreach (var y in level == LEVELS ? (double[])[.46, .80] : [.46]) {
        var at = bottom + ((hub - bottom) * y);
        m.Add(Lathe(8, level == LEVELS && y > .5 ? Tint : Walnut, .004, ((Wall(at) / .924) + .007, at), ((Wall(at + .024) / .924) + .007, at + .024)).Smooth(false));
      }
      m.Add(Gate(.060, .100).Move(0, level >= 4 ? .012 : .044, level >= 4 ? .183 : Wall(.10) + .002));
      foreach (var (turn, up) in ((double, double)[])[(0, .66), (-45, .30), (45, .30), (45, .74)]) {
        var y = bottom + ((hub - bottom) * up);
        if (turn != 0 || level < 4) m.Add(Pane(.040, .048).Tip(-7).Move(0, y, Wall(y) + .002).Turn(turn));
      }
      // The cap turns with the wind, and wears the color of the owner.
      m.Add(Lathe(8, Tint, .010, (neck + .040, hub - .012), (neck + .032, hub + .010), (.050, hub + .128), (.016, hub + .160)).Smooth(false), Ball(.020, Gold, 8, 5).Lift(hub + .168));
      // Where there is a gallery the sails go around in front of its railing.
      var ahead = level >= 4 ? .232 : .206;
      m.Add(Lathe(8, Walnut, .003, (.024, 0), (.021, ahead - .120)).Tip(90).Move(0, hub, .118));
      Place("sails", (0, hub, ahead), sails);
      if (level == LEVELS) m.Add(Streamer(.120, .130, .070).Lift(hub + .160));
    }

    if (level >= 5) m.Add(Granary(level));
    if (level >= 6) m.Add(Silo(At(level, 0, 0, 0, 0, 0, .400, .420, .440)));
    if (level >= 7) {
      // Somebody bakes in the granary by now.
      Place("smoke", new V3(.338 + .052, .366, -.040 - .060), 1);
      // The little sister, on a mound of her own.
      var (k, up) = level == 7 ? (.78, .075) : (.88, .110);
      m.Add(Lathe(8, Granite, .006, (.128, 0), (.110, up)).Smooth(false).Move(SISTER), PostMill(k, up).Move(SISTER));
      Place("sails_2", SISTER + new V3(0, up + (k * HUB), k * SHAFT), level == 7 ? .60 : .70);
    }

    // What has been ground already.
    (double X, double Z, double K)[] sacks = [(.215, .180, 1), (.262, .125, .85), (-.205, .205, .95), (.150, .240, .9), (-.262, .155, .9), (-.150, .265, 1), (.090, .290, .85), (-.090, .305, .9)];
    foreach (var (x, z, k) in sacks[..At(level, 1, 3, 4, 5, 5, 6, 7, 8)]) m.Add(Sack(k * 1.12).Turn(x * 500).Move(x * (level < 3 ? .86 : 1), 0, z * (level < 3 ? .90 : 1)));
    if (level == LEVELS) m.Add(Cart().Turn(-24).Move(.235, 0, .245));
    return m.Turn(45);
  }

  private static readonly V3 SISTER = (-.432, 0, -.030);
  /// <summary>Where the hub of a mill on a post is, above its foot and in front of the post.</summary>
  private const double HUB = .286, SHAFT = .156;

  /// <summary>Mill in a box on a post, which has to be pushed into the wind.</summary>
  private static Mesh PostMill(double k, double foot, bool stairs = false) {
    var mill = new Mesh();
    // Crossed beams on the ground, and what holds the post up.
    foreach (var a in (double[])[45, 135]) mill.Add(Block(.026, .026, .256, Oak, .003).Lift(.013).Turn(a));
    for (var i = 0; i < 4; i++) mill.Add(Beam((0, .016, .112), (0, .112, .014), .0235, Oak.Light, 0).Turn(45 + (i * 90)));
    mill.Add(Peg(.027, .140, Walnut, 0, 7));
    mill.Add(Box(.204, .200, .190, Cream, .008).Lift(.124), Block(.216, .018, .202, Walnut, .003).Lift(.132));
    foreach (var s in (int[])[-1, 1]) mill.Add(Box(.017, .196, .016, Walnut, 0).Move(s * .098, .126, .0935));
    foreach (var y in (double[])[.190, .252]) mill.Add(Block(.206, .010, .008, Oak, 0).Move(0, y, .096), Block(.008, .010, .190, Oak, 0).Move(.103, y, 0));
    // Roof with its gable towards the wind.
    mill.Add(Gable(.246, .112, .250, Tint, .011).Turn(90).Lift(.318), Block(.026, .020, .264, Walnut, .003).Lift(.430), Pane(.044, .044).Turn(90).Move(.103, .222, .010), Pane(.040, .040).Move(-.050, .222, .097));
    mill.Add(Lathe(8, Walnut, .002, (.022, 0), (.020, SHAFT - .076)).Tip(90).Move(0, HUB, .090));
    if (stairs) {
      // Next to the mound, down to the ground.
      var deep = foot / k;
      foreach (var s in (int[])[-1, 1]) mill.Add(Beam((.216 + (deep * .855), .002 - deep, -.030 + (s * .034)), (.098, .140, -.030 + (s * .034)), .014, Oak, 0));
      for (var i = -(int)(deep / .031); i < 4; i++) mill.Add(Block(.032, .010, .070, Oak.Light, 0).Move(.198 - (i * .027), .024 + (i * .031), -.030));
    }
    var m = mill.Scale(k).Lift(foot);
    return stairs && foot > .02 ? m.Add(Lathe(8, Granite, .006, (.160, 0), (.150, foot + .004)).Smooth(false)) : m;
  }

  /// <summary>Wooden balcony all around the tower.</summary>
  private static Mesh Gallery(double r, double y) {
    var m = Lathe(8, Oak, .005, (r, y), (r - .003, y + .016)).Smooth(false);
    for (var i = 0; i < 8; i++) {
      m.Add(Mesh.Of(Box(.015, .056, .015, Walnut, 0).Move(0, y + .014, r - .014), Beam((0, y - .072, r - .072), (0, y + .002, r - .022), .015, Walnut, 0)).Turn((i * 45) + 22.5));
      var half = (r - .014) * Math.Sin(Math.PI / 8);
      m.Add(Mesh.Of(Block(half * 2, .010, .011, Birch, 0).Lift(y + .066), Block(half * 2, .007, .008, Birch, 0).Lift(y + .042)).Move(0, 0, (r - .014) * Math.Cos(Math.PI / 8)).Turn(i * 45));
    }
    return m;
  }

  /// <summary>Where the grain waits, on the right: somebody bakes in there too, by now.</summary>
  private static Mesh Granary(int level) {
    var m = Mesh.Of(Box(.224, .024, .244, Granite, .006), Box(.196, .132, .216, Birch, .007).Lift(.022));
    foreach (var s in (int[])[-1, 1]) m.Add(Box(.016, .130, .016, Walnut, 0).Move(s * .092, .022, .104));
    m.Add(Block(.204, .013, .224, Walnut, 0).Lift(.100), StripedRoof(.262, .112, .236, 2).Turn(90).Lift(.150));
    m.Add(Gate(.066, .082).Move(-.022, .022, .108), Pane(.040, .038).Move(0, .186, .112), Pane(.040, .044).Turn(90).Move(.098, .090, .020));
    if (level >= 7) m.Add(Chimney(.050, .150, Brick, GlowFire).Move(.052, .200, -.060));
    return m.Move(.338, 0, -.040);
  }

  /// <summary>Round store with hoops around it, taller than the granary that it stands behind, and the chute to the mill.</summary>
  private static Mesh Silo(double h) => Mesh.Of(
    Lathe(10, Granite, .005, (.104, 0), (.100, .028)).Smooth(false), Lathe(10, Straw, .004, (.090, .026), (.086, h)).Smooth(false), Lathe(10, Walnut, 0, (.094, h * .34), (.094, (h * .34) + .013)).Smooth(false), Lathe(10, Walnut, 0, (.092, h * .72), (.092, (h * .72) + .013)).Smooth(false),
    Lathe(10, Tint, .007, (.118, h - .006), (.112, h + .010), (.016, h + .108)).Smooth(false), Ball(.013, Gold, 6, 4).Lift(h + .114), Beam((-.060, h - .030, .010), (-.180, h - .110, .050), .028, Oak, .003)).Move(.246, 0, -.238);

  /// <summary>Hand cart with two wheels and what has to go to the market.</summary>
  private static Mesh Cart() {
    var m = Mesh.Of(Box(.110, .012, .150, Oak, .003).Lift(.046), Box(.012, .034, .150, Oak, 0).Move(-.052, .050, 0), Box(.012, .034, .150, Oak, 0).Move(.052, .050, 0));
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(10, Walnut, .003, (.044, 0), (.044, .012)).Roll(s * -90).Move(s * .060, .044, -.010), Beam((s * .046, .052, .070), (s * .034, .030, .170), .010, Walnut, 0));
    return m.Add(Sack(1).Move(-.022, .056, -.036), Sack(.95).Move(.026, .056, -.030), Sack(.9).Turn(30).Move(.002, .056, .030));
  }

  /// <summary>Six long sails with a wooden lattice, for those who have more than enough wind. They spin around Z, like the small ones.</summary>
  private static Mesh BigSails() {
    const double R = .395;
    var m = Mesh.Of(Lathe(8, Gold, .005, (.044, 0), (.036, .030), (.012, .042)).Tip(90));
    for (var i = 0; i < 6; i++) {
      var sail = Mesh.Of(Block(.017, R - .014, .015, Walnut, .003).Lift((R + .014) / 2), Plate([(.004, .105), (.074, .112), (.086, R), (.004, R)], .009, Cream.Light, .002).Move(0, 0, .003));
      sail.Add(Plate([(.006, R - .112), (.0835, R - .112), (.0885, R + .003), (.006, R + .003)], .013, Tint, .002).Move(0, 0, .0035), Plate([(-.026, .150), (-.004, .140), (-.004, R - .010), (-.026, R - .030)], .008, Oak, 0).Move(0, 0, .002));
      foreach (var y in (double[])[.116, .198, R - .114]) sail.Add(Block(.088, .009, .013, Walnut, 0).Move(.044, y, .009));
      m.Add(sail.Turn(7).Roll(i * 60).Move(0, 0, .018));
    }
    return m;
  }
}
