using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Special.Props;

namespace ModelForge.Models.Special;

/// <summary>Trolls. They were here before the trees, and some of the trees are growing on them.</summary>
public sealed class Bardur() : Edition("bardur") {
  private static readonly Paint _skin = Olive.Light;

  // The head -----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Wide, low, and thinking as hard as it can. The hat belonged to somebody smaller.</summary>
  private static Mesh Troll(bool hat = true, double ears = 1, bool hair = true) {
    var m = Ball(R, _skin, 18, 12).Scale(1.14, .94, 1.02).Move(_center);
    m.Add(Hull(_skin, .010, (-.120, .150, .060), (.120, .150, .060), (-.100, .176, .070), (.100, .176, .070), (-.092, .146, .126), (.092, .146, .126), (-.080, .164, .122), (.080, .164, .122), (0, .140, .140), (0, .158, .138)));
    m.Add(Hull(_skin.Shade, .010, (-.110, .010, .050), (.110, .010, .050), (-.090, .062, .080), (.090, .062, .080), (-.070, .010, .124), (.070, .010, .124), (-.060, .050, .140), (.060, .050, .140)));
    m.Add(Tube([(-.070, .063, .125), (-.024, .055, .139), (.030, .057, .138), (.074, .069, .123)], [.004, .006, .006, .004], Ink, 5));
    foreach (var (x, h) in ((double, double)[])[(-.052, .034), (.056, .026)]) m.Add(Cone(.013, h, Cream, 6).Tip(12).Move(x, .056, .138));
    // A nose to be proud of.
    m.Add(Hull(_skin.Light, .010, (-.022, .138, .110), (.022, .138, .110), (-.036, .078, .116), (.036, .078, .116), (-.042, .076, .176), (.042, .076, .176), (-.030, .100, .206), (.030, .100, .206), (-.024, .070, .200), (.024, .070, .200), (0, .120, .180)));
    foreach (var s in _sides) {
      m.Add(Ball(.0150, Ink, 9, 6).Scale(1, 1.35, .5).Move(s * .056, .124, .1335), Ball(.0050, Snow.Edge, 5, 4).Move((s * .056) + .005, .132, .1405));
      m.Add(Mesh.Of(Hull(_skin, .008, (0, .032, .038), (.006, -.026, .040), (.010, .002, .000), (.140, .000, -.016), (.106, -.042, .006), (.060, .040, .010)), Hull(Rose, .003, (.026, .016, .027), (.028, -.014, .028), (.106, -.008, -.003), (.060, .002, .024))).Scale(ears).Scale(s, 1, 1).Move(s * .130, .118, -.024));
      m.Add(Hull(Moss, .004, (s * .024, .164, .132), (s * .094, .158, .108), (s * .028, .184, .118), (s * .092, .182, .096), (s * .022, .154, .150), (s * .098, .146, .118), (s * .058, .188, .116)));
    }
    // His hair is what grows on the north side.
    for (var row = 0; row < 2 && hair; row++) {
      for (var i = 0; i < 5 + (row * 3); i++) m.Add(Plate(Petal(.076, row == 0 ? .150 : .110, .4), .020, (i + row) % 2 == 0 ? Pine : Moss.Shade, .006).Tip(196 - (row * 8)).Move(0, row == 0 ? .150 : .196, .134 + (row * .012)).Turn(180 + ((i - ((4 + (row * 3)) / 2.0)) * 23)));
    }
    if (!hat) return m;
    m.Add(Torus(.020, .0065, Brass, 10, 5).Roll(90).Move(.236, .066, -.018));
    m.Add(Lathe(12, Tint, .010, (.104, 0), (.108, .030), (.088, .076), (.046, .104), (0, .112)).Tip(-14).Roll(-7).Move(.004, .234, -.022), Torus(.106, .034, Mud, 13, 7).Whittle(.007, 3).Scale(1, 1.1, 1).Tip(-14).Roll(-7).Move(0, .222, -.018));
    return m.Add(Shroom(.034, .056, 4).Roll(-24).Move(.112, .226, .012), Shroom(.022, .036, 5).Roll(-38).Move(.140, .200, .020));
  }

  public override Mesh Head() => Troll();

  // On foot ----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>As wide as he is tall, with feet that have never met a shoe, moss on the shoulders, and a tail that gives everything away.</summary>
  private static Mesh Body(Paint? cloth = null, bool stand = true) {
    var shirt = cloth ?? Tint;
    var m = Mesh.Of(stand ? Stand() : new Mesh(), Lathe(14, shirt, .008, (.142, .066, shirt.Shade), (.152, .090, shirt), (.140, .190, Mud), (.143, .220, shirt), (.140, .300), (.104, .356), (.06, .382)), Torus(.146, .022, Mud, 14, 6).Whittle(.004, 4).Lift(.080), Block(.046, .040, .018, Brass, .005).Move(0, .205, .140), Feet());
    foreach (var s in _sides) m.Add(Rock(.054, .030, .058, 14, 40 + s, Moss, .005).Roll(s * -32).Move(s * .108, .336, -.004));
    return m.Add(Tail((.040, .110, -.120), (.090, .072, -.200), (.180, .092, -.210), (.215, .170, -.180)));
  }

  private static Mesh Feet(double x = .074, double z = 0) {
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Hull(_skin, .010, (s * (x - .040), .042, -.050 + z), (s * (x + .032), .042, -.050 + z), (s * (x - .044), .042, .100 + z), (s * (x + .044), .042, .100 + z), (s * (x - .030), .092, -.036 + z), (s * (x + .022), .092, -.036 + z), (s * (x - .034), .066, .094 + z), (s * (x + .034), .066, .094 + z)));
      for (var i = 0; i < 3; i++) m.Add(Ball(.0185 - (Math.Abs(i - 1) * .002), _skin.Light, 7, 5).Move(s * (x - .027 + (i * .028)), .056, .112 - (i * .004) + z));
    }
    return m;
  }

  /// <summary>With a tuft at the end, like a cow's, but nobody says that aloud.</summary>
  private static Mesh Tail(params V3[] through) {
    var path = Curve(3, through);
    var (end, way) = (path[^1], (path[^1] - path[^2]).Unit);
    return Mesh.Of(Tube(path, [.. path.Select((_, i) => .020 - (.009 * i / (path.Length - 1)))], _skin, 7), Hull(Pine, .005, (-.018, -.012, -.014), (.018, -.012, -.014), (0, -.012, .020), (-.024, .032, .006), (.022, .036, -.010), (.002, .032, .024), (.004, .088, 0)).Aim(way).Move(end));
  }

  /// <summary>Longer than a troll has any use for.</summary>
  private static Mesh Reach(V3 hand, V3? from = null, double k = 1) {
    var s = Math.Sign(hand.X);
    var shoulder = from ?? (s * .122, .318, 0);
    return Mesh.Of(Tube([shoulder, V3.Lerp(shoulder, hand, .58) + new V3(s * .014 * k, .010 * k, -.018 * k), hand], [.044 * k, .040 * k, .036 * k], _skin, 8), Ball(.042 * k, _skin, 9, 6).Move(hand));
  }

  private static Mesh Warrior() {
    V3 right = (-.206, .246, .104), left = (.184, .240, .116);
    var m = Body().Add(Reach(right), Reach(left));
    // An axe: a branch, a stone, and a piece of string.
    var axe = Mesh.Of(Tube([(0, -.10, 0), (.008, .04, 0), (-.004, .16, 0), (.004, .29, 0)], [.017, .016, .017, .015], Oak, 7), Hull(Stone, .010, (-.052, .200, -.018), (-.052, .200, .018), (-.060, .262, -.018), (-.060, .262, .018), (.056, .176, -.012), (.056, .176, .012), (.064, .286, -.012), (.064, .286, .012), (.100, .190, 0), (.112, .234, 0), (.100, .276, 0)));
    foreach (var a in (double[])[-34, 34]) axe.Add(Block(.030, .086, .050, Birch, .005).Scale(.55, 1, 1).Roll(a).Move(.002, .232, 0));
    axe.Add(Tube((.004, .07, 0), (.044, .108, .010), .006, Oak, 5), Plate(Petal(.024, .040), .006, Leaf, .002).Roll(-40).Move(.042, .106, .010));
    m.Add(axe.Tip(-6).Roll(12).Move(right));
    // The shield is a slice of the tree that was in the way.
    return m.Add(Mesh.Of(Spun(15, Walnut, (.117, 0), (.122, .006), (.122, .026, Birch), (.114, .031), (.094, .031, Tint.Light), (.090, .036, Tint), (.068, .037, Tint.Light), (.064, .032, Birch), (.044, .032, Tint.Light), (.040, .036, Tint), (0, .038)).Whittle(.0022, 8).Tip(90)).Turn(16).Move(left + new V3(.020, -.004, .036)));
  }

  private static Mesh Archer() {
    V3 right = (-.176, .222, .122), left = (.216, .284, .122);
    var m = Body().Add(Reach(right), Reach(left));
    // The bow is a young birch. It hasn't noticed yet.
    const double h = .250;
    var wood = Curve(4, (0, -h, -.045), (0, -h * .72, .030), (0, 0, .052), (0, h * .72, .030), (0, h, -.045));
    var bow = Mesh.Of(Tube(wood, [.. wood.Select((_, i) => .017 - (.007 * Math.Pow(Math.Abs(i - 8) / 8.0, 2)))], Cream.Light, 7), Tube((0, -h, -.045), (0, h, -.045), .0035, Straw, 4), Peg(.0215, .070, Mud, .005, 7).Lift(-.035).Move(0, 0, .052));
    foreach (var (i, turn) in ((int, double)[])[(2, 30), (3, -70), (5, 100), (6, -20), (10, 50), (11, -110), (13, 10), (14, 150)]) bow.Add(Block(.020, .0065, .010, Ink.Light, 0).Move(0, 0, .0125).Turn(turn).Aim(wood[i + 1] - wood[i]).Move(wood[i]));
    bow.Add(Sprig((0, 1, .30), .096, 5, Leaf, 40).Move(0, h - .006, -.043), Sprig((.4, -.2, .60), .056, 4, Moss).Move(0, .010 - h, -.043), Tube(wood[12], wood[12] + new V3(-.008, .046, .044), .0060, Cream.Light, 5), Sprig((-.2, 1, .8), .066, 3, Moss).Move(wood[12] + new V3(-.008, .042, .040)));
    m.Add(bow.Turn(72).Move(left));
    // The arrow is what the bow has lost in autumn.
    m.Add(Arrow(Stone).Tip(62).Turn(-18).Move(right + new V3(.002, 0, -.044)));
    var log = Mesh.Of(Lathe(9, Walnut, 0, (.044, 0), (.050, .040), (.047, .110), (.052, .176, Birch), (.036, .178, Birch), (.034, .150, Ink), (0, .150, Ink)).Smooth(false).Whittle(.002, 5), Shroom(.020, .030, 3).Roll(74).Move(-.046, .070, .004));
    foreach (var (x, z, up) in ((double, double, double)[])[(-.014, .010, .235), (.016, .006, .255), (0, -.014, .226)]) log.Add(Peg(.0055, .108, Birch, 0, 5).Move(x, up - .108, z), Plate(Petal(.032, .060), .005, Tint, .001).Turn(35 + (x * 2000)).Move(x, up - .040, z));
    return m.Add(log.Roll(-20).Tip(-10).Move(-.040, .176, -.170));
  }

  private static Mesh Defender() {
    V3 right = (-.216, .250, .086), left = (.128, .240, .134);
    var m = Body().Add(Reach(right), Reach(left));
    // The post of a fence. Two pieces of the fence came along.
    var post = Mesh.Of(Lathe(7, Oak, .003, (.019, -.212), (.018, .360), (0, .430)).Smooth(false), Block(.118, .030, .016, Birch, .004).Move(.034, .250, .022), Block(.092, .028, .016, Birch, .004).Roll(9).Move(.022, .160, .022));
    foreach (var y in (double[])[.250, .160]) post.Add(Ball(.0065, Iron, 6, 4).Move(0, y, .031));
    m.Add(post.Tip(-3).Roll(4).Move(right));
    // Somebody's front door. The hinges came with a bit of the house.
    static (double, double)[] Outline(double k) => [(-.122 * k, -.168 - (k * .004)), (.122 * k, -.168 - (k * .004)), (.122 * k, .110), (.086 * k, .110 + (.062 * k)), (0, .110 + (.086 * k)), (-.086 * k, .110 + (.062 * k)), (-.122 * k, .110)];
    var door = Mesh.Of(Plate(Outline(1.12), .024, Walnut, .006), Plate(Outline(.94), .036, Tint, .005).Move(0, 0, .009));
    foreach (var x in (double[])[-.038, .038]) door.Add(Block(.0050, .310, .004, Tint.Shade, 0).Move(x, -.010, .0275));
    foreach (var y in (double[])[-.110, .080]) {
      door.Add(Plate([(-.150, -.011), (.030, -.011), (.030, -.020), (.066, 0), (.030, .020), (.030, .011), (-.150, .011)], .010, Iron, .003).Move(0, y, .031), Rock(.034, .040, .030, 14, (int)(y * 100) + 40, Granite, .005).Move(-.166, y, .010));
      foreach (var x in (double[])[-.092, -.018]) door.Add(Ball(.0065, Iron.Light, 6, 4).Move(x, y, .037));
    }
    door.Add(Ball(.016, Brass, 8, 5).Scale(1, 1, .7).Move(.052, .010, .031), Torus(.026, .0060, Brass, 12, 5).Tip(96).Move(.052, -.014, .041));
    return m.Add(door.Tip(-6).Turn(8).Move(.052, .236, .198));
  }

  /// <summary>A pot of iron, upside down or not. Origin at the bottom of the pot.</summary>
  private static Mesh Cauldron(double r, Paint? inside = null) {
    var m = Lathe(10, Iron, 0, (r * .30, 0), (r * .78, r * .16), (r, r * .66), (r * .84, r * 1.18), (r * .98, r * 1.30), (r * .98, r * 1.42, Iron.Light), (r * .82, r * 1.42, Iron.Shade), (r * .74, r * 1.18, inside ?? Ink)).Smooth(false);
    for (var i = 0; i < 3; i++) m.Add(Lathe(5, Iron.Shade, 0, (r * .06, -r * .34), (r * .16, r * .14)).Smooth(false).Move(0, 0, r * .58).Turn((i * 120) + 30));
    return m;
  }

  private static Mesh Swordsman() {
    V3 right = (-.218, .244, .120), left = (.190, .214, .110);
    var m = Body(Iron.Shade).Add(Reach(right), Reach(left));
    // Whoever cooked in them is still looking for them. The legs do very well as spikes.
    foreach (var s in _sides) m.Add(Cauldron(.072).Add(Tube(Curve(3, (-.068, .070, 0), (-.062, .030, .066), (0, .012, .090), (.062, .030, .066), (.068, .070, 0)), [.0050], Iron.Light, 5)).Turn(s * 40).Tip(180).Lift(.060).Roll(s * -40).Move(s * .150, .322, 0));
    // A skirt and a cloak in the color of whoever pays for the soup.
    m.Add(Lathe(14, Tint, .007, (.154, .092), (.158, .112), (.147, .186)).Open(), Hull(Tint, .012, (-.100, .360, -.070), (.100, .360, -.070), (-.086, .366, -.112), (.086, .366, -.112), (-.188, .066, -.120), (.188, .066, -.120), (-.166, .066, -.186), (.166, .066, -.186), (-.150, .220, -.166), (.150, .220, -.166)));
    m.Add(Torus(.092, .032, Mud, 13, 6).Whittle(.005, 6).Scale(1.10, 1, 1).Move(0, .362, -.022));
    // A stone that somebody has put up to remember something. He has found a better use for it.
    var stone = Plate([(-.030, .030), (.032, .030), (.052, .150), (.050, .320), (.034, .430), (-.006, .486), (-.040, .420), (-.052, .300), (-.046, .140)], .040, Stone, .012);
    stone.Add(Lathe(8, Cream, .003, (.013, -.076), (.011, .076)).Roll(90).Lift(.040), Peg(.0165, .100, Mud, .003, 7).Lift(-.066), Ball(.024, Stone, 8, 6).Lift(-.074));
    foreach (var x in (double[])[-.080, .080]) foreach (var y in _sides) stone.Add(Ball(.0155, Cream.Light, 7, 5).Move(x, .040 + (y * .011), 0));
    foreach (var s in _sides) {
      stone.Add(Tube(Curve(2, (-.006, .104, s * .0205), (.012, .128, s * .0205), (-.012, .156, s * .0205), (.010, .184, s * .0205)), [.0042], GlowFrost, 4), Torus(.017, .0040, GlowFrost, 10, 4).Tip(90).Move(0, .232, s * .0205), Ball(.0062, GlowFrost, 6, 4).Move(0, .232, s * .0200));
      stone.Add(Tube(Curve(2, (.012, .278, s * .0205), (-.012, .302, s * .0205), (.010, .330, s * .0205), (-.008, .356, s * .0205)), [.0042], GlowFrost, 4), Ball(.0068, GlowFrost, 6, 4).Move(-.002, .394, s * .0200));
    }
    // One never knows when there will be soup.
    m.Add(Mesh.Of(Lathe(9, Brass, 0, (0, -.026), (.022, -.018), (.029, .002, Brass.Light), (.024, .002, Brass.Shade), (0, -.016, Brass.Shade)), Tube(Curve(3, (0, .002, -.024), (0, .080, -.028), (0, .134, -.020), (0, .140, .004), (0, .126, .010)), [.0050], Brass, 5)).Turn(200).Move(.096, .088, .134));
    return m.Add(stone.Tip(-6).Roll(15).Move(right));
  }

  /// <summary>She has cursed your grandfather, and he deserved it.</summary>
  private static Mesh MindBender() {
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .008, (.150, .040, Mud), (.156, .066, Tint), (.136, .160), (.132, .180, Tint.Shade), (.134, .196, Tint), (.128, .290), (.090, .350), (.05, .376)), Ball(.092, Tint, 12, 8).Scale(1.1, .9, 1).Move(0, .300, -.066));
    // Patches. Every one of them has a story, and all of them are about soup.
    foreach (var (a, y, r, paint) in ((double, double, double, Paint)[])[(24, .110, .151, Mud.Light), (-34, .236, .137, Straw), (150, .120, .150, Straw)]) m.Add(Block(.050, .046, .010, paint, .003).Roll(a * .3).Tip(-9).Move(0, y, r).Turn(a));
    m.Add(Tail((.030, .090, -.130), (-.040, .064, -.205), (-.130, .078, -.200), (-.160, .150, -.176)));
    V3 right = (-.206, .256, .112), left = (.212, .256, .136);
    m.Add(Reach(right, (-.112, .310, .010)), Reach(left, (.112, .310, .010)));
    foreach (var (hand, from) in ((V3, V3)[])[(right, (-.112, .310, .010)), (left, (.112, .310, .010))]) m.Add(Lathe(9, Tint, .004, (.055, .0), (.052, .060), (.036, .090)).Aim(from - hand).Move(V3.Lerp(hand, from, .20)));
    // A root that has been pulled out, and what lived under it.
    m.Add(Mesh.Of(Tube([(.010, -.212, 0), (-.010, -.100, .004), (.008, 0, 0), (-.010, .120, .004), (.006, .250, 0), (0, .330, 0)], [.018, .016, .0165, .017, .018, .021], Walnut, 7), Tube([(-.004, .100, 0), (-.034, .134, .010), (-.040, .168, .006)], [.010, .008, .003], Walnut, 5)).Move(right));
    for (var i = 0; i < 4; i++) m.Add(Tube(Curve(2, (0, .318, .006), (0, .356, .046), (0, .414, .050), (0, .452, .018)), [.0135, .0125, .011, .009, .007, .005, .002], Walnut, 6).Turn(i * 90).Move(right));
    m.Add(Mesh.Of(Ball(.0255, GlowSpirit, 9, 7), Hull(GlowSpirit, .002, (-.018, .006, 0), (.018, .006, 0), (0, .006, .018), (0, .006, -.018), (.004, .062, 0))).Move(right + new V3(0, .378, 0)), Peg(.006, .040, Birch, 0, 5).Move(right + new V3(0, .324, 0)));
    // The kettle doesn't need a fire. It needs to be asked nicely.
    var kettle = Mesh.Of(Peg(.0085, .060, Birch, 0, 6), Lathe(10, Iron, .003, (.030, .046), (.052, .062), (.056, .090), (.044, .122, Iron.Light), (.030, .130, Iron), (0, .134)), Ball(.010, Brass, 7, 5).Lift(.140), Tube([(.044, .084, 0), (.074, .106, 0), (.084, .134, 0)], [.014, .011, .010], Iron, 7), Tube(Curve(3, (-.040, .116, 0), (-.034, .172, 0), (.030, .172, 0), (.036, .118, 0)), [.0050], Iron.Light, 5));
    kettle.Add(Puffs(Cream.Light, ((.088, .150, 0), .018), ((.108, .172, .008), .024), ((.084, .182, -.006), .020), ((.100, .208, .004), .022), ((.112, .236, -.002), .015)));
    m.Add(kettle.Turn(-30).Move(left + new V3(0, .030, 0)));
    // The scarf goes under the chin, and the chin goes over everything.
    var head = Troll(hat: false, hair: false);
    foreach (var s in _sides) head.Add(Tube(Curve(3, (s * .100, .216, .030), (s * .128, .150, .060), (s * .112, .060, .066), (s * .030, -.012, .092)), [.020, .020, .019, .019, .018, .018, .017, .016, .015, .014], Tint, 7), Plate(Petal(.040, .080, .6), .014, Tint, .004).Tip(168).Roll(s * -26).Move(s * .014, -.006, .102));
    head.Add(Ball(.020, Tint, 8, 6).Move(0, -.010, .100), Bowl(Tint, 18, .026, 34), Torus(.150, .016, Tint, 18, 6).Tip(-34).Move(_center).Move(0, .042, -.028));
    // Whiskers of moss, a wart, and the comb that never came out again.
    for (var i = 0; i < 4; i++) head.Add(Ball(.0215 - (i * .0025), i % 2 == 0 ? Stone.Light : Granite.Light, 8, 6).Scale(1, 1.15, .9).Move(-.112 - (i * .003), .040 - (i * .036), .104 + (i * .008)));
    head.Add(Ball(.0095, Moss, 7, 5).Move(.030, .104, .196), Torus(.0150, .0055, Brick, 8, 5).Move(-.120, -.056, .126), Hull(Stone.Light, .002, (-.011, 0, 0), (.011, 0, 0), (0, 0, .011), (0, 0, -.011), (0, -.040, 0)).Move(-.121, -.060, .128));
    // Three corners, two of them tied, the third one with a hem.
    head.Add(Mesh.Of(Plate([(-.140, .030), (.140, .030), (.010, -.176), (-.010, -.176)], .014, Tint.Light, .004), Plate([(-.112, .024), (.112, .024), (0, -.142)], .022, Tint, .005)).Tip(8).Move(0, .118, -.158));
    return m.Add(head.OnHead((0, .356, .036), 1, -8));
  }

  private static Mesh Boulder() {
    // Nobody here but us stones.
    var m = Mesh.Of(Rock(.166, .146, .156, 30, 12, Stone, .010, .10, -.120).Lift(.120), Rock(.062, .050, .060, 16, 7, Stone.Light, .007, .1, -.030).Move(-.150, .030, .060), Rock(.044, .034, .044, 14, 9, Granite, .006, .1, -.022).Move(.150, .022, .086));
    // Two eyes in a crack, and a nose that doesn't fit into it.
    m.Add(Hull(Ink.Shade, .006, (-.108, .150, .092), (.108, .142, .094), (-.086, .182, .092), (.088, .186, .092), (-.098, .144, .134), (.100, .138, .136), (-.080, .178, .132), (.082, .180, .132), (0, .128, .164), (0, .186, .152)));
    foreach (var s in _sides) m.Add(Ball(.0200, GlowWindow, 9, 6).Scale(1, .92, .5).Move(s * .046, .158, .1480), Ball(.0088, Ink, 7, 5).Scale(1, 1.2, .5).Move((s * .046) + .003, .157, .1570));
    m.Add(Hull(_skin.Light, .010, (-.020, .150, .120), (.020, .150, .120), (-.036, .092, .120), (.036, .092, .120), (-.040, .090, .180), (.040, .090, .180), (-.028, .114, .206), (.028, .114, .206), (-.022, .084, .200), (.022, .084, .200), (0, .134, .184)));
    // The moss has the color of the owner. Moss is like that.
    m.Add(Lathe(14, Tint, .008, (.120, .206), (.146, .222), (.138, .252), (.098, .284), (.044, .298), (0, .300)).Whittle(.006, 4).Move(0, 0, -.010));
    for (var i = 0; i < 11; i++) m.Add(Plate(Petal(.066, .074 + (i * 7 % 5 * .012), .46), .020, i % 2 == 0 ? Tint : Tint.Shade, .007).Tip(175).Move(0, .236, .131).Turn(54 + (i * 25.2)));
    return m.Add(Shroom(.026, .042, 6).Roll(-14).Move(.080, .262, .034));
  }

  private static Mesh Cloak() => Mesh.Of(Stand(), Boulder().Lift(.040), Fir(.180, 3).Tip(-6).Roll(6).Move(-.040, .322, -.034), Feet(.070, .046), Tail((.046, .084, -.106), (.110, .066, -.196), (.170, .110, -.180)));

  private static Mesh Bone(double l) {
    var m = Lathe(7, Cream, .003, (.0135, -.044), (.0115, .030), (.0150, l * .60), (0, l));
    foreach (var s in _sides) m.Add(Ball(.0160, Cream.Light, 7, 5).Move(s * .0105, -.050, 0));
    return m;
  }

  private static Mesh Dagger() {
    // It takes three of these to change a mind, and they only ever send one.
    var m = Mesh.Of(Stand(.205), Rock(.112, .092, .104, 22, 15, Stone, .010, .1, -.066).Move(0, .106, -.052), Rock(.060, .040, .060, 12, 17, Moss, 0).Move(-.050, .164, -.070));
    // Off he goes: one foot is still on the stone.
    m.Add(Tube([(.040, .270, .000), (.052, .216, -.050), (.050, .186, -.066)], [.034, .030, .026], _skin, 7), Hull(_skin, .007, (.026, .182, -.100), (.078, .182, -.100), (.022, .182, -.020), (.084, .182, -.020), (.034, .212, -.090), (.070, .212, -.090), (.030, .200, -.024), (.076, .200, -.024)));
    m.Add(Tube([(-.040, .268, .020), (-.062, .232, .104), (-.060, .182, .132)], [.034, .030, .026], _skin, 7), Hull(_skin, .007, (-.086, -.012, -.030), (-.034, -.012, -.030), (-.092, -.012, .056), (-.028, -.012, .056), (-.078, .020, -.022), (-.042, .020, -.022), (-.084, .008, .050), (-.036, .008, .050)).Tip(-26).Move(0, .170, .132));
    m.Add(Lathe(12, Tint, .007, (.088, .232, Mud), (.094, .250, Tint), (.088, .306, Mud), (.090, .324, Tint), (.086, .376), (.060, .410), (.040, .424)).Move(0, -.300, 0).Tip(14).Move(0, .300, .010), Tail((0, .262, -.070), (-.050, .300, -.140), (-.130, .330, -.150), (-.160, .400, -.130)));
    foreach (var s in _sides) {
      V3 hand = (s * .184, s < 0 ? .372 : .300, .110);
      m.Add(Reach(hand, (s * .074, .370, .026), .80), Bone(.205).Tip(s < 0 ? 24 : 44).Roll(s * -30).Move(hand));
    }
    m.Add(Plate([(-.060, 0), (.060, 0), (.106, .110), (.070, .196), (.034, .160), (.002, .214), (-.040, .158), (-.082, .186), (-.102, .100)], .016, Tint, .005).Tip(-104).Roll(-6).Move(0, .418, -.020).Wind(p => Math.Clamp((-.02 - p.Z) * 4, 0, 1)));
    var head = Troll(hat: false, ears: 1.45);
    head.Add(Lathe(10, Tint, .007, (.084, 0), (.088, .026), (.066, .064), (0, .090)).Tip(-18).Roll(-9).Move(.008, .222, -.028), Torus(.088, .024, Mud, 12, 6).Whittle(.004, 5).Tip(-18).Roll(-9).Move(.006, .218, -.026));
    return m.Add(head.OnHead((0, .404, .044), .88, -6));
  }

  // The large ones ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>As long as <paramref name="size"/>, looking to +Z. It goes wherever it likes, and it likes it up there.</summary>
  private static Mesh Goat(double size) {
    var m = Mesh.Of(Hull(Snow, .02, (-.17, .42, -.40), (.17, .42, -.40), (-.19, .72, -.42), (.19, .72, -.42), (-.18, .40, .26), (.18, .40, .26), (-.16, .78, .24), (.16, .78, .24), (0, .80, -.30)), Hull(Snow, .02, (-.10, .60, .16), (.10, .60, .16), (-.09, 1.02, .30), (.09, 1.02, .30), (-.08, .66, .32), (.08, .66, .32), (-.08, 1.06, .44), (.08, 1.06, .44)),
      Hull(Snow, 0, (-.10, .94, .28), (.10, .94, .28), (-.10, 1.14, .28), (.10, 1.14, .28), (-.06, .86, .62), (.06, .86, .62), (-.05, .98, .64), (.05, .98, .64)), Hull(Cream.Shade, 0, (-.04, .90, .50), (.04, .90, .50), (0, .90, .60), (0, .66, .54)), Hull(Snow, 0, (-.05, .70, -.40), (.05, .70, -.40), (0, .72, -.50), (0, .90, -.52)));
    foreach (var s in _sides) {
      foreach (var z in (double[])[-.30, .16]) m.Add(Hull(Snow, 0, (s * .06, .46, z - .07), (s * .17, .46, z - .07), (s * .06, .46, z + .07), (s * .17, .46, z + .07), (s * .08, .08, z - .04), (s * .15, .08, z - .04), (s * .08, .08, z + .04), (s * .15, .08, z + .04)), Box(.10, .10, .11, Ink, 0).Move(s * .115, 0, z));
      m.Add(Tube(Curve(3, (s * .055, 1.12, .32), (s * .080, 1.34, .22), (s * .110, 1.36, .02)), [.045, .042, .037, .030, .022, .013, .002], Granite, 5), Hull(Snow, 0, (s * .09, 1.10, .32), (s * .09, 1.02, .32), (s * .10, 1.06, .26), (s * .26, 1.06, .26)), Ball(.028, Ink, 6, 4).Move(s * .090, 1.04, .42));
    }
    return m.Scale(size);
  }

  /// <summary>Half a mountain. The other half has stayed where it was.</summary>
  private static Mesh Giant() {
    var m = Stand(.295);
    foreach (var s in _sides) {
      m.Add(Lathe(9, _skin, .010, (.078, .080), (.072, .130), (.082, .230)).Smooth(false).Move(s * .110, 0, -.004), Hull(_skin, .014, (s * .046, .042, -.074), (s * .172, .042, -.074), (s * .034, .042, .120), (s * .186, .042, .120), (s * .056, .118, -.060), (s * .160, .118, -.060), (s * .046, .084, .112), (s * .172, .084, .112)));
      for (var i = 0; i < 3; i++) m.Add(Ball(.0270 - (Math.Abs(i - 1) * .003), _skin.Light, 8, 5).Move(s * (.068 + (i * .042)), .066, .132 - (i * .005)));
    }
    // A skirt that used to be a sail, and a belt that is still missing three wheels.
    m.Add(Lathe(13, Tint, .010, (.196, .142, Tint.Shade), (.206, .172, Tint), (.200, .264, Mud), (.204, .304, Mud), (.190, .316)), Mesh.Of(Units.Wheel(.062, .022)).Tip(90).Move(0, .284, .196));
    for (var i = 0; i < 9; i++) m.Add(Plate([(-.058, 0), (.058, 0), (.064, -.130), (.020, -.166 - (i % 2 * .016)), (-.030, -.150), (-.066, -.120)], .018, i % 2 == 0 ? Tint : Tint.Light, .006).Tip(-2).Move(0, .262, .198).Turn((i * 40) + 20));
    m.Add(Rock(.232, .160, .178, 34, 23, Stone, .012, .08).Move(0, .420, -.014), Rock(.150, .088, .110, 22, 31, _skin, .010, .06).Move(0, .386, .098), Rock(.128, .076, .100, 20, 35, Stone.Light, .010, .08).Move(-.030, .530, -.096));
    foreach (var s in _sides) m.Add(Rock(.116, .096, .110, 22, 50 + s, s < 0 ? Stone : Granite, .010, .10).Move(s * .206, .500, -.010), Rock(.098, .034, .088, 18, 60 + s, Moss, .007, .10).Roll(s * -16).Move(s * .206, .580, -.016));
    foreach (var (x, y, z, h, lean) in ((double, double, double, double, double)[])[(-.150, .580, -.104, .210, 12), (-.016, .566, -.172, .280, 0), (.106, .540, -.116, .200, -10)]) m.Add(Fir(h, 3).Tip(-19).Roll(lean).Move(x, y, z));
    m.Add(Goat(.135).Turn(-24).Move(.236, .606, .028), Shroom(.034, .050, 9).Roll(18).Move(-.246, .598, .034));
    V3 right = (-.292, .300, .150), left = (.286, .250, .120);
    foreach (var (hand, s) in ((V3, int)[])[(right, -1), (left, 1)]) {
      m.Add(Tube([(s * .214, .470, .000), (s * .292, .372, .030), hand], [.082, .070, .062], _skin, 10), Ball(.076, _skin, 11, 8).Move(hand), Rock(.050, .030, .052, 12, 70 + s, Moss, .005).Roll(s * -50).Move(s * .318, .400, .016));
      for (var i = 0; i < 3; i++) m.Add(Ball(.026, _skin.Light, 8, 5).Move(hand + new V3((i - 1) * .040, .010, .062 - (Math.Abs(i - 1) * .010))));
    }
    // It was in the way, and now it's a club. The roots are the end that one should be afraid of.
    var tree = Mesh.Of(Tube([(.006, -.130, 0), (0, .000, 0), (-.004, .180, 0), (0, .600, 0)], [.040, .036, .032, .010], Mud, 8));
    for (var i = 0; i < 6; i++) tree.Add(Tube(Curve(2, (0, -.108, .010), (0, -.150, .062), (0, -.176 + (i % 2 * .034), .108)), [.026, .021, .015, .010, .003], Mud.Shade, 5).Turn((i * 60) + 14));
    for (var i = 0; i < 4; i++) {
      double r = .134 - (i * .026), y = .130 + (i * .094);
      tree.Add(Lathe(8, i % 2 == 0 ? Pine : Pine.Light, 0, (r * .30, y + .018), (r, y), (r * .92, y + .016), (r * .08, y + .150)).Smooth(false).Turn(i * 22));
    }
    m.Add(tree.Tip(6).Roll(9).Move(right));
    foreach (var (a, y, r) in ((double, double, double)[])[(20, .092, .046), (200, .092, .046)]) m.Add(Hull(Birch, .003, (0, 0, 0), (.008, .010, 0), (0, .020, 0), (0, .010, .012)).Move(0, 0, r * .66).Turn(a).Move(0, y, 0).Tip(6).Roll(9).Move(right));
    return m;
  }

  /// <summary>Somebody who sits; the origin is what he sits on. The neck comes out at y = .206.</summary>
  private static Mesh Sitting(Paint? cloth = null) {
    var shirt = cloth ?? Tint;
    var m = Lathe(12, shirt, .007, (.098, 0, Mud), (.102, .030, shirt), (.108, .116), (.084, .186), (.046, .212));
    foreach (var s in _sides) {
      m.Add(Tube([(s * .040, .024, 0), (s * .104, .012, .050), (s * .108, -.086, .044)], [.044, .042, .034], _skin, 8), Hull(_skin, .008, (s * .080, -.128, .000), (s * .136, -.128, .000), (s * .074, -.128, .098), (s * .144, -.128, .098), (s * .088, -.082, .012), (s * .130, -.082, .012), (s * .080, -.104, .092), (s * .138, -.104, .092)));
      for (var i = 0; i < 3; i++) m.Add(Ball(.0145, _skin.Light, 6, 4).Move(s * (.087 + (i * .022)), -.116, .102 - (i * .003)));
      m.Add(Rock(.040, .024, .044, 12, 80 + s, Moss, .004).Roll(s * -34).Move(s * .084, .172, -.004));
    }
    return m;
  }

  /// <summary>A stake with a stone on it. It has been the latest thing for four thousand years.</summary>
  private static Mesh Pike(double length, double grip) => Mesh.Of(Tube([(0, -grip, 0), (.006, -grip * .4, 0), (-.004, length * .2, 0), (0, length - grip, 0)], [.0145, .0140, .0135, .0125], Oak, 7), Hull(Stone, .007, (-.012, 0, 0), (.012, 0, 0), (0, 0, .010), (0, 0, -.010), (-.038, .040, 0), (.038, .040, 0), (0, .042, .014), (0, .042, -.014), (0, .134, 0)).Lift(length - grip - .012), Lathe(7, Straw, .002, (.018, 0), (.020, .010), (.018, .026)).Lift(length - grip - .030));

  private static Mesh Rider() {
    var m = LongStand(.200, .295);
    // Nobody has ever told it that it isn't a horse. Nobody who is still around.
    Paint coat = Mud, bristle = Walnut;
    m.Add(Hull(coat, .014, (-.056, .140, -.170), (.056, .140, -.170), (-.066, .232, -.166), (.066, .232, -.166), (-.034, .262, -.140), (.034, .262, -.140), (-.080, .126, 0), (.080, .126, 0), (-.066, .286, 0), (.066, .286, 0), (-.076, .134, .110), (.076, .134, .110), (-.080, .280, .100), (.080, .280, .100), (-.040, .322, .060), (.040, .322, .060)));
    m.Add(Hull(coat.Light, .012, (-.066, .302, .080), (.066, .302, .080), (-.066, .168, .090), (.066, .168, .090), (-.050, .282, .180), (.050, .282, .180), (-.056, .158, .180), (.056, .158, .180), (-.034, .224, .262), (.034, .224, .262), (-.036, .152, .262), (.036, .152, .262)));
    m.Add(Lathe(10, Clay, .004, (.036, 0), (.038, .014)).Tip(90).Scale(1.05, .95, 1).Move(0, .188, .256), Hull(Ink, .004, (-.034, .150, .180), (.034, .150, .180), (-.026, .150, .250), (.026, .150, .250), (0, .138, .216)));
    foreach (var s in _sides) {
      m.Add(Ball(.0080, Ink, 6, 4).Scale(.8, 1.3, .5).Move(s * .014, .190, .2705), Tube(Curve(3, (s * .038, .158, .216), (s * .076, .150, .250), (s * .080, .216, .280)), [.014, .0135, .0125, .011, .009, .006, .001], Cream, 6));
      m.Add(Ball(.0130, Ink, 8, 5).Scale(.6, 1.2, 1).Move(s * .053, .252, .176), Ball(.0045, Snow.Edge, 5, 4).Move(s * .060, .259, .182), Hull(coat.Shade, .005, (s * .036, .300, .092), (s * .070, .284, .092), (s * .050, .300, .068), (s * .098, .352, .062), (s * .064, .310, .104)));
      foreach (var z in (double[])[-.118, .072]) m.Add(Hull(coat, .008, (s * .026, .176, z - .034), (s * .070, .176, z - .032), (s * .026, .176, z + .034), (s * .070, .176, z + .032), (s * .032, .072, z - .017), (s * .060, .072, z - .017), (s * .032, .072, z + .015), (s * .060, .072, z + .015)), Box(.036, .034, .042, Ink, .006, .031, .034).Move(s * .046, .041, z));
    }
    for (var i = 0; i < 9; i++) if (i is not (3 or 4 or 5 or 6)) m.Add(Hull(bristle, .004, (-.012, -.022, -.018), (.012, -.022, -.018), (-.012, -.022, .018), (.012, -.022, .018), (-.005, .040, -.022), (.005, .040, -.022)).Move(0, i < 3 ? .318 - (i * .002) : .262 - ((i - 7) * .012), i < 3 ? .118 - (i * .032) : -.128 - ((i - 7) * .026)));
    m.Add(Tube(Curve(4, (0, .226, -.164), (.012, .236, -.200), (.030, .216, -.206), (.014, .200, -.198), (.004, .222, -.218)), [.0085, .008, .0075, .007, .0065, .006, .0055, .005, .005, .0045, .004, .0035, .003, .002, .0015, .001, .001], coat, 5));
    m.Add(Hull(Tint, .010, (-.094, .160, -.112), (.094, .160, -.112), (-.096, .160, .034), (.096, .160, .034), (-.072, .300, -.112), (.072, .300, -.112), (-.076, .306, .034), (.076, .306, .034)), Block(.200, .012, .122, Cream, .003).Move(0, .170, -.039));
    m.Add(Sitting().Move(0, .300, -.042));
    V3 right = (-.178, .398, .060), left = (.110, .392, .084);
    m.Add(Reach(right, (-.090, .462, -.036), .82), Reach(left, (.090, .462, -.036), .82), Pike(.66, .32).Tip(11).Roll(6).Move(right));
    return m.Add(Rope(Curve(3, left, (.082, .340, .150), (.050, .230, .226)), .0050), Torus(.0470, .0055, Straw, 12, 5).Tip(84).Move(0, .200, .236));
  }

  private static Mesh Knight() {
    var m = LongStand(.205, .300);
    Paint coat = Walnut.Light;
    foreach (var s in _sides) foreach (var z in (double[])[-.122, .108]) m.Add(Box(.040, .060, .046, Ink, .007, .034, .038).Move(s * .048, .041, z));
    // A blanket for the winter, down to the snow.
    m.Add(Hull(Cream, .008, (-.116, .062, -.178), (.116, .062, -.178), (-.112, .062, .166), (.112, .062, .166), (-.110, .090, -.174), (.110, .090, -.174), (-.107, .090, .162), (.107, .090, .162)));
    m.Add(Hull(Tint, .010, (-.110, .088, -.174), (.110, .088, -.174), (-.107, .088, .162), (.107, .088, .162), (-.078, .270, -.160), (.078, .270, -.160), (-.076, .282, .144), (.076, .282, .144), (-.040, .300, -.120), (.040, .300, -.120), (-.040, .304, .110), (.040, .304, .110)));
    // Armor: the bark of an oak that had no further use for it.
    foreach (var s in _sides) for (var i = 0; i < 3; i++) m.Add(Plate(Petal(.092, .118, .5), .020, i == 1 ? Mud : Mud.Light, .007).Tip(172).Turn(s * 90).Move(s * (.101 + (i == 1 ? .008 : 0)), .236, -.116 + (i * .092)));
    m.Add(Hull(Mud, .010, (-.066, .150, .150), (.066, .150, .150), (-.074, .270, .140), (.074, .270, .140), (-.050, .156, .180), (.050, .156, .180), (-.056, .262, .176), (.056, .262, .176)));
    m.Add(Hull(coat, .012, (-.054, .230, .060), (.054, .230, .060), (-.054, .214, .158), (.054, .214, .158), (-.038, .404, .104), (.038, .404, .104), (-.040, .346, .204), (.040, .346, .204)));
    m.Add(Hull(Tint, .009, (-.062, .248, .054), (.062, .248, .054), (-.062, .236, .172), (.062, .236, .172), (-.052, .318, .070), (.052, .318, .070), (-.052, .290, .194), (.052, .290, .194)));
    // A nose like that keeps the snow out.
    m.Add(Hull(coat, .011, (-.036, .444, .104), (.036, .444, .104), (-.036, .352, .140), (.036, .352, .140), (-.028, .424, .200), (.028, .424, .200), (-.034, .386, .306), (.034, .386, .306), (-.036, .314, .300), (.036, .314, .300), (-.030, .322, .210), (.030, .322, .210)), Hull(Mud.Shade, .007, (-.016, .322, .180), (.016, .322, .180), (0, .322, .214), (0, .244, .194)));
    foreach (var s in _sides) {
      m.Add(Ball(.0130, Ink, 8, 5).Scale(.6, 1.2, 1).Move(s * .035, .404, .196), Ball(.0045, Snow.Edge, 5, 4).Move(s * .041, .411, .202), Ball(.0075, Ink, 6, 4).Move(s * .022, .362, .306), Hull(coat, .005, (s * .022, .436, .116), (s * .026, .412, .112), (s * .024, .430, .090), (s * .098, .428, .084), (s * .050, .420, .128)));
      // Antlers with moss on them. There used to be more birds, but they talk too much.
      m.Add(Tube([(s * .024, .438, .134), (s * .066, .462, .150)], [.013, .012], Birch, 6), Plate([(.040, -.004), (.090, -.018), (.158, .008), (.206, .064), (.168, .052), (.172, .104), (.134, .058), (.124, .112), (.098, .056), (.076, .092), (.066, .034)], .020, Birch, .006).Scale(s, 1, 1).Turn(s * -16).Tip(14).Move(s * .008, .462, .148));
      m.Add(Rock(.030, .012, .018, 12, 90 + s, Moss, .003).Move(m.Closest((s * .124, .466, .118))));
    }
    m.Add(Torus(.032, .013, Straw, 10, 5).Whittle(.003, 3).Move(.140, .494, .118), Lathe(9, Straw.Shade, 0, (.026, -.012), (.030, 0)).Move(.140, .490, .118));
    foreach (var (x, z) in ((double, double)[])[(-.011, .004), (.011, .008), (.001, -.012)]) m.Add(Ball(.0115, Cream.Light, 7, 5).Scale(1, 1.3, 1).Move(.140 + x, .500, .118 + z));
    // The one on top has taken what was left of the oak.
    var oak = Sitting(Mud);
    oak.Stencil(p => p.Y < .034 || p.Y > .182 || Math.Abs(p.X) > .112 ? -1 : .021 - Math.Abs(p.Y - .108 - (p.X * .62)), _ => Tint);
    m.Add(oak.Move(0, .304, -.052));
    foreach (var s in _sides) for (var i = 0; i < 2; i++) m.Add(Plate(Petal(.092 - (i * .014), .086, .5), .020, i == 0 ? Mud.Light : Mud, .007).Tip(168).Roll(s * 58).Move(s * (.070 + (i * .022)), .512 - (i * .010), -.052));
    V3 right = (-.172, .398, .066), left = (.132, .384, .066);
    m.Add(Reach(right, (-.094, .470, -.046), .82), Reach(left, (.094, .470, -.046), .82), Lance().Tip(24).Roll(5).Move(right));
    // A shield that grew by itself.
    return m.Add(Mesh.Of(Plate([(-.076, .100), (-.020, .112), (.082, .094), (.092, .000), (.054, -.084), (.004, -.120), (-.060, -.076), (-.094, .006)], .026, Mud, .009), Plate([(-.050, .070), (.056, .068), (.062, .000), (.034, -.058), (.002, -.082), (-.040, -.052), (-.062, .002)], .036, Tint, .006).Move(0, 0, .008), Tuftlet(.030, .034).Tip(70).Move(-.052, -.072, .012)).Turn(34).Move(left + new V3(.028, 0, .030)));
  }

  private static Mesh Tuftlet(double r, double h) {
    var m = Ball(r * .8, Moss, 8, 5, .6);
    for (var i = 0; i < 4; i++) m.Add(Hull(i % 2 == 0 ? Moss : Moss.Light, .002, (-r * .45, 0, -r * .2), (r * .45, 0, -r * .2), (0, 0, r * .5), (r * .15, h, r * .75)).Turn((i * 90) + (i * 11)));
    return m;
  }

  private static Mesh Catapult() {
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Tube(Curve(4, (s * .130, .022, -.265), (s * .130, .019, 0), (s * .130, .022, .185), (s * .122, .088, .275), (s * .112, .168, .250)), [.019], Birch, 7));
      foreach (var z in (double[])[-.190, .000, .150]) m.Add(Tube((s * .128, .022, z), (s * .108, .124, z), .014, Oak, 6));
      m.Add(Block(.036, .042, .44, Oak, .009).Move(s * .108, .132, -.016));
      // Boards against the wind, with teeth painted on them against everybody else.
      m.Add(Hull(Tint, .009, (s * .120, .140, -.205), (s * .120, .140, .165), (s * .140, .140, -.205), (s * .140, .140, .165), (s * .130, .250, -.190), (s * .130, .228, .150), (s * .150, .250, -.190), (s * .150, .228, .150)));
      for (var i = 0; i < 5; i++) m.Add(Plate([(-.027, 0), (.027, 0), (.004, .056)], .008, Cream, .002).Turn(s * 90).Roll(s * -5).Move(s * .147, .156, -.150 + (i * .064)));
      // Two young trees that would like to stand up again.
      var trunk = Curve(4, (s * .064, .120, .140), (s * .062, .300, .150), (s * .056, .440, .060), (s * .048, .500, -.080));
      m.Add(Tube(trunk, [.026, .025, .0245, .024, .023, .022, .021, .020, .019, .018, .0165, .015, .013], Cream.Light, 8));
      foreach (var (i, turn) in ((int, double)[])[(2, 20), (3, 190), (5, 100), (6, 300), (8, 40), (9, 220)]) m.Add(Block(.024, .008, .010, Ink.Light, 0).Move(0, 0, .0185 - (i * .0006)).Turn(turn).Aim(trunk[i + 1] - trunk[i]).Move(trunk[i]));
      m.Add(Sprig((s * .8, .7, -.5), .080, 5, Leaf, 42).Move(trunk[^1] + new V3(0, 0, .006)), Sprig((s, .2, .5), .052, 3, Moss).Move(trunk[7]), Rock(.040, .026, .040, 12, 95 + s, Moss, .004).Move(s * .064, .150, .140));
      m.Add(Rope([trunk[^1] + new V3(0, -.006, .012), (s * .042, .300, -.178), (s * .036, .152, -.212)], .0060), Torus(.0185, .0055, Straw, 8, 5).Tip(74).Move(trunk[^2]));
    }
    foreach (var z in (double[])[-.214, -.060, .096, .186]) m.Add(Block(.260, .034, .046, z > 0 ? Walnut : Walnut.Light, .008).Move(0, .118, z));
    m.Add(Peg(.022, .242, Oak, .004, 8).Lift(-.121).Roll(90).Move(0, .160, -.212));
    foreach (var a in (double[])[0, 60, 120]) m.Add(Block(.010, .110, .012, Walnut, .003).Tip(a).Move(.108, .160, -.212));
    // The hide of something, and in it somebody who had other plans for today.
    m.Add(Lathe(10, Mud, .006, (.030, -.026), (.066, .006), (.080, .036, Mud.Light), (.060, .036), (.034, .010)).Tip(-38).Move(0, .492, -.128));
    foreach (var s in _sides) m.Add(Rope([(s * .048, .500, -.080), (s * .070, .516, -.116)], .0065));
    var stone = Mesh.Of(Rock(.078, .072, .074, 26, 27, Stone, .007, .06), Lathe(9, Moss, .004, (.058, .032), (.064, .044), (.046, .066), (0, .076)).Whittle(.004, 9).Move(0, 0, -.010), Tube(Curve(2, (-.022, -.034, .062), (0, -.024, .070), (.022, -.034, .062)), [.0045], Ink, 5));
    foreach (var s in _sides) stone.Add(Ball(.0130, Ink, 8, 6).Scale(1, 1.4, .5).Move(s * .026, .004, .0680), Ball(.0042, Snow.Edge, 5, 4).Move((s * .026) + .004, .012, .0750), Block(.030, .010, .012, Moss.Shade, .003).Roll(s * -24).Move(s * .027, .032, .066));
    m.Add(stone.Scale(1.10).Tip(-10).Move(0, .572, -.140));
    return m.Add(Flag(.36, .15, .095).Move(-.104, .150, -.190));
  }

  private static Mesh Explorer() {
    // Has seen everything twice, because it was dark the first time.
    var m = Body(Sand, stand: false).Lift(-.042);
    V3 right = (-.206, .222, .116), left = (.176, .262, .136);
    m.Add(Torus(.104, .026, Tint, 14, 6).Move(0, .312, .002), Reach(right, (-.122, .276, 0)), Reach(left, (.122, .276, 0)));
    // The sack holds what one needs. The rest hangs on it.
    m.Add(Rock(.136, .136, .084, 28, 41, Adobe, .009, .05).Move(0, .232, -.196), Lathe(9, Adobe.Light, .005, (.028, .350), (.050, .382), (.040, .390)).Smooth(false).Move(0, 0, -.190), Torus(.034, .010, Straw, 10, 5).Move(0, .354, -.190));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .060, .300, -.130), (s * .112, .342, -.012), (s * .104, .254, .104), (s * .090, .160, .098)), [.0135], Mud, 6));
    m.Add(Lathe(10, Tint, .006, (.040, -.130, Cream), (.043, -.092, Tint), (.043, .092, Cream), (.040, .130)).Roll(90).Move(0, .070, -.206), Lathe(12, Iron, .004, (.050, 0), (.054, .014)).Smooth(false).Roll(90).Move(.142, .236, -.190), Block(.010, .080, .016, Iron, .002).Move(.135, .316, -.190));
    // A lantern full of fireflies. They work for sugar.
    var branch = Tube([(0, -.216, 0), (.010, -.060, 0), (-.006, .120, 0), (.004, .300, .006), (-.020, .370, .040), (-.050, .376, .064)], [.018, .017, .016, .015, .011, .006], Oak, 7);
    m.Add(branch.Move(right), Sprig((.4, 1, -.2), .054, 3, Leaf).Move(right + new V3(.004, .306, .002)));
    var lamp = Mesh.Of(Lathe(6, Brass, .002, (.022, -.092), (.032, -.086), (.032, -.078)).Smooth(false), Lathe(6, Brass, .002, (.032, -.026), (.020, -.008), (.006, 0)).Smooth(false), Rope([(0, -.004, 0), (0, .034, 0)], .0035), Lathe(6, GlowWindow, 0, (.021, -.080), (.024, -.052), (.021, -.024)).Smooth(false));
    for (var i = 0; i < 6; i++) lamp.Add(Tube((0, -.080, .029), (0, -.024, .029), .0030, Brass, 4).Turn(i * 60));
    foreach (var (x, y, z) in ((double, double, double)[])[(.026, -.046, .010), (-.014, -.062, .022), (.002, -.036, .026)]) lamp.Add(Ball(.0065, GlowToxic, 6, 4).Move(x, y, z));
    m.Add(lamp.Move(right + new V3(-.048, .342, .062)));
    // It moved in in April. It would be rude to take the hat off now.
    var nest = Mesh.Of(Torus(.050, .019, Mud.Light, 12, 6).Whittle(.005, 9), Lathe(10, Mud, 0, (.040, -.018), (.046, .002)), Torus(.055, .009, Straw, 11, 5).Whittle(.005, 4).Lift(.006));
    foreach (var (x, z) in ((double, double)[])[(-.018, .008), (.018, .010), (.002, -.018)]) nest.Add(Ball(.0185, Sky.Light, 8, 6).Scale(1, 1.25, 1).Move(x, .014, z));
    return m.Add(nest.Tip(-14).Roll(-7).Move(.018, .350, -.050).OnHead((0, .330, .012)));
  }

  // On the water -----------------------------------------------------------------------------------------------------------------------------

  /// <summary>From the belt up, for whoever stays dry. The neck comes out at y = .322.</summary>
  private static Mesh Crew(double k) {
    var m = Lathe(14, Tint, .008, (.130, 0, Tint.Shade), (.146, .030, Tint), (.140, .140, Mud), (.143, .170, Tint), (.138, .250), (.100, .306), (.050, .332));
    foreach (var s in _sides) m.Add(Rock(.054, .030, .058, 12, 40 + s, Moss, .005).Roll(s * -32).Move(s * .106, .286, -.004));
    return m.Scale(k);
  }

  /// <summary>Two hands on something, for a <see cref="Crew"/> that stands at a place.</summary>
  private static Mesh Hands(V3 at, double k, V3 right, V3 left) => Mesh.Of(Reach(right, at + (new V3(-.118, .262, 0) * k), k * 1.06), Reach(left, at + (new V3(.118, .262, 0) * k), k * 1.06));

  /// <summary>A trunk of birch that stands where others have a mast. It has been told that it's only for the season.</summary>
  private static Mesh Birch_(double h, double r = .018, bool crown = true) {
    var trunk = Curve(2, (0, 0, 0), (.006, h * .35, 0), (-.005, h * .72, .004), (0, h, 0));
    var m = Tube(trunk, [r, r * .97, r * .93, r * .88, r * .82, r * .74, r * .60], Cream.Light, 8);
    for (var i = 0; i < 6; i++) m.Add(Block(r * 1.3, r * .42, .010, Ink.Light, 0).Move(0, 0, (r * (1 - (i * .055))) - .004).Turn(i * 137).Move(0, h * (.10 + (i * .145)), 0));
    if (crown) m.Add(Sprig((0, 1, .1), h * .21, 6, Leaf, 44).Lift(h - .008));
    m.Add(Tube((0, h * .80, 0), (.058, h * .92, .014), r * .38, Cream.Light, 5, r * .26), Sprig((.8, .8, .2), h * .13, 4, Moss).Move(.056, h * .915, .014));
    return m;
  }

  private static Mesh Paddle(double length) => Mesh.Of(Peg(.0115, length, Oak, .002, 6), Plate([(-.016, .012), (.016, .012), (.036, -.050), (.030, -.110), (0, -.136), (-.030, -.110), (-.036, -.050)], .018, Oak.Light, .006));

  private static Mesh Raft() {
    var m = new Mesh();
    double[] lengths = [.44, .50, .47, .51, .43];
    for (var i = 0; i < 5; i++) m.Add(Lathe(9, Walnut.Light, .006, (.040, -lengths[i] / 2, Walnut.Light), (.043, 0, Walnut.Light), (.040, lengths[i] / 2, Birch)).Smooth(false).Turn(i * 17).Tip(90).Move((i - 2) * .078, .012, 0));
    // A bit of the meadow came along, and so did its neighbors.
    m.Add(Rock(.130, .024, .096, 18, 3, Moss, .005).Move(-.062, .044, -.136), Rock(.086, .022, .110, 16, 5, Moss.Light, .005).Move(.106, .044, -.040), Rock(.070, .018, .060, 14, 8, Moss, .005).Move(-.118, .044, .130));
    m.Add(Shroom(.026, .042, 3).Move(.128, .058, -.084), Shroom(.018, .028, 5).Move(.098, .058, -.112), Flower(.017, Cream, Gold).Tip(-60).Move(.112, .070, .024), Flower(.015, Cream, Gold).Tip(-70).Turn(30).Move(-.132, .066, .120));
    m.Add(Birch_(.620).Move(0, .046, -.140));
    // The sail has been slept in.
    m.Add(Tube([(-.172, .566, -.124), (.040, .558, -.122), (.176, .572, -.124)], [.0125, .0115, .0095], Oak, 6), Tube((-.150, .238, -.122), (.150, .238, -.122), .0095, Oak, 6), Units.Sail(.31, .320, .060, Tint, (u, _) => Math.Abs(u) < .28).Move(0, .240, -.112));
    m.Add(Block(.052, .056, .010, Straw, .003).Roll(12).Turn(20).Move(.096, .330, -.0765));
    V3 at = (0, .050, .078), low = (-.262, .040, .196), way = new V3(.52, .84, -.06).Unit;
    return m.Add(Crew(.76).Move(at), Hands(at, .76, low + (way * .100), low + (way * .222)), Paddle(.262).Aim(way).Move(low));
  }

  /// <summary>A root that looks like a dragon. It has been like that when they found it. It looks to +Z, and its neck begins at the origin.</summary>
  private static Mesh Dragon(double k, Paint wood) {
    var m = Tube(Curve(3, (0, -.040, -.060), (0, .060, .020), (0, .150, .010), (0, .196, .040)), [.044, .042, .040, .038, .036, .034, .032, .031, .030, .030], wood, 8);
    m.Add(Hull(wood, .008, (-.028, .176, .000), (.028, .176, .000), (-.030, .226, .010), (.030, .226, .010), (-.030, .186, .070), (.030, .186, .070), (-.026, .222, .066), (.026, .222, .066), (-.016, .184, .136), (.016, .184, .136), (-.015, .204, .134), (.015, .204, .134)));
    m.Add(Hull(wood.Shade, .006, (-.024, .174, .012), (.024, .174, .012), (-.022, .152, .020), (.022, .152, .020), (-.014, .160, .112), (.014, .160, .112), (-.012, .148, .106), (.012, .148, .106)));
    foreach (var s in _sides) {
      m.Add(Ball(.0095, Ink, 7, 5).Scale(.6, 1.2, 1).Move(s * .029, .212, .056), Ball(.0035, Snow.Edge, 5, 4).Move(s * .034, .217, .060));
      m.Add(Tube(Curve(3, (s * .020, .216, .010), (s * .044, .262, -.030), (s * .030, .284, -.080), (s * .044, .262, -.106)), [.012, .011, .010, .009, .008, .007, .006, .005, .003, .001], wood, 5), Cone(.0065, .020, Cream, 4).Tip(180).Move(s * .010, .186, .122));
    }
    return m.Add(Tube(Curve(2, (0, .104, -.016), (0, .130, -.076), (0, .112, -.110)), [.014, .012, .009, .005, .001], wood, 5)).Scale(k);
  }

  private static Mesh Scout() {
    // Somebody lived in this trunk. He has been asked whether he wants to come along.
    var m = Dugout(.60, t => (.112 * Math.Pow(Math.Max(.02, 1 - Math.Pow(Math.Abs(t), 2.6)), .55), .094 + (.050 * Math.Pow(Math.Max(0, t), 2)) + (.030 * t * t), -.056 + (.050 * t * t * t * t)), Walnut.Light, Tint, Mud);
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(-.088, .078, .100, .042), (.092, .086, -.120, .050), (.086, .070, .150, .034)]) m.Add(Rock(r * .5, r * .62, r, 12, (int)(z * 100) + 30, Moss, .004).Move(x, y, z));
    m.Add(Shroom(.022, .034, 2).Roll(-62).Move(.104, .064, -.062), Dragon(.72, Walnut.Light).Move(0, .092, .272), Tube(Curve(3, (0, .080, -.270), (0, .170, -.312), (0, .236, -.284), (0, .216, -.250)), [.030, .028, .025, .022, .019, .016, .012, .008, .004, .001], Walnut.Light, 7));
    m.Add(Tube(Curve(2, (0, .060, -.070), (.008, .360, -.072), (0, .700, -.070)), [.018, .017, .0155, .0135, .011], Oak, 7), Rope([(0, .640, -.070), (0, .200, .232)], .0035), Sprig((.2, 1, 0), .060, 4, Leaf).Move(0, .694, -.070));
    var sail = Mesh.Of(Plate([(.018, .010), (.300, .055), (.190, .235), (.018, .470)], .018, Tint, .006), Plate([(.055, .085), (.262, .098), (.205, .190), (.058, .182)], .026, Cream, .004), Block(.050, .046, .028, Straw, .003).Roll(-14).Move(.092, .280, 0));
    m.Add(sail.Turn(62).Move(0, .160, -.072).Wind(p => .18), Tube((0, .172, -.072), (.1471, .215, -.3486), .0115, Oak, 6));
    V3 at = (0, .070, .074), right = (-.116, .180, .170), left = (.100, .176, .164);
    m.Add(Crew(.62).Move(at), Hands(at, .62, right, left));
    return m.Add(Paddle(.26).Lift(-.17).Tip(18).Roll(-26).Move(right));
  }

  /// <summary>Of somebody who was very large, and very cross, when the sun came up. The knuckles look to +Z.</summary>
  private static Mesh Fist() {
    var m = Hull(Stone, .012, (-.066, -.050, -.090), (.066, -.050, -.090), (-.064, .052, -.090), (.064, .052, -.090), (-.072, -.050, .030), (.072, -.050, .030), (-.072, .064, .024), (.072, .064, .024));
    for (var i = 0; i < 4; i++) {
      double x = -.054 + (i * .036), z = .072 - (Math.Abs(i - 1.2) * .007);
      m.Add(Hull(i % 2 == 0 ? Stone.Light : Stone, .008, (x - .017, .062, .004), (x + .017, .062, .004), (x - .017, .058, z), (x + .017, .058, z), (x - .017, .004, z + .012), (x + .017, .004, z + .012), (x - .016, -.034, z - .012), (x + .016, -.034, z - .012), (x - .016, -.030, .004), (x + .016, -.030, .004)));
    }
    return m.Add(Hull(Granite, .009, (-.082, .010, .010), (-.082, -.030, .006), (-.066, .012, .060), (-.066, -.034, .058), (.010, -.010, .094), (.010, -.040, .088), (.020, -.014, .070), (.020, -.040, .064)), Rock(.046, .018, .042, 12, 6, Moss, .004).Move(.014, .066, -.034));
  }

  private static Mesh Rammer() {
    var m = Units.Boat(.70, .140, .110, Walnut, Tint, .15, .13);
    m.Add(Tube((0, .040, .200), (0, .036, .330), .060, Stone, 9), Fist().Move(0, .036, .400), Lathe(9, Iron, .004, (.074, 0), (.074, .024)).Smooth(false).Tip(90).Move(0, .038, .288));
    m.Add(Tube(Curve(2, (0, .090, -.090), (-.006, .380, -.092), (0, .690, -.090)), [.020, .0185, .017, .0145, .012], Oak, 7), Units.Yard(.40).Move(0, .600, -.076), Units.Sail(.38, .330, .080, Tint, (u, _) => Math.Abs(u) is > .24 and < .55).Move(0, .270, -.068));
    for (var i = 0; i < 4; i++) {
      var z = -.185 + (i * .098);
      foreach (var s in _sides) {
        // Slices of a tree along the side, as others have shields.
        m.Add(Lathe(10, i % 2 == 0 ? Tint : Birch, 0, (.043, 0, Walnut), (.041, .014, i % 2 == 0 ? Tint : Birch), (.016, .017, Birch.Shade), (0, .017)).Roll(s * -90).Move(s * (.139 - (.030 * Math.Pow((z + .02) / .3, 2))), .118, z));
        if (i < 3) m.Add(Tube((s * .118, .078, z + .049), (s * .262, -.028, z + .010), .0085, Oak, 5), Plate(Petal(.040, .070, .5), .012, Oak.Light, .004).Tip(90).Roll(s * -36).Move(s * .276, -.036, z - .022));
      }
    }
    m.Add(Pennant(.17, .08).Move(.006, .660, -.090), Tube(Curve(4, (0, .215, -.318), (0, .320, -.360), (0, .375, -.312), (0, .325, -.280)), [.030, .029, .027, .025, .024, .022, .020, .018, .016, .013, .010, .006, .001], Walnut.Light, 7), Tube(Curve(2, (0, .300, -.350), (.030, .360, -.360), (.022, .408, -.332)), [.014, .012, .009, .006, .001], Walnut.Light, 5));
    V3 at = (0, .096, .140), right = (-.112, .228, .230), left = (.112, .228, .230);
    return m.Add(Crew(.66).Move(at), Hands(at, .66, right, left), Tube((-.128, .228, .232), (.128, .228, .232), .0085, Oak, 6));
  }

  private static Mesh Bomber() {
    var m = Units.Boat(.66, .178, .130, Oak, Tint, .10, .09);
    // The soup isn't ready. It will be when it lands.
    m.Add(Lathe(11, Walnut, .005, (.112, 0, Walnut), (.110, .028, Birch), (.080, .029, Birch.Shade), (.076, .029, Birch), (0, .029)).Smooth(false).Move(0, .126, .110));
    var pot = Cauldron(.098, Iron.Shade).Add(Lathe(10, GlowToxic, 0, (.076, .104), (.076, .114), (0, .118)));
    foreach (var (x, z, r) in ((double, double, double)[])[(-.030, .018, .020), (.026, -.020, .026), (.034, .034, .013), (-.012, -.040, .012)]) pot.Add(Ball(r, GlowToxic, 8, 5).Move(x, .114, z));
    pot.Add(Bone(.090).Tip(150).Roll(20).Move(-.030, .158, -.026), Tube(Curve(3, (-.092, .100, 0), (-.090, .180, -.020), (0, .222, -.030), (.090, .180, -.020), (.092, .100, 0)), [.0065], Iron.Light, 5));
    m.Add(pot.Tip(34).Move(0, .176, .074));
    foreach (var s in _sides) m.Add(Hull(Walnut, .007, (s * .084, .150, .052), (s * .084, .150, .150), (s * .106, .150, .052), (s * .106, .150, .150), (s * .088, .236, .086), (s * .106, .236, .086), (s * .088, .236, .116), (s * .106, .236, .116)));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(-.112, .160, -.010, .030), (-.064, .158, -.034, .027), (-.088, .200, -.024, .025), (-.118, .158, -.066, .024)]) m.Add(Rock(r, r * .92, r, 14, (int)(x * -500), Stone, .004, .05).Move(x, y, z));
    m.Add(Tube(Curve(2, (0, .110, -.280), (.006, .380, -.282), (0, .670, -.280)), [.019, .0175, .016, .0140, .012], Oak, 7), Units.Yard(.34).Move(0, .605, -.267), Units.Sail(.32, .290, .040, Tint, (_, v) => v is > .36 and < .62).Move(0, .315, -.260), Pennant(.15, .075).Move(.006, .640, -.280));
    V3 at = (.066, .118, -.076), right = (-.030, .262, .010), left = (.172, .236, .002);
    m.Add(Crew(.68).Move(at), Hands(at, .68, right, left));
    // Stirring is an order. Tasting isn't.
    return m.Add(Tube([right + new V3(-.010, .066, -.030), right, (-.022, .222, .086)], [.0085], Oak, 6), Barrel(.034, .080).Move(-.095, .130, -.150));
  }

  private static Mesh Juggernaut() {
    // A piece of the coast. They have asked it to come along, and it's still thinking about it.
    var m = Mesh.Of(Rock(.236, .160, .430, 27, 9, Stone, .012, .07, -.050).Move(0, -.004, -.030), Rock(.206, .052, .382, 20, 13, Moss, .008, .07, 0).Move(0, .126, -.030), Rock(.090, .070, .110, 14, 14, Granite, .009, .1, -.050).Move(-.172, .010, .170), Rock(.080, .060, .100, 14, 16, Stone.Light, .009, .1, -.046).Move(.180, .006, -.150));
    // Somebody's hall in the rock behind, with the captain on the roof.
    m.Add(Rock(.176, .150, .140, 21, 19, Stone, .010, .07, -.110).Move(0, .256, -.324), Lathe(11, Tint, .008, (.196, .352, Tint.Shade), (.200, .364, Tint), (.150, .396), (.110, .404)).Smooth(false).Move(0, 0, -.324));
    for (var i = 0; i < 11; i++) m.Add(Hull(i % 3 == 0 ? Tint.Light : Tint, 0, (-.050, 0, 0), (.050, 0, 0), (-.050, 0, .016), (.050, 0, .016), (-.056, -.060, 0), (.056, -.060, 0), (-.056, -.060, .016), (.056, -.060, .016), (0, -.092 - (i % 2 * .014), .008)).Tip(-10).Move(0, .388, .180).Turn((i * 360.0 / 11) + 8).Move(0, 0, -.324));
    m.Add(Mesh.Of(Lathe(11, Granite, .004, (.064, 0), (.062, .016)).Smooth(false), Lathe(11, Walnut, .003, (.048, 0), (.047, .022))).Tip(90).Move(0, .208, -.196), Ball(.0070, Brass, 6, 4).Move(.024, .208, -.172));
    foreach (var s in _sides) m.Add(Porthole(.017, Granite, Walnut).Turn(s * 40).Move(s * .113, .256, -.216));
    m.Add(Lathe(7, Granite, .004, (.030, 0), (.026, .090), (.031, .096), (.031, .110)).Smooth(false).Roll(6).Move(-.120, .356, -.400), Puffs(Cream.Light, ((-.132, .480, -.400), .026), ((-.150, .512, -.408), .033), ((-.140, .552, -.402), .027), ((-.160, .580, -.410), .019)));
    foreach (var (x, y, z, h) in ((double, double, double, double)[])[(-.150, .148, -.060, .240), (.146, .146, .112, .210), (.158, .148, -.090, .260), (-.104, .150, .204, .160)]) m.Add(Fir(h, h > .2 ? 3 : 2, h > .2, 6).Turn(h * 900).Move(x, y, z));
    m.Add(Shroom(.036, .056, 3).Move(.084, .158, .200));
    // Two trees that have been given a job.
    m.Add(Birch_(.540, .024, false).Move(0, .130, .006), Units.Yard(.48, .014).Move(0, .610, .030), Units.Sail(.45, .300, .095, Tint, (u, _) => Math.Abs(u) < .22).Move(0, .310, .040), Pennant(.18, .080).Move(.010, .614, .006), Birch_(.390, .019).Move(0, .130, .235), Units.Yard(.30, .011).Move(0, .470, .250), Units.Sail(.27, .200, .058, Cream).Move(0, .270, .256));
    // A ship of somebody who has taken the wrong turn at night. It's still insured.
    var wreck = Units.Boat(.36, .070, .060, Oak, Brick, .080, .050).Add(Dragon(.62, Oak).Move(0, .092, .150), Tube([(0, .040, .010), (.004, .150, .006)], [.013, .011], Walnut, 6), Hull(Birch, 0, (-.010, .140, .000), (.012, .140, .000), (0, .140, .014), (-.006, .176, .004), (.008, .160, .006)));
    foreach (var s in _sides) for (var i = 0; i < 2; i++) wreck.Add(Lathe(8, i % 2 == 0 ? Cream : Brick, 0, (.024, 0), (.022, .009), (0, .012)).Roll(s * -90).Move(s * .066, .058, -.010 + (i * .058)));
    m.Add(wreck.Tip(-15).Turn(9).Move(.012, .036, .416));
    V3 at = (0, .392, -.330), right = (-.182, .560, -.210), left = (.182, .538, -.216);
    m.Add(Crew(.84).Move(at), Hands(at, .84, right, left), Warhorn().Turn(-20).Tip(-24).Move(right));
    foreach (var s in _sides) m.Add(Flag(.300, .16, .10).Move(s * .158, .372, -.412));
    return m;
  }

  /// <summary>For signals, and for getting up late.</summary>
  private static Mesh Warhorn() => Mesh.Of(Tube(Curve(3, (0, -.040, -.020), (0, .004, .000), (0, .030, .050), (0, .090, .086)), [.010, .013, .016, .019, .022, .025, .028, .031, .034, .037], Cream, 8), Lathe(8, Brass, .002, (.039, 0), (.041, .012), (.034, .012), (.030, .004, Ink)).Smooth(false).Aim((0, .060, .036)).Move(0, .088, .085), Lathe(8, Tint, .002, (.021, -.006), (.022, .008)).Smooth(false).Aim((0, .6, 1)).Move(0, .026, .042));

  private static Mesh Dinghy() {
    // One of a pair. The other one is with somebody who is looking for this one.
    V3[] Section(double z, double w, double low, double high) => [.. Enumerable.Range(0, 12).Select(i => { var (sin, cos) = Math.SinCos((i + .5) * Math.Tau / 12); return new V3(Math.Sign(cos) * Math.Pow(Math.Abs(cos), .7) * w, ((low + high) / 2) + (Math.Sign(sin) * Math.Pow(Math.Abs(sin), .7) * (high - low) / 2), z); })];
    var m = Loft([Section(-.226, .052, -.024, .070), Section(-.204, .086, -.048, .092), Section(-.120, .108, -.056, .084), Section(-.010, .114, -.054, .078), Section(.050, .112, -.050, .112), Section(.110, .100, -.038, .126), Section(.170, .076, -.012, .120), Section(.220, .050, .028, .120), Section(.256, .026, .078, .140), Section(.268, .010, .112, .142)], Tint);
    m.Add(Torus(.104, .016, Birch, 18, 6).Scale(1.02, 1, 1.24).Tip(3).Move(0, .084, -.086), Hull(Birch.Shade, .006, (-.070, -.064, -.200), (.070, -.064, -.200), (-.086, -.064, -.050), (.086, -.064, -.050), (-.074, -.034, -.206), (.074, -.034, -.206), (-.092, -.034, -.040), (.092, -.034, -.040)));
    m.Add(Flower(.042, Cream, Gold).Tip(-76).Move(0, .1240, .116));
    foreach (var s in _sides) m.Add(Plate(Petal(.022, .044), .008, Cream, .002).Roll(s * 74).Tip(-80).Move(s * .036, .1245, .112));
    m.Add(Boulder().Scale(.70).Move(0, .058, -.092), Fir(.130, 3, true, 6).Tip(-6).Roll(6).Move(-.026, .256, -.112));
    foreach (var s in _sides) {
      V3 hand = (s * .148, .150, .006);
      m.Add(Tube([(s * .092, .160, -.058), (s * .128, .176, -.032), hand], [.022, .021, .019], _skin, 7), Ball(.024, _skin, 8, 6).Move(hand), Tube([hand + new V3(-s * .048, .042, -.018), hand, (s * .262, -.026, .072)], [.0080, .0085, .0085], Oak, 6), Sprig((s, -.9, .5), .056, 3, Leaf, 34).Move(s * .258, -.022, .070));
    }
    return m;
  }

  private static Mesh Raven(double k) {
    var m = Mesh.Of(Hull(Ink, .05, (-.20, .20, -.20), (.20, .20, -.20), (-.22, .44, -.10), (.22, .44, -.10), (-.18, .26, .24), (.18, .26, .24), (-.14, .60, .22), (.14, .60, .22), (0, .16, -.10)), Ball(.19, Ink, 9, 6).Move(0, .72, .24), Hull(Granite.Shade, .02, (-.07, .74, .38), (.07, .74, .38), (0, .82, .36), (0, .68, .40), (0, .66, .66), (0, .72, .64)),
      Hull(Ink.Light, .03, (-.13, .26, -.18), (.13, .26, -.18), (-.10, .36, -.18), (.10, .36, -.18), (-.12, .14, -.62), (.12, .14, -.62), (-.10, .20, -.62), (.10, .20, -.62)));
    foreach (var s in _sides) m.Add(Hull(Ink.Light, .03, (s * .18, .50, .16), (s * .25, .40, .12), (s * .20, .26, .06), (s * .26, .30, -.30), (s * .16, .40, -.40), (s * .22, .22, -.46)), Ball(.034, GlowWindow, 6, 4).Move(s * .155, .77, .330), Tube((s * .08, .24, .02), (s * .09, .00, .04), .030, Granite.Shade, 5));
    return m.Scale(k);
  }

  private static Mesh Pirate() {
    // It was struck by lightning twice, and didn't like it the second time either.
    var m = Dugout(.66, t => (.130 * Math.Pow(Math.Max(.02, 1 - Math.Pow(Math.Abs(t), 2.8)), .55), .100 + (.050 * Math.Pow(Math.Max(0, t), 2.2)) + (.050 * Math.Pow(Math.Max(0, -t), 2.4)), -.058 + (.050 * t * t * t * t)), Ink, Basalt.Light, Ink.Shade);
    m.Add(Tube(Curve(2, (0, .090, .270), (.004, .136, .338), (-.010, .164, .392)), [.040, .034, .027, .018, .006], Ink, 7), Tube(Curve(2, (0, .120, .310), (.040, .146, .340), (.056, .182, .346)), [.018, .015, .012, .008, .002], Ink, 5), Tube(Curve(2, (0, .110, -.300), (.020, .210, -.350), (-.004, .270, -.330)), [.034, .029, .022, .014, .003], Ink, 6));
        m.Add(Tube(Curve(2, (0, .044, -.120), (-.008, .380, -.122), (0, .710, -.120)), [.021, .0195, .018, .0150, .010], Ink.Light, 7), Tube([(-.196, .604, -.106), (0, .614, -.104), (.196, .596, -.106)], [.0125, .0120, .0095], Ink.Light, 6), Units.Sail(.36, .330, .075, Ink).Move(0, .275, -.100), Raven(.150).Turn(-22).Move(-.150, .616, -.108));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .280, -.076), (x + .034, .280, -.076), (x, .205 + (Math.Abs(x) * .3), -.082), (x - .03, .285, -.090), (x + .03, .285, -.090)));
    // Whoever has painted this had a mirror.
    var portrait = Mesh.Of(Plate([(-.030, .012), (.030, .012), (.044, -.030), (.020, -.050), (-.020, -.050), (-.044, -.030)], .016, Tint, .005).Move(0, .217, 0), Plate([(-.092, -.010), (.092, -.010), (.070, -.030), (-.070, -.030)], .016, Tint, .005).Move(0, .151, 0));
    foreach (var s in _sides) portrait.Add(Plate(Circle(.019, 8), .016, Tint, .004).Move(s * .066, .251, 0), Plate([(-.014, 0), (.014, 0), (0, .044)], .016, Tint, .003).Move(s * .050, .139, 0), Plate([(0, .020), (.074, -.004), (0, -.024)], .016, Tint, .004).Scale(s, 1, 1).Move(s * .092, .217, 0));
    m.Add(portrait.OnSail(.36, .330, .075).Move(0, .275, -.100));
    // The captain has one eye less than the others, and a scarf that he is proud of.
    m.Add(Boulder().Scale(.62).Move(0, .092, .082));
    m.Add(Hull(Ink.Shade, .003, (.010, .174, .172), (.050, .174, .170), (.008, .206, .172), (.052, .208, .168), (.012, .176, .188), (.046, .176, .184), (.012, .204, .187), (.048, .205, .183)), Tube([(-.092, .226, .122), (-.030, .210, .178), (.030, .192, .186), (.084, .170, .150)], [.0042], Ink.Shade, 4));
    foreach (var s in _sides) m.Add(Lathe(8, Iron, .004, (.022, 0), (.018, .055), (.023, .068)).Roll(s * -90).Move(s * .104, .104, -.040));
    return m.Add(Pennant(.17, .085).Move(.006, .640, -.120));
  }

  private static readonly V3 _neck = (0, .372, .012);

  public override IEnumerable<Figure> Cast() => [
    new("warrior", Warrior(), _neck), new("archer", Archer(), _neck), new("defender", Defender(), _neck), new("swordsman", Swordsman(), _neck), new("mind_bender", MindBender()), new("cloak", Cloak()), new("dagger", Dagger()),
    new("giant", Giant(), (0, .600, .040), 1.30), new("rider", Rider(), (0, .492, -.034), .92), new("knight", Knight(), (0, .496, -.044), .92), new("catapult", Catapult()), new("explorer", Explorer(), (0, .330, .012)),
    new("raft", Raft(), (0, .294, .087), .78), new("scout", Scout(), (0, .269, .081), .64), new("rammer", Rammer(), (0, .307, .147), .66), new("bomber", Bomber(), (.066, .336, -.098), .68), new("juggernaut", Juggernaut(), (0, .662, -.320), .84), new("dinghy", Dinghy()), new("pirate", Pirate()),
  ];

  // The city ---------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // A hill that has been furnished. The hat is the right size for once.
    var m = Spun(15, Stone, (.206, 0), (.200, .044, Olive), (.196, .110), (.176, .190), (.120, .250)).Smooth(false).Whittle(.005, 4);
    foreach (var (a, y, r) in ((double, double, double)[])[(-62, .018, .040), (-36, .014, .030), (150, .020, .040), (200, .016, .038), (128, .014, .030), (66, .014, .032)]) m.Add(Rock(r, r * .72, r * .7, 11, (int)a + 99, a % 4 == 0 ? Granite : Stone.Light, .006).Move(0, y, .188).Turn(a));
    // The door is round because the first one was. Then nobody wanted to be the one who changes it.
    var door = Mesh.Of(Lathe(13, Granite, .006, (.078, -.040), (.076, .020)).Smooth(false), Lathe(13, Walnut, .004, (.057, 0), (.056, .028)).Smooth(false)).Tip(90);
    foreach (var x in (double[])[-.022, .022]) door.Add(Block(.004, .100, .003, Walnut.Shade, 0).Move(x, 0, .0290));
    door.Add(Ball(.0080, Brass, 7, 5).Move(.034, -.004, .031), Block(.110, .010, .006, Iron, .001).Move(0, .026, .0300), Block(.110, .010, .006, Iron, .001).Move(0, -.028, .0300));
    m.Add(door.Move(0, .082, .184), Box(.116, .012, .034, Granite, .004).Move(0, 0, .210));
    foreach (var (a, y) in ((double, double)[])[(66, .118), (102, .112)]) m.Add(Porthole(.0230, Granite, Walnut).Tip(-6).Move(0, y, .1915).Turn(a));
    // The roof: fur at the edge, shingles above it, and whatever has grown there since.
    m.Add(Torus(.192, .029, Mud, 18, 6).Whittle(.006, 3).Scale(1, .9, 1).Lift(.206), Shingles(.194, .214, .050, .436, 5, 14, Tint, 0, .013), Lathe(9, Tint, .004, (.060, .428), (.050, .456), (0, .468)).Smooth(false));
    m.Add(Fir(.170, 3).Roll(10).Move(-.090, .352, .040), Shroom(.034, .052, 3).Tip(34).Move(.022, .320, .146), Shroom(.024, .036, 5).Tip(30).Roll(-16).Move(.062, .290, .152));
    // Two chimneys: one for the stove, and one for the troll who sits too close to it.
    foreach (var (x, z, h, lean) in ((double, double, double, double)[])[(.084, -.054, .176, -7), (-.036, -.104, .136, 9)]) m.Add(Mesh.Of(Lathe(7, Granite, .005, (.034, 0), (.030, h * .82), (.037, h * .86), (.037, h)).Smooth(false), Lathe(7, Ink, 0, (.024, h), (.022, h + .004)).Smooth(false)).Roll(lean).Move(x, .330, z));
    m.Add(Puffs(Cream.Light, ((.108, .526, -.054), .028), ((.124, .556, -.060), .034), ((.110, .590, -.050), .023)));
    // Whoever wore these has been very large, and very annoyed.
    var antlers = Mesh.Of(Hull(Cream, .006, (-.018, -.030, 0), (.018, -.030, 0), (-.024, .018, 0), (.024, .018, 0), (-.012, -.026, .024), (.012, -.026, .024), (-.016, .010, .026), (.016, .010, .026)));
    foreach (var s in _sides) {
      antlers.Add(Tube(Curve(3, (s * .014, .010, .010), (s * .070, .034, .024), (s * .112, .100, .030)), [.0125, .012, .011, .010, .008, .005, .001], Birch, 6), Tube(Curve(2, (s * .054, .026, .022), (s * .062, .064, .034), (s * .054, .094, .036)), [.009, .008, .006, .004, .001], Birch, 5), Tube(Curve(2, (s * .086, .050, .026), (s * .120, .058, .036), (s * .146, .086, .036)), [.008, .007, .005, .003, .001], Birch, 5));
    }
    return m.Add(antlers.Tip(-16).Move(0, .212, .198)).Standing();
  }

  public override Mesh House() {
    // Only the front door is new.
    var m = Lathe(11, Walnut.Light, 0, (.092, 0), (.082, .050), (.078, .120), (.084, .160)).Smooth(false).Whittle(.003, 6);
    for (var i = 0; i < 7; i++) if (i is not (0 or 2)) m.Add(Hull(Walnut.Light, 0, (-.016, .062, .060), (.016, .062, .060), (-.024, 0, .070), (.024, 0, .070), (-.008, 0, .112), (.010, 0, .110), (0, .012, .108)).Turn((i * 51.4) - 4));
    m.Add(Shroom(.022, .036, 4).Move(.076, 0, .072), Shroom(.015, .024, 5, 3).Move(.052, 0, .092));
    m.Add(Shingles(.110, .146, .030, .262, 3, 11, Tint, 0, .012), Lathe(8, Tint, 0, (.040, .254), (.030, .276), (0, .286)).Smooth(false));
    m.Add(Mesh.Of(Lathe(10, Granite, 0, (.041, -.020), (.039, .012)).Smooth(false), Lathe(10, Mud, 0, (.030, 0), (.029, .017)).Smooth(false)).Tip(90).Move(0, .046, .078), Ball(.0050, Brass, 5, 3).Move(.016, .046, .096));
    m.Add(Porthole(.0150, Granite, Walnut).Move(0, .092, .078).Turn(90));
    return m.Add(Lathe(6, Granite, 0, (.018, 0), (.016, .072), (.020, .076), (.020, .088)).Smooth(false).Roll(-8).Move(-.040, .212, -.034)).Standing();
  }
}
