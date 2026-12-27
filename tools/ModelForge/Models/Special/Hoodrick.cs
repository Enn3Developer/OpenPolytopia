using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Bestiary;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Special.Props;

namespace ModelForge.Models.Special;

/// <summary>
/// They take from the rich. The poor have already been seen to. Everybody in these woods wears a mask: some were born with one, and the others have
/// had one made. Hoods in the color of the player, tails with rings, and nothing on them that they have paid for.
/// </summary>
public sealed class Hoodrick() : Edition("hoodrick") {
  private static readonly V3 _neck = (0, .384, 0);

  public override Mesh Head() => Raccoon().Add(Hood(), Plume().Tip(-22).Turn(8).Roll(-30).Move(.116, .214, -.020));

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), _neck);
    yield return new Figure("archer", Archer(), _neck) { Look = (4, -14, 0) };
    yield return new Figure("defender", Defender(), _neck);
    yield return new Figure("swordsman", Swordsman());
    yield return new Figure("mind_bender", Friar());
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Dagger_());
    yield return new Figure("giant", Giant());
    yield return new Figure("rider", Rider(), (0, .504, -.040), .88);
    yield return new Figure("knight", Knight(), (0, .528, -.055), .88);
    yield return new Figure("catapult", Catapult());
    yield return new Figure("raft", Raft(), (-.050, .278, .100), .74);
    yield return new Figure("scout", Scout(), (0, .290, -.010), .62);
    yield return new Figure("rammer", Rammer(), (0, .330, .056), .64);
    yield return new Figure("bomber", Bomber(), (.092, .352, -.052), .66);
    yield return new Figure("juggernaut", Juggernaut(), (0, .652, -.190), .80);
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer(), (0, .356, 0));
  }

  // Faces ----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>White, with something black in it, for eyes that look out of a mask.</summary>
  private static Mesh Peepers(double spread, double up, double r = R, double k = 1) {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Pin(Drop(.0225 * k, Snow, 11, 3, .50, back: true).Scale(1, 1.28, 1), s * spread, up, r - .004), Pin(Drop(.0155 * k, Ink, 9, 2, .50, back: true).Scale(1, 1.36, 1), s * (spread - 1), up - .5, r + (.0040 * k)), Pin(Drop(.0055 * k, Snow.Edge, 6, 1, .5, back: true), (s * (spread - 1)) + 3, up + 5.5, r + (.0095 * k)));
    return m;
  }

  /// <summary>Born with it. What is under the hood isn't there, unless there is none.</summary>
  private static Mesh Raccoon(bool bare = false, bool fine = true) {
    var m = Ball(R, Stone, fine ? 22 : 18, fine ? 14 : 12).Move(_center);
    double X(V3 p) => Math.Abs(p.X);
    double Y(V3 p) => p.Y - _center.Y;
    m.Stencil(p => p.Z < .01 ? -1 : Oval(X(p) - .052, Y(p) - .060, .052, .026, -16), _ => Snow);
    m.Stencil(p => p.Z < .01 ? -1 : Oval(X(p) - .080, Y(p) + .052, .054, .034, 24), _ => Snow);
    m.Stencil(p => p.Z < .02 ? -1 : Oval(X(p) - .058, Y(p) - .008, .060, .038, -20), _ => Ink);
    m.Stencil(p => p.Z < .02 || Y(p) < -.02 || Y(p) > .108 ? -1 : .011 + (Math.Max(0, Y(p)) * .08) - X(p), _ => Ink.Light);
    if (!bare) m.Polys.RemoveAll(p => p.V.All(v => v.Z < .012 - ((v.Y - .152) * .404)));
    // The muzzle, with a nose that has already found out what is for dinner, and half a smile about it.
    m.Add(Pin(Hull(Snow, .008, (-.048, .016, -.02), (.048, .016, -.02), (-.044, -.036, -.02), (.044, -.036, -.02), (-.026, .014, .040), (.026, .014, .040), (-.026, -.024, .034), (.026, -.024, .034), (0, -.034, .02)), 0, -13, R));
    m.Add(Pin(Hull(Ink, .005, (-.020, .012, 0), (.020, .012, 0), (-.017, .010, .016), (.017, .010, .016), (0, -.012, .012), (0, -.012, 0)), 0, -9, R + .036), Peepers(25, 4), Tube([(-.016, .066, .170), (.004, .060, .171), (.027, .070, .163)], [.0024], Ink, 4));
    foreach (var s in _sides) {
      m.Add(Lathe(10, Stone, .005, (.044, 0), (.050, .012), (.046, .026)).Smooth(false).Tip(90).Scale(1, 1.10, 1).Add(Lathe(10, Snow, 0, (.031, .020), (.029, .031)).Smooth(false).Tip(90).Scale(1, 1.10, 1)).Roll(s * -32).Tip(-12).Move(s * .102, bare ? .226 : .236, bare ? -.022 : -.006));
      if (fine) foreach (var (e, k) in ((double, double)[])[(-24, 1), (-12, .72)]) m.Add(Pin(Hull(Snow, 0, (-.010, .016, 0), (.010, .016, 0), (0, -.016, 0), (s * .028 * k, -.012, .004), (0, .002, .012)), s * 54, e, R - .003));
    }
    return m;
  }

  /// <summary>Nobody has ever been recognized in one of these. The tail on the other side may be a hint.</summary>
  private static Mesh Hood(Paint? cloth = null) {
    var c = cloth ?? Tint;
    // Everything behind the rim, which runs from the top of the head to under the chin.
    var shell = Lathe(16, c, [.. Enumerable.Range(0, 7).Select(i => { var e = (-24 + (i * 19)) * Math.PI / 180; return new Ring(i == 6 ? 0 : (R + .016) * Math.Cos(e), (R + .016) * Math.Sin(e)); })]).Open();
    shell.Add(Lathe(16, c, (0, R + .016), ((R + .016) * Math.Cos(71 * Math.PI / 180), (R + .016) * Math.Sin(71 * Math.PI / 180))).Flip().Outward());
    shell.Lined(p => p * ((R - .004) / (R + .016)), p => p.Light);
    return Mesh.Of(shell.Tip(-111).Move(_center), Tube(Curve(3, (0, .176, -.052), (0, .232, -.112), (0, .238, -.176), (0, .184, -.224)), [.108, .100, .090, .078, .064, .051, .039, .027, .014, .001], c, 12), Torus(.1345, .0140, c.Light, 20, 6).Tip(68).Move(_center).Move(0, .032, .048));
  }

  /// <summary>The last thing that the pheasant has given to the poor.</summary>
  private static Mesh Plume(double l = .215) => Mesh.Of(Plate([(0, 0), (.020, l * .24), (.030, l * .58), (.018, l * .86), (0, l), (-.016, l * .84), (-.022, l * .56), (-.014, l * .24)], .010, Cream, .003), Plate([(-.0035, -.01), (.0035, -.01), (.002, l * .92), (-.002, l * .92)], .0145, Walnut, 0),
    Plate([(-.0232, l * .60), (.0312, l * .60), (.0260, l * .74), (-.0212, l * .74)], .0125, Walnut, 0), Plate([(-.0180, l * .835), (.0200, l * .855), (0, l * 1.012)], .0125, Tint.Shade, 0));

  /// <summary>A mask with a face behind it, for everybody else.</summary>
  private static Func<V3, double> Domino(double wide, double tall, double up) => p => p.Z < .0 ? -1 : Math.Max(Oval(Math.Abs(p.X) - (wide * .46), p.Y - _center.Y - up, wide * .60, tall, 16), .014 - Math.Max(Math.Abs(p.X) - .04, Math.Abs(p.Y - _center.Y - up)));

  /// <summary>Doesn't talk much. Has never had to ask twice.</summary>
  private static Mesh Badger() {
    var m = Ball(R, Snow, 20, 13).Move(_center);
    double X(V3 p) => Math.Abs(p.X);
    double Y(V3 p) => p.Y - _center.Y;
    m.Stencil(p => -.030 - p.Z + (X(p) * .24), _ => Stone);
    m.Stencil(p => p.Z < -.075 ? -1 : .024 + (Math.Max(0, Y(p) + .02) * .10) - Math.Abs(X(p) - .044 - ((Y(p) + .04) * .20)), _ => Ink);
    m.Add(Pin(Hull(Snow, .010, (-.052, .030, -.02), (.052, .030, -.02), (-.050, -.036, -.02), (.050, -.036, -.02), (-.028, .014, .054), (.028, .014, .054), (-.028, -.024, .046), (.028, -.024, .046), (0, -.034, .02)), 0, -11, R), Pin(Hull(Ink, .006, (-.024, .014, 0), (.024, .014, 0), (-.020, .012, .019), (.020, .012, .019), (0, -.014, .014), (0, -.014, 0)), 0, -7, R + .049), Peepers(22, 6, R, .94), Tube([(-.022, .064, .178), (0, .058, .182), (.022, .064, .178)], [.0026], Ink, 4));
    foreach (var s in _sides) m.Add(Lathe(9, Ink, .004, (.034, 0), (.038, .010), (.034, .022)).Smooth(false).Tip(90).Add(Lathe(9, Snow, 0, (.022, .016), (.021, .0265)).Smooth(false).Tip(90)).Roll(s * -44).Tip(-8).Move(s * .118, .196, -.020), Pin(Hull(Ink, .002, (-.026, -.004, 0), (.026, -.008, 0), (-.024, .010, .002), (.024, .004, .002), (0, .002, .014)).Roll(s * -14), s * 20, 25, R - .002));
    return m;
  }

  /// <summary>His hair has been like this since the vow. So has everybody else's who sat next to him.</summary>
  private static Mesh Hedgehog() {
    var m = Ball(R * .97, Birch, 18, 12).Move(_center);
    m.Add(Pin(Lathe(9, Birch.Light, 0, (.056, -.016), (.044, .022), (.022, .054), (.010, .060)).Smooth(false).Tip(90), 0, -9, R * .93), Pin(Ball(.0175, Ink, 9, 6), 0, -9, R + .054), Eyes(24, 4), Cheeks(42, -15));
    m.Add(Tube([(-.022, .060, .150), (0, .052, .156), (.022, .060, .150)], [.0026], Walnut, 4));
    var golden = Math.PI * (3 - Math.Sqrt(5));
    const int all = 120;
    for (var i = 0; i < all; i++) {
      double y = 1 - ((i + .5) * 2 / all), r = Math.Sqrt(1 - (y * y));
      var n = new V3(r * Math.Cos(golden * i), y, r * Math.Sin(golden * i));
      // A face in front, a tonsure on top, a collar below.
      if (n.Z > .34 - (Math.Max(0, n.Y) * .10) || n.Dot(new V3(0, .985, .10)) > .88 || y < -.50) continue;
      var way = (n + new V3(0, .10, -.55)).Unit;
      m.Add(Hull(i % 3 == 0 ? Oak : i % 3 == 1 ? Walnut : Mud, 0, (-.017, 0, -.011), (.017, 0, -.011), (0, 0, .018), (0, .064, 0)).Aim(way).Move(_center + (n * (R * .955))));
    }
    foreach (var s in _sides) m.Add(Pin(Mesh.Of(Ball(.0235, Birch, 9, 6).Scale(1, 1.1, .5), Drop(.0145, Clay.Light, 8, 1, .3).Scale(1, 1.1, 1).Move(0, -.002, .0085)), s * 58, 32, R + .010));
    return m;
  }

  // What they wear -------------------------------------------------------------------------------------------------------------------------

  private static Mesh Paw(V3 at, Paint paint, double r = .031) {
    var m = Ball(r, paint, 9, 6).Move(at);
    for (var i = -1; i <= 1; i++) m.Add(Ball(r * .44, paint.Light, 6, 4).Move(at + new V3(i * r * .64, -r * .05, r * .74)));
    return m;
  }

  private static Mesh Foot(Paint paint) {
    var m = Twin(paint, .007, (.026, 0, -.040), (.034, 0, .036), (.022, .036, -.034), (.027, .028, .026));
    for (var i = -1; i <= 1; i++) m.Add(Ball(.0125, paint.Light, 6, 4).Move(i * .0215, .012, .038 - (Math.Abs(i) * .004)));
    return m;
  }

  /// <summary>Evidence.</summary>
  private static Mesh Tail(V3 root, double k = 1, double side = 1, Paint? fur = null, Paint? ring = null) {
    V3 By(double x, double y, double z) => root + (new V3(x * side, y, z) * k);
    var m = Tube(Curve(3, root, By(.012, -.040, -.058), By(.084, -.050, -.108), By(.140, .020, -.116), By(.146, .096, -.098)), [.018 * k, .023 * k, .028 * k, .033 * k, .037 * k, .040 * k, .042 * k, .043 * k, .043 * k, .042 * k, .038 * k, .027 * k, .002], fur ?? Stone, 8);
    return m.Smooth(false).Banded(8, fur ?? Stone, fur ?? Stone, ring ?? Ink, fur ?? Stone, fur ?? Stone, ring ?? Ink, fur ?? Stone, fur ?? Stone, ring ?? Ink, fur ?? Stone, ring ?? Ink, ring ?? Ink);
  }

  /// <summary>A leather jerkin, a skirt that has been through brambles, a belt, and a cowl over the shoulders. The neck is at .384.</summary>
  private static Mesh Body(double wide = 1, bool cowl = true, bool tail = true, Paint? feet = null, Paint? leg = null) {
    var m = Mesh.Of(Spun(14, Mud, (.100, .112), (.101, .192, Walnut.Edge), (.110, .197, Walnut), (.110, .217, Walnut.Edge), (.106, .222, Mud), (.117, .300, Mud.Light), (.088, .364), (.052, .388)), Dagged(.138, .102, .106, .200, 9, Tint, belted: true), Block(.036, .034, .014, Brass, .004).Move(0, .208, .109), Block(.019, .017, .018, Walnut, 0).Move(0, .208, .109));
    // Laces, in a color that shows whose jerkin it is now.
    foreach (var y in (double[])[.242, .266]) m.Add(Block(.034, .0055, .004, Tint.Light, 0).Roll(24).Move(0, y, .112), Block(.034, .0055, .004, Tint.Light, 0).Roll(-24).Move(0, y, .1125));
    if (cowl) m.Add(Dagged(.148, .314, .058, .392, 8, Tint.Shade, .019, .30));
    foreach (var s in _sides) m.Add(Lathe(7, leg ?? Walnut, 0, (.036, .062), (.044, .124)).Smooth(false).Move(s * .055, 0, .004), Foot(feet ?? Ink).Turn(s * 10).Move(s * .057, .042, .024));
    m.Scale(wide, 1, wide);
    return tail ? m.Add(Tail((0, .130, -.100 * wide))) : m;
  }

  /// <summary>The sleeve of an honest shirt, a cuff, and a black glove that grows there.</summary>
  private static Mesh Arm(V3 shoulder, V3 hand, double r = .034, Paint? sleeve = null, Paint? paw = null) {
    var bend = V3.Lerp(shoulder, hand, .5) + new V3(Math.Sign(shoulder.X) * .022, .004, -.012);
    return Mesh.Of(Tube([shoulder, bend, V3.Lerp(bend, hand, .84)], [r * 1.12, r, r * .90], sleeve ?? Birch.Light, 8), Cuff(bend, hand, .58, r * 1.18, Walnut, .024, 8), Paw(hand, paw ?? Ink, r * .94));
  }

  // The loot -------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Coin(double r = .015) => Lathe(8, Gold, 0, (r, 0, Gold.Shade), (r, r * .36, Gold.Light)).Smooth(false);

  private static Mesh Coins(double y, params (double X, double Z)[] at) {
    var m = new Mesh();
    foreach (var (x, z) in at) m.Add(Coin().Turn(x * 900).Move(x, y, z));
    return m;
  }

  private static Mesh Heap(double r, double h, int seed) {
    var (m, dice) = (Rock(r, h, r * .9, 12, seed, Gold.Shade, 0, .1, 0), new Dice(seed));
    for (var i = 0; i < 6; i++) { var (sin, cos) = Math.SinCos(i * 1.05); m.Add(Coin(r * .30).Tip(dice.Jitter(40)).Roll(dice.Jitter(40)).Move(sin * r * .62, h * (.52 + dice.Range(0, .3)), cos * r * .56)); }
    return m;
  }

  /// <summary>Standing on the ground, tied with a string of a color that somebody will recognize.</summary>
  private static Mesh Sack(double r, double h, Paint? cloth = null, Paint? rope = null) {
    var c = cloth ?? Sand;
    return Mesh.Of(Lathe(9, c, 0, (r * .72, 0), (r, h * .20), (r * .98, h * .46), (r * .66, h * .70), (r * .30, h * .80)).Smooth(false).Whittle(r * .05, 3), Lathe(8, rope ?? Tint, 0, (r * .14, h * .75), (r * .39, h * .80), (r * .14, h * .83)).Open().Smooth(false), Lathe(9, c.Light, 0, (r * .26, h * .81), (r * .52, h), (r * .44, h * .98), (0, h * .90)).Smooth(false).Whittle(r * .06, 5));
  }

  /// <summary>Hangs from a belt, and was on another one this morning.</summary>
  private static Mesh Purse(double k = 1, Paint? cloth = null) => Sack(.026, .060, cloth ?? Mud, Tint).Move(0, -.049, 0).Scale(k);

  private static Mesh Blaze(double h) => Hull(GlowFire, 0, (-h * .27, h * .24, 0), (h * .27, h * .24, 0), (0, h * .24, h * .27), (0, h * .24, -h * .27), (0, 0, 0), (h * .05, h, 0));
  private static Mesh Candle(double h = .050, double r = .0085) => Mesh.Of(Lathe(7, Cream.Light, 0, (r, 0), (r * .94, h)), Blaze(.028).Lift(h + .001));
  private static Mesh Candlestick(double h = .050) => Mesh.Of(Lathe(9, Brass, 0, (.027, 0), (.027, .006, Brass.Light), (.009, .014, Brass), (.008, .028), (.015, .034), (.013, .044)), Candle(h).Lift(.040));

  private static Mesh Mug() => Mesh.Of(Spun(9, Oak, (.021, 0), (.023, .009, Iron), (.0235, .015, Oak.Light), (.022, .034, Iron), (.0225, .040, Cream.Light), (.0250, .047), (.0160, .056), (0, .057)), Torus(.0130, .0038, Iron, 8, 4).Tip(90).Move(.027, .025, 0));

  private static Mesh Chest(double k = 1) => Mesh.Of(Box(.150, .072, .096, Oak, .005), Block(.158, .012, .104, Iron, .002).Lift(.067), Block(.016, .074, .102, Iron, 0).Move(-.048, .0364, 0), Block(.016, .074, .102, Iron, 0).Move(.048, .0364, 0), Heap(.062, .040, 7).Scale(1.05, 1, .72).Lift(.066),
    Mesh.Of(Hull(Oak.Light, .005, (-.075, 0, 0), (.075, 0, 0), (-.075, 0, .096), (.075, 0, .096), (-.075, .026, .010), (.075, .026, .010), (-.075, .026, .086), (.075, .026, .086)), Block(.016, .032, .100, Iron, 0).Move(-.048, .014, .048), Block(.016, .032, .100, Iron, 0).Move(.048, .014, .048)).Tip(-104).Move(0, .074, -.048), Block(.022, .026, .010, Brass, .002).Move(0, .056, .052)).Scale(k);

  /// <summary>On its way out of somebody's kitchen.</summary>
  private static Mesh Sausages(double k, params V3[] line) {
    var m = Tube(line, [.0045 * k], Cream.Shade, 5);
    for (var i = 0; i + 1 < line.Length; i++) {
      V3 a = V3.Lerp(line[i], line[i + 1], .04), b = V3.Lerp(line[i], line[i + 1], .96);
      m.Add(Tube([a, V3.Lerp(a, b, .14), V3.Lerp(a, b, .34), V3.Lerp(a, b, .66), V3.Lerp(a, b, .86), b], [.006 * k, .0155 * k, .0205 * k, .0205 * k, .0155 * k, .006 * k], i % 2 == 0 ? Brick : Terracotta, 7));
    }
    return m;
  }

  /// <summary>For carving. Nobody has said what. The grip is at the origin, the edge towards -X.</summary>
  private static Mesh Knife() => Mesh.Of(Plate([(.016, .036), (-.034, .036), (-.044, .070), (-.046, .170), (-.030, .252), (.002, .306), (.016, .312)], .016, Steel, .005), Plate([(.009, .040), (.0170, .040), (.0170, .300), (.009, .300)], .0195, Iron, 0), Lathe(7, Walnut, .002, (.0150, -.056, Brass), (.0165, -.048, Walnut), (.0140, .000), (.0165, .024, Brass), (.0180, .040)), Block(.030, .010, .034, Brass, .002).Lift(.036));

  /// <summary>Of a pot, facing +Z. It's still warm.</summary>
  private static Mesh Lid(double r) => Spun(16, Iron, (r * .98, 0), (r, .004, Steel), (r, .012, Steel.Light), (r * .90, .018, Tint), (r * .62, .036, Steel.Light), (r * .54, .040, Tint), (r * .22, .050, Brass), (.013, .054), (.012, .064), (.027, .072, Brass.Light), (.025, .084), (0, .090)).Tip(90);

  /// <summary>Two prongs, for whoever is well done.</summary>
  private static Mesh Fork(double k = 1) {
    var m = Mesh.Of(Lathe(7, Walnut, .002, (.0130, -.046), (.0150, -.030), (.0120, .020, Brass), (.0150, .030)), Tube((0, .020, 0), (0, .094, 0), .0068, Steel, 6));
    foreach (var s in _sides) m.Add(Tube(Curve(2, (0, .086, 0), (s * .021, .104, .002), (s * .021, .150, .004), (s * .017, .206, .002)), [.0068, .0070, .0070, .0066, .0058, .0044, .0010], Steel, 5));
    return m.Scale(k);
  }

  /// <summary>Golden brown. The paper frills are for people who eat with their fingers and don't want to be seen doing it.</summary>
  private static Mesh Roast(double k = 1) {
    Paint skin = Brass;
    var m = Mesh.Of(Ball(.050, skin, 11, 8).Scale(.94, 1.12, .92), Ball(.037, skin.Light, 9, 6).Scale(1.14, 1, .72).Move(0, -.014, .026));
    foreach (var s in _sides) m.Add(Tube([(s * .014, .012, .018), (s * .042, .032, .030), (s * .060, .064, .030), (s * .066, .084, .028)], [.022, .0265, .0150, .0080], skin.Light, 8), Lathe(6, Cream.Light, 0, (.007, 0), (.0150, .022), (0, .018)).Smooth(false).Aim((s * .26, 1, -.10)).Move(s * .066, .080, .028), Hull(skin.Shade, .004, (s * .034, .002, .010), (s * .062, -.022, .012), (s * .050, -.050, .016), (s * .038, -.026, .032), (s * .034, -.030, -.006)));
    return m.Scale(k);
  }

  /// <summary>Sixteen staves, three hoops, and until recently apples: <paramref name="low"/> is where it begins.</summary>
  private static Mesh Cask(double low = .042) {
    const int staves = 16;
    var m = Lathe(staves, Oak, 0, (.122, .042), (.150, .120), (.158, .180), (.150, .250), (.138, .292, Oak.Edge), (.126, .294, Ink), (.120, .240, Ink), (0, .240, Ink)).Smooth(false).Repaint((c, n, p) => p.Ramp == Oak.Ramp && Math.Abs(n.Y) < .6 && (int)Math.Floor((Math.Atan2(c.X, c.Z) / Math.Tau * staves) + staves) % 2 == 0 ? Oak.Light : p);
    foreach (var (r, y) in ((double, double)[])[(.1375, .078), (.1605, .176), (.1500, .262)]) m.Add(Lathe(staves, Iron, 0, (r - .010, y - .013), (r, y - .011), (r, y + .011), (r - .010, y + .013)).Open().Smooth(false));
    return m.Lift(low - .042);
  }

  /// <summary>Belongs on top of a barrel, and in a way it still is.</summary>
  private static Mesh Cover() {
    var lid = Lathe(16, Tint, .004, (.140, 0, Iron), (.146, .004, Iron), (.146, .026, Tint), (.134, .030, Tint), (0, .030)).Smooth(false);
    for (var i = -1; i <= 1; i++) lid.Add(Block(.004, .003, .262 - (i * i * .034), Tint.Shade, 0).Move(i * .070, .0305, 0));
    return lid.Add(Plate(Star(5, .044, .019), .008, Cream, .002).Tip(-90).Lift(.033));
  }

  // On foot --------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Warrior() {
    // The soup was good. The lid was better.
    V3 right = (-.192, .236, .104), left = (.166, .230, .114);
    return Mesh.Of(Stand(), Body(), Arm((-.104, .326, 0), right), Arm((.104, .326, 0), left), Knife().Tip(-5).Roll(14).Move(right), Lid(.108).Turn(17).Move(left + new V3(.018, .002, .030)), Purse().Move(-.074, .204, .088), Coins(.042, (-.086, .148), (.006, .176), (-.036, .124)));
  }

  /// <summary>One of a pair. The other one is still looking for it.</summary>
  private static Mesh Boot() {
    var m = Mesh.Of(Lathe(8, Mud, .003, (.034, 0), (.036, .040), (.040, .120), (.044, .160, Tint), (.049, .164), (.049, .192, Ink), (.040, .188), (0, .180)).Smooth(false), Hull(Mud, .007, (-.028, .004, -.020), (.028, .004, -.020), (-.024, .004, .096), (.024, .004, .096), (-.026, .044, .020), (.026, .044, .020), (-.018, .028, .090), (.018, .028, .090), (-.026, .050, -.016), (.026, .050, -.016)), Hull(Walnut, .002, (-.032, -.008, -.034), (.032, -.008, -.034), (-.028, -.008, .102), (.028, -.008, .102), (-.032, .006, -.034), (.032, .006, -.034), (-.028, .006, .102), (.028, .006, .102)));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.014, .010, .250), (.016, .006, .264), (0, -.016, .240)]) m.Add(Peg(.0055, .10, Birch, 0, 5).Move(x, h - .10, z), Plate([(-.017, 0), (.017, 0), (.017, .044), (0, .060), (-.017, .044)], .007, Cream, .002).Turn(35 + (x * 2000)).Move(x, h - .045, z));
    return m;
  }

  private static Mesh Archer() {
    // Hits an apple at two hundred paces. Then he goes and gets the apple. That's what it's about.
    V3 right = (-.152, .216, .106), left = (.198, .276, .124);
    var m = Mesh.Of(Stand(), Body(.96), Arm((-.100, .326, 0), right, .032), Arm((.100, .326, 0), left, .032), Bow(.50).Turn(72).Move(.188, .278, .118), Arrow().Scale(1.10).Tip(62).Turn(-18).Move(-.150, .216, .060));
    V3 way = new(-.273, .469, .840), at = new V3(-.150, .216, .060) + (way * .272);
    m.Add(Lathe(10, Crimson, 0, (.010, -.024), (.022, -.028), (.032, -.010), (.033, .006), (.025, .022), (.010, .026), (0, .020)).Move(at), Tube([at + new V3(0, .018, 0), at + new V3(.004, .040, -.004)], [.0030], Walnut, 4), Hull(Leaf, 0, (.004, .036, -.004), (.018, .048, .004), (.032, .044, .002), (.020, .038, -.010), (.019, .046, -.003)).Move(at));
    // Somebody lives in there, and wants to know what is going on.
    m.Add(Tube([at + new V3(-.020, .008, .018), at + new V3(-.036, .014, .030), at + new V3(-.040, .030, .032)], [.0075, .0075, .0080], Lime, 6), Ball(.0088, Lime, 7, 5).Move(at + new V3(-.040, .034, .033)), Ball(.0026, Ink, 4, 3).Move(at + new V3(-.0440, .037, .0405)), Ball(.0026, Ink, 4, 3).Move(at + new V3(-.0370, .037, .0412)));
    return m.Add(Boot().Turn(150).Roll(-20).Tip(-8).Move(-.022, .180, -.142), Torus(.126, .0085, Walnut, 14, 5).Scale(1, 1, .96).Roll(-36).Move(0, .282, 0));
  }

  private static Mesh Defender() {
    // Dinner had just been served.
    V3 right = (-.200, .238, .078);
    var m = Mesh.Of(Stand(), Body(1.02), Arm((-.108, .326, 0), right, .036), Arm((.108, .326, 0), (.082, .240, .136), .0405));
    (double, double)[] Top(double w, double h, double c) => [(-w + c, -h), (w - c, -h), (w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c), (-w, -h + c)];
    var table = Mesh.Of(Plate(Top(.132, .204, .030), .022, Oak, .006));
    foreach (var x in (double[])[-.100, -.066, .066, .100]) table.Add(Block(.0035, .380, .0240, Walnut, 0).Move(x, 0, 0));
    // A runner, with lace. It has stopped running.
    table.Add(Plate(Top(.058, .206, .001), .0275, Tint, 0));
    foreach (var s in _sides) {
      for (var i = -1; i <= 1; i++) table.Add(Layer([(-.0190, 0), (.0190, 0), (0, s * -.024)], .0155, Cream, 0).Move(i * .038, s * .200, 0));
      table.Add(Block(.118, .010, .0290, Cream, 0).Move(0, s * .150, 0));
    }
    foreach (var (x, y) in ((double, double)[])[(-.106, -.170), (.106, -.170), (-.106, .170), (.106, .170)]) table.Add(Tube((x, y, -.008), (x * 1.06, y * 1.03, -.070), .0145, Walnut, 6, .010));
    table.Add(Spun(14, Cream.Light, (.040, .012), (.064, .020, Tint.Light), (.060, .023, Cream.Light), (.036, .018), (0, .018)).Tip(90).Move(-.006, -.056, 0), Roast(.80).Tip(66).Move(-.006, -.058, .054));
    table.Add(Mug().Tip(90).Roll(-24).Scale(1.35).Move(-.082, .092, .010), Spun(9, Brass, (.030, .010), (.030, .017, Brass.Light), (.010, .026, Brass), (.009, .044), (.018, .050), (.015, .062), (.0110, .062, Cream.Light), (.0100, .108)).Tip(90).Move(.086, .070, 0), Blaze(.046).Move(.086, .064, .112));
    table.Add(Hull(Plum, 0, (-.094, .064, .011), (-.072, .064, .011), (-.094, .064, .014), (-.072, .064, .014), (-.090, -.020, .011), (-.078, -.020, .011), (-.084, -.030, .011), (-.084, -.016, .016)), Block(.009, .074, .003, Steel, 0).Move(.088, -.064, .0125), Ball(.012, Steel, 7, 4).Scale(1, 1.4, .4).Move(.088, -.022, .0135));
    m.Add(table.Turn(12).Tip(-5).Move(.068, .250, .200));
    // A broom, a kitchen knife and some string. The sheriff has the other kind.
    return m.Add(Mesh.Of(Tube((0, -.150, 0), (0, .396, 0), .0120, Birch, 7), Lathe(8, Straw, 0, (.044, -.196, Straw.Shade), (.034, -.140, Tint), (.030, -.128, Straw), (.014, -.092)).Smooth(false).Whittle(.004, 2), Plate([(-.017, 0), (.015, 0), (.015, .130), (-.004, .124), (-.017, .084)], .012, Steel, .003).Lift(.386), Lathe(7, Tint, 0, (.0150, .356), (.0180, .364, Tint), (.0180, .392, Tint), (.0140, .400)).Smooth(false)).Tip(-3).Roll(4).Move(right));
  }

  private static Mesh Swordsman() {
    // Nobody asks the cook where the pans are any more.
    V3 right = (-.182, .240, .128), left = (.176, .226, .112);
    var m = Mesh.Of(Stand(), Body(1.10, cowl: false, tail: false, leg: Stone), Tail((0, .120, -.106), .62, 1, Stone, Stone.Light), Arm((-.120, .318, .010), right, .040, Stone), Arm((.120, .318, .010), left, .040, Stone));
    // One frying pan in front, two lids on the shoulders, and the tablecloth, because one has one's pride.
    m.Add(Mesh.Of(Lathe(14, Iron, .004, (.070, -.010), (.088, .016, Steel), (.080, .018, Iron), (.066, .004), (0, .004)).Tip(90), Tube([(.052, .058, .004), (.086, .096, -.004), (.104, .114, -.024)], [.0115, .0100, .0095], Iron, 6), Drop(.010, Brass, 7, 1).Move(0, 0, .004)).Tip(-6).Move(-.004, .276, .126));
    m.Add(Checked(.092, .368, .184, .070, 6, 5));
    foreach (var s in _sides) m.Add(Lid(.074).Tip(-90).Roll(s * -44).Move(s * .112, .338, .004));
    m.Add(Spun(14, Walnut, (.098, .346), (.106, .352, Brass), (.100, .368, Walnut), (.066, .384)).Open());
    m.Add(Spit().Tip(-6).Roll(15).Move(right));
    var head = Badger();
    head.Add(Mesh.Of(Lathe(16, Iron, .004, (.142, 0, Steel), (.144, .014, Iron), (.138, .082), (.122, .096), (0, .100)), Tube([(0, .066, -.130), (0, .078, -.200), (0, .070, -.262)], [.0135, .0120, .0140], Walnut, 7), Torus(.013, .0040, Iron, 8, 4).Tip(20).Move(0, .066, -.274)).Tip(-20).Move(0, .200, -.022));
    return m.Add(head.Move(-_center).Tip(-12).Move(_center).Move(0, .378, 0));
  }

  /// <summary>A checked tablecloth that hangs from two shoulders: how wide and how high above, and below.</summary>
  private static Mesh Checked(double w0, double y0, double w1, double y1, int nx, int ny) {
    var m = new Mesh();
    V3 P(double u, double v, double off) {
      var w = w0 + ((w1 - w0) * v);
      return new(((u * 2) - 1) * w, y0 + ((y1 - y0) * v), -.112 - (.052 * Math.Sin(v * 2.1)) - (.010 * v) + (Math.Pow((u * 2) - 1, 2) * .046) - off);
    }
    for (var i = 0; i < nx; i++) {
      for (var j = 0; j < ny; j++) {
        double a = (double)i / nx, b = (i + 1.0) / nx, c = (double)j / ny, d = (j + 1.0) / ny;
        var paint = (i + j) % 2 == 0 ? Tint : j == ny - 1 || (i + j) % 4 == 1 ? Cream : Tint.Light;
        m.Polys.Add(new Poly([P(a, c, .010), P(b, c, .010), P(b, d, .010), P(a, d, .010)], paint));
        m.Polys.Add(new Poly([P(a, d, 0), P(b, d, 0), P(b, c, 0), P(a, c, 0)], Tint.Shade));
      }
    }
    void Rim(double u0, double v0, double u1, double v1) => m.Polys.Add(new Poly([P(u0, v0, .010), P(u1, v1, .010), P(u1, v1, 0), P(u0, v0, 0)], Tint.Edge));
    for (var i = 0; i < nx; i++) { Rim((i + 1.0) / nx, 0, (double)i / nx, 0); Rim((double)i / nx, 1, (i + 1.0) / nx, 1); }
    for (var j = 0; j < ny; j++) { Rim(0, (double)j / ny, 0, (j + 1.0) / ny); Rim(1, (j + 1.0) / ny, 1, (double)j / ny); }
    return m;
  }

  /// <summary>As long as himself, and dinner is ready.</summary>
  private static Mesh Spit() => Mesh.Of(Lathe(7, Walnut, .002, (.0150, -.050), (.0165, -.036), (.0145, .026, Brass), (.0190, .036)), Block(.086, .018, .026, Iron, .004).Lift(.046), Tube([(.034, .046, 0), (.052, .064, 0), (.052, .092, 0)], [.0060], Iron, 5), Plate([(-.0135, .050), (.0135, .050), (.0125, .430), (0, .510), (-.0125, .430)], .020, Steel, .005), Roast(1.16).Turn(8).Move(0, .262, .002), Torus(.016, .006, Leaf, 7, 4).Move(0, .330, 0));

  private static Mesh Friar() {
    // He has sworn to live on bread and water. Nobody has asked him about cheese.
    V3 right = (-.196, .262, .090), left = (.186, .272, .112);
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .008, (.150, .040, Tint.Shade), (.154, .060, Tint), (.142, .130), (.146, .200), (.140, .268), (.112, .334), (.070, .380)).Front(Mud, 16, .06, .33), Torus(.1475, .0085, Straw, 14, 5).Scale(1, 1.2, 1).Lift(.216), Dagged(.142, .322, .066, .392, 8, Mud, .010, .28));
    foreach (var (y, l) in ((double, double)[])[(0, .052), (-.004, .078)]) m.Add(Tube([(-.030 + (l * .2), .214, .150), (-.030 + (l * .3), .214 - (l * .6), .158 + y), (-.034 + (l * .3), .214 - l, .156)], [.0055], Straw, 5), Ball(.0085, Straw, 6, 4).Move(-.034 + (l * .3), .212 - l, .156));
    foreach (var (s, hand) in ((int, V3)[])[(-1, right), (1, left)]) {
      V3 shoulder = (s * .104, .324, 0);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .88)], [.038, .044, .060], Tint.Shade, 9), Paw(hand, Birch, .032));
    }
    foreach (var s in _sides) m.Add(Foot(Birch).Turn(s * 12).Move(s * .062, .042, .112));
    m.Add(Mug().Scale(1.30).Turn(30).Move(left + new V3(.004, .018, .012)));
    // Light, for those who are lost. The moths are only there for the light.
    m.Add(Tube([.. Curve(3, (0, -.220, 0), (0, .100, 0), (0, .340, 0), (.006, .420, .030), (.004, .428, .090), (0, .398, .118))], [.0150, .0145, .0140, .0135, .0130, .0125, .0120, .0110, .0100, .0095, .0090, .0085, .0080, .0070, .0060, .0050], Walnut, 7).Move(right));
    var lamp = Mesh.Of(Tube((0, .046, 0), (0, .022, 0), .0030, Iron, 4), Lathe(6, Iron, 0, (.030, .000), (.034, .006), (.010, .026), (0, .028)).Smooth(false), Lathe(6, GlowFire, 0, (.022, -.052), (.026, .000)).Smooth(false), Lathe(6, Iron, 0, (.028, -.062), (.030, -.052), (.022, -.050)).Smooth(false));
    for (var i = 0; i < 6; i++) lamp.Add(Tube((0, -.054, .0285), (0, .002, .0305), .0026, Iron, 4).Turn(i * 60));
    V3 light = right + new V3(0, .350, .118);
    m.Add(lamp.Move(light));
    foreach (var (x, y, z, turn) in ((double, double, double, double)[])[(-.060, .014, .020, 40), (.052, -.060, .034, -50), (-.022, -.092, .036, 10)]) {
      m.Add(Tube(light + new V3(0, -.028, 0), light + new V3(x, y, z), .0020, Birch, 4));
      foreach (var s in _sides) m.Add(Hull(Cream.Light, 0, (0, 0, .004), (s * .024, .014, .010), (s * .028, .004, -.008), (s * .014, -.008, -.016), (0, -.001, -.006), (0, .003, .002)).Turn(turn).Move(light + new V3(x, y, z)));
    }
    // A halo, medium-aged, with a piece missing.
    var cheese = Slab([.. Enumerable.Range(0, 15).Select(i => { var (sin, cos) = Math.SinCos((30 + (i * 300 / 14.0)) * Math.PI / 180); return (sin * .108, cos * .108); }), (0, 0)], .034, Mustard, .006, true).Repaint((_, n, p) => Math.Abs(n.Y) < .5 && p.Step != 3 ? Brass : p);
    foreach (var (x, z, r) in ((double, double, double)[])[(-.050, -.030, .015), (.030, -.062, .012), (-.012, .024, .010), (.066, .010, .013), (-.066, .034, .009), (-.012, -.070, .008)]) cheese.Add(Lathe(7, Brass.Shade, 0, (r, .0335), (r, .0350)).Smooth(false).Move(x, 0, z));
    var head = Hedgehog();
    head.Add(Tube([(0, .230, -.096), (0, .300, -.104), (0, .352, -.060)], [.0060], Birch, 6), cheese.Turn(150).Tip(8).Move(0, .346, -.018));
    return m.Add(head.Move(-_center).Tip(-12).Move(_center).Scale(.94).Move(0, .386, 0));
  }

  private static Mesh Cloak() {
    // Nobody here but us apples.
    var m = Mesh.Of(Stand(), Cask(), Raccoon(bare: true).Tip(4).Move(0, .226, .004));
    foreach (var s in _sides) m.Add(Paw(V3.Zero, Ink, .029).Turn(s * 38).Move(s * .112, .304, .102));
    m.Add(Cover().Tip(-17).Roll(-6).Move(0, .487, -.040));
    m.Add(Sausages(1, (.112, .300, .062), (.158, .276, .070), (.182, .210, .078), (.170, .146, .098), (.144, .098, .128), (.092, .064, .164), (.022, .058, .184)));
    return m.Add(Tail((0, .060, -.140), .62));
  }

  private static Mesh Dagger_() {
    // The apples have made up their minds.
    var m = Mesh.Of(Stand(.20), Mesh.Of(Cask(.094).Scale(.86, .86, .86), Lathe(16, Walnut, 0, (.105, .082), (.105, .086)).Smooth(false), Raccoon(bare: true, fine: false).Scale(.90).Move(0, .244, .004)).Tip(7).Move(0, .018, -.004));
    foreach (var s in _sides) {
      V3 shoulder = (s * .118, .232, .024), hand = s < 0 ? (-.206, .318, .092) : (.200, .212, .132);
      m.Add(Arm(shoulder, hand, .030, Stone), Fork(1.04).Tip(s < 0 ? 4 : 44).Roll(s * -16).Move(hand));
    }
    m.Add(Tube([(-.050, .130, .016), (-.056, .084, .058), (-.054, .070, .064)], [.036, .030, .027], Stone, 7), Foot(Ink).Turn(-8).Move(-.056, .042, .078), Tube([(.052, .130, -.010), (.062, .106, -.066), (.064, .100, -.086)], [.036, .030, .026], Stone, 7), Foot(Ink).Tip(58).Turn(8).Move(.064, .092, -.108));
    // A scarf, so that nobody can say that he wasn't dressed.
    m.Add(Dagged(.150, .268, .112, .312, 8, Tint, .012, .30).Tip(7).Move(0, .006, -.030), Cover().Scale(.92).Tip(-13).Roll(8).Move(.002, .494, -.026));
    return m.Add(Tail((0, .150, -.110), .74, 1));
  }

  // The large one --------------------------------------------------------------------------------------------------------------------------

  /// <summary>From one bank to the other, along Z, with a bit of both banks.</summary>
  private static Mesh Bridge() {
    const double half = .330, wide = .076;
    double Arch(double z) => .070 * (1 - (z * z / half / half));
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Sweep([.. Enumerable.Range(0, 9).Select(i => { var z = -half + (i * half / 4); return new V3(s * wide * .84, Arch(z) - .016, z); })], 4, (_, _) => .0200, Walnut, 0, false));
      for (var i = 0; i < 4; i++) { var z = (i - 1.5) * .180; m.Add(Block(.014, .088, .014, Oak, .002).Move(s * wide, Arch(z) + .040, z)); }
      m.Add(Tube([.. Enumerable.Range(0, 7).Select(i => { var z = -.290 + (i * .0967); return new V3(s * wide, Arch(z) + .080, z); })], [.0105], Tint, 6));
      m.Add(Rock(.096, .040, .050, 14, 5 + s, Moss, .004).Soften().Move(0, -.030, s * (half + .006)), Rock(.070, .030, .036, 12, 8 + s, Mud, .003).Move(.010, -.052, s * (half + .010)));
    }
    for (var i = 0; i < 13; i++) { var z = -.306 + (i * .051); m.Add(Block(.168, .014, .043, i % 3 == 1 ? Birch.Shade : i % 2 == 0 ? Oak.Light : Oak, .003).Tip(z * 24).Move(0, Arch(z) + .006, z)); }
    return m;
  }

  private static Mesh Bear() {
    // The mask is his own idea. Everybody pretends not to know him; it's safer.
    Paint fur = Clay;
    var m = Ball(R, fur, 20, 13).Move(_center);
    m.Stencil(Domino(.112, .036, .014), _ => Ink);
    m.Add(Pin(Hull(Birch, .012, (-.054, .026, -.02), (.054, .026, -.02), (-.054, -.042, -.02), (.054, -.042, -.02), (-.034, .018, .044), (.034, .018, .044), (-.032, -.032, .038), (.032, -.032, .038), (0, -.044, .02)), 0, -17, R), Pin(Hull(Ink, .006, (-.026, .015, 0), (.026, .015, 0), (-.021, .012, .020), (.021, .012, .020), (0, -.013, .014), (0, -.013, 0)), 0, -11, R + .038), Peepers(24, 6, R, .84), Tube([(-.024, .050, .168), (0, .042, .172), (.024, .050, .168)], [.0030], Ink, 4));
    foreach (var s in _sides) m.Add(Lathe(10, fur, .005, (.044, 0), (.050, .012), (.044, .028)).Smooth(false).Tip(90).Add(Lathe(10, Birch, 0, (.030, .022), (.028, .033)).Smooth(false).Tip(90)).Roll(s * -38).Tip(-6).Move(s * .108, .226, -.016));
    foreach (var s in _sides) m.Add(Ribbon(.026, .090, Ink).Turn(180).Roll(s * 24).Move(s * .012, .140, -.146));
    m.Add(Block(.030, .026, .018, Ink, .004).Move(0, .140, -.144));
    // They didn't have it in his size.
    m.Add(Lathe(10, Tint, .004, (.066, 0, Tint.Light), (.070, .012, Tint), (.060, .040), (.034, .076), (.014, .098)).Map(p => p + new V3(0, 0, -Math.Pow(p.Y * 6, 2) * .10)).Tip(-10).Move(0, .240, -.010), Plume(.170).Tip(-24).Roll(-26).Move(.052, .262, -.020));
    return m;
  }

  private static Mesh Giant() {
    Paint fur = Clay;
    var m = Mesh.Of(Stand(.295), Lathe(16, fur, .012, (.140, .150, fur.Shade), (.206, .220, fur), (.226, .320), (.212, .430), (.164, .540), (.110, .602)));
    // The river is still there. People just can't get across it now.
    foreach (var s in _sides) m.Add(Lathe(9, fur, 0, (.084, .050), (.080, .110), (.096, .210)).Smooth(false).Add(Foot(fur.Shade).Scale(2.3, 1.7, 2.0).Move(0, .042, .030)).Turn(s * 8).Move(s * .102, 0, .010));
    m.Add(Ball(.010, fur.Shade, 7, 4).Move(0, .282, .222));
    m.Add(Lathe(16, Tint, 0, (.224, .366), (.214, .446), (.168, .548), (.116, .606)).Open(), Dagged(.240, .340, .220, .392, 12, Tint, .016), Dagged(.206, .500, .100, .606, 10, Tint.Shade, .022, .28));
    m.Add(Torus(.196, .017, Walnut, 18, 5).Lift(.198), Block(.062, .050, .022, Brass, .006).Move(0, .200, .206), Block(.034, .026, .028, Walnut, 0).Move(0, .200, .206));
    foreach (var (a, k, p) in ((double, double, Paint)[])[(-62, 1.7, Mud), (-32, 1.35, Sand), (38, 1.55, Mud), (70, 1.3, Olive), (112, 1.6, Sand), (168, 1.45, Mud), (212, 1.7, Olive), (252, 1.35, Mud)]) m.Add(Purse(k, p).Move(0, .194, .216).Turn(a));
    // One strap for everything that didn't fit on the belt.
    m.Add(Torus(.223, .0135, Walnut, 20, 5).Scale(1, 1, .98).Roll(-34).Lift(.400));
    foreach (var (x, y, z, k, p) in ((double, double, double, double, Paint)[])[(-.090, .468, .196, 1.25, Olive), (.040, .378, .238, 1.45, Mud)]) m.Add(Purse(k, p).Move(x, y, z));
    V3 right = (-.268, .306, .172), left = (.262, .286, .150);
    foreach (var (s, hand) in ((int, V3)[])[(-1, right), (1, left)]) {
      V3 shoulder = (s * .176, .470, 0), elbow = (s * .306, .390, .034);
      m.Add(Tube(Curve(2, shoulder, elbow, V3.Lerp(elbow, hand, .88)), [.080, .076, .068, .066, .062], fur, 9), Cuff(shoulder, elbow, .42, .092, Tint, .060, 10), Ball(.068, fur, 10, 7).Move(hand));
      for (var i = -1; i <= 1; i++) m.Add(Ball(.026, fur.Light, 7, 5).Move((i * .036), -.004, .052).Turn(s * -8).Move(hand));
    }
    // The small one has a better view, and does the counting.
    m.Add(Bridge().Tip(-90).Turn(180).Move(-.064, .196, .006).Tip(-8).Roll(17).Move(right));
    m.Add(Sack(.074, .150, Sand).Turn(20).Move(.262, .354, .150).Lift(-.300 + .254));
    var head = Bear().Scale(1.38);
    return m.Add(head.Tip(-10).Move(0, .572, .016), Tail((0, .230, -.200), .40, 1, fur, fur), Coins(.042, (.130, .210), (.170, .168), (.080, .238)));
  }

  // Those who are carried ------------------------------------------------------------------------------------------------------------------

  /// <summary>In the saddle, from the seat at the origin; the neck is .222 higher.</summary>
  private static Mesh Perched(bool tail = true) {
    var m = Mesh.Of(Lathe(12, Tint, .006, (.080, .010, Walnut), (.084, .034, Tint), (.094, .140), (.072, .198), (.044, .224)), Dagged(.110, .156, .048, .226, 8, Tint.Shade, .014, .30));
    foreach (var s in _sides) m.Add(Tube([(s * .036, .024, .004), (s * .092, .008, .048), (s * .102, -.088, .038)], [.038, .036, .028], Mud, 8), Foot(Ink).Scale(.84).Turn(s * 8).Move(s * .103, -.120, .046));
    return tail ? m.Add(Tail((0, .030, -.068), .80)) : m;
  }

  /// <summary>Hooves on the stand at .042. It has never had this much fun.</summary>
  private static Mesh Pig() {
    Paint skin = SkinFair;
    var m = Tube([(0, .176, -.186), (0, .180, -.164), (0, .184, -.090), (0, .184, .020), (0, .190, .092), (0, .200, .134)], [.030, .074, .108, .110, .094, .070], skin, 12);
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.090, .220, -.090, .046), (-.100, .190, .030, .040), (-.080, .250, -.120, .036), (.106, .160, .060, .030), (.020, .110, -.180, .040)]) m.Stencil(p => r - (p - new V3(x, y, z)).Length, _ => Mud);
    m.Add(Ball(.076, skin, 13, 9).Scale(1, .96, .94).Move(0, .226, .172), Lathe(10, Rose.Light, .005, (.036, -.020), (.034, .022)).Tip(94).Move(0, .212, .232), Tube(Curve(2, (-.036, .178, .212), (0, .164, .226), (.036, .178, .212)), [.0030], Ink, 4), Hull(Coral, 0, (-.010, .168, .218), (.012, .168, .219), (.004, .146, .232), (.016, .148, .231), (.004, .160, .236)));
    foreach (var s in _sides) {
      m.Add(Ball(.0075, Ink, 6, 4).Scale(.8, 1.3, .5).Move(s * .013, .212, .2550), Eye((s * .036, .250, .232), s * 24, 14, .74), Hull(s > 0 ? Mud : skin, .003, (s * .030, .288, .160), (s * .066, .270, .150), (s * .036, .284, .184), (s * .064, .270, .176), (s * .076, .250, .214), (s * .060, .254, .222), (s * .060, .292, .176)));
      foreach (var z in (double[])[-.120, .080]) m.Add(Lathe(8, skin, 0, (.026, .062, Walnut), (.027, .068, skin), (.036, .130), (.022, .152)).Smooth(false).Move(s * .062, 0, z), Lathe(8, Walnut, .002, (.029, .042), (.026, .066)).Smooth(false).Move(s * .062, 0, z));
    }
    return m.Add(Tube([.. Enumerable.Range(0, 13).Select(i => { var (sin, cos) = Math.SinCos(i * .95); return new V3(sin * .016, .206 + (cos * .016), -.196 - (i * .0040)); })], [.0085, .0085, .0080, .0075, .0070, .0065, .0060, .0055, .0050, .0045, .0040, .0030, .0010], skin.Shade, 5));
  }

  private static Mesh Rider() {
    // The pig belongs to somebody. So does the fence.
    var m = Mesh.Of(LongStand(.195, .285), Pig(), Twin(Tint, .008, (.112, .196, -.116), (.112, .196, .026), (.088, .272, -.116), (.086, .272, .026), (.042, .302, -.116), (.042, .302, .026)), Twin(Cream, .003, (.1155, .186, -.112), (.1155, .186, .022), (.1130, .204, -.114), (.1130, .204, .024)));
    m.Add(Torus(.0880, .0100, Straw, 14, 5).Tip(80).Move(0, .192, .112), Tube(Curve(3, (.066, .134, .120), (.122, .076, .090), (.142, .064, .020), (.146, .076, -.040)), [.0070], Straw, 5));
    m.Add(Mesh.Of(Lathe(7, Oak, .003, (.004, 0), (.0190, .034), (.0195, .200, Birch), (.0190, .204)).Smooth(false), Torus(.0215, .0070, Straw, 8, 4).Lift(.150), Block(.074, .024, .012, Birch, .003).Roll(12).Move(-.026, .176, .018), Drop(.0050, Iron, 5, 1).Move(-.004, .176, .025)).Tip(82).Turn(4).Move(.142, .064, -.196));
    m.Add(Perched().Move(0, .290, -.040));
    V3 right = (-.168, .392, .056), left = (.090, .380, .066);
    m.Add(Arm((-.082, .456, -.036), right, .030), Arm((.082, .456, -.036), left, .030), Pitchfork().Tip(12).Roll(6).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(2, left, (.050 + (s * .040), .320, .110), (s * .080, .222, .118)), [.0042], Walnut, 4));
    return m;
  }

  /// <summary>Three prongs. In the right hands it's a tool.</summary>
  private static Mesh Pitchfork() {
    var m = Mesh.Of(Tube((0, -.320, 0), (0, .270, 0), .0125, Birch, 7), Lathe(8, Tint, .002, (.0160, .236), (.0200, .244), (.0200, .270), (.0150, .280)));
    for (var i = -1; i <= 1; i++) m.Add(Tube(i == 0 ? [(0, .270, 0), (0, .330, 0), (0, .420, 0)] : Curve(2, (0, .276, 0), (i * .040, .290, 0), (i * .042, .350, 0), (i * .036, .408, 0)), i == 0 ? [.0085, .0085, .001] : [.0080, .0085, .0085, .0080, .0072, .0050, .001], Steel, 6));
    return m;
  }

  /// <summary>Hooves on the stand at .042. The antlers are where the kitchen hangs.</summary>
  private static Mesh Stag() {
    Paint coat = Clay;
    var m = Mesh.Of(Twin(coat, .015, (.050, .176, -.158), (.060, .250, -.158), (.030, .282, -.130), (.062, .168, 0), (.068, .250, 0), (.046, .276, 0), (.054, .176, .120), (.060, .256, .120), (.030, .288, .105)), Twin(coat, .011, (.046, .220, .060), (.044, .200, .146), (.030, .424, .132), (.028, .372, .200)), Twin(coat.Light, .007, (.026, .300, .176), (.038, .250, .160), (.016, .200, .176), (.024, .282, .192), (.012, .240, .196)),
      Twin(coat, .011, (.040, .470, .128), (.038, .392, .154), (.044, .452, .186), (.026, .378, .292), (.024, .340, .280), (.030, .410, .260)), Twin(Cream, .004, (.024, .350, .262), (.022, .336, .290), (.026, .372, .296), (.020, .366, .302)), Twin(Ink, .004, (.021, .384, .286), (.017, .358, .294), (.018, .378, .308), (.012, .360, .306)));
    foreach (var s in _sides) {
      m.Add(Hull(coat, .004, (s * .034, .452, .132), (s * .038, .452, .162), (s * .038, .432, .146), (s * .104, .456, .112), (s * .076, .462, .152), (s * .074, .440, .128)), Eye((s * .0420, .428, .210), s * 58, 12, .78, -s));
      V3[] beam = Curve(3, (s * .018, .462, .158), (s * .076, .492, .136), (s * .150, .500, .136), (s * .204, .590, .160));
      m.Add(Tube(beam, [.0140, .0135, .0130, .0125, .0120, .0115, .0100, .0085, .0060, .0020], Birch, 6));
      foreach (var (a, x, y, z) in ((int, double, double, double)[])[(2, .084, .560, .196), (5, .146, .594, .180)]) m.Add(Tube([beam[a], V3.Lerp(beam[a], (s * x, y, z), .55) + new V3(0, -.006, 0), (s * x, y, z)], [.0100, .0085, .0015], Birch, 5));
      foreach (var z in (double[])[-.118, .098]) m.Add(Hull(coat, .006, (s * .024, .190, z - .028), (s * .060, .190, z - .026), (s * .024, .190, z + .028), (s * .060, .190, z + .026), (s * .032, .074, z - .012), (s * .052, .074, z - .012), (s * .032, .074, z + .012), (s * .052, .074, z + .012)), Box(.030, .034, .038, Ink, .004, .024, .030).Move(s * .042, .040, z));
    }
    return m;
  }

  /// <summary>A checked cloth over a back: half as wide as the first two numbers at the hem and at the top, and from one end to the other.</summary>
  private static Mesh Tablecloth(double w0, double w1, double y0, double y1, double back, double front) {
    var m = new Mesh();
    void Side(V3 a, V3 b, V3 c, V3 d, int nx, int ny, int odd) {
      V3 P(int i, int j) => V3.Lerp(V3.Lerp(a, b, (double)i / nx), V3.Lerp(d, c, (double)i / nx), (double)j / ny);
      for (var i = 0; i < nx; i++) for (var j = 0; j < ny; j++) m.Polys.Add(new Poly([P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)], (i + j + odd) % 2 == 0 ? Tint : j == 0 || (i + j + odd) % 4 == 1 ? Cream : Tint.Light));
    }
    const double lean = .014;
    V3 A(int x, bool up) => (x * (up ? w1 : w0), up ? y1 : y0, up ? front - lean : front);
    V3 B(int x, bool up) => (x * (up ? w1 : w0), up ? y1 : y0, up ? back + lean : back);
    Side(A(-1, false), A(1, false), A(1, true), A(-1, true), 4, 4, 0);
    Side(A(1, false), B(1, false), B(1, true), A(1, true), 6, 4, 0);
    Side(B(1, false), B(-1, false), B(-1, true), B(1, true), 4, 4, 0);
    Side(B(-1, false), A(-1, false), A(-1, true), B(-1, true), 6, 4, 0);
    m.Lined(p => new V3(p.X * .93, p.Y, ((p.Z - ((back + front) / 2)) * .96) + ((back + front) / 2)), _ => Tint.Edge, _ => Tint.Shade);
    return m.Add(Twin(Tint, .006, (w1 + .004, y1 - .010, back + lean - .005), (w1 + .004, y1 - .010, front - lean + .005), (w1 * .5, y1 + .026, back + .046), (w1 * .5, y1 + .026, front - .040)));
  }

  private static Mesh Knight() {
    // Armor by the cook, horse by the forest. He pulled the cloth so fast that one mug hasn't noticed.
    var m = Mesh.Of(LongStand(.205, .305), Stag(), Tablecloth(.114, .074, .076, .272, -.180, .136), Mug().Scale(1.25).Turn(120).Tip(-6).Move(-.004, .292, -.134));
    // A lid for the forehead, and on the antlers what else he has found: a ladle and a small pan.
    m.Add(Lid(.040).Scale(1, 1, .7).Tip(-38).Move(0, .454, .194));
    m.Add(Mesh.Of(Tube((0, .004, 0), (0, -.092, 0), .0050, Oak, 5), Ball(.0225, Oak.Light, 9, 6).Scale(1, 1, .8).Move(0, -.106, .006), Drop(.0160, Walnut, 8, 1, .2, back: true).Move(0, -.104, .0230)).Move(-.156, .498, .146), Mesh.Of(Tube((0, .004, 0), (0, -.052, 0), .0052, Iron, 5), Spun(12, Iron, (.028, 0), (.034, .012, Steel), (.029, .013, Iron.Shade), (.026, .004), (0, .004)).Tip(90).Move(0, -.082, 0)).Turn(8).Move(.158, .498, .150));
    m.Add(Perched().Move(0, .306, -.055));
    foreach (var s in _sides) m.Add(Lid(.054).Tip(-90).Roll(s * -50).Move(s * .078, .486, -.052));
    V3 right = (-.164, .392, .058), left = (.112, .378, .062);
    m.Add(Arm((-.090, .470, -.050), right, .028), Arm((.090, .470, -.050), left, .031), Lance().Tip(22).Roll(5).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(2, left, (.066 + (s * .034), .360, .140), (s * .032, .376, .240)), [.0042], Walnut, 4));
    return m;
  }

  private static Mesh Catapult() {
    // A cart full of other people's things. They are giving some of it back.
    var m = new Mesh();
    foreach (var s in _sides) {
      foreach (var z in (double[])[-.150, .150]) m.Add(Units.Wheel(.082).Roll(s * -90).Move(s * .126, .082, z));
      m.Add(Block(.022, .064, .420, Tint, .005).Move(s * .112, .176, 0), Block(.026, .012, .428, Walnut, .003).Move(s * .112, .212, 0), Block(.030, .030, .440, Walnut, .005).Move(s * .092, .130, 0));
      m.Add(Tube((s * .100, .140, .090), (s * .078, .372, .020), .0155, Oak, 6), Tube((s * .100, .140, -.070), (s * .078, .372, .020), .0155, Oak, 6));
      for (var i = 0; i < 4; i++) m.Add(Block(.026, .072, .012, Walnut, .002).Move(s * .112, .178, -.180 + (i * .120)));
    }
    for (var i = 0; i < 5; i++) m.Add(Block(.200, .014, .078, i % 2 == 0 ? Birch : Oak.Light, .003).Move(0, .150, -.168 + (i * .084)));
    foreach (var z in (double[])[-.205, .205]) m.Add(Block(.232, .030, .026, Walnut, .005).Move(0, .130, z));
    m.Add(Peg(.0150, .206, Walnut, .003, 8).Lift(-.103).Roll(90).Move(0, .372, .020));
    // The ladle comes from an inn where they cooked for eighty.
    V3 low = (0, .214, .156), high = (0, .482, -.152);
    m.Add(Tube(low, high, .0215, Birch, 7, .0165), Mesh.Of(Lathe(12, Birch, .004, (.030, -.030), (.062, -.006), (.080, .034, Birch.Light), (.072, .036, Oak), (.054, .006), (0, -.010))).Tip(-24).Move(0, .496, -.182));
    // Even the pumpkin doesn't want to be recognized.
    var pumpkin = Ball(.070, Pumpkin, 14, 9).Map(p => { var (r, a) = (Math.Sqrt((p.X * p.X) + (p.Z * p.Z)), Math.Atan2(p.X, p.Z)); var k = 1 + (.05 * Math.Cos(a * 7)); return new V3(p.X * k * 1.06, p.Y * .88, p.Z * k * 1.06); });
    pumpkin.Stencil(p => p.Z < .0 ? -1 : Math.Max(Oval(Math.Abs(p.X) - .027, p.Y - .008, .032, .018, 14), .008 - Math.Max(Math.Abs(p.X) - .024, Math.Abs(p.Y - .008))), _ => Ink);
    foreach (var s in _sides) pumpkin.Add(Ball(.0115, Snow, 8, 5).Scale(1, 1.2, .5).Turn(s * 22).Move(s * .0265, .009, .0655), Ball(.0070, Ink, 6, 4).Scale(1, 1.3, .5).Turn(s * 22).Move(s * .0270, .009, .0705));
    m.Add(pumpkin.Add(Lathe(5, Olive, 0, (.013, .050), (.007, .066), (.010, .088)).Smooth(false).Tip(-12)).Tip(-6).Move(0, .552, -.186));
    m.Add(Tube([(0, .452, -.136), (0, .162, -.196)], [.0055], Straw, 5));
    m.Add(Chest(.94).Turn(8).Move(-.024, .158, .110).Move(.004, 0, .020), Sack(.046, .100, Sand).Move(.056, .157, -.030), Sack(.038, .082, Olive).Turn(40).Move(-.060, .157, -.060), Candlestick(.036).Move(.070, .157, .060));
    m.Add(Block(.004, .090, .072, Gold, .002).Tip(0).Roll(-14).Move(-.082, .214, .000), Block(.006, .066, .050, Cream, 0).Roll(-14).Move(-.0826, .214, .000));
    return m.Add(Flag(.34, .15, .095).Move(.104, .150, -.200));
  }

  // Afloat ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>At the helm, for as long as nobody asks whose ship it is. The neck is .336 high, times the size.</summary>
  private static Mesh Mate(V3 right, V3 left, double k = .64, double tail = 1) => Mesh.Of(Spun(12, Tint, (.124, 0), (.102, .110, Walnut), (.110, .114), (.110, .134, Mud), (.114, .240, Mud.Light), (.088, .306), (.050, .336)), Dagged(.142, .258, .056, .338, 8, Tint.Shade, .018, .30), Block(.030, .028, .012, Brass, 0).Move(0, .124, .110),
    Arm((-.098, .276, 0), right, .033), Arm((.098, .276, 0), left, .033), Tail((0, .040, -.096), .84, tail)).Scale(k);

  private static readonly V3 _steer = (.106, .190, .112);
  private static V3 Mirrored(V3 at) => at with { X = -at.X };

  /// <summary>Square, and it has been mended. Whoever had it before was larger, or poorer.</summary>
  private static Mesh Patched(double w, double h, double belly, params (double U, double V, double Size, Paint Cloth)[] patches) {
    var m = Units.Sail(w, h, belly, Tint, (_, v) => v < .2, Tint.Light);
    foreach (var (u, v, size, cloth) in patches) {
      double Bulge(double vv) => belly * (1 - (u * u * .85)) * Math.Sin(Math.PI * ((vv * .86) + .07));
      var patch = Layer([(-size * .5, -size * .46), (size * .46, -size * .5), (size * .5, size * .48), (-size * .44, size * .5)], .0050, cloth, 0, back: true);
      foreach (var s in _sides) for (var i = -1; i <= 1; i++) patch.Add(Block(.0040, size * .26, .0030, Walnut, 0).Move(i * size * .30, s * size * .48, .0060), Block(size * .26, .0040, .0030, Walnut, 0).Move(s * size * .47, i * size * .30, .0060));
      m.Add(patch.Tip((Bulge(v + .1) - Bulge(v - .1)) / (.2 * h) * 57).Turn(u * belly * 640).Move(u * w * .5 * (1 - (.12 * v)), (v * h) - (.035 * h * (1 - v) * (1 - (u * u))), Bulge(v) + .0020).Wind(_ => .20));
    }
    return m;
  }

  private static Mesh Raft() {
    // There was a house behind this door. Now they have a draught, and we have a ship.
    var m = new Mesh();
    foreach (var x in (double[])[-.138, .138]) foreach (var z in (double[])[-.150, .150]) m.Add(Barrel(.062, .190).Lift(-.095).Tip(90).Move(x, .000, z));
    foreach (var z in (double[])[-.196, -.100, .100, .196]) foreach (var x in (double[])[-.138, .138]) m.Add(Lathe(9, Straw, 0, (.0550, -.008), (.0665, -.005), (.0665, .005), (.0550, .008)).Open().Smooth(false).Tip(90).Move(x, .000, z));
    for (var i = 0; i < 5; i++) m.Add(Block(.069, .024, .500, i % 2 == 0 ? Oak : Oak.Light, .005).Move((i - 2) * .072, .078, 0));
    foreach (var z in (double[])[-.170, .170]) m.Add(Block(.330, .008, .034, Iron, .002).Move(.010, .094, z), Lathe(8, Iron, .002, (.022, 0), (.020, .010)).Smooth(false).Move(.166, .090, z));
    foreach (var z in (double[])[-.170, .170]) for (var i = 0; i < 3; i++) m.Add(Drop(.0080, Iron.Light, 6, 1, .6).Tip(-90).Move(-.110 + (i * .092), .098, z));
    // The knocker is still on it. It's for the fish.
    m.Add(Lathe(9, Brass, .002, (.026, 0), (.022, .010), (.010, .016)).Move(.066, .090, .080), Torus(.0230, .0058, Brass, 10, 5).Tip(8).Move(.066, .102, .102), Block(.024, .004, .036, Ink, 0).Move(-.142, .091, -.020));
    m.Add(Units.Mast(.500).Move(.030, .086, -.168), Units.Yard(.42).Move(.030, .566, -.156));
    // Somebody's shirt. He must be enormous, and rather cold.
    var shirt = Mesh.Of(Plate([(-.118, 0), (.118, 0), (.110, .176), (.176, .124), (.208, .166), (.128, .282), (.046, .296), (0, .268), (-.046, .296), (-.128, .282), (-.208, .166), (-.176, .124), (-.110, .176)], .014, Tint, .004), Plate([(-.056, .300), (0, .262), (.056, .300), (.040, .306), (0, .282), (-.040, .306)], .022, Cream, .002));
    foreach (var s in _sides) shirt.Add(Plate([(s * .1778, .1226), (s * .2098, .1646), (s * .199, .184), (s * .163, .140)], .0205, Cream, .001), Plate([(s * .040, .004), (s * .062, .004), (s * .060, .270), (s * .040, .284)], .0165, Tint.Light, 0));
    for (var i = 0; i < 4; i++) {
      // The cloth only bends where it has a corner. The buttons lie on it, and not where it would be if it were softer.
      double y = .036 + (i * .062), lies = y < .176 ? y / .176 * .0327 : .0327 - ((y - .176) / .092 * .0215);
      shirt.Add(Drop(.0085, Cream, 7, 1, .5).Move(0, y, .0070 + lies - (.034 * Math.Sin(Math.PI * y / .30))));
    }
    shirt.Add(Plate([(.074, .040), (.108, .044), (.104, .082), (.070, .078)], .0185, Straw, 0));
    m.Add(shirt.Map(p => p + new V3(0, 0, .034 * Math.Sin(Math.PI * Math.Clamp(p.Y / .30, 0, 1)))).Move(.030, .268, -.144).Wind(p => Math.Clamp((.56 - p.Y) * .7, 0, .25)));
    foreach (var x in (double[])[-.130, -.052, .052, .130]) m.Add(Block(.010, .034, .024, Birch.Light, .002).Move(.030 + x, .560, -.150));
    V3 right = (-.186, .212, .112);
    m.Add(Mate(right, _steer, .56).Move(-.050, .090, .100), Mesh.Of(Tube((0, .096, 0), (0, -.200, 0), .0095, Birch, 6), Lathe(8, Straw, 0, (.040, -.276, Straw.Shade), (.032, -.226, Tint), (.028, -.214, Straw), (.012, -.186)).Smooth(false).Whittle(.004, 2)).Tip(8).Roll(-8).Move((right * .56) + new V3(-.050, .090, .100)));
    return m.Add(Pennant(.12, .07).Move(.036, .596, -.168), Sack(.046, .096).Move(.106, .090, -.060));
  }

  /// <summary>Came with the tub. Nobody has dared to tell it.</summary>
  private static Mesh Duck(double k = 1) => Mesh.Of(Ball(.030, Snow, 9, 6).Scale(.88, .80, 1.35).Tip(-10).Lift(.022), Hull(Snow, .002, (-.012, .026, -.034), (.012, .026, -.034), (0, .040, -.036), (0, .046, -.058)), Tube([(0, .030, .022), (0, .052, .030)], [.0155, .0135], Snow, 7), Ball(.0195, Snow, 9, 6).Move(0, .064, .033), Hull(Pumpkin, .001, (-.009, .056, .048), (.009, .056, .048), (-.008, .064, .048), (.008, .064, .048), (-.010, .057, .070), (.010, .057, .070), (0, .061, .072)),
    Ball(.0036, Ink, 5, 4).Move(-.0135, .070, .0455), Ball(.0036, Ink, 5, 4).Move(.0135, .070, .0455), Pair(Snow.Shade, .001, (.022, .034, .010), (.027, .022, .008), (.020, .034, -.030), (.024, .024, -.026), (.016, .036, -.044))).Scale(k);

  private static Mesh Scout() {
    // It was Saturday, and somebody was in it.
    var m = Dugout(.62, t => (.094 * Math.Pow(Math.Max(.12, 1 - Math.Pow(Math.Abs(t), 4.2)), .5), .104 + (.014 * t * t), -.050 + (.020 * Math.Pow(t, 4))), Oak, Tint, Birch, .015, .36, 12, 10);
    // Staves, two hoops, and foam up to the elbows.
    m.Repaint((c, n, p) => p.Ramp == Oak.Ramp && (int)Math.Floor((c.Z + 1) / .052) % 2 == 0 ? Oak.Light : p);
    foreach (var y in (double[])[.022, .078]) {
      var hoop = Enumerable.Range(0, 25).Select(i => { var a = i % 24 * Math.Tau / 24; double z = Math.Cos(a), t = Math.Sign(z) * Math.Pow(Math.Abs(z), .55), w = .094 * Math.Pow(Math.Max(.12, 1 - Math.Pow(Math.Abs(t), 4.2)), .5) * (y < .05 ? .93 : .995); return new V3(Math.Sign(Math.Sin(a)) * (Math.Abs(Math.Sin(a)) < 1e-9 ? 0 : w + .001), y, t * .3115); }).ToArray();
      m.Add(Sweep(hoop, 4, (_, _) => .0062, Iron, 0, false));
    }
    m.Add(Puffs(Snow, ((-.040, .072, .150), .038), ((.030, .070, .176), .036), ((.004, .078, .120), .034), ((-.034, .070, -.214), .036), ((.034, .072, -.196), .040), ((.002, .084, -.232), .034)));
    m.Add(Duck(1.18).Turn(-16).Move(.006, .084, .206));
    m.Add(Units.Mast(.62).Move(0, .040, -.106));
    // A neckerchief with dots. It has been part of some well-known hold-ups.
    var cloth = Mesh.Of(Plate([(.018, .006), (.292, .056), (.020, .470)], .016, Tint, .004));
    foreach (var (x, y) in ((double, double)[])[(.060, .060), (.130, .076), (.192, .082), (.052, .140), (.120, .158), (.056, .222), (.108, .240), (.050, .304), (.048, .374), (.186, .160)]) cloth.Add(Plate(Circle(.0165, 8), .0215, Cream, 0).Move(x, y, 0));
    cloth.Add(Hull(Tint.Light, .003, (.276, .046, -.010), (.296, .066, -.010), (.276, .046, .010), (.296, .066, .010), (.328, .034, 0), (.314, .020, 0)), Hull(Tint, .003, (.280, .056, -.012), (.300, .060, -.012), (.280, .056, .012), (.300, .060, .012), (.322, .096, 0), (.306, .100, 0)));
    m.Add(cloth.Turn(62).Move(0, .176, -.106).Wind(_ => .18), Tube((0, .186, -.106), (.1315, .232, -.3532), .0105, Walnut, 6), Pennant(.15, .07).Turn(35).Move(0, .628, -.106));
    // His own bath brush.
    V3 left = (.176, .226, .070);
    m.Add(Mate(Mirrored(_steer), left, .62).Move(0, .082, -.010));
    return m.Add(Mesh.Of(Tube((0, -.080, 0), (0, .110, 0), .0070, Birch, 6), Block(.034, .056, .014, Birch, .004).Lift(.132), Block(.030, .050, .014, Cream.Light, 0).Move(0, .132, .012)).Roll(-14).Move((left * .62) + new V3(0, .082, -.010)));
  }

  private static Mesh Rammer() {
    // They were going to break the gate down. Then they saw how well it was made.
    var m = Units.Boat(.58, .140, .110, Oak, Tint, .03, .12).Move(0, 0, -.040);
    var gate = Mesh.Of(Plate([(-.142, -.096), (.142, -.096), (.142, .110), (.100, .170), (0, .196), (-.100, .170), (-.142, .110)], .034, Stone, .007), Plate([(-.108, -.076), (.108, -.076), (.108, .100), (.074, .142), (0, .160), (-.074, .142), (-.108, .100)], .046, Walnut, .003));
    for (var i = 0; i < 4; i++) gate.Add(Block(.004, .180, .050, Ink, 0).Move((i - 1.5) * .053, .034, 0));
    foreach (var y in (double[])[-.046, .088]) {
      gate.Add(Block(.219, .020, .052, Iron, .002).Move(0, y, 0));
      for (var i = 0; i < 4; i++) gate.Add(Drop(.0090, Iron.Light, 6, 1, .7).Move((i - 1.5) * .053, y, .0255));
    }
    foreach (var x in (double[])[-.120, 0, .120]) gate.Add(Box(.054, .048, .050, Stone, .006).Move(x, x == 0 ? .188 : .152, 0));
    gate.Add(Spun(10, Brass, (.030, .020), (.028, .032, Brass.Light), (.013, .038), (0, .038)).Tip(90).Move(0, .128, 0), Torus(.0260, .0068, Brass, 10, 5).Tip(82).Move(0, .100, .044));
    m.Add(gate.Tip(-5).Move(0, .110, .262));
    // One log, one opinion.
    m.Add(Spun(10, Birch, (.042, .180), (.046, .196, Mud), (.045, .352, Iron), (.051, .356), (.051, .388, Mud), (.047, .396), (.043, .436, Birch), (.032, .456), (0, .456)).Smooth(false).Tip(90).Move(0, .064, 0));
    m.Add(Units.Mast(.54, .017).Move(0, .09, -.190), Units.Yard(.36).Move(0, .592, -.178), Patched(.34, .290, .046, (-.42, .62, .066, Birch), (.46, .34, .058, Cream), (.30, .80, .044, Olive)).Move(0, .294, -.170), Pennant(.16, .08).Move(.006, .644, -.190));
    // Whatever was in the kitchen, the stable and the hall.
    for (var i = 0; i < 3; i++) {
      foreach (var s in _sides) {
        V3 from = (s * .100, .150, -.160 + (i * .110)), to = (s * .262, -.014, -.196 + (i * .110)), way = (to - from).Unit;
        m.Add(Tube(from, to, .0080, Birch, 6));
        var tool = ((i * 2) + (s > 0 ? 1 : 0)) switch {
          0 or 5 => Spun(8, Tint, (.012, -.010), (.028, .010), (.030, .018, Straw), (.042, .066, Straw.Shade), (0, .066)).Smooth(false).Scale(1, 1, .6),
          1 or 4 => Mesh.Of(Ball(.031, Birch.Light, 9, 6).Scale(1, 1.32, .42).Lift(.030), Drop(.021, Oak, 8, 1, .1, back: true).Scale(1, 1.3, 1).Move(0, .030, .0120)),
          _ => Mesh.Of(Plate([(-.024, 0), (.024, 0), (.030, .062), (0, .078), (-.030, .062)], .012, Iron, .003)),
        };
        m.Add(tool.Turn(s * 70).Aim(way).Move(to));
      }
    }
    return m.Add(Mate(Mirrored(_steer), _steer, .66).Move(0, .108, .056));
  }

  private static Mesh Onion(double r) => Mesh.Of(Lathe(10, Terracotta, 0, (r * .30, -r * .90, Straw), (r * .74, -r * .60, Terracotta), (r, 0), (r * .74, r * .56), (r * .30, r * .92, Straw), (r * .16, r * 1.30), (r * .22, r * 1.62)).Smooth(false));

  private static Mesh Bomber() {
    // Pepper, garlic, and forty onions. The other side will be in tears. This side already is.
    var m = Units.Boat(.68, .178, .130, Oak, Tint, .10, .09);
    m.Add(Lathe(12, Walnut, .005, (.108, 0), (.102, .026)).Smooth(false).Move(-.016, .128, .118));
    var bowl = Spun(14, Granite.Shade, (.064, -.050), (.066, -.030, Granite), (.046, -.014), (.058, .010), (.100, .066), (.112, .120, Tint), (.116, .126), (.117, .152, Granite), (.120, .166, Granite.Light), (.120, .184), (.098, .188, Granite.Shade), (.084, .120), (.054, .060), (0, .050)).Smooth(false);
    // The pestle is as large as the cook, and it stays where it belongs.
    var pestle = Spun(9, Birch, (.030, -.050), (.044, -.030), (.042, .010), (.019, .060), (.017, .190, Tint), (.021, .196), (.021, .214, Birch), (.028, .226), (.025, .258), (0, .266));
    m.Add(Mesh.Of(bowl, Hull(Granite.Light, .004, (-.030, .150, .104), (.030, .150, .104), (-.024, .186, .108), (.024, .186, .108), (-.010, .180, .148), (.010, .180, .148), (0, .166, .138)), pestle.Tip(-26).Roll(30).Move(-.022, .124, -.012), Onion(.058).Turn(20).Tip(10).Move(.034, .150, .026), Onion(.040).Tip(50).Move(.020, .150, -.054)).Tip(22).Turn(-10).Move(-.016, .204, .106));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(-.098, .166, -.130, .036), (-.040, .166, -.156, .034), (-.076, .164, -.196, .032), (-.070, .216, -.156, .032)]) m.Add(Onion(r).Turn(x * 900).Tip(x * 120).Move(x, y, z));
    m.Add(Units.Mast(.54, .016).Move(-.010, .11, -.292), Units.Yard(.34).Move(-.010, .606, -.280), Patched(.32, .286, .030, (-.40, .46, .070, Cream), (.10, .24, .050, Birch)).Move(-.010, .312, -.272), Pennant(.15, .075).Move(-.004, .656, -.292));
    m.Add(Mate(_steer with { X = -.080, Y = .216 }, _steer, .66).Move(.092, .130, -.052));
    var tears = new Mesh();
    foreach (var s in _sides) foreach (var (a, e) in ((double, double)[])[(31, -10), (37, -27)]) tears.Add(Pin(Lathe(6, Sky.Light, 0, (0, -.021), (.0130, -.007), (.0105, .005), (0, .027)).Scale(1, 1, .7), s * a, e, R + .007));
    return m.Add(tears.OnTheHead((.092, .352, -.052), .66));
  }

  /// <summary>One half of a curtain that somebody has drawn aside, from the rod down; <paramref name="s"/> says to which side.</summary>
  private static Mesh Drape(double w, double h, int s, Paint cloth) {
    const int FOLDS = 9;
    var rings = new List<V3[]>();
    foreach (var (v, inner, wave) in ((double, double, double)[])[(0, .96, .010), (.18, .90, .013), (.40, .70, .015), (.60, .42, .010), (.66, .40, .006), (.72, .46, .010), (1, .62, .017)]) {
      V3 P(int i, double off) => (s * w * (1 - (inner * i / FOLDS)), -v * h, (i % 2 == 0 ? wave : -wave) + off);
      rings.Add([.. Enumerable.Range(0, FOLDS + 1).Select(i => P(i, .006)), .. Enumerable.Range(0, FOLDS + 1).Reverse().Select(i => P(i, -.006))]);
    }
    return Loft(rings, cloth).Repaint((c, n, p) => c.Y < -h * .90 ? Gold : n.X * s > .3 ? p.Shade : p);
  }

  private static Mesh Juggernaut() {
    // The king will want it back. He'll have to swim.
    var m = Units.Boat(.86, .190, .130, Walnut, Tint, .14, .12);
    var coach = Mesh.Of(Twin(Cream, .010, (.098, .010, -.140), (.098, .010, .140), (.150, .110, -.186), (.150, .110, .186), (.142, .236, -.176), (.142, .236, .176)));
    coach.Add(Twin(Gold, .006, (.156, .104, -.192), (.156, .104, .192), (.156, .120, -.192), (.156, .120, .192)), Twin(Tint, .009, (.166, .234, -.200), (.166, .234, .200), (.160, .258, -.194), (.160, .258, .194), (.096, .300, -.130), (.096, .300, .130)), Twin(Gold, .004, (.170, .226, -.204), (.170, .226, .204), (.170, .238, -.204), (.170, .238, .204)));
    foreach (var s in _sides) {
      coach.Add(Block(.012, .176, .108, Tint, .004).Move(s * .1470, .134, 0), Block(.020, .070, .072, Gold, .002).Move(s * .1470, .182, 0), Block(.024, .054, .056, GlowWindow, 0).Move(s * .1470, .182, 0), Ball(.010, Gold, 7, 5).Move(s * .1560, .118, .038));
      foreach (var z in (double[])[-.116, .116]) coach.Add(Block(.016, .070, .062, Gold, .002).Move(s * .1460, .174, z), Block(.020, .054, .046, GlowWindow, 0).Move(s * .1460, .174, z));
      foreach (var z in (double[])[-.186, .186]) coach.Add(Lathe(8, Gold, .002, (.016, 0), (.010, .014), (.018, .026), (.010, .042), (0, .058)).Move(s * .150, .254, z));
      // Four wheels. They go around by themselves in this current, and that's how it moves.
      foreach (var z in (double[])[-.200, .180]) {
        var wheel = Mesh.Of(Lathe(16, Gold, 0, (.082, -.012), (.104, -.012, Gold.Shade), (.104, .012, Gold), (.082, .012), (.082, -.012)).Open().Smooth(false), Lathe(9, Gold, .002, (.024, -.018), (.024, .018), (.012, .028)).Smooth(false));
        for (var i = 0; i < 4; i++) wheel.Add(Block(.170, .012, .014, Gold.Light, 0).Turn(i * 45));
        for (var i = 0; i < 8; i++) wheel.Add(Block(.030, .030, .044, Birch, 0).Move(.106, 0, 0).Turn((i * 45) + 22.5));
        m.Add(wheel.Roll(s * -90).Move(s * .214, .060, z));
      }
      coach.Add(Block(.016, .022, .026, Iron, 0).Move(s * .112, .150, .191), Lathe(6, GlowFire, 0, (.015, 0), (.019, .034)).Smooth(false).Move(s * .112, .160, .206), Lathe(6, Iron, 0, (.024, .032), (.008, .050), (0, .052)).Smooth(false).Move(s * .112, .160, .206));
    }
    coach.Add(Block(.150, .070, .012, Tint, .003).Move(0, .066, .162).Tip(0), Block(.084, .056, .016, Gold, .002).Move(0, .176, .1830), Block(.066, .040, .020, GlowWindow, 0).Move(0, .176, .1830));
    m.Add(coach.Move(0, .128, -.020));
    // The crown goes with the coach. It says so nowhere, but it was on it.
    var crown = Mesh.Of(Lathe(10, Gold, .002, (.050, 0), (.052, .016), (.046, .018), (.044, .004)).Smooth(false));
    for (var i = 0; i < 5; i++) crown.Add(Hull(Gold, 0, (-.014, .014, .046), (.014, .014, .046), (-.014, .014, .050), (.014, .014, .050), (0, .048, .054)).Turn(i * 72), Ball(.0075, i % 2 == 0 ? Crimson : Snow, 6, 4).Move(0, .052, .054).Turn(i * 72));
    m.Add(crown.Tip(8).Move(0, .424, .120), Chest(.70).Turn(20).Move(-.082, .392, .074), Sack(.034, .074, Sand).Move(.086, .392, .082));
    // Curtains. The captain likes an entrance.
    m.Add(Box(.150, .060, .110, Walnut, .006).Move(0, .378, -.190), Mate(Mirrored(_steer), _steer, .74, -1).Move(0, .404, -.190));
    foreach (var s in _sides) m.Add(Lathe(8, Gold, .002, (.012, .260), (.011, .800), (.018, .806), (.018, .820), (.008, .826), (.014, .842), (0, .862)).Move(s * .236, 0, -.120), Drape(.212, .350, s, Tint).Move(s * .014, .786, -.112).Wind(p => Math.Clamp((.78 - p.Y) * .7, 0, .25)), Torus(.052, .0070, Gold, 10, 5).Scale(1, 1, .42).Roll(s * -8).Move(s * .168, .566, -.112), Tube((s * .150, .390, -.120), (s * .236, .390, -.120), .010, Gold, 6));
    m.Add(Tube((-.250, .796, -.120), (.250, .796, -.120), .0095, Gold, 7));
    for (var i = 0; i < 9; i++) m.Add(Torus(.0140, .0034, Gold.Shade, 8, 4).Roll(90).Move((i - 4) * .052, .794, -.120));
    return m.Add(Pennant(.16, .08).Move(.242, .846, -.120), Pennant(.12, .07).Turn(180).Move(-.242, .846, -.120), Tube(Curve(3, (0, .240, .404), (0, .330, .452), (0, .372, .408), (0, .326, .380)), [.026, .025, .024, .022, .020, .018, .015, .012, .009, .004], Gold, 7));
  }

  private static Mesh Dinghy() {
    // Lying down it isn't a barrel any more. It's a submarine that hasn't been told.
    var m = Mesh.Of(Cask().Move(0, -.168, 0).Scale(.80, 1.20, .80).Tip(90).Move(0, .040, -.030), Raccoon(bare: true).Move(-_center).Scale(.72).Tip(-8).Move(0, .056, .126));
    // A trapdoor, and a candle on a stick, so that the fish can see him coming.
    m.Add(Dagged(.104, .150, .078, .172, 9, Tint.Shade, .008).Move(0, 0, -.066), Cover().Scale(.64, .80, .64).Move(0, .166, -.066), Lathe(8, Brass, 0, (.030, .190), (.012, .200), (.0095, .262, Brass.Light), (.022, .268), (.018, .280, Brass)).Move(0, 0, -.066), Candle(.052, .0105).Move(0, .278, -.066), Pennant(.105, .062).Turn(-28).Move(.012, .206, -.070), Tail((0, .070, -.170), .74));
    foreach (var s in _sides) {
      V3 hand = (s * .178, .124, .050);
      m.Add(Lathe(9, Ink.Shade, 0, (.032, 0), (.032, .010)).Roll(s * -78).Move(s * .112, .076, .010), Tube([(s * .108, .076, .010), (s * .146, .100, .030), V3.Lerp((s * .146, .100, .030), hand, .84)], [.028, .026, .024], Stone, 7), Paw(hand, Ink, .026));
      // Soup spoons, for a very calm sea.
      m.Add(Mesh.Of(Tube((0, .090, 0), (0, -.150, 0), .0082, Birch, 6), Ball(.034, Birch.Light, 9, 6).Scale(1, 1.36, .46).Lift(-.184), Drop(.024, Oak, 8, 1, .12, back: true).Scale(1, 1.3, 1).Move(0, -.184, .0145)).Turn(s * 40).Roll(s * 50).Tip(8).Move(hand));
    }
    return m;
  }

  private static Mesh Fox() {
    // He said that he had bought the hat. Everybody laughed for a while.
    Paint fur = Terracotta;
    var m = Ball(R, fur, 18, 12).Move(_center);
    double X(V3 p) => Math.Abs(p.X);
    double Y(V3 p) => p.Y - _center.Y;
    m.Stencil(p => p.Z < -.02 ? -1 : Oval(X(p) - .072, Y(p) + .062, .072, .050, 30), _ => Cream.Light).Stencil(Domino(.114, .034, .014), _ => Tint);
    m.Add(Pin(Hull(Cream.Light, .007, (-.046, .020, -.02), (.046, .020, -.02), (-.040, -.036, -.02), (.040, -.036, -.02), (-.013, .008, .078), (.013, .008, .078), (-.012, -.014, .072), (.012, -.014, .072)), 0, -14, R), Pin(Hull(fur, .004, (-.030, .026, -.02), (.030, .026, -.02), (-.012, .010, .070), (.012, .010, .070), (0, .022, .02)), 0, -13, R + .002), Pin(Ball(.0140, Ink, 8, 6), 0, -11, R + .078), Peepers(23, 6, R, .84));
    foreach (var s in _sides) m.Add(Hull(fur, .005, (s * .052, .222, .012), (s * .116, .182, .000), (s * .056, .224, -.026), (s * .112, .186, -.036), (s * .112, .318, -.020)), Hull(Ink, 0, (s * .064, .230, .012), (s * .106, .204, .006), (s * .108, .296, -.010), (s * .085, .220, -.004)));
    // Wide, black, and pushed back so that one sees who it is that one can't recognize.
    m.Add(Mesh.Of(Lathe(16, Ink, .003, (.108, -.002), (.188, .000), (.196, .006), (.110, .010), (.104, .070), (.090, .092), (0, .094)).Map(p => { var r = Math.Sqrt((p.X * p.X) + (p.Z * p.Z)); return r < .12 ? p : p + new V3(0, .034 * Math.Pow(Math.Abs(p.X) / .19, 2), 0); }), Spun(14, Tint, (.108, .012), (.114, .016), (.111, .034), (.104, .036)).Open(), Plume(.230).Tip(-56).Turn(20).Move(.104, .030, -.010)).Tip(-34).Move(0, .216, -.066));
    return m;
  }

  /// <summary>Everything that shines is hers. She has a list.</summary>
  private static Mesh Magpie(double k = 1) {
    var m = Mesh.Of(Ball(.026, Ink, 9, 6).Scale(.86, .92, 1.30).Tip(-24).Lift(.036), Ball(.018, Snow, 8, 5).Scale(1, 1, .8).Move(0, .032, .017), Ball(.0175, Ink, 9, 6).Move(0, .066, .020), Cone(.0062, .028, Ink.Light, 5).Tip(96).Move(0, .064, .033), Torus(.0105, .0030, Gold, 8, 4).Tip(90).Move(0, .050, .054), Hull(Ink.Light, 0, (-.008, .030, -.028), (.008, .030, -.028), (0, .038, -.026), (-.006, .008, -.090), (.006, .008, -.090)));
    foreach (var s in _sides) m.Add(Ball(.0040, Snow, 5, 4).Move(s * .0120, .070, .0310), Hull(Snow, .001, (s * .020, .052, .012), (s * .025, .038, .010), (s * .018, .050, -.014), (s * .022, .036, -.012)), Hull(Navy, .001, (s * .019, .046, -.010), (s * .023, .034, -.008), (s * .008, .036, -.046), (s * .010, .026, -.042)), Tube((s * .008, 0, .002), (s * .008, .016, .002), .0026, Ink, 4));
    return m.Scale(k);
  }

  private static Mesh Pirate() {
    // Black, silent, and it knows every canal. The song is free, the rest isn't.
    var m = Dugout(.72, t => (.080 * Math.Pow(Math.Max(.02, 1 - Math.Pow(Math.Abs(t), 2.4)), .74), .090 + (.130 * Math.Pow(Math.Abs(t), 3.0)), -.052 + (.110 * Math.Pow(Math.Abs(t), 3.4))), Ink, Tint, Walnut, .014, .44, 14, 8);
    m.Add(Plate([(.330, .150), (.352, .140), (.384, .220), (.392, .300), (.372, .338), (.346, .346), (.352, .322), (.362, .296), (.352, .286), (.374, .278), (.350, .262), (.370, .254), (.346, .240), (.364, .230), (.340, .214)], .014, Steel, .003).Turn(-90));
    m.Add(Tube(Curve(3, (0, .200, -.344), (0, .280, -.378), (0, .312, -.340), (0, .280, -.318)), [.020, .019, .018, .016, .014, .012, .010, .008, .006, .002], Ink, 6));
    m.Add(Units.Mast(.62, .016).Move(0, .06, -.150), Units.Yard(.38).Move(0, .626, -.138), Units.Sail(.36, .340, .050, Ink).Move(0, .282, -.130), Pennant(.16, .08).Move(.006, .676, -.150));
    // The only honest portrait of him.
    var mask = Layer([(0, .020), (.040, .040), (.088, .052), (.134, .078), (.122, .030), (.106, -.018), (.070, -.040), (.030, -.030), (0, -.004), (-.030, -.030), (-.070, -.040), (-.106, -.018), (-.122, .030), (-.134, .078), (-.088, .052), (-.040, .040)], .005, Tint, 0, back: true).Refine(.05);
    foreach (var s in _sides) mask.Add(Layer([(s * .030, .002), (s * .056, .022), (s * .088, .020), (s * .078, -.008), (s * .050, -.014)], .008, Cream.Light, 0), Layer(Circle(.0085, 7), .0095, Ink, 0).Move(s * .060, .004, 0));
    m.Add(mask.Move(0, .224, .0015).OnSail(.36, .340, .050).Move(0, .282, -.130));
    foreach (var x in (double[])[-.130, -.050, .034, .118]) m.Add(Hull(Ink, .002, (x - .034, .288, -.106), (x + .034, .288, -.106), (x, .226, -.112), (x - .03, .292, -.120), (x + .03, .292, -.120)));
    m.Add(Magpie(1.05).Turn(30).Move(-.134, .636, -.138));
    // The captain's cape is as black as everything else, and has the only warm lining on board.
    V3 left = (.196, .236, .096);
    var captain = Mesh.Of(Lathe(12, Ink, .006, (.128, 0), (.112, .150), (.110, .240), (.086, .300), (.054, .336)).Front(Tint, 22, .02, .30), Dagged(.138, .262, .056, .338, 8, Tint, .010, .30), Arm((-.092, .276, 0), Mirrored(_steer), .033, Ink), Arm((.092, .276, 0), left, .033, Ink), Fox().Move(-_center).Tip(-12).Move(_center).Move(0, .332, 0)).Scale(.60);
    m.Add(captain.Move(0, .070, .110), Tube([(.128, -.030, .236), (.1176, .2116, .1676), (.110, .380, .120)], [.0085], Birch, 6));
    return m.Add(Tube(Curve(3, (0, .070, -.080), (.034, .060, -.150), (.050, .110, -.190), (.040, .170, -.180)), [.016, .024, .030, .034, .036, .036, .032, .024, .012, .002], Terracotta, 7).Repaint((c, _, p) => c.Y > .138 ? Cream.Light : p));
  }

  private static Mesh Explorer() {
    // Looking for the poor. The trail is so that they can find him.
    V3 right = (-.188, .216, .112), left = (.112, .352, .104);
    var m = Mesh.Of(Body(.96, tail: false).Lift(-.042 + .014), Tail((0, .100, -.096), .90, -1), Arm((-.100, .298, 0), right, .033), Arm((.100, .298, 0), left, .033));
    // It was in a church. He left a note.
    var light = Mesh.Of(Lathe(9, Brass, .002, (.036, -.216), (.036, -.206), (.013, -.194), (.011, -.040), (.018, -.032), (.011, -.024), (.010, .180), (.020, .190), (.011, .200), (.010, .250), (.018, .258), (.015, .270)), Candle(.052, .0105).Lift(.266));
    foreach (var s in _sides) light.Add(Tube(Curve(3, (0, .200, 0), (s * .036, .186, 0), (s * .058, .206, 0), (s * .060, .238, 0)), [.0065], Brass, 5), Lathe(8, Brass, 0, (.010, .232), (.019, .242), (.014, .250)).Move(s * .060, 0, 0), Candle(.044, .0095).Move(s * .060, .246, 0));
    m.Add(light.Tip(-4).Roll(5).Move(right));
    // The sack is larger than he is, and it has a hole.
    var sack = Mesh.Of(Lathe(12, Sand, 0, (.080, -.150, Sand.Shade), (.128, -.110, Sand), (.142, -.030), (.120, .060), (.070, .126), (.034, .152)).Smooth(false).Whittle(.008, 6), Lathe(9, Tint, 0, (.032, .144), (.044, .152), (.032, .160)).Open().Smooth(false), Lathe(9, Sand.Light, 0, (.030, .154), (.054, .200), (.044, .198), (0, .176)).Smooth(false).Whittle(.004, 4));
    sack.Add(Plate([(-.032, -.030), (.030, -.034), (.034, .030), (-.028, .032)], .008, Tint, .001).Turn(176).Move(-.030, -.020, -.139), Lathe(8, Ink, 0, (.022, 0), (.022, .003)).Smooth(false).Tip(-90).Tip(-20).Move(.052, -.104, -.1210));
    m.Add(sack.Tip(-14).Roll(-10).Move(.030, .216, -.196));
    foreach (var (x, y, z) in ((double, double, double)[])[(.084, .100, -.338), (.088, .056, -.346), (.080, .012, -.340)]) m.Add(Coin(.0165).Tip(70).Turn(y * 900).Move(x, y, z));
    m.Add(Coins(0, (.108, -.300), (.052, -.310), (.090, -.250)), Hull(Sand, .003, (.100, .366, .086), (.128, .362, .078), (.104, .340, .092), (.130, .338, .084), (.090, .372, -.030), (.066, .352, -.024), (.062, .380, -.060), (.092, .388, -.070)));
    return m;
  }

  // At home --------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // Nobody has ever found the hideout. People keep asking the tree with the hood on, and it doesn't know anything.
    Paint bark = Mud;
    var m = Mesh.Of(Lathe(12, Olive, .005, (.224, 0), (.212, .016)).Smooth(false), Lathe(12, bark, .008, (.168, .012, bark.Shade), (.140, .050, bark), (.124, .110), (.120, .190), (.130, .262), (.126, .290)).Smooth(false).Whittle(.004, 4).Repaint((c, _, p) => (int)Math.Floor((Math.Atan2(c.X, c.Z) / Math.Tau * 12) + 12) % 3 == 0 ? p.Up : p));
    foreach (var a in (double[])[-14, 102, 150, 200, 250, 305]) m.Add(Hull(bark, .006, (-.028, .012, .110), (.028, .012, .110), (-.014, .104, .104), (.014, .104, .104), (-.016, .012, .204), (.016, .012, .204), (0, .028, .196)).Turn(a));
    // It was born without a mask, so they have had one made.
    m.Add(Lathe(16, Ink, .003, (.120, .170), (.1345, .177), (.1385, .262), (.128, .270)).Smooth(false).Open());
    foreach (var a in (double[])[22, 68]) m.Add(Mesh.Of(Lathe(10, Cream, .002, (.030, 0), (.029, .010)).Smooth(false).Scale(1, 1, 1.18), Lathe(10, GlowWindow, 0, (.0235, 0), (.0235, .0130)).Smooth(false).Scale(1, 1, 1.18), Lathe(8, Walnut, 0, (.0085, 0), (.0085, .0145)).Scale(1, 1, 1.3).Move(0, 0, -.004)).Scale(1.10, 1, 1.10).Tip(90).Move(0, .2185, .1300).Turn(a));
    // The hood: it keeps the rain out, and everybody's name in.
    m.Add(Dagged(.170, .306, .124, .352, 12, Tint, .014, .40), Tube(Curve(3, (0, .330, 0), (0, .420, -.006), (0, .500, -.040), (0, .528, -.104), (0, .492, -.150)), [.142, .128, .112, .095, .079, .064, .051, .040, .030, .021, .013, .007, .002], Tint, 12).Turn(45), Lathe(12, Straw, 0, (.118, .346), (.1375, .352), (.1345, .364), (.116, .370)).Open().Smooth(false));
    m.Add(Plume(.240).Tip(-10).Roll(-30).Move(.070, .356, .086).Turn(38));
    foreach (var s in _sides) m.Add(Lathe(10, Stone, .004, (.040, 0), (.046, .011), (.042, .024)).Smooth(false).Tip(90).Scale(1, 1.12, 1).Add(Lathe(10, Snow, 0, (.029, .018), (.027, .0290)).Smooth(false).Tip(90).Scale(1, 1.12, 1)).Roll(s * -34).Tip(-8).Move(s * .098, .446, .026).Turn(45));
    // A door between the roots, and a tail on the other side that must belong to somebody.
    m.Add(Cities.Arch(.064, .100, Oak, Walnut).Tip(-10).Move(0, .014, .1540).Turn(45), Lathe(8, GlowWindow, 0, (.011, 0), (.011, .014)).Tip(80).Move(0, .078, .1500).Turn(45), Ball(.0070, Brass, 6, 4).Move(.018, .056, .1660).Turn(45));
    m.Add(Tube(Curve(3, (0, .330, -.110), (0, .276, -.176), (.008, .160, -.196), (.020, .080, -.222), (.024, .104, -.262)), [.022, .028, .034, .038, .041, .043, .044, .044, .043, .040, .034, .024, .002], Stone, 8).Smooth(false).Banded(8, Stone, Stone, Ink).Turn(45));
    // A gallery for those who are on duty, and what came in this week.
    var ladder = new Mesh();
    foreach (var s in _sides) ladder.Add(Tube((s * .017, .014, .206), (s * .015, .196, .136), .0052, Birch, 5));
    for (var i = 0; i < 6; i++) ladder.Add(Block(.034, .0060, .0070, Birch.Light, 0).Move(0, .040 + (i * .027), .1960 - (i * .0104)));
    m.Add(ladder.Turn(84), Chest(.52).Turn(18).Move(-.004, .015, .186), Sack(.030, .064, Sand).Move(.188, .015, .002), Sack(.024, .052, Birch).Move(.180, .015, -.048), Coins(.016, (.066, .196), (.196, .066)));
    foreach (var (a, y) in ((double, double)[])[(4, .150), (86, .150)]) m.Add(Tube([(0, y + .026, .118), (0, y + .034, .150), (0, y + .022, .160)], [.0045], Iron, 4).Turn(a), Lathe(6, GlowFire, 0, (.009, y - .010), (.012, y + .012)).Smooth(false).Move(0, 0, .160).Turn(a), Lathe(6, Iron, 0, (.016, y + .010), (.004, y + .024), (0, y + .025)).Smooth(false).Move(0, 0, .160).Turn(a));
    return m;
  }

  public override Mesh House() {
    // The tenant isn't at home. He says so himself.
    var m = Mesh.Of(Lathe(10, Olive, .003, (.122, 0), (.114, .010)).Smooth(false));
    const int staves = 14;
    m.Add(Lathe(staves, Oak, 0, (.080, .008), (.096, .060), (.100, .092), (.094, .140), (.086, .164, Oak.Edge), (.078, .165, Ink), (.074, .140, Ink), (0, .140, Ink)).Smooth(false).Repaint((c, n, p) => p.Ramp == Oak.Ramp && Math.Abs(n.Y) < .6 && (int)Math.Floor((Math.Atan2(c.X, c.Z) / Math.Tau * staves) + staves) % 2 == 0 ? Oak.Light : p));
    foreach (var (r, y) in ((double, double)[])[(.0905, .030), (.0975, .138)]) m.Add(Lathe(staves, Iron, 0, (r - .006, y - .008), (r + .002, y - .007), (r + .002, y + .007), (r - .006, y + .008)).Open().Smooth(false));
    // The roof is a lid, and it's never quite closed.
    m.Add(Mesh.Of(Dagged(.124, -.006, .076, .040, 9, Tint, .008, .40), Spun(18, Tint, (.088, .034), (.040, .068), (.012, .084, Straw), (.015, .094), (0, .098)).Smooth(false), Lathe(12, Walnut, 0, (.098, .000), (.098, .006)).Smooth(false)).Tip(-13).Turn(45).Move(0, .1885, 0));
    foreach (var s in _sides) m.Add(Ball(.0125, Snow, 8, 5).Scale(1, 1.2, .6).Move(s * .021, .1745, .0760).Turn(45), Ball(.0078, Ink, 7, 4).Scale(1, 1.3, .6).Move(s * .020, .1745, .0830).Turn(45), Ball(.0110, Ink, 7, 5).Move(s * .044, .1660, .0790).Turn(45));
    m.Add(Cities.Arch(.044, .080, Mud, Walnut).Move(0, .008, .0930), Lathe(8, GlowWindow, 0, (.0085, 0), (.0085, .0140)).Tip(90).Move(0, .064, .0920), Lathe(8, Iron, .001, (.0225, 0), (.0225, .008)).Tip(90).Turn(90).Move(.0935, .088, 0), Lathe(8, GlowWindow, 0, (.0170, 0), (.0170, .0105)).Tip(90).Turn(90).Move(.0935, .088, 0));
    // The tap still works.
    return m.Add(Tube([(.072, .038, .044), (.108, .044, .064)], [.0060], Brass, 6), Tube((.105, .044, .062), (.105, .030, .062), .0050, Brass, 5), Block(.016, .005, .005, Brass, 0).Turn(-60).Move(.101, .0505, .060), Tail((0, .172, -.074), .34));
  }
}
