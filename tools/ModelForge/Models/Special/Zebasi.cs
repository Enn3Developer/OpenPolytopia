using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Bestiary;
using static ModelForge.Models.Special.Handiwork;

namespace ModelForge.Models.Special;

/// <summary>
/// In the great drought all the animals met at the last waterhole and swore not to eat each other. That was a while ago, but the council still
/// meets. Everybody wears beads, and a cloth with zigzags in the color of the player.
/// </summary>
public sealed class Zebasi() : Edition("zebasi") {
  private static readonly V3 _neck = (0, .386, 0);

  public override Mesh Head() => Zebra();

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), _neck);
    yield return new Figure("archer", Archer());
    yield return new Figure("defender", Defender());
    yield return new Figure("swordsman", Swordsman());
    yield return new Figure("mind_bender", MindBender());
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Hyena());
    yield return new Figure("giant", Elephant());
    yield return new Figure("rider", Rider());
    yield return new Figure("knight", Knight(), (0, .526, -.045), .92);
    yield return new Figure("catapult", Giraffe());
    yield return new Figure("raft", Raft(), (0, .334, .040), .78);
    yield return new Figure("scout", Scout(), (0, .286, .030), .64);
    yield return new Figure("rammer", Rammer(), (0, .334, .060), .66);
    yield return new Figure("bomber", Bomber(), (.070, .372, -.110), .68);
    yield return new Figure("juggernaut", Juggernaut(), (0, .646, -.090), .84);
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer());
  }

  // Faces ----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>A strip of cloth around the forehead, with beads on it: between two heights in degrees, on a skull of some size.</summary>
  private static Mesh Headband(double low = 22, double high = 40, double r = R, double tilt = 21, double sx = 1, double sz = 1) {
    Ring On(double e, double gap, Paint paint) => new((r + gap) * Math.Cos(e * Math.PI / 180), (r + gap) * Math.Sin(e * Math.PI / 180), paint);
    var middle = (low + high) / 2;
    return Spun(16, Tint, On(low, -.006, Tint.Edge), On(low + 1, .006, Tint.Edge), On(low + 3, .0085, Tint), On(high - 3, .0085, Tint.Edge), On(high - 1, .006, Tint.Edge), On(high, -.006, Tint)).Open()
      .Add(Studs(Around(11, (r + .0080) * Math.Cos(middle * Math.PI / 180), (r + .0080) * Math.Sin(middle * Math.PI / 180), .5), .0125, Gold, Cream)).Scale(sx, 1, sz).Tip(-tilt).Move(_center);
  }

  /// <summary>Beads with corners, for wherever there are many of them.</summary>
  private static Mesh Studs(IEnumerable<V3> at, double r, params Paint[] paints) {
    var m = new Mesh();
    foreach (var (p, i) in at.Select((p, i) => (p, i))) m.Add(Hull(paints[i % paints.Length], 0, (r, 0, 0), (-r, 0, 0), (0, r, 0), (0, -r, 0), (0, 0, r), (0, 0, -r)).Turn(Math.Atan2(p.X, p.Z) * 180 / Math.PI).Move(p));
    return m;
  }

  /// <summary>Whether it's black with white stripes or white with black ones was the first question on the agenda. It still is.</summary>
  private static Mesh Zebra(int sides = 16) {
    var m = Ball(R, Cream.Light, sides, 10).Scale(.94, .98, 1).Move(_center);
    V3 nose = new V3(0, -.34, 1).Unit;
    double Far(V3 p) => (Math.Acos(Math.Clamp((p - _center).Unit.Dot(nose), -1, 1)) * 180 / Math.PI) + (Math.Abs(p.X) * 170);
    double Ring(V3 p, double at, double half) => (half - Math.Abs(Far(p) - at)) / 10;
    m.Stencil(p => Math.Max(new[] { (80.0, 5.5), (104, 6.5), (129, 7), (155, 7) }.Max(b => Ring(p, b.Item1, b.Item2)), Math.Abs(p.X) > .045 ? Ring(p, 63, 4.2 * Math.Clamp((.124 - p.Y) / .040, -.1, 1)) : -1), _ => Ink);
    // One between the eyes, for concentration.
    m.Stencil(p => p.Z < .03 || p.Y < .150 ? -1 : .004 + ((p.Y - .150) * .16) - Math.Abs(p.X), _ => Ink);
    m.Add(Eyes(32, 12, 1.10, R * .985));
    // A long face, with good reason.
    m.Add(Twin(Cream.Light, .012, (.062, .044, .060), (.058, .116, .070), (.026, .148, .092), (.050, .026, .166), (.044, .086, .172), (.020, .102, .174)).Stencil(p => .0060 - Math.Abs(p.Z - .124 - (Math.Abs(p.X) * .30)), paint => paint.Step == 3 ? Ink.Light : Ink));
    m.Add(Twin(Ink.Light, .011, (.051, .018, .162), (.046, .090, .166), (.020, .104, .170), (.046, .020, .222), (.038, .070, .232), (.016, .044, .242)));
    m.Add(Tube([(-.037, .035, .2235), (0, .026, .2290), (.037, .035, .2235)], [.0034], Ink.Shade, 4));
    foreach (var s in _sides) {
      m.Add(Ball(.0095, Ink.Shade, 6, 4).Scale(1, 1.2, .6).Move(s * .021, .070, .2345));
      m.Add(Hull(Cream.Light, .006, (s * .042, .218, -.010), (s * .094, .200, -.010), (s * .044, .218, -.040), (s * .092, .200, -.040), (s * .056, .284, -.020), (s * .108, .270, -.020), (s * .092, .326, -.026)).Stencil(p => p.Y - .296, paint => paint.Step == 3 ? Ink.Light : Ink), Hull(Rose, .002, (s * .058, .228, -.002), (s * .084, .218, -.002), (s * .066, .270, -.009), (s * .094, .264, -.009), (s * .084, .288, -.013), (s * .074, .240, -.020)));
    }
    // The mane stands up by itself, out of principle.
    for (var i = 0; i < 9; i++) m.Add(Plate([(-.020, -.02), (.020, -.02), (.023, .046 - (Math.Abs(i - 3) * .002)), (-.023, .046 - (Math.Abs(i - 3) * .002))], .030, i % 2 == 0 ? Ink : Cream, .003).Turn(90).Move(0, R * .97, 0).Tip(38 - (i * 18)).Move(_center));
    return m.Add(Headband(20, 47, R, 22, .95));
  }

  /// <summary>Somebody has to look out. It's always him.</summary>
  private static Mesh Meerkat(int sides = 16) {
    var m = Ball(R * .86, Sand, sides, sides * 2 / 3).Scale(.96, 1, .96).Move(_center);
    m.Stencil(p => p.Z < .02 ? -1 : Oval(Math.Abs(p.X) - .047, p.Y - .134, .036, .030, -24), _ => Walnut);
    m.Stencil(p => p.Z < .02 ? -1 : Oval(p.X, p.Y - .070, .072, .044), _ => Cream);
    foreach (var s in _sides) {
      m.Add(Pin(Ball(.0200, Ink.Shade, 9, 6).Scale(1, 1.35, .5), s * 23, 7, R * .85), Pin(Ball(.0068, Snow.Edge, 5, 4), (s * 23) + 4, 14, (R * .85) + .0095));
      m.Add(Lathe(8, Walnut, .003, (.026, 0), (.030, .008), (.020, .014)).Smooth(false).Tip(90).Scale(1, 1.15, 1).Turn(s * 62).Move(s * .102, .136, -.012));
    }
    m.Add(Twin(Cream, .008, (.040, .060, .080), (.036, .104, .080), (.022, .066, .142), (.018, .092, .144), (.008, .100, .100)), Pin(Ball(.0130, Ink, 8, 5).Scale(1.25, .9, .8), 0, 0, 0).Move(0, -.034, .148));
    m.Add(Tube([(-.020, .066, .132), (0, .058, .144), (.020, .066, .132)], [.0025], Walnut, 4));
    // Three hairs, all of them on duty.
    for (var i = -1; i <= 1; i++) m.Add(Hull(Clay, 0, (-.007, 0, -.006), (.007, 0, -.006), (0, 0, .007), (i * .012, .040, -.012)).Move(i * .012, .232, -.004));
    return m.Add(Headband(26, 46, R * .86, 20, .97, .97));
  }

  // Beads and cloth --------------------------------------------------------------------------------------------------------------------------

  /// <summary>As flat as a plate and as heavy as a reputation.</summary>
  private static Mesh Collar(double r = .128, double y = .352, double tall = .034) => Spun(18, Gold.Shade, (r * .60, y - .006), (r * .97, y - .008), (r, y - .002, Gold.Edge), (r * .985, y + (tall * .10), Cream), (r * .86, y + (tall * .38), Tint), (r * .74, y + (tall * .62), Gold), (r * .62, y + (tall * .84), Ink), (r * .54, y + tall, Ink), (r * .34, y + (tall * .9))).Open();

  /// <summary>A cloth over one shoulder, a zigzag above the hem, beads for a belt. What it doesn't cover is <paramref name="fur"/>.</summary>
  private static Mesh Body(Paint fur, double wide = 1, bool stripes = false, bool collar = true, Paint? feet = null) {
    var m = Lathe(14, Tint, .006, (.118, .068, Tint.Shade), (.128, .086, Tint), (.119, .140), (.105, .204), (.107, .236), (.116, .300), (.088, .362), (.054, .392));
    double Bare(V3 p) => p.Y < .215 ? -1 : (p.Y - (p.X * 1.0)) - .335;
    m.Stencil(Bare, _ => fur);
    if (stripes) m.Stencil(p => Bare(p) <= .002 ? -1 : .010 - Math.Abs((((p.Y + (Math.Abs(p.X) * .5)) * 1000 % 42) / 1000) - .021), paint => paint.Ramp == fur.Ramp ? Ink : paint);
    m.Border(a => .112 + Saw(a, 14, .028), .0135, Cream);
    m.Add(Spun(14, Gold.Shade, (.103, .202), (.1135, .205, Gold.Edge), (.1135, .211, Gold), (.1135, .223, Ink), (.1135, .229, Gold.Edge), (.106, .234)).Open());
    m.Scale(wide, 1, wide);
    foreach (var s in _sides) m.Add(feet is { } paw ? Paw(paw).Turn(s * 12).Move(s * .058, .042, .082 * wide) : Hoof().Turn(s * 10).Move(s * .058, .042, .078 * wide));
    return collar ? m.Add(Collar(.124 * wide)) : m;
  }

  private static Mesh Hoof() => Twin(Ink, .006, (.030, 0, -.036), (.034, 0, .040), (.022, .046, -.034), (.024, .040, .018), (.024, .012, .050));

  private static Mesh Paw(Paint fur) {
    var m = Twin(fur, .008, (.026, 0, -.040), (.034, 0, .034), (.022, .034, -.034), (.027, .028, .026));
    for (var i = -1; i <= 1; i++) m.Add(Ball(.0125, fur.Light, 7, 4).Move(i * .0215, .012, .036 - (Math.Abs(i) * .004)));
    return m;
  }

  /// <summary>An arm in its own fur, with rings of beads at the wrist and above the elbow.</summary>
  private static Mesh Arm(V3 shoulder, V3 hand, Paint fur, double r = .034, Paint? stripe = null, Paint? palm = null) {
    var bend = V3.Lerp(shoulder, hand, .5) + new V3(Math.Sign(shoulder.X) * .022, .004, -.012);
    var path = Curve(3, shoulder, bend, V3.Lerp(bend, hand, .84));
    var tube = Tube(path, [r * 1.12, r * 1.08, r * 1.04, r, r * .98, r * .96, r * .94], fur, 8);
    if (stripe is { } dark) tube.Banded(8, fur, dark);
    return tube.Add(Ball(r, palm ?? fur, 9, 6).Move(hand), Cuff(bend, hand, .62, r * 1.20, Gold, .016), Cuff(bend, hand, .42, r * 1.20, Tint, .014));
  }

  /// <summary>Short, wide, and nobody has ever needed a second one.</summary>
  private static Mesh Blade(double length = .29) => Mesh.Of(
    Plate([(-.014, .026), (.014, .026), (.026, .080), (.034, length * .52), (.026, length * .80), (0, length + .034), (-.026, length * .80), (-.034, length * .52), (-.026, .080)], .022, Steel, .008), Plate([(-.0055, .034), (.0055, .034), (.0045, length * .78), (0, length * .90), (-.0045, length * .78)], .027, Iron, 0),
    Lathe(7, Walnut, .002, (.0140, -.044, Walnut), (.0145, -.014, Tint), (.0150, .012, Gold), (.0190, .018), (.0190, .030)), Ball(.019, Gold, 8, 5).Lift(-.048));

  // The council -------------------------------------------------------------------------------------------------------------------------------

  /// <summary>A shield with a face on it, for whoever has forgotten the oath.</summary>
  private static Mesh LionShield(double r = .108) {
    var m = new Mesh();
    for (var i = 0; i < 16; i++) m.Add(Plate([(-.018, 0), (.018, 0), (.026, .036), (0, .066), (-.026, .036)], .014, i % 2 == 0 ? Tint : Tint.Shade, .004).Move(0, r * .62, i % 2 * -.004).Roll(i * 22.5));
    m.Add(Lathe(16, Gold, .003, (r * .76, -.004, Gold), (r * .76, .010, Sand), (r * .70, .014, Sand), (r * .34, .021), (0, .022)).Tip(90));
    foreach (var s in _sides) m.Add(Drop(.0125, Ink, 8, 2, .5).Scale(1, 1.4, 1).Move(s * .030, .018, .0165), Drop(.020, Cream, 9, 2, .7).Move(s * .016, -.024, .0165), Lathe(8, Sand, .002, (.016, 0), (.016, .012, Walnut), (.008, .013)).Smooth(false).Tip(90).Move(s * .054, .060, .002));
    return m.Add(Hull(Walnut, .002, (-.013, .002, .020), (.013, .002, .020), (0, -.013, .020), (-.010, .000, .031), (.010, .000, .031), (0, -.009, .031)));
  }

  private static Mesh Warrior() {
    V3 right = (-.188, .230, .102), left = (.166, .232, .114);
    return Mesh.Of(Stand(), Body(Cream.Light, stripes: true), Arm((-.104, .330, 0), right, Cream.Light, .034, Ink), Arm((.104, .330, 0), left, Cream.Light, .034, Ink), Tassel((0, .128, -.124)),
      Blade().Tip(-5).Roll(15).Move(right), LionShield().Turn(17).Move(left + new V3(.018, .004, .034)));
  }

  /// <summary>A tail with a brush.</summary>
  private static Mesh Tassel(V3 root, double k = 1) => Mesh.Of(Tube([root, root + new V3(0, -.012, -.030) * k, root + new V3(.014, -.050, -.044) * k], [.011 * k, .010 * k, .008 * k], Cream, 6), Lathe(6, Ink, 0, (0, -.050 * k), (.015 * k, -.028 * k), (.011 * k, 0), (0, .006 * k)).Move(root + (new V3(.016, -.052, -.045) * k)));

  /// <summary>Standing up straight is the whole job.</summary>
  private static Mesh Slim(double wide = 1) {
    var m = Lathe(12, Sand, .004, (.044, .000, Sand.Shade), (.066, .030, Sand), (.072, .070), (.064, .124), (.052, .168), (.034, .200)).Front(Cream, 40, .02, .19);
    m.Add(Lathe(12, Tint, .004, (.044, .016, Tint.Shade), (.076, .014, Tint.Shade), (.080, .024, Tint), (.0745, .070, Gold), (.0745, .082, Tint)).Open().Border(a => .040 + Saw(a, 12, .016), .009, Cream));
    return m.Scale(wide, 1, wide);
  }

  private static Mesh Archer() {
    // He asked for a place with a view. The termites haven't been asked.
    var m = Mesh.Of(Stand(), Lathe(9, Clay, .006, (.150, .040, Clay.Shade), (.132, .076, Clay), (.112, .112), (.090, .150), (.074, .172), (0, .176)).Smooth(false).Whittle(.007, 3));
    foreach (var (a, r, h, w) in ((double, double, double, double)[])[(66, .156, .084, .036), (148, .150, .112, .040), (-128, .158, .074, .034), (-72, .160, .054, .030)])
      m.Add(Lathe(7, Clay.Light, .004, (w, .040, Clay), (w * .72, .040 + (h * .55), Clay.Light), (w * .34, .040 + h), (0, .044 + h)).Smooth(false).Whittle(.004, (int)a).Move(Math.Sin(a * Math.PI / 180) * r, 0, Math.Cos(a * Math.PI / 180) * r));
    foreach (var (a, y, r, k) in ((double, double, double, double)[])[(22, .062, .1410, .9), (-24, .060, .1420, .7), (188, .064, .1400, .9)]) m.Add(Drop(.018 * k, Walnut.Shade, 8, 2, .22, back: true).Scale(1, 1.2, 1).Tip(-24).Turn(a).Move(Math.Sin(a * Math.PI / 180) * r, y, Math.Cos(a * Math.PI / 180) * r));
    // His blanket is up here already, and that settles whose hill it is.
    m.Add(Lathe(12, Tint, 0, (.132, .104), (.100, .162), (.082, .184), (0, .187)).Standing(.105).Map(p => p.Y < .1041 ? p + new V3(p.X * .16 * Math.Cos(Math.Atan2(p.X, p.Z) * 4), -.018 - (.022 * Math.Cos(Math.Atan2(p.X, p.Z) * 4)), p.Z * .16 * Math.Cos(Math.Atan2(p.X, p.Z) * 4)) : p).Lined(p => new V3(p.X * .93, p.Y - .002, p.Z * .93), _ => Tint.Edge, _ => Tint.Shade));
    foreach (var s in _sides) m.Add(Paw(Sand).Scale(.74).Turn(s * 10).Move(s * .032, .186, .030));
    m.Add(Slim().Lift(.190), Collar(.070, .358, .024), Tube(Curve(3, (0, .206, -.060), (.012, .188, -.116), (.040, .110, -.166), (.076, .060, -.170)), [.020, .019, .018, .016, .015, .014, .013, .011, .008, .002], Sand, 7).Banded(7, Sand, Sand, Clay, Sand, Sand, Clay, Sand, Walnut, Walnut));
    V3 right = (-.146, .262, .104), left = (.188, .304, .116);
    m.Add(Arm((-.050, .358, 0), right, Sand, .025), Arm((.050, .358, 0), left, Sand, .025), Bow(.44).Turn(72).Move(.178, .304, .102), Arrow().Tip(62).Turn(-18).Move(-.146, .262, .058));
    m.Add(Units.Quiver(Tint.Light).Scale(.84).Roll(-20).Tip(-8).Move(-.020, .212, -.088));
    return m.Add(Meerkat().Tip(-14).Move(0, .378, .002));
  }

  /// <summary>One scale, with a ridge.</summary>
  private static Mesh Scale_(double w, double h, Paint paint) => Hull(paint, 0, (-w * .34, 0, -.005), (w * .34, 0, -.005), (-w * .50, h * .50, -.004), (w * .50, h * .50, -.004), (0, h, -.004), (0, h * .08, .008), (0, h * .62, .010));

  private static Mesh Defender() {
    Paint skin = Adobe.Light, scale = Mud;
    V3 right = (-.198, .238, .074), left = (.168, .226, .124);
    var m = Mesh.Of(Stand(), Lathe(14, skin, .006, (.092, .060, skin.Shade), (.122, .086, skin), (.120, .170), (.108, .260), (.084, .334), (.056, .384), (.046, .414)));
    foreach (var s in _sides) m.Add(Paw(skin).Turn(s * 12).Move(s * .060, .042, .070));
    // He has been called all sorts of things. A pine cone was the kindest.
    foreach (var (y, r, n, step, tip) in ((double, double, int, double, double)[])[(.190, .118, 9, 27, 172), (.262, .112, 9, 27, 166), (.330, .094, 8, 28, 158), (.388, .058, 6, 34, 144)])
      for (var i = 0; i < n; i++) m.Add(Scale_(.074, .108, r is .112 or .058 ? (i % 2 == 0 ? Tint : Tint.Light) : i % 2 == 0 ? scale : scale.Light).Tip(tip).Move(0, y, r).Turn(180 + ((i - ((n - 1) / 2.0)) * step)));
    // The shield. It has the advantage that one can't forget it anywhere.
    var tail = Plate([(-.066, -.150), (.066, -.150), (.116, -.084), (.124, .000), (.106, .076), (.066, .128), (0, .146), (-.066, .128), (-.106, .076), (-.124, .000), (-.116, -.084)], .034, scale.Shade, .010);
    foreach (var (row, (y, half, n)) in (((double, double, int)[])[(-.170, .066, 4), (-.126, .102, 5), (-.080, .114, 6), (-.034, .110, 5), (.010, .096, 5), (.052, .064, 3)]).Select((r, i) => (i, r)))
      for (var i = 0; i < n; i++) { var k = (i * 2.0 / (n - 1)) - 1; tail.Add(Scale_(.064, .096, row % 2 == 1 ? Tint : i % 2 == 0 ? scale : scale.Light).Roll(k * 12).Tip(-3).Move(k * half * .86, y + (Math.Abs(k) * .010), .022 + (row * .0014) - (i % 2 * .0007))); }
    m.Add(tail.Tip(-7).Turn(10).Move(.040, .222, .176), Tube([(0, .110, -.040), (.020, .078, .070), (.036, .076, .154)], [.070, .062, .056], scale, 8).Smooth(false));
    m.Add(Arm((-.104, .322, 0), right, skin, .035), Spear(.62, .195).Tip(-3).Roll(4).Move(right), Tube([(.100, .322, 0), (.166, .296, .062), left], [.038, .035, .032], skin, 8), Ball(.033, skin, 9, 6).Move(left));
    // Three claws around the edge, and nobody takes it away from him.
    for (var i = -1; i <= 1; i++) m.Add(Tube([left + new V3(.006, i * .021, .022), left + new V3(.021, i * .021, .056), left + new V3(.004, i * .021, .090), left + new V3(-.030, i * .021, .094)], [.0105, .0100, .0085, .002], Cream, 6));
    // Long nose, small eyes, and very good at waiting.
    var head = Mesh.Of(Twin(skin, .014, (.080, .040, -.030), (.092, .110, -.040), (.060, .188, -.030), (.074, .030, .060), (.074, .120, .066), (.040, .160, .060), (.042, .030, .140), (.036, .084, .144), (.018, .032, .218), (.014, .058, .218)));
    head.Add(Ball(.0135, Ink, 8, 5).Move(0, .046, .222), SideEyes((.0600, .092, .092), 48, 8, 1.04));
    foreach (var s in _sides) head.Add(Lathe(8, skin.Shade, .003, (.026, 0), (.028, .010), (.018, .016)).Smooth(false).Roll(s * -90).Move(s * .084, .094, -.004), Ball(.018, Rose, 7, 4).Scale(1, .8, .25).Turn(s * 56).Move(s * .0660, .054, .092));
    foreach (var (y, z, n, step, tip, r) in ((double, double, int, double, double, double)[])[(.120, -.012, 7, 30, 172, .100), (.176, -.012, 7, 32, 152, .072), (.208, .000, 5, 40, 128, .030)]) {
      for (var i = 0; i < n; i++)
        head.Add(Scale_(.070, .096, r == .072 ? (i % 2 == 0 ? Tint : Tint.Light) : i % 2 == 0 ? scale.Light : scale).Tip(tip).Move(0, y, r).Turn(180 + ((i - ((n - 1) / 2.0)) * step)).Move(0, 0, z));
    }
    foreach (var (x, z, turn) in ((double, double, double)[])[(0, .036, 180), (-.040, .030, 196), (.040, .030, 164)]) head.Add(Scale_(.060, .088, x == 0 ? Tint : Tint.Light).Tip(98).Turn(turn).Move(x, .188, z + .048));
    return m.Add(Collar(.102, .362, .026), head.Tip(-10).Move(0, .372, .004));
  }

  private static Mesh Swordsman() {
    Paint fur = Mud.Light;
    V3 right = (-.186, .246, .126), left = (.160, .216, .116);
    var m = Mesh.Of(Stand(), Body(fur, 1.10, feet: null), Mantle(Tint.Shade));
    // Beads down to the belt. It takes an hour to put them on, and an arrow a week to get through.
    m.Add(Spun(16, Gold.Shade, (.110, .238), (.128, .236), (.137, .241, Gold.Edge), (.139, .250, Tint), (.138, .284, Gold), (.1355, .294, Cream), (.129, .312, Gold), (.121, .324, Tint), (.100, .347, Gold), (.090, .356)).Open().Border(a => .256 + Saw(a, 16, .020), .010, Cream));
    foreach (var s in _sides) m.Add(Dome(.064, Walnut, 11, 3, .85).Roll(s * -56).Move(s * .114, .312, 0), Torus(.063, .0090, Gold, 12, 5).Roll(s * -56).Move(s * .114, .312, 0), Cone(.018, .064, Cream, 6).Roll(s * -56).Move(s * .158, .340, 0));
    m.Add(Arm((-.120, .312, .010), right, fur, .038), Arm((.120, .312, .010), left, fur, .038));
    // Meant for clearing the way. What was in the way has never complained.
    var blade = Mesh.Of(Plate([(-.020, .030), (.021, .030), (.024, .180), (.030, .320), (.050, .424), (.018, .438), (-.048, .420), (-.086, .372), (-.094, .316), (-.080, .244), (-.052, .160), (-.030, .090)], .026, Steel, .010), Plate([(.004, .050), (.013, .050), (.016, .190), (.023, .330), (.008, .330), (.004, .190)], .031, Iron, 0));
    for (var i = 0; i < 4; i++) blade.Add(Plate([(-.008, -.009), (.008, -.009), (0, .010)], .0305, Gold, 0).Move(-.012 - (i * .010), .180 + (i * .044), 0));
    blade.Add(Lathe(8, Walnut, .002, (.0150, -.056, Walnut), (.0155, -.020, Tint), (.0160, .014, Gold), (.0250, .020), (.0250, .036)), Ball(.022, Gold, 8, 5).Lift(-.062));
    m.Add(blade.Tip(-6).Roll(12).Move(right));
    return m.Add(Warthog().Tip(-14).Move(0, .390, .004));
  }

  /// <summary>A cape for broad shoulders, with a zigzag along the hem.</summary>
  private static Mesh Mantle(Paint paint) {
    var m = Twin(paint, .012, (.092, .364, -.058), (.076, .376, -.106), (.146, .240, -.112), (.116, .250, -.160), (.190, .062, -.100), (.156, .062, -.188), (.134, .130, -.188));
    for (var i = 0; i < 6; i++) m.Add(Layer([(-.020, -.017), (.020, -.017), (0, .017)], .003, Cream, 0).Roll(i % 2 * 180).Turn(180).Move((i - 2.5) * .0425, .098, -.1880));
    return m;
  }

  private static Mesh Warthog() {
    Paint fur = Mud.Light;
    var m = Ball(R, fur, 16, 11).Scale(1.04, .96, .98).Move(_center).Add(Eyes(31, 24, .92, R * .97));
    // Everything on this face was a decision.
    m.Add(Twin(fur, .012, (.090, .044, .040), (.078, .128, .060), (.036, .160, .080), (.080, .030, .140), (.060, .098, .156), (.030, .112, .160), (.060, .030, .190), (.050, .082, .196)));
    m.Add(Lathe(12, Rose.Shade, .005, (.046, 0, Clay), (.048, .010, Clay.Light), (.040, .018)).Smooth(false).Scale(1.14, 1, .92).Tip(84).Move(0, .058, .190), Tube([(-.052, .032, .176), (0, .016, .192), (.052, .032, .176)], [.0035], Walnut, 4));
    foreach (var s in _sides) {
      m.Add(Ball(.0095, Walnut.Shade, 7, 4).Scale(1, 1.4, .5).Move(s * .020, .060, .2075));
      m.Add(Tube(Curve(3, (s * .058, .044, .150), (s * .112, .034, .176), (s * .134, .078, .178), (s * .114, .128, .170)), [.019, .019, .018, .017, .015, .013, .010, .007, .004, .001], Cream, 7), Lathe(8, Gold, .002, (.0220, -.006), (.0220, .008)).Aim((s, -.1, .3)).Move(s * .082, .039, .162));
      foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.098, .112, .088, .022), (.090, .070, .108, .017)]) m.Add(Rock(r, r * .9, r, 11, (int)(y * 1000), fur.Shade, 0).Move(s * x, y, z));
      m.Add(Hull(fur, .006, (s * .078, .206, -.010), (s * .116, .176, -.010), (s * .080, .206, -.034), (s * .116, .176, -.034), (s * .150, .270, -.030), (s * .166, .226, -.026)), Hull(Rose.Shade, .002, (s * .090, .206, -.004), (s * .114, .188, -.004), (s * .142, .250, -.020), (s * .150, .230, -.018), (s * .114, .214, -.016)));
      m.Add(Pin(Block(.054, .017, .018, Walnut, .004).Roll(s * -16), s * 30, 40, R * .97));
    }
    // A mane, combed once a year by the wind.
    for (var i = 0; i < 8; i++) m.Add(Hull(i % 2 == 0 ? Walnut : Walnut.Light, .003, (-.024, -.02, -.016), (.024, -.02, -.016), (-.024, -.02, .016), (.024, -.02, .016), (-.012, .068 - (i * .002), -.022), (.012, .068 - (i * .002), -.022)).Move(0, R * .93, 0).Tip(24 - (i * 19)).Move(_center));
    return m.Add(Headband(26, 42, R, 20, 1.045));
  }

  private static Mesh MindBender() {
    // He has always known how it ends. He was there, waiting.
    Paint wing = Ink.Light;
    V3 right = (-.196, .270, .088), left = (.192, .290, .108);
    var m = Mesh.Of(Stand(), Lathe(14, wing, .006, (.050, .122, wing.Shade), (.112, .146, wing), (.130, .196), (.122, .262), (.102, .322), (.070, .366), (.040, .392)).Front(Cream, 40, .12, .37));
    foreach (var s in _sides) {
      m.Add(Tube([(s * .046, .150, .010), (s * .050, .100, -.012), (s * .050, .052, .012)], [.014, .0105, .010], Cream.Shade, 6), Ball(.0145, Cream.Shade, 7, 5).Move(s * .050, .100, -.012));
      for (var i = -1; i <= 1; i++) m.Add(Tube((s * .050, .050, .012), (s * .050 + (i * .026), .047, .064 - (Math.Abs(i) * .008)), .0085, Cream.Shade, 5, .005));
      // The coat of an undertaker, with tails.
      for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.072, .190 - (i * .016), .5), .016, i % 2 == 0 ? wing : Ink, .005).Tip(188).Turn(s * (180 - 16 - (i * 25))).Move(s * .012, .236 + (i * .010), 0).Move(Math.Sin(s * (180 - 16 - (i * 25)) * Math.PI / 180) * .126, 0, Math.Cos((180 - 16 - (i * 25)) * Math.PI / 180) * .120));
    }
    // The cloth of the council, worn as if it were somebody else's.
    m.Add(Lathe(14, Tint, .005, (.108, .190, Tint.Shade), (.146, .186, Tint.Shade), (.153, .196, Tint), (.138, .270), (.112, .336), (.074, .374)).Open().Border(a => .212 + Saw(a, 14, .024), .012, Cream), Collar(.092, .368, .026));
    foreach (var (shoulder, hand) in ((V3, V3)[])[((-.100, .320, 0), right), ((.100, .320, 0), left)]) {
      var bend = V3.Lerp(shoulder, hand, .5) + new V3(Math.Sign(hand.X) * .022, .004, -.012);
      m.Add(Tube([shoulder, bend, V3.Lerp(bend, hand, .84)], [.040, .036, .032], wing, 8), Ball(.033, wing, 9, 6).Move(hand));
      foreach (var (t, h) in ((double, double)[])[(.20, .100), (.48, .088), (.74, .070)]) m.Add(Plate(Petal(.046, h), .016, t is > .4 and < .6 ? Ink : wing, .005).Turn(90 - (Math.Sign(hand.X) * 14)).Tip(206).Move(V3.Lerp(bend, hand, t) + new V3(Math.Sign(hand.X) * .004, -.012, -.010)));
    }
    // His staff: people have given it to him, piece by piece.
    var staff = new Mesh();
    foreach (var (y, l) in ((double, double)[])[(-.140, .150), (.018, .150), (.176, .150), (.322, .126)]) staff.Add(Bone(l).Lift(y), Lathe(7, Tint, .002, (.017, y + (l / 2) - .002), (.017, y + (l / 2) + .016)));
    staff.Add(Twin(Cream, .007, (.030, .400, -.030), (.040, .440, -.034), (.026, .476, -.020), (.034, .404, .018), (.034, .452, .022), (.016, .404, .066), (.014, .426, .064)));
    foreach (var s in _sides) staff.Add(Drop(.0125, GlowFire, 8, 2, .6).Turn(s * 34).Move(s * .0265, .440, .0185), Tube(Curve(2, (s * .024, .468, -.018), (s * .058, .500, -.030), (s * .050, .552, -.024)), [.0105, .0095, .008, .005, .001], Walnut, 5));
    m.Add(staff.Move(right));
    // Bones that have been asked a question, and haven't come down yet.
    var tray = Mesh.Of(Lathe(14, Straw, .003, (.058, 0, Straw.Shade), (.078, .014, Tint), (.080, .024, Straw), (.072, .024, Tint), (.060, .012), (0, .012)));
    foreach (var (x, z, h, a, k) in ((double, double, double, double, double)[])[(-.030, .010, .066, 60, .42), (.028, .022, .094, -36, .46), (.006, -.028, .120, 84, .40)]) tray.Add(Peg(.0032, h, Birch, 0, 5).Move(x, .010, z), Bone(.120).Scale(k).Roll(a).Turn(x * 1400).Move(x, .012 + h, z));
    m.Add(tray.Add(Ball(.0135, GlowPearl, 8, 5).Scale(1.2, .8, 1).Move(.000, .018, .012)).Move(left + new V3(.014, .024, .014)));
    return m.Add(Marabou().Tip(-6).Move(0, .378, .010));
  }

  private static Mesh Bone(double length) {
    var m = Lathe(6, Cream, 0, (.0150, -length / 2), (.0090, -length * .24), (.0090, length * .24), (.0150, length / 2));
    foreach (var y in _sides) foreach (var x in _sides) m.Add(Ball(.0150, Cream, 6, 4).Move(x * .0105, y * length / 2, 0));
    return m;
  }

  private static Mesh Marabou() {
    // Bald, for reasons of hygiene.
    Paint skin = SkinTan;
    var m = Mesh.Of(Tube([(0, -.010, -.010), (0, .040, -.004), (0, .090, .000)], [.050, .046, .060], skin, 10), Ball(.088, skin, 14, 10).Scale(.96, 1, 1.04).Move(0, .134, .004));
    m.Add(Eye((-.044, .150, .072), -32, 8, .96), Eye((.044, .150, .072), 32, 8, .96));
    m.Add(Twin(Cream.Shade, .008, (.040, .098, .060), (.034, .142, .068), (.012, .156, .070), (.028, .070, .170), (.022, .098, .176), (.005, .036, .284), (.005, .048, .284)), Twin(Sand.Shade, .006, (.034, .076, .056), (.036, .098, .060), (.022, .056, .160), (.026, .070, .166), (.004, .030, .270), (.005, .036, .276)));
    // A pouch that nobody has ever asked about.
    m.Add(Lathe(9, Rose.Shade, 0, (0, -.066), (.022, -.050), (.027, -.018), (.018, .016), (0, .030)).Tip(-10).Move(0, .034, .058));
    foreach (var s in _sides) m.Add(Hull(skin.Shade, .003, (s * .024, .182, .072), (s * .072, .172, .050), (s * .022, .172, .086), (s * .070, .160, .064), (s * .028, .190, .062), (s * .066, .182, .044)));
    foreach (var (x, z, h) in ((double, double, double)[])[(0, -.020, .052), (-.020, -.034, .044), (.022, -.038, .046), (.006, -.060, .040), (-.012, .006, .034)]) m.Add(Hull(Ink, 0, (-.005, 0, -.005), (.005, 0, -.005), (0, 0, .005), (x * .8, h, z * .5)).Move(x, .216 - (Math.Abs(x) * .4) - (Math.Abs(z + .01) * .3), z));
    return m;
  }

  /// <summary>Has two opinions about everything, one for each eye.</summary>
  private static Mesh Chameleon() {
    Paint skin = Tint;
    var m = Twin(skin, .013, (.042, .014, -.110), (.054, .070, -.114), (.018, .120, -.090), (.058, .004, -.020), (.070, .080, -.030), (.020, .172, -.030), (.048, .010, .060), (.052, .080, .060), (.018, .148, .050));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.0665, .066, -.034, .017), (.0600, .072, -.078, .014), (.0620, .060, .010, .015), (.0535, .108, -.052, .013), (.0500, .112, -.012, .013)]) foreach (var s in _sides) m.Add(Drop(r, Tint.Light, 7, 1, .3, back: true).Tip(-14).Turn(s * 90).Move(s * x, y, z));
    foreach (var (z, y) in ((double, double)[])[(-.022, .164), (-.044, .152), (-.064, .134), (-.084, .117), (-.100, .094)]) m.Add(Hull(Tint.Light, 0, (-.008, -.014, -.014), (.008, -.014, -.014), (-.008, -.014, .014), (.008, -.014, .014), (0, .022, -.014)).Move(0, y, z));
    // A head with a roof.
    m.Add(Twin(skin, .012, (.052, .030, .040), (.062, .084, .036), (.010, .204, -.006), (.056, .024, .110), (.060, .074, .112), (.016, .128, .118), (.032, .030, .184), (.027, .062, .180)), Twin(Tint.Light, .006, (.052, .012, .046), (.056, .032, .046), (.046, .010, .116), (.050, .030, .120), (.028, .018, .172), (.032, .032, .186)));
    foreach (var s in _sides) m.Add(Ball(.0055, Ink, 6, 4).Move(s * .014, .060, .1815));
    m.Add(Tube([(-.058, .036, .098), (-.034, .031, .176), (0, .029, .194), (.034, .031, .176), (.058, .036, .098)], [.0036], Ink, 5));
    foreach (var (s, way) in ((int, V3)[])[(1, new V3(.72, .66, .22)), (-1, new V3(-.70, -.10, .70))])
      m.Add(Ball(.040, Tint.Light, 10, 7).Move(s * .058, .092, .098), Lathe(10, Tint.Shade, 0, (.034, 0, Tint.Light), (.024, .018, Gold), (.021, .024, Cream), (0, .029)).Aim(way).Move((s * .058, .092, .098) + (way.Unit * .024)), Ball(.0140, Ink, 9, 6).Scale(1, .5, 1).Aim(way).Move((s * .058, .092, .098) + (way.Unit * .052)), Ball(.0046, Snow.Edge, 5, 4).Move((s * .058, .092, .098) + (way.Unit * .0560) + ((V3.Up - (way.Unit * way.Unit.Y)).Unit * .0065)));
    // The part that comes last, rolled up so that nobody steps on it.
    var coil = Enumerable.Range(0, 19).Select(i => { var (r, a) = (.058 * Math.Pow(.905, i), (-90 + (i * 38)) * Math.PI / 180); return new V3(Math.Cos(a) * r, Math.Sin(a) * r, 0); }).ToArray();
    V3 hub = (.112, .058, -.150);
    V3[] tail = [(0, .062, -.100), (.030, .026, -.146), .. coil.Select(p => hub + p)];
    return m.Add(Tube(tail, [.040, .032, .. coil.Select((_, i) => .0250 * Math.Pow(.925, i))], skin, 7).Banded(7, Tint, Tint, Tint.Light));
  }

  /// <summary>Two toes one way, two the other: made for holding on.</summary>
  private static Mesh Grip(V3 shoulder, V3 knee, V3 foot, Paint skin, Paint toes) {
    var m = Mesh.Of(Tube([shoulder, knee], [.026, .019], skin, 7), Ball(.0195, skin, 7, 5).Move(knee), Tube([knee, foot], [.018, .015], toes, 7));
    foreach (var a in (double[])[-26, 26]) m.Add(Hull(toes, .003, (-.011, -.010, -.010), (.011, -.010, -.010), (-.011, .012, -.010), (.011, .012, -.010), (-.007, -.014, .032), (.007, -.014, .032), (0, .004, .030)).Turn(a).Move(foot));
    return m;
  }

  private static Mesh Cloak() {
    // He isn't here. You are looking at a stump.
    var m = Mesh.Of(Stand(), Lathe(11, Walnut, .006, (.150, .040, Walnut.Shade), (.128, .070, Walnut), (.118, .150, Walnut), (.114, .174, Birch), (.096, .176, Oak), (.070, .177, Birch), (.046, .178, Oak), (0, .179)).Smooth(false).Whittle(.005, 2));
    foreach (var a in (double[])[30, 118, 205, 290]) m.Add(Hull(Walnut, .005, (-.026, .042, .090), (.026, .042, .090), (-.014, .100, .090), (.014, .100, .090), (-.012, .042, .180), (.012, .042, .180)).Turn(a));
    m.Add(Hull(Moss, .004, (-.118, .144, .040), (-.128, .094, .020), (-.120, .148, -.030), (-.130, .104, -.040), (-.090, .180, -.010), (-.092, .178, .030)), Toadstool(.024, .042, Brick, Cream, 3, 4).Roll(-28).Move(.110, .096, .053));
    m.Add(Chameleon().Scale(1.10).Move(0, .190, .010));
    // His feet have already understood what they are standing on. The rest will follow.
    foreach (var s in _sides) m.Add(Grip((s * .048, .246, .060), (s * .108, .232, .080), (s * .088, .190, .092), Tint, Walnut.Light), Grip((s * .050, .240, -.086), (s * .114, .240, -.074), (s * .098, .190, -.052), Tint, Walnut.Light));
    return m;
  }

  private static Mesh Hyena() {
    // Somebody has told him the one about the oath.
    Paint fur = Sand, spot = Walnut;
    var m = Mesh.Of(Stand(.20), Lathe(14, Tint, .006, (.108, .066, Tint.Shade), (.118, .084, Tint), (.108, .150), (.100, .196, Gold), (.102, .212, Tint), (.108, .268), (.086, .322), (.052, .352)));
    m.Stencil(p => p.Y < .215 ? -1 : p.Y + p.X - .285, _ => fur);
    m.Stencil(p => p.Y < .215 ? -1 : new[] { (-40.0, .256, .014), (-88, .250, .015), (-138, .270, .014), (-168, .262, .012), (-66, .290, .011) }.Max(d => d.Item3 - Math.Sqrt(Math.Pow((((Math.Atan2(p.X, p.Z) * 180 / Math.PI) - d.Item1 + 540) % 360 - 180) * .0018, 2) + Math.Pow(p.Y - d.Item2, 2))), paint => paint.Ramp == fur.Ramp ? spot : paint);
    m.Border(a => .106 + Saw(a, 14, .026), .012, Cream);
    foreach (var s in _sides) m.Add(Paw(spot).Turn(s * 14).Move(s * .056, .042, .080));
    // One hand on the belly, because it hurts already.
    V3 right = (-.186, .296, .096), left = (.076, .226, .138);
    m.Add(Arm((-.094, .292, 0), right, fur, .031, palm: spot), Tube([(.094, .292, 0), (.160, .240, .062), V3.Lerp((.160, .240, .062), left, .84)], [.034, .031, .028], fur, 8), Ball(.031, spot, 9, 6).Move(left), Cuff((.160, .240, .062), left, .58, .037, Gold, .016), Dagger().Tip(10).Roll(18).Move(right), Dagger().Tip(20).Roll(58).Move(left + new V3(0, 0, .014)));
    m.Add(Tube(Curve(2, (0, .130, -.098), (.030, .120, -.150), (.050, .170, -.176)), [.018, .017, .016, .014, .010], fur, 6), Ball(.024, spot, 7, 5).Scale(1, 1.5, 1).Move(.052, .186, -.178));
    var h = Ball(R * .86, fur, 13, 9).Scale(.94, 1, 1).Move(_center);
    h.Stencil(p => p.Z > .055 ? -1 : new[] { new V3(.7, .75, -.1), new V3(-.55, .85, -.2), new V3(-.95, .3, -.25), new V3(.95, .1, -.35), new V3(.5, .5, -.8), new V3(-.45, .45, -.85), new V3(-.8, -.4, -.5), new V3(.7, -.4, -.65) }.Max(d => .022 - ((_center + (d.Unit * R * .86)) - p).Length), _ => spot);
    // A long muzzle, open as far as it goes, and then a little more.
    h.Add(Twin(fur, .009, (.062, .098, .050), (.052, .150, .070), (.022, .176, .078), (.044, .100, .150), (.036, .134, .150), (.014, .144, .152)), Twin(spot, .009, (.043, .094, .146), (.035, .130, .146), (.014, .142, .148), (.032, .098, .214), (.026, .122, .214), (.010, .130, .212)));
    h.Add(Twin(spot, .008, (.052, .026, .056), (.056, .052, .056), (.036, -.026, .132), (.040, -.002, .144), (.024, -.040, .168), (.028, -.018, .178)), Twin(Crimson.Shade, .002, (.050, .034, .058), (.052, .104, .058), (.036, -.006, .140), (.040, .102, .160)));
    h.Add(Twin(Coral, .005, (.026, .030, .076), (.022, .044, .082), (.022, -.004, .136), (.018, .010, .144), (.012, -.018, .164), (.010, -.004, .170)), Ball(.017, Ink, 7, 5).Scale(1.25, .85, .8).Move(0, .128, .216));
    foreach (var s in _sides) {
      h.Add(Cone(.0085, .024, Cream, 4).Tip(180).Move(s * .030, .098, .196), Cone(.0070, .016, Cream, 4).Tip(180).Move(s * .036, .098, .168), Cone(.0070, .016, Cream, 4).Tip(180).Move(s * .010, .098, .208), Cone(.0080, .022, Cream, 4).Tip(20).Move(s * .024, -.016, .164));
      h.Add(Pin(Tube(Curve(3, (-.026, -.010, 0), (0, .014, .005), (.026, -.010, 0)), [.004, .0062, .0072, .0072, .0064, .005, .004], Ink, 5), s * 34, 25, (R * .86) - .002));
      // Tears, as blue as they get in the savannah.
      h.Add(Hull(Snow, .002, (0, .016, 0), (-.007, -.002, .002), (.007, -.002, .002), (0, -.009, .002), (0, .000, .008), (0, .000, -.004)).Turn(s * 54).Move(s * .0915, .136, .066));
      h.Add(Plate([(-.026, 0), (.026, 0), (.040, .040), (.030, .080), (.006, .100), (-.026, .082), (-.038, .040)], .022, fur, .006).Add(Layer([(-.016, .012), (.016, .012), (.027, .042), (.019, .070), (.004, .084), (-.018, .070), (-.026, .042)], .0135, spot, .002)).Tip(-14).Roll(s * -28).Turn(s * 16).Move(s * .058, .204, -.014));
    }
    for (var i = 0; i < 5; i++) h.Add(Hull(i % 2 == 0 ? spot : Mud, 0, (-.015, -.02, -.012), (.015, -.02, -.012), (-.015, -.02, .012), (.015, -.02, .012), (0, .046, -.014)).Move(0, R * .82, 0).Tip(4 - (i * 22)).Move(_center));
    // A scarf, for sneaking. It has never worked.
    m.Add(Torus(.090, .030, Tint, 12, 6).Scale(1, .95, 1).Tip(6).Lift(.334), Ball(.022, Tint.Light, 7, 5).Move(0, .336, -.118), Ribbon(.066, .150, Tint).Tip(24).Roll(14).Move(-.012, .338, -.124), Ribbon(.058, .120, Tint.Light).Tip(30).Roll(-18).Move(.014, .338, -.126));
    return m.Add(h.Tip(-24).Roll(-8).Move(0, .344, -.010));
  }

  private static Mesh Toes(double r, double y, double z, Paint paint, int n = 3, double step = 26) {
    var m = new Mesh();
    for (var i = 0; i < n; i++) { var (sin, cos) = Math.SinCos((i - ((n - 1) / 2.0)) * step * Math.PI / 180); m.Add(Ball(r * .24, paint, 6, 4).Scale(1, .9, .8).Move(sin * r * .94, y, z + (cos * r * .94))); }
    return m;
  }

  /// <summary>Of the few who are still afraid of him, none is on this board.</summary>
  private static Mesh Mouse() {
    var m = Mesh.Of(Ball(.030, Stone, 9, 6).Scale(.86, 1.16, .9).Lift(.034), Ball(.021, Stone.Light, 9, 6).Scale(.9, .9, 1.15).Move(0, .072, .010), Ball(.0055, Rose, 5, 4).Move(0, .071, .035), Tube(Curve(3, (0, .012, -.022), (.020, .008, -.050), (.050, .010, -.052), (.062, .030, -.040)), [.0055, .005, .0045, .004, .004, .0035, .003, .0025, .002, .001], Rose, 5), Torus(.0165, .0055, Tint, 9, 4).Lift(.056));
    foreach (var s in _sides) m.Add(Lathe(8, Stone, 0, (.0165, 0), (.0165, .005), (.0110, .0052, Rose), (0, .0053)).Smooth(false).Tip(80).Turn(s * 14).Move(s * .0185, .091, .000), Ball(.0042, Ink, 5, 4).Move(s * .0095, .078, .0265), Ball(.0085, Rose.Light, 5, 4).Move(s * .012, .004, .018));
    return m;
  }

  private static Mesh Elephant() {
    // Four tons on two legs. Look at what is standing in front of him.
    Paint skin = Granite;
    var m = Stand(.295);
    foreach (var s in _sides) m.Add(Lathe(10, skin, .010, (.084, .042, skin.Shade), (.086, .066, skin), (.074, .140), (.092, .270)).Smooth(false).Add(Toes(.084, .058, .004, Cream, 4, 24)).Turn(s * 8).Move(s * .104, 0, .014));
    m.Add(Lathe(16, skin, .012, (.150, .176, skin.Shade), (.206, .230, skin), (.224, .330), (.206, .440), (.166, .540), (.112, .610)));
    m.Add(Lathe(16, Tint, .008, (.090, .172, Tint.Shade), (.212, .158, Tint.Shade), (.222, .170, Tint), (.232, .270), (.230, .330, Gold), (.230, .350, Tint), (.224, .362)).Open().Border(a => .200 + Saw(a, 16, .042), .018, Cream));
    foreach (var turn in (double[])[0, 180]) m.Add(Mesh.Of(Plate([(-.050, 0), (.050, 0), (.058, -.110), (0, -.142), (-.058, -.110)], .016, Tint.Light, .006), Plate([(-.034, -.022), (.034, -.022), (0, -.056)], .021, Cream, 0), Plate([(-.036, -.060), (.036, -.060), (0, -.096)], .021, Gold, 0)).Tip(-3).Move(0, .322, .236).Turn(turn));
    // The collar, one row of beads for every year since the last peace.
    m.Add(Spun(20, Gold.Shade, (.150, .474), (.196, .470), (.224, .474, Gold.Edge), (.226, .486, Tint), (.208, .520, Cream), (.192, .546, Ink), (.182, .560, Gold), (.164, .582, Tint), (.140, .604, Gold), (.124, .614), (.090, .608)).Open());
    m.Add(BigArm((.178, .455, .010), (.312, .392, .030), (.244, .300, .140), skin, Gold, skin, .064).Add(Toes(.064, 0, 0, Cream).Tip(20).Turn(-20).Move(.244, .300, .140)));
    V3 grip = (-.262, .366, .176);
    m.Add(BigArm((-.178, .455, .010), (-.290, .392, .050), grip, skin, Gold, skin, .064).Add(Toes(.064, 0, 0, Cream).Tip(10).Move(grip)));
    // He has pulled it out by himself, roots and all.
    var tree = Mesh.Of(Lathe(9, Walnut, .010, (.036, -.120, Birch), (.042, -.100, Walnut), (.046, .100), (.056, .300), (.074, .440), (.050, .500), (0, .505)).Smooth(false).Whittle(.004, 5));
    for (var i = 0; i < 7; i++) tree.Add(Tube([(0, .420, .030), (0, .480, .096), (0, .530 + (i % 2 * .034), .124 + (i % 3 * .012))], [.034, .021, .002], i % 2 == 0 ? Walnut : Walnut.Light, 6).Smooth(false).Turn(i * 51.4));
    tree.Add(Tube([(.034, .200, 0), (.082, .250, .010)], [.018, .011], Walnut, 6), Rock(.046, .036, .044, 14, 5, Olive, .003).Soften().Move(.092, .266, .012), Rock(.020, .020, .020, 10, 3, Clay, 0).Move(-.020, .512, .040), Rock(.016, .016, .016, 10, 4, Clay, 0).Move(.030, .508, -.010));
    m.Add(tree.Tip(-12).Roll(20).Move(grip));
    // The head: ears first.
    var head = Mesh.Of(Twin(skin, .018, (.112, .000, -.110), (.128, .110, -.120), (.074, .226, -.080), (.116, -.020, .050), (.126, .116, .056), (.066, .222, .030), (.084, -.020, .118), (.084, .110, .134), (.044, .190, .104)));
    foreach (var s in _sides) {
      (double, double)[] ear = [(0, .090), (.062, .134), (.142, .138), (.200, .086), (.204, -.012), (.166, -.106), (.096, -.160), (.036, -.120), (0, -.050)];
      head.Add(Mesh.Of(Plate([.. ear], .024, skin, .009), Plate([.. ear.Select(p => ((p.Item1 * .74) + .036, p.Item2 * .72))], .030, Tint, .002), Torus(.022, .0065, Gold, 10, 5).Tip(90).Move(.150, -.142, 0)).Scale(s, 1, 1).Turn(s * 24).Move(s * .112, .108, -.036));
      head.Add(Eye((s * .0835, .104, .108), s * 38, 6, 1.36, -s), Hull(skin.Shade, .004, (s * .050, .158, .118), (s * .102, .150, .078), (s * .048, .144, .126), (s * .104, .136, .086), (s * .056, .168, .108), (s * .098, .160, .072)));
      head.Add(Tube(Curve(3, (s * .062, .012, .096), (s * .088, -.046, .170), (s * .092, -.040, .248), (s * .076, .022, .292)), [.027, .027, .026, .025, .023, .020, .016, .011, .006, .001], Cream, 8), Lathe(9, Gold, .002, (.0310, -.008), (.0310, .010)).Aim((s * .03, -.6, .8)).Move(s * .079, -.026, .144));
    }
    head.Add(Twin(Tint, .008, (.088, .150, .096), (.034, .206, .098), (.108, .160, -.060), (.070, .236, -.070), (.060, .234, .030)), Beads([(-.080, .146, .100), (-.044, .142, .122), (0, .138, .132), (.044, .142, .122), (.080, .146, .100)], .0135, Gold, Cream), Hull(Gold, .003, (0, .192, .110), (.018, .166, .118), (-.018, .166, .118), (0, .136, .126), (0, .166, .138)));
    m.Add(head.Tip(6).Turn(4).Move(0, .628, .010));
    // A trunk around a trunk.
    V3 up = new V3(-.334, .919, -.208), at = grip + (up * .215);
    V3[] nose = Curve(4, (0, .690, .116), (-.010, .610, .204), (-.070, .510, .262), (-.180, .488, .266), at + new V3(.010, -.034, .082), at + new V3(-.086, .000, .010), at + new V3(-.012, .030, -.080), at + new V3(.074, .052, -.020), at + new V3(.050, .086, .062));
    m.Add(Tube(nose, [.066, .064, .061, .058, .055, .052, .049, .047, .045, .043, .041, .039, .037, .0355, .034, .033, .032, .031, .030, .029, .028, .027, .026, .025, .024, .023, .022, .021, .020, .019, .018, .017, .014], skin, 9).Banded(9, skin, skin, skin.Light, skin));
    m.Add(Tube([(0, .240, -.200), (.030, .200, -.250), (.060, .130, -.256)], [.018, .013, .009], skin, 6), Ball(.021, Ink, 7, 5).Scale(1, 1.6, 1).Move(.062, .110, -.257));
    return m.Add(Mouse().Scale(1.25).Turn(204).Move(.070, .042, .234));
  }

  // Those who are carried --------------------------------------------------------------------------------------------------------------------

  private static Mesh Rider() {
    // It can't fly. Nobody has had the heart to mention it at this speed.
    Paint skin = Clay.Light, plume = Ink.Light;
    var m = LongStand(.195, .285);
    m.Add(Twin(plume, .016, (.046, .232, -.140), (.070, .286, -.130), (.034, .322, -.096), (.080, .212, .000), (.094, .276, .000), (.046, .326, .000), (.052, .226, .112), (.062, .286, .108), (.030, .314, .090)));
    for (var i = -2; i <= 2; i++) m.Add(Plate(Petal(.066, .130 - (Math.Abs(i) * .012), .6), .016, i % 2 == 0 ? Cream : Cream.Shade, .006).Tip(-58 + (Math.Abs(i) * 5)).Turn(i * 22).Move(i * .012, .292, -.112));
    foreach (var s in _sides) {
      for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.058, .130 - (i * .010), .6), .015, i == 3 ? plume : i % 2 == 0 ? Cream : plume, .005).Turn(90).Tip(-112 + (i * 15)).Roll(s * -8).Move(s * (.0905 + (i * .0035)), .292 - (i * .012), .030 - (i * .004)));
      var ahead = s > 0;
      V3 hip = (s * .056, .236, .004), knee = ahead ? (s * .066, .186, .088) : (s * .066, .172, -.036), ankle = ahead ? (s * .064, .108, .030) : (s * .064, .132, -.128), foot = ahead ? (s * .064, .054, .056) : (s * .064, .066, -.108);
      m.Add(Tube([hip, knee], [.044, .026], skin, 8), Ball(.0265, skin, 8, 5).Move(knee), Tube([knee, ankle], [.020, .0125], skin, 7), Ball(.0145, skin, 7, 5).Move(ankle), Tube([ankle, foot], [.0125, .0135], skin, 7));
      foreach (var a in (double[])[-15, 20]) m.Add(Hull(skin.Shade, .003, (-.011, -.012, -.014), (.011, -.012, -.014), (-.010, .012, -.012), (.010, .012, -.012), (-.007, -.012, a < 0 ? .056 : .040), (.007, -.012, a < 0 ? .056 : .040)).Turn(a * s).Tip(ahead ? 0 : 24).Move(foot));
    }
    // Neck and head: a lot of the first, and little in the second.
    V3[] neck = Curve(3, (0, .276, .080), (0, .340, .150), (0, .420, .158), (0, .500, .176));
    m.Add(Tube(neck, [.044, .038, .033, .029, .027, .025, .024, .023, .023, .024], skin, 8), Torus(.0300, .0080, Gold, 10, 5).Aim(neck[5] - neck[4]).Move(neck[4]), Torus(.0275, .0080, Tint, 10, 5).Aim(neck[6] - neck[5]).Move(neck[5]), Torus(.0265, .0080, Gold, 10, 5).Aim(neck[7] - neck[6]).Move(neck[6]));
    m.Add(Ball(.041, skin, 11, 8).Scale(.92, .90, 1.12).Move(0, .520, .184), Twin(Adobe, .005, (.024, .500, .210), (.024, .520, .212), (.014, .504, .268), (.012, .514, .270), (.008, .528, .220)), Tube([(-.024, .510, .222), (-.014, .508, .2705), (.014, .508, .2705), (.024, .510, .222)], [.0022], Walnut, 4));
    foreach (var s in _sides) m.Add(Ball(.0200, Snow, 9, 6).Scale(.7, 1.1, 1).Move(s * .031, .534, .194), Ball(.0130, Ink, 8, 5).Scale(.6, 1.2, 1).Move(s * .0395, .534, .200), Ball(.0042, Snow.Edge, 5, 4).Move(s * .0455, .541, .206), Hull(Ink, 0, (s * .030, .555, .182), (s * .046, .553, .184), (s * .030, .555, .210), (s * .046, .553, .212), (s * .052, .562, .196)));
    for (var i = -1; i <= 1; i++) m.Add(Hull(Ink, 0, (-.005, 0, -.004), (.005, 0, -.004), (0, 0, .005), (i * .012, .036, -.012)).Move(i * .008, .552, .176));
    // Saddle, with a zigzag for everybody who can still see it.
    m.Add(Twin(Tint, .009, (.106, .196, -.092), (.106, .196, .066), (.094, .288, -.092), (.092, .288, .066), (.044, .338, -.092), (.044, .338, .066)).Stencil(p => Math.Abs(p.X) < .06 ? -1 : .0060 - Math.Abs(p.Y - .222 - (Math.Abs((((p.Z + 10) / .031) % 1) - .5) * .040)), _ => Cream));
    m.Add(Slim(1.06).Move(0, .312, -.014), Collar(.072, .484, .024).Move(0, 0, -.014), Seated());
    V3 right = (-.166, .402, .066), left = (.070, .400, .072);
    m.Add(Arm((-.050, .482, -.014), right, Sand, .026), Arm((.050, .482, -.014), left, Sand, .026), Spear(.62, .30).Tip(13).Roll(6).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(3, left, (.046 + (s * .020), .420, .130), (s * .020, .512, .222)), [.0042], Mud, 4));
    return m.Add(Meerkat().Tip(-14).Move(0, .500, -.012));
  }

  /// <summary>The legs of a meerkat that sits on something wider than itself.</summary>
  private static Mesh Seated() {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Tube([(s * .040, .342, -.010), (s * .096, .330, .036), (s * .108, .262, .030)], [.030, .028, .021], Sand, 8), Paw(Sand).Scale(.70).Turn(s * 10).Move(s * .109, .236, .042));
    return m;
  }

  private static Mesh Knight() {
    // The rhinoceros can't see much, and doesn't care. That's what the zebra is for.
    Paint skin = Stone;
    var m = LongStand(.205, .305);
    m.Add(Twin(skin, .018, (.078, .108, -.180), (.100, .196, -.178), (.054, .270, -.150), (.098, .098, -.020), (.112, .196, -.020), (.058, .286, -.030), (.084, .108, .130), (.096, .198, .128), (.050, .276, .100)));
    foreach (var s in _sides) foreach (var z in (double[])[-.134, .096]) m.Add(Lathe(8, skin, .006, (.042, .042, skin.Shade), (.043, .060, skin), (.037, .100), (.046, .170)).Smooth(false).Add(Toes(.042, .052, .002, Cream)).Move(s * .066, 0, z));
    m.Add(Twin(Gold, .005, (.124, .060, -.150), (.124, .060, .074), (.121, .084, -.148), (.121, .084, .072)), Twin(Tint, .010, (.1215, .080, -.148), (.1215, .080, .072), (.120, .206, -.148), (.114, .206, .072), (.064, .298, -.140), (.062, .296, .064)).Stencil(p => Math.Abs(p.X) < .09 ? -1 : .0085 - Math.Abs(p.Y - .114 - (Math.Abs((((p.Z + 10) / .044) % 1) - .5) * .060)), _ => Cream));
    // One horn for the enemy, one for whoever is behind him.
    var head = Mesh.Of(Twin(skin, .013, (.060, .010, -.070), (.072, .104, -.070), (.040, .146, -.060), (.052, -.010, .050), (.052, .066, .042), (.028, .084, .036), (.042, -.012, .124), (.034, .038, .122), (.018, .046, .110)), Twin(skin.Shade, .008, (.040, -.030, .040), (.044, -.008, .040), (.032, -.032, .112), (.036, -.008, .128)));
    head.Add(Tube(Curve(3, (0, .030, .100), (0, .096, .134), (0, .176, .128)), [.030, .025, .020, .014, .008, .001], Cream, 8), Tube(Curve(2, (0, .070, .034), (0, .112, .050), (0, .150, .042)), [.021, .017, .012, .007, .001], Cream, 7), Lathe(9, Gold, .002, (.0300, -.006), (.0290, .008)).Aim((0, .8, .5)).Move(0, .052, .1105), SideEyes((.0560, .062, .012), 64, 8, .74));
    foreach (var s in _sides) head.Add(Hull(skin, .005, (s * .036, .128, -.050), (s * .066, .112, -.050), (s * .038, .124, -.026), (s * .064, .110, -.026), (s * .058, .186, -.046), (s * .080, .172, -.042)), Hull(Rose.Shade, .001, (s * .046, .132, -.028), (s * .064, .124, -.028), (s * .060, .172, -.038), (s * .074, .164, -.036), (s * .062, .148, -.030)), Ball(.0075, Ink, 6, 4).Move(s * .020, .016, .1305));
    m.Add(Tube([(0, .190, .080), (0, .176, .170)], [.092, .076], skin, 9).Smooth(false), Torus(.0860, .0125, Tint, 12, 5).Tip(82).Move(0, .182, .134), head.Tip(8).Move(0, .118, .206));
    m.Add(Sitting().Move(0, .300, -.045));
    V3 right = (-.160, .384, .066), left = (.110, .370, .070);
    m.Add(Arm((-.086, .462, -.040), right, Cream.Light, .031, Ink), Arm((.086, .462, -.040), left, Cream.Light, .031, Ink), Lance().Tip(22).Roll(5).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(3, left, (.080 + (s * .020), .300, .130), (s * .061, .204, .164)), [.0045], Mud, 4));
    return m.Add(Tube([(0, .230, -.170), (.020, .180, -.204), (.034, .120, -.204)], [.014, .011, .008], skin, 6), Ball(.016, Ink, 7, 5).Scale(1, 1.6, 1).Move(.035, .106, -.204));
  }

  /// <summary>A zebra in the saddle, from the seat at the origin; the neck is .226 higher.</summary>
  private static Mesh Sitting() {
    var m = Lathe(12, Tint, .006, (.082, 0, Gold), (.084, .026, Tint), (.092, .134), (.070, .198), (.044, .226));
    m.Stencil(p => p.Y < .06 ? -1 : (p.Y - (p.X * 1.0)) - .170, _ => Cream.Light).Stencil(p => (p.Y < .06 ? -1 : (p.Y - (p.X * 1.0)) - .172) <= 0 ? -1 : .009 - Math.Abs((((p.Y + (Math.Abs(p.X) * .5)) * 1000 % 38) / 1000) - .019), paint => paint.Ramp == Cream.Ramp ? Ink : paint);
    foreach (var s in _sides) m.Add(Tube(Curve(2, (s * .035, .022, 0), (s * .090, .006, .046), (s * .100, -.082, .036)), [.040, .040, .038, .034, .030], Cream.Light, 8).Banded(8, Tint, Tint, Cream.Light, Ink), Hoof().Scale(.80).Turn(s * 8).Move(s * .101, -.118, .040));
    return m.Add(Collar(.092, .194, .030));
  }

  private static Mesh Giraffe() {
    // Siege needs somebody who can see over the wall.
    Paint coat = Sand, spot = Clay;
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Block(.034, .044, .46, Oak, .009).Move(s * .108, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Units.Wheel(.082).Roll(s * -90).Move(s * .128, .082, z));
      m.Add(Plate([(-.124, 0), (.124, 0), (.096, .104), (-.096, .104)], .018, Tint, .006).Turn(90).Move(s * .124, .146, -.010));
      for (var i = 0; i < 5; i++) m.Add(Layer([(-.022, 0), (.022, 0), (0, .036)], .0035, Cream, 0).Roll(i % 2 * 180).Turn(s * 90).Move(s * .1332, .176 + (i % 2 * .036), -.098 + (i * .044)));
    }
    foreach (var z in (double[])[-.195, .195]) m.Add(Block(.246, .040, .040, Walnut, .008).Move(0, .118, z));
    m.Add(Slab([.. Circle(1, 14).Select(p => (p.X * .092, p.Y * .172))], .020, Straw, .005).Move(0, .126, -.010));
    // The body lies down, because the rest of the day is going to be exhausting.
    m.Add(Twin(coat, .014, (.070, .140, -.140), (.062, .252, -.130), (.084, .140, .090), (.070, .268, .080), (.036, .288, .020)));
    foreach (var s in _sides) {
      m.Add(Tube([(s * .070, .172, .060), (s * .082, .162, .150), (s * .074, .154, .206)], [.034, .027, .021], coat, 7), Box(.040, .030, .048, Mud, .006).Move(s * .074, .140, .222));
      foreach (var (y, z, w) in ((double, double, double)[])[(.226, -.088, .030), (.180, -.056, .026), (.232, -.026, .028), (.184, .010, .030), (.236, .044, .026)]) m.Add(Hull(spot, 0, (s * .06, y - (w * .7), z - w), (s * .06, y + (w * .6), z - (w * .8)), (s * .06, y - (w * .8), z + (w * .7)), (s * .06, y + (w * .7), z + w), (s * (.0815 - ((y - .14) * .10)), y - (w * .3), z - (w * .5)), (s * (.0815 - ((y - .14) * .10)), y + (w * .3), z + (w * .5)), (s * (.0815 - ((y - .14) * .10)), y - (w * .4), z + (w * .4))));
    }
    // Pulled back as far as it goes, and not for the first time today.
    V3[] neck = Curve(4, (0, .230, .060), (0, .360, .056), (0, .464, -.036), (0, .528, -.140));
    double[] thick = [.062, .058, .054, .051, .048, .046, .044, .043, .042, .041, .040, .039, .038];
    m.Add(Tube(neck, thick, coat, 9));
    for (var i = 1; i < 12; i++) {
      var way = (neck[i + 1 > 12 ? 12 : i + 1] - neck[i - 1]).Unit;
      var back = new V3(0, -way.Z, way.Y).Unit * -1;
      var hair = i % 2 * .0011;
      m.Add(Hull(i % 2 == 0 ? Mud : Mud.Light, .002, (-.009 + hair, 0, -.018), (.009 - hair, 0, -.018), (-.009 + hair, 0, .018), (.009 - hair, 0, .018), (-.006 + hair, .030, -.014), (.006 - hair, .030, -.014), (-.006 + hair, .030, .014), (.006 - hair, .030, .014)).Tip((Math.Atan2(back.Z, back.Y) * 180 / Math.PI)).Move(neck[i] + (back * (thick[i] - .008))));
      foreach (var s in _sides) { var turn = (i % 2 == 0 ? 78 : 40) * s * Math.PI / 180; var side = (new V3(1, 0, 0) * Math.Sin(turn)) + (back * -Math.Cos(turn)); m.Add(Dome(.0230, spot, 6, 1, .30).Aim(side).Move(neck[i] + (side * (thick[i] - .0030)))); }
    }
    foreach (var i in (int[])[4, 5, 6]) m.Add(Torus(thick[i] + .003, .0085, i == 5 ? Cream : Tint, 12, 5).Aim(neck[i + 1] - neck[i - 1]).Move(neck[i]));
    // The head looks at the wall. Somebody has to.
    var head = Mesh.Of(Twin(coat, .010, (.044, -.026, -.044), (.046, .040, -.040), (.040, -.026, .036), (.036, .036, .036)), Twin(Cream, .009, (.034, -.032, .024), (.030, .020, .030), (.030, -.034, .104), (.026, .002, .102)), SideEyes((.0420, .012, .014), 74, 4, .84), Tube([(-.028, -.020, .098), (0, -.024, .108), (.028, -.020, .098)], [.0026], Walnut, 4));
    foreach (var s in _sides) head.Add(Ball(.0060, Ink, 6, 4).Move(s * .013, -.006, .1035), Hull(coat, .005, (s * .042, .030, -.026), (s * .042, .008, -.026), (s * .044, .020, -.044), (s * .100, .040, -.040), (s * .052, .020, -.014)), Tube((s * .022, .034, -.018), (s * .030, .068, -.020), .008, Mud, 6), Ball(.013, Mud, 7, 5).Move(s * .031, .072, -.020));
    m.Add(head.Tip(-6).Move(0, .560, -.154));
    // What he holds is a basket, and what's in the basket is a melon.
    m.Add(Lathe(12, Straw, .005, (.036, 0), (.064, .028, Tint), (.066, .042, Straw), (.072, .058), (.056, .056), (.036, .030)).Move(0, .598, -.188), Melon(.056).Move(0, .667, -.188), Tube([(-.066, .620, -.188), (-.050, .570, -.180), (0, .524, -.164), (.050, .570, -.180), (.066, .620, -.188)], [.0052], Mud, 5));
    m.Add(Tube((0, .524, -.180), (0, .150, -.206), .0058, Cream, 5), Lathe(8, Walnut, .003, (.020, -.030), (.014, -.022), (.014, .022), (.020, .030)).Roll(90).Move(0, .150, -.196));
    return m.Add(Flag(.34, .14, .09).Move(.105, .140, -.195));
  }

  private static Mesh Melon(double r) => Ball(r, Leaf, 10, 7).Repaint((c, _, p) => (int)Math.Floor((Math.Atan2(c.X, c.Z) / Math.Tau * 10) + 10) % 2 == 0 ? Pine : p).Add(Tube([(0, r * .96, 0), (.004, r * 1.14, 0), (.014, r * 1.22, 0)], [.0055, .0045, .003], Olive, 5));

  private static Mesh Explorer() {
    // Two pairs of eyes see more than one. The second one doesn't have to walk.
    V3 right = (-.176, .262, .112), left = (.142, .246, .112);
    var m = Mesh.Of(Slim(1.34).Scale(1, 1.42, 1).Lift(.060), Collar(.086, .332, .028));
    foreach (var s in _sides) m.Add(Tube([(s * .040, .110, 0), (s * .044, .030, .004)], [.036, .028], Sand, 8), Paw(Sand).Turn(s * 10).Move(s * .046, 0, .026));
    m.Add(Tube(Curve(3, (0, .120, -.060), (-.050, .050, -.110), (-.130, .030, -.130), (-.200, .060, -.110)), [.026, .025, .024, .022, .020, .018, .016, .013, .009, .002], Sand, 7).Banded(7, Sand, Sand, Clay, Sand, Sand, Clay, Sand, Walnut, Walnut));
    m.Add(Arm((-.064, .326, 0), right, Sand, .030), Arm((.064, .326, 0), left, Sand, .030));
    // A stick with everything on it that one can hang on a stick.
    m.Add(Staff(.62, .245).Tip(-5).Roll(5).Move(right), Beads([right + new V3(-.034, .374, -.033)], .024, Gold), Ribbonlike(right + new V3(-.026, .300, -.026)));
    m.Add(Lathe(9, Clay, .003, (.026, -.030, Clay), (.034, -.006, Clay), (.026, .020, Cream), (.013, .034, Clay), (.017, .046)).Move(left + new V3(.004, -.040, .010)), Tube([left + new V3(.004, .008, .010), left], [.006], Mud, 5));
    // The basket is larger than he is, and occupied.
    m.Add(Lathe(12, Straw, .006, (.088, .070, Straw.Shade), (.112, .110, Straw), (.118, .170, Tint), (.118, .204, Straw), (.112, .262), (.118, .282, Straw.Light), (.100, .284, Walnut), (0, .250, Walnut)).Border(a => .176 + Saw(a, 12, .020), .010, Cream).Move(0, .010, -.142));
    foreach (var s in _sides) m.Add(Tube([(s * .062, .262, -.092), (s * .072, .326, -.020), (s * .070, .290, .062), (s * .074, .200, .074)], [.0105], Mud, 5));
    m.Add(Lathe(10, Tint, .006, (.032, -.100, Cream), (.034, -.068, Tint), (.034, .068, Cream), (.032, .100)).Roll(90).Move(0, .064, -.176));
    m.Add(Lathe(10, Sand, 0, (.056, .230), (.056, .290), (.040, .316)).Move(0, 0, -.142), Meerkat(12).Scale(.78).Tip(-8).Turn(152).Move(0, .300, -.146));
    foreach (var s in _sides) m.Add(Mesh.Of(Tube([(s * .040, .284, .010), (s * .060, .306, .060), (s * .056, .304, .096)], [.019, .017, .016], Sand, 6), Paw(Sand).Scale(.56).Tip(24).Move(s * .056, .290, .104)).Turn(152).Move(0, 0, -.142));
    return m.Add(Meerkat().Tip(-14).Move(0, .348, .002));
  }

  private static Mesh Ribbonlike(V3 at) => Mesh.Of(Ribbon(.026, .110, Tint).Turn(30).Move(at + new V3(-.012, 0, .012)), Ribbon(.024, .088, Cream).Turn(-50).Move(at + new V3(.012, 0, .010)), Ribbon(.024, .120, Tint.Light).Turn(170).Move(at + new V3(0, 0, -.014)));

  // The fleet. Everybody who can swim has been volunteered ----------------------------------------------------------------------------------------

  /// <summary>A zebra at the helm; the head of the tribe goes on top, .346 above the hooves.</summary>
  private static Mesh Mate(V3 right, V3 left, double k = .64) {
    var m = Lathe(12, Tint, .006, (.112, 0), (.104, .130, Gold), (.106, .152, Tint), (.106, .250), (.082, .316), (.050, .346));
    m.Stencil(p => p.Y < .16 ? -1 : (p.Y - p.X) - .288, _ => Cream.Light).Stencil(p => p.Y < .16 || (p.Y - p.X) < .291 ? -1 : .009 - Math.Abs((((p.Y + (Math.Abs(p.X) * .5)) * 1000 % 42) / 1000) - .021), paint => paint.Ramp == Cream.Ramp ? Ink : paint);
    return m.Add(Collar(.108, .312, .030), Arm((-.094, .286, 0), right, Cream.Light, .032, Ink), Arm((.094, .286, 0), left, Cream.Light, .032, Ink)).Scale(k);
  }

  private static readonly V3 _steer = (.104, .196, .112);
  private static V3 Mirrored(V3 at) => at with { X = -at.X };

  private static Mesh Mast(double height, double r = .016) => Units.Mast(height, r);

  /// <summary>Square, with a zigzag across it that one can read from the other shore.</summary>
  private static Mesh Sail(double w, double h, double belly) {
    const int TEETH = 8;
    var m = Units.Sail(w, h, belly, Tint, (_, v) => v is < .16 or > .86);
    for (var i = 0; i < TEETH; i++) {
      var u = ((i + .5) / TEETH * 2) - 1;
      m.Add(Layer([(-w * .056, -h * .075), (w * .056, -h * .075), (0, h * .075)], .004, Cream, 0, back: true).Roll(i % 2 * 180).Turn(u * belly * 420).Move(u * w * .475, h * .50, (belly * (1 - (u * u * .85)) * Math.Sin(Math.PI * .50)) + .001).Wind(_ => .22));
    }
    return m;
  }

  /// <summary>Whoever says that he looks fat has never asked him to carry anything.</summary>
  private static Mesh Hippo(bool open) {
    Paint skin = Basalt.Light, belly = Rose.Shade;
    var up = open ? .030 : 0;
    var m = Mesh.Of(Twin(skin, .020, (.120, .000, -.250), (.096, .074 + up, -.230), (.180, .000, -.080), (.150, .096 + up, -.080), (.166, .000, .090), (.132, .094 + up, .090), (.070, .108 + up, -.070), (.064, .106 + up, .080)), Twin(belly, .012, (.156, .004, -.080), (.104, .004, -.236), (.144, .004, .080), (.070, -.056, -.180), (.080, -.056, .050)));
    m.Add(Tube([(0, .050, -.236), (0, .040, -.268), (0, .016, -.278)], [.016, .013, .017], skin, 6));
    var top = Mesh.Of(Twin(skin, .013, (.082, .000, -.030), (.080, .066, -.020), (.046, .090, -.006), (.062, .000, .070), (.060, .056, .066), (.092, .000, .140), (.088, .034, .150), (.056, .056, .140), (.084, .004, .186), (.050, .044, .188)));
    foreach (var s in _sides) {
      top.Add(Ball(.0280, skin, 8, 6).Move(s * .050, .082, .020), Eye((s * .0640, .094, .036), s * 46, 14, .74, -s), Ball(.0115, Ink.Shade, 7, 5).Scale(1.1, .7, 1).Move(s * .034, .052, .172));
      top.Add(Lathe(8, skin, .003, (.017, 0), (.019, .010), (.012, .020)).Smooth(false).Tip(-20).Roll(s * -36).Move(s * .065, .081, -.014), Drop(.0095, Rose, 6, 1, .3, back: true).Tip(-12).Turn(s * 20).Move(s * .071, .095, -.002));
    }
    var low = Twin(skin.Shade, .011, (.074, -.034, -.020), (.078, -.006, -.020), (.080, -.040, .130), (.086, -.006, .150), (.060, -.036, .172), (.064, -.008, .182));
    if (!open) return m.Add(Mesh.Of(top, low.Move(0, .002, 0)).Move(0, .032, .150));
    // The inside, which is most of him.
    top.Add(Twin(Rose.Shade, .002, (.066, -.004, .000), (.052, -.004, .070), (.078, -.004, .136), (.070, -.004, .172), (.050, .010, .080)));
    low.Add(Twin(Rose, .002, (.064, -.002, .000), (.074, -.002, .140), (.052, -.002, .168), (.050, -.012, .080)), Twin(Coral, .005, (.034, -.004, .010), (.032, .008, .020), (.036, -.004, .110), (.030, .008, .104), (0, .004, .128)));
    foreach (var s in _sides) {
      low.Add(Lathe(7, Cream, .002, (.0150, -.010), (.0150, .034), (.0080, .052), (0, .054)).Tip(10).Move(s * .066, .000, .142), Lathe(6, Cream, 0, (.0090, -.006), (.0080, .018), (0, .024)).Tip(20).Move(s * .024, .000, .164));
      top.Add(Lathe(7, Cream, .002, (.0135, -.010), (.0130, .022), (0, .036)).Tip(170).Move(s * .070, .000, .138), Lathe(6, Cream, 0, (.0085, -.006), (.0080, .014), (0, .020)).Tip(160).Move(s * .026, .002, .168));
    }
    return m.Add(low.Tip(-4).Move(0, .060, .140), top.Tip(-58).Move(0, .082, .128), Twin(Crimson.Shade, .004, (.068, .046, .118), (.066, .120, .108), (.060, .050, .148), (.058, .110, .136)));
  }

  private static Mesh Raft() {
    // Sit down, they said. It's only a short way, they said.
    var m = Hippo(false);
    m.Add(Twin(Tint, .008, (.176, .034, -.190), (.176, .034, .062), (.150, .110, -.190), (.150, .110, .062), (.074, .126, -.190), (.074, .126, .062)));
    for (var i = 0; i < 6; i++) foreach (var s in _sides) m.Add(Layer([(-.018, 0), (.018, 0), (0, .032)], .003, Cream, 0, back: true).Tip(-18).Turn(s * 90).Move(s * .1755, .044, -.166 + (i * .041)));
    for (var i = 0; i < 7; i++) m.Add(Block(.330 - (i % 2 * .016), .018, .040, i % 2 == 0 ? Birch : Oak.Light, .005).Move(i % 3 * .004, .134, -.196 + (i * .043)));
    foreach (var s in _sides) m.Add(Block(.022, .014, .310, Walnut, .004).Move(s * .118, .150, -.066));
    m.Add(Mast(.46).Move(0, .140, -.160), Units.Yard(.34).Move(0, .572, -.150), Units.Yard(.30, .009).Move(0, .282, -.150), Sail(.31, .280, .046).Move(0, .286, -.142), Pennant(.12, .07).Move(.006, .600, -.160));
    V3 right = (-.166, .214, .096);
    m.Add(Mate(right, _steer, .54).Move(0, .146, .040), Mesh.Of(Peg(.010, .42, Birch, 0, 6).Lift(-.200), Lathe(7, Tint, .002, (.013, .150), (.013, .180))).Tip(-6).Roll(10).Move((right * .54) + new V3(0, .146, .040)));
    m.Add(Sackling(.040, .080).Move(.118, .142, -.110), Lathe(9, Clay, .003, (.020, 0), (.030, .020), (.020, .046), (.011, .056, Tint), (.015, .066)).Move(-.116, .142, -.100));
    return m.Add(Bird(Clay).Turn(-28).Move(.020, .112, .156));
  }

  private static Mesh Sackling(double r, double h) => Lathe(8, Sand, .003, (r * .7, 0), (r, h * .24), (r * .94, h * .55), (r * .40, h * .82, Tint), (r * .40, h * .88, Sand), (r * .62, h)).Whittle(r * .05, 3).Smooth(false);

  private static Mesh Scout() {
    // Woven out of reed by somebody who had a stork in mind, and an evening to spare.
    var m = new Mesh();
    V3[] keel = Curve(4, (0, .170, -.330), (0, .066, -.236), (0, .016, -.080), (0, .018, .090), (0, .066, .220), (0, .160, .260), (0, .236, .256));
    double Thick(int i) => .056 * Math.Pow(Math.Sin(Math.PI * Math.Min(1, (i + 3) / 22.0)), .7);
    foreach (var (x, k, y) in ((double, double, double)[])[(0, 1.10, -.014), (.056, .92, .010), (-.056, .92, .010)]) {
      var path = keel.Select((p, i) => p + new V3(x * Math.Min(1, Thick(i) / .044), y * Thick(i) / .056, 0)).ToArray();
      if (x != 0) path = path[..19];
      m.Add(Tube(path, [.. path.Select((_, i) => Math.Max(.012, Thick(i) * k))], x == 0 ? Straw.Shade : Straw, 8).Smooth(false).Banded(8, Straw, Straw, Straw.Light, Sand));
    }
    foreach (var i in (int[])[3, 7, 11, 15]) {
      var (t, a) = ((Thick(i) * (i is 7 or 11 ? .89 : .94)) + .003, .056 * Math.Min(1, Thick(i) / .044));
      (double, double)[] around = [(0, t * 1.10), (a, t), (a + (t * .7), t * .74), (a + (t * .98), 0), (a + (t * .7), -t * .74), (a, -t), (0, -t * 1.30), (-a, -t), (-a - (t * .7), -t * .74), (-a - (t * .98), 0), (-a - (t * .7), t * .74), (-a, t)];
      m.Add(Sweep([.. Enumerable.Range(0, 13).Select(j => keel[i] + new V3(around[j % 12].Item1, around[j % 12].Item2 + .006, 0))], 5, (_, _) => .0085, Tint));
    }
    m.Add(Tube([.. keel[18..]], [.030, .027, .024, .022, .021, .021, .022], Straw, 8).Smooth(false).Banded(8, Straw, Straw.Light));
    m.Add(Ball(.037, Straw.Light, 10, 7).Scale(.88, .9, 1.1).Move(0, .256, .266), Lathe(7, Adobe, .002, (.0165, 0), (.0110, .048), (0, .094)).Tip(100).Move(0, .252, .290), Torus(.0245, .0070, Tint, 10, 5).Move(0, .224, .256));
    foreach (var s in _sides) m.Add(Lathe(8, Cream, .001, (.0125, 0), (.0110, .004)).Tip(90).Turn(s * 66).Move(s * .0275, .264, .278), Ball(.0070, Ink, 6, 4).Move(s * .0335, .264, .2805));
    for (var i = -1; i <= 1; i++) m.Add(Plate(Petal(.026, .066, .6), .010, i == 0 ? Tint : Tint.Light, .003).Tip(-62).Turn(i * 24).Move(i * .008, .280, .254), Plate(Petal(.034, .100, .6), .012, i == 0 ? Tint : Cream, .003).Tip(-24).Turn(i * 26).Move(i * .012, .156, -.322));
    m.Add(Block(.120, .012, .190, Oak, .004).Move(0, .064, -.020));
    m.Add(Mast(.58).Move(0, .06, -.100), Mesh.Of(Plate([(.020, .010), (.290, .055), (.186, .235), (.020, .460)], .018, Tint, .006)).Turn(62).Move(0, .180, -.100).Wind(_ => .18), Tube((0, .192, -.100), (.1345, .235, -.3530), .0115, Walnut, 6), Pennant(.15, .07).Turn(35).Move(0, .650, -.100));
    for (var i = 0; i < 4; i++) m.Add(Plate([(-.026, -.020), (.026, -.020), (0, .022)], .025, Cream, 0).Roll(i % 2 * 180).Move(.066 + (i * .046), .118 + (i % 2 * .004), 0).Turn(62).Move(0, .180, -.100).Wind(_ => .18));
    return m.Add(Mate(Mirrored(_steer), _steer, .62).Move(0, .070, .030));
  }

  /// <summary>Swims like a log, looks like a log, and people keep making the same mistake.</summary>
  private static Mesh Croc(Paint skin, Paint belly, double open, Paint crest) {
    var m = Mesh.Of(Twin(skin, .015, (.074, .004, -.170), (.058, .076, -.160), (.108, .004, .000), (.086, .094, .000), (.034, .108, .000), (.086, .004, .130), (.066, .088, .130)), Twin(belly, .010, (.096, .008, .000), (.066, .008, -.160), (.076, .008, .120), (.050, -.050, .000), (.036, -.038, -.150), (.040, -.040, .110)));
    m.Add(Tube([(0, .040, -.140), (0, .036, -.220), (.012, .038, -.296), (.050, .044, -.350), (.100, .050, -.366)], [.074, .054, .038, .024, .008], skin, 8).Smooth(false));
    foreach (var (z, x, y, k) in ((double, double, double, double)[])[(.096, .040, .092, 1), (.044, .046, .100, 1.1), (-.010, .046, .102, 1.1), (-.064, .042, .096, 1.1), (-.116, .034, .086, 1), (-.166, .024, .080, .95), (-.214, .013, .078, .9)]) foreach (var s in _sides) m.Add(Hull(crest, 0, (-.013 * k, -.012, -.020 * k), (.013 * k, -.012, -.020 * k), (-.013 * k, -.012, .020 * k), (.013 * k, -.012, .020 * k), (0, .024 * k, -.010 * k)).Move(s * x, y, z));
    foreach (var (x, y, z) in ((double, double, double)[])[(.006, .072, -.256), (.018, .066, -.296), (.046, .062, -.330)]) m.Add(Hull(crest, 0, (-.008, -.012, -.016), (.008, -.012, -.016), (-.008, -.012, .016), (.008, -.012, .016), (0, .022, -.008)).Move(x, y, z));
    foreach (var s in _sides) foreach (var z in (double[])[-.120, .100]) m.Add(Tube([(s * .076, .030, z), (s * .132, .020, z + .012), (s * .150, -.020, z + .034)], [.026, .021, .014], skin.Shade, 6).Smooth(false));
    var top = Mesh.Of(Twin(skin, .010, (.064, .000, -.050), (.058, .056, -.046), (.030, .070, -.030), (.052, .000, .040), (.044, .044, .034), (.022, .052, .030)), Twin(skin, .009, (.046, .000, .020), (.040, .036, .024), (.028, .000, .220), (.022, .024, .216), (.034, .000, .252), (.026, .028, .250), (.022, .002, .276), (.016, .018, .274)));
    foreach (var s in _sides) top.Add(Ball(.0215, skin, 8, 5).Move(s * .036, .064, -.004), Eye((s * .0470, .072, .008), s * 52, 8, .66, -s), Ball(.0060, Ink, 6, 4).Move(s * .012, .029, .260));
    for (var i = 0; i < 6; i++) foreach (var s in _sides) top.Add(Cone(.0095, i % 2 == 0 ? .024 : .017, Cream, 4).Tip(180).Move(s * (.0410 - (i * .0024) + (i == 5 ? .006 : 0)), .002, .062 + (i * .036)));
    var low = Twin(belly, .008, (.056, -.026, -.050), (.058, -.002, -.050), (.040, -.024, .040), (.044, -.002, .040), (.026, -.018, .240), (.029, -.002, .246));
    low.Add(Twin(Coral.Shade, .003, (.030, -.003, .010), (.028, .004, .016), (.018, -.003, .190), (.014, .004, .184)));
    for (var i = 0; i < 5; i++) foreach (var s in _sides) low.Add(Cone(.0085, .019, Cream, 4).Move(s * (.0390 - (i * .0024)), -.004, .076 + (i * .038)));
    return m.Add(top.Tip(-open).Move(0, .046, .168), low.Tip(open * .25).Move(0, .040, .170));
  }

  private static Mesh Rammer() {
    var m = Croc(Olive, Straw, 17, Olive.Light);
    // The only animal on the river that may walk in there. He does the teeth on Mondays.
    m.Add(Bird(Stone.Light, 1.15).Turn(200).Move(0, .040, .330));
    m.Add(Twin(Tint, .008, (.112, .044, -.140), (.112, .044, .100), (.092, .108, -.140), (.092, .108, .100), (.036, .126, -.140), (.036, .126, .100)), Slab([.. Circle(1, 14).Select(p => (p.X * .092, p.Y * .150))], .018, Oak, .004).Move(0, .126, -.020));
    foreach (var s in _sides) {
      for (var i = 0; i < 3; i++) {
        var z = -.104 + (i * .078);
        m.Add(Layer([(-.020, 0), (.020, 0), (0, .034)], .003, Cream, 0, back: true).Tip(-16).Turn(s * 90).Move(s * .1115, .056, z), Tube((s * .078, .150, z + .024), (s * .262, -.020, z - .012), .0075, Birch, 5), Block(.056, .010, .032, Birch, .003).Roll(s * -40).Move(s * .278, -.032, z - .016));
      }
    }
    m.Add(Mast(.52, .018).Move(0, .13, -.152), Units.Yard(.38).Move(0, .604, -.138), Sail(.36, .300, .056).Move(0, .302, -.130), Pennant(.17, .08).Move(.006, .664, -.152));
    return m.Add(Mate(Mirrored(_steer), _steer, .60).Move(0, .140, .060));
  }

  private static Mesh Bomber() {
    // One tickles him, he sneezes, and on the other side of the bay there's fruit salad.
    var m = Hippo(true).Add(Melon(.062).Tip(-30).Move(0, .132, .226));
    m.Add(Twin(Tint, .008, (.180, .056, -.180), (.180, .056, .030), (.150, .134, -.180), (.150, .134, .030), (.074, .150, -.180), (.074, .150, .030)), Slab([.. Circle(1, 16).Select(p => (p.X * .140, p.Y * .120))], .018, Oak, .004).Move(0, .148, -.068));
    for (var i = 0; i < 5; i++) foreach (var s in _sides) m.Add(Layer([(-.018, 0), (.018, 0), (0, .032)], .003, Cream, 0, back: true).Tip(-20).Turn(s * 90).Move(s * .1795, .066, -.156 + (i * .042)));
    m.Add(Mast(.50, .017).Move(0, .10, -.272), Units.Yard(.34).Move(0, .584, -.259), Sail(.32, .250, .036).Move(0, .332, -.252), Pennant(.15, .075).Move(.006, .620, -.272));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.090, .198, -.052), (-.036, .198, -.090), (-.078, .198, -.106), (-.070, .246, -.082)]) m.Add(Melon(.031).Tip(x * 400).Turn(z * 900).Move(x, y, z));
    V3 right = (-.150, .230, .120), at = (right * .62) + new V3(.070, .160, -.046);
    V3 way = (new V3(.026, .268, .172) - at).Unit;
    m.Add(Mate(right, _steer, .62).Move(.070, .160, -.046), Tube(at - (way * .070), at + (way * .125), .0062, Birch, 5), Plate(Petal(.036, .096, .5), .009, Cream, .003).Turn(90).Aim(way).Move(at + (way * .112)));
    return m;
  }

  private static Mesh Juggernaut() {
    // He was told that it's shallow. By now it's a matter of honor.
    Paint skin = Granite;
    var m = Mesh.Of(Twin(skin, .024, (.140, .000, -.360), (.112, .130, -.340), (.214, .000, -.160), (.176, .180, -.180), (.090, .212, -.160), (.204, .000, .090), (.160, .176, .090), (.080, .206, .080), (.110, .000, .230), (.096, .130, .210)), Twin(skin.Shade, .014, (.190, .004, -.160), (.120, .004, -.340), (.180, .004, .090), (.090, .004, .220), (.100, -.056, -.180), (.100, -.056, .080)));
    var head = Mesh.Of(Twin(skin, .016, (.108, -.040, -.090), (.118, .090, -.100), (.066, .160, -.070), (.104, -.050, .050), (.110, .096, .046), (.056, .154, .026), (.074, -.040, .110), (.072, .092, .116), (.038, .134, .086)));
    foreach (var s in _sides) {
      (double, double)[] ear = [(0, .070), (.060, .100), (.128, .098), (.176, .050), (.176, -.024), (.140, -.088), (.080, -.116), (.030, -.090), (0, -.040)];
      head.Add(Mesh.Of(Plate([.. ear], .022, skin, .008), Plate([.. ear.Select(p => ((p.Item1 * .74) + .030, p.Item2 * .72))], .028, Tint, .002)).Scale(s, 1, 1).Turn(s * 30).Move(s * .100, .070, -.040), Eye((s * .0835, .078, .086), s * 58, 8, 1.10, -s));
      head.Add(Tube(Curve(3, (s * .054, -.022, .086), (s * .078, -.050, .150), (s * .084, -.016, .206)), [.024, .024, .022, .019, .014, .008, .001], Cream, 8), Lathe(9, Gold, .002, (.0275, -.007), (.0275, .009)).Aim((s * .03, -.4, .8)).Move(s * .066, -.038, .120));
    }
    head.Add(Twin(Tint, .007, (.074, .108, .086), (.030, .150, .084), (.094, .118, -.050), (.056, .170, -.056)), Studs([(-.040, .102, .1085), (0, .098, .1160), (.040, .102, .1085)], .0165, Gold, Cream));
    // The trunk is up: it's his snorkel, his periscope, and the signal for lunch.
    head.Add(Tube(Curve(4, (0, .040, .080), (0, -.010, .150), (0, .040, .206), (0, .140, .196), (0, .236, .214)), [.054, .052, .050, .047, .044, .042, .040, .038, .036, .034, .033, .032, .031, .030, .029, .029, .030], skin, 9).Banded(9, skin, skin, skin.Light), Torus(.0290, .0070, Rose.Shade, 9, 4).Tip(10).Move(0, .238, .2145));
    m.Add(head.Move(0, .130, .216));
    m.Add(Tube([(0, .130, -.336), (.010, .090, -.388), (.026, .040, -.396)], [.018, .013, .009], skin, 6), Ball(.020, Ink, 7, 5).Scale(1, 1.5, 1).Move(.028, .020, -.396));
    // Cloth, tower, captain, in the order in which they get wet.
    m.Add(Twin(Tint, .010, (.216, .050, -.270), (.216, .050, .070), (.184, .180, -.270), (.176, .180, .070), (.090, .220, -.266), (.088, .220, .066)));
    for (var i = 0; i < 7; i++) foreach (var s in _sides) m.Add(Layer([(-.021, 0), (.021, 0), (0, .040)], .003, i % 2 == 0 ? Cream : Gold, 0, back: true).Tip(-13).Turn(s * 90).Move(s * .2150, .062, -.240 + (i * .047)));
    m.Add(Lathe(12, Clay, .007, (.142, .206, Clay), (.132, .300, Tint), (.130, .336, Clay), (.126, .380), (.140, .392, Clay.Light), (.140, .410)).Border(a => .309 + Saw(a, 12, .018), .009, Cream).Move(0, 0, -.090));
    for (var i = 0; i < 9; i++) m.Add(Box(.034, .034, .026, Clay.Light, .005).Move(0, .404, .126).Turn(i * 40).Move(0, 0, -.090));
    foreach (var a in (double[])[-52, 0, 52, 128, 232]) m.Add(Cities.Arch(.026, .048, GlowWindow, Walnut).Tip(-4).Move(0, .232, .1370).Turn(a).Move(0, 0, -.090));
    m.Add(Mate(Mirrored(_steer), _steer, .84).Move(0, .356, -.090));
    m.Add(Mast(.50, .022).Move(0, .14, -.326), Units.Yard(.46, .014).Move(0, .606, -.308), Sail(.43, .260, .060).Move(0, .342, -.300), Pennant(.18, .09).Move(.006, .650, -.326));
    m.Add(Mast(.28, .014).Move(0, .18, .092), Units.Yard(.24, .010).Move(0, .430, .104), Units.Sail(.21, .140, .036, Cream).Move(0, .290, .108), Pennant(.12, .06).Move(.006, .456, .092));
    return m;
  }

  private static Mesh Dinghy() {
    // He tries to look like water. It isn't his best color.
    var m = Lathe(13, Sand, .005, (.058, -.046, Sand.Shade), (.112, -.024, Sand), (.142, .020), (.142, .046, Tint), (.140, .066, Tint.Light), (.124, .066, Birch), (.100, .010, Birch), (0, -.006)).Border(a => .012 + Saw(a, 13, .020), .009, Walnut).Scale(1, 1, 1.18);
    m.Add(Tube(Curve(3, (0, .024, -.150), (0, .044, -.216), (0, .096, -.246), (.012, .134, -.236)), [.034, .028, .023, .020, .018, .017, .016, .015, .014, .008], Sand, 8));
    m.Add(Chameleon().Move(0, .040, .000), Peg(.0085, .370, Birch, 0, 6).Move(0, .010, -.128), Thatch(.118, .062, .330, 10).Move(0, 0, -.128));
    foreach (var s in _sides) {
      V3 hand = (s * .148, .150, .084);
      m.Add(Grip((s * .042, .094, .054), (s * .102, .134, .066), hand, Tint, Tint.Light), Grip((s * .044, .080, -.070), (s * .104, .088, -.060), (s * .096, .040, -.044), Tint, Tint.Shade));
      m.Add(Mesh.Of(Tube((0, .070, 0), (0, -.196, 0), .0080, Birch, 6), Shell(.034).Move(0, -.206, 0)).Aim((-s * .72, .64, -.10)).Move(hand));
    }
    return m;
  }

  /// <summary>Half of a small gourd, for ladling, drinking and rowing.</summary>
  private static Mesh Shell(double r) => Ball(r, Sand, 8, 6).Scale(.92, 1.25, .46).Repaint((c, _, p) => c.Y > r * .5 ? Tint : p);

  /// <summary>Sits there, waits, and doesn't take it personally.</summary>
  private static Mesh Vulture(double k = 1, bool captain = false) {
    var m = Mesh.Of(Ball(.062, Ink.Light, 10, 7).Scale(.96, 1.16, .94).Tip(14).Lift(.070), Torus(.030, .015, captain ? Tint : Cream, 9, 5).Tip(24).Move(0, .130, .030), Tube([(0, .124, .024), (0, .150, .058), (0, .152, .080)], [.018, .016, .018], Rose.Shade, 6), Ball(.026, Rose.Shade, 9, 6).Scale(.92, .94, 1.1).Move(0, .158, .084));
    m.Add(Twin(Sand.Shade, .003, (.013, .150, .102), (.011, .168, .102), (.008, .150, .126), (.007, .164, .124), (0, .136, .136)), Hull(Ink, 0, (-.030, .030, -.040), (.030, .030, -.040), (-.022, .046, -.050), (.022, .046, -.050), (-.026, -.020, -.082), (.026, -.020, -.082)));
    foreach (var s in _sides) m.Add(Ball(.0066, Ink, 6, 4).Move(s * .0215, .166, .096), Hull(Ink, .003, (s * .046, .116, .010), (s * .058, .060, .020), (s * .058, .064, -.030), (s * .034, .000, -.060), (s * .040, .110, -.036), (s * .046, .010, -.040)), Tube((s * .020, .012, .010), (s * .020, -.006, .014), .0070, Cream.Shade, 5));
    if (captain) m.Add(Tube([(.018, .183, .092), (.027, .166, .092), (.026, .160, .076)], [.0024], Ink.Shade, 4), Drop(.0105, Ink.Shade, 7, 1, .3, back: true).Turn(62).Move(.0228, .166, .0955));
    return m.Scale(k);
  }

  private static Mesh Pirate() {
    var m = Croc(Ink.Light, Ink, 12, Tint);
    m.Add(Twin(Ink, .008, (.110, .044, -.140), (.110, .044, .100), (.090, .108, -.140), (.090, .108, .100), (.036, .126, -.140), (.036, .126, .100)), Slab([.. Circle(1, 14).Select(p => (p.X * .092, p.Y * .150))], .018, Walnut, .004).Move(0, .126, -.020));
    m.Add(Mast(.52, .017).Move(0, .13, -.110), Units.Yard(.38).Move(0, .612, -.096), Units.Sail(.36, .310, .066, Ink).Move(0, .298, -.090), Pennant(.17, .085).Move(.006, .668, -.110));
    // His portrait. It doesn't need more than that.
    foreach (var s in _sides) m.Add(Plate([(-.110, 0), (.110, 0), (.110, .018), .. Enumerable.Range(0, 11).Select(i => (.110 - (i * .022), i % 2 == 0 ? .020 : .054)), (-.110, .018)], .012, Tint, .002).Scale(1, s, 1).Move(0, .168 - (s * .066), .001).OnSail(.36, .310, .066).Move(0, .298, -.090));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .302, -.066), (x + .034, .302, -.066), (x, .238, -.072), (x - .03, .307, -.080), (x + .03, .307, -.080)));
    // The crew isn't here for the sailing. They think ahead.
    m.Add(Vulture(1.32, true).Move(0, .154, .040), Vulture(.90).Turn(28).Move(-.128, .624, -.096));
    return m.Add(Tube(Curve(2, (.022, .140, -.138), (.060, .200, -.190), (.090, .240, -.200)), [.010], Walnut, 5));
  }

  // At home -----------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>A roof of straw, painted by somebody who knows which council this is.</summary>
  private static Mesh Thatch(double r, double h, double y, int sides = 10) => Lathe(sides, Tint, .004, (r, y, Straw), (r * 1.02, y + (h * .10), Tint), (r * .62, y + (h * .52)), (r * .16, y + (h * .92), Straw), (r * .20, y + h), (0, y + (h * 1.16))).Map(p => Math.Abs(p.Y - y) < 1e-6 && Math.Abs(p.X) + Math.Abs(p.Z) > .001 ? p + new V3(0, -h * .07 * (1 + Math.Cos(Math.Atan2(p.X, p.Z) * sides / 2)), 0) : p);

  private static Mesh Hut(double r, double h, double roof, int sides = 10) => Mesh.Of(Lathe(sides, Clay.Light, .003, (r * 1.02, 0), (r, h)), Thatch(r * 1.52, roof, h * .92, sides));

  public override Mesh Hall() {
    // The last tree, next to the last waterhole. It has a room for everybody, and one for whoever is late.
    Paint bark = Clay.Light;
    var m = Mesh.Of(Lathe(12, Sand, .005, (.224, 0), (.216, .014)).Smooth(false), Lathe(11, bark, .010, (.168, .010, Clay), (.142, .050, bark), (.128, .130), (.126, .210), (.134, .280), (.116, .312)).Smooth(false).Whittle(.006, 4));
    foreach (var a in (double[])[-20, 100, 160, 225, 285]) m.Add(Hull(bark, .006, (-.030, .010, .110), (.030, .010, .110), (-.016, .110, .100), (.016, .110, .100), (-.014, .010, .200), (.014, .010, .200)).Turn(a));
    // Branches that look like roots. Some say that somebody planted it upside down, in a hurry.
    foreach (var (a, l, h, r) in ((double, double, double, double)[])[(-35, .130, .480, .040), (60, .120, .440, .038), (150, .130, .490, .040), (225, .110, .420, .036)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      V3 top = (sin * l, h, cos * l);
      m.Add(Tube([(sin * .060, .270, cos * .060), (sin * l * .84, h - .090, cos * l * .84), top], [r, r * .66, r * .34], bark, 7).Smooth(false));
      foreach (var t in (double[])[-46, 50]) { var (s2, c2) = Math.SinCos((a + t) * Math.PI / 180); m.Add(Tube([(sin * l * .80, h - .100, cos * l * .80), (sin * l * .80 + (s2 * .040), h - .046, cos * l * .80 + (c2 * .040))], [r * .44, r * .20], bark, 5).Smooth(false)); }
      if (a is 150 or 225) m.Add(Rock(.056, .030, .050, 14, (int)a, Olive, .003).Soften().Move(top + new V3(0, .010, 0)));
      else m.Add(Hut(.044, .050, .078).Move(top + new V3(0, -.006, 0)), Lathe(9, Oak, .002, (.058, -.014), (.058, -.004)).Move(top), Cities.Pane(.018, .022, null, Walnut).Move(0, .020, .044).Turn(45).Move(top));
    }
    m.Add(Rock(.040, .024, .036, 14, 5, Olive.Light, .003).Soften().Move(-.030, .350, -.040), Hut(.060, .058, .100, 12).Move(0, .306, 0), Cities.Pane(.020, .026, null, Walnut).Move(0, .334, .0605).Turn(45));
    // A gallery halfway up, with a roof over it for the debates that take longer.
    m.Add(Lathe(12, Oak, .003, (.176, .168), (.176, .180)).Smooth(false), Lathe(12, Tint, .004, (.196, .232, Straw), (.196, .240, Tint), (.126, .284)).Open().Border(a => .249 + Saw(a, 12, .012), .008, Cream));
    for (var i = 0; i < 8; i++) m.Add(Peg(.0060, .068, Walnut, 0, 5).Move(0, .176, .168).Turn((i * 45) + 22.5));
    foreach (var a in (double[])[0, 90]) m.Add(Cities.Arch(.030, .048, GlowWindow, Walnut).Move(0, .180, .1230).Turn(a));
    m.Add(Cities.Arch(.062, .100, Mud.Shade, Cream).Tip(-6).Move(0, .012, .1530).Turn(45), Lathe(9, Tint, .002, (.030, 0, Gold), (.030, .008, Tint), (.014, .012, Gold), (0, .013)).Tip(84).Move(0, .140, .1400).Turn(45));
    // The ladder is for everybody with hands. The others have asked for a lift since the beginning.
    var ladder = new Mesh();
    foreach (var s in _sides) ladder.Add(Tube((s * .016, .012, .216), (s * .014, .204, .176), .0052, Birch, 5));
    for (var i = 0; i < 6; i++) ladder.Add(Block(.032, .0060, .0070, Birch.Light, 0).Move(0, .036 + (i * .028), .2110 - (i * .0058)));
    m.Add(ladder.Turn(8), Lathe(8, Clay, .003, (.020, .012), (.030, .034), (.020, .058), (.025, .068, Tint), (.021, .074)).Move(.060, 0, .186), Lathe(8, Adobe, .002, (.014, .012), (.021, .028), (.012, .046)).Move(.186, 0, .040));
    return m;
  }

  public override Mesh House() {
    // Built by the weaver birds. They charge by the straw.
    var m = Mesh.Of(Lathe(11, Straw, 0, (.052, .010, Straw.Shade), (.088, .040, Straw), (.100, .082, Straw.Light), (.096, .118, Straw), (.074, .152), (.040, .168)).Smooth(false).Whittle(.003, 6), Lathe(9, Clay, .003, (.076, 0), (.066, .016)).Smooth(false));
    var dice = new Dice(4);
    for (var i = 0; i < 16; i++) { var y = dice.Range(.030, .110); m.Add(Hull(i % 3 == 0 ? Sand.Shade : Straw.Light, 0, (-.027, 0, -.003), (.027, 0, -.003), (0, .006, .005), (0, -.006, .005)).Roll(dice.Jitter(30)).Move(0, y, y < .06 ? .083 + ((y - .04) * .3) : .096).Turn((i * 22.5) + 11)); }
    m.Add(Thatch(.112, .130, .128, 12).Border(a => .158 + Saw(a, 12, .020), .010, Cream));
    foreach (var (a, y, k) in ((double, double, double)[])[(0, .078, 1), (90, .090, .66)]) m.Add(Mesh.Of(Lathe(10, Oak, .002, (.036, 0), (.038, .012), (.027, .016)).Smooth(false), Lathe(10, a > 0 ? GlowWindow : Mud.Shade, 0, (.0275, 0), (.0275, .0145))).Tip(90).Scale(k, k, 1).Move(0, y, .0930).Turn(a));
    return m.Add(Tube((0, .036, .080), (0, .036, .114), .0052, Walnut, 5), Bird(Tint, .62).Turn(40).Move(0, .040, .102));
  }
}
