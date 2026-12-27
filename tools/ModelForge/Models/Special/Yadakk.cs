using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Bestiary;
using static ModelForge.Models.Special.Handiwork;

namespace ModelForge.Models.Special;

/// <summary>
/// The Golden Horde, as it was written down by somebody who couldn't spell. Hamsters with cheeks full of provisions and grandfather's hat;
/// whatever has to move has a small one running in a wheel.
/// </summary>
public sealed class Yadakk() : Edition("yadakk") {
  private static readonly V3 _neck = (0, .388, 0);

  public override Mesh Head() => Hamster();

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), _neck);
    yield return new Figure("archer", Archer(), _neck);
    yield return new Figure("defender", Defender(), _neck);
    yield return new Figure("swordsman", Swordsman(), (0, .396, 0));
    yield return new Figure("mind_bender", MindBender(), (0, .392, 0));
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Dagger());
    yield return new Figure("giant", Khan(), (0, .590, .010), 1.42);
    yield return new Figure("rider", Rider(), (0, .492, -.035), .92);
    yield return new Figure("knight", Knight(), (0, .458, -.120), .96);
    yield return new Figure("catapult", Catapult());
    yield return new Figure("raft", Raft(), (.116, .278, .138), .76);
    yield return new Figure("scout", Scout(), (0, .312, .080), .64);
    yield return new Figure("rammer", Rammer(), (0, .326, .130), .66);
    yield return new Figure("bomber", Bomber(), (.062, .362, -.100), .68);
    yield return new Figure("juggernaut", Juggernaut(), (0, .616, 0), .84);
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer());
  }


  // Who they are ---------------------------------------------------------------------------------------------------------------------------

  private static Mesh Hamster(bool hat = true, int sides = 20) {
    var round = sides / 2;
    var m = Ball(R, Adobe, sides, sides * 7 / 10).Move(_center);
    m.Stencil(p => p.Z < .02 ? -1 : Oval(p.X, p.Y - .070, .112, .058), _ => Cream);
    m.Stencil(p => p.Z < .02 ? -1 : .014 + (Math.Max(0, p.Y - .13) * .25) - Math.Abs(p.X) - (p.Y < .110 ? 1 : 0), _ => Cream);
    m.Add(Eyes(25, 6, 1.08));
    foreach (var s in _sides) {
      // Provisions for a longer campaign.
      m.Add(Ball(.066, Cream, round + 2, round - 2).Scale(1, .90, .90).Move(s * .086, .066, .076), Ball(.021, Rose, 8, 5).Scale(1, .8, .25).Turn(s * 34).Move(s * .124, .082, .120));
      m.Add(Lathe(round, Adobe.Shade, round < 10 ? 0 : .005, (.040, 0), (.046, .010), (.042, .024)).Smooth(false).Tip(90).Add(Lathe(round, Rose, round < 10 ? 0 : .003, (.029, .018), (.027, .029)).Smooth(false).Tip(90)).Roll(s * (hat ? -58 : -34)).Tip(-8).Move(s * (hat ? .142 : .100), hat ? .168 : .224, -.006));
    }
    m.Add(Pin(Hull(Rose, .004, (-.016, .010, -.012), (.016, .010, -.012), (0, -.010, -.012), (-.017, .010, 0), (.017, .010, 0), (0, -.010, 0), (-.013, .008, .012), (.013, .008, .012), (0, -.006, .010)), 0, -10, R + .006));
    m.Add(Box(.032, .032, .012, Snow, .003).Move(0, .030, .130), Block(.003, .028, .003, Granite, 0).Move(0, .046, .1365));
    if (!hat) return m;
    // The hat of his grandfather, who did conquer something.
    m.Add(Torus(.122, .033, Mud, 14, 7).Whittle(.006, 7).Tip(-20).Move(_center).Move(0, .088, -.022));
    return m.Add(Lathe(8, Tint, .006, (.108, 0), (.078, .070), (.036, .130), (.018, .150, Brass), (.024, .164, Brass), (0, .206)).Smooth(false).Tip(-20).Move(0, .214, -.030));
  }

  /// <summary>One of the small ones. From the neck up, like everybody else.</summary>
  private static Mesh Pup(bool body = false, bool asleep = false) {
    var m = Mesh.Of(Ball(R, Adobe, 12, 8).Move(_center), Ball(.088, Cream, 9, 6).Scale(1.22, .72, .80).Move(0, .072, .078), Pin(Ball(.017, Rose, 6, 4), 0, -10, R + .010), Box(.034, .030, .012, Snow, 0).Move(0, .010, .134));
    foreach (var s in _sides) m.Add(asleep ? Pin(Tube([(-.030, .008, 0), (0, -.010, .006), (.030, .008, 0)], [.005, .008, .005], Ink, 4), s * 27, 9) : Pin(Ball(.026, Ink, 7, 5).Scale(1, 1.45, .5), s * 27, 9).Add(Pin(Ball(.008, Snow.Edge, 4, 3), (s * 27) + 4, 18, R + .012)), Lathe(7, Adobe.Shade, 0, (.044, 0), (.046, .022, Rose), (0, .023)).Smooth(false).Tip(90).Roll(s * -34).Tip(-8).Move(s * .100, .224, -.006));
    return body ? m.Add(Ball(.115, Adobe, 10, 6).Scale(1, 1.02, .96).Move(0, -.078, -.012), Ball(.085, Cream, 8, 5).Scale(1, 1, .6).Move(0, -.084, .062)) : m;
  }

  /// <summary>The coat of the steppe: fur below and above, buttoned on the right, and let out twice since the harvest.</summary>
  private static Mesh Coat(Paint cloth, double wide = 1, Paint? sash = null, bool tail = true) {
    var m = Lathe(14, cloth, .007, (.130, .058, cloth.Shade), (.146, .084, cloth), (.145, .150), (.133, .198, sash ?? Mud), (.133, .226, cloth), (.126, .300), (.094, .360), (.052, .390));
    m.Stencil(p => p.Z < .015 || p.Y > .372 ? -1 : .0060 - Math.Abs(p.X + (p.Y > .226 ? .098 * Math.Pow((.372 - p.Y) / .146, 1.4) : .098)), _ => Gold);
    m.Scale(wide, 1, wide);
    foreach (var s in _sides) m.Add(Boot().Turn(s * 14).Move(s * .058, .042, .108 * wide));
    m.Add(Torus(.140 * wide, .020, Mud, 14, 6).Whittle(.004, 4).Lift(.066), Torus(.078, .023, Mud, 14, 6).Whittle(.004, 5).Lift(.380));
    // What's left of a tail.
    return tail ? m.Add(Ball(.024, Cream, 8, 5).Move(0, .110, -.150 * wide)) : m;
  }

  /// <summary>The toe looks up, so that it doesn't hurt the ground.</summary>
  private static Mesh Boot() => Twin(Oak, .006, (.026, 0, -.040), (.031, 0, .034), (.018, .008, .064), (.024, .046, -.036), (.027, .042, .026), (.012, .046, .084));

  private static Mesh Arms(V3 right, V3 left, double r = .034, Paint? cloth = null, double y = .326) => Mesh.Of(
    Sleeve((-.106, y, 0), right, cloth ?? Tint.Shade, Mud, Adobe, r), Sleeve((.106, y, 0), left, cloth ?? Tint.Shade, Mud, Adobe, r));

  // What they have in their hands ------------------------------------------------------------------------------------------------------------

  /// <summary>Curved, for people who are in a hurry and on a horse. Origin in the grip, pointing up; the edge looks towards -X.</summary>
  private static Mesh Saber(double length = .30, double width = .046, double curve = .060) {
    const int STEPS = 7;
    double Back(double t) => curve * t * t;
    var edge = Enumerable.Range(0, STEPS).Select(i => i / (double)STEPS).Select(t => (Back(t) - (width * (.46 + (.16 * t))), .030 + (t * length)));
    var back = Enumerable.Range(0, STEPS).Select(i => i / (double)STEPS).Select(t => (Back(t) + (width * (.46 - (.10 * t))), .030 + (t * length))).Reverse();
    return Mesh.Of(Plate([.. edge, (Back(.97) - (width * .34), .030 + (length * .97)), (Back(1.06) + (width * .34), .034 + (length * 1.10)), .. back], .022, Steel, .008),
      Block(width * 2.3, .020, .034, Brass, .006).Roll(-6).Lift(.030), Tube([(0, .028, 0), (.002, -.012, 0), (-.008, -.046, 0)], [.0135, .0130, .0140], Walnut, 7), Ball(.018, Brass, 8, 5).Move(-.010, -.052, 0));
  }

  /// <summary>
  /// Half of a walnut on its back, as a boat: <paramref name="w"/> to each side, <paramref name="h"/> deep, <paramref name="l"/> to the front and to
  /// the back. Without anything inside it's only the skin.
  /// </summary>
  private static Mesh Shell(double w, double h, double l, Paint? inside = null, int furrows = 5, int along = 8) {
    var m = new Mesh();
    var around = (furrows * 4) + 3;
    // Between two furrows the skin swells, and there is a lip where the other half used to be.
    double Turn(int i) => ((i + 1) / 4) + ((double[])[-.13, 0, .13, .50])[(i + 1) % 4];
    double Skin(int i) => i == 0 || i == around ? 1.06 : i % 4 == 0 ? .92 : i % 4 == 2 ? 1.03 : 1;
    V3 At(int i, int j, double? lining = null) {
      var (sf, cf) = Math.SinCos(Math.PI * j / along);
      var (edge, k) = (i == 0 || i == around, lining ?? 1 + ((Skin(i) - 1) * Math.Sqrt(sf)));
      var t = i == 0 ? 0 : i == around ? 1 : Math.Clamp(Turn(i) + (.16 * Math.Sin((j * 2.2) + ((i + 1) / 4 * 1.7))), .03, furrows + .97) / (furrows + 1);
      var (st, ct) = edge ? (0, i == 0 ? 1 : -1) : Math.SinCos(Math.PI * t);
      return new V3(w * ct * sf * k, -h * st * sf * k, -l * cf * (lining ?? 1));
    }
    void Add(Paint paint, params V3[] v) => m.Polys.Add(new Poly([.. v.Where((p, i) => (p - v[(i + 1) % v.Length]).Length > 1e-6)], paint, true));
    for (var i = 0; i < around; i++) for (var j = 0; j < along; j++) Add((i + 1) % 4 is 0 or 1 && i > 0 && i < around - 1 ? Clay.Shade : (i + 1) % 4 == 2 ? Clay.Light : Clay, At(i, j), At(i, j + 1), At(i + 1, j + 1), At(i + 1, j));
    if (inside is not { } shell) return m;
    int[] ribs = [0, .. Enumerable.Range(0, furrows + 1).Select(i => (i * 4) + 2), around];
    for (var i = 0; i + 1 < ribs.Length; i++) for (var j = 0; j < along; j++) Add(shell, At(ribs[i], j, .88), At(ribs[i + 1], j, .88), At(ribs[i + 1], j + 1, .88), At(ribs[i], j + 1, .88));
    for (var j = 0; j < along; j++) {
      Add(Clay.Edge, At(0, j, .88), At(0, j + 1, .88), At(0, j + 1), At(0, j));
      Add(Clay.Edge, At(around, j), At(around, j + 1), At(around, j + 1, .88), At(around, j, .88));
    }
    return m;
  }

  private static Mesh Nut(double r, int furrows = 3, int along = 6) => Shell(r, r * .92, r * 1.14, null, furrows, along).Add(Shell(r, r * .92, r * 1.14, null, furrows, along).Roll(180));

  /// <summary>Something pulled around the edge of a shell.</summary>
  private static Mesh Rim(double w, double l, double r, Paint paint) => Sweep([.. Enumerable.Range(0, 19).Select(i => { var (sin, cos) = Math.SinCos(i % 18 * Math.Tau / 18); return new V3(cos * w, 0, sin * l); })], 6, (_, _) => r, paint);

  /// <summary>An ear of wheat, from the stalk up.</summary>
  private static Mesh Wheat(double h, double stalk) {
    var m = Tube((0, 0, 0), (0, stalk + (h * .8), 0), .0045, Straw.Shade, 4);
    for (var i = 0; i < 7; i++) m.Add(Hull(i % 2 == 0 ? Straw : Straw.Light, 0, (0, -h * .10, 0), (h * .11, h * .05, 0), (-h * .03, h * .05, h * .075), (-h * .03, h * .05, -h * .075), (h * .07, h * .22, 0)).Turn(i == 6 ? 0 : i * 180).Move(i == 6 ? 0 : i % 2 == 0 ? h * .045 : -h * .045, stalk + (h * i * .125), 0));
    return m;
  }

  // The army ---------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Warrior() {
    V3 right = (-.190, .232, .100), left = (.168, .230, .112);
    var m = Mesh.Of(Stand(), Coat(Tint), Arms(right, left), Saber().Tip(-4).Roll(20).Move(right));
    // Lunch was inside of it. Now it's a shield.
    var shield = Shell(.104, .062, .118, Birch).Tip(-90);
    shield.Add(Rim(.1115, .1265, .0105, Tint).Tip(-90), Tube((-.108, 0, 0), (.108, 0, 0), .0095, Mud, 6));
    shield.Add(Lathe(12, Tint, .003, (.040, .0545), (.040, .062, Tint), (.026, .070, Brass), (.022, .080), (0, .086)).Tip(90));
    return m.Add(shield.Turn(18).Move(left + new V3(.018, .004, .016)));
  }

  /// <summary>Short, bent the wrong way, and it reaches farther than the long ones.</summary>
  private static Mesh Recurve(double height = .40) {
    var h = height / 2;
    var limb = Curve(4, (0, 0, .034), (0, h * .42, .048), (0, h * .84, -.030), (0, h, .012));
    var wood = Tube(limb, [.013, .014, .0145, .0145, .014, .0135, .013, .012, .011, .010, .009, .0085, .008], Tint, 7).Add(Tube([limb[^1], limb[^1] + new V3(0, .016, .014)], [.0095, .006], Cream, 6));
    return Mesh.Of(wood, wood.Copy().Scale(1, -1, 1), Lathe(8, Walnut, .003, (.017, -.036), (.0195, 0), (.017, .036)).Move(0, 0, .034),
      Tube([(0, h, .010), (0, h * .84, -.042), (0, -h * .84, -.042), (0, -h, .010)], [.0032], Cream, 4));
  }

  private static Mesh Archer() {
    V3 right = (-.152, .218, .104), left = (.196, .276, .122);
    var m = Mesh.Of(Stand(), Coat(Tint, .97), Arms(right, left, .033), Recurve(.42).Turn(72).Move(.186, .276, .108), Arrow().Tip(62).Turn(-18).Move(-.150, .218, .058));
    // Lunch is in the quiver. So the arrows have to go where lunch should be.
    foreach (var (y, roll, z) in ((double, double, double)[])[(.037, 87, .1405), (.027, 94, .1420)]) m.Add(Arrow().Lift(-.126).Roll(roll).Move(0, y, z).OnTheHead(_neck));
    var quiver = Lathe(9, Mud, .006, (.036, 0, Mud), (.046, .150, Brass), (.046, .166, Mud), (.040, .166, Ink), (0, .150, Ink));
    foreach (var (x, z, a, h) in ((double, double, double, double)[])[(-.018, .008, -8, .034), (.016, .012, 7, .052), (.002, -.016, 0, .070)]) quiver.Add(Wheat(.105, h).Turn(a * 12).Roll(-a).Move(x, .140, z));
    return m.Add(quiver.Roll(-22).Tip(-10).Move(-.030, .178, -.140));
  }

  private static Mesh Sunflower() {
    var m = new Mesh();
    for (var i = 0; i < 13; i++) m.Add(Plate(Petal(.070, .112, .5), .015, i % 2 == 0 ? Tint : Tint.Light, .005).Tip(-7).Move(0, .088, i % 2 * -.004).Roll(i * 360.0 / 13));
    for (var i = 0; i < 13; i++) m.Add(Layer(Petal(.040, .052, .5), .010, Gold, .003, back: true).Tip(9).Move(0, .092, .008).Roll((i + .5) * 360.0 / 13));
    m.Add(Lathe(18, Walnut, .005, (.102, 0), (.106, .012), (.096, .028), (.050, .036), (0, .038)).Tip(90));
    // Seeds go around as they always do, in both directions at once.
    for (var i = 1; i < 40; i++) {
      var (r, a) = (.0150 * Math.Sqrt(i), i * 2.39996);
      m.Add(Hull(i % 3 == 0 ? Cream : Ink, 0, (-.0066, 0, 0), (.0066, 0, 0), (0, .0135, 0), (0, -.008, 0), (0, .001, .008)).Roll(-a * 180 / Math.PI).Move(Math.Sin(a) * r, Math.Cos(a) * r, .0375 - (r * r * .95)));
    }
    return m;
  }

  private static Mesh Defender() {
    V3 right = (-.196, .238, .078), left = (.108, .176, .140);
    var m = Mesh.Of(Stand(), Coat(Tint, 1.06, Iron), Arms(right, left, .036), Spear(.62, .195).Tip(-3).Roll(4).Move(right));
    foreach (var s in _sides) m.Add(Shell(.062, .050, .070, Clay.Shade, 3, 6).Tip(180).Turn(s * 90).Roll(s * -40).Move(s * .108, .318, 0));
    // A plant that turns towards the enemy.
    m.Add(Tube(Curve(3, (.096, .040, .158), (.106, .120, .172), (.092, .250, .172)), [.0145, .0140, .0135, .0130, .0130, .0130, .0130], Leaf, 7));
    m.Add(Plate(Petal(.066, .100, .45), .012, Leaf, .004).Tip(34).Roll(-72).Move(.104, .066, .172), Plate(Petal(.050, .080, .45), .012, Leaf.Shade, .004).Tip(40).Roll(74).Move(.098, .056, .170));
    var flower = Sunflower();
    for (var i = 0; i < 7; i++) flower.Add(Layer(Petal(.066, .070, .4), .008, Leaf.Shade, .002).Turn(180).Move(0, .050, -.006).Roll(i * 360.0 / 7));
    return m.Add(flower.Add(Lathe(10, Leaf.Shade, 0, (.030, -.026), (.062, -.012)).Tip(90)).Tip(-6).Turn(13).Move(.084, .262, .186));
  }

  /// <summary>A cape for somebody who has eaten well.</summary>
  private static Mesh Mantle(Paint paint) => Twin(paint, .012, (.090, .366, -.056), (.074, .378, -.104), (.140, .240, -.110), (.110, .250, -.158), (.184, .062, -.100), (.150, .062, -.186), (.128, .130, -.186));

  private static Mesh Swordsman() {
    V3 right = (-.176, .240, .126), left = (.156, .212, .112);
    var m = Mesh.Of(Stand(), Coat(Tint, 1.04, tail: false), Mantle(Tint.Shade));
    // Three rows of sunflower seeds, sewn by somebody with a lot of self-control.
    foreach (var (y, r, n, tip) in ((double, double, int, double)[])[(.232, .143, 13, -4), (.274, .139, 13, -10), (.314, .124, 12, -26)]) {
      for (var i = 0; i < n; i++) {
        var a = ((i + (y == .274 ? .5 : 0)) * 360.0 / n) + 180;
        if (Math.Abs(((a + 180) % 360) - 180) > 128) continue;
        m.Add(Mesh.Of(Layer([(0, .002), (-.020, -.014), (-.027, -.036), (0, -.064), (.027, -.036), (.020, -.014)], .011, Ink.Light, .003, back: true), Layer([(0, -.008), (-.010, -.034), (0, -.052), (.010, -.034)], .0130, Cream, 0)).Tip(tip).Move(0, y + .030, r - .010).Turn(a));
      }
    }
    foreach (var s in _sides) m.Add(Shell(.066, .056, .078, Clay.Shade, 3, 6).Tip(180).Turn(s * 90).Roll(s * -44).Move(s * .112, .316, 0), Torus(.069, .0085, Brass, 14, 5).Scale(1, 1, .86).Roll(s * -44).Move(s * .112, .316, 0));
    m.Add(Arms(right, left, .036, Steel));
    return m.Add(Saber(.46, .066, .095).Tip(-6).Roll(24).Move(right));
  }

  /// <summary>A sack of grain, tied with a rope.</summary>
  private static Mesh Sack(double r, double h, int seed, Paint? cloth = null, Paint? rope = null) {
    var c = cloth ?? Sand;
    return Lathe(9, c, .005, (r * .74, 0, c), (r, h * .20, c), (r * .97, h * .52, c), (r * .62, h * .78, c), (r * .36, h * .84, rope ?? Mud), (r * .36, h * .89, c), (r * .56, h, c.Shade)).Whittle(r * .05, seed).Smooth(false);
  }

  /// <summary>A turn of hay around a stack: ragged below, and every bundle a little different. Without another one on it, it needs a <paramref name="lid"/>.</summary>
  private static Mesh Hay(double r, double low, double topR, double top, int seed, bool lid = false, int sides = 24) {
    var dice = new Dice(seed);
    var tones = Enumerable.Range(0, sides).Select(i => ((Paint[])[Straw, Straw.Light, Straw, Sand, Sand.Light])[(int)(dice.Next() * 5)]).ToArray();
    int At(V3 p) => (int)Math.Floor((Math.Atan2(p.X, p.Z) / Math.Tau * sides) + sides + .001) % sides;
    var hang = Enumerable.Range(0, sides + 1).Select(i => (i % 2 == 0 ? .012 : 0) + dice.Range(0, .014)).ToArray();
    var m = Lathe(sides, Straw, 0, (r * .80, low + .012, Straw.Shade), (r, low, Straw), (r * .985, low + ((top - low) * .40), Straw), (topR, top)).Smooth(false);
    if (!lid) m.Polys.RemoveAll(p => p.V.All(v => v.Y > top - 1e-6));
    return m.Map(p => Math.Abs(p.Y - low) < 1e-6 ? p + new V3(0, -hang[(int)Math.Round((Math.Atan2(p.X, p.Z) / Math.Tau * sides) + sides - .5) % sides], 0) : p).Repaint((c, n, p) => p.Step == 0 || n.Y < -.3 ? Straw.Shade : tones[At(c)]);
  }

  /// <summary>Loose straws: from where, which way and how long.</summary>
  private static Mesh Straws(int seed, int n, Func<Dice, (V3 At, V3 Way, double Length)> pick) {
    var (m, dice) = (new Mesh(), new Dice(seed));
    for (var i = 0; i < n; i++) {
      var (at, way, length) = pick(dice);
      m.Add(Hull(i % 3 == 0 ? Sand.Light : Straw, 0, (-.006, 0, 0), (.006, 0, 0), (0, 0, .006), (-.004, length, 0), (.004, length, 0), (0, length * 1.05, .003)).Aim(way).Move(at));
    }
    return m;
  }

  /// <summary>A wheel to run in, and somebody small who does. The axle is at the origin.</summary>
  private static Mesh Treadwheel(double r, double wide, double paddles = 0, int rungs = 12, Paint? tire = null, bool runner = true, double phase = 0) {
    var (m, iron) = (new Mesh(), tire ?? Iron);
    foreach (var s in _sides) {
      m.Add(Spun(r < .1 ? 12 : 16, Oak, (r - .022, -.009, Oak), (r - .005, -.009, iron), (r, -.004, iron.Light), (r, .004, iron), (r - .005, .009, Oak), (r - .022, .009, Oak), (r - .022, -.009)).Open().Smooth(false).Roll(90).Move(s * wide / 2, 0, 0));
      for (var i = 0; i < 3; i++) m.Add(Block(.011, (r * 2) - .036, .014, Walnut, 0).Tip((i * 60) + 15).Move(s * wide / 2, 0, 0));
      m.Add(Spun(8, Walnut, (.026, 0), (.026, .012, Brass.Edge), (.022, .015, Brass), (.012, .021), (0, .022)).Smooth(false).Roll(s * -90).Move(s * ((wide / 2) + .004), 0, 0));
    }
    for (var i = 0; i < rungs; i++) {
      var wood = i % 2 == 0 ? Birch : Oak.Light;
      m.Add((paddles > 0 ? Block(wide - .006, .030 + paddles, .012, wood, 0).Move(0, r - .015 + (paddles / 2), 0) : Block(wide, .009, .020, wood, rungs == 12 ? .002 : 0).Move(0, r - .012, 0)).Tip((i + phase) * 360.0 / rungs));
    }
    if (!runner) return m;
    var who = Mesh.Of(Ball(.052, Adobe, 10, 6).Scale(.92, .92, 1.25).Tip(-16).Move(0, -.028, -.022), Pup().Scale(.40).Move(0, -.002, .040));
    foreach (var s in _sides) who.Add(Tube([(s * .026, -.052, .012 + (s * .020)), (s * .028, -.092, .026 + (s * .034))], [.013, .010], Cream, 5), Tube([(s * .030, -.054, -.044 - (s * .018)), (s * .032, -.096, -.052 - (s * .036))], [.017, .011], Adobe.Shade, 5));
    // The feet are on the wood, however large the wheel is.
    var size = Math.Min((r - .020) / .110, wide / .116);
    return m.Add(who.Scale(size).Lift((.110 * size) - (r - .020)));
  }

  // Those who don't march -------------------------------------------------------------------------------------------------------------------

  private static Mesh MindBender() {
    V3 right = (-.196, .262, .085), left = (.196, .284, .104);
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .007, (.150, .046, Gold), (.156, .072, Tint), (.130, .200, Tint), (.111, .296), (.090, .360), (.052, .392)), Torus(.078, .023, Mud, 14, 6).Whittle(.004, 5).Lift(.382));
    // Ribbons, one for every question that nobody should have asked.
    for (var i = 0; i < 14; i++) m.Add(Ribbon(.034, .124 - (i % 3 * .014), ((Paint[])[Cream, Tint.Shade, Tint.Light, Mud])[i == 13 ? 1 : i % 4]).Tip(-12).Move(0, .212, .1370).Turn(i * 360.0 / 14));
    m.Add(Lathe(14, Mud, .004, (.1315, .200), (.1375, .204), (.1355, .222), (.1265, .226)), Lathe(12, Brass, .004, (.036, 0, Brass), (.036, .008), (.026, .012, Gold), (0, .015)).Tip(90).Tip(-14).Move(0, .300, .104));
    foreach (var (shoulder, hand) in ((V3, V3)[])[((-.098, .328, 0), right), ((.098, .328, 0), left)]) m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .90)], [.036, .042, .058], Tint.Shade, 9), Ball(.034, Adobe, 9, 6).Move(hand));
    // The staff ends in a lamp: half a nut, and somebody inside who glows when he's nervous.
    m.Add(Mesh.Of(Staff(.62, .22), Ball(.024, GlowFire, 8, 5).Lift(.418), Peg(.0060, .032, Walnut, 0, 6).Lift(.434), Shell(.046, .040, .052, Clay.Shade).Tip(180).Lift(.424), Ribbon(.022, .110, Tint).Turn(30).Move(-.040, .428, .016), Ribbon(.022, .090, Cream).Turn(-40).Move(.041, .428, .012), Ribbon(.022, .120, Tint.Light).Turn(160).Move(.004, .428, -.048)).Move(right));
    // Whoever plays well enough doesn't have to touch it.
    var drum = Mesh.Of(Lathe(16, Oak, .003, (.078, 0, Cream.Shade), (.084, .004, Tint), (.084, .034, Oak), (.080, .040, Cream), (0, .041)), Layer(Star(8, .044, .026), .003, Tint, 0).Tip(-90).Lift(.0405), Peg(.0035, .080, Birch, 0, 5).Lift(.040));
    drum.Add(Lathe(8, GlowPearl, 0, (0, -.034), (.021, -.010), (.024, .006), (.012, .030), (0, .044)).Smooth(false).Repaint((c, _, p) => (int)Math.Floor((Math.Atan2(c.X, c.Z) / Math.Tau * 8) + 8) % 2 == 0 ? GlowPearl : Walnut).Scale(1.1, 1, .7).Roll(-16).Turn(20).Lift(.142));
    return m.Add(drum.Tip(5).Move(left + new V3(.016, .026, .016)));
  }

  /// <summary>A stack of hay as they stand all over the steppe, with a cloth on it against the rain.</summary>
  private static Mesh Haystack() {
    var m = Mesh.Of(Hay(.176, .066, .150, .210, 3), Hay(.168, .190, .138, .310, 5), Hay(.158, .296, .084, .420, 8));
    foreach (var (y, r) in ((double, double)[])[(.120, .160), (.236, .150), (.340, .130)]) m.Add(Straws((int)(y * 1000), 9, d => { var a = d.Range(35, 325); return (new V3(0, y + d.Jitter(.03), r).Rotate((0, 1, 0), a), new V3(d.Jitter(.8), -.7, 1).Rotate((0, 1, 0), a), d.Range(.040, .060)); }));
    m.Add(Lathe(10, Tint, .005, (.112, .384, Tint.Shade), (.118, .380, Tint), (.086, .432), (.040, .474), (.020, .482), (.016, .500), (0, .506)).Map(p => p.Y < .3801 ? p + new V3(0, -.030 * (1 + Math.Cos(Math.Atan2(p.X, p.Z) * 5)) / 2, 0) : p));
    m.Add(Torus(.056, .008, Cream, 12, 5).Lift(.462), Straws(4, 5, d => ((d.Jitter(.012), .494, d.Jitter(.012)), (d.Jitter(.5), 1, d.Jitter(.5)), .050)));
    // Hay with a nose. It happens.
    var face = Ball(.106, Adobe, 14, 9).Stencil(p => p.Z < .02 ? -1 : Oval(p.X, p.Y + .034, .058, .040), _ => Cream);
    face.Add(Pin(Ball(.013, Rose, 7, 5).Scale(1.2, .9, .8), 0, -8, .106).Move(-_center), Box(.024, .022, .010, Snow, .002).Move(0, -.062, .0835));
    foreach (var s in _sides) {
      face.Add(Pin(Ball(.0195, Ink, 9, 6).Scale(1, 1.5, .45), s * 22, 9, .106).Move(-_center), Pin(Ball(.006, Snow.Edge, 5, 4), (s * 22) + 4, 18, .1135).Move(-_center));
      foreach (var a in (double[])[-9, 9]) face.Add(Tube((s * .022, -.020, .102), (s * .098, -.018 + (a * .0024), .112), .0022, Cream, 4, .0012));
    }
    return m.Add(face.Tip(-10).Move(0, .246, .086));
  }

  private static Mesh Cloak() => Mesh.Of(Stand(), Haystack(), Straws(9, 14, d => { var a = d.Range(0, 360); return (new V3(0, .044, .150).Rotate((0, 1, 0), a), new V3(d.Jitter(.6), .12, 1).Rotate((0, 1, 0), a), .046); }));

  private static Mesh Dagger() {
    // It was hay a moment ago.
    var m = Mesh.Of(Stand(.20), Hay(.166, .062, .150, .150, 3, lid: true), Lathe(14, Walnut, .006, (.112, .100, Walnut), (.108, .196, Tint), (.111, .228, Walnut), (.108, .290), (.080, .344), (.050, .362)).Tip(7));
    m.Add(Hay(.134, .130, .112, .176, 11, lid: true), Straws(15, 22, d => { var a = d.Range(0, 360); return (new V3(0, .150, .108).Rotate((0, 1, 0), a), new V3(d.Jitter(.5), d.Range(1.4, 2.6), 1).Rotate((0, 1, 0), a), d.Range(.040, .070)); }));
    m.Add(Straws(6, 30, d => { var a = d.Range(0, 360); return (new V3(0, .128, .128).Rotate((0, 1, 0), a), new V3(d.Jitter(.35), d.Range(.7, 1.5), 1).Rotate((0, 1, 0), a), d.Range(.050, .090)); }));
    foreach (var s in _sides) {
      V3 shoulder = (s * .096, .300, .036), hand = (s * .196, .268, .142);
      m.Add(Sleeve(shoulder, hand, Walnut, Tint, Adobe, .031), Knife().Tip(38).Roll(s * -20).Move(hand));
    }
    // The cloth from the top of the stack will do for a helmet.
    var head = Hamster(false).Add(Lathe(12, Tint, .005, (.128, .0, Tint.Shade), (.140, -.004, Tint), (.118, .048), (.066, .086), (0, .100)).Map(p => p.Y < -.003 ? p + new V3(0, -.026 * (1 + Math.Cos(Math.Atan2(p.X, p.Z) * 6)) / 2, 0) : p).Tip(-16).Move(0, .208, -.026));
    head.Add(Straws(12, 9, d => { var a = d.Range(0, 360); return (new V3(0, .282, -.054) + new V3(0, 0, .020).Rotate((0, 1, 0), a), new V3(0, 1.1, 1).Rotate((0, 1, 0), a), .070); }));
    return m.Add(head.Tip(-8).Move(0, .352, .052));
  }

  private static Mesh Knife() => Mesh.Of(Plate([(-.016, .02), (.017, .02), (.020, .09), (.008, .135), (-.004, .155), (-.014, .10)], .018, Steel, .006), Block(.056, .016, .026, Brass, .005).Lift(.018), Peg(.012, .05, Mud, 0, 7).Lift(-.03));

  /// <summary>From the bone up. Somebody has tasted it.</summary>
  private static Mesh Haunch() {
    var meat = Lathe(12, Clay, 0, (0, .085), (.040, .100), (.078, .165), (.110, .270), (.108, .370), (.076, .455), (.034, .490), (0, .494)).Repaint((c, _, p) => c.Y < .15 ? Clay.Light : p).Refine(.055);
    return Mesh.Of(meat.Bite((.112, .402, .074), .076, Terracotta.Light), Lathe(8, Cream, .003, (.017, -.090), (.019, .110)), Ball(.026, Cream, 8, 5).Move(-.016, -.098, 0), Ball(.026, Cream, 8, 5).Move(.016, -.098, 0));
  }

  private static Mesh Khan() {
    // As wide as he is tall. The sacks are the throne, the provisions and the reason for the campaign.
    var m = Mesh.Of(Stand(.295), Sack(.112, .300, 2).Move(-.150, .042, -.150), Sack(.112, .290, 3).Move(.150, .042, -.150), Sack(.118, .400, 5).Move(0, .042, -.180));
    m.Add(Sack(.092, .200, 7).Move(-.236, .040, .020), Sack(.088, .150, 8).Tip(84).Turn(24).Move(.176, .118, -.010));
    m.Add(Lathe(16, Tint, .010, (.196, .060, Tint.Shade), (.226, .110, Tint), (.246, .226, Mud), (.246, .270, Tint), (.226, .400), (.180, .505), (.122, .572), (.076, .598)));
    m.Add(Tube([.. (((double, double)[])[(.572, .124), (.505, .182), (.450, .206), (.400, .228), (.340, .238), (.268, .248)]).Select(at => { var x = -.158 * Math.Pow((.572 - at.Item1) / .302, 1.3); return new V3(x, at.Item1, Math.Sqrt((at.Item2 * at.Item2) - (x * x)) - .002); })], [.0085], Gold, 5));
    m.Add(Torus(.220, .030, Mud, 16, 6).Whittle(.006, 4).Lift(.086), Torus(.112, .036, Mud, 16, 6).Whittle(.006, 6).Lift(.580), Lathe(8, Brass, .006, (.050, 0, Brass), (.050, .020), (.030, .028, Gold), (0, .032)).Smooth(false).Tip(90).Move(0, .249, .236));
    foreach (var s in _sides) m.Add(Boot().Scale(1.75).Turn(s * 16).Move(s * .096, .042, .200));
    V3 right = (-.290, .360, .150), left = (.140, .316, .250);
    m.Add(BigArm((-.176, .470, .010), (-.288, .410, .036), right, Tint.Shade, Mud, Adobe, .062), BigArm((.176, .470, .010), (.296, .372, .100), left, Tint.Shade, Mud, Adobe, .062));
    m.Add(Haunch().Tip(-12).Roll(16).Move(right));
    // Somebody lives in the sack on the left, and thinks that the Khan doesn't know.
    m.Add(Lathe(10, Walnut.Shade, 0, (.046, .0), (.044, .012)).Tip(90).Scale(1, 1, 1).Turn(200).Move(-.040, .190, -.284));
    m.Add(Pup().Scale(.34).Turn(200).Tip(8).Move(-.036, .150, -.270));
    for (var i = -4; i <= 4; i++) m.Add(Plate([(-.025, 0), (.025, 0), (.019, .034), (0, .072), (-.019, .034)], .013, Gold, .004).Tip(10).Move(0, .010, .134).Turn(i * 40).Tip(-20).Move(_center).Move(0, .088, -.022).OnTheHead((0, .590, .010), 1.42));
    return m;
  }

  // Those who are carried -------------------------------------------------------------------------------------------------------------------

  /// <summary>A small horse that thinks it's a large one.</summary>
  private static Mesh Pony() {
    Paint coat = Sand, mane = Walnut;
    var m = Mesh.Of(Twin(coat, .018, (.062, .112, -.142), (.080, .190, -.150), (.040, .240, -.128), (.084, .106, -.010), (.066, .236, 0), (.070, .112, .110), (.076, .200, .124), (.040, .246, .104)),
      Twin(coat, .013, (.052, .186, .050), (.050, .166, .142), (.036, .372, .072), (.036, .352, .142)),
      Twin(coat, .011, (.037, .418, .070), (.040, .350, .100), (.036, .404, .136), (.030, .356, .238), (.030, .310, .224), (.026, .372, .226)),
      Twin(Cream, .007, (.0335, .3675, .206), (.0345, .308, .196), (.0305, .3575, .250), (.0315, .312, .242)));
    // All of its hair, and nobody is allowed to laugh about it.
    m.Add(Twin(mane, .008, (.017, .446, .092), (.020, .428, .040), (.024, .230, .012), (.022, .240, .066)), Twin(mane, .006, (.026, .450, .090), (.030, .420, .138), (0, .396, .176), (.018, .444, .120)));
    foreach (var s in _sides) {
      for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.052, .100 - (i * .006), .4), .014, i % 2 == 0 ? mane : mane.Light, .005).Tip(190).Turn(s * 90).Roll(s * -4).Move(s * (.040 + (i * .003)), .420 - (i * .046), .070 - (i * .014)));
      m.Add(Hull(coat, .005, (s * .016, .420, .078), (s * .040, .420, .078), (s * .028, .420, .102), (s * .032, .474, .082)), Eye((s * .0375, .378, .150), s * 78, 4, .62, -s));
      m.Add(Ball(.0058, Ink, 6, 4).Move(s * .018, .344, .251));
      m.Add(Box(.052, .066, .062, coat, .010, .046, .050).Move(s * .046, .072, -.112), Lathe(8, mane, .004, (.034, 0), (.031, .020), (.024, .034)).Smooth(false).Move(s * .046, .042, -.112));
    }
    // One leg is always in a parade.
    m.Add(Box(.050, .070, .056, coat, .010, .046, .050).Move(.044, .070, .090), Lathe(8, mane, .004, (.034, 0), (.031, .020), (.024, .034)).Smooth(false).Move(.044, .042, .090));
    m.Add(Hull(coat, .009, (-.022, .150, .090), (-.070, .150, .090), (-.024, .112, .100), (-.066, .112, .100), (-.024, .176, .176), (-.064, .176, .176), (-.026, .138, .180), (-.062, .138, .180)), Hull(coat, .007, (-.028, .160, .152), (-.062, .160, .152), (-.028, .160, .180), (-.062, .160, .180), (-.030, .098, .164), (-.060, .098, .164), (-.030, .098, .184), (-.060, .098, .184)));
    m.Add(Lathe(8, mane, .004, (.030, 0), (.028, .018), (.020, .030)).Smooth(false).Tip(12).Move(-.045, .074, .170));
    return m.Add(Tube(Curve(3, (0, .222, -.140), (0, .290, -.196), (0, .270, -.262), (0, .150, -.270)), [.022, .030, .036, .040, .042, .040, .034, .025, .014, .003], mane, 7));
  }

  private static Mesh Rider() {
    V3 seat = (0, .262, -.035), right = (-.168, .366, .055), left = (.080, .356, .070);
    var m = Mesh.Of(LongStand(.195, .285), Pony());
    m.Add(Twin(Tint, .009, (.094, .130, -.108), (.094, .130, .044), (.076, .246, -.108), (.076, .246, .044), (.030, .262, -.108), (.030, .262, .044)));
    foreach (var s in _sides) for (var i = 0; i < 5; i++) m.Add(Hull(Cream, 0, (0, .022, 0), (.013, 0, 0), (-.013, 0, 0), (0, .004, .004)).Tip(-9).Turn(s * 90).Move(s * .0925, .142, -.090 + (i * .029)));
    m.Add(Units.Seated(Tint, Mud).Move(seat), Torus(.062, .020, Mud, 12, 6).Whittle(.003, 5).Move(0, .478, -.035));
    m.Add(Sleeve((-.080, .432, -.030), right, Tint.Shade, Mud, Adobe, .031), Sleeve((.080, .432, -.030), left, Tint.Shade, Mud, Adobe, .031), Spear(.62, .30).Tip(13).Roll(6).Move(right));
    // Reins, headstall, and a plume that a larger horse would find too much.
    foreach (var s in _sides) m.Add(Tube(Curve(3, left, (.050 + (s * .024), .344, .130), (s * .034, .338, .216)), [.0045], Mud, 4));
    m.Add(Twin(Tint, .003, (.0405, .392, .196), (.0405, .300, .184), (.0385, .388, .208), (.0385, .302, .196), (.012, .398, .200)), Lathe(8, Gold, .002, (.013, 0), (.010, .018)).Move(0, .438, .104));
    foreach (var (a, h) in ((double, double)[])[(0, .092), (28, .072), (-28, .072)]) m.Add(Plate(Petal(.036, h), .011, a == 0 ? Tint : Tint.Light, .004).Tip(-14).Roll(a).Move(0, .450, .104));
    return m;
  }

  private static Mesh Knight() {
    var m = LongStand(.210, .310).Add(Treadwheel(.158, .140).Move(0, .200, .140));
    foreach (var s in _sides) {
      m.Add(Lathe(14, Walnut, .004, (.092, -.012, Iron), (.092, .012, Walnut), (.074, .012, Oak), (.072, .008, Oak), (.026, .010, Brass), (.022, .024, Brass), (0, .025)).Smooth(false).Roll(s * -90).Move(s * .146, .131, -.120));
      for (var i = 0; i < 3; i++) m.Add(Block(.010, .150, .014, Walnut, .003).Tip(i * 60).Move(s * .156, .131, -.120));
      // Shafts, from the axle to the hub of what goes in front.
      m.Add(Tube([(s * .100, .150, -.040), (s * .102, .170, .040), (s * .092, .200, .140)], [.012], Oak, 7));
      m.Add(Hull(Tint, .008, (s * .098, .150, -.030), (s * .116, .150, -.030), (s * .106, .150, -.205), (s * .124, .150, -.205), (s * .106, .285, -.026), (s * .124, .285, -.026), (s * .114, .215, -.215), (s * .132, .215, -.215)));
    }
    m.Add(Block(.230, .022, .200, Oak, .006).Move(0, .146, -.120));
    m.Add(Twin(Tint, .010, (.104, .150, -.030), (.074, .150, .004), (.114, .290, -.026), (.080, .312, .014)), Tube([(-.122, .288, -.034), (-.084, .316, .010), (.084, .316, .010), (.122, .288, -.034)], [.0115], Brass, 7), Plate(Star(5, .044, .019), .012, Cream, .003).Tip(-4).Move(0, .232, .0135));
    m.Add(Torso(Tint, Mud).Lift(-.04).Scale(.84).Move(0, .156, -.120), Torus(.070, .022, Mud, 12, 6).Whittle(.004, 5).Move(0, .452, -.120));
    V3 right = (-.186, .392, -.018), left = (.108, .352, -.010);
    m.Add(Sleeve((-.090, .418, -.12), right, Tint.Shade, Mud, Adobe, .032), Sleeve((.090, .418, -.12), left, Tint.Shade, Mud, Adobe, .032), Lance().Tip(24).Roll(2).Move(right + new V3(0, .010, .004)));
    foreach (var s in _sides) m.Add(Tube(Curve(3, left, (.060 + (s * .030), .330, .060), (s * .080, .220, .140)), [.0045], Mud, 4));
    return m;
  }

  private static Mesh Catapult() {
    // The wheel winds up the arm, the arm throws the nut, and somebody small has to go and get it.
    var m = Treadwheel(.112, .112).Move(0, .262, .096);
    foreach (var s in _sides) {
      m.Add(Block(.036, .046, .47, Oak, .009).Move(s * .105, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Units.Wheel(.082).Roll(s * -90).Move(s * .126, .082, z));
      m.Add(Tube((s * .104, .130, .160), (s * .076, .262, .096), .014, Oak, 6), Tube((s * .104, .130, .030), (s * .076, .262, .096), .014, Oak, 6));
      m.Add(Tube((s * .102, .130, -.020), (s * .084, .376, -.070), .017, Oak, 6), Tube((s * .102, .130, -.150), (s * .084, .376, -.070), .017, Oak, 6));
      m.Add(Plate([(-.110, 0), (.120, 0), (.096, .096), (-.010, .118), (-.082, .086)], .020, Tint, .007).Turn(90).Move(s * .134, .146, .010), Shell(.030, .016, .036).Tip(180).Roll(s * -90).Move(s * .142, .194, .002));
    }
    foreach (var z in (double[])[-.195, .205]) m.Add(Block(.25, .040, .040, Walnut, .008).Move(0, .1165, z));
    m.Add(Peg(.017, .220, Walnut, .004, 8).Lift(-.110).Roll(90).Move(0, .376, -.070));
    // A spoon, because it was there.
    V3 low = (0, .328, -.034), high = (0, .536, -.211);
    m.Add(Tube([low, V3.Lerp(low, high, .5), high], [.022, .019, .017], Birch, 8), Lathe(12, Birch, .005, (.030, 0, Birch), (.066, .024, Birch), (.078, .052, Birch), (.066, .052, Birch.Shade), (.050, .030, Birch.Shade), (0, .022)).Scale(.92, 1, 1.14).Tip(-40).Move(0, .530, -.206));
    m.Add(Nut(.056).Tip(-40).Turn(12).Move(0, .588, -.240));
    // The rope goes from the arm over a roll at the back to the axle.
    m.Add(Lathe(9, Walnut, .003, (.020, -.034), (.014, -.026), (.014, .026), (.020, .034)).Roll(90).Move(0, .158, -.192), Tube([(0, .486, -.154), (0, .172, -.206)], [.0052], Cream, 5), Tube([(-.036, .170, -.184), (-.036, .150, .096)], [.0052], Cream, 5));
    foreach (var x in (double[])[-.036, -.026]) m.Add(Torus(.1080, .0052, Cream, 16, 4).Roll(90).Move(x, .262, .096));
    return m.Add(Flag(.36, .15, .095).Move(.105, .140, -.195));
  }

  private static Mesh Explorer() {
    // Why would one carry a bag, with a face like that?
    V3 right = (-.186, .240, .124), left = (.128, .254, .134);
    var m = Mesh.Of(Coat(Sand, .94, Tint), Arms(right, left, .033, Sand.Shade), Staff(.58, .195).Tip(-6).Roll(6).Move(right), Ball(.026, Brass, 8, 6).Move(-.226, .636, .082));
    var head = Hamster();
    head.Polys.RemoveAll(p => p.P.Ramp == Rose.Ramp && Math.Abs(p.Center.X) > .1 && p.Center.Y < .12);
    foreach (var s in _sides) {
      // Everything that he owns, and a lot of what others used to.
      head.Add(Ball(.118, Cream, 14, 9).Scale(1, .96, 1.12).Move(s * .146, .072, .008), Torus(.1195, .0095, Mud, 18, 5).Scale(1, 1.4, 1.12).Roll(90).Scale(1, .96, 1).Move(s * .150, .072, .008), Block(.022, .032, .016, Brass, .004).Turn(s * 12).Move(s * .158, .066, .138));
    }
    // A blanket on one side, a pan on the other.
    head.Add(Lathe(10, Tint, .005, (.034, -.088, Cream), (.036, -.060, Tint), (.036, .060, Cream), (.034, .088)).Tip(90).Move(.250, .150, -.010), Torus(.0370, .0050, Mud, 10, 5).Tip(90).Move(.250, .150, .040), Torus(.0370, .0050, Mud, 10, 5).Tip(90).Move(.250, .150, -.060));
    head.Add(Lathe(12, Iron, .004, (.050, 0, Iron), (.056, .018, Iron), (.048, .018, Iron.Shade), (.044, .006, Iron.Shade), (0, .006)).Roll(90).Add(Block(.014, .078, .010, Iron, .002).Move(-.010, .086, 0)).Turn(38).Move(-.228, .052, .086), Ball(.021, Rose, 8, 5).Scale(1, .8, .25).Turn(34).Move(.226, .080, .104));
    m.Add(head.Tip(-14).Move(_neck));
    // There's no stand under him: whoever explores has to do with the ground.
    return m.Add(Lathe(10, Brass, .004, (.016, 0, Brass), (.016, .044, Walnut), (.021, .048, Brass), (.021, .098)).Tip(74).Move(left + new V3(0, .004, -.018))).Lift(-.042);
  }

  // The fleet. It is a long way from the steppe to the sea, and nobody has asked why -----------------------------------------------------------

  /// <summary>Whoever stands at the helm; the head of the tribe goes on top, .344 above the deck.</summary>
  private static Mesh Mate(V3 right, V3 left, double k = .64, Paint? cloth = null) => Mesh.Of(
    Lathe(12, cloth ?? Tint, .006, (.112, 0), (.110, .150, Mud), (.110, .176, cloth ?? Tint), (.104, .256), (.080, .318), (.046, .344)), Torus(.074, .021, Mud, 12, 5).Whittle(.003, 5).Lift(.336),
    Sleeve((-.094, .284, 0), right, (cloth ?? Tint).Shade, Mud, Adobe, .034), Sleeve((.094, .284, 0), left, (cloth ?? Tint).Shade, Mud, Adobe, .034)).Scale(k);

  private static readonly V3 _steer = (.100, .196, .112);

  /// <summary>What keeps two shells together.</summary>
  private static Mesh Lashing(double x, double y, double z, double turn = 0) {
    var m = new Mesh();
    foreach (var i in (double[])[-.012, .0, .012]) m.Add(Tube([(-.030, -.022, i), (-.020, .006, i), (.020, .006, i), (.030, -.022, i)], [.0062], Cream, 5));
    return m.Turn(turn).Move(x, y, z);
  }

  private static Mesh Raft() {
    // Four halves of two nuts. One for the captain, two for the provisions, and in the last one somebody has fallen asleep.
    var m = new Mesh();
    foreach (var x in _sides) foreach (var z in _sides) m.Add(Shell(.107, .082, .127, Birch).Turn(x * z * 4).Move(x * .116, .050, z * .128));
    foreach (var s in _sides) m.Add(Lashing(0, .058, s * .150), Lashing(s * .128, .058, 0, 90));
    m.Add(Lathe(12, Walnut, .005, (.050, 0, Walnut), (.050, .020, Birch), (0, .020)).Move(0, .052, -.040), Mast(.52).Move(0, .070, -.052), Units.Yard(.34).Move(0, .560, -.042), Units.Yard(.30, .009).Move(0, .262, -.042));
    m.Add(Units.Sail(.31, .290, .050, Tint, (u, _) => Math.Abs(u) < .30).Move(0, .264, -.032), Pennant(.12, .07).Move(.006, .585, -.052));
    m.Add(Mate((-.156, .212, .070), _steer, .72).Move(.116, .030, .138));
    m.Add(Mesh.Of(Peg(.010, .400, Birch, 0, 6).Lift(-.160), Plate([(-.016, 0), (.016, 0), (.032, -.050), (.022, -.112), (-.022, -.112), (-.032, -.050)], .016, Birch, .005).Lift(-.155)).Tip(-14).Roll(26).Move(.004, .183, .188));
    m.Add(Sack(.062, .124, 4).Move(-.130, .004, .092), Sack(.052, .104, 9).Tip(16).Move(-.100, .008, .172), Nut(.032).Turn(40).Move(-.062, .046, .112));
    m.Add(Nut(.036).Move(.150, .038, -.090), Nut(.036).Turn(70).Move(.086, .038, -.112), Nut(.036).Turn(20).Move(.124, .038, -.172), Nut(.034).Turn(130).Move(.118, .086, -.122));
    return m.Add(Pup(true, true).Scale(.52).Tip(-56).Turn(8).Move(-.114, .066, -.136));
  }

  private static Mesh Mast(double height, double r = .016) => Units.Mast(height, r);

  private static Mesh Scout() {
    // With one wheel it goes in circles. With one sail as well, it goes almost everywhere.
    var m = Units.Boat(.60, .108, .095, Oak, Tint, .12, .07).Move(.030, 0, 0);
    m.Add(Mast(.62).Move(.030, .08, -.070), Mesh.Of(Plate([(.020, .010), (.300, .055), (.190, .235), (.020, .470)], .018, Tint, .006), Plate([(.040, .090), (.262, .098), (.226, .160), (.040, .160)], .026, Cream, .004)).Turn(62).Move(.030, .160, -.070).Wind(_ => .18), Tube((.030, .172, -.070), (.1771, .215, -.3466), .0115, Walnut, 6));
    m.Add(Pennant(.16, .075).Turn(35).Move(.030, .695, -.070), Mate((-.110, .200, .100), _steer, .64).Move(.030, .092, .080), Sack(.046, .105, 6).Move(.036, .080, -.180));
    m.Add(Treadwheel(.112, .096, .022, 10).Move(-.150, .084, -.020));
    foreach (var z in (double[])[-.085, .045]) m.Add(Tube([(-.052, .098, z), (-.090, .110, z * .6), (-.092, .086, -.020)], [.0085], Walnut, 6));
    return m;
  }

  /// <summary>Somebody has had this one for a long time, and still isn't on good terms with it.</summary>
  private static Mesh RamSkull() {
    var m = Mesh.Of(Twin(Cream, .009, (.044, .050, -.060), (.050, .010, -.050), (.040, .054, .010), (.046, .016, .014), (.030, .036, .070), (.034, -.020, .040), (.018, -.012, .140), (.017, .014, .142), (.024, -.034, .120)), Twin(Ink, .002, (.006, .012, .135), (.014, .002, .146), (.006, -.008, .146)));
    foreach (var s in _sides) {
      m.Add(Ball(.0165, Ink, 8, 5).Scale(.5, 1, 1.15).Move(s * .0425, .024, .026));
      var horn = Enumerable.Range(0, 15).Select(i => { var (t, r) = (i / 14.0, .066 - (i * .0024)); var (sin, cos) = Math.SinCos((-100 + (t * 470)) * Math.PI / 180); return new V3(s * (.036 + (.090 * t)), .036 + (cos * r), -.050 + (sin * r * -1)); }).ToArray();
      m.Add(Tube(horn, [.0270, .0270, .0265, .0260, .0250, .0240, .0230, .0220, .0205, .0190, .0170, .0145, .0115, .008, .002], Sand, 8).Smooth(false));
    }
    return m;
  }

  private static Mesh Rammer() {
    var m = Units.Boat(.66, .122, .105, Walnut, Tint, .14, .12).Add(RamSkull().Scale(1.10).Tip(6).Move(0, .070, .330));
    m.Add(Mast(.58, .018).Move(0, .09, -.090), Units.Yard(.38).Move(0, .600, -.076), Units.Sail(.36, .310, .080, Tint, (u, _) => Math.Abs(u) is > .24 and < .55).Move(0, .290, -.068), Pennant(.17, .08).Move(.006, .680, -.090));
    // Rowing is for people without a wheel. So the oars had to go somewhere.
    foreach (var s in _sides) {
      m.Add(Treadwheel(.092, .074, 0, 8, phase: .5).Move(s * .186, .098, -.050), Tube((s * .100, .098, -.050), (s * .146, .098, -.050), .012, Iron, 7));
      for (var i = 0; i < 8; i++) m.Add(Mesh.Of(Peg(.0070, .064, Birch, 0, 5).Lift(.080), Plate([(-.010, .118), (.010, .118), (.022, .140), (.018, .176), (-.018, .176), (-.022, .140)], .014, i % 2 == 0 ? Tint : Birch, 0)).Turn(90).Tip((i * 45) + 22.5).Move(s * .186, .098, -.050));
    }
    return m.Add(Mate((-.100, .196, .112), _steer, .66).Move(0, .100, .130), Tube(Curve(4, (0, .205, -.298), (0, .310, -.340), (0, .365, -.292), (0, .315, -.260)), [.026, .025, .024, .023, .022, .020, .018, .016, .014, .012, .010, .009, .008], Tint.Light, 7));
  }

  private static Mesh Bomber() {
    var m = Units.Boat(.64, .175, .125, Oak, Tint, .10, .09);
    m.Add(Lathe(14, Walnut, .007, (.108, 0), (.100, .030)).Move(0, .122, .105));
    m.Add(Lathe(12, Iron, .008, (.056, -.05), (.070, 0, Iron), (.060, .080, Brass), (.062, .100, Iron), (.074, .170, Brass), (.080, .186, Iron), (.080, .206, Ink), (.058, .204, Ink), (.056, .150, Ink)).Tip(38).Move(0, .184, .070));
    // It goes in with a hammer. How it comes out is somebody else's problem.
    m.Add(Nut(.058, 4, 7).Tip(38).Move(0, .354, .203));
    foreach (var s in _sides) m.Add(Hull(Walnut, .007, (s * .062, .144, .030), (s * .062, .144, .145), (s * .088, .144, .030), (s * .088, .144, .145), (s * .062, .236, .070), (s * .088, .236, .070), (s * .062, .236, .105), (s * .088, .236, .105)));
    foreach (var (x, y, z, a) in ((double, double, double, double)[])[(-.112, .160, .010, 20), (-.056, .160, -.012, 80), (-.084, .160, -.062, 140), (-.084, .204, -.022, 50)]) m.Add(Nut(.030).Turn(a).Move(x, y, z));
    m.Add(Mast(.56, .017).Move(0, .11, -.285), Units.Yard(.34).Move(0, .605, -.272), Units.Sail(.32, .270, .038, Tint, (_, v) => v is > .36 and < .62).Move(0, .335, -.265), Pennant(.15, .075).Move(.006, .665, -.285));
    // Both paws where they belong when the fuse is lit.
    m.Add(Mate((-.150, .458, .004), (.150, .458, .004), .68).Move(.062, .128, -.068), Shell(.034, .030, .040).Tip(180).Move(-.085, .128, -.140));
    return m.Add(Sack(.048, .100, 5).Move(-.080, .118, -.150));
  }

  /// <summary>Felt around a lattice, a lot of rope, and room for everybody.</summary>
  private static Mesh Yurt(double r, double h, double roof) {
    var m = Mesh.Of(Lathe(14, Cream, .005, (r, 0, Cream), (r, h * .58, Tint), (r, h * .86, Cream), (r * .99, h)), Lathe(14, Tint, .006, (r * 1.10, h - .006), (r * 1.07, h + .006), (r * .62, h + (roof * .66), Cream), (r * .28, h + roof)), Lathe(10, Oak, .003, (r * .30, h + roof - .004), (r * .30, h + roof + .010), (r * .18, h + roof + .016)));
    for (var i = 0; i < 14; i++) m.Add(Hull(Gold, 0, (0, h * .80, 0), (r * .08, h * .72, 0), (0, h * .64, 0), (-r * .08, h * .72, 0), (0, h * .72, .004)).Move(0, 0, r * .975).Turn(i * 360.0 / 14));
    return m;
  }

  /// <summary>A round door in a round wall. It doesn't open, it rolls; right now it's leaning next to the hole.</summary>
  private static Mesh RoundDoor(double r, double wall) => Mesh.Of(Lathe(12, Oak, .003, (r * 1.26, -.008), (r * 1.26, .008), (r * .98, .010)).Smooth(false).Tip(90), Lathe(12, GlowWindow, 0, (r, 0), (r, .0115)).Tip(90)).Move(0, 0, wall)
    .Add(Lathe(12, Tint, .003, (r * 1.08, -.004), (r * 1.08, .010)).Smooth(false).Tip(90).Add(Block(r * 1.9, r * .34, .008, Cream, .001).Move(0, 0, .009), Ball(r * .24, Brass, 7, 4).Scale(1, 1, .7).Move(0, 0, .014)).Move(0, -r * .10, wall).Turn(-140 * r / wall));

  private static Mesh Juggernaut() {
    // Everybody has come along: the tent, the grain, and the two who won the race and now have to run.
    var m = Units.Boat(.86, .200, .160, Oak, Tint, .14, .11);
    m.Add(Yurt(.152, .112, .110).Lift(.165), RoundDoor(.036, .150).Move(0, .222, 0));
    foreach (var s in _sides) {
      m.Add(Treadwheel(.158, .096, .026, 14).Move(s * .268, .112, .000), Tube((s * .180, .112, .000), (s * .222, .112, .000), .018, Iron, 8), Ball(.014, Brass, 6, 4).Move(s * .190, .080, -.190), Ball(.014, Brass, 6, 4).Move(s * .172, .080, .200));
      m.Add(Lathe(8, Gold, .003, (.020, .294), (.015, .304), (0, .330)).Move(s * .150, .165, -.340), Peg(.008, .300, Walnut, 0, 6).Move(s * .150, .160, -.340), Lathe(8, Ink, 0, (.026, .212), (.019, .262), (.012, .296)).Smooth(false).Move(s * .150, .165, -.340).Wind(_ => .3), Banner(.13, .085).Move(s * .150, .290, -.340));
    }
    m.Add(Mate(_steer with { X = -.100 }, _steer, .84).Move(0, .328, 0), Lathe(14, Oak, .004, (.120, .318), (.114, .356), (.092, .362)));
    m.Add(Mast(.50, .024).Move(0, .16, -.270), Units.Yard(.46, .014).Move(0, .640, -.250), Units.Sail(.43, .285, .070, Tint, (u, _) => Math.Abs(u) < .22).Move(0, .354, -.240), Pennant(.18, .09).Move(.006, .664, -.270));
    m.Add(Mast(.27, .016).Move(0, .19, .300), Units.Yard(.24, .010).Move(0, .440, .312), Units.Sail(.21, .150, .045, Cream).Move(0, .290, .316), Pennant(.13, .065).Move(.006, .452, .300));
    m.Add(Sack(.054, .120, 4).Move(-.060, .160, -.200), Sack(.050, .110, 6).Move(.070, .160, -.205), Sack(.040, .084, 8).Move(.056, .172, .215));
    return m;
  }

  /// <summary>A wooden spoon. Origin in the grip, the bowl is below.</summary>
  private static Mesh Spoon(double length) => Mesh.Of(Tube((0, .060, 0), (0, -length, 0), .0085, Birch, 6, .0075), Ball(.030, Birch, 9, 6).Scale(1, 1.35, .42).Move(0, -length - .026, 0));

  private static Mesh Dinghy() {
    var m = Mesh.Of(Shell(.122, .092, .192, Birch).Lift(.066), Rim(.127, .199, .0095, Tint).Lift(.066), Haystack().Scale(.70).Move(0, -.012, -.014));
    foreach (var s in _sides) m.Add(Tube([(s * .085, .150, .058), (s * .130, .150, .080)], [.024, .022], Adobe.Shade, 7), Ball(.024, Adobe, 8, 6).Move(s * .140, .150, .084), Spoon(.215).Aim((-s * .74, .62, -.12)).Move(s * .140, .150, .084));
    return m;
  }

  private static Mesh Pirate() {
    var m = Units.Boat(.62, .135, .105, Ink, Tint, .13, .12);
    m.Add(Mast(.60, .017).Move(0, .09, -.120), Units.Yard(.38).Move(0, .610, -.106), Units.Sail(.36, .330, .075, Ink).Move(0, .275, -.100), Pennant(.17, .085).Move(.006, .690, -.120));
    // The last thing that a cheese sees.
    var flag = Mesh.Of(Plate(Circle(.062, 14, 0, 1.12, 1), .014, Tint, .005), Plate([(-.018, 0), (-.002, 0), (-.002, -.040), (-.018, -.040)], .013, Cream, .003).Move(0, -.048, .003), Plate([(.002, 0), (.018, 0), (.018, -.036), (.002, -.036)], .013, Cream, .003).Move(0, -.048, .003));
    foreach (var s in _sides) flag.Add(Plate(Circle(.024, 10), .012, Tint, .004).Move(s * .056, .058, 0), Plate(Circle(.0165, 8, 0, 1, 1.25), .018, Ink, .003).Move(s * .026, .004, 0), Mesh.Of(Block(.150, .014, .010, Tint.Light, .003), Ball(.012, Tint.Light, 6, 4).Move(.076, 0, 0), Ball(.012, Tint.Light, 6, 4).Move(-.076, 0, 0)).Roll(s * 28).Move(0, -.106, -.004));
    m.Add(flag.Scale(1.1).Move(0, .240, 0).OnSail(.36, .330, .075).Move(0, .275, -.100));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .280, -.076), (x + .034, .280, -.076), (x, .215, -.082), (x - .03, .285, -.090), (x + .03, .285, -.090)));
    // One of the two has resigned.
    foreach (var s in _sides) m.Add(Treadwheel(.098, .070, .020, 10, Ink.Light, s > 0).Move(s * .184, .080, -.060), Tube((s * .108, .080, -.060), (s * .146, .080, -.060), .013, Iron, 7));
    // One tooth is gold. He says that the other one is, too.
    V3 right = (-.176, .240, .120);
    var captain = Mate(right, (.170, .180, .080), 1, Ink).Add(Saber(.26).Tip(-4).Roll(24).Move(right));
    var head = Hamster(false, 14).Add(Lathe(12, Tint, .006, (.133, .0), (.137, .028), (.110, .086), (.050, .118), (0, .126)).Tip(-20).Move(0, .166, -.016), Hull(Tint, .006, (-.03, .20, -.13), (.03, .20, -.13), (.055, .135, -.235), (.012, .11, -.215), (0, .15, -.14), (0, .18, -.20)));
    head.Repaint((c, _, p) => p.Ramp == Snow.Ramp && c.Z > .12 && c.X > .001 && c.Y < .07 ? Gold with { Step = p.Step } : p);
    head.Add(Pin(Plate(Circle(.031, 10), .010, Ink.Shade, .003), 24, 6, R + .010), Torus(.1395, .0045, Ink.Shade, 14, 4).Roll(14).Tip(-10).Move(_center).Move(0, .020, 0));
    return m.Add(captain.Add(head.Tip(-12).Move(0, .344, 0)).Scale(.60).Move(0, .100, .150), Tube(Curve(3, (0, .215, .290), (0, .280, .350), (0, .265, .410)), [.020, .018, .016, .013, .010, .006, .002], Cream, 6));
  }

  // At home --------------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    var m = Mesh.Of(Lathe(14, Oak, .005, (.204, 0), (.198, .026)).Smooth(false), Yurt(.150, .118, .110).Lift(.024), RoundDoor(.046, .148).Turn(45).Lift(.084), Twin(Oak, .003, (.044, 0, .252), (.044, .005, .254), (.044, .027, .200), (.044, 0, .180), (.044, .027, .180)).Turn(45));
    // On the roof a wheel, and in the wheel somebody who believes that the city stops when he does.
    m.Add(Treadwheel(.098, .092).Turn(45).Lift(.372), Lathe(10, Oak, .004, (.052, .252), (.046, .272)));
    foreach (var s in _sides) m.Add(Tube([(s * .036, .256, 0), (s * .068, .300, 0), (s * .068, .372, 0)], [.011], Walnut, 6).Turn(45), Tube((s * .050, .372, 0), (s * .096, .372, 0), .008, Iron, 6).Turn(45));
    foreach (var a in (double[])[-4, 106]) m.Add(Pane().Move(0, .080, .149).Turn(a));
    m.Add(Gear(.042, .012, 9, Brass).Turn(90).Move(-.096, .372, 0).Turn(45));
    // All the grain that didn't fit into anybody.
    m.Add(Lathe(11, Straw, 0, (.088, 0, Straw.Shade), (.080, .026, Straw), (.044, .072, Straw.Light), (.014, .094), (0, .097)).Smooth(false).Whittle(.004, 3).Move(-.126, .012, .130), Spoon(.130).Scale(.95).Aim((.30, -1, -.20)).Turn(0).Move(-.108, .100, .118));
    m.Add(Sack(.042, .096, 3).Move(.172, .020, -.060), Sack(.036, .080, 5).Move(.182, .018, .010), Sack(.034, .074, 9).Move(-.040, .020, .186));
    foreach (var (x, z) in ((double, double)[])[(.130, -.150), (-.180, -.030)]) m.Add(Peg(.008, .330, Walnut, 0, 6).Move(x, .010, z), Lathe(8, Gold, .003, (.024, .328), (.018, .340), (0, .372)).Move(x, 0, z), Lathe(8, Ink, 0, (.030, .240), (.022, .300), (.014, .330)).Smooth(false).Move(x, 0, z).Wind(_ => .3), Pennant(.090, .055).Turn(x < 0 ? 100 : 0).Move(x + .004, .160, z));
    return m;
  }

  private static Mesh Pane() => Mesh.Of(Lathe(10, Oak, .002, (.024, 0), (.024, .008)).Smooth(false).Tip(90), Lathe(10, GlowWindow, 0, (.016, 0), (.016, .011)).Tip(90));

  public override Mesh House() => Mesh.Of(Yurt(.093, .076, .080), RoundDoor(.028, .0922).Lift(.042), Pane().Turn(90).Move(.091, .040, 0), Sack(.031, .070, 4).Move(.082, 0, .078), Sack(.024, .052, 6).Move(.096, 0, .038), Peg(.006, .070, Walnut, 0, 5).Lift(.160), Pennant(.060, .036, Tint).Move(.003, .190, 0));
}
