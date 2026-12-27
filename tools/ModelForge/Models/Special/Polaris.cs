using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Units;

namespace ModelForge.Models.Special;

/// <summary>
/// Before the thaw. They were there for the last ice age, they liked it, and they have kept the best parts of it: some of the animals, most of the
/// bones, and all of the weather.
/// </summary>
public sealed class Polaris() : Edition("polaris") {
  // Bones ----------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Ice_(double r = .215) => Stand(r, IceBase);
  private static Mesh LongIce(double w, double l) => Slab([.. Circle(1, 20).Select(p => (p.X * w, p.Y * l))], .042, Tint, .009, top: IceBase);

  /// <summary>Skull of something with longer teeth than anybody has had since. Origin where the neck was, looking towards +Z.</summary>
  private static Mesh Saber(double k = 1, bool stripe = true) {
    var m = Mesh.Of(
      Hull(Cream, .008, (-.104, .006, .000), (.104, .006, .000), (-.112, .034, -.050), (.112, .034, -.050), (-.074, .098, -.060), (.074, .098, -.060), (-.062, .108, .010), (.062, .108, .010), (-.068, .016, .110), (.068, .016, .110), (-.052, .060, .108), (.052, .060, .108), (-.066, .050, -.120), (.066, .050, -.120)),
      Hull(Cream, .006, (-.052, .004, .090), (.052, .004, .090), (-.044, .058, .086), (.044, .058, .086), (-.036, -.004, .172), (.036, -.004, .172), (-.026, .030, .168), (.026, .030, .168)));
    foreach (var s in _sides) {
      m.Add(Tube([(s * .054, .012, .118), (s * .108, .004, .078), (s * .122, .014, .020), (s * .104, .034, -.030)], [.010, .014, .012, .009], Cream, 6));
      m.Add(Hull(Ink, .003, (s * .040, .062, .098), (s * .088, .054, .070), (s * .046, .036, .112), (s * .086, .030, .088), (s * .070, .050, .104)), Ball(.0095, GlowFrost, 7, 5).Move(s * .066, .046, .104), Ball(.008, Ink, 6, 4).Move(s * .012, .020, .171));
      m.Add(Tooth([(s * .040, .010, .140), (s * .092, -.030, .146), (s * .116, -.090, .126), (s * .112, -.148, .096)], .0190));
    }
    for (var i = -1; i <= 1; i++) m.Add(Cone(.0075, .022, Cream.Light, 4).Tip(180).Move(i * .014, -.002, .165));
    if (stripe) foreach (var i in (int[])[-1, 0, 1]) m.Add(Hull(Tint, .001, ((i * .030) - .010, .107, .006), ((i * .030) + .010, .107, .006), ((i * .026) - .009, .110, .000), ((i * .026) + .009, .110, .000), ((i * .032) - .010, .074, .092), ((i * .032) + .010, .074, .092), ((i * .032) - .009, .079, .094), ((i * .032) + .009, .079, .094)));
    return m.Scale(k);
  }

  /// <summary>A tooth, a tusk or a claw: thick where it grew, and a point at the end.</summary>
  private static Mesh Tooth(V3[] through, double r, Paint? paint = null) {
    var path = Curve(3, through);
    return Tube(path, [.. path.Select((_, i) => r * (i == path.Length - 1 ? .05 : 1 - (.72 * Math.Pow(i / (path.Length - 1.0), 1.6))))], paint ?? Cream.Light, 7);
  }

  private static Mesh Bone(double l, double r) => Mesh.Of(Lathe(7, Cream, 0, (r, -l / 2), (r * .74, 0), (r, l / 2)), Ball(r * 1.42, Cream, 7, 5).Move(-r * .74, -l / 2, 0), Ball(r * 1.42, Cream, 7, 5).Move(r * .74, -l / 2, 0), Ball(r * 1.42, Cream, 7, 5).Move(-r * .74, l / 2, 0), Ball(r * 1.42, Cream, 7, 5).Move(r * .74, l / 2, 0));

  /// <summary>Fur in tatters, hanging down all the way around from a height of <paramref name="y"/>.</summary>
  private static Mesh Pelt(double r, double y, double h, int count, int seed, Paint one, Paint? other = null, double lean = 8) {
    var (m, dice) = (new Mesh(), new Dice(seed));
    for (var i = 0; i < count; i++) m.Add(Plate(Petal(r * 7.4 / count, h * dice.Range(.76, 1.06), .35), .018, i % 2 == 0 ? one : other ?? one.Shade, .005).Tip(180 + lean).Move(0, y, r).Turn(i * 360.0 / count));
    return m;
  }

  /// <summary>Somebody has put a hand there, 20,000 years ago or this morning.</summary>
  private static Mesh Print(double k, Paint paint) {
    var m = Hull(paint, .001, (-.022 * k, -.020 * k, 0), (.020 * k, -.022 * k, 0), (-.024 * k, .016 * k, 0), (.024 * k, .014 * k, 0), (0, -.030 * k, 0), (-.020 * k, -.018 * k, .005), (.018 * k, -.020 * k, .005), (-.022 * k, .014 * k, .005), (.022 * k, .012 * k, .005), (0, -.027 * k, .005));
    foreach (var (x, y, a, l) in ((double, double, double, double)[])[(-.019, .014, 16, .036), (-.007, .018, 5, .042), (.006, .018, -5, .040), (.018, .012, -16, .034), (-.026, -.006, 62, .028)]) m.Add(Block(.0095 * k, l * k, .010, paint, 0).Move(0, l * k * .5, 0).Roll(a).Move(x * k, y * k, 0));
    return m;
  }

  // Those who wear them --------------------------------------------------------------------------------------------------------------------

  public override Mesh Head() {
    // One doesn't see much of whoever is in there. It's enough that they see you.
    var m = Ball(R, SkinFrost, 18, 12).Move(_center);
    m.Stencil(p => p.Z < .02 ? -1 : .030 - Math.Abs(p.Y - .128 - (Math.Abs(p.X) * .10)), _ => Ink);
    foreach (var s in _sides) m.Add(Pin(Hull(GlowFrost, .002, (-.022, -.008, 0), (.022, -.004, 0), (-.020, .006, 0), (.024, .016, 0), (0, .002, .010)).Scale(s, 1, 1).Outward(), s * 22, 5, R + .001));
    m.Add(Pin(Block(.044, .006, .006, Ink, .001), 0, -22, R + .001));
    foreach (var s in _sides) foreach (var i in (int[])[0, 1]) m.Add(Pin(Block(.040, .007, .005, Snow, .001).Roll(s * 10), s * 40, -14 - (i * 8), R));
    m.Add(Bowl(Tint, -24, .018, 50, .006, 14), Lathe(12, Tint, .006, (.158, -.050), (.146, .000), (.106, .044)));
    // Teeth, as a collar. Not all of them are from the same animal.
    for (var i = 0; i < 12; i++) m.Add(Cone(.0125, .034 + (i % 3 * .008), Cream, 5).Tip(166).Move(0, -.010, .154).Turn(i * 30));
    m.Add(Pin(Print(1.5, Cream), 180, 12, R + .018));
    return m.Add(Saber(1.06).Tip(-4).Move(0, .176, .000));
  }

  private static readonly V3 _neck = (0, .384, 0);

  /// <summary>A shirt of hide, painted, and under it more hide.</summary>
  private static Mesh Body(double wide = 1) => Mesh.Of(Lathe(12, Tint, .007, (.118 * wide, .046, Mud.Shade), (.122 * wide, .100, Mud), (.112 * wide, .150, Tint), (.106 * wide, .214, Walnut), (.109 * wide, .240, Tint), (.118 * wide, .302), (.086 * wide, .366), (.05, .392)).Smooth(false), Pelt(.112 * wide, .162, .120, 11, 3, Mud, Walnut));

  private static Mesh Boots() {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Hull(Walnut, .008, (s * .026, .042, -.030), (s * .092, .042, -.030), (s * .026, .042, .110), (s * .092, .042, .104), (s * .034, .088, -.020), (s * .086, .088, -.020), (s * .034, .064, .094), (s * .086, .064, .090)));
    return m;
  }

  /// <summary>Hide up to the wrist, and fur where it ends.</summary>
  private static Mesh Arm_(V3 shoulder, V3 hand, double r = .036) => Mesh.Of(Limb(shoulder, hand, Tint.Shade, SkinFrost, r), Torus(r * 1.02, r * .34, Mud, 9, 5).Whittle(r * .10, 4).Aim(hand - V3.Lerp(shoulder, hand, .5) - new V3(Math.Sign(shoulder.X) * .022, .004, -.012)).Move(V3.Lerp(shoulder, hand, .80) + new V3(Math.Sign(shoulder.X) * .009, .002, -.005)));

  /// <summary>A blade that never has to be sharpened, only kept outside. Origin in the grip.</summary>
  private static Mesh IceBlade(double l, double w) => Mesh.Of(Hull(Ice, .004, (-w * .5, .034, 0), (w * .5, .034, 0), (0, .034, -.016), (0, .034, .016), (-w * .62, l * .55, 0), (w * .50, l * .66, 0), (0, l * .6, -.014), (0, l * .6, .014), (w * .10, l, 0)),
    Hull(Snow, .002, (-w * .30, .036, .010), (-w * .10, .036, .014), (-w * .40, l * .54, .008), (-w * .16, l * .58, .013), (0, l * .88, .004)), Bone(.090, .0125).Lift(-.010), Torus(.018, .0065, Mud, 8, 4).Lift(.034));

  /// <summary>Hide on a hoop of bone, with somebody's signature.</summary>
  private static Mesh Shield(double r = .114) => Mesh.Of(Lathe(12, Tint, .007, (r, 0, Cream), (r * 1.02, .020, Cream), (r * .84, .024, Tint), (r * .30, .032), (0, .033)).Smooth(false).Tip(90), Print(1.45, Cream).Move(0, -.004, .0335));

  private static Mesh Warrior() {
    V3 right = (-.190, .230, .102), left = (.166, .232, .114);
    var m = Mesh.Of(Ice_(), Boots(), Body(), Arm_((-.105, .328, 0), right), Arm_((.105, .328, 0), left), IceBlade(.330, .070).Tip(-4).Roll(13).Move(right), Shield().Turn(16).Move(left + new V3(.019, .006, .030)));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.040, .250, .112), (0, .240, .112), (.040, .250, .112)]) m.Add(Cone(.010, .036, Cream, 5).Tip(172).Move(x, y, z));
    return m;
  }

  private static Mesh IceArcher() {
    V3 right = (-.150, .215, .105), left = (.200, .275, .125);
    var m = Mesh.Of(Ice_(), Boots(), Body(.98), Arm_((-.102, .328, 0), right, .034), Arm_((.102, .328, 0), left, .034));
    // Two ribs of the same mammoth. It would have wanted it that way.
    var bow = new Mesh();
    foreach (var s in _sides) bow.Add(Tooth([(0, s * .012, .052), (0, s * .100, .048), (0, s * .180, .006), (0, s * .246, -.060)], .0200, Cream));
    bow.Add(Lathe(8, Walnut, .003, (.025, -.034), (.025, .034)).Move(0, 0, .050), Tube((0, -.236, -.048), (0, .236, -.048), .0034, Snow, 4));
    for (var i = -1; i <= 1; i++) bow.Add(Torus(.024, .0040, Birch, 9, 4).Move(0, i * .020, .050));
    m.Add(bow.Turn(72).Move(left + new V3(-.008, 0, -.007)));
    m.Add(Mesh.Of(Peg(.0070, .25, Cream, 0, 5), Crystal(.020, .080, GlowFrost, 5).Lift(.236), Plate(Petal(.040, .060), .008, Tint, .002).Lift(-.020), Plate(Petal(.040, .060), .008, Snow, .002).Turn(90).Lift(-.020)).Tip(62).Turn(-18).Move(right + new V3(.002, 0, -.045)));
    var quiver = Tooth([(0, -.040, .018), (0, .040, 0), (0, .180, .004)], .030, Cream).Tip(180).Move(0, .150, 0);
    quiver = Mesh.Of(Lathe(8, Cream, .004, (.026, -.030), (.040, .060), (.048, .170, Walnut), (.050, .186, Walnut), (.040, .186, Ink), (0, .160, Ink)));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.018, .010, .140), (.016, .006, .160), (.002, -.018, .120)]) quiver.Add(Crystal(.013, .070, GlowFrost, 5).Move(x, h, z), Peg(.005, .060, Cream, 0, 4).Move(x, h - .050, z));
    return m.Add(quiver.Roll(-22).Tip(-10).Move(-.030, .200, -.140));
  }

  private static Mesh Defender() {
    V3 right = (-.204, .235, .080), left = (.132, .236, .118);
    var m = Mesh.Of(Ice_(), Boots(), Body(1.08), Arm_((-.112, .320, 0), right, .038), Arm_((.112, .320, 0), left, .038), Pelt(.098, .334, .110, 9, 14, Snow, Granite, 24));
    m.Add(Mesh.Of(Peg(.0135, .535, Walnut, 0, 7).Lift(-.195), Hull(Ice, .004, (-.034, .020, 0), (.034, .020, 0), (0, .020, .014), (0, .020, -.014), (0, .150, 0), (0, -.010, 0)).Lift(.330), Torus(.018, .007, Mud, 8, 5).Lift(.326), Torus(.017, .006, Mud, 8, 5).Lift(.308)).Tip(-3).Roll(4).Move(right));
    // The shield came with a Roman in it. He was as surprised as everybody else.
    var block = Mesh.Of(Hull(Ice, .014, (-.122, -.196, -.020), (.126, -.190, -.020), (-.134, .100, -.022), (.130, .120, -.022), (-.090, .196, -.018), (.074, .204, -.018), (-.114, -.188, .024), (.116, -.182, .026), (-.124, .096, .028), (.120, .112, .028), (-.082, .184, .024), (.068, .190, .024), (0, -.020, .038)));
    var face = Mesh.Of(Lathe(16, SkinFair, .003, (.070, 0), (.066, .010)).Scale(1, 1, 1.06).Tip(90), Lathe(14, Sky, 0, (.080, -.004), (.080, .004)).Scale(1, 1, 1.06).Tip(90));
    foreach (var s in _sides) face.Add(Ball(.0125, Snow, 8, 5).Scale(1, 1.2, .4).Move(s * .026, .010, .011), Ball(.0060, Ink, 6, 4).Move(s * .024, .008, .0155), Ball(.010, Rose, 6, 4).Scale(1, .8, .3).Move(s * .044, -.018, .010));
    face.Add(Ball(.0125, Ink, 8, 5).Scale(.9, 1.2, .35).Move(0, -.030, .011), Plate([(-.074, .040), (.074, .040), (.062, .070), (.030, .086), (-.030, .086), (-.062, .070)], .0235, Brass, .004), Block(.164, .012, .026, Brass.Light, .003).Move(0, .040, 0));
    block.Add(face.Move(-.004, .052, .030));
    foreach (var s in _sides) block.Add(Ball(.022, SkinFair, 8, 5).Scale(1, 1.15, .45).Move(s * .074, -.056, .036), Tube([(s * .074, -.078, .031), (s * .056, -.124, .028)], [.013, .015], Crimson, 6));
    block.Add(Hull(Snow, .003, (-.104, -.160, .026), (-.090, -.166, .028), (-.116, .040, .030), (-.106, .050, .032)), Hull(Snow, .003, (.050, .150, .030), (.062, .146, .031), (.092, .072, .034), (.104, .080, .033), (.076, .110, .024)));
    // What stuck out at the top still does.
    var crest = new List<(double, double)>();
    for (var i = 0; i <= 8; i++) crest.Add((Math.Cos(Math.PI * i / 8) * .070, Math.Sin(Math.PI * i / 8) * .070));
    for (var i = 8; i >= 0; i--) crest.Add((Math.Cos(Math.PI * i / 8) * .044, Math.Sin(Math.PI * i / 8) * .034));
    block.Add(Plate([.. crest], .026, Tint, .006).Move(-.006, .186, .002), Tube([(-.110, .060, -.024), (0, .080, -.034), (.110, .060, -.024)], [.012], Walnut, 6));
    foreach (var s in _sides) block.Add(Plate([(s * .074, -.200), (s * .128, -.192), (s * .134, -.110), (s * .112, -.130), (s * .098, -.106)], .060, Tint, .005).Outward());
    return m.Add(block.Turn(12).Tip(-5).Move(.078, .246, .186));
  }

  private static Mesh Swordsman() {
    V3 right = (-.182, .240, .130), left = (.160, .206, .110);
    var m = Mesh.Of(Ice_(), Boots(), Body(1.08), Arm_((-.115, .312, .01), right, .038), Arm_((.115, .312, .01), left, .038), Cape(Tint.Shade, .362, .062, .184));
    m.Add(Torus(.094, .036, Snow, 12, 6).Whittle(.010, 5).Scale(1.05, .9, 1).Lift(.352), Print(1.7, Cream).Turn(180).Tip(10).Move(0, .200, -.1345));
    foreach (var s in _sides) {
      // Two heads that he has brought along so that somebody watches the flanks.
      m.Add(Saber(.60, false).Turn(s * 62).Tip(8).Move(s * .112, .312, -.004));
      m.Add(Hull(Cream, .006, (s * .018, .200, .098), (s * .024, .230, .102), (s * .088, .216, .074), (s * .090, .244, .078), (s * .020, .204, .114), (s * .088, .222, .092)).Move(0, 0, .009), Hull(Cream, .006, (s * .018, .254, .104), (s * .022, .280, .108), (s * .092, .270, .076), (s * .092, .294, .080), (s * .020, .258, .120), (s * .092, .274, .094)).Move(0, 0, .006));
    }
    // Whoever this tooth belonged to must have had a problem with doors.
    m.Add(Mesh.Of(Tooth([(0, .030, 0), (-.026, .200, 0), (-.010, .380, 0), (.066, .530, 0)], .044, Cream).Scale(1, 1, .56), Lathe(8, Mud, .005, (.034, -.010), (.040, .044)).Scale(1, 1, .8), Bone(.110, .015).Lift(-.040)).Tip(-6).Roll(17).Move(right));
    return m;
  }

  /// <summary>What there is to tell, as it's written on the walls at home: a beast, and somebody small with a stick.</summary>
  private static Mesh Beast(double k, Paint paint) {
    var m = Plate([.. ((double X, double Y)[])[(-.060, -.030), (-.046, -.030), (-.042, -.006), (.004, -.006), (.008, -.030), (.022, -.030), (.026, .002), (.036, .006), (.040, -.020), (.050, -.014), (.050, .020), (.034, .040), (.010, .036), (-.020, .044), (-.052, .028), (-.064, .004)] is var o ? o.Select(p => (p.X * k, p.Y * k)) : []], .012, paint, 0).Move(0, 0, -.003);
    return m.Add(Tube([(.038 * k, .000, .002), (.060 * k, -.004 * k, .002), (.070 * k, .016 * k, .002)], [.004 * k, .0036 * k, .001], paint, 4));
  }

  private static Mesh MindBender() {
    V3 right = (-.198, .262, .092), left = (.190, .280, .106);
    var m = Mesh.Of(Ice_(), Lathe(12, Tint, .007, (.146, .044, Walnut), (.150, .070, Tint), (.114, .200), (.102, .290), (.082, .362), (.05, .392)).Smooth(false), Pelt(.096, .356, .100, 9, 21, Granite, Snow, 24));
    // The robe is the archive.
    foreach (var (a, y) in ((double, double)[])[(4, .140), (74, .130), (146, .150), (-140, .132), (-68, .146)]) m.Add(Beast(1.05, Cream).Tip(-16).Move(0, y, .150 - ((y - .07) * .28)).Turn(a));
    foreach (var (at, s) in ((V3, int)[])[(right, -1), (left, 1)]) m.Add(Tube([(s * .096, .328, 0), V3.Lerp((s * .096, .328, 0), at, .45) + new V3(0, .004, 0), V3.Lerp((s * .096, .328, 0), at, .90)], [.036, .044, .062], Tint.Shade, 8), Ball(.034, SkinFrost, 9, 6).Move(at));
    // A hand that has got hold of the first frost, and doesn't give it back.
    var staff = Mesh.Of(Lathe(7, Cream, .003, (.020, -.220), (.013, -.150), (.013, .240), (.020, .300)), Ball(.026, Cream, 8, 5).Lift(.312), Rock(.036, .052, .036, 14, 4, GlowFrost, .003).Lift(.386));
    for (var i = 0; i < 4; i++) staff.Add(Tooth([(0, .306, .018), (0, .346, .058), (0, .400, .056), (0, .446, .022)], .0125, Cream).Turn((i * 90) + 45));
    foreach (var (y, a) in ((double, double)[])[(.200, 20), (.170, 200)]) staff.Add(Tube([(0, y, .012), (0, y - .030, .030)], [.003], Walnut, 4).Turn(a), Cone(.010, .038, Cream, 5).Tip(180).Move(0, y - .026, .030).Turn(a));
    m.Add(staff.Move(right));
    // Weather, to take away.
    m.Add(Peg(.0070, .066, Birch, 0, 6).Move(left + new V3(.002, .022, .004)));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(0, .120, 0, .034), (-.034, .112, .004, .026), (.034, .114, -.004, .027), (.006, .142, .000, .026)]) m.Add(Ball(r, Snow, 9, 6).Move(left + new V3(.002 + x, y, .006 + z)));
    foreach (var (x, h, z) in ((double, double, double)[])[(-.036, .040, .010), (-.014, .052, .020), (.018, .046, .014), (.040, .034, -.004)]) m.Add(Crystal(.0070, h, GlowFrost, 5).Tip(180).Move(left + new V3(.002 + x, .094, .006 + z)));
    return m;
  }

  /// <summary>Fresh snow, on a hide that somebody must have lost. Neither was there a moment ago.</summary>
  private static Mesh Drift(int seed) {
    var m = Mesh.Of(Rock(.152, .170, .148, 26, seed, Snow, .010, .06, -.10).Move(0, .140, 0), Rock(.086, .070, .080, 18, seed + 3, Snow, .008, .06, -.04).Move(.106, .074, .060), Rock(.076, .056, .074, 16, seed + 5, Snow, .008, .06, -.03).Move(-.110, .070, -.056));
    m.Add(Hull(Ink.Shade, .006, (-.078, .186, .110), (.078, .186, .110), (-.066, .244, .096), (.066, .244, .096), (-.084, .206, .148), (.084, .206, .148), (-.050, .238, .134), (.050, .238, .134), (0, .180, .150)));
    // The upper lid. Even snow can look like that.
    m.Add(Hull(Snow, .007, (-.096, .238, .080), (.096, .238, .080), (-.092, .226, .146), (.092, .226, .146), (0, .222, .160), (-.064, .280, .070), (.064, .280, .070), (-.050, .256, .130), (.050, .256, .130)));
    foreach (var s in _sides) m.Add(Hull(GlowFrost, .002, (s * .018, .196, .150), (s * .056, .200, .146), (s * .020, .210, .150), (s * .060, .220, .142), (s * .040, .206, .162)));
    for (var i = -2; i <= 2; i++) m.Add(Crystal(.0080, .034 + (i % 2 == 0 ? .010 : 0), Ice, 5).Tip(180).Move(i * .026, .188, .148 - (Math.Abs(i) * .004)));
    m.Add(Lathe(11, Tint, .007, (.146, .258, Tint.Shade), (.142, .280, Tint), (.112, .330), (.062, .362), (0, .372)).Smooth(false).Move(0, 0, -.014), Pelt(.138, .272, .062, 13, 81, Tint, Tint.Shade, 6).Move(0, 0, -.014));
    return m.Add(Rock(.086, .042, .080, 16, seed + 9, Snow, .008, .08, -.02).Move(.020, .360, -.020));
  }

  private static Mesh Cloak() {
    var m = Mesh.Of(Ice_(), Drift(8));
    foreach (var s in _sides) { V3 hand = (s * .190, .170, .118); m.Add(Tube([(s * .110, .160, .060), (s * .156, .166, .092), hand], [.030, .028, .026], Snow, 7), Ball(.030, SkinFrost, 8, 6).Move(hand), Crystal(.017, .130, Ice, 5).Tip(26).Roll(s * -10).Move(hand + new V3(0, .006, .004)), Crystal(.012, .050, Ice, 5).Tip(206).Roll(s * -10).Move(hand + new V3(0, -.006, -.004))); }
    return m;
  }

  private static Mesh Dagger_() {
    // The snow has got up.
    var m = Mesh.Of(Ice_(), Rock(.120, .056, .110, 20, 5, Snow, .008, .06, -.03).Move(0, .068, -.020), Rock(.060, .040, .056, 14, 9, Snow, .006, .06, -.02).Move(.112, .060, .070));
    m.Add(Lathe(10, Mud, .006, (.092, .080, Walnut), (.098, .130, Tint), (.094, .164, Mud), (.100, .230), (.080, .300), (.050, .330)).Smooth(false).Tip(8).Move(0, 0, -.010), Pelt(.098, .150, .070, 9, 31, Snow, Granite, 14));
    foreach (var s in _sides) {
      V3 hand = s < 0 ? (-.196, .290, .110) : new V3(.178, .176, .148);
      m.Add(Tube([(s * .078, .276, .014), V3.Lerp((s * .078, .276, .014), hand, .5) + new V3(s * .016, .010, 0), hand], [.034, .030, .026], Mud, 8), Ball(.030, SkinFrost, 8, 6).Move(hand), Crystal(.018, .150, Ice, 5).Tip(s < 0 ? 40 : 62).Roll(s * -16).Move(hand + new V3(0, .004, .006)), Bone(.040, .009).Tip(s < 0 ? 40 : 62).Roll(s * -16).Move(hand));
    }
    var h = Ball(R, SkinFrost, 16, 11).Move(_center);
    h.Stencil(p => p.Z < .02 ? -1 : .032 - Math.Abs(p.Y - .128 - (Math.Abs(p.X) * .10)), _ => Ink);
    foreach (var s in _sides) h.Add(Pin(Hull(GlowFrost, .002, (-.022, -.008, 0), (.022, -.004, 0), (-.020, .006, 0), (.024, .016, 0), (0, .002, .010)).Scale(s, 1, 1).Outward(), s * 22, 5, R + .001));
    // There's still some of it on the hood.
    h.Add(Bowl(Tint, -20, .018, 44, .006, 14), Rock(.100, .040, .092, 18, 6, Snow, .006, .08, -.02).Tip(-20).Move(0, .252, -.040), Pin(Print(1.4, Cream).Map(p => p - new V3(0, 0, ((p.X * p.X) + (p.Y * p.Y)) * 3.1)), 180, 8, R + .018));
    for (var i = -2; i <= 2; i++) h.Add(Crystal(.0085, .036 + (i % 2 == 0 ? .012 : 0), Ice, 5).Tip(180).Move(i * .034, .206 - (Math.Abs(i) * .010), .118 - (Math.Abs(i) * .010)));
    return m.Add(h.Tip(-8).Move(0, .316, .020));
  }

  // Those who weren't asked ----------------------------------------------------------------------------------------------------------------

  private static Mesh Smilodon() {
    Paint fur = Sand.Shade, dark = Mud;
    var m = Mesh.Of(
      Hull(fur, .014, (-.054, .146, -.150), (.054, .146, -.150), (-.062, .236, -.146), (.062, .236, -.146), (-.030, .262, -.120), (.030, .262, -.120), (-.070, .136, .070), (.070, .136, .070), (-.078, .258, .070), (.078, .258, .070), (-.044, .294, .064), (.044, .294, .064), (-.058, .150, .136), (.058, .150, .136), (-.060, .250, .138), (.060, .250, .138)),
      Hull(fur, .012, (-.056, .250, .120), (.056, .250, .120), (-.068, .330, .124), (.068, .330, .124), (-.042, .372, .140), (.042, .372, .140), (-.054, .262, .206), (.054, .262, .206), (-.050, .344, .204), (.050, .344, .204)),
      Hull(Cream, .009, (-.042, .256, .196), (.042, .256, .196), (-.036, .312, .200), (.036, .312, .200), (-.032, .260, .262), (.032, .260, .262), (-.026, .300, .258), (.026, .300, .258)), Hull(Ink, .004, (-.014, .298, .256), (.014, .298, .256), (0, .284, .266), (-.010, .302, .264), (.010, .302, .264)),
      Tube([(0, .240, -.134), (0, .256, -.196), (0, .216, -.224)], [.022, .018, .010], fur, 7));
    foreach (var s in _sides) {
      m.Add(Tooth([(s * .024, .272, .246), (s * .030, .226, .262), (s * .030, .170, .256), (s * .026, .132, .236)], .0130), Hull(dark, .004, (s * .026, .366, .150), (s * .060, .350, .150), (s * .030, .362, .172), (s * .056, .346, .170), (s * .054, .404, .148)));
      m.Add(Hull(GlowFrost, .001, (s * .030, .322, .204), (s * .050, .326, .196), (s * .032, .334, .204), (s * .052, .342, .194), (s * .042, .330, .212)));
      for (var i = 0; i < 3; i++) m.Add(Hull(dark, .002, (s * .066, .240, -.110 + (i * .056)), (s * .068, .244, -.090 + (i * .056)), (s * .074, .186, -.106 + (i * .056)), (s * .074, .190, -.098 + (i * .056)), (s * .072, .216, -.100 + (i * .056))));
      foreach (var z in (double[])[-.114, .100]) {
        m.Add(Hull(fur, .009, (s * .022, .200, z - .036), (s * .068, .200, z - .034), (s * .022, .200, z + .036), (s * .068, .200, z + .034), (s * .030, .070, z - .016), (s * .064, .070, z - .016), (s * .030, .070, z + .020), (s * .064, .070, z + .020)), Box(.048, .032, .066, Cream, .008).Move(s * .047, .042, z + .012));
        for (var i = -1; i <= 1; i++) m.Add(Cone(.006, .020, Ink, 4).Tip(100).Move((s * .047) + (i * .013), .052, z + .044));
      }
    }
    return m;
  }

  private static Mesh Rider() {
    V3 right = (-.168, .398, .058), left = (.088, .398, .072);
    return Mesh.Of(LongIce(.195, .290), Smilodon(), Hull(Tint, .010, (-.084, .172, -.100), (.084, .172, -.100), (-.086, .172, .044), (.086, .172, .044), (-.054, .286, -.100), (.054, .286, -.100), (-.056, .302, .044), (.056, .302, .044)), Seated(Tint, Walnut).Move(0, .292, -.035),
      Arm_((-.080, .460, -.030), right, .031), Arm_((.080, .460, -.030), left, .031), Mesh.Of(Peg(.0125, .56, Walnut, 0, 7).Lift(-.30), Hull(Ice, .003, (-.030, .016, 0), (.030, .016, 0), (0, .016, .012), (0, .016, -.012), (0, .130, 0), (0, -.008, 0)).Lift(.262), Torus(.017, .006, Mud, 8, 5).Lift(.256)).Tip(13).Roll(6).Move(right),
      Tube(Curve(3, left, (.070, .360, .130), (.054, .320, .180)), [.0050], Walnut, 4));
  }

  private static Mesh Rhino() {
    // The woolly one. It can't see very well, but that's a problem of everybody else.
    Paint fur = Mud, dark = Walnut;
    var m = Mesh.Of(
      Hull(fur, .016, (-.070, .130, -.170), (.070, .130, -.170), (-.082, .250, -.166), (.082, .250, -.166), (-.040, .290, -.136), (.040, .290, -.136), (-.090, .124, .050), (.090, .124, .050), (-.100, .270, .050), (.100, .270, .050), (-.056, .352, .070), (.056, .352, .070), (-.070, .150, .140), (.070, .150, .140), (-.076, .280, .140), (.076, .280, .140)),
      Hull(fur, .012, (-.050, .180, .120), (.050, .180, .120), (-.058, .270, .124), (.058, .270, .124), (-.046, .150, .220), (.046, .150, .220), (-.044, .216, .216), (.044, .216, .216), (-.040, .138, .284), (.040, .138, .284), (-.034, .178, .282), (.034, .178, .282)), Block(.064, .006, .020, Ink, .001).Move(0, .146, .280),
      Tooth([(0, .176, .262), (0, .240, .300), (0, .330, .306), (0, .400, .270)], .026, Cream.Shade), Tooth([(0, .210, .214), (0, .256, .232), (0, .296, .226)], .019, Cream.Shade));
    foreach (var s in _sides) {
      m.Add(Hull(GlowFrost, .001, (s * .044, .206, .208), (s * .046, .210, .190), (s * .044, .220, .206), (s * .048, .222, .190), (s * .054, .214, .200)), Hull(dark, .005, (s * .030, .272, .132), (s * .056, .262, .132), (s * .034, .268, .152), (s * .070, .326, .118)));
      foreach (var z in (double[])[-.122, .096]) m.Add(Lathe(8, dark, .008, (.040, .042, Cream), (.042, .056, dark), (.036, .110), (.044, .190)).Smooth(false).Move(s * .054, 0, z));
    }
    return m;
  }

  private static Mesh Knight() {
    V3 right = (-.164, .430, .062), left = (.122, .430, .052);
    var m = Mesh.Of(LongIce(.205, .300), Rhino(),
      Hull(Snow, .008, (-.122, .074, -.186), (.122, .074, -.186), (-.118, .074, .090), (.118, .074, .090), (-.118, .102, -.182), (.118, .102, -.182), (-.114, .102, .086), (.114, .102, .086)),
      Hull(Tint, .010, (-.118, .098, -.182), (.118, .098, -.182), (-.114, .098, .086), (.114, .098, .086), (-.092, .282, -.172), (.092, .282, -.172), (-.104, .296, .076), (.104, .296, .076), (-.046, .318, -.140), (.046, .318, -.140), (-.058, .366, .070), (.058, .366, .070)));
    foreach (var s in _sides) {
      m.Add(Beast(1.5, Cream).Scale(s, 1, 1).Outward().Tip(-5).Turn(s * 90).Move(s * .114, .190, -.050));
      for (var i = 0; i < 7; i++) m.Add(Cone(.011, .034, Cream, 5).Tip(180).Move(s * .121, .090, -.170 + (i * .040)));
    }
    m.Add(Seated(Mud, Walnut).Move(0, .350, -.045), Torus(.064, .024, Snow, 11, 5).Whittle(.005, 8).Move(0, .562, -.045), Arm_((-.088, .514, -.04), right, .032), Arm_((.088, .514, -.04), left, .032));
    m.Add(Mesh.Of(Lathe(8, Walnut, .004, (.014, -.24, Walnut), (.016, -.05, Tint), (.041, -.012, Tint), (.038, .016), (.021, .05, Cream), (.019, .180, Cream.Shade), (.018, .240, Cream), (.016, .330, Cream.Shade), (.014, .390, Cream), (.010, .500, Cream.Light), (0, .62)), Banner(.13, .085).Turn(180).Move(-.012, .28, 0)).Tip(24).Roll(5).Move(right));
    return m.Add(Shield(.100).Turn(38).Move(left + new V3(.023, .004, .019)));
  }

  /// <summary>A mammoth's skull: a wall with two windows, and tusks as long as the way home.</summary>
  private static Mesh Mammoth(double k, double tusk = 1) {
    var m = Mesh.Of(Hull(Cream, .012, (-.100, .000, -.060), (.100, .000, -.060), (-.112, .130, -.070), (.112, .130, -.070), (-.074, .236, -.050), (.074, .236, -.050), (-.080, .000, .070), (.080, .000, .070), (-.104, .120, .064), (.104, .120, .064), (-.066, .222, .040), (.066, .222, .040), (-.060, -.040, .060), (.060, -.040, .060)), Hull(Cream.Light, .008, (-.034, .110, .070), (.034, .110, .070), (-.050, -.030, .074), (.050, -.030, .074), (-.030, .100, .094), (.030, .100, .094), (-.046, -.036, .104), (.046, -.036, .104)));
    m.Add(Hull(Ink, .003, (-.022, .140, .058), (.022, .140, .058), (-.030, .172, .052), (.030, .172, .052), (-.020, .144, .072), (.020, .144, .072), (0, .172, .070)));
    foreach (var s in _sides) {
      m.Add(Hull(Ink, .004, (s * .046, .072, .066), (s * .088, .076, .058), (s * .050, .120, .064), (s * .089, .114, .054), (s * .070, .094, .080)), Rock(.017, .017, .012, 12, 5, GlowFrost, .001).Move(s * .072, .094, .080));
      m.Add(Tooth([(s * .046, -.022, .084), (s * (.046 + (.060 * tusk)), -.080 * tusk, .084 + (.100 * tusk)), (s * (.046 + (.110 * tusk)), -.030 * tusk, .084 + (.210 * tusk)), (s * (.046 + (.074 * tusk)), .076 * tusk, .084 + (.250 * tusk)), (s * (.046 + (.012 * tusk)), .120 * tusk, .084 + (.224 * tusk))], .031), Torus(.033, .009, Tint, 10, 5).Tip(58).Turn(s * 26).Move(s * (.046 + (.026 * tusk)), -.022 - (.030 * tusk), .084 + (.034 * tusk)));
    }
    foreach (var i in (int[])[-1, 1]) m.Add(Hull(Tint, .001, ((i * .026) - .010, .226, .020), ((i * .026) + .010, .226, .020), ((i * .026) - .010, .238, .014), ((i * .026) + .010, .238, .014), ((i * .030) - .010, .180, .064), ((i * .030) + .010, .180, .064), ((i * .030) - .010, .184, .072), ((i * .030) + .010, .184, .072)));
    return m.Scale(k);
  }

  private static Mesh Catapult() {
    var m = new Mesh();
    // Runners of tusk, a frame of thigh, a rope of whoever was slowest.
    foreach (var s in _sides) {
      m.Add(Tooth([(s * .128, .026, -.250), (s * .132, .018, -.060), (s * .130, .022, .130), (s * .124, .086, .236), (s * .112, .176, .238)], .026, Cream));
      foreach (var z in (double[])[-.150, .090]) m.Add(Bone(.100, .013).Move(s * .118, .078, z));
      m.Add(Block(.040, .040, .400, Walnut, .009).Move(s * .106, .136, -.020), Tube((s * .100, .146, .110), (s * .074, .400, .000), .017, Cream, 7), Tube((s * .100, .146, -.110), (s * .074, .400, .000), .017, Cream, 7), Ball(.026, Cream, 8, 5).Move(s * .074, .406, 0));
      m.Add(Plate([(-.110, 0), (.110, 0), (.084, .116), (.030, .100), (-.030, .122), (-.086, .104)], .018, Tint, .006).Turn(s * 90).Move(s * .130, .146, -.020), Print(1.15, Cream).Turn(s * 90).Move(s * .1395, .200, -.020));
    }
    foreach (var z in (double[])[-.180, .140]) m.Add(Bone(.230, .017).Roll(90).Move(0, .140, z));
    m.Add(Bone(.190, .016).Roll(90).Move(0, .404, 0));
    // The arm is a spine. It still remembers how to bend.
    V3 low = (0, .230, .130), high = (0, .520, -.150);
    m.Add(Tube(low, high, .0145, Mud, 6));
    for (var i = 0; i < 9; i++) { var at = V3.Lerp(low, high, i / 8.0); m.Add(Lathe(7, Cream, .003, (.024, -.019), (.024, .019)).Smooth(false).Aim(high - low).Move(at), Cone(.010, .034, Cream.Light, 4).Aim(new V3(0, .7, .7)).Move(at + new V3(0, .012, .014))); }
    for (var i = 0; i < 5; i++) m.Add(Tooth([(0, -.010, .012), (0, .012, .062), (0, .058, .080), (0, .100, .066)], .0125, Cream).Turn(i * 72).Tip(-26).Move(0, .530, -.170));
    m.Add(Rock(.062, .060, .062, 20, 12, Ice, .006).Move(0, .588, -.200), Crystal(.018, .056, GlowFrost, 5).Tip(-20).Move(.010, .632, -.214));
    m.Add(Tube((0, .490, -.110), (0, .150, -.180), .006, Mud, 4), Rock(.050, .044, .046, 14, 8, Stone, .005).Move(0, .200, .140));
    return m.Add(Bone(.300, .010).Move(.106, .310, -.180), Banner(.14, .09).Move(.112, .340, -.180));
  }

  /// <summary>It hums. Where it hums, nothing grows for a while.</summary>
  private static Mesh Mooni() {
    var m = Mesh.Of(Ice_(.19), Lathe(12, Snow, .006, (.100, .038, Granite), (.112, .100, Snow), (.110, .200), (.120, .300), (.128, .400), (.100, .490), (.050, .530)));
    foreach (var (y, r, h, n, seed) in ((double, double, double, int, int)[])[(.170, .112, .118, 11, 51), (.270, .114, .120, 11, 52), (.350, .122, .100, 11, 53)]) m.Add(Pelt(r, y, h, n, seed, Snow, Granite.Light, 10));
    m.Add(Lathe(12, Tint, .005, (.122, .286), (.132, .292), (.130, .318), (.120, .322)));
    // Two eyes in all that fur, and they have never blinked at the same time.
    m.Add(Hull(Ink.Shade, .005, (-.072, .380, .098), (.072, .380, .098), (-.062, .448, .088), (.062, .448, .088), (-.074, .394, .128), (.074, .394, .128), (-.050, .440, .122), (.050, .440, .122)));
    foreach (var s in _sides) m.Add(Ball(.0195, GlowFrost, 9, 6).Scale(1, s < 0 ? 1.35 : .90, .5).Move(s * .034, .414, .128), Limb((s * .100, .300, .020), (s * .166, .262, .072), Snow, SkinFrost, .026), Cone(.022, .070, Snow, 5).Roll(s * -34).Move(s * .078, .490, -.010));
    // The last moon that anybody has seen from up there.
    m.Add(Plate(Crescent(), .044, GlowPearl, .004).Roll(-24).Tip(-10).Move(.004, .612, -.010), Peg(.011, .070, Birch, 0, 6).Move(-.050, .500, -.004), Crystal(.022, .090, GlowFrost, 5).Move(-.166, .276, .078));
    return m;
  }

  private static (double, double)[] Crescent() {
    static (double, double) Arc(double r, double degrees, double shift) => ((Math.Cos(degrees * Math.PI / 180) * r) + shift, Math.Sin(degrees * Math.PI / 180) * r);
    return [.. Enumerable.Range(0, 13).Select(i => Arc(.108, 54 + (i * 21), 0)).Concat(Enumerable.Range(1, 10).Select(i => Arc(.0885, 279.8 - (i * 18.15), .0486)))];
  }

  private static Mesh BattleSled() {
    var m = new Mesh();
    // On the runners there are ribs, and in the ribs there's somebody in a hurry.
    foreach (var s in _sides) {
      m.Add(Tooth([(s * .114, .024, -.280), (s * .120, .018, -.060), (s * .118, .022, .180), (s * .108, .096, .292), (s * .094, .200, .270)], .024, Cream));
      for (var i = 0; i < 6; i++) { var z = -.220 + (i * .070); m.Add(Tooth([(s * .010, .096, z), (s * .082, .092, z), (s * .130, .150, z + .004), (s * .118, .250 - (Math.Abs(i - 2) * .010), z + .010)], .0150, Cream)); m.Add(Tube((s * .114, .030, z), (s * .092, .094, z), .0105, Walnut, 6)); }
      m.Add(Hull(Tint, .008, (s * .122, .150, -.250), (s * .140, .150, -.250), (s * .126, .150, .110), (s * .144, .150, .110), (s * .122, .232, -.262), (s * .138, .232, -.262), (s * .118, .206, .110), (s * .134, .206, .110)), Print(1.0, Cream).Turn(s * 90).Move(s * .1410, .184, -.060));
    }
    m.Add(Lathe(7, Cream, .004, (.020, -.260), (.024, .200)).Smooth(false).Tip(90).Move(0, .092, 0), Block(.170, .016, .300, Mud, .005).Move(0, .110, -.070));
    // The one in front used to pull it.
    m.Add(Saber(.98).Tip(8).Move(0, .176, .164), Tube([(0, .096, .180), (0, .140, .200), (0, .190, .180)], [.022, .024, .026], Cream, 7));
    m.Add(Lathe(12, Tint, .007, (.100, .118, Tint.Shade), (.104, .150, Tint), (.088, .260, Walnut), (.090, .280, Tint), (.096, .340), (.070, .398), (.040, .420)).Smooth(false).Move(0, 0, -.120), Torus(.070, .026, Snow, 11, 5).Whittle(.006, 9).Move(0, .412, -.120));
    V3 right = (-.170, .330, -.010), left = (.100, .316, .000);
    m.Add(Arm_((-.088, .372, -.115), right, .031), Arm_((.088, .372, -.115), left, .031), Mesh.Of(Peg(.0125, .56, Walnut, 0, 7).Lift(-.24), Hull(Ice, .003, (-.030, .016, 0), (.030, .016, 0), (0, .016, .012), (0, .016, -.012), (0, .130, 0), (0, -.008, 0)).Lift(.322), Torus(.017, .006, Mud, 8, 5).Lift(.316)).Tip(16).Roll(6).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(3, left, (s * .060, .280, .090), (s * .078, .214, .186)), [.0045], Walnut, 4));
    return m;
  }

  private static Mesh IceFortress() {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Tooth([(s * .176, .028, -.285), (s * .186, .022, -.040), (s * .180, .026, .190), (s * .168, .100, .300)], .030, Cream), Block(.034, .070, .40, Walnut, .008).Move(s * .166, .076, -.030));
    m.Add(Box(.400, .050, .430, Walnut, .012).Move(0, .098, -.030));
    // One skull. People have lived in it since they moved out of the cave, and it's warmer than it looks. No, it isn't.
    m.Add(Mammoth(1.62, .44).Move(0, .176, -.010));
    m.Add(Hull(Tint, .010, (-.150, .440, -.130), (.150, .440, -.130), (-.146, .444, .020), (.146, .444, .020), (-.116, .552, -.104), (.116, .552, -.104), (-.112, .546, .010), (.112, .546, .010)));
    for (var i = 0; i < 6; i++) foreach (var s in _sides) m.Add(Plate(Petal(.046, .080, .35), .014, i % 2 == 0 ? Tint : Tint.Shade, .004).Tip(190).Turn(s * 90).Move(s * (.1595 + (i % 2 * .0014)), .450, -.116 + (i * .027)));
    m.Add(Box(.250, .020, .170, Oak, .006).Move(0, .546, -.050));
    // Up there is a rib with a string on it, and in front of it there had better be nobody.
    m.Add(Lathe(8, Walnut, .005, (.046, 0), (.038, .050)).Move(0, .562, -.040), Block(.034, .030, .300, Oak, .006).Tip(-12).Move(0, .636, -.010));
    foreach (var s in _sides) m.Add(Tooth([(s * .010, .656, .074), (s * .086, .652, .052), (s * .170, .640, -.040)], .019, Cream), Tube((s * .158, .642, -.026), (0, .640, -.120), .0042, Snow, 4));
    m.Add(Crystal(.027, .300, GlowFrost, 5).Tip(78).Move(0, .634, -.110), Bone(.280, .010).Move(-.118, .650, -.120), Banner(.15, .095).Move(-.112, .690, -.120));
    foreach (var (x, z, h, t) in ((double, double, double, double)[])[(-.176, .120, .150, 14), (.180, .110, .120, -18), (.170, -.190, .150, -16), (-.170, -.180, .110, 12)]) m.Add(Crystal(.034, h, Ice, 5).Roll(t).Move(x, .120, z));
    return m;
  }

  private static Mesh Gaami() {
    // It was under the ice the whole time, and it is in a mood.
    var m = Ice_(.310);
    Paint fur = Mud, wool = Walnut;
    foreach (var s in _sides) {
      foreach (var z in (double[])[.110, -.130]) {
        m.Add(Lathe(9, fur, .010, (.068, .042, Cream), (.072, .064, fur), (.062, .150), (.076, .250)).Smooth(false).Move(s * .118, 0, z));
        for (var i = -1; i <= 1; i++) m.Add(Ball(.017, Cream.Shade, 6, 4).Move((s * .118) + (i * .032), .056, z + .064 - (Math.Abs(i) * .008)));
      }
    }
    m.Add(Hull(fur, .020, (-.160, .220, -.200), (.160, .220, -.200), (-.170, .220, .130), (.170, .220, .130), (-.150, .420, -.180), (.150, .420, -.180), (-.160, .470, .080), (.160, .470, .080), (-.080, .530, .020), (.080, .530, .020), (-.090, .460, -.200), (.090, .460, -.200)));
    // Wool in rows, down to where the snow begins.
    foreach (var s in _sides) {
      for (var row = 0; row < 2; row++) for (var i = 0; i < 6; i++) m.Add(Plate(Petal(.078, .170 - (row * .030), .4), .020, (i + row) % 2 == 0 ? wool : fur, .006).Tip(184).Turn(s * 90).Move(s * (.166 + (row * .004) + (i % 2 * .0016)), .300 + (row * .072), -.170 + (i * .058) + (row * .012)));
      for (var i = 0; i < 4; i++) m.Add(Cone(.014, .042, Cream, 5).Tip(180).Move(s * .184, .376, -.092 + (i * .040)));
    }
    for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.084, .180, .4), .020, i % 2 == 0 ? wool : fur, .006).Tip(174).Move((i - 1.5) * .076, .330, -.206 - (i % 2 * .0016)));
    // The hide of whoever owns it, or thinks so.
    m.Add(Hull(Tint, .010, (-.176, .366, -.120), (.176, .366, -.120), (-.180, .372, .050), (.180, .372, .050), (-.152, .490, -.120), (.152, .490, -.120), (-.158, .514, .046), (.158, .514, .046), (-.080, .560, -.050), (.080, .560, -.050), (-.084, .566, .026), (.084, .566, .026)));
    foreach (var s in _sides) m.Add(Print(2.0, Cream).Tip(-14).Turn(s * 90).Move(s * .171, .438, -.036));
    foreach (var (x, z, h, a, r) in ((double, double, double, double, double)[])[(0, -.020, .190, 0, .038), (-.064, -.050, .130, 22, .030), (.068, -.030, .140, -24, .032), (.020, -.120, .120, -8, .028), (-.034, -.140, .100, 14, .024)]) m.Add(Crystal(r, h, GlowFrost, 5).Tip(-12).Roll(a).Move(x, .534 - (Math.Abs(z + .02) * .40), z));
    // The head is mostly the skull, because the rest had thawed.
    var h2 = Mesh.Of(Hull(fur, .018, (-.120, -.020, -.070), (.120, -.020, -.070), (-.126, .130, -.080), (.126, .130, -.080), (-.084, .230, -.060), (.084, .230, -.060), (-.100, -.010, .050), (.100, -.010, .050), (-.112, .130, .046), (.112, .130, .046), (-.078, .220, .024), (.078, .220, .024)), Mammoth(1.06, .74).Move(0, .008, .034));
    foreach (var s in _sides) h2.Add(Hull(fur, .009, (s * .116, .150, -.030), (s * .116, .050, -.040), (s * .126, .130, -.070), (s * .220, .120, -.090), (s * .206, .030, -.090), (s * .138, .036, -.060)), Torus(.018, .006, Cream, 9, 5).Roll(90).Move(s * .206, .044, -.088));
    h2.Add(Tube(Curve(4, (0, .020, .120), (0, -.070, .170), (0, -.170, .150), (0, -.220, .180), (0, -.200, .226)), [.042, .041, .039, .037, .035, .033, .031, .029, .027, .026, .024, .022, .021, .020, .019, .018, .017], fur, 8));
    for (var i = 0; i < 5; i++) h2.Add(Plate(Petal(.066, .110, .4), .020, i % 2 == 0 ? wool : fur, .006).Tip(-24).Roll((i - 2) * -26).Move((i - 2) * .030, .216, -.020));
    return m.Add(h2.Tip(6).Move(0, .410, .130));
  }

  // On the water, as long as there is some -------------------------------------------------------------------------------------------------

  private static Mesh Crew(double k) => Mesh.Of(Lathe(12, Tint, .007, (.126, 0, Tint.Shade), (.130, .030, Tint), (.106, .160, Walnut), (.109, .184, Tint), (.118, .262), (.086, .326), (.05, .352)).Smooth(false), Pelt(.092, .326, .080, 9, 61, Snow, Granite, 24), Arm_((-.10, .290, 0), (-.116, .186, .108)), Arm_((.10, .290, 0), (.116, .186, .108))).Scale(k);

  /// <summary>A piece of what used to be the shore.</summary>
  private static Mesh Floe(double w, double l, double h, int seed) {
    var (dice, low, high) = (new Dice(seed), new List<(double, double)>(), new List<(double, double)>());
    for (var i = 0; i < 9; i++) { var (sin, cos) = Math.SinCos(i * Math.Tau / 9); var k = dice.Range(.86, 1.02); high.Add((sin * w * k, cos * l * k)); low.Add((sin * w * k * .94, cos * l * k * .94)); }
    return Mesh.Of(Slab([.. low], h + .050, Ice, .010).Lift(-.055), Slab([.. high], .020, Snow, .008, bevelBottom: true).Lift(h - .012));
  }

  private static Mesh Mast_(double h, double r = .015) => Mesh.Of(Lathe(7, Cream, .003, (r * 1.3, 0), (r, h * .10), (r * .9, h * .90), (r * 1.2, h)).Smooth(false), Ball(r * 1.3, Cream, 7, 5).Move(-r * .7, h, 0), Ball(r * 1.3, Cream, 7, 5).Move(r * .7, h, 0));
  private static Mesh Yard_(double w) => Bone(w, .011).Roll(90);
  private static Mesh Pennant_(double w = .16) => Plate([(0, 0), (w * .5, .010), (w, .036), (w * .56, .062), (w * .70, .084), (0, .080)], .014, Tint, .005).Wind(p => p.X / w * .9);

  /// <summary>Hide, sewn together, with what one wants others to know painted on it.</summary>
  private static Mesh Hide(double w, double h, double belly, double beast = 0) {
    var m = Sail(w, h, belly, Tint);
    for (var i = 0; i < 5; i++) m.Add(Block(.022, .005, .006, Cream, 0).Roll(i % 2 == 0 ? 26 : -26).Move(w * .30, h * (.18 + (i * .16)), (belly * .70 * Math.Sin(Math.PI * (((.18 + (i * .16)) * .86) + .07))) + .004));
    return beast > 0 ? m.Add(Beast(beast, Cream).Move(-w * .06, h * .52, .003).OnSail(w, h, belly)) : m;
  }

  private static Mesh Raft() {
    var m = Mesh.Of(Floe(.205, .255, .060, 3), Rock(.050, .034, .044, 12, 4, Snow, .005, .1, -.01).Move(.110, .070, .130));
    m.Add(Mast_(.52).Move(0, .060, -.150), Yard_(.32).Move(0, .548, -.140), Hide(.29, .290, .050, 1.35).Move(0, .246, -.132), Crew(.78).Move(0, .064, .076));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.150, -.120, .100), (-.120, -.164, .070), (.150, -.090, .080)]) m.Add(Crystal(.024, h, Ice, 5).Roll(x < 0 ? 10 : -12).Move(x, .060, z));
    // Fish, in the state in which everything is around here.
    m.Add(Hull(Slate, .005, (.060, .076, -.060), (.074, .076, -.030), (.120, .076, -.070), (.066, .100, -.044), (.120, .094, -.066), (.134, .084, -.052)), Plate([(0, 0), (.030, -.016), (.030, .016)], .010, Slate.Shade, .002).Tip(90).Turn(24).Move(.126, .086, -.062));
    return m.Add(Mesh.Of(Bone(.36, .011).Lift(.190), Plate([(-.030, .020), (.030, .020), (.052, -.050), (.026, -.110), (-.026, -.110), (-.052, -.050)], .016, Cream, .006)).Roll(-34).Tip(8).Move(-.250, .040, .170), Pennant_(.12).Move(.006, .560, -.150));
  }

  private static Mesh Kayak(double length, double width, double height, Paint hide, double lift = .10) {
    // Hide over ribs: where it's stretched one can count them.
    var m = Boat(length, width, height, hide, Tint, lift, lift);
    for (var i = 0; i < 5; i++) { double t = -.60 + (i * .30), z = t * length / 2, w = width * (t > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(t, 2.3)), .72) : 1 - (.42 * Math.Pow(-t, 2.6))); foreach (var s in _sides) m.Add(Tube([(s * w * .50, -.036, z), (s * w * .92, .010, z), (s * w * 1.01, height * .62, z)], [.0085, .010, .0085], Cream, 5)); }
    return m;
  }

  private static Mesh Scout() {
    var m = Kayak(.58, .120, .096, Mud);
    m.Add(Saber(.52).Tip(4).Move(0, .176, .248), Tooth([(0, .150, -.270), (0, .230, -.330), (0, .310, -.310)], .020, Cream), Mast_(.60).Move(0, .08, -.070));
    var sail = Mesh.Of(Plate([(.020, .010), (.300, .055), (.232, .140), (.200, .215), (.100, .340), (.020, .470)], .018, Tint, .006), Beast(1.5, Cream).Move(.126, .124, .008), Beast(1.5, Cream).Scale(1, 1, -1).Outward().Move(.126, .124, -.008));
    m.Add(sail.Turn(62).Move(0, .160, -.070).Wind(p => .18), Tube((0, .172, -.070), (.1471, .215, -.3466), .0115, Cream, 6), Pennant_().Turn(35).Move(.0, .630, -.070));
    return m.Add(Crew(.66).Move(0, .086, .066), Bone(.300, .010).Tip(64).Turn(70).Move(.116, .140, .020), Hull(Ice, .003, (.246, .196, .060), (.262, .230, .066), (.258, .206, .078), (.330, .236, .096)));
  }

  private static Mesh Oars(int pairs, double from, double step, double wide) {
    var m = new Mesh();
    for (var i = 0; i < pairs; i++) foreach (var s in _sides) m.Add(Tube((s * wide, .078, from + (i * step)), (s * (wide + .145), -.028, from - .038 + (i * step)), .0080, Cream, 5), Plate([(-.014, 0), (.014, 0), (.030, -.044), (.010, -.066), (-.024, -.058)], .010, Cream, .003).Roll(s * 54).Move(s * (wide + .134), -.022, from - .036 + (i * step)));
    return m;
  }

  private static Mesh Rammer() {
    var m = Kayak(.66, .142, .110, Walnut, .13);
    // Made for breaking ice. It isn't particular about what else there is.
    m.Add(Hull(Ice, .010, (-.070, -.030, .230), (.070, -.030, .230), (-.056, .096, .246), (.056, .096, .246), (0, .040, .480), (0, -.016, .450), (0, .084, .420)), Hull(Snow, .004, (-.050, .094, .240), (.050, .094, .240), (-.030, .102, .250), (.030, .102, .250), (0, .088, .410)));
    foreach (var (s, z, h) in ((int, double, double)[])[(1, .276, .100), (-1, .266, .120), (1, .330, .070), (-1, .330, .064)]) m.Add(Crystal(.020, h, Ice, 5).Tip(64).Turn(s * 30).Move(s * .040, .060, z));
    foreach (var s in _sides) {
      m.Add(Tooth([(s * .120, .090, .190), (s * .170, .070, .290), (s * .160, .110, .390), (s * .100, .180, .420)], .024));
      for (var i = 0; i < 4; i++) m.Add(Lathe(10, i % 2 == 0 ? Tint : Cream, .005, (.041, 0, Cream), (.036, .016)).Smooth(false).Roll(s * -90).Move(s * (.141 - (.030 * Math.Pow(((-.205 + (i * .098)) + .02) / .3, 2))), .118, -.205 + (i * .098)));
    }
    m.Add(Oars(3, -.156, .098, .118), Mast_(.56, .017).Move(0, .09, -.090), Yard_(.39).Move(0, .612, -.076), Hide(.37, .330, .080, 1.70).Move(0, .270, -.068), Pennant_(.17).Move(.006, .668, -.090));
    return m.Add(Crew(.66).Move(0, .100, .110), Tooth([(0, .220, -.290), (0, .320, -.350), (0, .400, -.320)], .024, Cream));
  }

  private static Mesh Bomber() {
    var m = Mesh.Of(Floe(.200, .335, .080, 9));
    foreach (var s in _sides) for (var i = 0; i < 5; i++) m.Add(Tooth([(s * .120, .070, -.200 + (i * .100)), (s * .188, .090, -.200 + (i * .100)), (s * .196, .170, -.196 + (i * .100))], .0145, Cream));
    foreach (var s in _sides) m.Add(Tube([(s * .194, .150, -.215), (s * .198, .154, 0), (s * .194, .150, .215)], [.011], Tint, 6));
    // The horn of something that must have been hard to argue with. It's hollow, and that's all it needs.
    m.Add(Mesh.Of(Lathe(9, Cream, .007, (.040, -.080, Cream), (.056, -.020, Cream.Shade), (.060, -.008, Cream), (.066, .060, Cream.Shade), (.069, .072, Cream), (.074, .150, Tint), (.077, .168, Cream), (.082, .220, Walnut), (.084, .236, Walnut), (.064, .236, Ink), (.056, .150, Ink), (0, .150, Ink)).Smooth(false), Rock(.054, .046, .054, 18, 4, Ice, .005).Lift(.222), Crystal(.014, .050, GlowFrost, 5).Lift(.256)).Tip(40).Move(0, .170, .070));
    foreach (var s in _sides) m.Add(Bone(.140, .015).Roll(s * -16).Move(s * .086, .140, .080), Bone(.140, .015).Roll(s * -16).Move(s * .086, .140, .010));
    foreach (var (x, y, z, seed) in ((double, double, double, int)[])[(-.108, .104, -.070, 1), (-.060, .104, -.110, 2), (-.104, .104, -.140, 3), (-.086, .150, -.108, 4)]) m.Add(Rock(.034, .032, .034, 14, seed, Ice, .004).Move(x, y, z));
    m.Add(Mast_(.54, .016).Move(0, .08, -.280), Yard_(.34).Move(0, .590, -.267), Hide(.32, .290, .040, 1.45).Move(0, .295, -.260), Pennant_(.15).Move(.006, .640, -.280));
    return m.Add(Crew(.68).Move(.096, .082, -.076));
  }

  private static Mesh Juggernaut() {
    // An iceberg. Somebody lives on the part that one sees; about the rest they don't talk.
    var m = Mesh.Of(Hull(Ice, .020, (-.180, -.055, -.360), (.170, -.055, -.370), (-.215, .080, -.330), (.210, .070, -.340), (-.215, -.055, .100), (.215, -.055, .090), (-.225, .090, .080), (.222, .100, .070), (-.090, -.055, .360), (.090, -.055, .360), (-.110, .110, .330), (.108, .110, .330), (0, .060, .420)),
      Hull(Snow, .014, (-.190, .070, -.310), (.186, .070, -.320), (-.200, .090, .060), (.196, .096, .050), (-.104, .110, .310), (.100, .110, .310), (-.150, .150, -.280), (.150, .146, -.290), (-.150, .150, .020), (.150, .150, .010), (-.070, .150, .260), (.070, .150, .260)),
      Hull(Ice, .016, (-.150, .140, -.360), (-.040, .140, -.380), (-.160, .140, -.220), (-.030, .140, -.200), (-.110, .420, -.300), (-.080, .400, -.250), (-.130, .330, -.260)), Hull(Ice, .014, (.060, .140, -.360), (.150, .140, -.340), (.070, .140, -.250), (.160, .140, -.240), (.110, .320, -.310), (.130, .280, -.290)));
    m.Add(Hull(Snow, .006, (-.126, .340, -.290), (-.070, .336, -.280), (-.128, .330, -.262), (-.076, .330, -.246), (-.108, .430, -.298), (-.082, .410, -.254)), Mammoth(1.12, .66).Move(0, .167, .250));
    // A tent, because it does get drafty, and a rug, because one has some manners.
    m.Add(Tent(.130, .200, 7).Move(.010, .140, -.170), Box(.250, .012, .150, Tint, .004).Move(0, .148, .112), Box(.190, .010, .096, Cream, .003).Move(0, .154, .112), Box(.150, .010, .062, Tint.Light, .002).Move(0, .158, .112));
    foreach (var s in _sides) m.Add(Bone(.300, .011).Move(s * .150, .290, -.110), Banner(.15, .10).Move((s * .150) + .008, .330, -.110));
    m.Add(Mast_(.54, .022).Move(0, .14, .020), Yard_(.47).Move(0, .650, .036), Hide(.45, .300, .095, 2.05).Move(0, .345, .046), Mast_(.34, .017).Move(0, .30, .230), Yard_(.29).Move(0, .612, .244), Sail(.27, .170, .050, Tint).Move(0, .434, .250), Print(1.7, Cream).Move(0, .081, 0).OnSail(.27, .170, .050).Move(0, .434, .250));
    foreach (var (x, z, h, a) in ((double, double, double, double)[])[(-.190, -.100, .110, 12), (.190, -.060, .130, -14), (-.170, .130, .090, 10), (.170, .150, .080, -10), (0, -.326, .120, 0)]) m.Add(Crystal(.026, h, GlowFrost, 5).Roll(a).Move(x, .100, z));
    return m.Add(Pennant_(.18).Move(.006, .690, .020), Pennant_(.15).Move(.006, .646, .230));
  }

  private static Mesh Dinghy() {
    // A snowdrift on a floe. Nothing to see here, keep rowing.
    var m = Mesh.Of(Floe(.165, .215, .046, 12), Torus(.150, .014, Tint, 16, 5).Scale(1, 1, 1.30).Lift(.052), Drift(8).Scale(.86).Lift(-.004));
    foreach (var s in _sides) m.Add(Tube([(s * .090, .150, .040), (s * .136, .158, .076)], [.026, .024], Snow, 7), Ball(.026, SkinFrost, 8, 6).Move(s * .138, .158, .078), Tube((s * .096, .182, .052), (s * .296, -.016, .140), .0095, Cream, 6), Ball(.013, Cream, 6, 4).Move(s * .094, .184, .050), Plate([(-.014, 0), (.014, 0), (.036, -.044), (.012, -.072), (-.028, -.062)], .011, Cream, .003).Roll(s * 46).Move(s * .290, -.012, .138));
    return m;
  }

  private static Mesh Pirate() {
    // Black ice. By the time one has seen it, it has already been there.
    var m = Kayak(.62, .144, .112, Ink, .14);
    m.Add(Saber(.62).Repaint((_, _, p) => p.Ramp == Cream.Ramp ? Ink.Light with { Step = p.Step } : p).Tip(4).Move(0, .204, .260));
    foreach (var s in _sides) m.Add(Tooth([(s * .120, .110, .160), (s * .180, .110, .240), (s * .172, .170, .320)], .022, Ink.Light));
    m.Add(Mast_(.58, .017).Repaint(Ink.Light).Move(0, .09, -.120), Bone(.36, .011).Roll(90).Repaint(Ink.Light).Move(0, .620, -.106), Sail(.35, .325, .075, Ink).Move(0, .285, -.100), Print(2.3, Tint).Move(0, .165, 0).OnSail(.35, .325, .075).Move(0, .285, -.100));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .290, -.076), (x + .034, .290, -.076), (x, .215, -.082), (x - .03, .295, -.090), (x + .03, .295, -.090)));
    m.Add(Drift(8).Scale(.70).Move(0, .064, .070), Pennant_(.17).Move(.006, .680, -.120));
    foreach (var (x, z, h, a) in ((double, double, double, double)[])[(-.080, -.200, .090, 12), (.090, -.180, .110, -12), (.060, -.240, .070, -4)]) m.Add(Crystal(.020, h, Ink.Light, 5).Roll(a).Move(x, .110, z));
    return m;
  }

  private static Mesh Explorer() {
    // Somebody has to go and see how far the snow has got. Shoes: two rackets. Food: one fish. Mood: cold.
    var m = Mesh.Of(Lathe(12, Mud, .007, (.112, .050, Mud.Shade), (.116, .100, Mud), (.106, .150), (.102, .214, Tint), (.105, .240, Mud), (.114, .302), (.084, .366), (.05, .392)).Smooth(false), Pelt(.108, .160, .110, 11, 71, Walnut, Mud), Pelt(.092, .366, .090, 9, 72, Snow, Granite, 24), Arm_((-.100, .330, 0), (-.178, .240, .120), .034), Arm_((.100, .330, 0), (.152, .270, .118), .034));
    foreach (var s in _sides) {
      m.Add(Hull(Walnut, .007, (s * .034, .014, -.030), (s * .086, .014, -.030), (s * .034, .014, .090), (s * .086, .014, .086), (s * .038, .076, -.024), (s * .084, .076, -.024), (s * .038, .040, .080), (s * .084, .040, .076)), Torus(.058, .0080, Birch, 14, 5).Scale(.86, 1, 1.70).Move(s * .066, .010, .024));
      for (var i = -2; i <= 2; i++) m.Add(Block(.092 - (Math.Abs(i) * .014), .005, .006, Birch.Shade, 0).Move(s * .066, .008, .024 + (i * .034)));
    }
    m.Add(Bone(.60, .0125).Tip(-6).Roll(6).Move(-.190, .330, .108), Crystal(.018, .080, GlowFrost, 5).Tip(-6).Roll(6).Move(-.222, .640, .078));
    // The bag is full, and none of it will go off.
    m.Add(Box(.176, .180, .105, Walnut, .014).Move(0, .150, -.135), Pelt(.040, .336, .050, 5, 73, Tint, Tint.Shade, 40).Scale(2.0, 1, 1.2).Move(0, 0, -.120), Lathe(9, Tint, .006, (.038, -.110, Cream), (.040, -.075, Tint), (.040, .075, Cream), (.038, .110)).Smooth(false).Roll(90).Move(0, .376, -.140));
    m.Add(Hull(Slate, .006, (.066, .300, -.150), (.096, .306, -.160), (.074, .440, -.160), (.112, .430, -.166), (.080, .360, -.130), (.110, .366, -.136), (.092, .470, -.162)), Ball(.005, Ink, 5, 4).Move(.094, .446, -.1555), Plate([(0, 0), (-.026, -.036), (.026, -.036)], .010, Slate.Shade, .002).Move(.082, .306, -.156));
    return m;
  }

  public override IEnumerable<Figure> Cast() => [
    new("warrior", Warrior(), _neck), new("ice_archer", IceArcher(), _neck), new("defender", Defender(), _neck), new("swordsman", Swordsman(), (0, .396, 0)), new("mind_bender", MindBender(), (0, .392, 0)), new("cloak", Cloak()), new("dagger", Dagger_()),
    new("rider", Rider(), (0, .526, -.035), .92), new("knight", Knight(), (0, .584, -.045), .88), new("catapult", Catapult()), new("mooni", Mooni()), new("battle_sled", BattleSled(), (0, .432, -.120), .86), new("ice_fortress", IceFortress()), new("gaami", Gaami().Scale(.975)),
    new("raft", Raft(), (0, .340, .050), .80), new("scout", Scout(), (0, .318, .066), .64), new("rammer", Rammer(), (0, .332, .110), .66), new("bomber", Bomber(), (.096, .322, -.110), .68), new("juggernaut", Juggernaut()), new("dinghy", Dinghy()), new("pirate", Pirate()),
    new("explorer", Explorer(), _neck),
  ];

  // Home, if one insists -------------------------------------------------------------------------------------------------------------------

  /// <summary>Tusks in a circle and a hide over them.</summary>
  private static Mesh Tent(double r, double h, int ribs, double? first = null) {
    var m = Lathe(ribs * 2, Tint, .004, (r, 0, Tint.Shade), (r * .98, h * .10, Tint), (r * .86, h * .46), (r * .52, h * .84), (r * .24, h, Walnut), (r * .20, h * 1.02, Ink), (0, h * .98, Ink)).Smooth(false);
    for (var i = 0; i < ribs; i++) m.Add(Tooth([(0, -.004, r * 1.10), (0, h * .42, r * 1.02), (0, h * .88, r * .56), (0, h * 1.26, r * -.10)], r * .110, Cream).Turn((i * 360.0 / ribs) + (first ?? 45 + (180.0 / ribs))));
    return m;
  }

  public override Mesh Hall() {
    var m = Mesh.Of(Lathe(9, Snow, .008, (.208, 0), (.198, .026)).Smooth(false), Tent(.146, .286, 8).Move(-.030, .022, -.030));
    // The door is under a chin. Nobody has ever knocked.
    m.Add(Mammoth(.64, .50).Tip(-10).Turn(45).Move(.070, .178, .070), Cities.Arch(.064, .108, GlowFrost, Cream).Turn(45).Move(.082, .022, .082));
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(.132, -.116, .054, .124), (-.116, .132, .054, .124)]) m.Add(Tent(r, h, 5).Move(x, .022, z), Ball(.014, GlowFrost, 7, 5).Move(x + (r * .70), .048, z + (r * .70)));
    foreach (var (x, z, h, a) in ((double, double, double, double)[])[(-.166, -.116, .150, 12), (-.120, -.168, .190, 4), (-.176, -.056, .100, 10), (.050, -.172, .110, -6)]) m.Add(Crystal(.026, h, Ice, 5).Roll(a).Move(x, .010, z));
    return m.Add(Crystal(.018, .080, GlowFrost, 5).Move(.172, .010, .030), Crystal(.016, .066, GlowFrost, 5).Move(.030, .010, .176), Bone(.200, .010).Move(-.026, .420, -.026), Pennant_(.13).Move(-.018, .450, -.026));
  }

  public override Mesh House() {
    var m = Mesh.Of(Lathe(9, Snow, .006, (.122, 0), (.114, .014)).Smooth(false), Tent(.088, .206, 5, 45).Lift(.010));
    foreach (var turned in (double[])[0, 90]) m.Add(Hull(turned == 0 ? Ink.Shade : GlowFrost, .003, (-.026, .014, .086), (.026, .014, .086), (0, .092, .066), (-.024, .014, .102), (.024, .014, .102), (0, .088, .082)).Turn(turned));
    foreach (var s in _sides) m.Add(Tooth([(s * .040, .010, .092), (s * .040, .080, .096), (s * -.020, .150, .082)], .0095, Cream));
    return m.Add(Crystal(.014, .050, Ice, 5).Move(.082, .008, .076), Crystal(.011, .036, Ice, 5).Move(.066, .008, .092));
  }
}
