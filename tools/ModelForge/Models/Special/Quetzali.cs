using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Bestiary;
using static ModelForge.Models.Special.Handiwork;

namespace ModelForge.Models.Special;

/// <summary>
/// Reports of their extinction were written by somebody who ran very fast. Dinosaurs as they really were: with feathers, gold, jade, and opinions.
/// </summary>
public sealed class Quetzali() : Edition("quetzali") {
  private static readonly V3 _neck = (0, .388, .006);

  public override Mesh Head() => Raptor();

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), _neck);
    yield return new Figure("archer", Archer());
    yield return new Figure("defender", Defender());
    yield return new Figure("swordsman", Swordsman(), (0, .404, .008));
    yield return new Figure("mind_bender", MindBender(), (0, .394, .004)) { Look = (6, 20, -6) };
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Hatchling());
    yield return new Figure("giant", Rex());
    yield return new Figure("rider", Rider(), (0, .522, -.022), .92);
    yield return new Figure("knight", Knight(), (0, .480, .040), .92);
    yield return new Figure("catapult", Catapult());
    yield return new Figure("raft", Raft(), (0, .330, .100), .78);
    yield return new Figure("scout", Scout(), (0, .316, .010), .64);
    yield return new Figure("rammer", Rammer(), (0, .346, .110), .66);
    yield return new Figure("bomber", Bomber(), (.082, .352, -.090), .68);
    yield return new Figure("juggernaut", Juggernaut(), (0, .640, -.050), .84);
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer(), (0, .350, .006)) { Look = (8, 26, 6) };
  }

  // Who they are ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>A band of gold with a stone in it, and behind it whatever has been left of the sky.</summary>
  private static Mesh Crown(int feathers = 7, double h = .190) {
    var m = Mesh.Of(Torus(.127, .0125, Gold, 18, 5).Scale(1, 1.5, 1).Tip(-20).Move(_center).Move(0, .060, -.022), Pin(Mesh.Of(Lathe(8, Gold, .003, (.030, 0), (.024, .012)).Smooth(false).Tip(90), Hull(Mint, .002, (0, .018, .010), (.014, 0, .010), (-.014, 0, .010), (0, -.018, .010), (0, 0, .024))), 0, 42, R + .004));
    for (var i = 0; i < feathers; i++) {
      var a = i - ((feathers - 1) / 2.0);
      m.Add(Plate(Petal(.060, h - (Math.Abs(a) * .016), .62), .018, i % 2 == 1 ? Tint.Light : Math.Abs(a) < 1 ? Gold : Math.Abs(a) < 2.5 ? Gold : Cream, .006).Roll(a * -22).Tip(-26).Move(a * .016, .222 - (Math.Abs(a) * .010), -.062));
    }
    return m;
  }

  /// <summary>A small feather: only as many cuts as one can see.</summary>
  private static Mesh Quill(double w, double h, Paint paint, double thick = .014) => Plate([(-w * .30, 0), (w * .30, 0), (w * .50, h * .56), (0, h), (-w * .50, h * .56)], thick, paint, .0045);

  /// <summary>Feathers down the neck, in rows, like tiles on a roof: from where, how far out, how many, how long, and how steep.</summary>
  private static Mesh Nape(params (double Y, double R, int N, double H, double Tip)[] rows) {
    var m = new Mesh();
    foreach (var (row, (y, r, n, h, tip)) in rows.Select((r, i) => (i, r))) {
      for (var i = 0; i < n; i++)
        m.Add(Quill(.066, h, ((i + row) % 3) switch { 0 => Tint.Light, 1 => Tint.Shade, _ => Gold }).Tip(tip).Move(0, y, r).Turn(180 + ((i - ((n - 1) / 2.0)) * 26)));
    }
    return m;
  }

  /// <summary>Teeth along both sides of a mouth, from the back to the front.</summary>
  private static Mesh Teeth(V3 back, V3 front, int n, double size, bool down = true) {
    var m = new Mesh();
    for (var i = 0; i < n; i++) m.Add(Cone(size * .42, size, Cream, 4).Tip(down ? 180 : 0).Move(V3.Lerp(back, front, n == 1 ? 0 : i / (n - 1.0))));
    return m.Both();
  }

  private static Mesh Raptor(bool crown = true, bool nape = true) {
    var m = Ball(R, Tint, 18, 12).Scale(.95, .97, 1).Move(_center);
    m.Add(Eyes(33, 17, 1.06, R * .985), Cheeks(56, -4, R * .97));
    // A smile that isn't one.
    m.Add(Twin(Tint, .010, (.076, .072, .060), (.068, .140, .078), (.030, .172, .092), (.066, .072, .176), (.050, .116, .184), (.040, .074, .218), (.028, .106, .220)));
    m.Add(Twin(Crimson.Shade, .003, (.062, .046, .060), (.062, .078, .060), (.050, .052, .180), (.050, .078, .186)));
    m.Add(Twin(Cream, .009, (.074, .044, .040), (.056, .006, .050), (.058, .050, .166), (.040, .018, .164), (.034, .052, .198), (.026, .030, .194)));
    m.Add(Teeth((.065, .075, .108), (.052, .077, .190), 3, .029), Teeth((.018, .077, .212), (.018, .077, .212), 1, .026));
    foreach (var s in _sides) m.Add(Ball(.0078, Ink, 6, 4).Move(s * .021, .102, .2185), Hull(Tint.Light, .004, (s * .040, .190, .084), (s * .092, .172, .064), (s * .036, .206, .066), (s * .092, .190, .046), (s * .046, .188, .098), (s * .090, .168, .080)));
    if (nape) m.Add(Nape((.150, .1395, 7, .114, 178), (.224, .098, 6, .076, 150)));
    return crown ? m.Add(Crown()) : m;
  }

  private static Mesh Foot(Paint skin, double k = 1) {
    var m = Twin(skin, .006 * k, (.026, 0, -.056), (.036, 0, .052), (.020, .036, -.048), (.028, .020, .048));
    for (var i = -1; i <= 1; i++) m.Add(Hull(Cream, 0, (-.0100, .001, 0), (.0100, .001, 0), (-.008, .018, 0), (.008, .018, 0), (0, .002, .034)).Turn(i * 15).Move(i * .024, 0, .048));
    return m.Scale(k);
  }

  /// <summary>Striped like everything that doesn't want to be seen, and wants to be looked at.</summary>
  private static Mesh Tail(V3[] path, double[] thick, Paint skin, Paint stripe, bool fan = true) {
    var m = Tube(path, thick, skin, 8).Smooth(false);
    for (var i = 0; i < (path.Length - 1) * 8; i++) if (i / 8 % 2 == 1) m.Polys[i].P = stripe;
    if (!fan) return m;
    var way = path[^1] - path[^2];
    for (var i = -1; i <= 1; i++) m.Add(Quill(.044, .100 - (Math.Abs(i) * .014), i == 0 ? Gold : Tint.Light, i == 0 ? .0165 : .014).Turn(90).Tip(i * 26).Aim(way).Move(path[^1] - (way.Unit * .012)));
    return m;
  }

  /// <summary>Everybody's body: a barrel with a cream front, legs for running, and a tail for the curves.</summary>
  private static Mesh Body(double wide = 1, bool tail = true, bool neck = true, Paint? skin = null) {
    var c = skin ?? Tint;
    var m = Lathe(14, c, .005, (.064, .100, c.Shade), (.110, .134, c), (.124, .190), (.116, .250), (.101, .310), (neck ? .078 : .072, .358), neck ? (.058, .394) : (0, .372)).Front(Cream, 30, .10, .37);
    m.Repaint((p, _, paint) => paint.Ramp == Cream.Ramp && paint.Step == 1 && p.Y is (> .19 and < .25) or (> .31 and < .358) ? Cream.Light : paint);
    // The collar that everybody gets for not having died out.
    if (neck) m.Add(Spun(14, Gold.Shade, (.108, .294), (.120, .296, Gold.Edge), (.121, .303, Gold), (.112, .324, Mint), (.102, .342, Gold), (.088, .360, Gold.Edge), (.080, .366), (.064, .370)).Open());
    m.Add(Spun(14, Mud, (.118, .172), (.128, .177), (.128, .194), (.120, .198)).Open());
    m.Add(Mesh.Of(Plate([(-.034, 0), (.034, 0), (.040, -.092), (0, -.112), (-.040, -.092)], .012, Sand, .004),
      Plate([(-.027, -.084), (.027, -.084), (.027, -.070), (.018, -.070), (.018, -.056), (.009, -.056), (.009, -.042), (-.009, -.042), (-.009, -.056), (-.018, -.056), (-.018, -.070), (-.027, -.070)], .016, Tint, 0)).Tip(-3).Move(0, .186, .131));
    m.Scale(wide, 1, wide);
    foreach (var s in _sides) {
      m.Add(Mesh.Of(Hull(c, .009, (s * .052, .232, -.050), (s * .114, .222, -.046), (s * .050, .236, .036), (s * .114, .228, .032), (s * .058, .124, -.034), (s * .122, .124, -.032), (s * .058, .114, .050), (s * .120, .114, .048), (s * .136, .176, .002)), Hull(c, .006, (s * .070, .148, -.022), (s * .110, .148, -.022), (s * .070, .136, .030), (s * .110, .136, .030), (s * .074, .064, -.050), (s * .106, .064, -.050), (s * .074, .064, -.018), (s * .106, .064, -.018))).Soften(), Foot(c).Turn(s * 9).Move(s * .090, .042, .014), Torus(.026, .0075, Gold, 9, 5).Tip(-12).Move(s * .090, .098, -.024));
    }
    return tail ? m.Add(Tail([(0, .186, -.080), (0, .146, -.140), (.016, .108, -.192), (.066, .088, -.224), (.122, .100, -.224), (.158, .130, -.206)], [.082, .062, .046, .033, .022, .012], c, c.Shade)) : m;
  }

  /// <summary>An arm that would like to be a wing, with long feathers on the outside.</summary>
  private static Mesh Arm(V3 shoulder, V3 hand, double r = .034, Paint? skin = null) {
    var c = skin ?? Tint;
    var side = Math.Sign(shoulder.X);
    var bend = V3.Lerp(shoulder, hand, .5) + new V3(side * .022, .004, -.012);
    var m = Limb(shoulder, hand, c, c.Light, r, bend).Add(Cuff(bend, hand, .60, r * 1.20, Gold, .020));
    foreach (var (t, h, paint) in ((double, double, Paint)[])[(-.35, .094, Tint.Light), (.02, .100, Gold), (.34, .082, Cream)])
      m.Add(Quill(.050, h, paint).Turn(90 - (side * 16)).Tip(204).Move((t < 0 ? V3.Lerp(bend, shoulder, -t) : V3.Lerp(bend, hand, t)) + new V3(side * .006, -.012, -.012)));
    return m;
  }

  private static Mesh Arms(V3 right, V3 left, double r = .034, double x = .094) => Mesh.Of(Arm((-x, .312, .006), right, r), Arm((x, .312, .006), left, r));

  // What they have in their hands ------------------------------------------------------------------------------------------------------------

  /// <summary>A paddle with teeth of black glass. Origin in the grip.</summary>
  private static Mesh Macuahuitl(double length = .27) {
    var m = Mesh.Of(Peg(.0135, .100, Walnut, .002, 7).Lift(-.045), Ball(.020, Gold, 8, 5).Lift(-.050), Plate([(-.016, .040), (.016, .040), (.031, .072), (.034, length), (.024, length + .024), (-.024, length + .024), (-.034, length), (-.031, .072)], .028, Oak, .008), Block(.048, .018, .034, Gold, .004).Lift(.050));
    const double STEP = .0375;
    for (var i = 0; i < (int)Math.Round((length - .078) / STEP); i++) {
      var y = .080 + (i * STEP);
      m.Add(Pair(i % 2 == 0 ? Ink.Light : Ink, 0, (.028, y, -.0085), (.028, y, .0085), (.028, y + .035, -.0085), (.028, y + .035, .0085), (.055, y + .008, 0), (.060, y + .024, 0)));
    }
    foreach (var y in (double[])[.118, .176, .234]) if (y < length - .01) m.Add(Plate([(0, .024), (.017, 0), (0, -.024), (-.017, 0)], .033, y is > .15 and < .2 ? Gold : Tint, 0).Lift(y));
    return m;
  }

  /// <summary>A round shield with a fringe of feathers, looking towards +Z.</summary>
  private static Mesh Chimalli(double r = .106) {
    var m = new Mesh();
    for (var i = -3; i <= 3; i++) m.Add(Quill(.050, .092 - (Math.Abs(i) * .006), (i & 1) == 0 ? Tint.Light : i is 1 or -1 ? Gold : Cream, .012).Roll(180 + (i * 20)).Move(Math.Sin(i * 20 * Math.PI / 180) * r * .92, -Math.Cos(i * 20 * Math.PI / 180) * r * .92, .006));
    m.Add(Lathe(16, Tint, .005, (r, 0, Gold), (r, .020, Gold), (r * .82, .025, Tint), (r * .56, .029, Cream), (r * .46, .031, Tint), (0, .036)).Tip(90));
    for (var i = 0; i < 4; i++) m.Add(Hull(Gold, .001, (-r * .10, r * .58, .024), (r * .10, r * .58, .024), (0, r * .80, .022), (0, r * .64, .035)).Roll(i * 90));
    return m.Add(Lathe(8, Mint, .003, (r * .20, .030), (r * .18, .042), (0, .048)).Smooth(false).Tip(90));
  }

  private static Mesh Warrior() {
    V3 right = (-.190, .236, .102), left = (.166, .232, .116);
    return Mesh.Of(Stand(), Body(), Arms(right, left), Macuahuitl().Tip(-6).Roll(15).Move(right), Chimalli().Turn(16).Move(left + new V3(.019, .006, .032)));
  }

  /// <summary>One of the quiet ones: bill, big eyes, and a horn on the back of the head that can be heard in the next valley.</summary>
  private static Mesh Trumpeter() {
    var m = Ball(R * .94, Tint, 18, 12).Move(_center).Add(Eyes(35, 16, 1.10, R * .93), Cheeks(58, -6, R * .92));
    m.Add(Twin(Tint, .010, (.070, .060, .050), (.064, .136, .070), (.030, .168, .088), (.056, .062, .160), (.044, .110, .170)));
    m.Add(Twin(Cream, .009, (.050, .062, .146), (.040, .098, .152), (.068, .056, .196), (.050, .082, .206), (.046, .056, .228), (.034, .070, .232)), Twin(Cream.Shade, .006, (.054, .040, .060), (.050, .058, .060), (.052, .044, .190), (.052, .055, .196), (.034, .044, .212)));
    foreach (var s in _sides) m.Add(Ball(.0070, Ink, 6, 4).Move(s * .019, .086, .212));
    // The horn. He practises at night.
    V3[] horn = Curve(3, (0, .196, .050), (0, .272, -.030), (0, .322, -.130), (0, .330, -.236));
    var tube = Tube(horn, [.034, .046, .050, .050, .049, .047, .045, .042, .038, .026], Tint, 9);
    for (var i = 0; i < 9 * 9; i++) tube.Polys[i].P = (i / 9) switch { 2 or 6 => Gold, 4 or 5 => Tint.Shade, _ => Tint };
    return m.Add(tube, Nape((.158, .131, 7, .120, 178), (.214, .094, 6, .098, 154)));
  }

  /// <summary>A rib. Whose is a question that nobody asks.</summary>
  private static Mesh Rib(double height = .44) {
    var h = height / 2;
    var m = Tube(Curve(4, (0, -h, -.045), (0, -h * .70, .034), (0, 0, .058), (0, h * .70, .034), (0, h, -.045)), [.011, .012, .013, .0145, .0155, .0165, .017, .0175, .018, .0175, .017, .0165, .0155, .0145, .013, .012, .011], Cream, 7);
    foreach (var s in _sides) m.Add(Ball(.0165, Cream, 7, 5).Move(.010, s * h, -.046), Ball(.0165, Cream, 7, 5).Move(-.010, s * h, -.046));
    return m.Add(Lathe(8, Mud, .003, (.0215, -.036), (.0230, 0), (.0215, .036)).Move(0, 0, .057), Tube((0, -h, -.046), (0, h, -.046), .0034, Straw, 4));
  }

  private static Mesh Archer() {
    V3 right = (-.150, .222, .108), left = (.194, .280, .126);
    var m = Mesh.Of(Stand(), Body(.97), Arms(right, left, .033), Rib().Turn(72).Move(.184, .280, .112));
    // The arrow has a tooth in front, and so did somebody else.
    m.Add(Mesh.Of(Peg(.0065, .26, Birch, 0, 5), Cone(.017, .050, Cream, 5).Lift(.252), Plate(Petal(.040, .060), .007, Tint.Light, .002), Plate(Petal(.040, .060), .007, Gold, .002).Turn(90)).Tip(62).Turn(-18).Move(-.148, .222, .062));
    // The quiver was a horsetail, when horsetails were trees.
    var quiver = Lathe(9, Olive, .004, (.036, 0, Olive), (.040, .056, Cream), (.041, .066, Olive), (.043, .118, Cream), (.044, .128, Olive), (.046, .176, Olive), (.038, .176, Ink), (0, .160, Ink));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.014, .010, .235), (.016, .006, .250), (.0, -.014, .226)]) quiver.Add(Peg(.0055, .10, Birch, 0, 5).Move(x, h - .10, z), Plate(Petal(.036, .060), .007, h > .24 ? Gold : Tint.Light, .002).Turn(35 + (x * 2000)).Move(x, h - .045, z));
    m.Add(quiver.Roll(-22).Tip(-8).Move(-.030, .176, -.126));
    return m.Add(Trumpeter().Tip(-12).Move(_neck));
  }

  private static Mesh Defender() {
    V3 right = (-.206, .246, .050);
    var m = Mesh.Of(Stand(), Body(1.04, neck: false), Arm((-.100, .306, .000), right, .036), Arm((.100, .306, .000), (.196, .246, .040), .036), Spear(.62, .200, Cream).Tip(-3).Roll(3).Move(right));
    // Other people carry a shield in front of the head. He has saved himself a step.
    var frill = Enumerable.Range(0, 24).Select(i => { var a = i * 360.0 / 24; return (A: a, R: .150 + (.098 * Math.Pow((1 + Math.Cos(a * Math.PI / 180)) / 2, .75))); }).ToArray();
    (double, double)[] Edge(double k) => [.. frill.Select(f => (Math.Sin(f.A * Math.PI / 180) * f.R * k * 1.04, Math.Cos(f.A * Math.PI / 180) * f.R * k))];
    var shield = Mesh.Of(Plate(Edge(1), .032, Tint, .009), Layer(Edge(.89), .0205, Gold, 0), Layer(Edge(.84), .0230, Tint, 0));
    foreach (var (f, i) in frill.Select((f, i) => (f, i))) if (i % 2 == 0 && Math.Abs(((f.A + 180) % 360) - 180) < 125) shield.Add(Hull(Cream, .003, (-.019, -.010, -.012), (.019, -.010, -.012), (-.019, -.010, .012), (.019, -.010, .012), (0, .034, 0)).Move(0, f.R, 0).Roll(-f.A));
    // Two eyes that never blink, for everybody who has got past the first two.
    foreach (var s in _sides) shield.Add(Layer(Circle(.044, 14), .0255, Cream, 0).Move(s * .112, .118, 0), Layer(Circle(.030, 12), .0280, Tint.Shade, 0).Move(s * .112, .118, 0), Layer(Circle(.013, 8), .0305, Gold, 0).Move(s * .112, .118, 0));
    shield.Add(Layer([(0, .212), (.020, .180), (0, .148), (-.020, .180)], .0270, Mint, .002));
    var face = Mesh.Of(Twin(Tint, .010, (.070, .062, -.020), (.082, -.020, -.020), (.050, -.066, -.010), (.054, .046, .054), (.060, -.012, .062), (.040, -.060, .050), (.030, .030, .076), (.034, -.030, .086)));
    face.Add(Twin(Birch, .006, (.034, .012, .066), (.036, -.036, .062), (.022, .010, .104), (.018, -.040, .098), (.008, -.012, .130), (.006, -.058, .122)), Twin(Birch.Shade, .005, (.032, -.040, .050), (.030, -.066, .050), (.018, -.046, .096), (.014, -.066, .090)));
    face.Add(Lathe(7, Cream, 0, (.018, 0), (.013, .026), (0, .054)).Tip(38).Move(0, .026, .080));
    foreach (var s in _sides) {
      face.Add(Eye((s * .0640, .012, .042), s * 46, 6, .86, -s), Ball(.0060, Ink, 6, 4).Move(s * .017, .000, .1045));
      face.Add(Tube(Curve(3, (s * .040, .050, .024), (s * .056, .084, .066), (s * .064, .134, .084)), [.021, .019, .0165, .0135, .010, .006, .001], Cream, 7), Lathe(8, Gold, .002, (.0235, -.006), (.0235, .008)).Aim((s * .016, .034, .042)).Move(s * .042, .054, .030));
    }
    // The neck, which has a lot to carry.
    m.Add(Tube([(0, .300, -.030), (0, .318, .040), (0, .322, .100)], [.098, .100, .104], Tint, 12));
    for (var i = 0; i < 7; i++) m.Add(Quill(.070, .110, i % 2 == 0 ? Tint.Light : Gold).Tip(-76).Move(0, .099, 0).Roll((i - 3) * -30).Move(0, .318, .084));
    return m.Add(shield.Add(face.Scale(1.34).Move(0, -.030, .020)).Tip(-10).Move(0, .304, .112));
  }

  private static Mesh Swordsman() {
    V3 right = (-.182, .262, .116), left = (.182, .226, .116);
    var m = Mesh.Of(Stand(), Body(1.07, tail: false), Arms(right, left, .038, .104));
    // Everybody else has to buy them.
    foreach (var (hand, s, turn) in ((V3, int, double)[])[(right, -1, 15), (left, 1, 34)]) for (var i = -1; i <= 1; i++) m.Add(Talon(s < 0 ? .370 : .270).Scale(s, 1, 1).Roll(-s * (turn + (i * 13))).Tip(s < 0 ? -2 : 12).Move(hand + new V3(i * .021 * s, .006, .010 - (Math.Abs(i) * .004))));
    // A cape as only kings and birds have it.
    foreach (var (y, r, h, tip, one, other) in ((double, double, double, double, Paint, Paint)[])[(.204, .142, .140, 171, Tint, Tint.Shade), (.286, .128, .134, 161, Tint.Light, Tint.Light), (.366, .088, .122, 147, Gold, Tint)])
      for (var i = 0; i < 8; i++) m.Add(Quill(.080, h, i % 2 == 0 ? one : other, .012).Tip(tip).Move(0, y, r).Turn(180 + ((i - 3.5) * (r > .1 ? 19 : 23))));
    foreach (var s in _sides) m.Add(Dome(.062, Gold, 10, 3, .9).Roll(s * -54).Move(s * .112, .312, .004), Torus(.060, .0085, Mint, 10, 5).Roll(s * -54).Move(s * .112, .312, .004));
    return m;
  }

  /// <summary>A claw as long as an arm, with an edge on the inside. Origin in the knuckle, pointing up.</summary>
  private static Mesh Talon(double length) {
    var outer = Enumerable.Range(0, 7).Select(i => i / 6.0).Select(t => (-(.060 * t * t) - (.020 * (1 - (t * t))), t * length)).ToArray();
    var inner = Enumerable.Range(0, 6).Select(i => i / 6.0).Select(t => (-(.060 * t * t) + (.020 * (1 - (t * .8))), t * length)).Reverse();
    return Mesh.Of(Plate([.. outer, .. inner], .024, Cream, .008), Spun(8, Gold, (.0200, .013), (.0225, .017), (.0225, .027), (.0200, .031)).Scale(1.15, 1, .9));
  }

  private static Mesh Arms(V3 right, V3 left, double r, double x, double y) => Mesh.Of(Arm((-x, y, .006), right, r), Arm((x, y, .006), left, r));

  /// <summary>It has been round and round since before there were legs.</summary>
  private static Mesh Ammonite(double size) {
    const int TURNS = 22;
    var path = Enumerable.Range(0, TURNS + 1).Select(i => { var (r, a) = (size * .13 * Math.Pow(7.6, i / (double)TURNS), i * 41 * Math.PI / 180); return new V3(Math.Cos(a) * r, Math.Sin(a) * r, 0); }).ToArray();
    var m = Tube(path, [.. path.Select((_, i) => size * .05 * Math.Pow(7.6, i / (double)TURNS))], Gold, 7);
    for (var i = 0; i < TURNS * 7; i++) if (i / 7 % 2 == 1) m.Polys[i].P = Cream;
    return m;
  }

  private static Mesh MindBender() {
    V3 right = (-.196, .264, .088), left = (.190, .286, .112);
    var m = Mesh.Of(Stand(), Lathe(14, Cream, .006, (.146, .050, Gold), (.150, .074, Cream), (.121, .190, Mud), (.119, .208, Cream), (.106, .290), (.084, .356), (.058, .396, Tint), (.056, .400)).Border(a => .098 + Saw(a, 14, .034), .017, Tint));
    foreach (var s in _sides) m.Add(Foot(Tint).Turn(s * 12).Move(s * .058, .042, .104));
    m.Add(Tail([(0, .124, -.106), (0, .088, -.166), (.034, .072, -.212), (.092, .086, -.230)], [.056, .040, .026, .012], Tint, Tint.Shade));
    // Feathers around the shoulders, because it's cold where the future comes from.
    for (var i = 0; i < 14; i++) m.Add(Quill(.056, .112, (i % 3) switch { 0 => Gold, 1 => Tint, _ => Tint.Light }, .012).Tip(143).Move(0, .378, .070).Turn((i + .5) * 360.0 / 14));
    foreach (var (shoulder, hand) in ((V3, V3)[])[((-.092, .318, 0), right), ((.092, .318, 0), left)]) m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .88)], [.036, .042, .056], Cream.Shade, 9), Cuff(shoulder, hand, .86, .0590, Tint, .016), Ball(.034, Tint.Light, 9, 6).Move(hand));
    m.Add(Mesh.Of(Staff(.60, .22), Lathe(8, Gold, .003, (.022, 0), (.026, .018), (.016, .026)).Lift(.366), Ammonite(.062).Lift(.436), Ball(.0165, GlowPearl, 8, 5).Move(0, .436, .010), Ball(.0165, GlowPearl, 8, 5).Move(0, .436, -.010), Quill(.036, .080, Tint).Roll(150).Move(-.018, .372, .014), Quill(.036, .080, Gold).Roll(-150).Move(.018, .372, .014)).Move(right));
    // Something small has stopped above his hand. He knows. He has always known.
    V3 star = left + new V3(.012, .118, .010);
    m.Add(Peg(.0045, .100, Birch, 0, 5).Move(left + new V3(.012, .020, .010)), Rock(.036, .034, .036, 18, 7, Basalt, .003).Move(star));
    foreach (var (turn, h, paint) in ((double, double, Paint)[])[(0, .110, GlowLava), (90, .086, GlowFire), (180, .096, GlowLava), (270, .080, GlowFire)])
      m.Add(Hull(paint, 0, (-.016, -.004, .024), (.016, -.004, .024), (0, -.018, .016), (0, .026, .034), (0, h, .006), (0, .02, .008)).Turn(turn).Aim((.62, 1, -.45)).Move(star));
    return m;
  }

  // Those who have only just arrived ---------------------------------------------------------------------------------------------------------

  /// <summary>How wide an egg is at some height; it's 1 high.</summary>
  private static double Egg(double y) => Math.Sqrt(Math.Max(0, 1 - Math.Pow((2 * y) - 1, 2))) * (.385 - (.085 * ((2 * y) - 1)));

  /// <summary>A part of an eggshell, from one height to another, broken where it isn't at the end. With spots, so that nobody mixes them up.</summary>
  private static Mesh Eggshell(double size, double from, double to, double crack = .035, int sides = 18, Paint? skin = null, Paint? lining = null) {
    const int RINGS = 6;
    var shell = skin ?? Cream;
    var ring = Enumerable.Range(0, RINGS + 1).Select(i => { var y = from + ((to - from) * i / RINGS); return new Ring(y is <= 0 or >= 1 ? 0 : Egg(y) * size, y * size, shell); });
    List<Ring> all = [.. ring];
    // The inside, so that one can look into it.
    if (from > 0) all.InsertRange(0, [new Ring(0, (from * size) + (size * .10), shell.Shade), new Ring((Egg(from) * size) - .012, from * size, shell.Edge)]);
    if (to < 1) all.AddRange([new Ring((Egg(to) * size) - .012, to * size, lining ?? shell.Shade), new Ring(0, (to * size) - (size * .10))]);
    double Jag(V3 p) => (int)Math.Round((Math.Atan2(p.X, p.Z) / Math.Tau * sides) + sides + .5) % 2 == 0 ? crack * size : -crack * size;
    var m = Spun(sides, shell, [.. all]).Map(p => Math.Abs(p.X) + Math.Abs(p.Z) > 1e-6 && ((from > 0 && Math.Abs(p.Y - (from * size)) < 1e-6) || (to < 1 && Math.Abs(p.Y - (to * size)) < 1e-6)) ? p with { Y = p.Y + Jag(p) } : p);
    foreach (var (a, y, r) in ((double, double, double)[])[(24, .22, .062), (-52, .34, .050), (96, .30, .066), (168, .24, .058), (-128, .20, .054), (-160, .46, .044), (132, .52, .050), (62, .60, .046), (-28, .66, .052), (-98, .62, .060), (178, .70, .056), (18, .80, .042), (104, .80, .044), (-72, .82, .040)]) {
      if (y - r < from || y + r > to) continue;
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      V3 at = new V3(sin * Egg(y), y, cos * Egg(y)) * size;
      m.Stencil(p => (p - at).Length > size * .15 ? -1 : (r * size * 1.05) - (p - at).Length, paint => paint == shell ? Tint : paint);
    }
    return m;
  }

  /// <summary>Nobody is in there. Don't knock.</summary>
  private static Mesh Unhatched(Paint? shell = null) {
    var m = Mesh.Of(Eggshell(.500, 0, .46, skin: shell).Lift(.060), Eggshell(.500, .50, 1, skin: shell).Move(0, -.310, 0).Tip(-7).Roll(4).Move(0, .386, -.006));
    m.Add(Ball(.150, Ink.Shade, 14, 8).Scale(1, .62, 1).Move(0, .312, 0));
    foreach (var s in _sides) {
      m.Add(Ball(.034, Snow, 12, 8).Scale(1, 1.05, .6).Turn(s * 17).Move(s * .046, .318, .140), Ball(.0205, Ink, 10, 6).Scale(1, 1.25, .5).Turn(s * 13).Move(s * .044, .316, .157), Ball(.0064, Snow.Edge, 5, 4).Move((s * .044) + .008, .328, .166));
    }
    return m;
  }

  private static Mesh Cloak() {
    var m = Mesh.Of(Stand(), Unhatched());
    foreach (var s in _sides) m.Add(Foot(Tint).Turn(s * 16).Move(s * .066, .042, .108), Hull(Tint, .005, (s * .046, .060, .030), (s * .086, .060, .030), (s * .046, .060, .076), (s * .086, .060, .076), (s * .046, .100, .030), (s * .086, .100, .030), (s * .046, .100, .070), (s * .086, .100, .070)));
    return m;
  }

  private static Mesh Tooth() => Mesh.Of(Tube([(0, .016, 0), (.001, .060, 0), (.009, .108, 0), (.026, .152, 0)], [.021, .0185, .0125, .0015], Cream, 7), Lathe(7, Mud, .002, (.013, -.030), (.0145, .004), (.0185, .012, Gold), (.0200, .026)));

  private static Mesh Hatchling() {
    // One hour old, and already in a mood.
    var m = Mesh.Of(Stand(.20), Eggshell(.330, 0, .44, .045).Lift(.072));
    m.Add(Lathe(14, Tint, .005, (.100, .176), (.104, .216), (.094, .280), (.072, .330), (.052, .358)).Front(Cream, 30, .1, .33));
    foreach (var s in _sides) {
      m.Add(Foot(Tint, .95).Turn(s * 14).Move(s * .062, .042, .050), Hull(Tint, .004, (s * .044, .058, .000), (s * .082, .058, .000), (s * .044, .058, .036), (s * .082, .058, .036), (s * .044, .110, .000), (s * .082, .110, .000), (s * .044, .110, .036), (s * .082, .110, .036)));
      V3 hand = (s * .180, .240, .112);
      m.Add(Arm((s * .084, .286, .010), hand, .030), Tooth().Scale(s, 1, 1).Tip(34).Roll(s * -22).Move(hand));
    }
    // Half of the shell makes trousers, the other half a helmet.
    var head = Raptor(false, false).Add(Eggshell(.390, .56, 1, .040).Lift(-.216).Tip(-17).Move(0, .197, -.022));
    return m.Add(head.Tip(-9).Move(0, .350, .024));
  }

  // The large one -----------------------------------------------------------------------------------------------------------------------------

  private static Mesh RexHead(double open = 20) {
    // Origin where the neck ends, looking towards +Z.
    var m = Twin(Tint, .014, (.094, .030, -.080), (.104, .110, -.070), (.070, .160, -.050), (.100, .034, .050), (.092, .132, .050), (.072, .154, .030));
    m.Add(Twin(Tint, .012, (.088, .034, .020), (.078, .112, .030), (.074, .036, .170), (.056, .086, .170), (.050, .038, .202), (.040, .072, .200)));
    m.Add(Twin(Crimson.Shade, .004, (.068, .040, .010), (.062, .040, .176), (.062, .000, .010)));
    var jaw = Twin(Tint.Shade, .010, (.080, .010, -.010), (.070, -.032, .000), (.064, .008, .176), (.044, -.024, .170), (.040, .006, .204));
    jaw.Add(Twin(Coral, .006, (.040, .006, .02), (.034, .020, .130), (0, .024, .160), (0, .006, .168)));
    jaw.Add(Teeth((.064, .004, .040), (.055, .004, .172), 4, .030, down: false), Teeth((.026, .002, .192), (.026, .002, .192), 1, .028, down: false));
    m.Add(jaw.Tip(open).Move(0, .010, -.020), Teeth((.076, .040, .030), (.066, .040, .174), 5, .034), Teeth((.028, .042, .190), (.028, .042, .190), 1, .032));
    foreach (var s in _sides) {
      m.Add(Ball(.0220, Ink, 10, 7).Scale(.62, 1.4, .8).Turn(s * 34).Move(s * .0905, .110, .046), Ball(.0068, Snow.Edge, 5, 4).Move(s * .099, .121, .060), Ball(.008, Ink, 6, 4).Move(s * .030, .082, .192));
      // Brows that have never been contradicted.
      m.Add(Hull(Tint.Light, .005, (s * .066, .150, -.020), (s * .108, .144, -.020), (s * .060, .138, .070), (s * .100, .128, .064), (s * .070, .166, -.016), (s * .100, .162, -.016), (s * .064, .150, .064), (s * .094, .144, .056)));
    }
    return m;
  }

  private static Mesh Rex() {
    var m = Stand(.295);
    // Hips, chest and neck, each of them cut out of one block.
    m.Add(Twin(Tint, .010, (.106, .250, -.140), (.126, .360, -.170), (.080, .450, -.120), (.122, .250, .060), (.134, .390, .060), (.090, .490, .020)));
    m.Add(Twin(Tint, .010, (.110, .330, -.070), (.116, .360, .110), (.112, .500, .120), (.096, .560, -.040), (.086, .600, .080)));
    m.Add(Twin(Tint, .010, (.086, .530, -.040), (.080, .540, .096), (.074, .700, -.040), (.070, .700, .070)));
    m.Add(Twin(Cream, .010, (.076, .260, .080), (.084, .400, .130), (.070, .540, .124), (.050, .660, .086), (.060, .262, .030), (.040, .660, .030)));
    foreach (var (z, i) in ((double[])[.1010, .1190, .1305, .1310, .1275, .1180]).Select((z, i) => (z, i))) m.Add(Block(.150 - (Math.Abs(i - 2.5) * .014), .007, .010, Birch, .002).Tip(-6).Move(0, .310 + (i * .052), z));
    m.Soften();
    V3[] tail = [(0, .350, -.150), (.010, .285, -.225), (.050, .225, -.290), (.120, .180, -.320), (.195, .160, -.300), (.250, .160, -.250)];
    m.Add(Tail(tail, [.108, .086, .066, .048, .032, .012], Tint, Tint));
    // Feathers down the whole back. Nobody in the family has shown them for sixty million years, and nobody laughs now.
    foreach (var (y, z, w, tip) in ((double, double, double, double)[])[(.716, -.044, .092, 184), (.650, -.050, .100, 186), (.584, -.062, .106, 192), (.516, -.088, .110, 200), (.450, -.128, .106, 208), (.392, -.164, .098, 216)])
      for (var i = -1; i <= 1; i++) m.Add(Quill(w * .74, .104, i == 0 ? Gold : y is > .6 and < .7 or > .5 and < .55 or < .4 ? Tint.Light : Tint.Shade, .016).Tip(180 - (tip - 180) - 180).Roll(180 + (i * 15)).Move(i * w * .50, y, z - (i == 0 ? .008 : 0)));
    foreach (var s in _sides) {
      m.Add(Mesh.Of(Hull(Tint, .010, (s * .070, .220, -.100), (s * .160, .210, -.090), (s * .070, .380, -.090), (s * .150, .370, -.080), (s * .072, .190, .040), (s * .166, .184, .036), (s * .074, .350, .070), (s * .160, .340, .060), (s * .176, .280, -.020)),
        Hull(Tint, .008, (s * .090, .240, -.070), (s * .150, .240, -.070), (s * .092, .230, .010), (s * .150, .230, .010), (s * .100, .080, -.080), (s * .148, .080, -.080), (s * .100, .080, -.024), (s * .148, .080, -.024))).Soften());
      m.Add(Hull(Tint, .010, (s * .086, .042, -.080), (s * .164, .042, -.080), (s * .072, .042, .060), (s * .180, .042, .060), (s * .098, .100, -.070), (s * .152, .100, -.070), (s * .086, .068, .050), (s * .166, .068, .050)));
      for (var i = -1; i <= 1; i++) m.Add(Hull(Cream, .004, (-.014, 0, 0), (.014, 0, 0), (-.012, .024, 0), (.012, .024, 0), (0, 0, .048)).Turn(i * 14).Move(s * (.126 + (i * s * .036)), .042, .056));
      // Arms. Such as they are.
      V3 hand = (s * .102, .404, .206);
      m.Add(Tube([(s * .100, .470, .090), (s * .128, .424, .140), hand], [.030, .025, .021], Tint, 7), Ball(.024, Tint.Light, 8, 6).Move(hand), Quill(.034, .062, Gold, .010).Turn(90 - (s * 16)).Tip(200).Move(s * .128, .418, .132), Torus(.040, .012, Gold, 10, 5).Scale(.95, 1.2, 1.1).Move(s * .124, .118, -.050));
    }
    m.Add(Macuahuitl(.230).Scale(.66).Tip(8).Roll(8).Move(-.104, .408, .214), Chimalli().Scale(.47).Turn(8).Move(.108, .404, .227));
    for (var i = -3; i <= 3; i++) m.Add(Plate(Petal(.060, .200 - (Math.Abs(i) * .018), .62), .018, i % 2 == 0 ? Tint.Light : Math.Abs(i) == 1 ? Gold : Cream, .006).Roll(i * -23).Tip(-24).Move(i * .012, .842 - (Math.Abs(i) * .008), -.040));
    m.Add(Twin(Gold, .006, (.100, .816, -.050), (.100, .846, -.056), (.076, .856, .016), (.074, .878, -.004)), Hull(Mint, .003, (0, .888, -.002), (.018, .868, .006), (-.018, .868, .006), (0, .850, .010), (0, .868, .020)));
    return m.Add(RexHead().Soften().Move(0, .690, .026));
  }

  // Those who are carried -------------------------------------------------------------------------------------------------------------------

  /// <summary>Whoever sits, from the seat at the origin; the neck is .216 higher.</summary>
  private static Mesh Sitting() {
    var m = Lathe(12, Tint, .005, (.076, 0, Tint.Shade), (.086, .030, Tint), (.090, .110), (.077, .168), (.056, .206), (.050, .224)).Front(Cream, 32, .02, .17);
    m.Add(Spun(12, Gold.Shade, (.082, .122), (.092, .124, Gold.Edge), (.092, .130, Gold), (.084, .152, Mint), (.076, .168, Gold), (.064, .184, Gold.Edge), (.058, .190)).Open());
    foreach (var s in _sides) m.Add(Tube([(s * .035, .022, 0), (s * .092, .006, .046), (s * .100, -.082, .030)], [.040, .038, .026], Tint.Shade, 8), Foot(Tint, .66).Turn(s * 10).Move(s * .101, -.112, .038));
    return m;
  }

  private static Mesh Rider() {
    Paint skin = Sand, stripe = Clay;
    var m = LongStand(.195, .285);
    m.Add(Twin(skin, .013, (.050, .206, -.140), (.066, .276, -.136), (.034, .304, -.110), (.066, .190, .000), (.078, .256, .000), (.040, .300, .000), (.048, .214, .110), (.058, .276, .106), (.030, .306, .090)));
    m.Add(Tube([(0, .262, .070), (0, .300, .140), (0, .370, .172), (0, .424, .182)], [.056, .044, .036, .034], skin, 8).Smooth(false));
    m.Add(Tail([(0, .260, -.110), (.006, .264, -.164), (.022, .274, -.210), (.052, .290, -.240)], [.054, .038, .022, .010], skin, stripe));
    // The head, which has already seen the finish.
    m.Add(Twin(skin, .008, (.035, .404, .150), (.037, .456, .152), (.022, .476, .172), (.036, .406, .212), (.031, .456, .208)), Twin(skin, .006, (.031, .412, .200), (.027, .444, .204), (.020, .412, .286), (.015, .434, .286)), Twin(Cream, .005, (.027, .390, .172), (.029, .406, .168), (.016, .394, .266), (.018, .406, .274)));
    m.Add(Twin(Crimson.Shade, 0, (.024, .402, .180), (.024, .416, .180), (.016, .402, .268), (.016, .416, .268)), Teeth((.027, .414, .216), (.021, .414, .276), 4, .016), SideEyes((.0345, .442, .188), 74, 4, .60));
    foreach (var (a, h, paint) in ((double, double, Paint)[])[(0, .110, Tint), (24, .092, Gold), (-24, .092, Gold)]) m.Add(Quill(.040, h, paint, .011).Tip(-62).Turn(a * .8).Move(a * .0005, .468, .166));
    foreach (var s in _sides) {
      m.Add(Hull(stripe, 0, (s * .064, .212, -.104), (s * .074, .262, -.106), (s * .064, .214, -.082), (s * .076, .262, -.084), (s * .070, .234, -.094)), Hull(stripe, 0, (s * .060, .214, .062), (s * .072, .258, .060), (s * .058, .216, .082), (s * .068, .256, .080), (s * .070, .236, .072)));
      m.Add(Tube([(s * .040, .246, .092), (s * .060, .212, .118), (s * .050, .204, .160)], [.018, .014, .010], skin, 6), Quill(.030, .054, Tint.Light, .009).Turn(90).Tip(196).Move(s * .062, .212, .116));
      // One leg has already gone, the other one is on its way.
      var ahead = s > 0;
      V3 hip = (s * .058, .238, -.030), knee = ahead ? (s * .080, .168, .056) : (s * .080, .160, -.010), ankle = ahead ? (s * .078, .082, .012) : (s * .078, .104, -.112);
      m.Add(Tube([hip, knee], [.052, .034], skin, 7).Smooth(false), Ball(.034, skin, 7, 5).Move(knee), Tube([knee, ankle], [.030, .017], skin, 7).Smooth(false), Lathe(8, Gold, .002, (.022, -.007), (.022, .007)).Aim(knee - ankle).Move(V3.Lerp(ankle, knee, .16)));
      m.Add(Foot(skin, .82).Tip(ahead ? 0 : 26).Move(ankle with { Y = ahead ? .042 : .062 } + new V3(0, 0, ahead ? .020 : .016)));
      m.Add(Hull(skin, .003, (s * .066, ahead ? .056 : .074, ankle.Z - .016), (s * .090, ahead ? .056 : .074, ankle.Z - .016), (s * .066, ankle.Y + .010, ankle.Z - .014), (s * .090, ankle.Y + .010, ankle.Z - .014), (s * .066, ahead ? .056 : .074, ankle.Z + .014), (s * .090, ahead ? .056 : .074, ankle.Z + .014), (s * .066, ankle.Y + .010, ankle.Z + .014), (s * .090, ankle.Y + .010, ankle.Z + .014)));
      for (var i = 0; i < 4; i++) m.Add(Cone(.010, .026, Gold, 5).Tip(180).Move(s * .0850, .186, -.066 + (i * .032)));
    }
    m.Add(Twin(Tint, .008, (.090, .180, -.080), (.090, .180, .044), (.080, .278, -.080), (.080, .278, .044), (.038, .312, -.080), (.038, .312, .044)));
    m.Add(Sitting().Move(0, .306, -.022));
    V3 right = (-.166, .394, .066), left = (.080, .396, .080);
    m.Add(Arms(right, left, .029, .076, .460).Move(0, 0, -.004), Spear(.62, .30, Cream).Tip(13).Roll(6).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(3, left, (.050 + (s * .024), .372, .140), (s * .030, .408, .222)), [.0045], Mud, 4));
    return m.Add(Twin(Tint, .002, (.0350, .404, .222), (.0310, .452, .218), (.0320, .404, .234), (.0285, .450, .230)));
  }

  private static Mesh Knight() {
    // The hussars put wings on their armor. He came with his.
    Paint skin = Olive;
    var m = LongStand(.205, .305);
    m.Add(Twin(skin, .016, (.076, .128, -.176), (.090, .200, -.168), (.044, .262, -.140), (.098, .112, -.050), (.108, .200, -.060), (.052, .290, -.070), (.086, .100, .100), (.088, .160, .100), (.044, .226, .080)));
    m.Add(Tail([(0, .190, -.150), (.006, .158, -.214), (.044, .132, -.258), (.104, .128, -.270)], [.076, .052, .032, .016], skin, skin.Shade, false));
    // Somebody used to be behind him, once.
    foreach (var (x, y, z, way) in ((double, double, double, V3)[])[(.074, .140, -.272, (.2, 1, -.7)), (.104, .138, -.276, (.6, 1, -.5)), (.070, .120, -.270, (.1, .2, -1)), (.104, .118, -.274, (.7, .1, -.9))]) m.Add(Cone(.012, .066, Cream, 6).Aim(way).Move(x, y, z));
    // Cloth down to the ground, with a hem of gold.
    m.Add(Twin(Gold, .005, (.122, .058, -.106), (.122, .058, .070), (.119, .080, -.104), (.119, .080, .068)), Twin(Tint, .009, (.1200, .076, -.104), (.1200, .076, .068), (.1185, .206, -.104), (.112, .176, .068), (.060, .306, -.096), (.058, .254, .062)));
    foreach (var s in _sides) {
      for (var i = 0; i < 4; i++) m.Add(Hull(Cream, 0, (0, .018, 0), (.015, 0, 0), (-.015, 0, 0), (0, .006, .004)).Turn(s * 90).Move(s * .1180, .094, -.080 + (i * .042)));
      foreach (var (z, x) in ((double, double)[])[(-.138, .070), (.098, .068)]) {
        m.Add(Lathe(8, skin, .006, (.036, .042, skin.Shade), (.036, .062, skin), (.034, .100), (.044, .170)).Smooth(false).Move(s * x, 0, z));
        for (var i = -1; i <= 1; i++) m.Add(Ball(.0115, Cream, 6, 4).Move((s * x) + (i * .018), .052, z + .031 - (Math.Abs(i) * .005)));
      }
    }
    // The head, with room for exactly one thought.
    var head = Mesh.Of(Twin(skin, .009, (.036, .000, -.040), (.042, .052, -.040), (.024, .078, -.030), (.036, .000, .040), (.034, .046, .036), (.018, .064, .030), (.022, .004, .092), (.020, .028, .090)), Twin(Birch, .005, (.022, .000, .074), (.024, .026, .076), (.013, -.006, .112), (.014, .018, .114)));
    foreach (var s in _sides) head.Add(Eye((s * .0355, .040, .012), s * 68, 4, .66, -s), Ball(.0048, Ink, 6, 4).Move(s * .010, .018, .1125));
    m.Add(Tube([(0, .160, .080), (0, .150, .150), (0, .158, .200)], [.062, .046, .036], skin, 8).Smooth(false), head.Add(Twin(Tint, .004, (.0400, .050, -.030), (.030, .070, .026), (.018, .088, -.020), (.036, .046, .030))).Scale(1.30).Tip(-6).Move(0, .122, .214));
    // Two rows of plates, and all of them want to be seen.
    foreach (var s in _sides) {
      foreach (var (i, (z, y, h, roll)) in (((double, double, double, double)[])[(-.036, .262, .170, 47), (-.092, .272, .190, 40), (-.148, .238, .160, 42), (-.196, .196, .110, 46)]).Select((p, i) => (i, p))) {
        (double, double)[] leaf = [(-h * .16, 0), (h * .16, 0), (h * .36, h * .42), (h * .22, h * .80), (0, h), (-h * .22, h * .80), (-h * .36, h * .42)];
        m.Add(Mesh.Of(Plate(leaf, .018, i % 2 == 0 ? Tint : Tint.Light, .006), Plate([.. leaf.Select(p => (p.Item1 * .62, (p.Item2 * .62) + (h * .19)))], .0225, Gold, 0), Plate([.. leaf.Select(p => (p.Item1 * .44, (p.Item2 * .44) + (h * .28)))], .0250, i % 2 == 0 ? Tint.Light : Tint, 0)).Turn(s * 34).Roll(-s * roll).Move(s * .030, y, z));
      }
    }
    m.Add(Sitting().Move(0, .262, .040));
    V3 right = (-.162, .352, .130), left = (.094, .338, .140);
    m.Add(Arms(right with { Z = .094 }, left with { Z = .104 }, .030, .076, .414).Move(0, 0, .036), Lance().Tip(14).Roll(5).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(3, left, (.062 + (s * .020), .270, .180), (s * .046, .186, .192)), [.0045], Mud, 4));
    return m.Add(Torus(.050, .0095, Tint, 10, 5).Tip(82).Move(0, .154, .186));
  }

  private static Mesh Catapult() {
    // It takes three people to load the tail. Then they leave, quickly.
    Paint skin = Granite;
    var m = Twin(skin, .018, (.104, .072, -.170), (.140, .130, -.160), (.090, .200, -.150), (.128, .064, .000), (.162, .130, .000), (.104, .224, .000), (.100, .074, .150), (.128, .134, .150), (.080, .200, .146));
    foreach (var s in _sides) {
      foreach (var z in (double[])[-.120, .100]) {
        m.Add(Lathe(8, skin, .008, (.052, .000, skin.Shade), (.052, .026, skin), (.046, .070), (.052, .120)).Smooth(false).Move(s * .112, 0, z));
        for (var i = -1; i <= 1; i++) m.Add(Ball(.0145, Cream, 6, 4).Move((s * .112) + (i * .026), .013, z + .046 - (Math.Abs(i) * .008)));
      }
    }
    // Armor that has grown, painted by somebody with a ladder.
    m.Add(Twin(Tint, .012, (.126, .146, -.150), (.092, .206, -.144), (.034, .236, -.120), (.152, .142, .000), (.108, .232, .000), (.040, .258, .000), (.116, .146, .126), (.084, .206, .124), (.034, .232, .108)));
    foreach (var (z, n, w) in ((double, int, double)[])[(-.106, 4, .094), (-.034, 5, .112), (.038, 5, .110), (.100, 4, .088)]) {
      for (var i = 0; i < n; i++) {
        var x = ((i * 2.0 / (n - 1)) - 1) * w;
        m.Add(Hull(i % 2 == 0 ? Cream : Gold, .002, (-.022, -.012, -.022), (.022, -.012, -.022), (-.022, -.012, .022), (.022, -.012, .022), (0, .030, -.006)).Roll(-x * 420).Move(x, .256 - (Math.Abs(z) * .16) - (Math.Pow(Math.Abs(x) / .112, 2.2) * .062), z));
      }
    }
    foreach (var s in _sides) for (var i = 0; i < 4; i++) m.Add(Hull(Cream, .003, (s * .120, .118, -.022), (s * .120, .118, .022), (s * .120, .144, -.018), (s * .120, .144, .018), (s * .196, .122, -.012)).Move(s * (i is 0 or 3 ? -.014 : .008), 0, -.114 + (i * .070)));
    // A face that has seen a lot of stones go by.
    var head = Mesh.Of(Twin(skin, .011, (.064, .000, -.050), (.082, .050, -.040), (.056, .086, -.030), (.052, .000, .062), (.056, .046, .056), (.036, .072, .044), (.028, .000, .094), (.026, .030, .092)), Twin(Cream.Shade, .006, (.030, -.012, .060), (.034, .022, .066), (.018, -.016, .104), (.020, .016, .108)), Twin(Tint, .006, (.070, .062, -.040), (.044, .096, -.030), (.052, .064, .038), (.030, .084, .032)));
    head.Add(SideEyes((.0560, .036, .036), 56, 6, .84));
    foreach (var s in _sides) head.Add(Hull(skin.Shade, .003, (s * .034, .056, .050), (s * .068, .050, .020), (s * .036, .044, .064), (s * .070, .040, .034), (s * .040, .064, .040), (s * .066, .060, .016)), Lathe(6, Cream, 0, (.022, 0), (0, .066)).Aim((s * 1, .34, -.50)).Move(s * .068, .050, -.030), Ball(.0056, Ink, 6, 4).Move(s * .012, .008, .107));
    m.Add(Tube([(0, .150, .100), (0, .150, .186)], [.084, .068], skin, 9).Smooth(false), head.Move(0, .128, .200));
    // The arm of the machine: tied down behind, and offended.
    V3[] tail = Curve(3, (0, .150, -.120), (0, .180, -.196), (0, .290, -.232), (0, .410, -.194), (0, .500, -.140));
    double[] thick = [.078, .066, .058, .052, .047, .043, .040, .038, .036, .034, .033, .032, .031];
    var arm = Tube(tail, thick, skin, 8).Smooth(false);
    for (var i = 0; i < 12 * 8; i++) if (i / 8 % 3 == 2) arm.Polys[i].P = Tint;
    m.Add(arm);
    for (var i = 2; i < 11; i += 2) { var way = (tail[i + 1] - tail[i - 1]).Unit; m.Add(Hull(Cream, 0, (-.014, -.006, -.016), (.014, -.006, -.016), (-.014, -.006, .016), (.014, -.006, .016), (0, .028, 0)).Tip(-90 + (Math.Atan2(way.Y, -way.Z) * -180 / Math.PI) + 180).Move(tail[i] + (new V3(0, -way.Z, way.Y).Unit * -thick[i]))); }
    // The club, and on it a nest for the stone.
    foreach (var s in _sides) m.Add(Rock(.040, .034, .036, 14, 21, Granite.Shade, .005).Move(s * .042, .508, -.142));
    m.Add(Lathe(12, Oak, .005, (.040, 0), (.072, .030, Tint), (.076, .044, Oak), (.082, .064), (.066, .062, Oak.Shade), (.040, .040, Oak.Shade), (0, .034)).Tip(-26).Move(0, .520, -.146), Rock(.064, .060, .064, 22, 11, Stone, .006).Move(0, .592, -.180));
    m.Add(Tube((0, .462, -.196), (0, .066, -.250), .0060, Cream, 5), Lathe(8, Walnut, .003, (.020, 0), (.016, .060), (.022, .066), (.022, .080)).Move(0, .000, -.250));
    return m.Add(Flag(.34, .14, .09).Move(.084, .180, -.128)).Move(0, 0, -.004);
  }

  /// <summary>Somebody who was here before. The same face, only that it has stopped arguing.</summary>
  private static Mesh Skull(bool jaw = true) {
    var m = Mesh.Of(Ball(R, Cream, 12, 8).Scale(.92, .90, .98).Move(_center), Twin(Cream, .009, (.074, .070, .060), (.066, .136, .076), (.030, .166, .092), (.060, .068, .176), (.046, .110, .184), (.036, .072, .216), (.026, .102, .218)));
    if (jaw) m.Add(Twin(Cream.Shade, .008, (.070, .024, .030), (.056, -.002, .040), (.054, .034, .166), (.038, .008, .164), (.032, .036, .194)), Teeth((.050, .034, .096), (.040, .036, .176), 3, .022, down: false));
    m.Add(Teeth((.062, .070, .094), (.048, .072, .194), 4, .026));
    foreach (var s in _sides) m.Add(Pin(Ball(.034, Ink, 9, 6).Scale(1, 1.15, .4), s * 34, 16, R * .92), Pin(Ball(.026, Ink, 8, 5).Scale(1, 1.2, .4), s * 74, 0, R * .90), Ball(.012, Ink, 7, 5).Scale(.7, 1.3, .6).Move(s * .016, .092, .214));
    return m;
  }

  private static Mesh Femur(double length, double k = 1) {
    var m = Lathe(8, Cream, 0, (.020, -length / 2), (.0135, -length * .22), (.0135, length * .22), (.020, length / 2));
    foreach (var y in _sides) foreach (var x in _sides) m.Add(Ball(.023, Cream, 6, 4).Move(x * .016, y * length / 2, 0));
    return m.Scale(k);
  }

  private static Mesh Explorer() {
    // He has been looking for the past, and it has his nose.
    V3 right = (-.186, .240, .118), left = (.170, .306, .128);
    var m = Mesh.Of(Body(.94, tail: false), Arms(right, left, .032), Tail([(.030, .150, -.070), (.066, .110, -.140), (.120, .082, -.180), (.170, .090, -.170)], [.056, .040, .026, .010], Tint, Tint.Shade));
    m.Add(Staff(.58, .194).Tip(-6).Roll(6).Move(right), Ball(.024, Gold, 8, 6).Move(-.226, .618, .076), Skull().Scale(.50).Move(-_center * .50).Turn(-62).Move(left + new V3(.008, .084, .012)));
    // The bag, and the rest of the family.
    m.Add(Box(.176, .180, .100, Mud, .014).Move(0, .170, -.176), Box(.186, .048, .112, Mud.Light, .010).Move(0, .296, -.176), Block(.030, .070, .014, Brass, .003).Move(0, .288, -.233));
    m.Add(Lathe(10, Tint, .006, (.036, -.112, Cream), (.038, -.076, Tint), (.038, .076, Cream), (.036, .112)).Roll(90).Move(0, .380, -.188), Femur(.230).Roll(24).Move(-.062, .400, -.140), Femur(.190).Roll(-30).Move(.056, .390, -.146), Femur(.170).Roll(80).Move(.010, .240, -.242));
    foreach (var s in _sides) m.Add(Tube([(s * .064, .300, -.130), (s * .078, .356, -.030), (s * .090, .318, .072), (s * .096, .230, .094)], [.0105], Mud.Light, 5));
    return m.Lift(-.042);
  }

  // The fleet: whoever swims better than the others carries the others -----------------------------------------------------------------------------

  /// <summary>Whoever steers; the head of the tribe goes on top, .346 above the feet.</summary>
  private static Mesh Mate(V3 right, V3 left, double k = .64) => Lathe(12, Tint, .005, (.104, 0), (.112, .080), (.104, .180), (.092, .250), (.072, .304), (.054, .346)).Front(Cream, 32, .01, .30)
    .Add(Spun(12, Gold.Shade, (.099, .232), (.110, .234, Gold.Edge), (.110, .241, Gold), (.102, .262, Mint), (.092, .280, Gold), (.080, .298, Gold.Edge), (.072, .304)).Open(), Arms(right, left, .032, .088, .258)).Scale(k);

  private static readonly V3 _steer = (.104, .176, .118);

  private static Mesh Mast(double height, double r = .016) => Units.Mast(height, r);

  /// <summary>Square, with a sun of feathers on it.</summary>
  private static Mesh Sail(double w, double h, double belly, double sun = 1) {
    var m = Units.Sail(w, h, belly, Tint, (_, v) => v is < .16 or > .86);
    var rays = Lathe(9, Gold, .002, (.028 * sun, 0), (.022 * sun, .010)).Tip(90);
    for (var i = -2; i <= 2; i++) rays.Add(Quill(.046 * sun, .100 * sun, i % 2 == 0 ? Gold : Cream, i % 2 == 0 ? .0135 : .012).Move(0, .020 * sun, 0).Roll(i * -34));
    return m.Add(rays.Move(0, (h * .44) - (.012 * sun), .003).OnSail(w, h, belly));
  }

  /// <summary>An egg that isn't going to say anything yet.</summary>
  private static Mesh PlainEgg(double size, Paint? band = null) => Spun(9, Cream, [.. Enumerable.Range(0, 8).Select(i => new Ring(i is 0 or 7 ? 0 : Egg(i / 7.0) * size, i * size / 7, i == 3 ? band ?? Tint : Cream))]);

  /// <summary>Twigs around a hollow, laid by somebody without hands.</summary>
  private static Mesh Nest(double r, double h, int seed, int twigs = 60) {
    var m = Spun(14, Mud, (r * .70, 0), (r, h * .45, Mud), (r * .98, h * .80, Oak), (r * .84, h, Straw.Shade), (r * .70, h * .70, Straw), (0, h * .56)).Smooth(false).Whittle(h * .06, seed);
    var dice = new Dice(seed);
    for (var i = 0; i < twigs; i++) {
      var (a, t, l) = (dice.Range(0, 360), dice.Range(.10, 1.08), dice.Range(.22, .38) * r);
      m.Add(Hull(((Paint[])[Oak, Walnut, Birch, Mud.Light])[i % 4], 0, (-l, 0, 0), (l, 0, -.004), (0, .0065, .009), (0, -.0060, .008), (0, 0, -.004)).Tip(dice.Jitter(30)).Roll(dice.Jitter(18)).Move(0, Math.Min(t, 1) * h, r * (t < .45 ? .70 + (t * .667) : 1.00 - ((t - .45) * .16))).Turn(a));
    }
    return m;
  }

  private static Mesh Raft() {
    // The nest had to move, and nobody could agree on who carries it.
    var m = new Mesh();
    double[] lengths = [.43, .49, .46, .50, .42];
    for (var i = 0; i < 5; i++) m.Add(Lathe(8, Olive, .005, (.038, -lengths[i] / 2, Olive), (.041, -.08, Cream), (.041, -.066, Olive), (.041, .10, Cream), (.041, .114, Olive), (.038, lengths[i] / 2, Cream)).Tip(90).Move((i - 2) * .080, .008, 0));
    foreach (var z in (double[])[-.180, .180]) m.Add(Block(.40, .020, .030, Walnut, .005).Move(0, .050, z));
    m.Add(Nest(.170, .082, 4).Move(0, .040, .000), PlainEgg(.120).Tip(-14).Move(-.078, .078, -.012), PlainEgg(.112, Gold).Roll(12).Move(.082, .080, -.030), PlainEgg(.100).Roll(-16).Move(.092, .078, .058));
    m.Add(Mast(.54).Move(0, .060, -.125), Units.Yard(.34).Move(0, .570, -.113), Units.Yard(.30, .009).Move(0, .270, -.113), Sail(.31, .290, .050).Move(0, .274, -.104), Pennant(.12, .07).Move(.006, .600, -.125));
    m.Add(Mate((-.170, .210, .090), (.110, .200, .126), .76).Move(0, .068, .100));
    return m.Add(Mesh.Of(Peg(.011, .38, Birch, 0, 6).Lift(-.180), Plate([(-.016, 0), (.016, 0), (.032, -.050), (.022, -.108), (-.022, -.108), (-.032, -.050)], .016, Birch, .005).Lift(-.170)).Tip(-6).Roll(12).Move(-.1292, .2276, .1684));
  }

  /// <summary>A flipper from the shoulder at the origin outwards to +X.</summary>
  private static Mesh Flipper(double length, double width, Paint skin) => Slab([(0, -width * .30), (length * .45, -width * .50), (length * .90, -width * .22), (length, width * .14), (length * .80, width * .30), (length * .40, width * .50), (0, width * .36)], .020, skin, .006, bevelBottom: true).Lift(-.010);

  private static Mesh Scout() {
    // One doesn't have to reach the horizon to look over it.
    Paint skin = Slate, belly = Granite.Light;
    var m = Mesh.Of(Twin(skin, .015, (.074, .000, -.150), (.056, .086, -.140), (.104, .004, .020), (.078, .112, .010), (.030, .124, .000), (.076, .000, .150), (.056, .096, .140)), Twin(belly, .012, (.090, .010, .020), (.060, .004, -.150), (.060, .006, .160), (.050, -.052, .020), (.030, -.040, -.130), (.034, -.040, .130)));
    m.Add(Tube([(0, .046, -.110), (0, .036, -.210), (0, .044, -.300), (0, .064, -.350)], [.062, .040, .020, .004], skin, 8).Smooth(false));
    V3[] neck = Curve(3, (0, .050, .120), (0, .078, .206), (0, .160, .262), (0, .246, .262), (0, .292, .286));
    m.Add(Tube(neck, [.062, .056, .050, .044, .040, .037, .035, .034, .033, .033, .033, .034, .034], skin, 8).Smooth(false));
    var head = Mesh.Of(Twin(skin, .008, (.036, -.010, -.030), (.038, .034, -.030), (.022, .052, -.018), (.036, -.008, .034), (.030, .036, .030), (.022, -.006, .096), (.018, .018, .094)), Twin(belly, .005, (.030, -.024, -.016), (.032, -.012, -.016), (.018, -.022, .080), (.020, -.010, .088)), SideEyes((.0345, .020, .010), 72, 4, .64));
    m.Add(head.Add(Teeth((.029, -.006, .036), (.021, -.004, .088), 4, .014)).Tip(4).Move(0, .296, .290));
    for (var i = -1; i <= 1; i++) m.Add(Quill(.030, .070, i == 0 ? Gold : Tint.Light, .010).Tip(-56).Turn(i * 26).Move(i * .010, .340, .268));
    foreach (var s in _sides) m.Add(Flipper(.150, .080, skin).Turn(24).Roll(-14).Move(.086, .034, .090).Scale(s, 1, 1), Flipper(.120, .066, skin).Turn(30).Roll(-12).Move(.074, .030, -.120).Scale(s, 1, 1));
    // The deck is a saddle. He has asked for a cushion under it.
    m.Add(Twin(Tint, .008, (.098, .052, -.070), (.098, .052, .072), (.074, .122, -.070), (.074, .122, .072), (.030, .134, -.070), (.030, .134, .072)), Slab([.. Circle(1, 14).Select(p => (p.X * .078, p.Y * .096))], .018, Oak, .004).Lift(.128));
    for (var i = 0; i < 4; i++) foreach (var s in _sides) m.Add(Cone(.009, .024, Gold, 5).Tip(180).Move(s * .0965, .056, -.052 + (i * .036)));
    m.Add(Mast(.54).Move(0, .13, -.060), Mesh.Of(Plate([(.020, .010), (.290, .055), (.186, .225), (.020, .440)], .018, Tint, .006), Plate([(.040, .100), (.244, .104), (.212, .154), (.040, .154)], .026, Cream, .004), Plate([(.050, .188), (.160, .188), (.050, .300)], .026, Gold, .004)).Turn(60).Move(0, .176, -.060).Wind(_ => .18), Tube((0, .188, -.060), (.152, .230, -.318), .009, Walnut, 6), Pennant(.15, .07).Turn(35).Move(0, .674, -.060));
    return m.Add(Mate(_steer with { X = -.104 }, _steer, .60).Move(0, .136, .010));
  }

  private static Mesh Rammer() {
    // Nobody had to explain to him what the front end is for.
    Paint skin = Slate, belly = Cream;
    var m = Mesh.Of(Twin(skin, .016, (.070, .000, -.180), (.052, .096, -.170), (.112, .000, .000), (.086, .122, .000), (.032, .140, .010), (.082, .000, .160), (.062, .110, .150), (.040, .010, .260), (.032, .080, .244)), Twin(belly, .012, (.096, .006, .000), (.060, .002, -.170), (.070, .004, .160), (.050, -.054, .000), (.030, -.036, -.150), (.036, -.036, .150), (.030, .006, .250)));
    m.Add(Tube([(0, .046, -.150), (0, .042, -.250), (0, .060, -.330)], [.070, .042, .020], skin, 8).Smooth(false), Plate([(-.010, .040), (.034, -.034), (.110, -.062), (.060, -.030), (.030, .020), (.116, .150), (.060, .120), (.026, .080)], .022, skin.Shade, .006).Turn(90).Move(0, .010, -.310));
    // The beak, with a shoe of bronze.
    m.Add(Twin(skin, .008, (.036, .034, .230), (.030, .070, .226), (.017, .034, .380), (.013, .054, .376)), Twin(belly, .006, (.032, .012, .220), (.034, .030, .226), (.014, .014, .370), (.016, .030, .376)), Lathe(8, Brass, .003, (.026, 0), (.024, .034), (.015, .070), (0, .108)).Smooth(false).Tip(90).Move(0, .035, .362), Teeth((.031, .036, .252), (.019, .036, .356), 6, .018));
    m.Add(SideEyes((.0565, .070, .196), 69, 6, 1.0));
    foreach (var s in _sides) {
      m.Add(Flipper(.150, .090, skin).Turn(26).Roll(-18).Move(.094, .030, .110).Scale(s, 1, 1));
      for (var i = 0; i < 3; i++) {
        var z = -.146 + (i * .086);
        m.Add(Tube((s * .080, .134, z + .030), (s * .256, -.022, z - .006), .0075, Birch, 5), Block(.056, .010, .032, Birch, .003).Roll(s * -40).Move(s * .272, -.034, z - .010), Lathe(9, i % 2 == 0 ? Gold : Tint, .004, (.034, 0), (.030, .014)).Roll(s * -90).Move(s * .106, .110, z + .036));
      }
    }
    // Deck, tied on with a lot of rope.
    m.Add(Twin(Tint, .009, (.110, .050, -.160), (.110, .050, .150), (.088, .126, -.160), (.088, .126, .150), (.030, .148, -.160), (.030, .148, .150)), Slab([.. Circle(1, 16).Select(p => (p.X * .092, p.Y * .180))], .018, Oak, .004).Move(0, .140, -.010));
    m.Add(Mast(.50, .018).Move(0, .15, -.100), Units.Yard(.38).Move(0, .604, -.086), Sail(.36, .300, .070).Move(0, .302, -.078), Pennant(.17, .08).Move(.006, .660, -.100));
    return m.Add(Mate(_steer with { X = -.104 }, _steer, .62).Move(0, .154, .110));
  }

  private static Mesh Bomber() {
    // The island has been smoking all morning, and now it has turned its head.
    Paint skin = Olive.Light, shell = Mud;
    var m = Mesh.Of(Lathe(16, shell, .008, (.186, .012, Cream.Shade), (.214, .040, shell), (.206, .076), (.170, .118), (.110, .146), (0, .160)).Scale(1, 1, 1.22));
    // Plates that somebody has colored in, one winter after the other.
    foreach (var (n, r, y, tilt, w) in ((int, double, double, double, double)[])[(11, .176, .098, 48, .082), (6, .098, .140, 18, .088)]) {
      for (var i = 0; i < n; i++) {
        var (sin, cos) = Math.SinCos((i + .5) * Math.Tau / n);
        m.Add(Lathe(6, Tint, .004, (w * .56, 0, Tint), (w * .48, .012, Tint.Light), (w * .24, .013, Tint)).Smooth(false).Aim((sin * Math.Sin(tilt * Math.PI / 180), Math.Cos(tilt * Math.PI / 180), cos * Math.Sin(tilt * Math.PI / 180))).Move(sin * r, y, cos * r * 1.22));
      }
    }
    m.Add(Tube([(0, .040, .200), (0, .056, .290)], [.058, .050], skin, 9).Smooth(false), Twin(skin, .011, (.048, .022, .264), (.056, .080, .270), (.032, .110, .284), (.050, .022, .334), (.046, .078, .330), (.018, .020, .380), (.016, .056, .374)), Twin(Cream, .005, (.038, .010, .284), (.042, .026, .284), (.014, .010, .372), (.016, .026, .382)), SideEyes((.0500, .072, .316), 62, 8, .80));
    foreach (var s in _sides) m.Add(Hull(skin.Shade, .003, (s * .030, .100, .294), (s * .056, .090, .294), (s * .030, .092, .340), (s * .052, .082, .334), (s * .034, .108, .298), (s * .052, .100, .298)), Flipper(.170, .110, skin).Turn(28).Roll(-10).Move(.150, .030, .160).Scale(s, 1, 1), Flipper(.110, .080, skin).Turn(36).Roll(-10).Move(.130, .028, -.200).Scale(s, 1, 1));
    m.Add(Cone(.030, .080, skin, 6).Tip(-100).Move(0, .036, -.246));
    // The volcano, which has been taught to aim.
    m.Add(Lathe(11, Basalt, .003, (.112, -.050, Basalt.Shade), (.104, .010, Basalt), (.074, .090), (.054, .152), (.050, .160, Basalt.Edge), (.038, .160, GlowLava), (.030, .136, GlowLava), (0, .134)).Smooth(false).Whittle(.004, 6).Tip(30).Move(0, .160, .074));
    foreach (var (a, h) in ((double, double)[])[(20, .070), (110, .050), (200, .062), (300, .056)]) m.Add(Hull(GlowLava, 0, (-.010, .158, .048), (.010, .158, .048), (0, .162, .036), (-.012, .150 - (h * .6), .064 + (h * .20)), (.010, .150 - h, .066 + (h * .30))).Turn(a).Tip(30).Move(0, .160, .074));
    m.Add(Rock(.036, .036, .036, 14, 9, GlowFire, .003).Tip(30).Move(0, .312, .162));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.100, .160, -.060), (-.050, .172, -.080), (-.084, .160, -.122), (-.078, .204, -.088)]) m.Add(Rock(.027, .026, .027, 12, (int)(x * 1000), Basalt, .002).Move(x, y, z));
    m.Add(Mast(.55, .017).Move(0, .05, -.244), Units.Yard(.34).Move(0, .572, -.231), Sail(.32, .250, .036, .9).Move(0, .320, -.224), Pennant(.15, .075).Move(.006, .618, -.244));
    return m.Add(Mate(_steer with { X = -.104 }, _steer, .62).Move(.086, .140, -.056));
  }

  /// <summary>A step of a pyramid, with a painted border.</summary>
  private static Mesh Step(double w, double d, double h, Paint stone) => Mesh.Of(Box(w, h, d, stone, .006, w * .94, d * .94), Box(w * .965, h * .20, d * .965, Tint, .003).Lift((h * .80) - .002));

  private static Mesh Juggernaut() {
    // Forty tons, a temple, two sails. He has only been told about the temple.
    Paint skin = Stone.Light, belly = Granite.Light;
    var m = Mesh.Of(Twin(skin, .022, (.130, .000, -.330), (.100, .110, -.310), (.190, .000, -.100), (.160, .160, -.120), (.080, .188, -.100), (.186, .000, .120), (.150, .156, .120), (.074, .180, .120), (.110, .010, .290), (.080, .120, .270)), Twin(belly, .014, (.166, .004, -.100), (.110, .004, -.310), (.166, .004, .120), (.090, .010, .286), (.100, -.056, -.080), (.100, -.056, .110), (.050, -.040, -.280), (.050, -.040, .250)));
    m.Add(Tail([(0, .056, -.270), (.020, .052, -.370), (.070, .060, -.440), (.140, .078, -.470)], [.092, .056, .030, .010], skin, skin.Shade, false));
    V3[] neck = Curve(3, (0, .070, .220), (0, .120, .330), (0, .250, .390), (0, .390, .400), (0, .470, .440));
    m.Add(Tube(neck, [.092, .084, .076, .069, .063, .058, .054, .051, .048, .046, .044, .043, .042], skin, 9).Smooth(false));
    var head = Mesh.Of(Twin(skin, .010, (.042, -.014, -.036), (.044, .040, -.036), (.026, .064, -.020), (.044, -.012, .036), (.036, .044, .034), (.034, -.010, .104), (.028, .022, .100)), Twin(belly, .006, (.036, -.030, -.020), (.038, -.014, -.020), (.028, -.028, .092), (.030, -.012, .098)), SideEyes((.0405, .024, .014), 70, 4, .74));
    foreach (var s in _sides) head.Add(Ball(.0058, Ink, 6, 4).Move(s * .012, .018, .104), Lathe(8, Gold, .002, (.018, 0), (.014, .010)).Aim((s, .2, -.2)).Move(s * .043, .006, -.022));
    for (var i = -2; i <= 2; i++) head.Add(Quill(.040, .108 - (Math.Abs(i) * .010), i % 2 == 0 ? Tint : Gold, .012).Tip(-30).Roll(i * -24).Move(i * .008, .052, -.022));
    m.Add(head.Tip(8).Move(0, .478, .448), Torus(.0600, .011, Gold, 12, 5).Aim(neck[6] - neck[4]).Move(neck[5]), Torus(.0555, .010, Tint, 12, 5).Aim(neck[7] - neck[5]).Move(neck[6]));
    foreach (var s in _sides) m.Add(Flipper(.150, .110, skin).Turn(20).Roll(-22).Move(.160, .024, .160).Scale(s, 1, 1), Flipper(.140, .110, skin).Turn(28).Roll(-22).Move(.150, .024, -.200).Scale(s, 1, 1));
    // Cloth, so that the stone doesn't rub.
    m.Add(Twin(Tint, .010, (.196, .046, -.206), (.196, .046, .126), (.166, .164, -.206), (.166, .164, .126), (.076, .200, -.200), (.076, .198, .124)));
    for (var i = 0; i < 7; i++) foreach (var s in _sides) m.Add(Hull(Gold, 0, (0, 0, 0), (-.017, .024, 0), (.017, .024, 0), (0, .030, .005)).Turn(s * 90).Move(s * .1960, .050, -.180 + (i * .046)));
    m.Add(Step(.300, .290, .058, Sand).Move(0, .184, -.040), Step(.230, .220, .056, Adobe).Move(0, .242, -.040), Step(.166, .156, .054, Sand).Move(0, .298, -.040));
    var stairs = Twin(Cream, .003, (.036, .184, .136), (.036, .352, .036), (.036, .184, .040));
    for (var i = 0; i < 6; i++) stairs.Add(Block(.066, .012, .018, Granite, .002).Move(0, .200 + (i * .026), .128 - (i * .0155)));
    m.Add(stairs);
    foreach (var s in _sides) stairs.Add(Block(.026, .034, .010, GlowWindow, 0).Move(s * .102, .212, .1015), Block(.036, .046, .008, Mud, 0).Move(s * .102, .212, .1005));
    m.Add(Mate(_steer with { X = -.104 }, _steer, .84).Move(0, .350, -.050));
    // Two sails of feathers. Whose they were is a legend of its own.
    foreach (var s in _sides) {
      m.Add(Tube([(s * .110, .170, -.215), (s * .128, .330, -.220)], [.018, .015], Walnut, 7), Ball(.030, Gold, 9, 6).Move(s * .130, .350, -.214));
      for (var i = 0; i < 5; i++) m.Add(Plate(Petal(.104, .330 - (Math.Abs(i - 1.6) * .024), .62), .016, i % 2 == 0 ? Tint : Tint.Light, .006).Add(Plate(Petal(.052, .100, .5), .0205, Gold, .002).Lift(.190 - (Math.Abs(i - 1.6) * .020))).Roll(s * -(2 + (i * 25))).Move(s * .130, .350, -.222 - (i * .0045)).Wind(p => Math.Clamp((p.Y - .35) * .6, 0, .3)));
    }
    return m;
  }

  private static Mesh Dinghy() {
    // Out of the egg, into the next one.
    var m = Mesh.Of(Eggshell(.440, 0, .42, .030, lining: Tint).Scale(1.02, .66, 1.22).Lift(-.050), Unhatched().Scale(.62).Move(0, -.016, -.016));
    foreach (var s in _sides) {
      V3 hand = (s * .158, .176, .076);
      m.Add(Tube([(s * .090, .176, .020), (s * .132, .184, .046), hand], [.024, .022, .020], Tint, 7), Ball(.023, Tint.Light, 8, 6).Move(hand), Mesh.Of(Femur(.280, .62).Lift(-.040), Quill(.060, .120, Tint.Light).Roll(180).Lift(-.100)).Aim((-s * .70, .66, -.14)).Move(hand));
    }
    return m;
  }

  private static Mesh Pirate() {
    // He was the terror of the seas. He still is, only lighter.
    var m = Units.Boat(.54, .104, .084, Ink, Tint, .06, .05);
    for (var i = 0; i < 6; i++) {
      var (z, k) = (-.190 + (i * .072), 1 - (Math.Pow((i - 2.4) / 3.2, 2) * .34));
      foreach (var s in _sides) m.Add(Tube(Curve(2, (0, -.060, z), (s * .118 * k, .000, z), (s * .138 * k, .130, z - .008), (s * .086 * k, .240, z - .020)), [.017, .016, .015, .014, .013, .010, .003], Cream, 5));
    }
    // Bone by bone, and the wire that keeps them in line.
    V3[] spine = Curve(3, (0, .060, .230), (0, .100, .300), (0, .180, .326), (0, .250, .330)), rump = Curve(3, (0, .070, -.250), (0, .120, -.330), (0, .220, -.350), (0, .300, -.310));
    m.Add(Tube(spine, [.0065], Walnut, 5), Tube(rump, [.0065], Walnut, 5));
    foreach (var (at, i) in spine.Select((p, i) => (p, i))) m.Add(Hull(i % 2 == 0 ? Cream : Cream.Shade, 0, (-.026, -.010, -.016), (.026, -.010, -.016), (-.026, .010, -.016), (.026, .010, -.016), (-.020, 0, .020), (.020, 0, .020), (0, 0, -.036)).Tip(-70 + (Math.Min(i, 5) * 12)).Move(at));
    foreach (var (at, i) in rump.Select((p, i) => (p, i))) m.Add(Hull(i % 2 == 0 ? Cream : Cream.Shade, 0, (-.021 + (i * .0016), -.009, 0), (.021 - (i * .0016), -.009, 0), (-.018 + (i * .0014), .009, 0), (.018 - (i * .0014), .009, 0), (0, 0, .020), (0, 0, -.020)).Tip(40 - (i * 12)).Move(at));
    m.Add(Skull().Scale(.62).Tip(8).Move(0, .214, .322));
    m.Add(Mast(.58, .017).Move(0, .08, -.110), Units.Yard(.38).Move(0, .612, -.096), Units.Sail(.36, .310, .070, Ink).Move(0, .298, -.090), Pennant(.17, .085).Move(.006, .670, -.110));
    // Signed, with the whole hand.
    for (var i = -1; i <= 1; i++) m.Add(Plate([(-.012, -.074), (.010, -.040), (.017, .030), (.010, .082), (-.004, .040), (-.010, -.020)], .014, Tint, .004).Roll(-16).Move((i * .058) + .006, .176 - (Math.Abs(i) * .010), 0).OnSail(.36, .310, .070).Move(0, .298, -.090));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .302, -.068), (x + .034, .302, -.068), (x, .236, -.074), (x - .03, .307, -.082), (x + .03, .307, -.082)));
    return m.Add(Unhatched(Ink.Light).Scale(.50).Move(0, .056, .070));
  }

  // At home ----------------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    var m = new Mesh();
    foreach (var (r, y, h, stone) in ((double, double, double, Paint)[])[(.2245, 0, .064, Adobe), (.180, .064, .060, Sand), (.134, .124, .058, Adobe)])
      m.Add(Lathe(8, stone, .004, (r, y, stone), (r * .955, y + (h * .72), Tint), (r * .945, y + h, stone.Light)).Smooth(false));
    for (var i = 0; i < 8; i++) if (i != 1) foreach (var (r, y) in ((double, double)[])[(.2060, .020), (.1625, .083)]) m.Add(Plate([(-.030, 0), (.030, 0), (.030, .008), (.018, .008), (.018, .016), (.006, .016), (.006, .024), (-.006, .024), (-.006, .016), (-.018, .016), (-.018, .008), (-.030, .008)], .012, Cream, 0).Tip(-6).Move(0, y, r).Turn(i * 45));
    // The door is somebody's uncle. He was always very open.
    var front = Skull(false).Scale(.86).Tip(-7).Move(0, .018, .102);
    front.Add(Twin(Cream.Shade, .006, (.062, 0, .150), (.060, .018, .150), (.045, 0, .268), (.043, .016, .268), (.024, 0, .294), (.022, .018, .292)), Teeth((.054, .016, .190), (.041, .015, .256), 3, .022, down: false), Teeth((.018, .017, .293), (.018, .017, .293), 1, .020, down: false));
    front.Add(Twin(Mud.Shade, 0, (.052, .000, .206), (.052, .084, .206), (.052, .000, .190), (.052, .084, .190)), Twin(GlowWindow, 0, (.042, .018, .2085), (.042, .080, .2085), (.042, .018, .195), (.042, .080, .195)));
    m.Add(front.Turn(45));
    // The temple, and what is worshipped in it, on top of it, where everybody can count them.
    m.Add(Lathe(8, Cream, .004, (.092, .182, Cream), (.090, .262)).Smooth(false), Spun(8, Mud.Shade, (.080, .258), (.050, .338)).Smooth(false));
    foreach (var a in (double[])[0, 90]) m.Add(Mesh.Of(Block(.046, .060, .010, Mud, .002), Block(.030, .046, .016, GlowWindow, 0)).Move(0, .222, .086).Turn(a));
    for (var row = 0; row < 2; row++) for (var i = 0; i < 16; i++) m.Add(Quill(.060 - (row * .010), .100, ((i + row) % 4) switch { 0 => Tint.Light, 1 or 3 => Tint, _ => row == 0 ? Gold : Tint.Light }, .011).Tip(122 + (row * 4)).Move(0, .316 + (row * .034), .052 - (row * .020)).Turn((i + (row * .5)) * 22.5));
    m.Add(Nest(.062, .044, 5, 16).Lift(.336), PlainEgg(.092).Move(.000, .356, -.020), PlainEgg(.084, Gold).Roll(12).Move(-.028, .356, .016), PlainEgg(.080).Roll(-14).Move(.028, .356, .014));
    return m;
  }

  public override Mesh House() {
    var m = Mesh.Of(Nest(.106, .034, 3, 14), Eggshell(.236, 0, 1, sides: 14).Lift(.010), Cities.Arch(.042, .074, Mud.Shade, Gold).Move(0, .022, .087), Lathe(8, Gold, .002, (.023, 0), (.023, .010)).Tip(90).Turn(90).Move(.086, .096, 0), Lathe(8, GlowWindow, 0, (.015, 0), (.015, .013)).Tip(90).Turn(90).Move(.086, .096, 0));
    for (var row = 0; row < 2; row++) for (var i = 0; i < 10; i++) m.Add(Quill(.070 - (row * .014), .092 - (row * .012), (i + row) % 2 == 0 ? Tint : row == 0 ? Tint.Light : Gold, .010).Tip(132 + (row * 5)).Move(0, .236 + (row * .030), .040 - (row * .024)).Turn((i + (row * .5)) * 36));
    return m.Add(Ball(.026, Gold, 8, 5).Lift(.272));
  }
}
