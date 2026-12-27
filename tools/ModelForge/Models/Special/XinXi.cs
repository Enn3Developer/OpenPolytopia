using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Bestiary;
using static ModelForge.Models.Special.Handiwork;

namespace ModelForge.Models.Special;

/// <summary>
/// The lion dance, against bad spirits, bad neighbors and bad moods. There are two people in every lion, and neither of them wants to be the back.
/// </summary>
public sealed class XinXi() : Edition("xinxi") {
  private static readonly V3 _neck = (0, .388, 0);

  public override Mesh Head() => Dancer();

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), _neck);
    yield return new Figure("archer", Archer(), _neck);
    yield return new Figure("defender", Defender(), _neck);
    yield return new Figure("swordsman", Swordsman(), (0, .396, 0));
    yield return new Figure("mind_bender", MindBender(), (0, .394, 0)) { Look = (2, -10, 0) };
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Fans());
    yield return new Figure("giant", Drummer(), (0, .580, -.020), 1.42);
    yield return new Figure("rider", Rider().Scale(.985), (0, 0.5142, -0.0542), 0.886);
    yield return new Figure("knight", Knight(), (0, .530, -.060), .90);
    yield return new Figure("catapult", Catapult());
    yield return new Figure("raft", Raft(), (0, .318, .060), .74);
    yield return new Figure("scout", Scout(), Raised((0, .310, .020)), .62) { Look = (-8, 0, 0) };
    yield return new Figure("rammer", Rammer(), (0, .328, .020), .62);
    yield return new Figure("bomber", Bomber(), (.074, .350, -.100), .64);
    yield return new Figure("juggernaut", Juggernaut(), (0, .660, -.080), .80);
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer(), (0, .384, 0));
  }

  // The lion ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>A point on the mask, which is a ball that has been pushed back over the head: around the opening, and up from it, in degrees.</summary>
  private static V3 Rim(double around, double up, double r) {
    var (sa, ca) = Math.SinCos(around * Math.PI / 180);
    var (su, cu) = Math.SinCos(up * Math.PI / 180);
    return _center + new V3(sa * cu * r, su * r, ca * cu * r).Rotate((1, 0, 0), -TILT);
  }

  private const double TILT = 41, SKIN = .160, LOW = -17;

  /// <summary>A tuft of fur: three cuts and a point. It stands on the ground.</summary>
  private static Mesh Tuft(double w, double h, Paint paint, double thick = .5) => Hull(paint, 0, (-w * .5, 0, -w * thick * .5), (w * .5, 0, -w * thick * .5), (0, 0, w * thick), (-w * .30, h * .55, w * thick * .3), (w * .30, h * .55, w * thick * .3), (0, h, -w * thick * .2));

  /// <summary>
  /// Lacquer, gold and the fur of somebody who is still looking for it. It sits on a skull like everybody's, and through the mouth one sees who is
  /// in it. <paramref name="mane"/> says how many rows of fur there are behind, and <paramref name="empty"/> that there's no skull to close it.
  /// </summary>
  private static Mesh Mask(int mane = 3, bool jaw = true, bool beard = true, bool plain = false, bool empty = false) {
    var m = Lathe(plain ? 14 : 18, Tint, .004, [.. Enumerable.Range(0, 7).Select(i => { var (s, c) = Math.SinCos((LOW + ((90 - LOW) * i / 6)) * Math.PI / 180); return new Ring(i == 6 ? 0 : SKIN * c, SKIN * s); })]);
    m.Polys.RemoveAll(p => p.Normal.Y < -.95);
    m.Lined(p => p * (empty ? .93 : (R - .004) / SKIN), p => p.Light, empty ? _ => Tint.Shade : null).Tip(-TILT).Move(_center);
    // The lip, and the fur along it.
    m.Add(Tube([.. Enumerable.Range(0, 13).Select(i => Rim((i - 6) * 19.8, LOW - 1, SKIN - .006))], [.012, .0150, .0165, .0165, .0165, .0170, .0175, .0170, .0165, .0165, .0165, .0150, .012], Gold, plain ? 5 : 6));
    for (var i = -6; i <= 6; i++) if (Math.Abs(i) > 1) m.Add(Tuft(.040, .050, i % 2 == 0 ? Cream : Cream.Light).Aim(Rim(i * 18, LOW - 6, 1) - Rim(i * 18, 60, 1)).Move(Rim(i * 18, LOW + 2, SKIN + .006)));
    // A nose that has never smelled anything but lacquer.
    var snout = Twin(Tint.Light, .009, (.050, -.026, -.030), (.052, .012, -.030), (.026, .034, -.026), (.042, -.028, .026), (.040, .006, .026), (.018, .022, .020)).Add(Ball(.024, Gold, 8, 5).Scale(1.25, .85, .9).Move(0, .012, .030));
    foreach (var s in _sides) snout.Add(Ball(.0085, Gold.Shade, 6, 4).Move(s * .024, .004, .030), Drop(.0065, Gold, 6, 1, .5).Move(s * .024, -.014, .0260));
    m.Add(Pin(snout, 0, 34, SKIN));
    foreach (var s in _sides) {
      // Eyes as large as plates, with lashes: everybody falls in love with it, except for the spirits.
      var eye = Mesh.Of(Lathe(plain ? 9 : 12, Cream, 0, (.047, -.014, Cream), (.049, .004, Cream.Light), (.040, .010, Gold), (.033, .014)).Open().Tip(90), Dome(.034, Snow, plain ? 8 : 12, plain ? 3 : 4, .72).Tip(90).Move(0, 0, .008), Ball(.0190, Ink, plain ? 7 : 9, plain ? 4 : 5).Scale(1, 1.2, .5).Move(-s * .003, -.004, .0285), Ball(.0062, Snow.Edge, 5, 4).Move((-s * .003) + .006, .009, .0355));
      for (var i = 0; i < 4; i++) eye.Add(Tuft(.015, .034, Ink, .5).Tip(26).Move(0, .040, .008).Roll(s * (6 - (i * 27))));
      m.Add(Pin(eye, s * 32, 55, SKIN - .004));
      m.Add(Mesh.Of(Plate([(-.026, 0), (.026, 0), (.044, .034), (.030, .074), (0, .096), (-.030, .074), (-.044, .034)], .018, Tint, .006), Layer([(-.016, .012), (.016, .012), (.028, .036), (.018, .064), (0, .078), (-.018, .064), (-.028, .036)], .0115, Cream, .002)).Tip(-20).Roll(s * -52).Turn(s * 22).Move(_center + new V3(s * .128, .096, -.030)));
      if (!plain) m.Add(Ball(.024, Cream, 7, 5).Move(Rim(s * 106, LOW, SKIN + .008)), Ball(.019, Gold, 7, 4).Move(Rim(s * 106, LOW, SKIN + .008) + new V3(0, -.034, .004)));
    }
    // A mirror, so that the spirits see what everybody else has to look at. And a horn, in case they can't read faces.
    m.Add(Pin(Lathe(9, Gold, 0, (.024, -.004, Gold), (.024, .010, Gold.Light), (.017, .013, Steel.Light), (0, .015)).Smooth(false).Tip(90), 0, 77, SKIN));
    m.Add(Pin(Tube(Curve(2, (0, -.010, 0), (0, .044, -.004), (0, .092, .014)), [.030, .026, .019, .011, .002], Gold, 7).Smooth(false).Tip(80), 0, 104, SKIN));
    for (var i = 0; i < 7; i++) m.Add(Pin(Tuft(.034, .036, Cream).Tip(40).Move(0, 0, .024).Turn(i * 360.0 / 7).Tip(90), 0, 104, SKIN - .006));
    // Behind, everything that didn't fit in front: a mane in rows, combed with a rake.
    for (var row = 0; row < mane; row++) {
      for (var i = 0; i < 7; i++) {
        var (a, e) = (180 + ((i - 3 + (row % 2 * .5) - .25) * 25), 34 - (row * 27));
        m.Add(Pin(Fur(.074, .088, row switch { 0 => Cream, 1 => i % 2 == 0 ? Tint.Light : Gold, _ => i % 2 == 0 ? Cream.Light : Cream }).Tip(-9), a, e, SKIN + .001));
      }
    }
    if (!jaw) return m;
    m.Add(Twin(Tint, .007, (.084, -.024, .064), (.082, .000, .066), (.070, -.028, .128), (.070, -.002, .134), (.034, -.028, .160), (.034, -.002, .166)), Tube([(-.084, .000, .064), (-.072, .000, .130), (-.035, .000, .163), (.035, .000, .163), (.072, .000, .130), (.084, .000, .064)], [.0085], Gold, 6));
    for (var i = -2; i <= 2 && beard; i++) m.Add(Tuft(.046, .066 - (Math.Abs(i) * .008), i % 2 == 0 ? Cream : Cream.Light, .4).Tip(196).Move(i * .033, -.012, .156 - (Math.Abs(i) * .014)));
    return m;
  }

  /// <summary>A strand of a mane that hangs from the origin and looks towards +Z.</summary>
  private static Mesh Fur(double w, double h, Paint paint, double bevel = .0045) => Layer([(-w * .36, 0), (w * .36, 0), (w * .50, -h * .54), (0, -h), (-w * .50, -h * .54)], .013, paint, bevel, back: true);

  /// <summary>The same for the end of a tail, where one sees both sides. It points up.</summary>
  private static Mesh Plume(double w, double h, Paint paint) => Plate([(-w * .30, 0), (w * .30, 0), (w * .50, h * .54), (0, h), (-w * .50, h * .54)], .014, paint, .0045);

  /// <summary>Who is in the front, and who has been told that the back is just as important.</summary>
  private static Mesh Dancer() {
    // What is under the mask can stay at home. The rest of the skull can't: it's all that one sees from below.
    var face = Face(SkinFair);
    face.Polys.RemoveAll(p => p.Center.Z < -.02 && (p.Center - _center).Rotate((1, 0, 0), TILT).Unit.Y > .10);
    return face.Add(Smile(), Mask());
  }

  private static Mesh Smile(double way = 1) => Pin(Tube([(-.026, .006 * way, 0), (0, -.006 * way, .003), (.026, .006 * way, 0)], [.0034, .0050, .0034], SkinBrown, 4), 0, -21, R);

  /// <summary>The same mask pulled down: now it's a lion that looks ahead, and has just swallowed somebody. Origin in the middle of it.</summary>
  private static Mesh Lion(double k) {
    var face = Ball(R * .80, SkinFair, 12, 8);
    foreach (var s in _sides) face.Add(Pin(Ball(.0165, Ink, 8, 5).Scale(1, 1.5, .45), s * 22, 4, R * .80).Move(-_center), Pin(Ball(.0052, Snow.Edge, 5, 3), (s * 22) + 4, 12, (R * .80) + .0070).Move(-_center), Pin(Ball(.017, Rose, 7, 4).Scale(1, .8, .22), s * 42, -12, R * .80).Move(-_center));
    var m = Mesh.Of(Mask(0, false, plain: true, empty: true).Move(-_center).Tip(30), face.Move(0, -.062, .040), Ball(R * .96, Ink.Shade, 9, 6).Scale(1, .9, .9).Move(0, -.050, -.022));
    // The lower jaw, and a beard that has cost more than the rest.
    m.Add(Twin(Tint, .007, (.112, -.150, -.020), (.112, -.122, -.020), (.096, -.166, .076), (.096, -.138, .080), (.050, -.172, .118), (.050, -.144, .124)), Tube([(-.114, -.122, -.020), (-.098, -.137, .078), (-.050, -.143, .122), (.050, -.143, .122), (.098, -.137, .078), (.114, -.122, -.020)], [.0100], Gold, 6));
    for (var i = -2; i <= 2; i++) m.Add(Fur(.058, .074 - (Math.Abs(i) * .008), i % 2 == 0 ? Cream : Cream.Light).Tip(-8).Move(i * .040, -.156, .118 - (Math.Abs(i) * .012)));
    for (var i = 0; i < 9; i++) { var a = 180 + ((i - 4) * 30); m.Add(Fur(.076, .086, i % 2 == 0 ? Cream : Gold).Turn(180).Tip(122).Move(0, SKIN * .84, 0).Roll(a + 180).Move(0, .004, -.082)); }
    return m.Scale(k);
  }

  // The people under it ------------------------------------------------------------------------------------------------------------------------

  private static Mesh Body(double wide = 1, bool sash = true) {
    var m = Lathe(14, Tint, .007, (.124, .056, Tint.Shade), (.130, .080, Tint), (.1235, .110), (.1170, .138), (.104, .196, Gold), (.106, .226, Tint), (.117, .302), (.086, .366), (.050, .394));
    // Fur along the hem, and knots for buttons.
    m.Border(a => .113 + Saw(a, 14, .024), .0110, Gold);
    m.Add(Torus(.128, .019, Cream, 14, 6).Whittle(.004, 4).Lift(.064));
    m.Add(Tube([(0, .372, .076), (0, .330, .110), (0, .262, .113), (0, .230, .109)], [.0052], Gold, 5));
    foreach (var y in (double[])[.272, .318]) m.Add(Block(.054, .010, .010, Gold, .002).Tip(-10).Move(0, y, .1135));
    m.Add(Units.Collar(Gold, .068, .378));
    if (sash) m.Add(Plate([(-.020, 0), (.020, 0), (.030, -.078), (0, -.062), (-.030, -.078)], .010, Gold, .003).Tip(-9).Move(.030, .206, .106));
    m.Scale(wide, 1, wide);
    foreach (var s in _sides) m.Add(Shoe().Turn(s * 10).Move(s * .056, .042, .080 * wide));
    return m;
  }

  private static Mesh Shoe(bool sole = true) => (sole ? Twin(Cream, 0, (.0325, -.001, -.042), (.0375, -.001, .038), (.020, -.001, .063), (.0325, .008, -.042), (.0375, .008, .038), (.020, .008, .063)) : new Mesh()).Add(Twin(Ink, .007, (.028, 0, -.040), (.033, 0, .036), (.018, .004, .058), (.022, .040, -.036), (.026, .034, .024), (.012, .022, .056)));

  private static Mesh Arms(V3 right, V3 left, double r = .034, Paint? cloth = null, double x = .104, double y = .330) => Mesh.Of(
    Sleeve((-x, y, 0), right, cloth ?? Tint.Shade, Cream, SkinFair, r), Sleeve((x, y, 0), left, cloth ?? Tint.Shade, Cream, SkinFair, r));

  /// <summary>Heavy in front, with a cloth on the pommel that is always somewhere else. Origin in the grip.</summary>
  private static Mesh Dao(double length = .28, double width = .054) {
    var m = Mesh.Of(Plate([(-width * .38, .030), (width * .36, .030), (width * .30, length * .55), (width * .42, length * .80), (width * .22, length + .030), (-width * .30, length * .94), (-width * .78, length * .74), (-width * .62, length * .45)], .022, Steel, .009),
      Lathe(10, Gold, .003, (.034, .018), (.036, .026), (.022, .034)).Scale(1, 1, .8), Tube([(0, .026, 0), (.002, -.018, 0), (.010, -.050, 0)], [.0130, .0125, .0135], Walnut, 7), Ball(.018, Gold, 8, 5).Move(.012, -.056, 0));
    return m.Add(Ribbon(.026, .090, Tint).Roll(16).Move(.016, -.058, .006), Ribbon(.024, .072, Gold).Roll(-10).Move(.008, -.058, -.006));
  }

  private static Mesh Warrior() {
    V3 right = (-.188, .230, .100), left = (.168, .230, .114);
    var m = Mesh.Of(Stand(), Body(), Arms(right, left), Dao().Tip(-4).Roll(14).Move(right));
    // The gong. In the hands of somebody with rhythm it's a defense, and in the hands of the others it's an attack.
    var gong = Mesh.Of(Lathe(20, Brass, .005, (.104, 0, Tint), (.116, .006, Tint), (.116, .030, Tint), (.104, .034, Gold), (.098, .026, Gold), (.052, .024, Brass), (.046, .034, Gold), (.020, .044), (0, .046)).Tip(90));
    for (var i = 0; i < 6; i++) gong.Add(Hull(Tint, 0, (-.016, .074, .024), (.016, .074, .024), (0, .090, .024), (0, .062, .024), (0, .075, .029)).Roll(i * 60));
    return m.Add(gong.Turn(17).Move(left + new V3(.016, .002, .026)));
  }

  /// <summary>A stick, a tube, and something in the tube that will take care of the rest.</summary>
  private static Mesh Rocket(double k = 1, bool lit = false) {
    var m = Mesh.Of(Peg(.0060, .250, Birch, 0, 5), Lathe(8, Tint, .003, (.018, .150, Gold), (.018, .162, Tint), (.018, .226, Gold), (.018, .238, Tint), (0, .286)).Smooth(false).Move(.012, 0, 0), Plate([(-.018, 0), (.018, 0), (.018, .034), (0, .052), (-.018, .034)], .006, Cream, 0), Plate([(-.018, 0), (.018, 0), (.018, .034), (0, .052), (-.018, .034)], .006, Tint, 0).Turn(90));
    m.Add(Tube([(.012, .152, 0), (.018, .134, .006), (.012, .120, .008)], [.0028], Walnut, 4));
    if (lit) for (var i = 0; i < 4; i++) m.Add(Hull(i % 2 == 0 ? GlowFire : GlowLava, 0, (-.008, 0, 0), (.008, 0, 0), (0, 0, .007), (.004, -.040 - (i * .008), .010)).Turn(i * 90).Move(.012, .128 - (i * .0012), .008));
    return m.Scale(k);
  }

  private static Mesh Archer() {
    V3 right = (-.150, .216, .104), left = (.194, .276, .124);
    var m = Mesh.Of(Stand(), Body(.97), Arms(right, left, .033), Bow(.46, Tint, Cream).Turn(72).Move(.184, .276, .116));
    foreach (var s in _sides) m.Add(Ball(.0135, Gold, 7, 5).Move(new V3(0, s * .232, -.046).Rotate((0, 1, 0), 72) + new V3(.184, .276, .116)));
    // Aiming is for people whose arrows don't explode.
    m.Add(Rocket(1.06, true).Tip(62).Turn(-18).Move(-.148, .216, .060));
    var box = Mesh.Of(Box(.086, .190, .056, Walnut, .006, .096, .064), Box(.102, .016, .070, Gold, .003).Lift(.182), Box(.092, .014, .062, Tint, .003).Lift(.040));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.026, .008, -.010), (.002, -.010, .014), (.028, .010, -.002)]) box.Add(Rocket().Move(x - .012, h, z));
    return m.Add(box.Roll(-16).Tip(-8).Move(-.022, .176, -.132));
  }

  private static Mesh Defender() {
    V3 right = (-.198, .238, .074), left = (.150, .300, .098);
    var m = Mesh.Of(Stand(), Body(1.04), Arms(right, left, .036), Spear(.62, .195).Tip(-3).Roll(4).Move(right));
    m.Add(Tuft(.040, .060, Tint).Roll(180).Move(right + new V3(-.014, .360, .000)), Tuft(.034, .050, Tint.Light).Roll(168).Turn(80).Move(right + new V3(-.014, .360, .000)));
    // Nobody attacks a person who is changing. It would be extremely rude.
    const double W = .116, H = .340;
    var screen = new Mesh();
    foreach (var (i, turn) in ((int, double)[])[(-1, 24), (0, -24), (1, 24)]) {
      var panel = Mesh.Of(Box(W, H, .020, Brick, .005), Block(W * .84, H * .70, .024, Cream, .001).Lift(H * .56), Block(W * .84, H * .12, .024, Tint, .001).Lift(H * .105));
      // One landscape on three panels: mountains, more mountains, and what might be the sun.
      foreach (var back in (bool[])[false, true]) {
        var far = Layer([(-W * .41, .002), (W * .41, .002), (W * .41, i == 0 ? .110 : .060), (W * .16, i == 0 ? .150 : .110), (-W * .14, i < 0 ? .070 : .120), (-W * .41, i > 0 ? .096 : .050)], .0015, Tint.Light, 0);
        var near = Layer([(-W * .42, 0), (W * .42, 0), (W * .42, i < 0 ? .080 : .036), (W * .20, i == 1 ? .076 : .030), (-W * .16, i == 0 ? .080 : .046), (-W * .42, i == 0 ? .082 : .030)], .0030, Tint, 0);
        var art = Mesh.Of(far, near);
        if (i == 1) art.Add(Layer(Circle(.017, 10), .0015, Gold, 0).Move(.012, .178, 0));
        if (i == -1) foreach (var (x, y) in ((double, double)[])[(-.010, .170), (.014, .182)]) art.Add(Layer([(-.020, 0), (.020, 0), (.012, .007), (-.012, .007)], .0015, Tint.Light, 0).Move(x, y, 0));
        panel.Add(art.Move(0, H * .215, .0121).Turn(back ? 180 : 0));
      }
      foreach (var x in _sides) panel.Add(Box(.014, .012, .032, Walnut, .002).Move(x * W * .38, -.006, 0));
      screen.Add(panel.Turn(turn).Move(i * W * .925, 0, 0));
    }
    // His other jacket.
    screen.Add(Plate([(-.034, .012), (.036, .012), (.046, -.130), (.018, -.118), (-.010, -.142), (-.040, -.124)], .012, Gold, .004).Turn(24).Move(W * .925, H, .017), Plate([(-.034, .012), (.036, .012), (.040, -.100), (-.038, -.092)], .012, Gold, .004).Turn(24).Move(W * .925, H, -.017), Block(.072, .010, .046, Gold.Light, .003).Turn(24).Move(W * .925, H + .009, 0));
    return m.Add(screen.Turn(9).Move(.030, .048, .166));
  }

  /// <summary>The face of a lion on whatever needs one, looking towards +Z.</summary>
  private static Mesh Grin(double r, Paint skin) {
    var m = Dome(r, skin, 10, 3, .62).Tip(90);
    foreach (var s in _sides) m.Add(Drop(r * .24, Snow, 8, 2, .7, back: true).Move(s * r * .36, r * .22, r * .50), Drop(r * .12, Ink, 6, 1, .8).Move(s * r * .34, r * .20, r * .66), Tuft(r * .56, r * .50, Cream).Aim((s * .9, .5, .1)).Move(s * r * .80, r * .34, r * .10));
    return m.Add(Ball(r * .20, Gold.Light, 7, 4).Move(0, -r * .10, r * .62), Hull(Crimson.Shade, 0, (-r * .44, -r * .40, r * .42), (r * .44, -r * .40, r * .42), (-r * .30, -r * .62, r * .34), (r * .30, -r * .62, r * .34), (0, -r * .50, r * .58)), Tuft(r * .30, r * .26, Snow).Tip(190).Move(-r * .22, -r * .36, r * .52), Tuft(r * .30, r * .26, Snow).Tip(190).Move(r * .22, -r * .36, r * .52));
  }

  private static Mesh Swordsman() {
    // A general, as he comes on stage in the third act. The flags mean: a thousand men each. They were too expensive for the play.
    V3 right = (-.182, .240, .124), left = (.158, .214, .112);
    var m = Mesh.Of(Stand(), Body(1.06, false));
    foreach (var (a, h) in ((double, double)[])[(-54, .400), (-19, .450), (19, .450), (54, .400)]) {
      var s = Math.Sign(a);
      var flag = Mesh.Of(Peg(.0080, h, Walnut, 0, 6), Lathe(7, Gold, 0, (.012, h - .004), (.015, h + .012), (0, h + .040)).Smooth(false));
      flag.Add(Plate([(0, 0), (.150, .062), (0, .150)], .014, Gold, .003).Move(.004, h - .166, 0).Scale(s, 1, 1), Plate([(.004, .024), (.104, .064), (.004, .126)], .0195, Tint, .002).Move(.004, h - .166, 0).Scale(s, 1, 1));
      m.Add(flag.Wind(p => Math.Clamp((p.Y - .24) * Math.Abs(p.X) * 14, 0, .5)).Tip(-9).Roll(-a).Move(s * .012, .262, -.112));
    }
    m.Add(Block(.090, .070, .030, Gold, .006).Move(0, .292, -.108));
    // Plates of gold on red silk, or whatever color the silk has this time.
    for (var row = 0; row < 2; row++) for (var i = 0; i < 12; i++) m.Add(Layer([(-.030, 0), (.030, 0), (.032, -.040), (0, -.056), (-.032, -.040)], .010, i % 2 == row ? Gold : Tint.Light, .0025, back: true).Tip(-12).Move(0, .192 - (row * .044), .1120 + (row * .0115)).Turn(i * 30));
    m.Add(Grin(.050, Gold).Tip(-8).Move(0, .296, .096));
    foreach (var s in _sides) m.Add(Grin(.056, Gold).Tip(-34).Turn(s * 74).Move(s * .108, .318, .008));
    m.Add(Arms(right, left, .037, Tint.Shade, .112, .314));
    // Nine rings, so that one can hear him before the applause.
    var blade = Mesh.Of(Plate([(-.026, .040), (.024, .040), (.026, .240), (.036, .370), (.022, .470), (-.030, .446), (-.074, .372), (-.066, .240), (-.040, .130)], .026, Steel, .010), Plate([(.004, .060), (.012, .060), (.014, .240), (.022, .360), (.008, .360), (.004, .240)], .031, Iron, 0));
    for (var i = 0; i < 5; i++) blade.Add(Torus(.0130, .0038, Gold, 6, 3).Move(.031 + (i > 1 ? (i - 1) * .0030 : 0), .124 + (i * .052), 0));
    blade.Add(Grin(.036, Gold).Scale(1, 1, .8).Move(0, .040, .004), Dome(.036, Gold, 10, 2, .5).Tip(-90).Move(0, .040, .004), Lathe(8, Walnut, .002, (.0150, -.070, Walnut), (.0155, -.024, Tint), (.0160, .016)), Torus(.0220, .0060, Gold, 8, 4).Tip(90).Move(0, -.090, 0), Ribbon(.032, .120, Tint).Roll(8).Move(.004, -.108, .004), Ribbon(.028, .096, Gold).Roll(-14).Move(-.004, -.108, -.006));
    return m.Add(blade.Tip(-6).Roll(15).Move(right));
  }

  // The dragon --------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>The head of the longest animal in the world. Origin where the neck ends, looking towards +Z; the jaws are open by some degrees.</summary>
  private static Mesh Dragon(Paint skin, double open = 16, Paint? trim = null, bool light = false) {
    var gold = trim ?? Gold;
    var top = Mesh.Of(Twin(skin, .012, (.070, .000, -.060), (.080, .066, -.060), (.044, .104, -.040), (.064, .000, .050), (.060, .066, .040), (.030, .088, .036)), Twin(skin, .010, (.052, .000, .030), (.042, .044, .040), (.046, .000, .140), (.036, .038, .140), (.058, .002, .166), (.046, .050, .160), (.040, .004, .200), (.030, .040, .196)));
    var low = Mesh.Of(Twin(skin.Shade, .009, (.058, -.034, -.050), (.060, -.004, -.050), (.042, -.028, .120), (.044, -.004, .124), (.028, -.024, .172), (.030, -.004, .174)), Twin(Coral, .004, (.024, -.006, .000), (.020, .006, .010), (.018, -.004, .150), (.014, .010, .150), (0, .016, .188)));
    top.Add(Twin(Crimson.Shade, 0, (.044, -.003, -.020), (.044, .006, -.020), (.036, -.003, .180), (.036, .006, .180)));
    foreach (var s in _sides) {
      for (var i = 0; i < 4; i++) top.Add(Cone(.0095, i == 3 ? .034 : .022, Cream, 4).Tip(180).Move(s * (.044 - (i == 3 ? .008 : i * .001)), .002, .060 + (i * .040)));
      for (var i = 0; i < 3 && !light; i++) low.Add(Cone(.0085, .020, Cream, 4).Move(s * (.036 - (i * .004)), -.006, .070 + (i * .042)));
      top.Add(Ball(.0260, Snow, light ? 7 : 9, 5).Scale(.8, 1, 1).Move(s * .058, .070, .032), Ball(.0150, Ink, 8, 5).Scale(.6, 1.15, 1).Move(s * .0735, .070, .044), Ball(.0048, Snow.Edge, 5, 4).Move(s * .0805, .078, .052));
      top.Add(Tube([(s * .030, .096, .062), (s * .066, .104, .034), (s * .098, .124, -.012)], [.010, .013, .002], gold, 6), Ball(.013, gold, 7, 5).Move(s * .022, .050, .186));
      // Whiskers for feeling, antlers for being seen.
      if (!light) top.Add(Tube(Curve(3, (s * .036, .030, .178), (s * .082, .050, .200), (s * .116, .020, .178), (s * .140, .050, .142)), [.0065, .0062, .0058, .0054, .0050, .0045, .0040, .0034, .0026, .0010], gold, 5));
      top.Add(Tube(Curve(2, (s * .032, .092, -.020), (s * .046, .150, -.056), (s * .070, .196, -.074)), [.0135, .0120, .0105, .0080, .0020], Cream, 6), Tube([(s * .044, .142, -.050), (s * .040, .178, -.030)], [.0085, .0015], Cream, 5));
      for (var i = 0; i < 3; i++) top.Add(Fur(.062, .100 - (i * .012), i % 2 == 0 ? gold : Cream).Tip(-90).Turn(180).Roll(s * (30 + (i * 38))).Move(s * .036, .062 - (i * .020), -.034));
      low.Add(Tuft(.034, .054, Cream).Tip(200).Move(s * .020, -.022, .130));
    }
    top.Add(Fur(.066, .110, Cream).Tip(-90).Turn(180).Move(0, .100, -.026), Tuft(.030, .046, gold).Tip(10).Move(0, .086, .010));
    return Mesh.Of(top.Tip(-open * .5), low.Add(Tuft(.040, .066, Cream.Light).Tip(196).Move(0, -.022, .150)).Tip(open * .5).Move(0, -.002, -.004));
  }

  /// <summary>As much of the dragon as one needs: a tube with a crest, in rings of two paints.</summary>
  private static Mesh Serpent(V3[] path, Func<double, double> thick, Paint skin, Paint ring, Paint crest, int every = 2) {
    var last = path.Length - 1;
    var m = Tube(path, [.. path.Select((_, i) => thick(i / (double)last))], skin, 9).Smooth(false).Banded(9, skin, ring);
    for (var i = 1; i < last; i += every) {
      var way = (path[i + 1] - path[i - 1]).Unit;
      var up = (V3.Up - (way * way.Y)).Unit;
      var r = thick(i / (double)last);
      var side = way.Cross(up);
      V3 At(double x, double y, double z) => path[i] + (side * x * r) + (up * y * r) + (way * z * r);
      m.Add(Hull(crest, 0, At(-.16, .88, -.42), At(.16, .88, -.42), At(-.16, .88, .42), At(.16, .88, .42), At(0, 1.62, -.40)));
    }
    return m;
  }

  private static Mesh MindBender() {
    V3 right = (-.198, .262, .086), left = (.194, .296, .104);
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .007, (.146, .046, Gold), (.152, .072, Tint), (.1440, .100), (.1350, .134), (.118, .200, Gold), (.115, .220, Tint), (.102, .296), (.084, .362), (.050, .396)).Front(Cream, 20, .07, .37).Border(a => .102 + Saw(a, 14, .028), .012, Cream), Units.Collar(Gold, .068, .380));
    foreach (var (shoulder, hand) in ((V3, V3)[])[((-.098, .328, 0), right), ((.098, .328, 0), left)]) m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .90)], [.036, .044, .062], Tint.Shade, 9), Cuff(shoulder, hand, .86, .0635, Cream, .018), Ball(.034, SkinFair, 9, 6).Move(hand));
    // The pearl that the dragon has been chasing since there is a sky.
    var staff = Mesh.Of(Staff(.60, .22), Ball(.046, GlowPearl, 14, 9).Lift(.448));
    foreach (var (a, h) in ((double, double)[])[(0, .074), (90, .060), (180, .080), (270, .064)]) staff.Add(Hull(Gold, .002, (-.020, 0, .014), (.020, 0, .014), (0, 0, .004), (-.017, h * .5, .048), (.017, h * .5, .048), (0, h * .4, .036), (.008, h, .042)).Turn(a + 45).Lift(.374));
    m.Add(staff.Add(Lathe(8, Gold, .003, (.018, .360), (.026, .376), (.018, .390)), Ribbon(.024, .110, Tint).Turn(20).Move(.014, .366, .012), Ribbon(.022, .084, Gold).Turn(-60).Move(-.014, .366, .010)).Move(right));
    // And the dragon, on a stick, because it's a very small one.
    V3 at = left + new V3(.034, .118, .030);
    m.Add(Tube(left + new V3(.004, .010, .004), at + new V3(.010, -.016, .000), .0050, Birch, 6));
    V3[] path = [.. Curve(4, (.074, -.030, -.040), (.066, .012, -.004), (.026, -.014, .022), (-.004, .018, .010), (.014, .062, -.012), (-.020, .080, .012)).Select(p => p + at)];
    m.Add(Serpent(path, t => .0045 + (.0145 * Math.Sin(Math.PI * Math.Min(1, (t * .72) + .10))), Tint, Tint.Light, Gold));
    return m.Add(Dragon(Tint, 24, light: true).Scale(.34).Tip(-4).Turn(-62).Move(path[^1] + new V3(.004, -.010, .000)));
  }

  /// <summary>Two eyes in the dark, on the inside of a mask.</summary>
  private static Mesh Somebody() {
    var m = Ball(R * 1.02, Ink.Shade, 14, 9).Move(_center);
    foreach (var s in _sides) m.Add(Pin(Ball(.027, Snow, 10, 7).Scale(1.05, 1, .4), s * 21, -2, R * 1.02), Pin(Ball(.0150, Ink, 8, 5).Scale(1, 1.2, .4), s * 19, -3, (R * 1.02) + .0085), Pin(Ball(.0050, Snow.Edge, 5, 4), (s * 19) + 3, 2, (R * 1.02) + .0135));
    return m;
  }

  private static Mesh Cloak() {
    // A mask that somebody has forgotten. It has been following you since the market.
    var m = Mesh.Of(Stand(), Somebody().Add(Mask(beard: false)).Move(-_center).Tip(6).Scale(1.14).Move(0, .212, .032));
    // The rest of the lion, lying around.
    m.Add(Lathe(13, Tint, .008, (.176, .036, Tint.Shade), (.182, .062, Tint), (.150, .112), (.100, .150), (0, .164)).Whittle(.008, 5).Scale(1, 1, .84).Move(0, 0, -.040));
    for (var i = 0; i < 9; i++) m.Add(Fur(.062, .060, i % 2 == 0 ? Cream : Gold).Tip(-38).Move(0, .094, .1545).Turn(180 + ((i - 4) * 27)).Scale(1, 1, .84).Move(0, 0, -.040));
    return m;
  }

  /// <summary>Silk, bamboo, and a blade at the end of every rib. Origin in the hand, opening upwards.</summary>
  private static Mesh Fan(double r = .150) {
    var m = new Mesh();
    const int RIBS = 7;
    for (var i = 0; i < RIBS; i++) {
      var a = (i - ((RIBS - 1) / 2.0)) * 23;
      m.Add(Plate([(-r * .045, r * .10), (r * .045, r * .10), (r * .185, r * .78), (0, r * .84), (-r * .185, r * .78)], .010, i % 2 == 0 ? Tint : Tint.Light, 0).Move(0, 0, i % 2 * .0024).Roll(-a));
      m.Add(Plate([(-r * .05, r * .74), (r * .05, r * .74), (r * .055, r * .98), (0, r * 1.18), (-r * .055, r * .98)], .013, Steel, .003).Move(0, 0, i % 2 * .0024).Roll(-a), Block(.0065, r * .80, .016, Gold, 0).Move(0, r * .40, i % 2 * .0024).Roll(-a));
    }
    return m.Add(Lathe(8, Gold, .002, (.012, -.010), (.012, .012)).Tip(90));
  }

  /// <summary>Two buns, a veil, and a look that has made people cross the street.</summary>
  private static Mesh Veiled() {
    var head = Ball(R * .92, SkinFair, 16, 10).Move(_center).Add(Eyes(23, 4, 1, R * .92), Bowl(Ink, 10, .002, 28));
    head.Add(Lathe(14, Tint, .005, (.030, -.014), (.106, .010), (.1310, .062), (.1290, .088)).Tip(-6).Move(0, -.004, .003));
    foreach (var s in _sides) {
      head.Add(Pin(Block(.050, .013, .016, Ink, .004).Roll(s * -13), s * 23, 20, R * .925));
      head.Add(Ball(.044, Ink, 9, 6).Move(s * .080, .238, -.028), Torus(.030, .0085, Tint, 8, 4).Roll(s * -34).Move(s * .066, .212, -.024), Ribbon(.022, .110, Tint.Light).Tip(10).Roll(s * -14).Move(s * .102, .222, -.056));
    }
    return head;
  }

  private static Mesh Fans() {
    // She has cooled down many a hothead.
    var m = Mesh.Of(Stand(.20), Lathe(14, Ink, .007, (.112, .056, Ink.Shade), (.118, .078, Ink), (.1100, .106), (.1025, .134), (.092, .172, Gold), (.096, .200, Ink), (.102, .266), (.078, .324), (.050, .350)).Border(a => .110 + Saw(a, 14, .022), .011, Tint).Tip(5), Torus(.116, .015, Cream, 12, 4).Whittle(.003, 4).Lift(.064));
    foreach (var s in _sides) {
      m.Add(Shoe().Scale(.94).Turn(s * 16).Move(s * .052, .042, .068));
      V3 hand = s < 0 ? (-.168, .312, .112) : (.168, .206, .112);
      m.Add(Sleeve((s * .090, .288, .012), hand, Ink, Tint, SkinFair, .031), Fan(.114).Tip(s < 0 ? 8 : 24).Roll(s < 0 ? 18 : -34).Move(hand + new V3(0, .004, .010)));
      m.Add(Ribbon(.034, .150, Tint).Tip(18).Roll(s * -16).Move(s * .022, .196, -.084).Wind(p => Math.Clamp((.2 - p.Y) * 4, 0, 1)));
    }
    return m.Add(Veiled().Tip(-10).Move(0, .344, .024));
  }

  private static Mesh Drummer() {
    // The largest drum of the city. He took it along because the mayor wanted some peace and quiet.
    var m = Mesh.Of(Stand(.295), Lathe(16, Tint, .010, (.176, .070, Tint.Shade), (.196, .110, Tint), (.1930, .146), (.1895, .188), (.186, .230, Gold), (.190, .266, SkinFair), (.206, .390), (.180, .500), (.122, .566), (.084, .592)).Border(a => .150 + Saw(a, 16, .036), .016, Cream), Torus(.184, .027, Cream, 16, 6).Whittle(.005, 4).Lift(.082));
    foreach (var s in _sides) {
      m.Add(Shoe().Scale(1.75).Turn(s * 12).Move(s * .094, .042, .150));
      // A waistcoat that was already too small last year.
      m.Add(Hull(Tint, .010, (s * .082, .290, .170), (s * .196, .290, .060), (s * .208, .290, -.080), (s * .090, .290, -.196), (s * .096, .510, .134), (s * .188, .470, .050), (s * .192, .470, -.060), (s * .070, .540, -.120), (s * .108, .560, .040), (s * .070, .575, -.040)));
      m.Add(Grin(.074, Gold).Tip(-48).Turn(s * 76).Move(s * .196, .512, .000));
      m.Add(Tube([(s * .096, .560, .060), (s * .150, .480, .176), (s * .170, .400, .230)], [.0150], Walnut, 6), Tube([(s * .096, .560, .000), (s * .076, .556, -.124), (s * .044, .420, -.204), (s * .036, .246, -.192)], [.0150], Walnut, 6));
    }
    // Lion on the skin, studs around it, and a hole that nobody mentions.
    var drum = Mesh.Of(Lathe(18, Tint, .008, (.168, -.110, Gold), (.176, -.098, Tint), (.204, 0, Tint), (.176, .098, Gold), (.168, .110, Cream), (0, .114)));
    for (var i = 0; i < 16; i++) foreach (var y in _sides) drum.Add(Hull(Gold.Light, 0, (-.010, 0, 0), (.010, 0, 0), (0, .010, 0), (0, -.010, 0), (0, 0, .011)).Move(0, y * .082, .1810).Turn(i * 22.5));
    foreach (var s in _sides) drum.Add(Torus(.030, .0075, Gold, 10, 5).Tip(90).Turn(90).Move(s * .206, -.018, 0));
    drum.Add(Layer(Star(8, .092, .060), .0030, Tint, 0).Tip(-90).Lift(.1118), Layer(Circle(.044, 12), .0050, Gold, 0).Tip(-90).Lift(.1120), Layer(Star(5, .026, .011), .0065, Cream, 0).Tip(-90).Lift(.1122));
    m.Add(drum.Tip(56).Move(0, .312, .236));
    V3 right = (-.314, .640, .150), left = (.292, .470, .276);
    m.Add(BigArm((-.176, .474, .000), (-.322, .486, .046), right, SkinFair, Tint, SkinFair, .064), BigArm((.176, .474, .000), (.330, .430, .110), left, SkinFair, Tint, SkinFair, .064));
    var mallet = Mesh.Of(Peg(.0190, .300, Walnut, .004, 8).Lift(-.080), Lathe(12, Cream, .006, (.034, .200, Cream), (.056, .222, Cream), (.060, .262, Tint), (.060, .286, Cream), (.052, .322), (.026, .340), (0, .342)), Ball(.026, Gold, 8, 5).Lift(-.084));
    return m.Add(mallet.Copy().Scale(1.12).Tip(-6).Roll(24).Move(right), mallet.Scale(1.12).Aim((-.78, .20, .30)).Move(left));
  }

  // Those who are carried ------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Whoever has paid for the seat, from the seat at the origin; the neck is .226 higher.</summary>
  private static Mesh Sitting(Paint? cloth = null) {
    var c = cloth ?? Tint;
    var m = Lathe(12, c, .006, (.082, 0, Gold), (.084, .030, c), (.092, .140), (.070, .200), (.044, .226)).Add(Torus(.058, .0135, Gold, 10, 4).Lift(.214), Block(.046, .009, .009, Gold, 0).Move(0, .100, .0905), Block(.046, .009, .009, Gold, 0).Move(0, .142, .0900));
    foreach (var s in _sides) m.Add(Tube([(s * .035, .022, 0), (s * .090, .004, .046), (s * .100, -.086, .036)], [.040, .038, .030], c.Shade, 8), Torus(.030, .0120, Cream, 8, 4).Move(s * .100, -.092, .037), Shoe(false).Scale(.86).Turn(s * 8).Move(s * .100, -.142, .044));
    return m;
  }

  /// <summary>Trousers with fur on them, and somebody's own shoes.</summary>
  private static Mesh Trousers(V3 hip, V3 knee, V3 foot, Paint cloth) {
    var ankle = foot + new V3(0, .034, -.006);
    return Mesh.Of(Tube([hip, knee, ankle - new V3(0, .008, 0)], [.044, .040, .031], cloth, 8), Torus(.0365, .0135, Cream, 8, 4).Aim(knee - ankle).Move(V3.Lerp(knee, ankle, .42)), Torus(.0325, .0135, Cream, 8, 4).Aim(knee - ankle).Move(V3.Lerp(knee, ankle, .82)), Shoe(false).Scale(.94).Move(foot));
  }

  private static Mesh Rider() {
    // The front sees everything, and gets the applause.
    var m = LongStand(.205, .310);
    foreach (var s in _sides) m.Add(Trousers((s * .056, .190, .080), (s * .062, .130, .100 + (s * .022)), (s * .060, .042, .078 + (s * .036)), Cream), Trousers((s * .056, .190, -.150), (s * .062, .130, -.142 - (s * .018)), (s * .060, .042, -.172 - (s * .028)), Tint.Shade));
    // The cloth goes over both, and hides what it can.
    m.Add(Twin(Tint, .014, (.108, .150, -.206), (.118, .148, .000), (.106, .154, .110), (.098, .252, -.200), (.106, .262, -.010), (.096, .256, .100), (.046, .292, -.180), (.050, .306, -.010), (.046, .292, .090)));
    foreach (var s in _sides) {
      for (var i = 0; i < 7; i++) m.Add(Fur(.056, .064, i % 2 == 0 ? Cream : Gold, 0).Tip(-4).Turn(s * 90).Move(s * (.1130 + (Math.Sin(i * .5) * .005)), .190, -.180 + (i * .044)));
      for (var i = 0; i < 6; i++) m.Add(Fur(.056, .056, i % 2 == 0 ? Tint.Light : Cream, 0).Tip(-22).Turn(s * 90).Move(s * (.1020 + (Math.Sin((i + .4) * .5) * .006)), .244, -.158 + (i * .044)));
    }
    // The back sees the front's behind, and has a few questions.
    var back = Mesh.Of(Ball(R, SkinFair, 12, 8).Move(_center), Eyes(22, 2)).Add(Bowl(Ink, 14, .008, 20, 0, 11), Torus(.1385, .0110, Tint, 11, 4).Tip(-14).Move(_center).Move(0, .044, -.012));
    foreach (var s in _sides) back.Add(Pin(Block(.052, .015, .018, Ink, .004).Roll(s * -20), s * 22, 17, R + .004));
    back.Add(Smile(-1));
    m.Add(back.Scale(.62).Tip(-6).Turn(180).Move(0, .190, -.212), Torus(.074, .0190, Cream, 12, 6).Whittle(.003, 5).Tip(64).Move(0, .214, -.196));
    m.Add(Tube(Curve(3, (0, .280, -.176), (0, .350, -.222), (0, .420, -.206)), [.016, .018, .022, .026, .028, .024, .014], Cream, 7), Ball(.028, Gold, 8, 6).Move(0, .424, -.206));
    // The lion itself. Under the mask somebody is enjoying himself.
    m.Add(Lion(.84).Tip(-6).Move(0, .268, .166));
    m.Add(Twin(Gold, .006, (.066, .282, -.120), (.066, .282, .004), (.050, .312, -.120), (.050, .312, .004)), Sitting().Move(0, .300, -.055));
    V3 right = (-.166, .394, .036), left = (.092, .384, .058);
    return m.Add(Arms(right, left, .031, null, .080, .472).Move(0, 0, 0), Spear(.62, .30).Tip(11).Roll(6).Move(right));
  }

  private static Mesh Knight() {
    // Six legs. All of them want to go somewhere else.
    var m = LongStand(.205, .310);
    foreach (var (i, z) in ((int, double)[])[(0, .110), (1, -.040), (2, -.190)]) foreach (var s in _sides) m.Add(Trousers((s * .050, .186, i == 2 ? z + .010 : z), (s * .058, .126, z + .012 + (s * (i == 1 ? -.016 : .016))), (s * .056, .042, z - .004 + (s * (i == 1 ? -.024 : .024))), i % 2 == 0 ? Cream : Gold));
    V3[] path = Curve(3, (0, .130, -.300), (0, .226, -.262), (0, .290, -.180), (0, .234, -.080), (0, .250, .020), (0, .330, .096), (0, .356, .160));
    double Thick(double t) => .016 + (.066 * Math.Sin(Math.PI * Math.Min(1, (t * .66) + .12)));
    m.Add(Serpent(path, Thick, Tint, Tint.Light, Gold));
    // Scales that turn into cloth halfway down, because that's what one can buy.
    m.Add(Twin(Gold, .005, (.110, .096, -.232), (.110, .096, .094), (.106, .116, -.230), (.106, .116, .092)), Twin(Tint, .010, (.1075, .112, -.230), (.1075, .112, .092), (.092, .220, -.222), (.092, .220, .086), (.040, .254, -.214), (.040, .254, .080)));
    foreach (var s in _sides) for (var row = 0; row < 2; row++) for (var i = 0; i < 6 - row; i++) m.Add(Layer([.. Circle(.030, 7, .5)], .006, row == 0 ? Cream : Tint.Light, 0, back: true).Tip(-8).Turn(s * 90).Move(s * (.1040 - (row * .0060)), .146 + (row * .040), -.196 + ((i + (row * .5)) * .052)));
    m.Add(Dragon(Tint, 20).Scale(.98).Tip(4).Move(0, .330, .176));
    for (var i = -1; i <= 1; i++) m.Add(Plume(.050, .096, i == 0 ? Gold : Cream).Roll(i * -34).Tip(-40).Move(i * .010, .128, -.290));
    m.Add(Twin(Gold, .006, (.066, .282, -.130), (.066, .282, .000), (.050, .312, -.130), (.050, .312, .000)), Sitting(Steel).Move(0, .302, -.060));
    foreach (var s in _sides) m.Add(Grin(.050, Gold).Tip(-34).Turn(s * 74).Move(s * .078, .474, -.056));
    V3 right = (-.164, .392, .040), left = (.104, .388, .046);
    m.Add(Arms(right, left, .032, Steel, .086, .470).Move(0, 0, 0), Lance().Tip(18).Roll(5).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(2, left, (.074 + (s * .018), .370, .110), (s * .062, .366, .180)), [.0045], Mud, 4));
    return m;
  }

  /// <summary>A round thing with a fuse. It is always smaller than one has been told, and louder.</summary>
  private static Mesh Cracker(double r, bool lit) {
    var m = Mesh.Of(Lathe(12, Tint, .003, (r * .34, -r * .96, Gold), (r * .62, -r * .80, Tint), (r, -r * .22, Gold), (r, r * .22, Tint), (r * .62, r * .80, Gold), (r * .34, r * .98)));
    V3[] fuse = [(0, r * .92, 0), (r * .10, r * 1.24, 0), (r * .36, r * 1.40, .004), (r * .54, r * 1.30, 0)];
    m.Add(Tube(fuse, [r * .075], Walnut, 5));
    if (lit) m.Add(Hull(GlowFire, 0, (r * .20, 0, 0), (-r * .20, 0, 0), (0, r * .34, 0), (0, -r * .18, 0), (0, 0, r * .20), (0, 0, -r * .20)).Move(fuse[^1]), Hull(GlowLava, 0, (r * .14, 0, 0), (-r * .10, 0, 0), (r * .16, r * .24, 0), (0, 0, r * .13), (0, 0, -r * .13)).Move(fuse[^1] + new V3(r * .10, 0, 0)));
    return m;
  }

  private static Mesh Catapult() {
    // Please stand behind the line. There is no line anymore? Then please stand further away.
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Block(.036, .046, .47, Brick, .009).Move(s * .105, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Units.Wheel(.082).Roll(s * -90).Move(s * .126, .082, z));
      m.Add(Tube((s * .100, .130, .100), (s * .086, .350, -.010), .018, Brick, 6), Tube((s * .100, .130, -.110), (s * .086, .350, -.010), .018, Brick, 6));
      m.Add(Plate([(-.110, 0), (.110, 0), (.096, .080), (.040, .080), (.030, .100), (-.030, .100), (-.040, .080), (-.096, .080)], .018, Tint, .006).Turn(90).Move(s * .130, .148, -.010), Grin(.034, Gold).Turn(s * 90).Move(s * .138, .204, -.010));
    }
    foreach (var z in (double[])[-.195, .195]) m.Add(Block(.25, .040, .040, Walnut, .008).Move(0, .1165, z));
    m.Add(Peg(.017, .226, Walnut, .004, 8).Lift(-.113).Roll(90).Move(0, .350, -.010));
    m.Add(Tube([(0, .210, .110), (0, .350, -.010), (0, .510, -.146)], [.025, .023, .018], Birch, 8), Lathe(8, Gold, .003, (.026, -.010), (.026, .010)).Aim((0, .76, -.65)).Move(0, .430, -.078));
    m.Add(Lathe(12, Gold, .005, (.030, 0, Gold), (.066, .026, Gold), (.076, .052, Tint), (.064, .052, Walnut.Shade), (.048, .030, Walnut.Shade), (0, .022)).Tip(-42).Move(0, .502, -.154), Cracker(.066, true).Tip(-30).Turn(20).Move(0, .570, -.190));
    // The rest of the evening's program.
    m.Add(Block(.176, .014, .380, Oak, .003).Move(0, .136, 0));
    m.Add(Box(.150, .056, .110, Walnut, .006).Move(0, .140, .108));
    for (var i = 0; i < 4; i++) for (var j = 0; j < 2; j++) m.Add(Mesh.Of(Lathe(7, Tint, 0, (.0165, 0, Gold), (.0165, .014, (i + j) % 2 == 0 ? Tint : Cream), (.0165, .092, Gold), (0, .128)).Smooth(false)).Tip(24 + (j * 4)).Roll((1.5 - i) * 5).Move((i - 1.5) * .035, .180 + (j * .006), .084 + (j * .044)));
    m.Add(Tube((0, .478, -.118), (0, .140, -.188), .006, Cream, 4), Cracker(.034, false).Tip(20).Move(-.052, .176, -.128), Cracker(.030, false).Tip(-24).Turn(80).Move(.030, .172, -.140));
    return m.Add(Flag(.36, .15, .095).Move(.105, .140, -.195));
  }

  private static Mesh Kite(double k = 1) {
    var m = Mesh.Of(Plate([(0, -.110), (.090, .016), (0, .086), (-.090, .016)], .010, Tint, .003), Plate([(0, -.070), (.050, .012), (0, .052), (-.050, .012)], .0145, Cream, 0), Block(.180, .0060, .0160, Birch, 0).Lift(.016), Block(.0060, .196, .0160, Birch, 0).Lift(-.012));
    foreach (var s in _sides) m.Add(Drop(.0150, Ink, 7, 1, .3).Scale(1, 1.2, 1).Move(s * .022, .018, .0072));
    m.Add(Tube([(0, -.108, 0), (.014, -.150, .004), (-.010, -.196, 0), (.012, -.240, .004)], [.0028], Cream, 4));
    foreach (var (x, y, a) in ((double, double, double)[])[(.012, -.150, 20), (-.008, -.196, -20), (.011, -.238, 16)]) m.Add(Plate([(-.024, .010), (0, .002), (.024, .010), (.024, -.010), (0, -.002), (-.024, -.010)], .006, y < -.19 && y > -.2 ? Gold : Tint.Light, 0).Roll(a).Move(x, y, .002));
    return m.Scale(k).Wind(p => .3);
  }

  private static Mesh Explorer() {
    // She goes where the wind goes, and stops where lunch is ready.
    V3 right = (-.180, .238, .118), left = (.150, .286, .126);
    var m = Mesh.Of(Torso(Sand, Tint, .94), Units.Collar(Gold, .070, .376), Arms(right, left, .033, Sand.Shade, .100));
    m.Add(Tube([(0, .366, .080), (0, .330, .104), (0, .262, .106)], [.0050], Gold, 5));
    foreach (var y in (double[])[.274, .318]) m.Add(Block(.050, .009, .009, Gold, .002).Tip(-10).Move(0, y, .1085));
    foreach (var s in _sides) m.Add(Shoe().Turn(s * 9).Move(s * .056, 0, .040));
    m.Add(Staff(.60, .223).Tip(-6).Roll(6).Move(right), Ball(.024, Gold, 8, 6).Move(-.222, .612, .078));
    // The kite knows the way. It only never says how far.
    V3 sky = (.206, .706, -.070);
    m.Add(Tube(Curve(3, left, (.178, .440, .080), (.200, .600, -.020), sky + new V3(0, -.020, .012)), [.0042, .0040, .0038, .0036, .0034, .0032, .0030, .0030, .0030, .0030], Birch, 5), Lathe(8, Birch, .002, (.020, -.024, Gold), (.020, -.018, Birch), (.013, -.012, Cream), (.013, .012, Birch), (.020, .018, Gold), (.020, .024)).Roll(90).Move(left + new V3(0, -.004, .030)), Kite(.92).Tip(-24).Roll(-12).Turn(8).Move(sky));
    // Dumplings, on four floors. The top floor is still warm.
    for (var i = 0; i < 4; i++) m.Add(Lathe(13, Birch, .004, (.090 - (i * .002), 0, Birch), (.092 - (i * .002), .012, Straw), (.092 - (i * .002), .044, Birch), (.088 - (i * .002), .054)).Move(i % 2 * .004, .124 + (i * .055), -.176));
    m.Add(Lathe(13, Straw, .005, (.090, 0, Birch), (.090, .012, Straw), (.060, .034, Tint), (.024, .044, Gold), (.018, .058), (0, .062)).Move(0, .344, -.176), Block(.030, .236, .014, Mud, .003).Move(-.044, .238, -.262), Block(.030, .236, .014, Mud, .003).Move(.044, .238, -.262));
    m.Add(Tube(Curve(3, (.014, .396, -.176), (.030, .430, -.170), (-.002, .464, -.178), (.018, .506, -.172)), [.0110, .0106, .0100, .0092, .0082, .0072, .0060, .0046, .0030, .0008], Snow, 6), Lathe(10, Tint, .006, (.032, -.100, Cream), (.034, -.068, Tint), (.034, .068, Cream), (.032, .100)).Roll(90).Move(0, .092, -.178));
    foreach (var s in _sides) m.Add(Tube([(s * .044, .352, -.226), (s * .072, .372, -.110), (s * .082, .346, .020), (s * .098, .270, .056), (s * .100, .200, .016)], [.0105], Mud, 5));
    return m;
  }

  // The fleet: a festival that has got out of hand --------------------------------------------------------------------------------------------------------

  /// <summary>Whoever steers; the head of the tribe goes on top, .346 above the deck.</summary>
  private static Mesh Mate(V3 right, V3 left, double k = .64) => Lathe(12, Tint, .006, (.110, 0), (.104, .130, Gold), (.106, .154, Tint), (.104, .250), (.080, .316), (.048, .346))
    .Add(Units.Collar(Gold, .064, .332), Block(.050, .010, .010, Gold, 0).Tip(-8).Move(0, .216, .1040), Block(.050, .010, .010, Gold, 0).Tip(-8).Move(0, .258, .0995), Arms(right, left, .033, null, .092, .286)).Scale(k);

  private static readonly V3 _steer = (.104, .196, .112);
  private static V3 Mirrored(V3 at) => at with { X = -at.X };

  private static Mesh Mast(double height, double r = .016) => Units.Mast(height, r);

  /// <summary>Paper, a candle and four coins. It hangs from the origin.</summary>
  private static Mesh Lantern(double r, Paint? skin = null, Paint? glow = null) => Spun(8, Gold, (0, -r * 2.05), (r * .46, -r * 2.05, Gold), (r * .50, -r * 1.90, skin ?? Tint), (r * .92, -r * 1.55), (r, -r * 1.28, glow ?? GlowWindow), (r, -r * .92, skin ?? Tint), (r * .92, -r * .65), (r * .50, -r * .30, Gold), (r * .46, -r * .14), (0, -r * .14)).Smooth(false)
    .Add(Tube((0, -r * .20, 0), (0, 0, 0), r * .07, Walnut, 4), Tuft(r * .34, r * .80, skin ?? Tint).Roll(180).Move(0, -r * 2.0, 0));

  /// <summary>A sail of mats, with a stick of bamboo between every two of them.</summary>
  private static Mesh Junk(double w, double h, double belly, Paint one, Paint other, Paint stick) {
    // Finer than other sails: the shade of a batten only falls next to it.
    const int NX = 8, NY = 15;
    V3 At(double u, double v, double off) => (u * w / 2 * (1 - (.20 * v)), (v * h) - (.10 * h * (1 - v) * Math.Max(0, 1 - (u * u)) * .35), (belly * (1 - (u * u * .85)) * Math.Sin(Math.PI * ((v * .86) + .07))) + off);
    var m = Loft([.. Enumerable.Range(0, NY + 1).Select(j => (V3[])[.. Enumerable.Range(0, NX + 1).Select(i => At((i * 2.0 / NX) - 1, (double)j / NY, 0)), .. Enumerable.Range(0, NX + 1).Reverse().Select(i => At((i * 2.0 / NX) - 1, (double)j / NY, -.016))])], one)
      .Repaint((c, _, p) => (int)Math.Floor(Math.Clamp(c.Y / h, 0, .999) * 5) % 2 == 1 ? other : p);
    for (var j = 0; j <= 5; j++) m.Add(Tube([.. Enumerable.Range(0, 5).Select(i => At(-1.04 + (i * .52), j / 5.0, .004))], [.0062], stick, 5));
    return m.Wind(p => .16 * Math.Sin(Math.PI * Math.Clamp(p.Y / h, 0, 1)));
  }

  private static Mesh Raft() {
    // By day it's a raft. By night it's the most beautiful thing on the river, and an easy target.
    var m = new Mesh();
    double[] lengths = [.45, .50, .47, .51, .46, .49];
    for (var i = 0; i < 6; i++) m.Add(Bamboo(((i - 2.5) * .070, .008, -lengths[i] / 2), ((i - 2.5) * .070, .008, lengths[i] / 2), .0365, 3, i % 2 == 0 ? Birch.Shade : Birch));
    foreach (var z in (double[])[-.180, .180]) m.Add(Peg(.012, .420, Brick, .002, 7).Lift(-.210).Roll(90).Move(0, .050, z));
    m.Add(Mast(.56).Move(0, .046, -.164), Junk(.33, .300, .050, Tint, Tint.Light, Walnut).Move(0, .252, -.146), Pennant(.12, .07).Move(.006, .604, -.164));
    // Lanterns on fishing rods. So far nothing has bitten.
    foreach (var (x, z, h, r) in ((double, double, double, double)[])[(-.190, .180, .330, .046), (.190, .180, .290, .042), (.190, -.150, .250, .036)]) {
      var s = Math.Sign(x);
      V3[] rod = Curve(3, (x, .040, z), (x + (s * .006), h * .70, z + .006), (x + (s * .012), h, z + .024), (x + (s * .016), h + .006, z + .052));
      m.Add(Tube(rod, [.0105, .0100, .0095, .0090, .0085, .0080, .0075, .0070, .0065, .0060], Walnut, 6), Lantern(r, r < .04 ? Cream : Tint).Move(rod[^1]));
    }
    V3 right = (-.156, .214, .092), at = (0, .062, .072);
    m.Add(Mate(right, _steer, .74).Move(at), Bamboo(at + (right * .74) + new V3(.050, -.200, .030), at + (right * .74) + new V3(-.060, .240, -.036), .0100, 4));
    return m.Add(Cracker(.030, false).Move(.100, .069, -.030), Cracker(.024, false).Tip(80).Turn(40).Move(.112, .068, .040), Lathe(10, Birch, .003, (.040, 0, Birch), (.041, .008, Straw), (.041, .034, Birch), (.039, .044, Straw), (.020, .056), (0, .058)).Move(-.110, .046, -.060));
  }

  private const double RISE = 13;
  private static V3 Raised(V3 p) => (p - new V3(0, 0, -.26)).Rotate((1, 0, 0), -RISE) + new V3(0, -.002, -.26);

  private static Mesh Scout() {
    // The lantern wants to go up, the boat wants to go home. Together they are twice as fast.
    var m = Units.Boat(.58, .114, .092, Walnut, Tint, .11, .07);
    m.Add(Mate(Mirrored(_steer), _steer, .62).Move(0, .092, .020));
    m.Add(Peg(.0145, .500, Walnut, 0, 8).Move(0, .080, -.120), Mesh.Of(Plate([(.016, .010), (.250, .046), (.196, .200), (.016, .360)], .016, Tint, .005)).Turn(64).Move(0, .150, -.120).Wind(_ => .18), Tube((0, .162, -.120), (.1137, .200, -.3531), .0105, Walnut, 6));
    foreach (var (y, l) in ((double, double)[])[(.090, .216), (.170, .186), (.250, .110)]) m.Add(Tube((0, .150 + y, -.120), new V3(0, 0, 0) + new V3(Math.Sin(64 * Math.PI / 180) * 0, 0, 0) + new V3(l * Math.Cos(64 * Math.PI / 180), .150 + y + .012, -.120 - (l * Math.Sin(64 * Math.PI / 180))), .0105, Walnut, 5));
    m = m.Map(Raised);
    // Rice paper over bamboo. The mast is only there for the insurance.
    var ring = Raised((0, .570, -.120));
    m.Add(Lathe(12, Cream, .004, (.070, 0, Gold), (.074, .012, GlowWindow), (.094, .062, Cream), (.112, .122, Tint), (.114, .156, Cream), (.100, .202), (.064, .234), (0, .246)).Smooth(false).Move(ring), Torus(.071, .0070, Gold, 12, 4).Move(ring), Lathe(8, Walnut, .003, (.012, -.026), (.034, -.012, Gold), (.036, -.004)).Smooth(false).Move(ring));
    foreach (var a in (double[])[45, 135, 225, 315]) { var (sin, cos) = Math.SinCos(a * Math.PI / 180); m.Add(Tube(ring + new V3(sin * .034, -.008, cos * .034), ring + new V3(sin * .070, .002, cos * .070), .0045, Gold, 4)); }
    foreach (var s in _sides) foreach (var (x, y, z) in ((double, double, double)[])[(.112, .108, .060), (.104, .112, -.190)]) m.Add(Tube(ring + new V3(s * .069, .002, z > 0 ? .012 : -.012), Raised((s * x, y, z)), .0034, Cream, 4), Tuft(.020, .044, Tint).Roll(180).Move(ring + new V3(s * .071, 0, z > 0 ? .012 : -.012)));
    return m;
  }

  private static Mesh Rammer() {
    // Thirty-one paddles, one drum, and no discussion about the rhythm. Most of the paddles are ill today.
    var m = Units.Boat(.64, .118, .100, Walnut, Tint, .05, .12);
    m.Add(Serpent(Curve(3, (0, .060, .160), (0, .108, .216), (0, .116, .270)), t => .066 - (t * .010), Tint, Tint.Light, Gold, 2), Dragon(Tint, 22).Scale(.94).Tip(10).Move(0, .096, .290));
    m.Add(Serpent(Curve(4, (0, .110, -.250), (0, .210, -.330), (0, .320, -.330), (0, .370, -.270)), t => .040 * (1 - (t * .85)), Tint, Tint.Light, Gold, 2), Plume(.060, .100, Gold).Tip(36).Move(0, .362, -.274), Plume(.046, .080, Cream).Tip(10).Move(0, .362, -.278));
    // Scales, as far as the paint went.
    foreach (var s in _sides) {
      for (var i = 0; i < 6; i++) { var z = -.220 + (i * .076); var w = .118 * (z > 0 ? Math.Pow(1 - Math.Pow(z / .32, 2.3), .72) : 1 - (.42 * Math.Pow(-z / .32, 2.6))); m.Add(Layer([.. Circle(.028, 7)], .006, i % 2 == 0 ? Gold : Tint.Light, .002, back: true).Turn(s * 90).Move(s * w * .945, .064, z)); }
      for (var i = 0; i < 4; i++) { var z = -.190 + (i * .082); m.Add(Tube((s * .088, .150, z + .016), (s * .204, -.004, z - .014), .0070, Birch, 5), Plate([(-.010, 0), (.010, 0), (.020, -.026), (.016, -.066), (-.016, -.066), (-.020, -.026)], .010, i % 2 == 0 ? Tint : Birch, 0).Turn(s * 90).Roll(s * 37).Move(s * .204, -.002, z - .014)); }
    }
    m.Add(Mast(.52, .018).Move(0, .09, -.206), Junk(.36, .290, .050, Tint, Cream, Walnut).Move(0, .290, -.186), Pennant(.17, .08).Move(.006, .624, -.206));
    // The drummer is the only one who faces the enemy. It keeps him in time.
    V3 right = (-.140, .286, .126), left = (.124, .222, .148), at = (0, .114, .020);
    m.Add(Mate(right, left, .62).Move(at), Lathe(12, Tint, .003, (.046, 0, Gold), (.054, .030, Tint), (.048, .058, Gold), (.044, .062, Cream), (0, .064)).Move(0, .100, .128));
    foreach (var (hand, roll) in ((V3, double)[])[(right, -20), (left, 28)]) m.Add(Mesh.Of(Peg(.0056, .070, Walnut, 0, 5).Lift(-.014), Ball(.0110, Cream, 6, 4).Lift(.060)).Tip(28).Roll(roll).Move(at + (hand * .62)));
    return m;
  }

  private static Mesh Bomber() {
    // For the emperor's birthday. Which emperor, one finds out by looking at who's left.
    var m = Units.Boat(.64, .176, .122, Oak, Tint, .10, .09);
    m.Add(Lathe(14, Walnut, .007, (.108, 0), (.100, .030)).Move(0, .120, .100));
    m.Add(Lathe(12, Tint, .006, (.060, -.05, Gold), (.074, 0, Gold), (.070, .020, Tint), (.066, .110, Gold), (.069, .128, Tint), (.072, .186, Gold), (.082, .200, Gold), (.082, .222, Ink), (.060, .220, Ink), (.058, .150, Ink)).Tip(38).Move(0, .182, .066));
    m.Add(Grin(.060, Gold).Tip(4).Move(0, .200, .148), Rocket(1.0).Scale(2.05, 1.20, 2.05).Move(-.024, -.090, 0).Tip(38).Move(0, .322, .176));
    foreach (var s in _sides) m.Add(Hull(Brick, .007, (s * .064, .142, .026), (s * .064, .142, .141), (s * .090, .142, .026), (s * .090, .142, .141), (s * .064, .236, .066), (s * .090, .236, .066), (s * .064, .236, .101), (s * .090, .236, .101)));
    foreach (var (x, y, z, a) in ((double, double, double, double)[])[(-.103, .152, .004, 0), (-.052, .154, -.024, 60), (-.092, .154, -.062, 140), (-.082, .204, -.026, 30)]) m.Add(Cracker(.028, false).Turn(a).Move(x, y, z));
    m.Add(Mast(.54, .017).Move(0, .11, -.285), Junk(.33, .270, .038, Tint, Tint.Light, Walnut).Move(0, .322, -.267), Pennant(.15, .075).Move(.006, .650, -.285));
    // As far away as the stick is long.
    V3 right = (-.150, .250, .100), at = (.074, .128, -.070);
    m.Add(Mate(right, _steer, .64).Move(at));
    V3 hand = at + (right * .64), way = (new V3(-.004, .244, .038) - hand).Unit;
    return m.Add(Tube(hand - (way * .060), hand + (way * .080), .0058, Birch, 5), Hull(GlowFire, 0, (-.009, 0, 0), (.009, 0, 0), (0, 0, .009), (0, 0, -.009), (.002, .026, 0)).Move(hand + (way * .078)));
  }

  /// <summary>An eight-sided roof, every corner of which has been pulled up by hand.</summary>
  private static Mesh Eaves8(double r, double h, double y, double curl = .026, double top = .30) => Lathe(16, Tint, 0, (r * .90, y - .004, Tint.Shade), (r, y, Tint.Edge), (r * .975, y + .008, Tint), (r * .74, y + (h * .30)), (r * .48, y + (h * .66)), (r * top, y + h)).Smooth(false)
    .Map(p => { var far = Math.Sqrt((p.X * p.X) + (p.Z * p.Z)); if (far < 1e-6) return p; var corner = (int)Math.Round((Math.Atan2(p.X, p.Z) / Math.Tau * 16) + 16.5) % 2 == 0; var k = Math.Pow(far / r, 5); return corner ? new V3(p.X * (1 + (.05 * k)), p.Y + (curl * k), p.Z * (1 + (.05 * k))) : new V3(p.X * (1 - (.035 * k)), p.Y, p.Z * (1 - (.035 * k))); });

  /// <summary>A floor of a pagoda with everything that belongs on it, from the ground at the origin up to the roof.</summary>
  private static Mesh Floor(double r, double h, double roof, double over = 1.45, bool windows = true) {
    var m = Mesh.Of(Lathe(8, Cream, .004, (r, 0, Cream), (r * .97, h)).Smooth(false), Lathe(8, Brick, 0, (r * 1.03, h * .06), (r * 1.03, h * .16)).Smooth(false), Lathe(8, Brick, 0, (r * 1.02, h * .84), (r * 1.02, h * .97)).Smooth(false), Eaves8(r * over, roof, h - .004));
    for (var i = 0; i < 8; i++) {
      m.Add(Block(.010, h * .92, .010, Brick, 0).Move(0, h * .5, r * .985).Turn((i + .5) * 45));
      if (windows && i is 0 or 1 or 2) m.Add(Mesh.Of(Block(r * .36, h * .46, .008, Brick, 0), Block(r * .24, h * .34, .012, GlowWindow, 0)).Move(0, h * .52, r * .912).Turn(i * 45));
    }
    return m;
  }

  private static Mesh Juggernaut() {
    // The dragon has been told that it's the parade. The pagoda has been told nothing.
    var m = Units.Boat(.80, .206, .160, Tint.Shade, Tint, .08, .10);
    m.Add(Serpent(Curve(4, (0, .080, .240), (0, .190, .326), (0, .330, .314), (0, .400, .366)), t => .094 - (t * .026), Tint, Tint.Light, Gold, 2), Dragon(Tint, 24).Scale(1.14).Tip(16).Move(0, .386, .360));
    m.Add(Serpent(Curve(4, (0, .150, -.330), (0, .250, -.440), (0, .390, -.440), (0, .450, -.360)), t => .066 * (1 - (t * .85)), Tint, Tint.Light, Gold, 2), Plume(.080, .130, Gold).Tip(36).Move(0, .440, -.340), Plume(.060, .100, Cream).Tip(6).Move(0, .438, -.348));
    foreach (var s in _sides) {
      for (var row = 0; row < 2; row++) {
        for (var i = 0; i < 7 - row; i++) {
          var z = -.300 + ((i + (row * .5)) * .086);
          var w = .206 * (z > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(z / .40, 2.3)), .72) : 1 - (.42 * Math.Pow(-z / .40, 2.6)));
          m.Add(Layer([.. Circle(.036, 7)], .007, (i + row) % 2 == 0 ? Gold : Tint.Light, .002, back: true).Tip(row == 0 ? 10 : 2).Turn(s * (90 - (z > .1 ? (z - .1) * 160 : 0))).Move(s * (w - (row == 0 ? .012 : .002)), row == 0 ? .038 : .094, z));
        }
      }
    }
    m.Add(Floor(.146, .104, .056, 1.40).Move(0, .166, -.060), Floor(.106, .074, .046, 1.44).Move(0, .316, -.060), Lathe(8, Brick, .003, (.076, .418), (.078, .438, Walnut)).Smooth(false).Move(0, 0, -.060));
    for (var i = 0; i < 8; i++) m.Add(Block(.0085, .030, .0085, Gold, 0).Move(0, .450, .0700).Turn((i + .5) * 45).Move(0, 0, -.060));
    m.Add(Torus(.0700, .0050, Gold, 8, 4).Move(0, .466, -.060), Mate(Mirrored(_steer), _steer, .80).Move(0, .384, -.060));
    foreach (var s in _sides) m.Add(Lantern(.034).Move(s * .196, .286, .000), Lantern(.028, Cream).Move(s * .146, .400, -.018), Tube((s * .196, .290, .000), (s * .184, .286, -.020), .004, Walnut, 4));
    m.Add(Mast(.50, .022).Move(0, .16, -.316), Junk(.42, .280, .070, Tint, Tint.Light, Walnut).Move(0, .372, -.292), Pennant(.18, .09).Move(.006, .676, -.316));
    m.Add(Mast(.26, .014).Move(0, .18, .170), Junk(.22, .150, .036, Cream, Cream.Light, Walnut).Move(0, .270, .182), Pennant(.12, .06).Move(.006, .444, .170));
    return m;
  }

  private static Mesh Dinghy() {
    // Dinner had to be postponed.
    var m = Lathe(16, Iron, .004, (.050, -.050, Iron.Shade), (.110, -.026, Iron), (.158, .022), (.178, .062, Iron.Light), (.176, .072), (.166, .068, Ink), (.140, .024, Ink), (0, -.004));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .170, .058, -.030), (s * .212, .072, -.024), (s * .212, .072, .024), (s * .170, .058, .030)), [.0085], Walnut, 6));
    m.Add(Lathe(14, Tint, 0, (.166, .050, Tint), (.183, .054, Tint), (.184, .064, Tint.Light), (.1770, .0725), (.1700, .0690)).Open().Smooth(false));
    m.Add(Somebody().Add(Mask(3, false)).Move(-_center).Tip(4).Scale(.94).Move(0, .158, .000));
    foreach (var s in _sides) {
      V3 hand = (s * .180, .148, .088);
      m.Add(Tube(Curve(2, (s * .080, .086, .060), (s * .140, .110, .092), hand), [.024, .024, .023, .022, .021], Tint, 7), Cuff((s * .140, .110, .092), hand, .70, .0270, Cream, .014), Ball(.023, SkinFair, 8, 6).Move(hand));
      // The left one is for soup, the right one for turning things over.
      m.Add(Mesh.Of(Tube((0, .080, 0), (0, -.180, 0), .0080, Birch, 6), s > 0 ? Ball(.030, Iron.Light, 9, 6).Scale(1, 1.15, .50).Move(0, -.200, 0) : Plate([(-.014, .010), (.014, .010), (.030, -.030), (.030, -.066), (-.030, -.066), (-.030, -.030)], .010, Iron.Light, .003).Move(0, -.168, 0)).Aim((-s * .66, .70, -.10)).Move(hand));
    }
    return m;
  }

  private static Mesh Pirate() {
    // When the lanterns burn green, it's too late to blow them out.
    var m = Units.Boat(.60, .124, .100, Ink, Tint, .06, .12);
    m.Add(Serpent(Curve(3, (0, .070, .196), (0, .150, .264), (0, .236, .266), (0, .280, .306)), t => .058 - (t * .014), Ink, Ink.Light, Tint, 2), Dragon(Ink.Light, 24, Tint).Scale(.74).Tip(12).Move(0, .270, .300));
    m.Add(Serpent(Curve(4, (0, .110, -.240), (0, .210, -.320), (0, .320, -.320), (0, .370, -.260)), t => .038 * (1 - (t * .85)), Ink, Ink.Light, Tint, 3));
    m.Add(Mast(.58, .017).Move(0, .09, -.110), Junk(.37, .330, .070, Ink, Ink.Light, Walnut).Move(0, .282, -.098), Pennant(.17, .085).Move(.006, .682, -.110));
    // An eye that has seen every harbor from the outside.
    var eye = Mesh.Of(Plate([(-.092, .000), (-.050, .034), (0, .046), (.050, .034), (.092, .000), (.050, -.034), (0, -.046), (-.050, -.034)], .012, Tint, .004), Plate(Circle(.032, 10), .016, Ink, 0), Plate([(-.007, 0), (0, .030), (.007, 0), (0, -.030)], .020, Tint.Light, 0));
    for (var i = -2; i <= 2; i++) eye.Add(Hull(Tint, 0, (-.007, .045, 0), (.007, .045, 0), (0, .045, .006), (0, .078 - (Math.Abs(i) * .004), 0)).Roll(i * -24));
    m.Add(eye.Move(0, .212, .001).OnSail(.37, .330, .070, .80).Move(0, .282, -.098));
    foreach (var s in _sides) m.Add(Tube(Curve(2, (s * .104, .110, .060), (s * .142, .230, .066), (s * .176, .262, .070)), [.0100, .0090, .0085, .0075, .0065], Walnut, 5), Lantern(.036, Ink.Light, GlowSpirit).Move(s * .176, .262, .070));
    V3 right = (-.170, .196, .108);
    var captain = Mesh.Of(Lathe(12, Ink, .006, (.110, 0, Ink), (.104, .130, Tint), (.106, .154, Ink), (.104, .250), (.080, .316), (.048, .346)), Arms(right, Mirrored(right) with { Y = .180 }, .033, Ink, .092, .286), Dao(.25).Tip(-6).Roll(24).Move(right));
    return m.Add(captain.Add(Veiled().Tip(-10).Move(0, .340, 0)).Scale(.60).Move(0, .094, .090));
  }

  // At home ------------------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Loud ones, on a string.</summary>
  private static Mesh Crackers(int n) {
    var m = Tube((0, 0, 0), (0, -.010 - (n * .019), 0), .0024, Walnut, 3);
    for (var i = 0; i < n; i++) m.Add(Mesh.Of(Spun(5, i % 2 == 0 ? Tint : Tint.Light, (.0068, 0), (.0068, .020, Gold), (0, .021)).Smooth(false)).Tip(62).Turn(i * 97).Move(0, -.014 - (i * .019), 0));
    return m;
  }

  public override Mesh Hall() {
    // Whoever wants to come in has to go through the lion. He has been fed. Probably.
    var m = Mesh.Of(Lathe(8, Granite, .006, (.224, 0), (.216, .018)).Smooth(false), Lathe(8, Granite.Light, .005, (.196, .018), (.190, .034)).Smooth(false));
    m.Add(Floor(.142, .134, .058, 1.40, false).Lift(.034), Floor(.106, .082, .050, 1.46).Lift(.214), Floor(.074, .064, .070, 1.62).Lift(.338), Lathe(7, Gold, 0, (.026, .464), (.012, .484), (.024, .498), (.008, .516), (.015, .530), (0, .572)).Smooth(false));
    for (var i = 0; i < 8; i++) {
      var (sin, cos) = Math.SinCos((i + .5) * Math.PI / 4);
      if (i is 0 or 1 or 7 or 2) m.Add((i is 0 or 1 ? Crackers(6) : Lantern(.022)).Move(sin * .200, .176, cos * .200), (i is 0 or 1 ? Lantern(.018) : Crackers(3)).Move(sin * .150, .306, cos * .150));
    }
    var gate = Mask(0, false, plain: true, empty: true).Move(-_center).Tip(34).Scale(.62);
    gate.Add(Twin(Mud.Shade, 0, (.062, -.112, .064), (.058, -.010, .070), (.062, -.112, .020), (.058, -.010, .020)), Twin(GlowWindow, 0, (.048, -.106, .068), (.044, -.020, .074), (.048, -.106, .030), (.044, -.020, .030)), Twin(Tint, .004, (.076, -.116, .040), (.076, -.104, .040), (.060, -.116, .112), (.060, -.106, .114), (.030, -.116, .128), (.030, -.106, .130)), Tube([(-.076, -.104, .040), (-.060, -.104, .114), (-.030, -.104, .130), (.030, -.104, .130), (.060, -.104, .114), (.076, -.104, .040)], [.0060], Gold, 5));
    foreach (var s in _sides) gate.Add(Tuft(.030, .040, Cream).Tip(170).Move(s * .072, -.022, .068), Tuft(.028, .036, Cream.Light).Tip(170).Move(s * .076, -.056, .060));
    m.Add(gate.Move(0, .150, .118).Turn(45));
    foreach (var a in (double[])[0, 90]) m.Add(Lathe(10, Brick, .002, (.032, 0), (.032, .008)).Tip(90).Move(0, .098, .1290).Turn(a), Lathe(10, GlowWindow, 0, (.024, 0), (.024, .011)).Tip(90).Move(0, .098, .1290).Turn(a), Block(.0050, .046, .014, Brick, 0).Move(0, .098, .1335).Turn(a), Block(.046, .0050, .014, Brick, 0).Move(0, .098, .1335).Turn(a));
    return m;
  }

  public override Mesh House() {
    // Rent: low. View: rosy. Smoking: at your own risk.
    var m = Mesh.Of(Lathe(8, Granite, .004, (.112, 0), (.106, .014)).Smooth(false), Lathe(12, Tint, .003, (.052, .014, Gold), (.056, .030, Gold), (.054, .036, Tint), (.090, .058), (.106, .096), (.108, .126), (.094, .166), (.058, .190, Gold), (.056, .199, Tint), (.030, .212, Gold), (0, .216)).Smooth(false));
    for (var i = 0; i < 12; i++) if (i is not (0 or 3)) m.Add(Tube([(0, .037, .056), (0, .0585, .0915), (0, .096, .1075), (0, .126, .1095), (0, .1665, .0955), (0, .190, .060)], [.0044], Cream, 4).Scale(1, 1, .972).Turn(i * 30));
    m.Add(Cities.Arch(.040, .068, Brick.Shade, Gold).Tip(4).Move(0, .046, .1010), Lathe(10, Gold, .002, (.026, 0), (.026, .010)).Tip(90).Turn(90).Move(.100, .114, 0), Lathe(10, GlowWindow, 0, (.018, 0), (.018, .013)).Tip(90).Turn(90).Move(.100, .114, 0));
    m.Add(Torus(.018, .0055, Gold, 8, 5).Tip(90).Move(0, .226, 0), Twin(Granite, .003, (.030, .014, .118), (.030, .030, .096), (.030, .014, .080), (.030, .030, .080)));
    foreach (var a in (double[])[60, 180, 300]) m.Add(Tuft(.016, .034, Gold).Roll(180).Move(0, .046, .062).Turn(a));
    return m;
  }
}
