using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Units;

namespace ModelForge.Models.Special;

/// <summary>
/// Below the light. Down there nobody has ever seen a color, so they bring their own lamp. Whatever sinks belongs to them: that's the law, it's their law, and
/// lately things haven't been sinking fast enough.
/// </summary>
public sealed class Aquarion() : Edition("aquarion") {
  // The people of the deep -----------------------------------------------------------------------------------------------------------------

  private static readonly Paint _skin = Teal.Shade, _pale = SkinTide;

  /// <summary>Spots of light along a side, as fish have them that want to be found by the right ones.</summary>
  private static Mesh Lights(double r, params V3[] at) {
    var m = new Mesh();
    foreach (var p in at) m.Add(Ball(r, Neon.Light, 6, 4).Move(p));
    return m;
  }

  /// <summary>The same for a body whose side isn't quite where one thinks.</summary>
  private static Mesh Lights(double r, Mesh body, params V3[] near) => Lights(r, [.. near.Select(body.Closest)]);

  /// <summary>A stalk with a lamp at its end.</summary>
  private static Mesh Lure(double k, params V3[] through) {
    var path = Curve(4, through);
    return Mesh.Of(Tube(path, [.. path.Select((_, i) => k * (.011 - (.005 * i / path.Length)))], _skin, 6), Ball(k * .027, Neon.Light, 10, 7).Move(path[^1]), Hull(Tint, .001, path[^1] + new V3(0, k * .050, 0), path[^1] + new V3(-k * .013, k * .012, 0), path[^1] + new V3(k * .013, k * .012, 0), path[^1] + new V3(0, k * .012, -k * .013), path[^1] + new V3(0, k * .012, k * .013)));
  }

  /// <summary>Skin between spines, opened like a fan. It stands up from the origin, and looks towards +Z.</summary>
  private static Mesh Fin(double spread, double h, int spines, Paint skin, double thick = .014) {
    var (outline, bones) = (new List<(double, double)> { (-h * .15, 0), (h * .15, 0) }, new Mesh());
    (double X, double Y) At(double u, double k) { var (sin, cos) = Math.SinCos(-u * spread * Math.PI / 360); return (sin * h * k * (1 - (.28 * u * u)), cos * h * k * (1 - (.28 * u * u))); }
    for (var i = 0; i < spines; i++) {
      var u = (2.0 * i / (spines - 1)) - 1;
      var tip = At(u, 1);
      outline.Add(tip);
      bones.Add(Tube((0, .006, 0), (tip.X * .985, tip.Y * .985, 0), thick * .47, skin.Shade, 5, thick * .40));
      if (i + 1 < spines) outline.Add(At(u + (1.0 / (spines - 1)), .84));
    }
    return Mesh.Of(Plate([.. outline], thick, skin, .003), bones);
  }

  private static Mesh Face(bool lamp = true) {
    var m = Ball(R, _skin, 18, 12).Scale(1.03, .98, 1).Move(_center);
    m.Stencil(p => p.Z < -.05 ? .030 - p.Y : .036 + (p.Z * .12) - p.Y, _ => _pale);
    m.Stencil(p => p.Z < .02 ? -1 : Oval(p.X, p.Y - .062 + (p.X * p.X * 2.6), .104, .021), _ => Ink);
    // Large eyes, because there is so little to see, and heavy lids, because it isn't worth it.
    foreach (var s in _sides) {
      m.Add(Pin(Ball(.037, Straw.Light, 12, 8).Scale(1, 1.04, .52), s * 31, 17, R - .001), Pin(Ball(.0175, Ink, 9, 6).Scale(.9, 1.15, .5), s * 28, 14, R + .0125), Pin(Ball(.0055, Snow.Edge, 5, 4), (s * 28) + 2.6, 18, R + .0205));
      m.Add(Pin(Ball(.0405, _skin.Light, 12, 8).Scale(1, .62, .62), s * 31.5, 28, R - .0035));
      m.Add(Fin(118, .128, 4, Tint).Roll(s * -80).Turn(s * 32).Move(s * .120, .112, -.006), Lights(.0080, On(s * 58, 6, R + .003), On(s * 64, -5, R + .003), On(s * 66, -17, R + .003)));
    }
    // A jaw that other families would hide.
    var jaw = Curve(4, (-.120, .012, .046), (-.092, .022, .112), (0, .034, .152), (.092, .022, .112), (.120, .012, .046));
    m.Add(Tube(jaw, [.. jaw.Select((_, i) => .017 + (.012 * Math.Sin(Math.PI * i / (jaw.Length - 1.0))))], _skin.Light, 9));
    for (var i = -4; i <= 4; i++) { var at = jaw[(jaw.Length / 2) + (int)Math.Round(i * jaw.Length * .088)]; m.Add(Cone(.0085, i % 2 == 0 ? .056 - (Math.Abs(i) * .004) : .032, Cream.Light, 5).Tip(-5).Roll(i * 2.5).Move(at + new V3(0, .016, .002))); }
    // A fin over the top, in the color of whoever they swim for.
    m.Add(Bowl(Tint, 40, .010, 16, .004, 14), Fin(128, .150, 6, Tint, .018).Turn(90).Tip(-20).Move(0, .200, -.046));
    return lamp ? m.Add(Lure(1.1, (0, .240, .050), (0, .345, .080), (0, .378, .160), (0, .330, .212))) : m;
  }

  public override Mesh Head() => Face();

  /// <summary>From the belt down there's an eel. It lies in a coil and lifts the end of its tail, on the right-hand side.</summary>
  private static Mesh Coil() {
    var path = Curve(4, (0, .245, -.004), (0, .160, .002), (.014, .106, .034), (-.040, .082, .108), (-.128, .078, .086), (-.172, .096, .000), (-.192, .150, -.048), (-.200, .204, -.052));
    double[] thick = Taper(path.Length, .090, .108, .104, .082, .064, .046, .030, .012);
    var m = Tube(path, thick, _skin, 13);
    m.Stencil(p => Wax.Along(path, p) is var (at, off) && at > .26 ? -.38 - off.Unit.Y : -1, _ => _pale);
    m.Stencil(p => Wax.Along(path, p) is var (at, off) && at is > .30 and < .985 ? off.Unit.Y - .60 : -1, _ => Tint);
    for (var i = 11; i < path.Length - 5; i += 2) { var side = path[i + 1] - path[i - 1]; m.Add(Lights(.0092, path[i] + (new V3(-side.Z, 0, side.X).Unit * (thick[i] * .985)) + new V3(0, .004, 0))); }
    return m.Add(Fin(112, .118, 4, Tint).Roll(12).Turn(20).Move(path[^1] + new V3(0, -.018, 0)));
  }

  private static Mesh Bust(double wide = 1) => Mesh.Of(Lathe(14, Tint, .007, (.096 * wide, .206, Mud), (.102 * wide, .232, Tint), (.114 * wide, .304), (.084 * wide, .366, _skin), (.050, .394)), Lights(.0100, (-.034, .292, .107), (0, .280, .113), (.034, .292, .107)));
  private static Mesh Reach(V3 shoulder, V3 hand, double r = .034, Paint? sleeve = null) => Limb(shoulder, hand, sleeve ?? _skin, _pale, r);
  private static readonly V3 _neck = (0, .390, 0);

  /// <summary>What settles on everything that stays down there for more than a week.</summary>
  private static Mesh Barnacles(int seed, params V3[] at) {
    var (m, dice) = (new Mesh(), new Dice(seed));
    foreach (var p in at) { var r = dice.Range(.009, .015); m.Add(Lathe(6, Granite, 0, (r, -.004), (r * .55, r * .95, Ink), (0, r * .70)).Smooth(false).Aim((p - new V3(0, p.Y * .9, 0)).Unit).Move(p)); }
    return m;
  }

  private static Mesh Weed(double h, Paint? paint = null, double lean = 14) => Mesh.Of(Plate(Petal(.022, h, .4), .008, paint ?? Pine, .002).Tip(lean), Plate(Petal(.018, h * .72, .4), .008, Moss.Shade, .002).Tip(-lean * .8).Turn(60)).Wind(p => Math.Clamp(p.Y / h, 0, 1) * .8);

  private static Mesh Mermaid() {
    // The saber went down with an admiral. The wheel went down because of him.
    V3 right = (-.196, .258, .088), left = (.168, .238, .112);
    var saber = Mesh.Of(Plate([(-.020, .03), (.018, .03), (.030, .140), (.024, .230), (-.012, .320), (-.014, .230), (-.012, .120)], .020, Steel.Shade, .007), Torus(.030, .008, Brass, 10, 5).Scale(1, 1, 1.3).Tip(90).Roll(8).Move(.022, -.004, 0), Block(.080, .018, .034, Brass, .005).Lift(.030), Peg(.0135, .062, Walnut, 0, 7).Lift(-.032), Barnacles(3, (.026, .120, .010), (-.012, .180, .010), (.012, .240, -.010)));
    var wheel = Mesh.Of(Lathe(16, Tint, .005, (.080, -.004), (.080, .010), (.020, .018)).Tip(90), Hoop(.100, .022, .022, Oak).Tip(90), Lathe(10, Brass, .003, (.024, .008), (.022, .026), (0, .030)).Tip(90));
    for (var i = 0; i < 8; i++) wheel.Add(Mesh.Of(Lathe(6, Oak.Light, 0, (.0075, .010), (.0065, .092), (.0105, .108), (.0085, .130), (0, .134))).Roll(i * 45).Move(0, 0, .012));
    return Mesh.Of(Stand(), Coil(), Bust(), Reach((-.104, .334, 0), right), Reach((.104, .334, 0), left), saber.Tip(-2).Roll(15).Move(right), wheel.Turn(18).Tip(-4).Move(left + new V3(.018, .004, .032)));
  }

  private static Mesh Archer() {
    V3 right = (-.176, .240, .110), left = (.198, .286, .118);
    var m = Mesh.Of(Stand(), Coil(), Bust(.96), Reach((-.100, .334, 0), right, .032), Reach((.100, .334, 0), left, .032));
    // The bow is a rib. Of a ship, or of a whale; it was dark, and nobody has asked.
    m.Add(Bow(.48, Birch, Neon.Light).Turn(72).Move(left + new V3(-.008, 0, -.007)), Barnacles(5, left + new V3(.040, .110, .012), left + new V3(.034, -.130, .010), left + new V3(.026, -.150, .014)));
    foreach (var s in _sides) m.Add(Torus(.013, .005, Mud, 8, 4).Move(left + new V3(-.048, s * .216, -.020)));
    m.Add(Mesh.Of(Lathe(6, Ink, 0, (.0040, -.020), (.0085, .040), (.0065, .180), (0, .310)), Ball(.012, Neon.Light, 7, 5).Lift(.270), Plate(Petal(.040, .056), .008, Tint, .002).Lift(-.024), Plate(Petal(.040, .056), .008, Tint.Light, .002).Turn(90).Lift(-.024)).Tip(62).Turn(-18).Move(right + new V3(0, 0, -.045)));
    // Spines of an urchin, in an urchin.
    var urchin = Mesh.Of(Ball(.060, Plum.Shade, 10, 7).Scale(1, .92, 1));
    var dice = new Dice(11);
    for (var i = 0; i < 30; i++) { var way = dice.Direction(); if (way.Z < .50) urchin.Add(Lathe(5, i % 3 == 0 ? Plum.Light : Plum, 0, (.0070, .040), (0, dice.Range(.092, .124))).Aim(way)); }
    return m.Add(Torus(.1115, .0095, Mud, 18, 5).Scale(1, 1.35, 1).Roll(-40).Move(0, .288, 0), urchin.Move(-.022, .296, -.150));
  }

  private static Mesh Defender() {
    V3 right = (-.200, .240, .078), left = (.120, .244, .118);
    var m = Mesh.Of(Stand(), Coil(), Bust(1.08), Reach((-.110, .324, 0), right, .034), Reach((.110, .324, 0), left, .036));
    foreach (var s in _sides) m.Add(Lathe(7, Granite, .004, (.052, 0), (.030, .036), (.014, .052, Ink), (0, .046)).Smooth(false).Roll(s * -58).Move(s * .106, .320, 0));
    // A harpoon that somebody has lost, on a rope that somebody has let go.
    m.Add(Mesh.Of(Peg(.0125, .535, Walnut, 0, 7).Lift(-.195), Plate([(-.010, 0), (.010, 0), (.010, .070), (.034, .060), (0, .150), (-.034, .060), (-.010, .070)], .020, Steel.Shade, .006).Lift(.330), Torus(.016, .006, Cream.Shade, 8, 4).Lift(.318), Torus(.016, .006, Cream.Shade, 8, 4).Lift(.304), Tube(Curve(3, (.014, .310, .004), (.050, .200, .020), (.030, .090, .030), (.012, .020, .012)), [.0052], Cream.Shade, 5)).Tip(-3).Roll(4).Move(right));
    // The lid of a chest. What was in it is on it now, because gold holds rather well.
    var lid = new Mesh();
    var arch = new List<(double, double)>();
    for (var i = 0; i <= 8; i++) { var (sin, cos) = Math.SinCos(i * Math.PI / 8); arch.Add((cos * .134, sin * .072)); }
    lid.Add(Plate([.. arch], .340, Tint, .008).Tip(90));
    foreach (var y in (double[])[-.158, 0, .158]) lid.Add(Plate([.. arch.Select(p => (p.Item1 * 1.050, p.Item2 * 1.09))], .032, y == 0 ? Tint.Shade : Iron, .004).Tip(90).Move(0, y, 0));
    lid.Add(Block(.272, .356, .020, Walnut, .006).Move(0, 0, -.004), Plate([(-.034, .036), (.034, .036), (.034, -.010), (0, -.044), (-.034, -.010)], .018, Brass, .005).Move(0, .004, .084), Lathe(8, Ink, 0, (.0090, 0), (.0090, .010)).Tip(90).Move(0, .010, .086), Block(.007, .020, .010, Ink, 0).Move(0, -.008, .089));
    foreach (var (x, y, a) in ((double, double, double)[])[(-.066, .090, 20), (.062, .076, -30), (-.052, -.082, 50), (.080, -.092, 10), (.014, -.108, -20)]) lid.Add(Lathe(10, Gold, .003, (.021, 0), (.021, .008)).Smooth(false).Tip(90).Turn(x * 480).Roll(a * .2).Move(x, y, (.072 * Math.Sqrt(Math.Max(0, 1 - Math.Pow(x / .134, 2)))) - .002));
    lid.Add(Barnacles(9, (-.096, .040, .052), (-.104, .022, .046), (.104, -.030, .046)), Weed(.090).Tip(176).Move(.092, .172, .050), Weed(.070).Tip(178).Move(-.080, -.166, .052));
    return m.Add(lid.Turn(12).Tip(-5).Move(.078, .246, .166));
  }

  /// <summary>Two arms, a ring, and the wish to stay where it is. Origin in the grip, a third of the way up from the ring.</summary>
  private static Mesh Anchor(double h) {
    var m = Mesh.Of(Lathe(8, Iron, .005, (.018, -h * .22), (.021, h * .50), (.026, h * .76)), Torus(.030, .009, Iron.Light, 10, 5).Tip(90).Move(0, -h * .28, 0), Block(.170, .026, .028, Walnut, .007).Move(0, -h * .13, 0));
    var arms = Curve(4, (-h * .30, h * .50, 0), (-h * .22, h * .70, 0), (0, h * .80, 0), (h * .22, h * .70, 0), (h * .30, h * .50, 0));
    m.Add(Tube(arms, [.. arms.Select((_, i) => .015 + (.012 * Math.Sin(Math.PI * i / (arms.Length - 1.0))))], Iron, 7));
    foreach (var s in _sides) m.Add(Hull(Iron.Light, .005, (s * h * .30, h * .42, 0), (s * h * .225, h * .56, -.022), (s * h * .225, h * .56, .022), (s * h * .335, h * .56, -.020), (s * h * .335, h * .56, .020), (s * h * .28, h * .62, 0)));
    return m;
  }

  private static Mesh Swordsmaid() {
    V3 right = (-.194, .262, .100), left = (.150, .214, .110);
    var m = Mesh.Of(Stand(), Coil(), Lathe(12, Iron, .007, (.100, .206, Mud), (.110, .236, Iron), (.124, .304), (.090, .366, _skin), (.05, .394)), Lights(.0100, (-.036, .296, .115), (0, .284, .122), (.036, .296, .115)), Reach((-.112, .324, .006), right, .037), Reach((.112, .324, .006), left, .037));
    foreach (var s in _sides) m.Add(Lathe(8, Granite, .005, (.066, 0), (.050, .030, Granite.Light), (.036, .046, Granite), (.018, .064, Ink), (0, .056)).Smooth(false).Roll(s * -54).Move(s * .112, .318, 0), Barnacles(20 + s, (s * .160, .330, .050), (s * .172, .310, .030)));
    // A flag that nobody has come back for.
    m.Add(Hull(Tint, .010, (-.088, .356, -.052), (.088, .356, -.052), (-.074, .366, -.096), (.074, .366, -.096), (-.150, .190, -.110), (.150, .200, -.110), (-.140, .190, -.150), (.140, .200, -.150)));
    for (var i = 0; i < 6; i++) m.Add(Plate(Petal(.060, .110 + (i % 2 * .034), .35), .015, i % 2 == 0 ? Tint : Tint.Shade, .004).Tip(174).Move(-.122 + (i * .049), .204, -.130).Wind(p => Math.Clamp((.2 - p.Y) * 6, 0, 1)));
    // Ships carry these around for years without ever thinking of the obvious.
    return m.Add(Mesh.Of(Anchor(.490), Barnacles(31, (.022, .100, .012), (-.020, .200, .012), (.090, .344, .016)), Weed(.100).Tip(178).Move(-.128, .262, .010), Tube(Curve(3, (0, -.150, .010), (.050, -.170, .040), (.080, -.090, .060), (.040, -.040, .050)), [.0060], Cream.Shade, 5)).Turn(-52).Tip(-2).Roll(12).Move(right));
  }

  private static Mesh Siren() {
    V3 right = (-.202, .266, .092), left = (.188, .276, .110);
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .007, (.128, .092, Tint.Shade), (.134, .116, Tint), (.108, .206), (.100, .290), (.082, .362, _skin), (.050, .394)).Front(_pale, 18, .10, .35));
    // Her skirt has never been washed ashore: it's a jellyfish, and it's still in a good mood.
    for (var i = 0; i < 12; i++) m.Add(Tube(Curve(2, (0, .110, .122), (0, .070, .150), (0, .046, .140 + (i % 3 * .022))), [.020, .016, .012, .008, .003], i % 2 == 0 ? Tint : Tint.Light, 6).Turn(i * 30), Lights(.0085, new V3(0, .126, .131).Rotate((0, 1, 0), (i * 30) + 15)));
    foreach (var (at, s) in ((V3, int)[])[(right, -1), (left, 1)]) m.Add(Tube([(s * .096, .328, 0), V3.Lerp((s * .096, .328, 0), at, .45) + new V3(0, .004, 0), V3.Lerp((s * .096, .328, 0), at, .90)], [.034, .042, .058], Tint.Shade, 9), Ball(.032, _pale, 9, 6).Move(at));
    // The lantern of a ship that saw her light and thought that it was the harbor.
    m.Add(Mesh.Of(Peg(.0145, .54, Walnut, .003, 7).Lift(-.216), Tube(Curve(3, (0, .318, 0), (0, .404, .010), (0, .412, .076)), [.0125, .012, .0115, .011, .0105, .010, .009], Iron, 6), Torus(.012, .0045, Brass, 8, 5).Tip(90).Move(0, .398, .080),
      Lathe(8, Brass, .003, (.036, .262), (.042, .274), (.014, .278)).Smooth(false).Move(0, 0, .080), Lathe(8, Neon.Light, 0, (.026, .276), (.032, .310), (.026, .342), (0, .343)).Smooth(false).Move(0, 0, .080), Lathe(8, Brass, .003, (.044, .340), (.036, .356), (.012, .380), (0, .384)).Smooth(false).Move(0, 0, .080), Barnacles(41, (.014, .080, .006), (-.012, .110, .010))).Turn(-26).Move(right));
    // Somebody's last letter. She answers all of them.
    m.Add(Peg(.0065, .070, Birch, 0, 6).Move(left + new V3(.002, .022, .004)));
    m.Add(Mesh.Of(Lathe(10, Mint, .003, (.030, -.056), (.034, -.050), (.034, .012), (.014, .040), (.013, .066), (.018, .070), (.018, .078)), Lathe(7, Birch, 0, (.0115, .074), (.0125, .096), (0, .098)), Lathe(8, Cream, .002, (.0355, -.032), (.0355, .002))).Roll(-58).Move(left + new V3(.002, .122, .006)));
    return m;
  }

  // What has eyes in it --------------------------------------------------------------------------------------------------------------------

  /// <summary>Where a clam is at so many degrees from the middle of its lip, and so far from its hinge, which is the origin.</summary>
  private static V3 Lip(double r, double deg, double t, double y) { var (sin, cos) = Math.SinCos(deg * Math.PI / 180); return (sin * r * t, y, ((cos * .72) + .80) * r * t * .98); }

  /// <summary>Half of a giant clam: ribbed, with the hinge in the origin, and hollow side down.</summary>
  private static Mesh Valve(double r, bool upper) {
    var m = new Mesh();
    for (var i = 0; i < 7; i++) {
      double a = (i - 3) * 25;
      m.Add(Hull(i % 2 == 0 ? Granite.Light : Granite, upper ? r * .030 : 0, Lip(r, a - 12, .16, 0), Lip(r, a + 12, .16, 0), Lip(r, a - 12.6, 1.00, 0), Lip(r, a + 12.6, 1.00, 0), Lip(r, a, 1.08, 0), Lip(r, a - 11, .30, r * .38), Lip(r, a + 11, .30, r * .38), Lip(r, a - 10, .74, r * .33), Lip(r, a + 10, .74, r * .33), Lip(r, a, .50, r * .52), Lip(r, a, .92, r * .22)));
      if (upper) m.Add(Hull(Tint, 0, Lip(r, a - 7, .30, r * .42), Lip(r, a + 7, .30, r * .42), Lip(r, a, .50, r * .550), Lip(r, a - 7, .74, r * .37), Lip(r, a + 7, .74, r * .37), Lip(r, a, .95, r * .24), Lip(r, a, .60, r * .30)));
    }
    return upper ? m : m.Scale(1, -1, 1).Outward();
  }

  /// <summary>A whole one, open by so many degrees. Its middle is the origin. Somebody is at home, or there's only mother-of-pearl.</summary>
  private static Mesh Clam(double open, bool home = true, double r = .176) {
    V3 Up(V3 p) => p.Rotate((1, 0, 0), -open) + new V3(0, .006, 0);
    var m = Mesh.Of(Valve(r, false), Valve(r, true).Map(Up));
    // Lips. Everybody has some, and theirs show whose they are.
    foreach (var top in (bool[])[false, true]) for (var i = 0; i < 9; i++) { var a = (i - 4) * 19.0; var at = Lip(r, a, .93, top ? .002 : .004); m.Add(Ball(r * .170, i % 2 == 0 ? Tint : Tint.Light, 7, 4).Scale(1, .55, .8).Turn(a).Move(top ? Up(at) : at)); }
    V3[] low = [.. Enumerable.Range(0, 7).Select(i => Lip(r, (i - 3) * 27, .84, -.002)), Lip(r, 0, .10, -.002)], high = [.. Enumerable.Range(0, 7).Select(i => Up(Lip(r, (i - 3) * 27, .84, .000))), Up(Lip(r, 0, .10, .000))];
    // Wide open, one would see that there is nothing between the two.
    if (open > 60) m.Add(Tube((-r * .24, .003, r * .02), (r * .24, .003, r * .02), r * .17, Granite.Shade, 7));
    if (!home) m.Add(Hull(Ink, .002, [.. low, .. low.Select(p => p + new V3(0, .006, 0))]), Hull(Blossom.Light, .002, [.. high, .. high.Select(p => p + (Up((0, 1, 0)) - Up((0, 0, 0))).Unit * -.006)]));
    else {
      m.Add(Hull(Ink.Shade, .003, [.. low, .. high]));
      foreach (var s in _sides) { var at = V3.Lerp(Lip(r, s * 17, .84, 0), Up(Lip(r, s * 17, .84, 0)), .50); m.Add(Ball(r * .128, Neon.Light, 10, 7).Scale(1, 1.2, .5).Turn(s * 12).Move(at + new V3(0, 0, .002)), Ball(r * .052, Ink, 7, 5).Scale(.5, 1.6, .5).Turn(s * 12).Move(at + new V3(0, 0, r * .072))); }
    }
    return m.Move(0, 0, -r * .72);
  }

  private static Mesh Scuba() {
    // It has been a perfectly ordinary clam since the day it moved. There's an octopus that really does this, on two legs and with half a coconut.
    var home = Clam(34).Tip(4).Move(0, .300, 0);
    var m = Mesh.Of(Stand(), home, Barnacles(50, home.Closest((.124, .350, -.070)), home.Closest((.140, .336, -.044)), (-.140, .270, .030)), Weed(.110).Move(-.104, .350, -.070));
    foreach (var s in _sides) {
      m.Add(Tube(Curve(3, (s * .046, .230, .010), (s * .078, .150, s * .034), (s * .066, .070, s * .060), (s * .100, .048, s * .098 + .010)), [.040, .038, .035, .031, .027, .024, .021, .017, .012, .008], Tint, 8));
      m.Add(Tube(Curve(3, (s * .040, .230, -.040), (s * .090, .150, -.090), (s * .100, .058, -.110), (s * .140, .044, -.090)), [.028, .026, .024, .021, .018, .015, .012, .010, .007, .004], Tint.Shade, 7));
      V3 hand = (s * .200, .336, .110);
      m.Add(Tube(Curve(3, (s * .096, .262, .060), (s * .170, .238, .104), (s * .214, .280, .120), hand), [.028, .027, .026, .025, .024, .022, .020, .018, .016, .014], Tint, 7), Dagger().Tip(18).Roll(s * -12).Move(hand));
    }
    return m;
  }

  private static Mesh Octopus() {
    // The pearl of the family.
    var m = Mesh.Of(Stand(), Clam(84, false).Move(0, .136, -.010));
    m.Add(Ball(.094, Tint, 14, 10).Scale(1.04, 1.16, 1.04).Tip(-8).Move(0, .338, .012), Ball(.070, Tint, 11, 7).Scale(1.1, .8, 1).Move(0, .232, .024));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(-.052, .412, .040, .016), (.044, .420, .020, .019), (.004, .440, -.010, .013), (-.044, .406, -.050, .017), (.062, .372, -.040, .014)]) m.Add(Ball(r, Tint.Light, 7, 4).Scale(1, .5, 1).Aim((x, (y - .338) * .8, z - .012)).Move(x, y, z));
    foreach (var s in _sides) m.Add(Ball(.030, Snow, 11, 8).Scale(1, 1.1, .6).Turn(s * 22).Move(s * .044, .318, .098), Ball(.0135, Ink, 8, 6).Scale(1.4, .8, .5).Turn(s * 22).Move(s * .044, .316, .1165), Block(.052, .016, .018, Tint.Shade, .004).Roll(s * -18).Turn(s * 22).Move(s * .044, .352, .104), Lights(.0070, m, (s * .078, .280, .076), (s * .084, .266, .062)));
    foreach (var (a, k) in ((double, double)[])[(36, 1), (-42, 1), (92, .94), (-96, .94)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      m.Add(Tube(Curve(3, (sin * .050, .222, .016 + (cos * .046)), (sin * .126 * k, .190, .010 + (cos * .126 * k)), (sin * .184 * k, .128, .006 + (cos * .184 * k)), (sin * .212 * k, .156, .004 + (cos * .204 * k))), [.029, .028, .027, .025, .022, .019, .015, .012, .009, .005], a > 0 ? Tint : Tint.Shade, 7));
    }
    foreach (var s in _sides) {
      V3 hand = s < 0 ? (-.200, .340, .092) : (.190, .272, .142);
      m.Add(Tube(Curve(3, (s * .060, .238, .040), (s * .134, .222, .092), (s * .194, .272, .110), hand), [.030, .029, .027, .025, .023, .021, .019, .017, .015, .014], Tint, 7), Dagger().Tip(s < 0 ? 30 : 52).Roll(s * -16).Move(hand));
    }
    return m;
  }

  // Animals --------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Handfish() {
    // A fish that doesn't swim but walks, on hands. This isn't a joke. It lives near Tasmania.
    V3 right = (-.206, .206, .118);
    var m = Mesh.Of(Stand(.22), Hull(_skin, .024, (-.110, .110, -.120), (.110, .110, -.120), (-.140, .130, .050), (.140, .130, .050), (-.124, .276, .030), (.124, .276, .030), (-.080, .312, -.050), (.080, .312, -.050), (-.120, .166, .130), (.120, .166, .130), (-.092, .264, .120), (.092, .264, .120), (0, .180, -.170)).Smooth(true),
      Hull(_pale, .014, (-.124, .092, .060), (.124, .092, .060), (-.130, .134, .110), (.130, .134, .110), (-.096, .100, .170), (.096, .100, .170), (-.092, .140, .186), (.092, .140, .186), (0, .136, .200), (0, .092, -.080)), Hull(Ink, .003, (-.112, .140, .110), (.112, .140, .110), (-.092, .172, .146), (.092, .172, .146), (-.086, .144, .180), (.086, .144, .180), (0, .172, .154), (0, .144, .190)));
    for (var i = -4; i <= 4; i++) m.Add(Cone(.0095, .034 + ((Math.Abs(i) + 1) % 2 * .018), Cream.Light, 5).Tip(-6).Move(i * .021, .138, .186 - (i * i * .0016)));
    foreach (var s in _sides) {
      m.Add(Ball(.044, _skin, 11, 8).Move(s * .068, .294, .072), Ball(.036, Straw.Light, 11, 8).Move(s * .070, .302, .092), Ball(.0170, Ink, 8, 6).Scale(1, 1.2, .6).Move(s * .069, .306, .1235), Ball(.0400, _skin.Light, 11, 7).Scale(1, .60, 1).Move(s * .070, .324, .086));
      // Hands. Two of them, and very proud of it.
      m.Add(Tube([(s * .112, .160, .050), (s * .152, .102, .076), (s * .142, .062, .104)], [.036, .030, .026], _skin, 7));
      for (var i = -1; i <= 1; i++) m.Add(Tube([(s * .142, .062, .104), (s * (.142 + (i * .030)), .050, .154 - (Math.Abs(i) * .012))], [.020, .012], _pale, 6));
      m.Add(Tube([(s * .100, .130, -.090), (s * .130, .070, -.120), (s * .134, .050, -.080)], [.028, .022, .014], _skin, 6), Fin(116, .112, 4, Tint).Roll(s * -72).Turn(s * 14).Move(s * .124, .220, -.020));
      m.Add(Lights(.0095, m, (s * .142, .180, .090), (s * .150, .186, .050), (s * .146, .192, .010), (s * .134, .196, -.030)));
    }
    m.Add(Fin(140, .150, 7, Tint, .020).Turn(90).Tip(-12).Move(0, .292, -.040), Fin(120, .130, 5, Tint.Light, .018).Turn(90).Tip(-76).Move(0, .200, -.140), Lure(.95, m.Closest((0, .300, .060)), (0, .384, .100), (0, .430, .160), (0, .400, .206)));
    return m.Add(Tube([(-.120, .206, .040), (-.176, .186, .070), right], [.030, .027, .024], _skin, 7), Ball(.031, _pale, 9, 6).Move(right), Mesh.Of(Peg(.0125, .62, Walnut, 0, 7).Lift(-.170), Tube(Curve(3, (0, .440, 0), (0, .520, 0), (.044, .540, 0), (.060, .490, 0)), [.012, .012, .0115, .011, .010, .009, .008, .006, .002], Iron, 6), Cone(.013, .090, Iron, 6).Lift(.500), Torus(.017, .006, Cream.Shade, 8, 4).Lift(.440)).Tip(-3).Roll(6).Move(right));
  }

  private static Mesh Nautilus() {
    // It has been around for five hundred million years, backwards, and has never been in an accident.
    var m = LongStand(.205, .300);
    V3 middle = (0, .264, -.072);
    const double r = .178;
    V3 P(double deg, double k, double x) { var (sin, cos) = Math.SinCos(deg * Math.PI / 180); return middle + new V3(x, sin * r * k, cos * r * k); }
    // The shell starts behind the hood, goes over the top and once around, and gets wider all the way.
    for (var i = 0; i < 12; i++) {
      double from = 34 + (i * 26), to = from + 26.5, a = .70 + (i * .031), b = .70 + ((i + 1) * .031);
      m.Add(Hull(i % 2 == 0 ? Tint : Cream, .008, P(from, a, -.066 * a), P(from, a, .066 * a), P(to, b, -.066 * b), P(to, b, .066 * b), P(from, a * .74, -.104 * a), P(from, a * .74, .104 * a), P(to, b * .74, -.104 * b), P(to, b * .74, .104 * b), P(from, a * .16, -.112 * a), P(from, a * .16, .112 * a), P(to, b * .16, -.112 * b), P(to, b * .16, .112 * b)));
    }
    foreach (var s in _sides) m.Add(Lathe(10, Tint.Shade, .003, (.032, 0), (.024, .012), (0, .008)).Roll(s * -90).Move(middle + new V3(s * .092, 0, 0)));
    m.Add(Peg(.0135, .070, Birch, 0, 7).Move(0, .040, -.150), Peg(.0135, .070, Birch, 0, 7).Move(0, .040, -.010));
    // Whoever lives in it, and ninety arms, of which one sees nine.
    m.Add(Hull(_pale, .012, (-.076, .170, .072), (.076, .170, .072), (-.080, .268, .080), (.080, .268, .080), (-.056, .178, .150), (.056, .178, .150), (-.060, .256, .144), (.060, .256, .144)), Hull(_skin, .010, (-.090, .262, .040), (.090, .262, .040), (-.070, .300, .050), (.070, .300, .050), (-.066, .256, .160), (.066, .256, .160), (-.056, .274, .140), (.056, .274, .140)));
    foreach (var s in _sides) m.Add(Lathe(12, Straw.Light, .003, (.030, 0), (.027, .012)).Roll(s * -78).Move(s * .072, .222, .108), Ball(.0140, Ink, 8, 6).Scale(.6, 1.1, 1).Move(s * .086, .224, .112));
    foreach (var (x, y, reach, drop) in ((double, double, double, double)[])[(-.050, .194, .062, .070), (-.018, .186, .084, .092), (.018, .186, .078, .086), (.050, .194, .066, .066), (-.036, .216, .096, .040), (.036, .216, .090, .046), (0, .230, .104, .010)]) m.Add(Tube(Curve(3, (x, y, .140), (x * 1.3, y - (drop * .2), .140 + (reach * .6)), (x * 1.6, y - drop, .140 + reach), (x * 1.8, y - (drop * .8), .158 + reach)), [.0150, .0145, .014, .013, .012, .011, .009, .007, .005, .003], Math.Abs(x) > .04 ? _pale.Shade : _pale.Light, 6));
    // Saddle, reins, and a rider.
    V3 right = (-.176, .470, .030), left = (.092, .452, .058);
    m.Add(Hull(Mud, .008, (-.080, .388, -.130), (.080, .388, -.130), (-.080, .388, .000), (.080, .388, .000), (-.056, .428, -.130), (.056, .428, -.130), (-.050, .418, -.010), (.050, .418, -.010)), Hull(Tint, .006, (-.112, .330, -.110), (.112, .330, -.110), (-.112, .330, -.024), (.112, .330, -.024), (-.070, .408, -.116), (.070, .408, -.116), (-.070, .408, -.018), (.070, .408, -.018)));
    m.Add(Lathe(12, Tint, .006, (.078, .418, Mud), (.080, .438, Tint), (.090, .528), (.066, .582, _skin), (.044, .604)).Move(0, 0, -.062), Lights(.0085, (-.026, .514, .026), (0, .506, .030), (.026, .514, .026)));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .052, .438, -.056), (s * .132, .400, -.020), (s * .150, .310, -.004), (s * .140, .236, .024)), [.044, .043, .041, .039, .036, .032, .027, .022, .017, .010], _skin, 8), Fin(100, .078, 4, Tint).Tip(118).Turn(s * 24).Move(s * .138, .246, .016), Tube(Curve(3, left, (s * .054, .380, .100), (s * .062, .282, .118)), [.0050], Mud, 4));
    return m.Add(Reach((-.078, .546, -.056), right, .030), Reach((.078, .546, -.056), left, .030), Trident(.62, .30).Tip(4).Roll(6).Move(right));
  }

  private static Mesh Crab() {
    // It needed a new shell. The captain wasn't asked.
    var m = Mesh.Of(Hull(_skin, .020, (-.160, .130, -.130), (.160, .130, -.130), (-.190, .170, .040), (.190, .170, .040), (-.150, .120, .140), (.150, .120, .140), (-.130, .236, -.090), (.130, .236, -.090), (-.140, .240, .090), (.140, .240, .090), (-.090, .180, .190), (.090, .180, .190)), Hull(_pale, .010, (-.120, .112, .100), (.120, .112, .100), (-.080, .110, .182), (.080, .110, .182), (-.110, .150, .150), (.110, .150, .150), (0, .150, .200), (0, .100, -.080)));
    foreach (var s in _sides) {
      m.Add(Tube([(s * .053, .196, .138), (s * .062, .292, .196)], [.013, .010], _pale, 6), Ball(.031, Straw.Light, 11, 8).Move(s * .064, .306, .202), Ball(.0145, Ink, 8, 6).Scale(1, 1.2, .6).Move(s * .062, .308, .2290));
      for (var i = 0; i < 4; i++) { var z = -.110 + (i * .060); m.Add(Tube([(s * .160, .170, z), (s * (.300 + (i % 2 * .014)), .300, z * 1.5)], [.027, .022], Tint, 7), Tube([(s * (.300 + (i % 2 * .014)), .300, z * 1.5), (s * (.384 + (i % 2 * .018)), .150, z * 1.9), (s * (.420 + (i % 2 * .016)), .002, z * 2.1)], [.023, .017, .003], i % 2 == 0 ? _skin : _pale, 7), Lights(.0085, (s * (.300 + (i % 2 * .014)), .313, z * 1.5))); }
      // Claws: one for cutting, and one for ringing the bell.
      m.Add(Tube([(s * .150, .180, .110), (s * .270, .200, .190), (s * .280, .290, .290)], [.034, .032, .040], _skin, 8));
      m.Add(Hull(Tint, .012, (s * .226, .280, .260), (s * .334, .280, .260), (s * .220, .390, .294), (s * .338, .380, .294), (s * .242, .300, .340), (s * .322, .300, .340), (s * .262, .470, .350), (s * .290, .500, .330)), Hull(_pale, .008, (s * .240, .310, .334), (s * .302, .310, .334), (s * .248, .340, .380), (s * .292, .340, .380), (s * .266, .430, .396)));
    }
    // The wreck: the back half, which was always the better one.
    var hull = new List<V3[]>();
    for (var i = 0; i <= 5; i++) { double t = i / 5.0, w = .150 + (.050 * Math.Sin(t * Math.PI * .8)), z = -.260 + (t * .330), lift = (1 - t) * (1 - t) * .060; hull.Add([(-w, .420 + lift, z), (-w * 1.02, .360 + lift, z), (-w * .84, .270 + (lift * .5), z), (-w * .30, .226, z), (w * .30, .226, z), (w * .84, .270 + (lift * .5), z), (w * 1.02, .360 + lift, z), (w, .420 + lift, z)]); }
    m.Add(Loft(hull, Walnut).Repaint((c, n, p) => n.Y > .75 ? Oak.Shade : n.Z > .8 ? Ink.Shade : c.Y > .372 && Math.Abs(n.Y) < .5 ? Tint : p));
    foreach (var (x, y, a) in ((double, double, double)[])[(-.150, .400, 24), (-.090, .330, 10), (-.020, .290, -6), (.060, .300, 12), (.130, .360, -20), (.176, .410, -34)]) m.Add(Block(.034, .070, .040, Walnut.Light, .004).Roll(a).Move(x, y, .078));
    m.Add(Box(.280, .110, .130, Mud, .008).Move(0, .440, -.190), Box(.320, .022, .170, Tint, .006).Move(0, .548, -.190));
    foreach (var x in (double[])[-.086, 0, .086]) m.Add(Block(.040, .052, .014, Neon.Light, .003).Move(x, .490, -.258), Block(.052, .064, .008, Walnut, .002).Move(x, .490, -.255));
    // Its sail hasn't seen wind for a hundred years. It makes a good awning, and nobody can look in.
    foreach (var s in _sides) m.Add(Tube((s * .150, .420, .060), (s * .146, .530, .064), .0095, Oak, 6));
    m.Add(Tube((-.176, .530, .064), (.176, .524, .064), .0110, Oak, 6), Plate([(-.150, 0), (.150, 0), (.156, .070), (.150, .190), (-.150, .190), (-.156, .070)], .014, Tint, .004).Tip(-80).Move(0, .536, .070).Repaint((c, _, p) => Math.Abs(c.X) is > .050 and < .098 ? Tint.Light : p));
    for (var i = 0; i < 6; i++) m.Add(Plate(Petal(.056, .060 + (i * 7 % 4 * .013), .3), .013, i is 1 or 4 ? Tint.Light : Tint, .003).Tip(176).Move(-.126 + (i * .050), .536, .074).Wind(p => Math.Clamp((.53 - p.Y) * 8, 0, .8)));
    m.Add(Barnacles(61, (.180, .330, -.060), (.170, .310, -.030), (-.180, .320, -.100), (-.176, .350, -.080), (.150, .290, .020)), Weed(.140).Tip(178).Move(.192, .420, -.020), Weed(.110).Tip(178).Move(-.186, .430, -.080), Weed(.090).Move(-.110, .560, -.220));
    return m.Add(Tube(Curve(3, (.200, .400, -.060), (.216, .330, -.040), (.206, .270, -.030)), [.0065], Iron, 5), Anchor(.170).Turn(90).Move(.208, .148, -.030));
  }

  private static Mesh Angler() {
    // The light is lovely. Everybody who has seen it says so, only not for long.
    var m = Mesh.Of(Hull(_skin, .024, (-.110, -.020, -.180), (.110, -.020, -.180), (-.170, .000, .040), (.170, .000, .040), (-.152, .200, .000), (.152, .200, .000), (-.090, .272, -.050), (.090, .272, -.050), (-.066, .040, -.330), (.066, .040, -.330), (-.050, .170, -.320), (.050, .170, -.320), (-.160, .150, .120), (.160, .150, .120), (-.100, .234, .110), (.100, .234, .110)).Smooth(true), Hull(_skin, .014, (-.050, .050, -.300), (.050, .050, -.300), (-.040, .154, -.300), (.040, .154, -.300), (-.018, .074, -.410), (.018, .074, -.410), (-.016, .128, -.410), (.016, .128, -.410)));
    m.Add(Hull(_skin, .014, (-.150, .130, .080), (.150, .130, .080), (-.128, .160, .200), (.128, .160, .200), (-.090, .228, .160), (.090, .228, .160), (0, .160, .234)), Hull(Crimson.Shade, .004, (-.136, .010, .060), (.136, .010, .060), (-.130, .140, .080), (.130, .140, .080), (-.100, .010, .190), (.100, .010, .190), (-.100, .146, .186), (.100, .146, .186)));
    m.Add(Hull(_pale, .016, (-.160, -.055, .040), (.160, -.055, .040), (-.168, .010, .060), (.168, .010, .060), (-.120, -.050, .230), (.120, -.050, .230), (-.124, .012, .250), (.124, .012, .250), (0, .010, .284), (0, -.046, .260), (-.090, -.030, -.160), (.090, -.030, -.160)));
    for (var i = -4; i <= 4; i++) { double a = i * 19 * Math.PI / 180, x = Math.Sin(a) * .134, z = .120 + (Math.Cos(a) * .140); m.Add(Cone(.0135, .080 - (Math.Abs(i) % 2 * .034), Cream.Light, 5).Tip(-6).Move(x, .008, z)); if (Math.Abs(i) < 4) m.Add(Cone(.0125, .058 - (Math.Abs(i) % 2 * .024), Cream.Light, 5).Tip(180).Move(Math.Sin(a) * .118, .160, .098 + (Math.Cos(a) * .118))); }
    foreach (var s in _sides) {
      m.Add(Ball(.037, Straw.Light, 12, 8).Move(s * .124, .212, .110), Ball(.0165, Ink, 8, 6).Scale(1, 1.1, .7).Turn(s * 40).Move(s * .146, .212, .1375), Ball(.041, _skin.Light, 11, 7).Scale(1, .60, 1).Move(s * .123, .236, .104));
      m.Add(Fin(118, .190, 5, Tint, .018).Roll(s * -84).Turn(s * 30).Move(s * .150, .064, -.060), Lights(.0110, m, (s * .180, .092, .030), (s * .170, .098, -.044), (s * .150, .102, -.120), (s * .124, .106, -.196), (s * .096, .108, -.270)));
    }
    m.Add(Fin(150, .150, 8, Tint, .022).Turn(90).Tip(-16).Move(0, .246, -.090), Fin(120, .120, 6, Tint, .020).Turn(90).Tip(-88).Move(0, .100, -.376));
    return m.Add(Lure(1.7, (0, .250, .040), (0, .400, .080), (0, .444, .210), (0, .356, .300)));
  }

  private static Mesh Jelly() {
    var bell = Lathe(16, Tint, 0, (.200, .090, Tint.Shade), (.232, .120, Tint), (.226, .170, Tint.Light), (.214, .184, Tint), (.180, .270), (.122, .336, Tint.Light), (.070, .358, Tint), (0, .366));
    var m = Mesh.Of(bell, Lathe(16, Ink.Light, 0, (0, .110), (.206, .100), (.206, .096)), Ball(.076, Neon.Light, 12, 8).Scale(1, .7, 1).Move(0, .104, 0));
    for (var i = 0; i < 12; i++) {
      var (sin, cos) = Math.SinCos(i * Math.Tau / 12);
      m.Add(Ball(.036, i % 2 == 0 ? Tint : Tint.Light, 8, 5).Scale(1, .9, .7).Turn(i * 30).Move(sin * .214, .092, cos * .214), Lights(.0125, (sin * .236, .134, cos * .236)));
      if (i % 2 == 0) m.Add(Tube(Curve(3, (sin * .180, .096, cos * .180), (sin * .250, .020, cos * .250), (sin * .290, -.020, cos * .290), (sin * .340, .040, cos * .340)), [.017, .016, .015, .014, .012, .010, .009, .007, .005, .003], _pale.Light, 6), Lights(.0105, (sin * .342, .046, cos * .342)));
    }
    for (var i = 0; i < 4; i++) m.Add(Tube(Curve(2, new V3(0, .100, .040).Rotate((0, 1, 0), 45 + (i * 90)), new V3(0, .020, .100).Rotate((0, 1, 0), 60 + (i * 90)), new V3(0, -.030, .130).Rotate((0, 1, 0), 80 + (i * 90))), [.030, .028, .026, .022, .014], Blossom.Shade, 6));
    // Somebody has found out that it's cheaper than a boat.
    var crab = Mesh.Of(Hull(Coral.Shade, .006, (-.040, 0, -.022), (.040, 0, -.022), (-.046, .016, .006), (.046, .016, .006), (-.030, .030, -.012), (.030, .030, -.012), (-.030, .004, .028), (.030, .004, .028), (-.024, .028, .016), (.024, .028, .016)));
    foreach (var s in _sides) { crab.Add(Tube((s * .012, .026, .016), (s * .014, .050, .022), .0036, Coral.Shade, 4), Ball(.0085, Snow, 7, 5).Move(s * .014, .054, .022), Ball(.0042, Ink, 5, 4).Move(s * .014, .055, .029)); for (var i = 0; i < 3; i++) crab.Add(Tube([(s * .036, .012, -.014 + (i * .014)), (s * .058, .022, -.018 + (i * .018)), (s * .066, -.006, -.020 + (i * .020))], [.0050, .0042, .002], Coral.Shade, 4)); crab.Add(Tube([(s * .036, .014, .018), (s * .054, .036, .034)], [.007, .008], Coral.Shade, 5), Hull(Coral, .002, (s * .046, .034, .028), (s * .064, .034, .030), (s * .044, .060, .036), (s * .058, .064, .036), (s * .054, .040, .046))); }
    return m.Add(crab.Scale(1.25).Turn(24).Move(-.020, .366, .010), Peg(.0040, .130, Birch, 0, 5).Move(.030, .376, -.020), Banner(.070, .050).Move(.032, .448, -.020));
  }

  private static Mesh Blobfish() {
    // It has been voted the saddest animal in the sea, and that was before they tied a cannon to it.
    Paint blob = Blossom.Light;
    V3 middle = (0, .110, .010);
    var body = Mesh.Of(Ball(.200, blob, 18, 12).Scale(1.10, .82, 1.06).Move(middle));
    var m = Mesh.Of(body.Stencil(p => p.Y - .168 - (p.Z * .30), _ => Tint), Ball(.130, blob, 14, 9).Scale(1.05, .80, 1).Move(0, .086, -.170).Stencil(p => p.Y - .100, _ => Tint));
    // A nose that has given up, and a mouth that agrees.
    m.Add(Ball(.050, blob, 12, 8).Scale(1, 1.20, .90).Tip(20).Move(0, .116, .222), Tube(Curve(4, (-.120, .012, .150), (-.066, .030, .192), (0, .040, .206), (.066, .030, .192), (.120, .012, .150)), [.024], Blossom, 7), Tube(Curve(4, (-.126, .000, .152), (-.066, .026, .212), (0, .036, .226), (.066, .026, .212), (.126, .000, .152)), [.0075], Ink, 5));
    foreach (var s in _sides) {
      m.Add(Ball(.034, Snow, 12, 8).Scale(1, 1, .55).Turn(s * 26).Move(s * .092, .150, .190), Ball(.0170, Ink, 9, 6).Scale(1, 1, .5).Turn(s * 26).Move(s * .092, .142, .2065), Ball(.0052, Snow.Edge, 5, 4).Move(s * .094, .152, .216), Block(.078, .022, .030, blob.Shade, .007).Roll(s * -20).Turn(s * 26).Move(s * .094, .184, .186));
      m.Add(Fin(116, .150, 5, Tint).Roll(s * -88).Turn(s * 14).Move(s * .204, .080, -.020), Lights(.0100, (s * .212, .062, .066), (s * .220, .058, .022)));
    }
    // One tear, but it's under water, so nobody has noticed.
    m.Add(Ball(.0120, Sky, 7, 5).Scale(1, 1.5, .6).Move(.112, .106, .198), Fin(120, .140, 5, Tint, .018).Turn(90).Tip(-84).Move(0, .092, -.280));
    foreach (var z in (double[])[-.070, .050]) m.Add(Tube([.. Enumerable.Range(0, 11).Select(i => { var (sin, cos) = Math.SinCos((-100 + (i * 20)) * Math.PI / 180); var k = Math.Sqrt(1 - Math.Pow((z - .010) / .212, 2)); return new V3(sin * .224 * k, .110 + (cos * .168 * k), z); })], [.012], Mud, 6));
    m.Add(Box(.150, .040, .230, Walnut, .008).Move(0, .264, -.020), Mesh.Of(Lathe(12, Iron, .007, (.034, -.150), (.058, -.130, Iron), (.056, -.060, Brass), (.057, -.044, Iron), (.048, .100, Brass), (.049, .114, Iron), (.044, .190), (.056, .204, Brass), (.056, .222, Ink), (.034, .220, Ink), (0, .180, Ink)), Ball(.022, Iron, 8, 5).Lift(-.166)).Tip(64).Move(0, .346, -.030));
    foreach (var s in _sides) m.Add(Lathe(10, Walnut, .004, (.044, 0, Iron), (.044, .022, Walnut), (.014, .030)).Roll(s * -90).Move(s * .070, .312, .040), Lathe(10, Walnut, .004, (.034, 0, Iron), (.034, .022, Walnut), (.012, .030)).Roll(s * -90).Move(s * .070, .302, -.090));
    return m.Add(Ball(.030, Ink.Light, 10, 7).Move(0, .438, .160), Barnacles(71, (.050, .372, .030), (-.050, .360, -.040), (.048, .350, -.060)));
  }

  // Ships, second hand ---------------------------------------------------------------------------------------------------------------------

  private static Mesh Crew(double k) => Mesh.Of(Lathe(14, Tint, .007, (.110, .000, _skin), (.118, .060, Mud), (.106, .160, Mud), (.108, .182, Tint), (.114, .262), (.084, .326, _skin), (.05, .352)), Lights(.0100, (-.034, .250, .107), (0, .238, .112), (.034, .250, .107)), Reach((-.10, .290, 0), (-.112, .190, .106)), Reach((.10, .290, 0), (.112, .190, .106))).Scale(k);

  /// <summary>Has been down there, has come back up, and doesn't talk about it. A few planks have stayed.</summary>
  private static Mesh Wreck(double length, double width, double height, double bow, double stern, int seed, Paint? wood = null) {
    var m = Boat(length, width, height, wood ?? Walnut, Tint, bow, stern);
    var dice = new Dice(seed);
    for (var i = 0; i < 9; i++) {
      double t = dice.Range(-.72, .62), z = t * length / 2, w = width * (t > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(t, 2.3)), .72) : 1 - (.42 * Math.Pow(-t, 2.6))), s = i % 2 == 0 ? 1 : -1, y = dice.Range(.010, height * .55), r = dice.Range(.010, .016);
      m.Add(Lathe(6, Granite, 0, (r, -.004), (r * .55, r * .95, Ink), (0, r * .70)).Smooth(false).Aim((s, -.1, 0)).Move(s * w * (.84 + (y / height * .16)), y, z));
    }
    foreach (var (s, t) in ((int, double)[])[(1, .10), (-1, -.30)]) { double z = t * length / 2, w = width * (t > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(t, 2.3)), .72) : 1 - (.42 * Math.Pow(-t, 2.6))); m.Add(Block(.014, .040, .110, Birch.Shade, .003).Tip(s * 9).Move(s * w * .975, height * .46, z), Ball(.0045, Ink, 5, 4).Move(s * w * 1.02, height * .46, z - .040), Ball(.0045, Ink, 5, 4).Move(s * w * 1.02, height * .46, z + .040)); }
    foreach (var (s, t) in ((int, double)[])[(1, -.46), (-1, .30)]) { double z = t * length / 2, w = width * (t > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(t, 2.3)), .72) : 1 - (.42 * Math.Pow(-t, 2.6))); m.Add(Weed(.100).Tip(186).Move(s * w * 1.02, height * .98, z)); }
    return m;
  }

  private static Mesh Rags(double w, double h, double belly, int count, Paint cloth, int seed) => Tatters(w, h, belly, count, cloth, seed, .046, .096);

  private static Mesh Lantern(double k = 1) => Mesh.Of(Lathe(8, Brass, .003, (.026, 0), (.030, .010), (.010, .012)).Smooth(false), Lathe(8, Neon.Light, 0, (.018, .010), (.023, .032), (.018, .054), (0, .055)).Smooth(false), Lathe(8, Brass, .003, (.031, .052), (.025, .064), (.008, .080), (0, .084)).Smooth(false)).Scale(k);

  private static Mesh Raft() {
    var m = new Mesh();
    // Four barrels, a door, and the firm belief that this is a ship.
    foreach (var x in _sides) foreach (var z in _sides) m.Add(Barrel(.074, .200, Mud).Tip(90).Move(x * .110, .012, (z * .125) - .100));
    m.Add(Box(.390, .024, .470, Oak, .007).Move(0, .070, 0));
    for (var i = -2; i <= 2; i++) m.Add(Block(.005, .004, .450, Walnut, 0).Move(i * .066, .0955, 0));
    foreach (var z in (double[])[-.150, .150]) m.Add(Block(.396, .012, .034, Iron, .003).Move(0, .097, z));
    m.Add(Ball(.016, Brass, 8, 5).Move(.160, .104, .020), Barnacles(81, (.186, .070, -.100), (.190, .060, -.070), (-.192, .070, .040)), Weed(.090).Tip(180).Move(-.180, .086, .200), Weed(.080).Tip(184).Move(.190, .086, .110));
    m.Add(Mast(.50).Move(0, .090, -.140), Yard(.34).Move(0, .572, -.130), Sail(.30, .220, .055, Tint, (u, v) => Math.Abs(u - .3) < .22 && v is > .3 and < .7).Move(0, .346, -.122), Rags(.300, .220, .055, 6, Tint, 82).Move(0, .346, -.122));
    m.Add(Crew(.76).Move(0, .094, .060), Lantern().Move(-.150, .094, .180));
    // The oar goes through the right hand and into the water.
    V3 hand = (-.085, .238, .141), way = new V3(-.150, -.215, .046).Unit;
    return m.Add(Tube(hand - (way * .070), hand + (way * .300), .0105, Birch, 7), Plate([(-.016, -.010), (.016, -.010), (.034, .050), (.026, .115), (-.026, .115), (-.034, .050)], .016, Birch, .005).Aim(way).Move(hand + (way * .290)), Pennant(.12, .07).Move(.006, .596, -.140));
  }

  private static Mesh Scout() {
    var m = Wreck(.58, .122, .098, .12, .08, 91);
    m.Add(Mast(.60).Move(0, .08, -.070));
    var sail = Mesh.Of(Plate([(.020, .010), (.090, -.010), (.130, .026), (.200, .010), (.300, .055), (.190, .235), (.020, .470)], .018, Tint, .006), Plate([(.090, .130), (.150, .120), (.156, .180), (.096, .186)], .026, Cream, .003));
    m.Add(sail.Turn(62).Move(0, .160, -.070).Wind(p => .18), Tube((0, .172, -.070), (.1471, .215, -.3466), .0115, Walnut, 6), Pennant(.16, .075).Turn(35).Move(.0, .675, -.070));
    // Its own light goes ahead.
    m.Add(Tube(Curve(3, (0, .184, .237), (0, .320, .266), (0, .356, .326), (0, .318, .362)), [.015, .014, .013, .012, .011, .010, .009, .008, .007, .006], Walnut, 6), Lantern(1.1).Move(0, .214, .362), Tube((0, .318, .362), (0, .302, .362), .004, Iron, 4));
    return m.Add(Crew(.64).Move(0, .088, .060));
  }

  private static Mesh Oars(int pairs, double from, double step, double wide) {
    var m = new Mesh();
    for (var i = 0; i < pairs; i++) foreach (var s in _sides) m.Add(Tube((s * wide, .078, from + (i * step)), (s * (wide + .145), -.028, from - .038 + (i * step)), .0075, Birch, 5), Block(.056, .010, .032, Birch, .003).Roll(s * -36).Move(s * (wide + .161), -.036, from - .042 + (i * step)));
    return m;
  }

  private static Mesh Rammer() {
    var m = Wreck(.66, .142, .110, .13, .13, 92);
    // A swordfish that didn't brake. It's still there, and it has made friends.
    m.Add(Hull(_skin, .014, (-.060, .000, .220), (.060, .000, .220), (-.064, .066, .220), (.064, .066, .220), (-.030, .108, .230), (.030, .108, .230), (-.034, .014, .370), (.034, .014, .370), (-.030, .058, .368), (.030, .058, .368), (0, .072, .350)), Hull(_pale, .010, (-.056, -.020, .220), (.056, -.020, .220), (-.060, .020, .240), (.060, .020, .240), (-.030, -.002, .366), (.030, -.002, .366), (-.032, .022, .380), (.032, .022, .380)));
    m.Add(Hull(Steel, .004, (-.024, .024, .360), (.024, .024, .360), (-.020, .046, .356), (.020, .046, .356), (-.012, .028, .450), (.012, .028, .450), (0, .040, .450), (0, .030, .494)), Fin(120, .110, 6, Tint, .018).Turn(90).Tip(-24).Move(0, .092, .270));
    foreach (var s in _sides) {
      m.Add(Ball(.024, Straw.Light, 10, 7).Scale(.6, 1, 1).Move(s * .044, .058, .322), Ball(.0115, Ink, 7, 5).Scale(.5, 1.1, 1).Move(s * .057, .058, .326), Ball(.026, _skin.Light, 9, 6).Scale(.7, .55, 1).Move(s * .043, .075, .320), Fin(110, .100, 4, Tint).Roll(s * -82).Turn(s * 26).Move(s * .054, .024, .270));
      for (var i = 0; i < 4; i++) m.Add(Lathe(10, i % 2 == 0 ? Tint : Cream, .005, (.041, 0), (.036, .016)).Roll(s * -90).Move(s * (.141 - (.030 * Math.Pow(((-.205 + (i * .098)) + .02) / .3, 2))), .118, -.205 + (i * .098)));
    }
    m.Add(Oars(3, -.156, .098, .118), Mast(.58, .018).Move(0, .09, -.106), Yard(.40).Move(0, .600, -.092), Sail(.38, .260, .072, Tint, (u, _) => Math.Abs(u) is > .24 and < .55).Move(0, .340, -.084), Rags(.380, .260, .072, 7, Tint, 93).Move(0, .340, -.084), Pennant(.17, .08).Move(.006, .680, -.106));
    return m.Add(Crew(.66).Move(0, .100, .110), Lantern(1.1).Move(0, .240, -.310));
  }

  private static Mesh Bomber() {
    var m = Wreck(.64, .180, .126, .10, .09, 94);
    m.Add(Box(.150, .040, .230, Walnut, .008).Move(0, .130, .070), Mesh.Of(Lathe(12, Iron, .008, (.050, -.080), (.074, -.050, Iron), (.072, .030, Brass), (.073, .046, Iron), (.066, .130, Brass), (.068, .146, Iron), (.076, .200, Brass), (.078, .224, Ink), (.056, .223, Ink), (0, .170, Ink)), Ball(.050, Ink.Light, 12, 8).Lift(.205)).Tip(42).Move(0, .226, .050));
    foreach (var s in _sides) m.Add(Lathe(12, Walnut, .004, (.056, 0, Iron), (.056, .024, Walnut), (.018, .034)).Roll(s * -90).Move(s * .078, .196, .100), Lathe(12, Walnut, .004, (.042, 0, Iron), (.042, .024, Walnut), (.014, .034)).Roll(s * -90).Move(s * .078, .184, -.010));
    // Somebody helps with loading. It has eight good reasons why it is faster.
    m.Add(Ball(.050, Tint, 12, 8).Scale(1.05, 1.15, 1.05).Move(-.108, .216, -.080));
    foreach (var s in _sides) m.Add(Ball(.0140, Snow, 8, 6).Scale(1, 1.1, .6).Turn(-20 + (s * 20)).Move(-.112 + (s * .020), .214, -.032), Ball(.0065, Ink, 6, 4).Move(-.112 + (s * .020), .214, -.0235));
    foreach (var (a, h) in ((double, double)[])[(30, .0), (100, .0), (170, .0), (240, .0)]) { var (sin, cos) = Math.SinCos(a * Math.PI / 180); m.Add(Tube(Curve(2, (-.108, .184, -.080), (-.108 + (sin * .060), .160 + h, -.080 + (cos * .060)), (-.108 + (sin * .084), .146, -.080 + (cos * .084))), [.018, .016, .013, .010, .005], Tint.Shade, 6)); }
    m.Add(Tube(Curve(3, (-.110, .220, -.080), (-.080, .280, -.040), (-.044, .300, .000)), [.017, .016, .015, .014, .012, .011, .010], Tint, 6), Ball(.030, Ink.Light, 9, 6).Move(-.036, .318, .008));
    m.Add(Mast(.56, .017).Move(0, .11, -.280), Yard(.34).Move(0, .605, -.267), Sail(.32, .220, .040, Tint, (_, v) => v is > .36 and < .62).Move(0, .385, -.260), Rags(.320, .220, .040, 6, Tint, 95).Move(0, .385, -.260), Pennant(.15, .075).Move(.006, .665, -.280));
    return m.Add(Crew(.66).Move(.088, .124, -.076));
  }

  private static Mesh Juggernaut() {
    // The ship is the largest that has ever gone down. What has brought it up again is larger.
    var m = Wreck(.84, .212, .185, .15, .12, 96);
    m.Add(Box(.290, .160, .205, Mud, .012, .306, .225).Move(0, .200, -.318), Box(.325, .030, .245, Tint, .009).Move(0, .354, -.318), Box(.180, .080, .120, Mud, .008).Move(0, .382, -.345), Box(.210, .022, .150, Tint, .007).Move(0, .458, -.345));
    foreach (var x in (double[])[-.088, 0, .088]) m.Add(Block(.042, .058, .014, Neon.Light, .003).Move(x, .290, -.212), Block(.054, .070, .008, Walnut, .002).Move(x, .290, -.2145), Block(.046, .062, .014, Neon.Light, .003).Move(x, .276, -.436));
    foreach (var x in _sides) m.Add(Block(.036, .040, .012, Neon.Light, .003).Move(x * .046, .424, -.284), Lantern(1.3).Move(x * .130, .368, -.424));
    // Six arms around the hull. It doesn't hold on to the ship: the ship holds on to it.
    foreach (var (s, z, h, seed) in ((int, double, double, double)[])[(1, .210, .30, 0), (-1, .180, .36, 1), (1, -.040, .24, 2), (-1, -.070, .28, 3), (1, -.250, .225, 4), (-1, -.290, .22, 5)]) {
      var w = .212 * (z > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(z / .42, 2.3)), .72) : 1 - (.42 * Math.Pow(-z / .42, 2.6)));
      var path = Curve(4, (s * (w * .40), -.044, z), (s * (w + .066), -.022, z + .010), (s * (w + .056), .120, z + .020), (s * (w + .030), h * .72, z - .020), (s * (w - .034), h, z + .020), (s * (w - .070), h - .030, z + .060));
      m.Add(Tube(path, Taper(path.Length, .048, .046, .040, .030, .020, .006), seed % 2 == 0 ? _skin : _pale, 8));
      for (var i = 4; i < 14; i += 2) m.Add(Ball(.0150 - (i * .0006), Blossom.Shade, 7, 4).Scale(.5, 1, 1).Move(path[i] + new V3(s * -.030, 0, .022)));
      m.Add(Lights(.0105, path[6] + new V3(s * .044, 0, 0), path[9] + new V3(s * .036, .004, 0)));
    }
    // And that is only the forehead.
    m.Add(Ball(.110, _skin, 16, 10).Scale(1.15, .78, 1).Move(0, .012, .430));
    foreach (var s in _sides) m.Add(Ball(.040, Neon.Light, 12, 8).Scale(.8, 1, .8).Move(s * .078, .040, .490), Ball(.0190, Ink, 9, 6).Scale(1.5, .5, .6).Move(s * .088, .042, .516), Hull(_skin, .008, (s * .030, .070, .470), (s * .116, .060, .450), (s * .036, .064, .526), (s * .114, .056, .506), (s * .070, .096, .470)));
    m.Add(Mast(.50, .024).Move(0, .16, .010), Yard(.48, .014).Move(0, .625, .030), Sail(.45, .230, .095, Tint, (u, _) => Math.Abs(u) < .22).Move(0, .390, .040), Rags(.450, .230, .095, 8, Tint, 97).Move(0, .390, .040), Mast(.34, .018).Move(0, .20, .230), Yard(.30, .011).Move(0, .510, .245), Sail(.27, .140, .058, Cream.Shade).Move(0, .366, .251), Rags(.270, .140, .058, 5, Cream.Shade, 98).Move(0, .366, .251));
    return m.Add(Pennant(.18, .09).Move(.006, .665, .010), Pennant(.15, .075).Move(.006, .545, .230));
  }

  private static Mesh Dinghy() {
    var m = Mesh.Of(Clam(34).Move(0, .040, -.006));
    foreach (var s in _sides) {
      V3 hand = (s * .166, .130, .104), way = new V3(s * .210, -.170, .070).Unit;
      m.Add(Tube(Curve(3, (s * .092, .030, .070), (s * .150, .030, .100), (s * .184, .080, .106), hand), [.026, .025, .024, .023, .022, .020, .018, .017, .016, .015], Tint, 7), Tube(hand - (way * .050), hand + (way * .170), .0090, Birch, 6), Plate([(-.014, -.010), (.014, -.010), (.030, .040), (.022, .090), (-.022, .090), (-.030, .040)], .013, Birch, .004).Aim(way).Move(hand + (way * .160)));
    }
    // One can't row with one's mouth open, so there's a flag.
    return m.Add(Peg(.0085, .300, Walnut, 0, 6).Move(0, .090, -.060), Banner(.130, .086).Move(.004, .296, -.060), Ball(.013, Brass, 7, 5).Move(0, .394, -.060), Weed(.090).Move(.104, .070, -.050));
  }

  private static Mesh Pirate() {
    var m = Wreck(.62, .142, .112, .13, .13, 99, Ink);
    m.Add(Mast(.60, .017).Repaint(Ink.Light).Move(0, .09, -.120), Yard(.38).Repaint(Ink.Light).Move(0, .610, -.106), Sail(.36, .260, .075, Ink).Move(0, .345, -.100), Rags(.360, .260, .075, 7, Ink, 100).Move(0, .345, -.100));
    // A grin and a lamp. Whoever is close enough to see the grin has followed the lamp.
    var grin = Mesh.Of(Tube(Curve(3, (0, .215, 0), (-.010, .247, 0), (.034, .253, 0), (.050, .229, 0)), [.0055], Neon, 4), Ball(.013, Neon.Light, 8, 5).Move(.052, .221, 0));
    foreach (var s in _sides) grin.Add(Lathe(12, Neon, 0, (.021, -.005), (.021, .006)).Tip(90).Move(s * .044, .175, 0));
    m.Add(grin.Add(Plate([(-.086, .030), (-.066, .004), (-.050, .024), (-.032, -.006), (-.014, .020), (.004, -.008), (.022, .020), (.040, -.006), (.056, .022), (.070, .002), (.086, .030), (.056, -.030), (0, -.046), (-.056, -.030)], .016, Tint, .003).Move(0, .099, 0)).OnSail(.36, .260, .075).Move(0, .345, -.100));
    m.Add(Tube(Curve(3, (0, .220, .270), (0, .345, .290), (0, .372, .350), (0, .330, .388)), [.015, .014, .013, .012, .011, .010, .009, .008, .007, .006], Ink.Light, 6), Lantern(1.2).Move(0, .220, .388), Tube((0, .330, .388), (0, .314, .388), .004, Iron, 4));
    return m.Add(Clam(34, r: .118).Move(0, .200, .060), Barrel(.060, .080, Mud).Move(0, .084, .050), Pennant(.17, .085).Move(.006, .690, -.120));
  }

  private static Mesh Explorer() {
    // On land, in shoes from the sea. Both of them are left ones.
    var m = Mesh.Of(Lathe(14, _skin, .007, (.108, .050, _pale), (.116, .080, _skin), (.100, .190, Mud), (.102, .214, Tint), (.112, .302), (.084, .366, _skin), (.05, .392)), Lights(.0100, (-.034, .292, .104), (0, .280, .110), (.034, .292, .104)), Reach((-.100, .330, 0), (-.178, .235, .120), .032), Reach((.100, .330, 0), (.150, .300, .125), .032));
    foreach (var s in _sides) m.Add(Hull(Walnut, .008, (s * .056 - .032, 0, -.040), (s * .056 + .032, 0, -.040), (s * .056 - .036, 0, .080), (s * .056 + .030, 0, .100), (s * .056 - .026, .070, -.034), (s * .056 + .026, .070, -.034), (s * .056 - .030, .034, .076), (s * .056 + .022, .034, .088)), Block(.040, .012, .012, Brass, .002).Move(s * .056, .044, .044));
    m.Add(Mesh.Of(Peg(.013, .56, Walnut, 0, 7).Lift(-.225), Tube(Curve(3, (0, .330, 0), (0, .400, 0), (.040, .416, 0), (.054, .372, 0)), [.0115, .0115, .011, .0105, .010, .009, .008, .006, .002], Iron, 6), Cone(.012, .070, Iron, 6).Lift(.384)).Tip(-6).Roll(6).Move(-.182, .240, .124));
    // The house comes along, and so does whoever has always lived in it.
    V3 at = (0, .214, -.126);
    for (var i = 0; i < 5; i++) { double k = .88 - (i * .176), y = i * .039; m.Add(Lathe(10, i % 2 == 0 ? Tint : Cream, .006, (.096 * k, -.030), (.110 * k, .000), (.090 * k, .034)).Tip(-34 - (i * 4)).Roll(i * 5).Move(at + new V3(i * .006, y, -.006 - (i * .015)))); }
    m.Add(Cone(.022, .054, Cream, 8).Tip(-52).Move(at + new V3(.026, .172, -.074)), Ball(.030, _pale, 9, 6).Move(at + new V3(.070, -.050, .030)));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .060, .200, -.112), (s * .084, .322, -.060), (s * .082, .328, .052), (s * .066, .216, .096)), [.010], Mud, 5));
    m.Add(Tube((.060, .182, -.110), (.074, .236, -.078), .0050, _pale, 5), Ball(.013, Snow, 8, 6).Move(.075, .242, -.076), Ball(.006, Ink, 6, 4).Move(.080, .243, -.066));
    return m;
  }

  public override IEnumerable<Figure> Cast() => [
    new("mermaid", Mermaid(), _neck), new("mermaid_archer", Archer(), _neck), new("mermaid_defender", Defender(), _neck), new("swordsmaid", Swordsmaid(), (0, .400, 0)), new("siren", Siren(), (0, .398, 0)), new("scuba", Scuba()), new("mermaid_dagger", Octopus()),
    new("amphibian", Handfish()), new("tridention", Nautilus(), (0, .600, -.050), .84), new("crab", Crab()), new("shark", Angler()), new("jelly", Jelly()), new("puffer", Blobfish()),
    new("raft", Raft(), (0, .362, .060), .80), new("scout", Scout(), (0, .316, .060), .64), new("rammer", Rammer(), (0, .332, .110), .66), new("bomber", Bomber(), (.088, .356, -.110), .68), new("juggernaut", Juggernaut()), new("dinghy", Dinghy()), new("pirate", Pirate()),
    new("explorer", Explorer(), (0, .384, 0)),
  ];

  // Everything here has sunk ---------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // The flagship of somebody's armada, in the only position in which it has ever been any use.
    var m = Mesh.Of(Lathe(9, Sand.Shade, .008, (.206, 0), (.196, .022)).Smooth(false));
    var ship = Boat(.52, .124, .100, Walnut, Tint, .030, .010);
    foreach (var (x, z) in ((double, double)[])[(-.054, -.050), (.054, -.050), (0, .036), (-.040, .112), (.040, .112)]) ship.Add(Block(.040, .014, .050, GlowWindow, .003).Move(x, .104, z), Block(.054, .010, .064, Walnut.Shade, .002).Move(x, .103, z));
    foreach (var s in _sides) foreach (var z in (double[])[-.090, .000, .090]) { var w = .124 * (z > 0 ? Math.Pow(1 - Math.Pow(z / .26, 2.3), .72) : 1 - (.42 * Math.Pow(-z / .26, 2.6))); ship.Add(Lathe(10, Brass, .002, (.019, 0), (.017, .010)).Roll(s * -90).Move(s * (w - .006), .034, z), Lathe(9, Neon.Light, 0, (.0125, .008), (.0125, .0125)).Roll(s * -90).Move(s * (w - .006), .034, z)); }
    // Its mast points at whoever comes in, and the sail keeps the rain off. They were told that there would be rain.
    ship.Add(Tube((0, .090, .004), (0, .262, .004), .0130, Oak, 7), Tube((-.086, .226, .010), (.086, .226, .010), .0085, Oak, 6), Tube((0, .110, .244), (0, .150, .318), .0100, Oak, 6), Barnacles(120, (.100, .030, -.100), (.104, .050, -.080), (-.106, .030, -.020), (-.100, .020, .070), (.090, .030, .160)));
    m.Add(ship.Tip(-90).Turn(180).Move(0, .262, -.050).Roll(5).Turn(45));
    m.Add(Plate([(-.076, 0), (.076, 0), (.070, -.084), (.038, -.112), (.010, -.084), (-.028, -.120), (-.066, -.080)], .012, Tint, .004).Move(-.021, .268, .176).Roll(3).Turn(45), Cities.Arch(.060, .094, GlowWindow, Mud).Move(-.008, .020, .064).Turn(45));
    // Roofs of shell, one for every family that has moved in.
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(.126, -.112, .060, .100), (-.112, .126, .060, .100)]) {
      m.Add(Lathe(9, Granite.Light, .005, (r * .92, .010), (r, h * .30), (r * .80, h)).Smooth(false).Move(x, .010, z));
      for (var i = 0; i < 4; i++) m.Add(Lathe(10, i % 2 == 0 ? Tint : Tint.Light, .005, (r * (1.22 - (i * .28)), -.012), (r * (1.28 - (i * .28)), .004), (r * (.96 - (i * .26)), .034)).Tip(-6 * i).Move(x - (i * .003), .012 + h + (i * .032), z - (i * .003)));
      m.Add(Cone(r * .20, r * .50, Cream, 7).Move(x - .010, .012 + h + .122, z - .010), Cities.Arch(r * .56, h * .74, GlowWindow, Mud).Turn(45).Move(x + (r * .60), .020, z + (r * .60)));
    }
    foreach (var (x, z, h) in ((double, double, double)[])[(-.150, -.090, .140), (-.130, -.130, .110), (.030, -.170, .130), (.190, .010, .100), (.000, .186, .100)]) m.Add(Weed(h).Move(x, .016, z));
    return m.Add(Tube([(-.170, .016, .030), (-.176, .090, .040), (-.150, .130, .050)], [.013, .010, .006], Coral, 6), Tube([(-.176, .070, .038), (-.196, .110, .030)], [.009, .005], Coral, 6), Anchor(.150).Tip(180).Roll(20).Turn(45).Move(.150, .118, .120));
  }

  public override Mesh House() {
    // Built by a snail, extended by a carpenter.
    var m = Mesh.Of(Lathe(9, Sand.Shade, .006, (.120, 0), (.112, .014)).Smooth(false));
    double[] at = [.052, .122, .172, .208, .234];
    for (var i = 0; i < 5; i++) { var k = Math.Pow(.76, i); m.Add(Lathe(11, i == 0 ? Cream : i % 2 == 1 ? Tint : Tint.Light, .006, (.090 * k, -.040 * k), (.104 * k, 0), (.080 * k, .046 * k)).Tip(-5 * i).Roll(4 * i).Move(-.004 * i, at[i], -.007 * i)); }
    m.Add(Cone(.026, .056, Tint, 8).Tip(-22).Roll(18).Move(-.019, .242, -.031));
    m.Add(Cities.Arch(.044, .076, Walnut, Mud).Move(0, .014, .096), Lathe(10, Brass, .002, (.022, 0), (.020, .010)).Tip(90).Turn(90).Move(.098, .060, 0), Lathe(9, GlowWindow, 0, (.0145, .008), (.0145, .0125)).Tip(90).Turn(90).Move(.098, .060, 0));
    return m.Add(Lantern(.52).Move(.040, .066, .108), Block(.006, .008, .030, Iron, 0).Move(.040, .114, .100), Weed(.080).Move(-.090, .012, .050), Weed(.060).Move(.070, .012, -.080));
  }
}
