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
/// Wind them up once a week, and never ask about the last owner. The machines that a very clever man built for a very bored king, eight hundred years
/// ago: brass, ivory masks, gears at the joints, a turban of enamel in the color of the player, and a key where nobody can reach it alone.
/// </summary>
public sealed class Luxidoor() : Edition("luxidoor") {
  private static readonly V3 _neck = (0, .384, 0);
  private static readonly Paint _ivory = Cream.Light;

  public override Mesh Head() => Mask().Add(Turban());

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), _neck);
    yield return new Figure("archer", Archer(), _neck) { Look = (4, -12, 0) };
    yield return new Figure("defender", Defender(), _neck);
    yield return new Figure("swordsman", Peacock());
    yield return new Figure("mind_bender", Owl());
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Dancer());
    yield return new Figure("giant", Giant());
    yield return new Figure("rider", Rider(), (0, .508, -.035), .90);
    yield return new Figure("knight", Knight(), (0, .528, -.055), .90);
    yield return new Figure("catapult", Catapult());
    yield return new Figure("raft", Raft(), (-.064, .208, .080), .74);
    yield return new Figure("scout", Scout(), (0, .300, .040), .62);
    yield return new Figure("rammer", Rammer(), (0, .330, .020), .64);
    yield return new Figure("bomber", Bomber(), (.092, .350, -.070), .66);
    yield return new Figure("juggernaut", Juggernaut(), (0, .570, -.200), .80);
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer(), (0, .366, 0));
  }

  // What they are made of ------------------------------------------------------------------------------------------------------------------

  /// <summary>A wheel with teeth that is light enough to be used by the dozen, with or without a hub. It faces +Z.</summary>
  private static Mesh Cog(double r, double thick, int teeth, Paint paint, Paint? hub = null) {
    var outline = new List<(double, double)>();
    for (var i = 0; i < teeth; i++) {
      foreach (var (t, k) in ((double, double)[])[(.34, .80), (.43, 1), (.77, 1), (.86, .80)]) {
        var (sin, cos) = Math.SinCos((i + t) * Math.Tau / teeth);
        outline.Add((sin * r * k, cos * r * k));
      }
    }
    if (hub is null) return Plate([.. outline], thick, paint, 0);
    return Mesh.Of(Plate([.. outline], thick, paint, 0), Lathe(8, hub.Value, 0, (r * .36, (-thick / 2) - .003), (r * .36, (thick / 2) + .003)).Smooth(false).Tip(90));
  }

  /// <summary>One turn is a morning. It points up, and it's never where one can reach it.</summary>
  private static Mesh Key(double k = 1, bool fine = false) {
    var m = Mesh.Of(Lathe(8, Brass, 0, (.017, -.004), (.017, .006), (.0095, .010), (.0095, .046), (.0150, .050), (.0150, .062)).Smooth(false), Ball(.0100, Gold, 7, 5).Move(0, .098, 0));
    foreach (var s in _sides) m.Add(Torus(.0250, .0088, Gold, fine ? 12 : 10, fine ? 6 : 4).Tip(90).Scale(1.10, .92, 1).Roll(s * 16).Move(s * .0300, .080, 0));
    return m.Scale(k);
  }

  private static Mesh Spring(double r, double h, int turns, Paint paint, double wire = .0042) =>
    Tube([.. Enumerable.Range(0, (turns * 7) + 1).Select(i => { var (sin, cos) = Math.SinCos(i * Math.Tau / 7); return new V3(sin * r, i * h / (turns * 7), cos * r); })], [wire], paint, 4);

  /// <summary>The time, for those who don't need to know it exactly. Facing +Z; one hand is enough for most people.</summary>
  private static Mesh Dial(double r, double? hour, double? minute = null, Paint? rim = null, int studs = 12) {
    var m = Spun(18, rim ?? Gold, (r, 0), (r, .008), (r * .93, .012), (r * .86, .0090, _ivory), (r * .34, .0095), (0, .0100)).Tip(90);
    for (var i = 0; i < studs; i++) { var (sin, cos) = Math.SinCos(i * Math.Tau / studs); m.Add(Drop(r * (i % 3 == 0 ? .070 : .045), i % 3 == 0 ? Tint : Brass, 5, 1, .6).Move(sin * r * .72, cos * r * .72, .0095)); }
    foreach (var (a, l, w) in ((double?, double, double)[])[(hour, .46, .080), (minute, .70, .062)]) if (a is { } turn) m.Add(Layer([(-r * w, -r * .14), (r * w, -r * .14), (r * w * 1.5, r * l * .62), (0, r * l), (-r * w * 1.5, r * l * .62)], .0030, Ink, 0).Roll(-turn).Move(0, 0, w > .07 ? .0100 : .0125));
    return m.Add(Drop(r * .11, Gold, 7, 1, .7).Move(0, 0, .0125));
  }

  /// <summary>A rod whose ends are inside of something else. It has two more rings in between, where the light can see them.</summary>
  private static Mesh Rod(V3 from, V3 to, double r0, double r1, Paint paint, int sides = 8) =>
    Tube([from, V3.Lerp(from, to, .38), V3.Lerp(from, to, .62), to], [r0, (r0 * .62) + (r1 * .38), (r0 * .38) + (r1 * .62), r1], paint, sides);

  // Faces ----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Ivory in a case of brass. Whoever built it was fond of eyebrows.</summary>
  private static Mesh Mask(int sides = 18, bool gears = true) {
    var m = Ball(R, Brass, sides, 12).Move(_center);
    m.Stencil(p => p.Z < .02 ? -1 : Oval(p.X, p.Y - .110, .113, .101), _ => _ivory);
    m.Add(Eyes(22, 3), Cheeks(41, -13));
    foreach (var s in _sides) {
      m.Add(Pin(Tube(Curve(2, (-.022, -.004, 0), (0, .006, .003), (.022, -.002, 0)), [.0030, .0052, .0056, .0048, .0026], Walnut, 5).Scale(s, 1, 1).Outward(), s * 23, 20, R + .003));
      if (gears) m.Add(Cog(.036, .014, 8, Brass, Tint).Turn(90).Move(s * .139, .118, .004));
      m.Add(Torus(.0165, .0055, Gold, 9, 4).Roll(90).Move(s * (gears ? .146 : .131), .068, .004));
      // The jaw comes off for cleaning.
      V3 On(double x, double y) => (x, y, Math.Sqrt((R * R) - (x * x) - Math.Pow(y - _center.Y, 2)) - .0010);
      m.Add(Tube([On(s * .031, .056), On(s * .034, .028)], [.0036], Walnut, 4));
    }
    return m.Add(Pin(Tube(Curve(2, (-.027, .007, 0), (0, -.004, .004), (.027, .007, 0)), [.0030, .0050, .0054, .0050, .0030], Walnut, 5), 0, -18, R + .002));
  }

  /// <summary>Three turns of enamel, a stone, and the key.</summary>
  private static Mesh Turban(bool key = true) {
    var m = new Mesh();
    foreach (var (r, tube, lift, back, roll, cloth) in ((double, double, double, double, double, Paint)[])[(.127, .035, .076, -.024, 7, Tint), (.114, .037, .114, -.034, -9, Tint.Light), (.082, .037, .150, -.042, 6, Tint)]) m.Add(Torus(r, tube, cloth, 18, 7).Roll(roll).Tip(-20).Move(_center).Move(0, lift, back));
    m.Add(Lathe(12, Tint.Light, (.074, 0), (.058, .026), (.030, .040), (0, .043)).Tip(-20).Move(_center).Move(0, .158, -.044));
    // Set into the lowest turn, which is also the oldest.
    var stones = Mesh.Of(Spun(10, Gold, (.037, -.006), (.037, .002), (.029, .010), (0, .010)).Smooth(false).Tip(90).Move(0, 0, .158), Hull(GlowSpirit, .003, (0, .027, 0), (.020, 0, .003), (-.020, 0, .003), (0, -.027, 0), (0, 0, .019)).Move(0, 0, .167));
    foreach (var s in _sides) stones.Add(Drop(.0120, Gold, 7, 1, .7, back: true).Move(0, 0, .1600).Turn(s * 30), Drop(.0085, Gold, 6, 1, .7, back: true).Move(0, 0, .1600).Turn(s * 48));
    m.Add(stones.Roll(7).Tip(-20).Move(_center).Move(0, .076, -.024));
    return key ? m.Add(Key(1.18, fine: true).Tip(-16).Move(0, .312, -.066)) : m;
  }

  /// <summary>As large as a thumb, and with a job of its own: from its feet at the origin, .30 high.</summary>
  private static Mesh Small(Paint? cloth = null) {
    var c = cloth ?? Tint;
    var m = Mesh.Of(Spun(8, Gold, (.070, 0), (.072, .012, c), (.052, .066, Gold), (.046, .074, c), (.058, .110), (.044, .138, Brass), (.024, .148)).Smooth(false), Ball(.062, Brass, 8, 6).Move(0, .194, 0), Drop(.053, _ivory, 9, 2, .62, back: true).Move(0, .190, .0320));
    foreach (var s in _sides) m.Add(Drop(.0095, Ink, 6, 1, .6, back: true).Scale(1, 1.35, 1).Move(s * .020, .194, .0610), Drop(.0085, Rose, 5, 1, .4, back: true).Move(s * .033, .176, .0540));
    return m.Add(Tube([(-.010, .168, .0618), (.010, .168, .0618)], [.0032], Walnut, 3), Torus(.047, .021, Tint, 9, 4).Tip(-14).Move(0, .232, -.006), Lathe(8, Tint.Light, 0, (.040, 0), (.026, .020), (0, .028)).Tip(-14).Move(0, .240, -.008), Ball(.0110, Gold, 5, 4).Move(0, .272, -.014));
  }

  // Bodies ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Where one can see what they are thinking: a round pane of nothing with wheels behind it, facing +Z.</summary>
  private static Mesh Works(double r, bool empty = false) {
    var m = Spun(12, Gold, (r * 1.26, -.006), (r * 1.26, .006), (r * 1.06, .011), (r, .004, Ink), (0, .004)).Tip(90);
    return empty ? m : m.Add(Cog(r * .60, .006, 8, Gold).Move(-r * .30, r * .22, .0075), Drop(r * .22, Brass, 6, 1, .4).Move(-r * .30, r * .22, .0105), Cog(r * .44, .006, 7, Steel).Roll(14).Move(r * .44, -r * .28, .0090));
  }

  /// <summary>
  /// A bell on four little wheels, a joint, and a chest with a view; the neck is at .384. They never fall over, and they don't do stairs.
  /// </summary>
  private static Mesh Body(double wide = 1, bool key = true, bool empty = false, bool wheels = true) {
    var m = Spun(16, Gold, (.104, .068), (.130, .068), (.134, .076, Tint), (.126, .118), (.108, .170, Gold), (.110, .178), (.104, .190, Brass), (.064, .202), (.060, .214), (.072, .226, Gold), (.098, .238), (.102, .246, Tint), (.117, .300), (.113, .322), (.088, .356, Gold), (.082, .364, Brass), (.056, .376), (.050, .388));
    for (var i = 0; i < 10; i++) m.Add(Layer(Petal(.030, .062, .62), .0030, i % 2 == 0 ? _ivory : Gold, 0, back: true).Tip(-13).Move(0, .086, .1325).Turn((i * 36) + 18));
    m.Add(Works(.032, empty).Tip(-5).Move(0, .288, .1125));
    m.Scale(wide, 1, wide);
    if (wheels) foreach (var s in _sides) foreach (var z in (double[])[-.066, .072]) m.Add(Spun(10, Walnut, (.027, -.009), (.027, .009, Brass), (.018, .010), (0, .010)).Roll(s * -90).Move(s * .078 * wide, .069, z * wide));
    return key ? m.Add(Key(1.25).Turn(34).Tip(-90).Move(0, .292, -.106 * wide)) : m;
  }

  /// <summary>Two tubes of ivory and a ball between them; a cuff, so that nobody sees the screws.</summary>
  private static Mesh Arm(V3 shoulder, V3 hand, double r = .031, V3? elbow = null, Paint? tube = null) {
    var bend = elbow ?? (V3.Lerp(shoulder, hand, .48) + new V3(Math.Sign(shoulder.X) * .030, -.004, -.014));
    return Mesh.Of(Ball(r * 1.26, Brass, 9, 6).Move(shoulder), Rod(shoulder, bend, r * .84, r * .78, tube ?? _ivory, 7), Ball(r * .98, Brass, 8, 6).Move(bend), Rod(bend, V3.Lerp(bend, hand, .9), r * .72, r * .90, tube ?? _ivory, 7), Cuff(bend, hand, .72, r * 1.24, Tint, r * .64, 9), Ball(r * 1.08, Gold, 9, 6).Move(hand));
  }

  // What they carry ------------------------------------------------------------------------------------------------------------------------

  /// <summary>Curved like a new moon, the edge and the point towards -X. The grip is at the origin.</summary>
  private static Mesh Scimitar(double l = .32) {
    double Mid(double t) => -.075 * t * t;
    double Half(double t) => t > .97 ? 0 : (.014 + (.017 * Math.Sin(Math.PI * Math.Pow(t, 1.5)))) * Math.Min(1, (1 - t) * 5);
    double[] steps = [0, .16, .34, .52, .68, .82, .92, 1];
    var blade = Plate([.. steps.Select(t => (Mid(t) + Half(t), .030 + (t * l))), .. steps.Reverse().Skip(1).Select(t => (Mid(t) - Half(t), .030 + (t * l)))], .018, Steel, .005);
    return Mesh.Of(blade, Block(.078, .016, .030, Gold, .004).Lift(.026), Ball(.0120, Gold, 6, 4).Move(-.040, .026, 0), Ball(.0120, Gold, 6, 4).Move(.040, .026, 0), Lathe(7, Tint, .002, (.0135, -.044), (.0145, .016)), Tube([(0, -.040, 0), (.008, -.058, 0), (.024, -.062, 0)], [.0140, .0150, .0100], Gold, 7));
  }

  private static Mesh Warrior() {
    // He needed a shield, and took out the wheel that he didn't need. It was the one for thinking twice.
    V3 right = (-.194, .236, .104), left = (.168, .232, .114);
    var m = Mesh.Of(Stand(), Body(empty: true), Arm((-.106, .318, 0), right), Arm((.106, .318, 0), left), Scimitar().Tip(-5).Roll(10).Move(right));
    var shield = Mesh.Of(Gear(.120, .026, 10, Brass), Spun(16, Gold, (.090, .010), (.090, .018, Tint), (.066, .024), (.034, .028, Gold), (.030, .036), (0, .037)).Tip(90));
    for (var i = 0; i < 5; i++) shield.Add(Drop(.0125, _ivory, 7, 1, .6).Move(0, .068, .0198).Roll(i * 72));
    m.Add(shield.Turn(17).Move(left + new V3(.020, .002, .030)));
    // Something is still coming out.
    m.Add(Spring(.0125, .062, 3, Steel, .0036).Tip(72).Turn(-18).Move(0, .288, .114), Cog(.026, .008, 7, Gold, Brass).Tip(-90).Move(-.050, .047, .166), Lathe(6, Steel, 0, (.0045, 0), (.0045, .016), (.0085, .016), (.0085, .021)).Smooth(false).Tip(84).Turn(60).Move(.020, .047, .186));
    return m;
  }

  private static Mesh Archer() {
    // Even the arrows have to be wound up. The enemy is asked to wait.
    V3 right = (-.152, .216, .106), left = (.198, .276, .124);
    var m = Mesh.Of(Stand(), Body(.96, key: false), Arm((-.102, .318, 0), right, .029), Arm((.102, .318, 0), left, .029));
    const double h = .245;
    var bow = Mesh.Of(Tube(Curve(4, (0, -h, -.050), (0, -h * .74, .040), (0, -h * .10, .030), (0, h * .10, .030), (0, h * .74, .040), (0, h, -.050)), [.0060, .0085, .0110, .0130, .0140, .0140, .0135, .0130, .0130, .0130, .0130, .0130, .0135, .0140, .0140, .0130, .0110, .0085, .0060], Gold, 6), Tube((0, -h, -.050), (0, h, -.050), .0036, _ivory, 4), Lathe(8, Tint, .002, (.0190, -.034), (.0190, .034)).Smooth(false).Move(0, 0, .030));
    foreach (var s in _sides) bow.Add(Cog(.022, .010, 7, Brass, Tint).Turn(90).Move(0, s * h * .74, .040), Ball(.0110, Tint, 7, 5).Move(0, s * h, -.050));
    // A crank, for those who have been built without muscles.
    bow.Add(Cog(.032, .010, 8, Steel, Gold).Turn(90).Move(.0200, .058, .034), Tube([(.024, .058, .034), (.032, .058, .034), (.032, .092, .046)], [.0052], Brass, 5), Ball(.0110, Walnut, 7, 5).Move(.040, .094, .046));
    m.Add(bow.Turn(72).Move(.176, .278, .114));
    m.Add(Arrow(Gold).Scale(1.08).Tip(62).Turn(-18).Move(-.150, .216, .060), Key(.52).Tip(-20).Turn(-18).Move(-.170, .262, .134));
    // Eight arrows in a drum. It turns by itself, and says click.
    var drum = Mesh.Of(Spun(14, Gold, (.060, 0), (.066, .006, Tint), (.066, .150, Gold), (.068, .168), (.040, .172, Ink), (0, .172)), Lathe(8, Brass, 0, (.020, .170), (.016, .186)).Smooth(false));
    for (var i = 0; i < 8; i++) {
      var (sin, cos) = Math.SinCos(i * Math.Tau / 8);
      if (i % 2 == 0) drum.Add(Layer(Petal(.034, .112, .5), .0030, _ivory, 0, back: true).Move(0, .020, .0645).Turn((i * 45) + 12.857));
      drum.Add(Peg(.0050, .064, Birch, 0, 5).Move(sin * .050, .168, cos * .050), Plate([(-.014, 0), (.014, 0), (.014, .034), (0, .046), (-.014, .034)], .006, i % 2 == 0 ? Tint.Light : _ivory, 0).Turn(i * 45).Move(sin * .050, .200, cos * .050));
    }
    return m.Add(drum.Roll(-16).Tip(-8).Move(-.016, .176, -.166), Block(.030, .100, .050, Walnut, .004).Tip(-6).Move(0, .272, -.110));
  }

  private static Mesh Defender() {
    // The clock has only one hand left. The other one is needed elsewhere.
    V3 right = (-.200, .238, .078);
    var m = Mesh.Of(Stand(), Body(1.02), Arm((-.108, .318, 0), right, .033), Arm((.108, .318, 0), (.080, .238, .138), .033));
    (double, double)[] Case(double w, double low, double top, double k = 1) => [(-w, low), (w, low), (w, top - (w * .9)), .. Enumerable.Range(1, 5).Select(i => { var (sin, cos) = Math.SinCos(Math.PI * i / 6); return (cos * w, top - (w * .9) + (sin * w * .9 * k)); }), (-w, top - (w * .9))];
    var clock = Mesh.Of(Plate(Case(.124, -.204, .204), .030, Walnut, .006), Plate(Case(.110, -.190, .190), .038, Tint, .004), Block(.262, .024, .044, Gold, .004).Move(0, -.198, 0), Block(.240, .012, .042, Gold, .002).Move(0, -.024, 0), Dial(.084, null, 40).Move(0, .084, .016), Spun(8, Gold, (.020, 0), (.012, .012), (.018, .022), (0, .050)).Smooth(false).Move(0, .200, 0));
    // The pendulum behind its window, and the two doors above it: the left one is for noon.
    clock.Add(Plate(Case(.040, -.180, -.106), .042, Gold, .002), Plate(Case(.033, -.176, -.112), .0445, Ink, 0), Tube((0, -.118, .024), (.010, -.150, .024), .0030, Gold, 4), Spun(10, Gold, (.017, 0), (.017, .005), (.010, .008, Tint), (0, .009)).Tip(90).Move(.012, -.156, .0225));
    foreach (var s in _sides) clock.Add(Block(.052, .064, .040, Gold, .002).Move(s * .060, -.066, 0), Block(.042, .054, .0425, s < 0 ? Walnut : Ink, 0).Move(s * .060, -.066, 0));
    clock.Add(Ball(.0055, Gold, 5, 4).Move(-.046, -.066, .023), Block(.042, .054, .006, Walnut, .001).Move(.021, 0, 0).Turn(-108).Move(.081, -.066, .022));
    clock.Add(Tube((.060, -.076, .010), (.060, -.076, .056), .0050, Brass, 5), Bird(Gold, 1.05).Move(.060, -.074, .062));
    m.Add(clock.Turn(12).Tip(-4).Move(.066, .254, .196));
    return m.Add(Mesh.Of(Peg(.0125, .535, Walnut, 0, 7).Lift(-.195), Lathe(8, Gold, 0, (.018, .300), (.022, .308), (.016, .330)).Smooth(false), Torus(.0230, .0068, Gold, 11, 5).Tip(90).Move(0, .356, 0), Ball(.0125, Tint, 7, 4).Scale(1, 1, .6).Move(0, .356, 0), Plate([(-.010, .374), (.010, .374), (.026, .412), (.006, .500), (0, .526), (-.006, .500), (-.026, .412)], .018, Steel, .005)).Tip(-3).Roll(4).Move(right));
  }

  /// <summary>Two blades and two rings, the right one in his hand. One snip, and it's over.</summary>
  private static Mesh Scissors() {
    var m = new Mesh();
    foreach (var s in _sides) {
      var half = Mesh.Of(Plate([(s * -.008, .030), (s * .010, .026), (s * .016, .090), (s * .017, .150), (s * -.002, .500), (s * -.010, .480), (s * -.012, .150)], .012, Steel, .003), Torus(.0290, .0090, Gold, 12, 5).Tip(90).Scale(1, 1.15, 1).Move(s * .012, 0, 0));
      m.Add(half.Move(0, -.130, 0).Roll(s * -9).Move(0, .130, s * .0065));
    }
    return m.Add(Spun(8, Gold, (.015, -.016), (.015, .016, Tint), (.008, .020), (0, .020)).Smooth(false).Tip(90).Move(0, .130, 0)).Move(.012, 0, 0);
  }

  /// <summary>One feather of the wheel, from its root at the origin upwards, with an eye that has seen better kings.</summary>
  private static Mesh Quill(double l, bool light) {
    var m = Plate([(-.010, 0), (.010, 0), (.026, l * .50), (.043, l * .80), (.030, l * .96), (0, l), (-.030, l * .96), (-.043, l * .80), (-.026, l * .50)], .010, light ? Tint.Light : Tint, .003);
    foreach (var s in _sides) m.Add(Layer(Circle(.0270, 9, .5, 1, 1.2), .0062, Gold, 0).Turn(s > 0 ? 0 : 180).Move(0, l * .82, 0), Layer(Circle(.0185, 8, .5, 1, 1.2), .0080, _ivory, 0).Turn(s > 0 ? 0 : 180).Move(0, l * .81, 0), Layer(Circle(.0105, 7, .5, 1, 1.2), .0098, Navy, 0).Turn(s > 0 ? 0 : 180).Move(0, l * .80, 0));
    return m.Add(Block(.0050, l * .66, .0140, Gold, 0).Move(0, l * .35, 0));
  }

  private static Mesh Peacock() {
    // Built to walk once around the king's garden. Nobody has told it that the garden has an end.
    V3 right = (-.184, .236, .130), left = (.172, .212, .110);
    var m = Mesh.Of(Stand(), Body(1.04, key: false), Arm((-.112, .318, .010), right, .036), Arm((.112, .318, .010), left, .036), Scissors().Tip(-6).Roll(14).Move(right));
    for (var i = 0; i < 11; i++) m.Add(Quill(.302 - (Math.Abs(i - 5) * .003), i % 2 == 0).Tip(-9).Move(0, .018, 0).Roll((i - 5) * -19).Move(0, .236, -.140 - (i % 2 * .008)));
    m.Add(Tube((0, .238, -.080), (0, .238, -.158), .0200, Brass, 8), Cog(.074, .018, 10, Brass, Gold).Tip(-6).Move(0, .238, -.160), Key(1.20).Turn(34).Tip(-94).Move(0, .238, -.166));
    foreach (var s in _sides) m.Add(Mesh.Of(Dome(.062, Gold, 10, 3, .8), Dome(.042, Tint, 9, 2, 1.0).Lift(.020)).Roll(s * -52).Move(s * .108, .318, .008));
    // A neck in rings, a small head, and a very high opinion.
    var head = Mesh.Of(Spun(12, Gold, (.070, -.010), (.074, .000, Tint), (.066, .030, Gold), (.066, .036, Tint.Light), (.060, .062, Gold), (.060, .068, Tint)), Ball(.104, Tint, 16, 11).Move(0, .140, .004));
    head.Stencil(p => p.Z < .02 || p.Y < .10 ? -1 : Oval(Math.Abs(p.X) - .046, p.Y - .148, .044, .040, -10), _ => _ivory);
    foreach (var s in _sides) head.Add(Ball(.0190, Ink, 9, 6).Scale(1, 1.42, .45).Tip(-4).Turn(s * 24).Move(s * .0420, .150, .0960), Ball(.0060, Snow.Edge, 5, 4).Move((s * .0420) + .006, .162, .1035), Hull(Tint.Shade, .002, (s * .016, .178, .098), (s * .072, .184, .076), (s * .018, .190, .092), (s * .070, .196, .070), (s * .042, .184, .106)));
    head.Add(Hull(Gold, .005, (-.022, .128, .092), (.022, .128, .092), (-.017, .106, .096), (.017, .106, .096), (0, .122, .092), (0, .102, .160), (0, .134, .102), (-.006, .104, .150), (.006, .104, .150)), Tube([(-.016, .112, .108), (0, .104, .146), (.016, .112, .108)], [.0022], Walnut, 4));
    for (var i = -2; i <= 2; i++) head.Add(Mesh.Of(Tube((0, 0, 0), (0, .086 - (Math.Abs(i) * .008), 0), .0038, Gold, 4), Ball(.0140, i % 2 == 0 ? Tint.Light : Gold, 7, 5).Lift(.092 - (Math.Abs(i) * .008))).Roll(i * -21).Tip(-12).Move(0, .232, -.004));
    return m.Add(head.Scale(1.10).Tip(-6).Move(0, .378, .004));
  }

  /// <summary>One eye is for the hours, the other one for the minutes. It's never late, and always tired.</summary>
  private static Mesh OwlHead() {
    var m = Ball(R, Birch, 18, 12).Move(_center);
    m.Stencil(p => p.Z < .02 ? -1 : Math.Max(Oval(Math.Abs(p.X) - .056, p.Y - .126, .070, .072), Oval(p.X, p.Y - .070, .060, .050)), _ => _ivory);
    foreach (var s in _sides) {
      m.Add(Pin(Mesh.Of(Dial(.0520, s < 0 ? 0 : 130, s < 0 ? null : 40, Brass), Drop(.0165, Ink, 10, 2, .5).Move(0, 0, .0125), Drop(.0055, Snow.Edge, 5, 1, .5).Move(.0055, .0065, .0190)), s * 25, 5, R - .006));
      m.Add(Hull(Tint, .004, (s * .046, .218, .072), (s * .104, .196, .052), (s * .050, .232, .030), (s * .100, .212, .016), (s * .138, .292, .030)), Hull(Gold, 0, (s * .062, .220, .069), (s * .096, .208, .058), (s * .118, .262, .048), (s * .082, .222, .054)));
      for (var i = 0; i < 3; i++) m.Add(Pin(Hull(i % 2 == 0 ? Brass : Tint, .002, (-.018, .022, 0), (.018, .022, 0), (0, -.026, 0), (0, .004, .012)), s * (62 + (i * 24)), -8 - (i * 7), R - .002));
    }
    m.Add(Pin(Hull(Gold, .004, (-.017, .020, 0), (.017, .020, 0), (0, .026, .010), (0, -.030, .016), (0, .006, .036), (0, -.022, .000)), 0, -4, R - .004));
    // A cap for the one who is always right twice a day.
    m.Add(Spun(12, Gold, (.106, -.004), (.110, .004), (.104, .014, Tint), (.080, .052), (.030, .076, Gold), (0, .080)).Tip(-22).Move(0, .220, -.030), Key(.92).Tip(-24).Move(0, .282, -.058));
    for (var row = 0; row < 3; row++) for (var i = 0; i < 6; i++) m.Add(Pin(Hull((row * 6 + i) % 4 == 3 ? Brass : i % 2 == 0 ? Tint.Light : Tint, 0, (-.028, .030, -.004), (.028, .030, -.004), (-.024, -.004, 0), (.024, -.004, 0), (0, -.034, .002), (0, .004, .014)), 118 + (i * 25) + (row % 2 * 8), -28 + (row * 21), R));
    return m;
  }

  private static Mesh Owl() {
    V3 right = (-.196, .262, .090), left = (.188, .290, .108);
    var m = Mesh.Of(Stand(), Spun(14, Gold, (.146, .042), (.152, .046), (.154, .058, Tint), (.140, .120), (.120, .210, Gold), (.121, .218), (.116, .228, Tint), (.114, .300), (.092, .352, Gold), (.086, .360, Brass), (.054, .380)), Dagged(.146, .322, .062, .388, 9, Tint.Light, .014, .30));
    // Every star that he has discovered. The king has given them his own name, all of them.
    foreach (var (a, y, r) in ((double, double, double)[])[(-30, .096, .024), (8, .150, .019), (38, .090, .021), (74, .140, .018), (112, .098, .023), (150, .150, .018), (186, .092, .023), (224, .146, .019), (262, .100, .022), (300, .150, .018)]) m.Add(Layer(Star(5, r, r * .44), .0035, (int)a % 4 == 0 ? _ivory : Gold, 0, back: true).Tip(-13).Move(0, y, .1530 - ((y - .058) * .235)).Turn(a));
    foreach (var (s, hand) in ((int, V3)[])[(-1, right), (1, left)]) {
      V3 shoulder = (s * .098, .322, 0), wrist = V3.Lerp(shoulder, hand, .88);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), wrist], [.036, .044, .062], Tint.Shade, 9), Cuff(shoulder, hand, .85, .066, Gold, .012, 9), Ball(.033, Gold, 9, 6).Move(hand));
    }
    // The nightingale knows one song. After the ten-thousandth time one begins to like it.
    m.Add(Lathe(7, Walnut, .003, (.0140, -.220), (.0125, .230), (.0185, .244, Gold), (.0110, .262)).Move(right), Torus(.0560, .0072, Gold, 16, 5).Tip(90).Turn(20).Move(right + new V3(0, .322, 0)), Bird(Tint.Light, 1.24).Turn(20).Move(right + new V3(0, .270, 0)), Hull(GlowMagic, .002, (0, .024, 0), (.016, 0, .008), (-.016, 0, .008), (0, 0, -.016), (0, -.020, 0)).Move(right + new V3(0, .400, 0)));
    // The sky, small enough to be put away.
    V3 sky = left + new V3(.008, .116, .008);
    m.Add(Tube(left + new V3(0, .014, .004), sky, .0058, Birch, 6), Ball(.0215, GlowMagic, 9, 6).Move(sky));
    foreach (var (tip, roll, r, p) in ((double, double, double, Paint)[])[(74, 12, .062, Gold), (12, 22, .064, Brass), (96, 74, .058, Tint)]) m.Add(Torus(r, .0048, p, 16, 4).Tip(tip).Roll(roll).Move(sky));
    m.Add(Ball(.0095, Steel, 7, 5).Move(sky + new V3(.056, .022, .018)));
    return m.Add(OwlHead().Move(-_center).Tip(-12).Move(_center).Move(0, .378, 0));
  }

  /// <summary>
  /// A box with a tune in it. <paramref name="gap"/> says how far the lid is open; the bottom is at the origin, .30 wide and .20 deep.
  /// </summary>
  private static Mesh MusicBox(double gap, bool eyes = true) {
    var m = Mesh.Of(Box(.292, .118, .204, Tint, .006).Lift(.012), Box(.308, .018, .220, Gold, .004), Box(.306, .014, .218, Gold, .003).Lift(.122), Box(.270, .010, .182, Ink, 0).Lift(.128));
    foreach (var sx in _sides) foreach (var sz in _sides) m.Add(Ball(.0170, Gold, 7, 5).Move(sx * .138, -.008, sz * .094), Block(.016, .110, .016, Gold, .002).Move(sx * .142, .072, sz * .098));
    // Marquetry: a sun in front, a star behind it, and whatever fits on the sides.
    m.Add(Layer(Star(8, .046, .024), .004, Gold, 0).Move(0, .072, .1015), Layer(Circle(.017, 9), .007, _ivory, 0).Move(0, .072, .1015), Layer(Star(6, .046, .022), .004, Gold, 0).Turn(180).Move(0, .072, -.1015));
    foreach (var s in _sides) m.Add(Layer([(0, .034), (.024, 0), (0, -.034), (-.024, 0)], .004, _ivory, 0).Move(s * .088, .072, .1015), Layer([(0, .034), (.024, 0), (0, -.034), (-.024, 0)], .004, _ivory, 0).Turn(180).Move(s * .088, .072, -.1015));
    // The lid is round, so that nobody puts a cup on it.
    var lid = Mesh.Of(Hull(Tint, .008, (-.146, .012, .000), (.146, .012, .000), (-.146, .012, .204), (.146, .012, .204), (-.140, .062, .030), (.140, .062, .030), (-.140, .062, .174), (.140, .062, .174), (-.130, .086, .072), (.130, .086, .072), (-.130, .086, .132), (.130, .086, .132)), Hull(Gold, .003, (-.153, 0, -.006), (.153, 0, -.006), (-.153, 0, .212), (.153, 0, .212), (-.153, .015, -.006), (.153, .015, -.006), (-.153, .015, .212), (.153, .015, .212)));
    foreach (var x in (double[])[-.092, .092]) lid.Add(Hull(Gold, .002, (x - .010, .014, -.002), (x + .010, .014, -.002), (x - .010, .014, .207), (x + .010, .014, .207), (x - .010, .066, .029), (x + .010, .066, .029), (x - .010, .066, .176), (x + .010, .066, .176), (x - .010, .091, .071), (x + .010, .091, .071), (x - .010, .091, .134), (x + .010, .091, .134)));
    lid.Add(Spun(8, Gold, (.022, .084), (.012, .096), (.018, .108, Tint), (.014, .122, Gold), (0, .134)).Smooth(false).Move(0, 0, .102));
    m.Add(lid.Tip(-gap).Move(0, .137, -.102));
    if (eyes) {
      var rise = Math.Sin(gap * Math.PI / 180) * .19;
      m.Add(Hull(Ink, 0, (-.134, .128, .086), (.134, .128, .086), (-.134, .128, -.080), (.134, .128, -.080), (-.134, .134 + rise, .086), (.134, .134 + rise, .086)));
      foreach (var s in _sides) m.Add(Ball(.0225, Snow, 10, 7).Scale(1, 1.2, .5).Move(s * .040, .139 + (rise * .48), .088), Ball(.0140, Ink, 8, 5).Scale(1, 1.3, .5).Move((s * .040) - .003, .139 + (rise * .46), .0965), Ball(.0045, Snow.Edge, 5, 4).Move((s * .040) + .002, .146 + (rise * .46), .1030), Ball(.0140, Gold, 7, 5).Move(s * .104, .140, .100), Ball(.0140, Gold, 7, 5).Move(s * .080, .140, .102));
    }
    return m.Add(Lathe(9, Gold, 0, (.026, 0), (.022, .008)).Smooth(false).Roll(-90).Move(.146, .072, 0), Key(1.10).Turn(20).Roll(-90).Move(.150, .072, 0));
  }

  private static Mesh Cloak() => Mesh.Of(Stand(), // Please don't open. It hasn't finished winding itself up.
    MusicBox(17).Scale(1.14, 1.24, 1.16).Move(-.022, .068, -.006), Cog(.024, .008, 7, Gold, Brass).Tip(-90).Move(.080, .047, .172));

  private static Mesh Dancer() {
    // Once around, twice around, and the third time it's you.
    var m = Mesh.Of(Stand(.20), Twin(Tint, 0, (.117, .054, .094), (.1185, .088, .0955), (.117, .118, .094), (.117, .054, -.094), (.1185, .088, -.0955), (.117, .118, -.094)), Box(.250, .014, .204, Gold, 0).Lift(.044), Box(.248, .012, .202, Gold, 0).Lift(.114), Box(.216, .006, .170, Crimson.Shade, 0).Lift(.122));
    m.Add(Mesh.Of(Hull(Tint, .006, (-.118, 0, 0), (.118, 0, 0), (-.118, .180, 0), (.118, .180, 0), (-.110, .012, -.034), (.110, .012, -.034), (-.110, .168, -.034), (.110, .168, -.034)), Block(.226, .170, .010, Gold, 0).Move(0, .090, .002), Block(.196, .140, .012, Sky.Light, 0).Move(0, .090, .004), Layer(Star(4, .044, .020), .004, Gold, 0).Turn(180).Move(0, .090, -.0335)).Tip(-14).Move(0, .124, -.094));
    foreach (var s in _sides) m.Add(Layer([(0, .024), (.018, 0), (0, -.024), (-.018, 0)], .004, _ivory, 0).Move(s * .072, .088, .0945));
    m.Add(Layer(Star(8, .026, .014), .004, Gold, 0).Move(0, .088, .0945), Spun(12, Gold, (.044, .126), (.044, .134), (.012, .138, Steel), (.009, .170), (0, .170)), Key(.95).Turn(20).Roll(-90).Move(.118, .088, -.010));
    // On one leg, and on that one since the year she was made.
    m.Add(Rod((0, .166, 0), (.004, .286, 0), .0130, .0230, _ivory), Lathe(7, Tint, 0, (.0100, .150), (.0190, .160), (.0170, .184)).Smooth(false), Rod((.014, .290, 0), (.092, .262, .034), .0240, .0200, _ivory), Ball(.0205, Brass, 8, 5).Move(.092, .262, .034), Rod((.092, .262, .034), (.030, .222, .040), .0170, .0130, _ivory, 7), Ball(.0165, Tint, 7, 5).Move(.028, .220, .040));
    m.Add(Dagged(.150, .280, .046, .318, 11, Tint, .008, .30), Dagged(.126, .304, .044, .332, 10, _ivory.Down, .007, .30), Spun(12, Gold, (.046, .318), (.050, .324, Tint), (.060, .362), (.058, .378, Gold), (.044, .392, _ivory), (.020, .404)));
    foreach (var (shoulder, elbow, hand, tip, roll) in ((V3, V3, V3, double, double)[])[((-.052, .378, 0), (-.128, .412, .010), (-.124, .498, .044), -10, 24), ((.052, .378, 0), (.120, .354, .050), (.170, .352, .116), 58, -34)])
      m.Add(Arm(shoulder, hand, .0215, elbow), Scimitar(.158).Scale(hand.X < 0 ? 1 : -1, 1, 1).Outward().Tip(tip).Roll(roll).Move(hand));
    var head = Mask(16, gears: false).Add(Bowl(Walnut, 12, .010, 34, 0, 13), Ball(.050, Walnut, 8, 6).Move(0, .282, -.056), Torus(.036, .010, Tint, 10, 5).Tip(-24).Move(0, .254, -.046));
    for (var i = -2; i <= 2; i++) head.Add(Hull(Gold, 0, (-.016, 0, 0), (.016, 0, 0), (0, .044 - (Math.Abs(i) * .007), 0), (0, .010, .008), (0, .006, -.006)).Tip(-20).Move(0, 0, .1340).Turn(i * 17).Move(0, .226, -.052));
    return m.Add(head.Move(-_center).Tip(-12).Move(_center).Scale(.80).Move(0, .392, 0));
  }

  // The large one --------------------------------------------------------------------------------------------------------------------------

  private static Mesh Giant() {
    // Somebody has to shovel. It has been his turn for a hundred and forty years.
    var m = Mesh.Of(Stand(.295), Spun(18, Brass, (.120, .150), (.196, .188, Gold), (.208, .200), (.212, .216, Tint), (.232, .330), (.228, .410, Gold), (.226, .426), (.218, .436, _ivory), (.196, .508, Gold), (.186, .524), (.150, .552, Brass), (.100, .590), (.092, .606)));
    foreach (var s in _sides) {
      m.Add(Lathe(10, _ivory, 0, (.062, .086), (.061, .108), (.058, .140), (.056, .180)).Smooth(false).Move(s * .100, 0, 0), Spun(10, Brass, (.070, .150), (.076, .160), (.066, .186)).Smooth(false).Move(s * .100, 0, 0), Twin(Brass, .010, (.062, 0, -.080), (.068, 0, .098), (.054, .062, -.070), (.054, .054, .062)).Turn(s * 8).Move(s * .104, .042, .012));
      foreach (var x in (double[])[-.034, 0, .034]) m.Add(Drop(.0125, Gold, 7, 1, .7).Tip(-34).Move(x, .026, .0815).Turn(s * 8).Move(s * .104, .042, .012));
      for (var i = 0; i < 5; i++) m.Add(Drop(.0120, Gold, 6, 1, .75).Tip(-6).Move(0, .236, .2118).Turn(s * (46 + (i * 28))));
    }
    // The door is open, because it's warm in there.
    m.Add(Spun(16, Gold, (.104, -.030), (.104, .014), (.086, .022), (.080, .006, Ink), (0, .004)).Tip(86).Move(0, .322, .216));
    m.Add(Mesh.Of(Hull(GlowLava, 0, (-.062, -.052, 0), (.062, -.052, 0), (-.056, -.012, 0), (.056, -.012, 0), (0, .034, 0), (-.036, .018, 0), (.040, .012, 0), (0, -.030, .010)), Hull(GlowFire, 0, (-.040, -.052, .004), (.040, -.052, .004), (-.030, -.012, .004), (.034, -.018, .004), (.006, .014, .004), (0, -.030, .014))).Tip(-4).Move(0, .322, .222));
    m.Add(Small().Scale(.50).Turn(16).Move(-.030, .256, .222), Mesh.Of(Tube((0, -.040, 0), (0, .078, 0), .0042, Birch, 5), Plate([(-.016, 0), (.016, 0), (.018, -.034), (-.018, -.034)], .006, Iron, 0).Lift(-.034), Rock(.010, .008, .009, 9, 3, Ink, 0).Move(0, -.050, .006)).Roll(34).Tip(-16).Move(.018, .300, .252));
    m.Add(Mesh.Of(Spun(16, Gold, (.098, -.008), (.098, .008), (.084, .014, Tint), (.030, .018, Gold), (0, .020)).Tip(90), Block(.044, .010, .010, Gold, 0).Move(-.040, 0, .018)).Move(.098, 0, 0).Turn(-62).Move(.104, .322, .204));
    // Shoulders that can be lifted off with a crane.
    foreach (var s in _sides) m.Add(Mesh.Of(Cog(.104, .034, 11, Brass, Gold).Tip(-90), Dome(.076, Tint, 12, 3, .72).Lift(.012), Ball(.018, Gold, 8, 5).Lift(.070)).Roll(s * -42).Move(s * .188, .492, 0));
    V3 right = (-.274, .306, .162), left = (.268, .274, .134);
    foreach (var (s, hand) in ((int, V3)[])[(-1, right), (1, left)]) {
      V3 shoulder = (s * .190, .470, 0), elbow = (s * .306, .388, .026);
      m.Add(Rod(shoulder, elbow, .052, .048, _ivory, 10), Ball(.060, Brass, 11, 7).Move(elbow), Rod(elbow, V3.Lerp(elbow, hand, .9), .044, .054, _ivory, 10), Cuff(elbow, hand, .62, .072, Tint, .050, 11), Ball(.066, Gold, 11, 8).Move(hand));
      for (var i = 0; i < 4; i++) m.Add(Block(.026, .044, .030, Gold.Light, .006).Move((i - 1.5) * .0285, -.004, .052 - (Math.Pow(i - 1.5, 2) * .004)).Turn(s * -8).Move(hand));
    }
    // The pendulum of the great clock. Since then it has been a quarter past four.
    var pendulum = Mesh.Of(Rod((0, -.110, 0), (0, .150, 0), .0170, .0170, Walnut), Torus(.022, .0070, Gold, 10, 5).Tip(90).Move(0, -.128, 0));
    foreach (var x in (double[])[-.030, 0, .030]) pendulum.Add(Tube([(x, .110, 0), (x, .170, 0), (x, .330, 0), (x, .390, 0)], [.0095], x == 0 ? Steel : Gold, 7));
    foreach (var y in (double[])[.110, .240, .368]) pendulum.Add(Block(.094, .022, .030, Brass, .004).Move(0, y, 0));
    foreach (var turn in (double[])[0, 180]) pendulum.Add(Mesh.Of(Spun(20, Brass, (.124, -.001), (.130, .012, Gold), (.118, .026, Gold.Light), (.112, .025, Brass), (.080, .034, Gold), (.074, .038, Tint), (.030, .044, Gold), (0, .046)).Tip(90), Layer(Star(8, .062, .030), .003, _ivory, 0).Move(0, 0, .0405)).Turn(turn).Move(0, .480, 0));
    m.Add(pendulum.Tip(-10).Roll(17).Move(right));
    m.Add(Mesh.Of(Cog(.096, .022, 11, Brass, Gold), Key(2.9).Turn(30).Tip(-90).Move(0, 0, -.006)).Move(0, .372, -.226));
    var head = Mask().Add(Turban(key: false), Spun(10, Brass, (.036, .286), (.032, .350), (.042, .356, Gold), (.042, .370), (.030, .371, Ink), (0, .368)).Move(0, 0, -.060), Puffs(Snow, ((.004, .396, -.062), .026), ((.030, .426, -.072), .032), ((.068, .452, -.086), .024)));
    return m.Add(head.Move(-_center).Tip(-10).Move(_center).Scale(1.36).Move(0, .584, .010));
  }

  // Those who are carried ------------------------------------------------------------------------------------------------------------------

  /// <summary>In the saddle, from the seat at the origin; the neck is .222 higher.</summary>
  private static Mesh Perched(bool key = true) {
    var m = Spun(12, Gold, (.080, 0), (.084, .010, Tint), (.086, .050, Gold), (.082, .058, Brass), (.056, .068), (.056, .076), (.080, .086, Gold), (.086, .094, Tint), (.096, .144), (.074, .192, Gold), (.068, .198, Brass), (.046, .224));
    m.Add(Works(.024).Tip(-4).Move(0, .128, .0915));
    foreach (var s in _sides) m.Add(Tube([(s * .040, .026, .004), (s * .094, .012, .046)], [.030, .026], _ivory, 8), Ball(.0290, Brass, 8, 6).Move(s * .096, .010, .048), Tube([(s * .096, .008, .046), (s * .102, -.090, .038)], [.0200, .0230], _ivory, 8), Twin(Gold, .007, (.022, 0, -.036), (.026, 0, .044), (.018, .034, -.030), (.020, .028, .022)).Turn(s * 8).Move(s * .103, -.122, .040));
    return key ? m.Add(Key(1.05).Turn(34).Tip(-90).Move(0, .136, -.086)) : m;
  }

  private static Mesh Rider() {
    // Goes wherever somebody pulls. Usually it's the general.
    var m = LongStand(.205, .300);
    m.Add(Twin(Brass, .014, (.062, .160, -.150), (.070, .244, -.145), (.034, .276, -.120), (.074, .150, 0), (.052, .266, 0), (.062, .160, .125), (.066, .246, .125), (.032, .278, .110)), Twin(Brass, .012, (.046, .215, .070), (.046, .200, .150), (.030, .400, .118), (.032, .345, .195)), Twin(_ivory, .010, (.036, .432, .120), (.036, .355, .150), (.027, .330, .270), (.025, .285, .262), (.032, .420, .170)));
    for (var i = 0; i < 6; i++) m.Add(Plate(Petal(.036, .070), .018, i % 2 == 0 ? Tint : Tint.Light, .004).Turn(90).Tip(-20 - (i * 9)).Move(0, .432 - (i * .034), .108 - (i * .011)));
    m.Add(Tube(Curve(3, (0, .248, -.130), (0, .280, -.205), (0, .190, -.250), (0, .130, -.226)), [.014, .018, .024, .029, .031, .029, .024, .017, .010, .002], Tint, 7), Lathe(8, Gold, .002, (.021, 0), (.021, .018)).Tip(-66).Move(0, .252, -.150));
    foreach (var s in _sides) {
      m.Add(Hull(Gold, .004, (s * .014, .428, .128), (s * .038, .428, .128), (s * .026, .428, .150), (s * .028, .480, .132)), Eye((s * .0350, .388, .186), s * 66, 8, .60, -s), Ball(.0050, Walnut, 5, 4).Move(s * .015, .318, .2660));
      m.Add(Works(.034).Turn(s * 90).Move(s * .0730, .196, .012));
      foreach (var z in (double[])[-.112, .100]) {
        m.Add(Hull(Brass, .007, (s * .024, .190, z - .030), (s * .066, .190, z - .028), (s * .024, .190, z + .030), (s * .066, .190, z + .028), (s * .032, .092, z - .014), (s * .056, .092, z - .014), (s * .032, .092, z + .014), (s * .056, .092, z + .014)));
        m.Add(Spun(12, Walnut, (.044, -.010), (.044, .010, Gold), (.034, .012, Walnut), (.030, .008), (.013, .010, Gold), (.011, .018), (0, .018)).Smooth(false).Roll(s * -90).Move(s * .058, .086, z));
      }
    }
    m.Add(Twin(Tint, .010, (.084, .184, -.105), (.084, .184, .050), (.058, .284, -.105), (.058, .284, .050)), Twin(Gold, .003, (.0865, .178, -.108), (.0865, .178, .053), (.0855, .192, -.107), (.0855, .192, .052)));
    // A cord with a wooden bead, for walks.
    m.Add(Tube([(0, .176, .140), (.006, .110, .200), (.020, .060, .232), (.066, .052, .246)], [.0042], Straw, 5), Ball(.0190, Tint, 9, 6).Move(.078, .061, .250), Ball(.0110, Gold, 7, 5).Move(.060, .053, .246));
    m.Add(Perched().Move(0, .286, -.035));
    V3 right = (-.168, .388, .055), left = (.086, .386, .080);
    m.Add(Arm((-.090, .436, -.035), right, .028), Arm((.090, .436, -.035), left, .028), Spear(.62, .30, Gold).Tip(13).Roll(6).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(2, left, (.050 + (s * .024), .360, .150), (s * .026, .322, .236)), [.0042], Walnut, 4));
    return m;
  }

  private static Mesh Knight() {
    // Leonardo built one that had lilies in its chest. This one is from before the lilies.
    var m = LongStand(.205, .305);
    m.Add(Twin(Brass, .016, (.058, .150, -.148), (.066, .232, -.142), (.034, .272, -.122), (.072, .144, 0), (.076, .236, 0), (.044, .272, 0), (.066, .148, .124), (.074, .250, .122), (.040, .292, .104)));
    foreach (var s in _sides) foreach (var z in (double[])[-.124, .104]) m.Add(Lathe(8, Brass, 0, (.028, .076), (.034, .180)).Smooth(false).Move(s * .058, 0, z), Spun(9, Gold, (.0230, 0), (.0230, .010), (.012, .014), (0, .014)).Smooth(false).Roll(s * -90).Move(s * .086, .126, z), Twin(_ivory, .008, (.030, 0, -.030), (.036, 0, .040), (.024, .040, -.026), (.028, .034, .024)).Move(s * .058, .042, z + .008));
    m.Add(Twin(Gold, .005, (.114, .072, -.166), (.112, .072, .074), (.111, .094, -.164), (.109, .094, .073)), Twin(Tint, .010, (.110, .090, -.163), (.108, .090, .072), (.080, .262, -.154), (.078, .266, .070), (.040, .292, -.128), (.040, .294, .060)));
    foreach (var s in _sides) {
      for (var i = 0; i < 2; i++) m.Add(Layer(Star(4, .030, .012), .003, i % 2 == 0 ? Gold : _ivory, 0).Tip(-9.6).Turn(s * 90).Move(s * .1015, .146, -.118 + (i * .118)));
      m.Add(Lathe(9, Gold, 0, (.030, 0), (.026, .010)).Smooth(false).Roll(s * -100).Move(s * .088, .218, -.082));
    }
    m.Add(Key(1.62).Turn(20).Roll(-94).Move(.092, .220, -.082));
    // Whoever has no hair needs a wheel.
    var head = Mesh.Of(Gear(.138, .030, 12, Mustard).Move(0, 0, -.020), Cog(.116, .026, 12, Walnut, Walnut).Roll(14).Move(0, 0, -.004), Ball(.080, _ivory, 14, 9).Scale(1, .98, .86).Move(0, .004, .010));
    head.Add(Twin(_ivory, .010, (.034, -.004, .060), (.040, -.046, .052), (.028, -.010, .104), (.030, -.042, .100)), Twin(Walnut, .003, (.018, .004, .092), (.015, .002, .110), (0, -.016, .108), (.012, .006, .084)), Tube([(-.026, -.034, .104), (-.012, -.040, .107), (0, -.030, .108), (.012, -.040, .107), (.026, -.034, .104)], [.0028], Walnut, 4), Tube((0, -.014, .108), (0, -.030, .108), .0026, Walnut, 4));
    foreach (var s in _sides) {
      head.Add(Eye((s * .036, .026, .070), s * 24, 6, .92), Spun(9, Brass, (.026, -.008), (.028, .006, Tint), (.018, .008), (0, .006)).Smooth(false).Tip(90).Roll(s * -30).Move(s * .066, .082, .004));
      for (var i = 0; i < 2; i++) head.Add(Tube((s * .028, -.026 - (i * .010), .096), (s * .088, -.016 - (i * .024), .092), .0018, Gold, 4));
    }
    m.Add(head.Tip(-10).Move(0, .312, .186), Tube([(0, .244, .110), (0, .296, .176)], [.066, .056], Brass, 9).Smooth(false));
    m.Add(Spring(.0150, .110, 4, Gold, .0046).Tip(-58).Move(0, .246, -.158), Ball(.026, Walnut, 8, 6).Scale(1, 1.3, 1).Tip(-58).Move(0, .312, -.266));
    m.Add(Perched(key: false).Move(0, .306, -.055), Key(1.05).Turn(34).Tip(-90).Move(0, .442, -.141));
    V3 right = (-.164, .392, .060), left = (.122, .378, .066);
    m.Add(Arm((-.092, .456, -.055), right, .029), Arm((.092, .456, -.055), left, .029), Lance(Gold).Tip(22).Roll(5).Move(right));
    return m.Add(Tube(Curve(2, left, (.110, .372, .130), (.062, .356, .172)), [.0045], Walnut, 4));
  }

  private static Mesh Catapult() {
    // The elephant tells the time. The dragon says when. And the small one with the hammer only works here.
    Paint hide = Granite;
    var m = Mesh.Of(Box(.196, .018, .380, Walnut, .004).Move(0, .080, -.010), Box(.206, .010, .390, Gold, .002).Move(0, .076, -.010));
    foreach (var s in _sides) {
      foreach (var z in (double[])[-.146, .126]) {
        m.Add(Spun(14, Walnut, (.066, -.013), (.066, .013, Gold), (.053, .015, Walnut), (.050, .008), (.018, .011, Gold), (.014, .020), (0, .020)).Smooth(false).Roll(s * -90).Move(s * .118, .066, z), Lathe(8, hide, 0, (.036, .096), (.033, .124), (.042, .180)).Smooth(false).Move(s * .058, 0, z * .84));
        for (var i = 0; i < 3; i++) m.Add(Block(.098, .010, .012, Gold, 0).Roll(i * 60).Turn(90).Move(s * .1300, .066, z));
      }
    }
    m.Add(Twin(hide, .020, (.076, .136, -.172), (.094, .206, -.168), (.052, .282, -.138), (.090, .126, 0), (.106, .206, 0), (.060, .298, 0), (.076, .140, .106), (.088, .216, .106), (.048, .288, .094)));
    m.Add(Twin(Gold, .004, (.117, .140, -.120), (.117, .140, .062), (.115, .156, -.119), (.115, .156, .061)), Twin(Tint, .009, (.113, .152, -.118), (.113, .152, .060), (.104, .238, -.116), (.102, .238, .060), (.056, .308, -.106), (.056, .310, .054)));
    foreach (var s in _sides) m.Add(Dial(.040, s * 60, s * -80).Tip(-6).Turn(s * 90).Move(s * .1080, .202, -.030));
    // The front end.
    var head = Mesh.Of(Twin(hide, .014, (.058, -.040, -.050), (.066, .040, -.050), (.036, .090, -.036), (.056, -.044, .034), (.060, .038, .034), (.032, .080, .026), (.034, -.030, .070), (.036, .040, .072)));
    foreach (var s in _sides) {
      (double, double)[] ear = [(0, .050), (.044, .070), (.092, .052), (.110, .000), (.092, -.056), (.044, -.070), (.010, -.036)];
      head.Add(Mesh.Of(Plate([.. ear], .014, hide, .004), Plate([.. ear.Select(p => ((p.Item1 * .72) + .020, p.Item2 * .70))], .0185, Tint, 0)).Scale(s, 1, 1).Outward().Turn(s * 26).Move(s * .056, .026, -.018), Eye((s * .0500, .036, .054), s * 40, 6, .72, -s), Tube([(s * .032, -.022, .056), (s * .042, -.046, .098), (s * .038, -.030, .134)], [.0125, .0105, .001], _ivory, 7));
    }
    head.Add(Tube(Curve(3, (0, .000, .062), (0, -.062, .092), (0, -.100, .124), (0, -.074, .158), (0, -.026, .160)), [.034, .032, .029, .027, .025, .023, .021, .020, .019, .018, .017, .016, .017], hide, 8).Banded(8, hide, hide, hide.Light), Twin(Tint, .004, (.034, .066, .046), (.010, .046, .076), (.036, .088, -.020), (.022, .088, .026)), Hull(Gold, .002, (0, .072, .060), (.013, .054, .070), (-.013, .054, .070), (0, .034, .080), (0, .056, .086)));
    m.Add(head.Move(0, .256, .132));
    // The tower, the axle, and the animal that has been told to hold on to that ball until the hour is full.
    m.Add(Box(.132, .020, .150, Walnut, .004).Move(0, .304, -.034), Box(.142, .010, .160, Gold, .002).Move(0, .3018, -.034));
    foreach (var s in _sides) m.Add(Hull(Walnut, .004, (s * .050, .320, -.092), (s * .066, .320, -.092), (s * .050, .320, .030), (s * .066, .320, .030), (s * .050, .430, -.048), (s * .066, .430, -.048), (s * .050, .430, -.016), (s * .066, .430, -.016)), Cog(.040, .012, 9, Brass, Gold).Turn(90).Move(s * .078, .412, -.032));
    m.Add(Tube((-.086, .412, -.032), (.086, .412, -.032), .0095, Gold, 7));
    V3[] back = Curve(3, (0, .346, .058), (0, .366, .020), (0, .412, -.032), (0, .470, -.086), (0, .534, -.120));
    m.Add(Tube(back, [.004, .009, .014, .018, .021, .023, .024, .024, .024, .023, .022, .022, .023], Tint, 8).Banded(8, Tint, Tint, Tint.Light));
    for (var i = 4; i < 12; i += 1) m.Add(Hull(Gold, 0, (-.004, 0, -.010), (.004, 0, -.010), (-.004, 0, .010), (.004, 0, .010), (0, .020, 0)).Aim((0, .62, .78)).Move(back[i] + new V3(0, .014, .018)));
    var dragon = Mesh.Of(Twin(Tint, .004, (.020, -.012, -.014), (.022, .014, -.012), (.012, .024, -.008), (.018, .020, .042), (.016, .030, .038)), Twin(Tint.Shade, .003, (.018, -.012, -.010), (.016, -.030, .052), (.018, -.018, .056)), Ball(.056, Gold, 13, 9).Move(0, .006, .088));
    foreach (var s in _sides) dragon.Add(Hull(Tint, .003, (s * .026, .010, .020), (s * .044, .014, .046), (s * .050, .012, .094), (s * .040, .004, .134), (s * .030, .026, .030), (s * .050, .026, .090), (s * .046, .022, .094)), Ball(.0085, Snow, 7, 5).Move(s * .020, .028, .012), Ball(.0050, Ink, 5, 4).Move(s * .0245, .030, .0165), Tube([(s * .012, .024, -.004), (s * .024, .048, -.020), (s * .022, .066, -.018)], [.0070, .0055, .001], Gold, 5));
    m.Add(dragon.Tip(-62).Move(0, .546, -.124));
    // Bong.
    m.Add(Small().Scale(.56).Move(0, .322, .112));
    foreach (var s in _sides) m.Add(Tube([(s * .028, .386, .112), (s * .050, .378, .134), (s * .044, .394, .158)], [.0085], _ivory, 6), Ball(.0100, Gold, 6, 4).Move(s * .044, .394, .158));
    m.Add(Tube((-.044, .384, .158), (-.044, .440, .164), .0042, Birch, 5), Block(.030, .016, .016, Gold, .002).Move(-.044, .444, .165));
    return m.Add(Flag(.32, .14, .090).Move(.074, .100, -.186), Tube([(0, .196, -.170), (.010, .160, -.200), (.014, .124, -.200)], [.0100, .0080, .0055], hide, 5), Ball(.0110, Ink, 6, 4).Scale(1, 1.6, 1).Move(.014, .114, -.200));
  }

  // Afloat ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>At the helm, and wound up until Thursday. The neck is .332 high, times the size.</summary>
  private static Mesh Mate(V3 right, V3 left, double k = .64, bool key = true) {
    var m = Spun(12, Gold, (.120, 0), (.124, .008, Tint), (.106, .110, Gold), (.106, .120, Brass), (.062, .134), (.062, .146), (.096, .166, Gold), (.100, .174, Tint), (.116, .240), (.090, .300, Gold), (.082, .308, Brass), (.050, .332));
    m.Add(Works(.030).Tip(-5).Move(0, .222, .1105), Arm((-.102, .262, 0), right, .030), Arm((.102, .262, 0), left, .030));
    return (key ? m.Add(Key(1.20).Turn(34).Tip(-90).Move(0, .232, -.104)) : m).Scale(k);
  }

  private static readonly V3 _steer = (.108, .178, .112);
  private static V3 Mirrored(V3 at) => at with { X = -at.X };

  /// <summary>Square, with a wheel on it that turns nothing.</summary>
  private static Mesh Sail(double w, double h, double belly, double r) {
    var m = Units.Sail(w, h, belly, Tint, (_, v) => v is < .2 or > .8);
    var emblem = Mesh.Of(Cog(r, .006, 10, _ivory, _ivory).Move(0, 0, .004), Layer(Circle(r * .52, 12), .0075, Tint, 0), Layer(Star(6, r * .40, r * .20), .0118, Gold, 0));
    return m.Add(emblem.Move(0, h * .49, .0015).OnSail(w, h, belly));
  }

  private static Mesh Raft() {
    // Tea for two. The other one is late, and so is the servant whose tray this was.
    (double X, double Z)[] Edge(double x, double z, double c) => [(-x + c, -z), (x - c, -z), (x, -z + c), (x, z - c), (x - c, z), (-x + c, z), (-x, z - c), (-x, -z + c)];
    var m = Mesh.Of(Slab(Edge(.184, .222, .060), .030, Brass, .006).Lift(-.030), Slab(Edge(.206, .244, .068), .020, Brass, .005).Lift(-.006), Slab(Edge(.178, .216, .056), .005, Tint, .001).Lift(.0145), Slab(Edge(.150, .188, .046), .003, Gold, 0).Lift(.0195), Slab(Edge(.140, .178, .042), .003, Tint.Light, 0).Lift(.0205));
    (double X, double Z)[] rim = Edge(.200, .238, .066);
    m.Add(Sweep([.. rim.Append(rim[0]).Select(p => new V3(p.X, .030, p.Z))], 5, (_, _) => .0125, Gold));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .196, .034, -.066), (s * .236, .066, -.040), (s * .236, .066, .040), (s * .196, .034, .066)), [.0095], Gold, 6));
    for (var i = 0; i < 8; i++) m.Add(Layer(Petal(.044, .100, .5), .0025, i % 2 == 0 ? Gold : _ivory, 0).Tip(-90).Move(0, 0, -.018).Turn(i * 45).Move(0, .0236 + (i % 2 * .0009), 0));
    // The pot, two glasses, and sugar.
    m.Add(Mesh.Of(Spun(12, Brass, (.026, 0), (.030, .006), (.050, .030), (.054, .052, Gold), (.048, .072, Brass), (.028, .092, Gold), (.030, .098, Tint), (.020, .112), (.006, .120, Gold), (.011, .130), (0, .140)), Tube(Curve(2, (.044, .040, 0), (.076, .062, 0), (.084, .100, 0)), [.0125, .0110, .0095, .0080, .0070], Brass, 7), Tube(Curve(2, (-.046, .076, 0), (-.086, .078, 0), (-.080, .036, 0), (-.050, .032, 0)), [.0060], Gold, 5)).Turn(-150).Move(.104, .020, -.046));
    foreach (var (x, z) in ((double, double)[])[(.112, .076), (.060, .132)]) m.Add(Spun(9, Gold, (.027, 0), (.029, .005), (.014, .006, Terracotta), (.012, .008), (.015, .034, Ice), (.017, .044), (.014, .044, Terracotta.Light), (0, .036)).Move(x, .022, z));
    foreach (var (x, z, turn) in ((double, double, double)[])[(.120, .132, 20), (.136, .118, 60), (.130, .128, 5)]) m.Add(Box(.015, .013, .015, Snow, 0).Turn(turn).Move(x, .022 + (turn < 10 ? .013 : 0), z));
    // A parasol makes a good sail as long as it doesn't change its mind.
    m.Add(Units.Mast(.560, .0130).Move(.036, .014, -.204));
    var shade = new Mesh();
    const int panels = 12;
    var skin = Lathe(panels, Tint, (.186, 0), (.150, .036), (.086, .060), (0, .070)).Smooth(false).Repaint((c, _, p) => (int)Math.Round((Math.Atan2(c.X, c.Z) / Math.Tau * panels) + panels) % 3 == 0 ? _ivory : p);
    skin.Map(p => p.Y > .001 || Math.Abs(p.X) + Math.Abs(p.Z) < .01 ? p : p with { Y = -.012 * (1 - Math.Abs(Math.Cos(Math.Atan2(p.X, p.Z) * panels / 2))) });
    skin.Polys.RemoveAll(p => p.Normal.Y < -.9);
    shade.Add(skin.Lined(p => p - new V3(0, .004, 0), p => p.Light, p => p.Shade), Tube((0, -.086, 0), (0, .088, 0), .0065, Walnut, 6), Cone(.010, .028, Gold, 6).Lift(.076), Tube(Curve(2, (0, -.084, 0), (0, -.112, 0), (.018, -.126, 0), (.032, -.110, 0)), [.0072], Gold, 5));
    for (var i = 0; i < 6; i++) shade.Add(Tube((0, .016, 0), (0, .026, .142), .0026, Gold, 4).Turn(i * 60), Ball(.0075, Gold, 5, 4).Move(0, -.002, .186).Turn(i * 60));
    m.Add(shade.Tip(78).Turn(6).Move(.036, .428, -.168).Wind(_ => .12), Torus(.0170, .0050, Straw, 8, 4).Move(.036, .418, -.204), Pennant(.12, .07).Move(.042, .572, -.204));
    V3 right = (-.196, .200, .100);
    return m.Add(Mate(right, _steer, .56).Move(-.064, .024, .080), Mesh.Of(Tube((0, .066, 0), (0, -.150, 0), .0090, Birch, 6), Ball(.030, Gold, 9, 6).Scale(1, 1.4, .5).Lift(-.170)).Tip(8).Roll(-10).Move((right * .56) + new V3(-.064, .034, .080)));
  }

  private static Mesh Scout() {
    // It has been promised a pond.
    double[] z = [-.268, -.250, -.200, -.130, -.050, .040, .120, .190, .240, .262], r = [.012, .026, .044, .066, .084, .090, .084, .068, .048, .030];
    var m = Tube([.. z.Select(v => new V3(0, .024 + (v < -.13 ? (-.13 - v) * .30 : 0), v))], r, Brass, 12).Scale(.86, 1, 1);
    // Scales: every other one is polished.
    for (var i = 0; i < 9 * 12; i++) { var (ring, side) = (i / 12, i % 12); m.Polys[i].P = ring > 6 ? Gold : (ring + side) % 2 == 0 ? Gold : Brass; m.Polys[i].Smooth = false; }
    m.Repaint((c, _, p) => c.Y < -.030 ? _ivory : p);
    m.Add(Torus(.0260, .0100, Gold.Light, 10, 5).Tip(90).Move(0, .024, .264), Lathe(9, Ink, 0, (.0230, 0), (.0230, .002)).Tip(90).Move(0, .024, .263), Torus(.0840, .0075, Tint, 14, 5).Scale(.88, 1, 1.02).Tip(84).Move(0, .024, .128));
    foreach (var s in _sides) {
      m.Add(Lathe(10, Gold, 0, (.030, -.004), (.028, .006)).Smooth(false).Tip(90).Turn(s * 66).Move(s * .0560, .052, .196), Ball(.0220, Snow, 9, 6).Scale(1, 1, .6).Turn(s * 66).Move(s * .0600, .052, .1985), Ball(.0130, Ink, 8, 5).Scale(1, 1, .6).Turn(s * 58).Move(s * .0690, .054, .2050), Ball(.0042, Snow.Edge, 5, 4).Move(s * .0730, .061, .2100));
      m.Add(Plate([(0, 0), (.030, .034), (.112, .030), (.096, .008), (.106, -.016), (.080, -.026), (.074, -.050), (.040, -.040), (.004, -.026)], .010, Tint, .002).Tip(-90).Scale(s, 1, 1).Outward().Roll(s * -16).Turn(s * 14).Move(s * .068, .016, .070), Plate([(0, 0), (.060, .020), (.054, -.004), (.050, -.030), (.010, -.024)], .009, Tint.Light, .002).Tip(-90).Scale(s, 1, 1).Outward().Roll(s * -20).Turn(s * 30).Move(s * .044, .014, -.130));
    }
    // The tail fin steers. The key does the rest.
    var tail = Plate([(0, -.016), (0, .016), (.036, .062), (.108, .112), (.092, .060), (.112, .022), (.090, -.008), (.100, -.052), (.036, -.036)], .012, Tint, .003);
    for (var i = 0; i < 3; i++) tail.Add(Block(.066, .0045, .0155, Gold, 0).Move(.048, 0, 0).Roll(-30 + (i * 32)));
    m.Add(tail.Turn(90).Move(0, .062, -.256), Key(1.18).Turn(90).Tip(-14).Move(0, .092, -.170));
    m.Add(Spun(12, Gold, (.072, .096), (.076, .106), (.066, .112)).Smooth(false).Scale(1, 1, 1.12).Move(0, 0, .070));
    m.Add(Peg(.0130, .560, Brass, .003, 8).Move(0, .090, -.076), Ball(.0170, Gold, 8, 5).Move(0, .664, -.076));
    // The other fin.
    (double X, double Y)[] tips = [(.286, .046), (.262, .150), (.206, .254), (.128, .350), (.030, .452)];
    var fin = new List<(double, double)> { (.018, .008) };
    for (var i = 0; i < tips.Length; i++) { fin.Add(tips[i]); if (i + 1 < tips.Length) fin.Add(((tips[i].X + tips[i + 1].X) * .46, .008 + ((tips[i].Y + tips[i + 1].Y) * .46))); }
    var sail = Plate([.. fin], .012, Tint, .003);
    foreach (var (x, y) in tips) sail.Add(Tube([(.018, .012, 0), (x * .60, .010 + (y * .60), 0), (x * 1.02, .006 + (y * 1.02), 0)], [.0095, .0090, .0086], Gold, 5), Ball(.0105, _ivory, 6, 4).Move(x * 1.03, .006 + (y * 1.03), 0));
    m.Add(sail.Turn(62).Move(0, .176, -.076).Wind(_ => .16), Pennant(.15, .07).Turn(35).Move(0, .584, -.076));
    return m.Add(Mate(Mirrored(_steer), _steer, .62).Move(0, .094, .070));
  }

  private static Mesh Rammer() {
    // A corkscrew. The other ship is the bottle.
    Paint skin = Stone.Light;
    var m = Units.Boat(.60, .138, .108, skin, Tint, .04, .06).Repaint((c, n, p) => p.Ramp == Birch.Ramp ? Oak : n.Y < -.35 ? _ivory : p);
    m.Add(Ball(.098, skin, 14, 10).Scale(1.02, .92, 1.16).Stencil(p => -p.Y - .030 + (p.Z * .10), _ => _ivory).Move(0, .052, .250), Tube([(-.052, .024, .334), (0, .014, .360), (.052, .024, .334)], [.0036], Ink, 4));
    foreach (var s in _sides) m.Add(Eye((s * .0812, .070, .2966), s * 60, 10, 1.05, -s), Plate([(0, 0), (.034, .020), (.090, -.004), (.076, -.030), (.024, -.036)], .012, skin.Shade, .003).Tip(-80).Scale(s, 1, 1).Outward().Roll(s * -20).Move(s * .082, .016, .212));
    foreach (var (x, z, k) in ((double, double, double)[])[(-.040, .286, .014), (.030, .306, .011), (.052, .264, .013)]) m.Add(Drop(k, skin.Shade, 7, 1, .15).Tip(-72).Move(x, .1385 - (Math.Abs(z - .262) * .46) - (Math.Abs(x) * .22), z));
    // Three hundred turns to the inch.
    m.Add(Spun(10, Gold, (.042, -.010), (.046, .008), (.038, .020)).Smooth(false).Tip(64).Move(0, .118, .306), Sweep([.. Enumerable.Range(0, 13).Select(i => new V3(0, .120 + (i * .0078), .312 + (i * .0150)))], 4, (i, k) => (.034 - (i * .0026)) * (k % 2 == 0 ? 1 : .78), Gold, 32, false).Repaint((c, n, p) => Math.Abs(n.X) > .5 ? Brass : p));
    m.Add(Plate([(0, -.018), (0, .018), (.044, .036), (.076, .100), (.098, .092), (.088, .030), (.080, 0), (.088, -.030), (.098, -.092), (.076, -.100), (.044, -.036)], .016, skin, .004).Tip(-90).Tip(-24).Turn(90).Move(0, .110, -.300));
    // The engine, and the whole crew.
    m.Add(Cog(.060, .016, 10, Brass, Gold).Turn(90).Move(-.034, .166, .148), Cog(.042, .016, 8, Gold, Tint).Turn(90).Move(-.0355, .172, .236), Block(.020, .110, .046, Walnut, .003).Move(-.056, .150, .150), Tube((-.060, .166, .148), (.052, .166, .148), .0080, Steel, 6), Tube([(.052, .166, .148), (.052, .204, .120)], [.0070], Steel, 5), Ball(.0130, Walnut, 7, 5).Move(.064, .206, .120));
    m.Add(Units.Mast(.54, .016).Move(0, .09, -.170), Units.Yard(.36).Move(0, .590, -.158), Sail(.34, .290, .046, .076).Move(0, .292, -.150), Pennant(.16, .08).Move(.006, .642, -.170));
    foreach (var s in _sides) {
      m.Add(Tube((s * .146, .104, -.178), (s * .146, .104, .110), .0070, Gold, 6));
      for (var i = 0; i < 3; i++) {
        var z = -.150 + (i * .110);
        V3 to = (s * .268, -.018, z - .014);
        m.Add(Cog(.030, .010, 8, i % 2 == 0 ? Brass : Gold, Tint).Turn(90).Move(s * .150, .104, z), Tube((s * .150, .104, z), to, .0070, _ivory, 6), Plate([(-.008, 0), (.008, 0), (.024, -.040), (.018, -.074), (0, -.084), (-.018, -.074), (-.024, -.040)], .010, Tint, .002).Turn(90).Roll(s * -44).Move(to + new V3(-s * .006, .008, 0)));
      }
    }
    return m.Add(Mate(Mirrored(_steer), (.100, .196, .150), .66).Move(0, .108, .020));
  }

  /// <summary>It has been looking at them for so long that a few have come down.</summary>
  private static Mesh Moon(double r) {
    var m = Ball(r, _ivory, 11, 8);
    foreach (var (a, e, k) in ((double, double, double)[])[(-28, 24, .30), (24, -12, .22), (4, 48, .18), (-40, -22, .16)]) { var (sa, ca) = Math.SinCos(a * Math.PI / 180); var (se, ce) = Math.SinCos(e * Math.PI / 180); m.Add(Drop(r * k, Birch, 7, 1, .16, back: true).Tip(-e).Turn(a).Move(new V3(sa * ce, se, ca * ce) * (r * .965))); }
    return m;
  }

  private static Mesh Bomber() {
    // Whoever looks through it sees the enemy. Whoever is the enemy sees the moon, and it's getting larger.
    var m = Units.Boat(.68, .178, .130, Walnut, Tint, .10, .09);
    m.Add(Spun(14, Walnut, (.112, 0), (.112, .012, Gold), (.106, .020, Walnut), (.090, .024)).Smooth(false).Move(-.022, .128, .098));
    foreach (var s in _sides) m.Add(Hull(Brass, .005, (s * .078, .146, .050), (s * .094, .146, .050), (s * .078, .146, .146), (s * .094, .146, .146), (s * .078, .232, .076), (s * .094, .232, .076), (s * .078, .232, .116), (s * .094, .232, .116)).Move(-.022, 0, 0), Cog(.030, .010, 8, Gold, Tint).Turn(90).Move((s * .102) - .022, .224, .096));
    m.Add(Mesh.Of(Spun(14, Gold, (.022, -.176), (.030, -.170), (.030, -.156, Brass), (.030, -.110, Gold), (.044, -.104), (.044, -.092, Tint), (.050, -.010, Gold), (.066, -.002), (.066, .016, Tint), (.074, .110, Gold), (.090, .120), (.094, .142), (.080, .146, Ink), (.070, .090), (0, .080)), Moon(.062).Turn(20).Tip(-86).Move(0, .128, 0)).Tip(46).Turn(-12).Move(-.022, .224, .090));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(-.108, .168, -.104, .036), (-.044, .168, -.120, .036), (-.080, .168, -.168, .036), (-.078, .224, -.128, .034)]) m.Add(Moon(r).Turn(x * 700).Move(x, y, z));
    m.Add(Torus(.0480, .0055, Gold, 14, 4).Tip(18).Roll(14).Move(-.078, .224, -.128));
    m.Add(Units.Mast(.54, .016).Move(-.010, .11, -.282), Units.Yard(.34).Move(-.010, .606, -.270), Sail(.32, .280, .034, .072).Move(-.010, .316, -.262), Pennant(.15, .075).Move(-.004, .656, -.282));
    return m.Add(Mate(Mirrored(_steer), (.118, .226, .110), .66).Move(.092, .130, -.070));
  }

  private static Mesh Onion_(double r, Paint? paint = null, int sides = 12) => sides < 10
    ? Mesh.Of(Lathe(sides, paint ?? Tint, 0, (r * .80, 0), (r * 1.04, r * .46), (r * .84, r * 1.04), (r * .20, r * 1.62), (0, r * 1.90)), Lathe(6, Gold, 0, (r * .10, r * 1.66), (r * .20, r * 1.90), (0, r * 2.46)), Lathe(sides, Gold, 0, (r * .90, -.008), (r * .90, .004), (r * .78, .008)).Smooth(false).Open())
    : Mesh.Of(Lathe(sides, paint ?? Tint, 0, (r * .78, 0), (r, r * .30), (r * 1.04, r * .60), (r * .88, r * .98), (r * .52, r * 1.34), (r * .20, r * 1.62), (0, r * 1.90)), Lathe(sides, Gold, 0, (r * .86, -.010), (r * .88, .002), (r * .78, .006)).Smooth(false).Open(), Lathe(7, Gold, 0, (r * .10, r * 1.70), (r * .20, r * 1.90), (r * .08, r * 2.06), (0, r * 2.46)));

  /// <summary>A door in the shape of a hole for a key, so that nobody forgets who lives here.</summary>
  private static Mesh Keyhole(double w, double h, Paint fill, double bevel = .003) {
    static (double, double)[] Outline(double w, double h) => [(-w * .42, 0), (w * .42, 0), (w * .30, h * .48), (w * .50, h * .60), (w * .50, h * .78), (w * .30, h * .94), (0, h), (-w * .30, h * .94), (-w * .50, h * .78), (-w * .50, h * .60), (-w * .30, h * .48)];
    return Mesh.Of(Plate(Outline(w * 1.38, h * 1.14), .014, Gold, bevel), Plate(Outline(w, h), .022, fill, 0));
  }

  private static Mesh Juggernaut() {
    // The king went on board to hear one song. The mechanism has four hundred.
    var m = Units.Boat(.86, .204, .140, Walnut, Tint, .075, .13);
    foreach (var s in _sides) {
      for (var i = 0; i < 5; i++) {
        var z = -.24 + (i * .110);
        var w = .204 * (z > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(z / .43, 2.3)), .72) : 1 - (.42 * Math.Pow(-z / .43, 2.6)));
        m.Add(Drop(.0200, Gold, 8, 1, .3, back: true).Tip(16).Turn(s * 90).Move(s * (w -= z < -.2 ? .007 : 0) * .935, .070, z), Drop(.0095, _ivory, 6, 1, .6, back: true).Tip(16).Turn(s * 90).Move(s * ((w * .935) + .005), .069, z));
      }
    }
    // The palace, as much of it as one takes along.
    m.Add(Box(.290, .156, .200, _ivory, .006).Move(0, .140, -.232), Box(.318, .016, .230, Gold, .003).Move(0, .292, -.232), Box(.306, .022, .218, Tint, .004).Move(0, .306, -.232));
    foreach (var x in (double[])[-.094, 0, .094]) m.Add(Keyhole(x == 0 ? .058 : .040, x == 0 ? .108 : .072, x == 0 ? Tint.Shade : GlowWindow).Move(x, x == 0 ? .142 : .174, -.1310));
    foreach (var s in _sides) {
      foreach (var z in (double[])[-.280, -.194]) m.Add(Keyhole(.036, .072, GlowWindow).Turn(s * 90).Move(s * .1460, .172, z));
      m.Add(Spun(8, _ivory, (.032, .140), (.028, .392, Gold), (.040, .398), (.040, .412, _ivory), (.027, .414), (.025, .450)).Smooth(false).Move(s * .118, 0, -.324), Onion_(.034, sides: 9).Move(s * .118, .450, -.324), Spun(7, _ivory, (.024, .140), (.021, .336, Gold), (.030, .342)).Smooth(false).Move(s * .150, 0, -.130), Onion_(.023, sides: 7).Move(s * .150, .352, -.130));
    }
    m.Add(Mate(Mirrored(_steer), _steer, .74, key: false).Move(0, .326, -.200));
    m.Add(Units.Mast(.730, .020).Move(0, .13, -.402), Units.Yard(.46, .013).Move(0, .668, -.386), Sail(.43, .220, .026, .062).Move(0, .444, -.376), Units.Yard(.32, .010).Move(0, .824, -.388), Units.Sail(.30, .130, .020, _ivory, (_, v) => v < .3, Tint).Move(0, .688, -.380), Pennant(.18, .09).Move(.006, .860, -.402));
    // Harp, lute, drum, flute. They play whatever is on the cylinder.
    m.Add(Box(.270, .034, .150, Walnut, 0).Move(0, .136, .150), Box(.282, .010, .160, Gold, .002).Move(0, .166, .150), Box(.300, .072, .110, Walnut, 0).Move(0, .136, .016), Box(.312, .010, .120, Gold, .002).Move(0, .204, .016));
    foreach (var (x, y, z, turn, who) in ((double, double, double, double, int)[])[(-.076, .176, .156, 14, 0), (.076, .176, .156, -14, 1), (-.082, .214, .014, 8, 2), (.082, .214, .014, -8, 3)]) {
      var one = Small(who % 3 == 0 ? _ivory : Tint);
      V3 a = (-.036, .080, .030), b = (.036, .080, .030);
      if (who == 0) one.Add(Tube([(-.004, .020, .072), (-.044, .076, .070), (-.034, .138, .068), (.000, .132, .069), (.030, .102, .070)], [.0070, .0070, .0055, .0050, .0045], Gold, 5), Tube((-.004, .020, .072), (.030, .102, .070), .0050, Gold, 4), Hull(_ivory, 0, (-.030, .100, .068), (.018, .088, .068), (-.004, .034, .070), (-.004, .080, .0715)));
      if (who == 1) one.Add(Ball(.032, Oak, 9, 6).Scale(1, 1.20, .5).Roll(38).Move(.012, .070, .060), Tube([(-.010, .092, .062), (-.044, .132, .062), (-.040, .146, .050)], [.0070, .0056, .0048], Walnut, 5), Drop(.0090, Ink, 7, 1, .2).Move(.010, .072, .0755));
      if (who == 2) one.Add(Spun(9, Gold, (.036, 0), (.036, .006, Tint), (.036, .034, Gold), (.036, .040, _ivory), (0, .042)).Smooth(false).Tip(14).Move(0, .018, .074), Tube((-.036, .090, .032), (-.014, .080, .080), .0030, Birch, 4), Ball(.0066, Birch, 5, 3).Move(-.014, .080, .080));
      if (who == 3) { one.Add(Tube((.002, .150, .064), (.026, .082, .112), .0050, Gold, 5), Lathe(6, Gold, 0, (.0050, 0), (.0110, .013)).Smooth(false).Aim((.024, -.068, .048)).Move(.024, .088, .108)); (a, b) = ((-.004, .122, .080), (.024, .100, .094)); }
      foreach (var (from, to) in ((V3, V3)[])[((-.040, .100, .006), a), ((.040, .100, .006), b)]) one.Add(Tube([from, V3.Lerp(from, to, .5) + new V3(Math.Sign(from.X) * .016, -.006, 0), to], [.0105, .0095, .0085], _ivory, 5), Ball(.0110, Gold, 6, 4).Move(to));
      m.Add(one.Scale(.70).Turn(turn).Move(x, y, z));
    }
    // The key: four sailors, twice a day. In front, somebody who has heard it all before.
    m.Add(Spun(10, Gold, (.040, 0), (.034, .012), (0, .012)).Smooth(false).Tip(-84).Move(0, .176, -.408), Key(1.50).Tip(-84).Move(0, .176, -.414));
    return m.Add(Tube(Curve(3, (0, .170, .368), (0, .230, .404), (0, .282, .390)), [.028, .026, .023, .021, .019, .018, .018], Gold, 8), Ball(.0260, Gold, 7, 5).Move(0, .292, .392), Cone(.0110, .034, Tint, 6).Tip(100).Move(0, .288, .411), Hull(Tint, .002, (-.006, .312, .394), (.006, .312, .394), (-.018, .352, .372), (.018, .352, .372), (0, .358, .368), (0, .314, .378)));
  }

  private static Mesh Dinghy() {
    // Waterproof up to the second verse.
    var m = MusicBox(20).Scale(.98, .98, 1.10).Move(-.004, .000, -.010);
    foreach (var s in _sides) {
      V3 from = (s * .144, .092, .044), hand = (s * .204, .150, .070);
      m.Add(Lathe(8, Gold, 0, (.026, 0), (.022, .008)).Smooth(false).Roll(s * -90).Move(s * .142, .090, .044), Rod(from, hand, .0150, .0150, _ivory, 7), Ball(.0220, Gold, 8, 6).Move(hand), Mesh.Of(Tube((0, .070, 0), (0, -.170, 0), .0080, Walnut, 6), Cog(.036, .012, 9, Brass, Tint).Move(0, -.186, 0)).Turn(s * 30).Roll(s * 42).Tip(8).Move(hand));
    }
    return m.Add(Torus(.030, .0065, Gold, 10, 5).Tip(90).Move(0, .066, .1115), Pennant(.12, .07).Move(-.128, .330, -.090), Tube((-.128, .120, -.090), (-.128, .410, -.090), .0065, Walnut, 5), Ball(.0100, Gold, 6, 4).Move(-.128, .412, -.090));
  }

  private static Mesh Pirate() {
    // A lute. It has sunk eleven ships, and they were all listening.
    var m = Dugout(.52, t => (.158 * Math.Pow(Math.Max(.01, 1 - Math.Pow(Math.Abs(t + .18) / 1.18, 2.2)), .62) * (t > .35 ? 1 - ((t - .35) * .62) : 1), .086 + (t > .4 ? (t - .4) * .050 : 0), -.054 + (.070 * Math.Pow(Math.Max(0, t), 2)) + (.030 * t * t)), Ink, Tint, Oak, .014, .10, 14, 10).Move(0, 0, -.060);
    // The belly is made of ribs, like everybody's.
    foreach (var p in m.Polys.Where(p => p.P == Ink)) if ((int)Math.Floor((Math.Atan2(p.Center.X, .09 - p.Center.Y) / Math.PI * 10) + 20) % 2 == 0) p.P = Ink.Light;
    m.Add(Lathe(16, Tint, 0, (.058, 0), (.050, .006, Gold), (.038, .007, Ink), (0, .007)).Smooth(false).Move(0, .076, .098), Layer(Star(6, .034, .013), .003, Gold, 0).Tip(-90).Move(0, .083, .098));
    // The neck, bent back as if somebody had said something.
    m.Add(Hull(Ink, .005, (-.026, .080, .160), (.026, .080, .160), (-.026, .104, .160), (.026, .104, .160), (-.018, .120, .366), (.018, .120, .366), (-.018, .140, .360), (.018, .140, .360)), Hull(Ink.Light, .004, (-.019, .118, .352), (.019, .118, .352), (-.019, .140, .366), (.019, .140, .366), (-.014, .250, .300), (.014, .250, .300), (-.014, .256, .322), (.014, .256, .322)));
    for (var i = 0; i < 5; i++) { double z = .200 + (i * .034), y = .104 + ((z - .160) * .18); m.Add(Block(.050 - (i * .003), .004, .005, Gold, 0).Tip(-10).Move(0, y + .001, z)); }
    for (var i = 0; i < 4; i++) foreach (var s in _sides) m.Add(Tube((0, .162 + (i * .024), .350 - (i * .0125)), (s * .040, .162 + (i * .024), .350 - (i * .0125)), .0040, Gold, 5), Ball(.0085, _ivory, 6, 4).Scale(.5, 1.2, 1).Move(s * .042, .162 + (i * .024), .350 - (i * .0125)));
    m.Add(Block(.090, .018, .014, Walnut, .002).Move(0, .092, .030));
    for (var i = 0; i < 4; i++) m.Add(Tube((-.0105 + (i * .007), .1475, .357), (-.021 + (i * .014), .1040, .030), .0017, Gold.Light, 3));
    m.Add(Units.Mast(.60, .016).Move(0, .06, -.216), Units.Yard(.38).Move(0, .616, -.204), Units.Sail(.36, .330, .044, Ink).Move(0, .280, -.196), Pennant(.16, .08).Move(.006, .666, -.216));
    // Somebody has painted the captain. He was a good likeness before he fell apart.
    var skull = Mesh.Of(Layer([(-.034, -.066), (.034, -.066), (.038, -.034), (.064, -.014), (.072, .028), (.056, .066), (.022, .086), (-.022, .086), (-.056, .066), (-.072, .028), (-.064, -.014), (-.038, -.034)], .005, Tint, 0, back: true).Refine(.06));
    foreach (var s in _sides) skull.Add(Cog(.0240, .006, 8, Ink, Tint).Move(s * .030, .018, .006));
    skull.Add(Layer([(0, .002), (.010, -.018), (-.010, -.018)], .008, Ink, 0, back: true));
    for (var i = -1; i <= 1; i++) skull.Add(Block(.0040, .026, .004, Ink, 0).Move(i * .016, -.052, .0055));
    m.Add(skull.Scale(1.16).Move(0, .222, .0015).OnSail(.36, .330, .044).Move(0, .280, -.196));
    foreach (var x in (double[])[-.130, -.050, .034, .118]) m.Add(Hull(Ink, .002, (x - .034, .286, -.176), (x + .034, .286, -.176), (x, .224, -.182), (x - .03, .290, -.190), (x + .03, .290, -.190)));
    // The captain. Everything that could be spared has been spared.
    var captain = Mesh.Of(Spun(12, Gold, (.112, 0), (.116, .008, Ink), (.100, .110, Gold), (.100, .118, Brass), (.050, .134), (.050, .150), (.080, .166, Gold), (.086, .174, Ink), (.108, .240), (.086, .300, Gold), (.050, .332)), Arm((-.096, .264, 0), Mirrored(_steer), .028, tube: Ink.Light), Arm((.096, .264, 0), _steer, .028, tube: Ink.Light), Works(.036).Tip(-5).Move(0, .216, .1000));
    var face = Mesh.Of(Ball(.128, _ivory, 14, 10).Scale(1, .94, 1).Move(0, .136, 0), Twin(_ivory, .010, (.058, .072, .040), (.050, .018, .050), (.046, .066, .118), (.040, .022, .112)), Hull(Ink, 0, (-.012, .086, .118), (.012, .086, .118), (0, .112, .126), (0, .092, .110), (0, .094, .130)));
    foreach (var s in _sides) face.Add(Ball(.034, Ink, 10, 7).Scale(1, 1.08, .55).Turn(s * 22).Move(s * .048, .134, .1080), Ball(.0110, GlowFire, 7, 5).Move(s * .050, .134, .1290), Cog(.034, .012, 8, Brass, Tint).Turn(90).Move(s * .124, .126, .004));
    for (var i = -2; i <= 2; i++) face.Add(Block(.0040, .040, .004, Ink, 0).Tip(3).Move(i * .0155, .044, .1165));
    face.Add(Block(.078, .0045, .004, Ink, 0).Move(0, .046, .1170), Torus(.108, .032, Tint, 14, 6).Roll(9).Tip(-20).Move(0, .204, -.022), Torus(.090, .032, Tint.Shade, 13, 6).Roll(-8).Tip(-20).Move(0, .236, -.032), Lathe(10, Tint, (.078, 0), (.050, .026), (0, .036)).Tip(-20).Move(0, .250, -.036), Tube(Curve(2, (.090, .210, -.070), (.124, .150, -.100), (.118, .060, -.110)), [.020, .022, .020, .016, .004], Tint, 6), Key(1.1).Tip(-16).Move(0, .280, -.048));
    return m.Add(captain.Add(face.Tip(-8).Move(0, .317, 0)).Scale(.62).Move(0, .076, -.036));
  }

  private static Mesh Explorer() {
    // One wheel, one stick, one map. He is the map.
    V3 right = (-.186, .216, .112), left = (.094, .164, .200);
    var m = Spun(16, Gold, (.092, .112), (.124, .112), (.128, .120, Tint), (.108, .166, Gold), (.108, .174, Brass), (.062, .186), (.060, .196), (.074, .208, Gold), (.098, .220), (.102, .228, Tint), (.116, .282), (.112, .304), (.088, .338, Gold), (.082, .346, Brass), (.056, .358), (.050, .370));
    for (var i = 0; i < 10; i++) m.Add(Layer(Petal(.026, .040, .62), .0030, i % 2 == 0 ? _ivory : Gold, 0, back: true).Tip(-23).Move(0, .124, .1265).Turn((i * 36) + 18));
    m.Add(Spun(16, Walnut, (.080, -.017), (.080, .017, Gold), (.066, .019, Walnut), (.062, .012), (.020, .016, Gold), (.016, .026), (0, .026)).Smooth(false).Roll(90).Move(0, .080, 0));
    foreach (var s in _sides) {
      m.Add(Hull(Brass, .003, (s * .030, .066, -.010), (s * .040, .066, -.010), (s * .030, .066, .010), (s * .040, .066, .010), (s * .030, .124, -.020), (s * .040, .124, -.020), (s * .030, .124, .020), (s * .040, .124, .020)), Lathe(7, Gold, 0, (.013, 0), (.010, .008)).Smooth(false).Roll(s * -90).Move(s * .040, .080, 0));
      for (var i = 0; i < 3; i++) m.Add(Block(.118, .010, .010, Gold, 0).Roll(i * 60).Turn(90).Move(s * .0150, .080, 0));
    }
    m.Add(Arm((-.106, .300, 0), right, .030), Arm((.106, .300, 0), left, .030, (.168, .226, .092)));
    m.Add(Lathe(7, Walnut, .002, (.0130, -.214, Gold), (.0130, -.196, Walnut), (.0120, .290, Gold), (.0170, .300)).Smooth(false).Tip(-6).Roll(6).Move(right), Mesh.Of(Dial(.036, -40, 90, null, 8), Dial(.036, 20, 140, null, 8).Turn(180)).Tip(-6).Move(right + new V3(-.036, .332, -.034)));
    // It has been unrolling since the last oasis.
    V3[] strip = Curve(3, (0, .262, .104), (.006, .258, .150), (.020, .222, .182), (.030, .164, .196), (.036, .104, .206), (.040, .066, .236), (.042, .082, .262));
    const double half = .052;
    m.Add(Block(.122, .020, .016, Gold, .003).Move(0, .262, .1090), Block(.108, .008, .020, Ink, 0).Move(0, .262, .1090));
    // A sheet has two sides, and edges.
    V3 w = (half, 0, -.006);
    V3 Behind(int i) => strip[i] + ((strip[Math.Min(i + 1, strip.Length - 1)] - strip[Math.Max(i - 1, 0)]).Cross(w).Unit * -.0026);
    m.Polys.Add(new Poly([strip[0] + w, Behind(0) + w, Behind(0) - w, strip[0] - w], Cream.Shade));
    m.Polys.Add(new Poly([strip[^1] - w, Behind(strip.Length - 1) - w, Behind(strip.Length - 1) + w, strip[^1] + w], Cream.Shade));
    for (var i = 0; i + 1 < strip.Length; i++) {
      V3 a = strip[i], b = strip[i + 1], c = Behind(i), d = Behind(i + 1), off = (b - a).Cross(w).Unit * -.0026;
      m.Polys.Add(new Poly([a - w, b - w, b + w, a + w], _ivory));
      m.Polys.Add(new Poly([c + w, d + w, d - w, c - w], Cream.Shade));
      m.Polys.Add(new Poly([c - w, d - w, b - w, a - w], _ivory));
      m.Polys.Add(new Poly([a + w, b + w, d + w, c + w], _ivory));
      if (i is > 3 and < 16 && i % 2 == 0) { V3 up = off * -.5, side = (.010 + (Math.Sin(i * .9) * .022), 0, 0); m.Polys.Add(new Poly([a + side - new V3(.0045, 0, 0) + up, b + side - new V3(.0045, 0, 0) + up, b + side + new V3(.0045, 0, 0) + up, a + side + new V3(.0045, 0, 0) + up], Tint)); }
    }
    var spot = strip[13];
    // The cross lies on the paper, also where that has already rolled up again.
    double Deep(double y) {
      var i = 0;
      while (i + 2 < strip.Length && strip[i + 1].Y > y) i++;
      return strip[i].Z + ((strip[i + 1].Z - strip[i].Z) * (strip[i].Y - y) / (strip[i].Y - strip[i + 1].Y));
    }
    foreach (var turn in (double[])[45, -45]) m.Add(Block(.036, .0070, .0036, Crimson, 0).Roll(turn).Refine(.014).Move(-.018, spot.Y - .010, 0).Map(p => new V3(p.X + spot.X, p.Y, p.Z + Deep(p.Y) + (w.Z / half * p.X) + .0012)));
    // Everything has its drawer. The one with the socks is open.
    var chest = Mesh.Of(Box(.206, .238, .110, Walnut, .006), Box(.218, .012, .122, Gold, .003).Lift(-.004), Box(.218, .012, .122, Gold, .003).Lift(.232));
    for (var row = 0; row < 3; row++) {
      foreach (var s in _sides) {
        var open = row == 1 && s < 0 ? .034 : 0;
        chest.Add(Box(.090, .062, .014 + open, row % 2 == 0 ? Oak : Tint, .002).Move(s * .049, .014 + (row * .073), -.056 - (open / 2)), Ball(.0070, Gold, 5, 4).Move(s * .049, .046 + (row * .073), -.066 - open));
        if (open > 0) chest.Add(Hull(Tint.Light, .001, (-.080, .144, -.084), (-.052, .144, -.084), (-.078, .172, -.080), (-.056, .168, -.080), (-.050, .148, -.098), (-.066, .110, -.106), (-.040, .112, -.106)));
      }
    }
    chest.Add(Lathe(10, Tint, .005, (.034, -.112, _ivory), (.036, -.076, Tint), (.036, .076, _ivory), (.034, .112)).Roll(90).Move(0, .278, .004), Spun(9, Brass, (.016, 0), (.016, .070, Gold), (.022, .074), (.022, .130, Brass), (.016, .131, Ink), (0, .128)).Roll(-24).Move(.086, .236, -.010));
    foreach (var s in _sides) m.Add(Tube([(s * .070, .330, .080), (s * .080, .356, .010), (s * .076, .320, -.110)], [.0085], Mud, 5));
    return m.Add(chest.Tip(-3).Move(0, .118, -.176), Key(1.1).Turn(20).Roll(-90).Move(.104, .232, -.180));
  }

  // At home --------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // Every evening at six the whole palace turns once around itself, and the guests are asked to hold on to their glasses.
    var m = Mesh.Of(Box(.452, .020, .452, Granite, .005), Box(.420, .014, .420, _ivory, .003).Lift(.020));
    const double y = .034;
    m.Add(Box(.256, .150, .256, Cream, .007).Lift(y), Box(.272, .014, .272, Gold, .003).Lift(y + .144), Box(.262, .012, .262, Tint, .003).Lift(y + .156));
    // The tower with the clock looks straight at the visitor.
    m.Add(Spun(8, Gold, (.112, y + .164), (.112, y + .176, Cream), (.100, y + .182), (.096, y + .300, Gold), (.112, y + .308), (.112, y + .320, Brass), (.094, y + .324), (.092, y + .336)).Smooth(false).Turn(22.5), Onion_(.100, sides: 14).Lift(y + .336));
    m.Add(Mesh.Of(Spun(16, Tint, (.078, -.016), (.078, .004, Gold), (.074, .010)).Tip(90), Dial(.068, -52, 24).Move(0, 0, .004)).Tip(-2).Move(0, y + .246, .0960).Turn(45));
    foreach (var a in (double[])[0, 90]) m.Add(Keyhole(.034, .064, GlowWindow).Move(0, y + .206, .0925).Turn(a));
    // Four corners, none of them as high as another one.
    foreach (var (x, z, h) in ((double, double, double)[])[(-.152, -.152, .300), (.156, -.146, .236), (-.146, .156, .262), (.160, .160, .096)]) m.Add(Spun(8, Cream, (.034, y), (.029, y + (h * .84), Gold), (.041, y + (h * .85)), (.041, y + (h * .89), Cream), (.027, y + (h * .90)), (.026, y + h)).Smooth(false).Move(x, 0, z), Onion_(.032, sides: 9).Move(x, y + h, z));
    // Whoever has nothing to hide has the works outside.
    foreach (var turned in (bool[])[false, true]) {
      var front = Mesh.Of(Keyhole(.058, .104, turned ? GlowWindow : Tint.Shade).Move(turned ? -.034 : .034, 0, .1270));
      front.Add(Cog(.046, .012, 11, Brass, Gold).Move(turned ? .062 : -.062, .086, .1350), Cog(.030, .012, 8, Gold, Tint).Roll(12).Move(turned ? .108 : -.108, .040, .1335), Cog(.020, .010, 7, Steel, Iron).Move(turned ? .014 : -.014, .124, .1340));
      m.Add(front.Turn(turned ? 90 : 0).Lift(y));
    }
    // It takes eight people and a song.
    m.Add(Spun(10, Gold, (.036, 0), (.032, .014, Brass), (.026, .016)).Smooth(false).Roll(90).Move(-.126, y + .080, -.026), Key(.90).Turn(18).Roll(86).Move(-.128, y + .080, -.026));
    return m.Add(Box(.096, .012, .040, _ivory, .003).Move(.034, .020, .200), Box(.040, .012, .096, _ivory, .003).Move(.200, .020, -.034), Bird(Gold, .92).Turn(45).Move(.160, y + .096 + .072, .160));
  }

  public override Mesh House() {
    // When one opens the door it plays something. The neighbors have asked for a curtain.
    var m = Mesh.Of(Box(.216, .012, .216, Granite, 0), Box(.158, .108, .158, Cream, 0).Move(.006, .012, .006), Box(.172, .012, .172, Gold, .003).Move(.006, .116, .006), Box(.176, .012, .176, Gold, .003).Move(.006, .010, .006));
    foreach (var sx in _sides) foreach (var sz in _sides) m.Add(Block(.014, .100, .014, Tint, 0).Move(.006 + (sx * .076), .068, .006 + (sz * .076)), Ball(.0110, Gold, 6, 4).Move(.006 + (sx * .076), .134, .006 + (sz * .076)));
    m.Add(Spun(11, Cream, (.071, .128), (.067, .144)).Smooth(false).Move(.006, 0, .006), Onion_(.074, sides: 11).Move(.006, .146, .006));
    m.Add(Keyhole(.044, .080, Tint.Shade, 0).Move(-.012, .014, .0855), Mesh.Of(Spun(10, Gold, (.031, -.004), (.031, .006), (.024, .009, GlowWindow), (0, .009)).Smooth(false).Tip(90), Cog(.013, .004, 6, Brass, Gold).Move(0, 0, .0115)).Turn(90).Move(.0855, .068, -.006), Cog(.020, .008, 8, Brass, Gold).Move(.046, .086, .0890), Cog(.013, .008, 7, Gold, Brass).Move(.056, .056, .0890));
    return m.Add(Lathe(8, Gold, 0, (.018, 0), (.015, .006)).Smooth(false).Roll(90).Move(-.073, .072, .006), Key(.50).Turn(20).Roll(90).Move(-.073, .072, .006));
  }
}
