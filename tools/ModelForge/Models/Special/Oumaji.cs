using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Special.Props;

namespace ModelForge.Models.Special;

/// <summary>Genies. Three wishes; this was the first one, and nobody has read what it says on the bottom of the lamp.</summary>
public sealed class Oumaji() : Edition("oumaji") {
  private static readonly Paint _skin = Tint.Light;

  public override Mesh Head() {
    var m = Ball(R, _skin, 18, 12).Move(_center).Add(Eyes(22, 2));
    foreach (var s in _sides) {
      m.Add(Pin(Hull(Ink, .004, (-.034, .000, 0), (.030, .008, 0), (-.030, .016, 0), (.034, .026, 0), (0, .008, .012), (-.030, .006, .010), (.028, .018, .010)).Scale(s, 1, 1).Outward(), s * 24, 20, R - .003));
      m.Add(Tube(Curve(3, (s * .004, .078, .142), (s * .044, .066, .134), (s * .078, .082, .112), (s * .074, .108, .112)), [.010, .011, .011, .010, .009, .007, .005, .003, .002, .001], Ink, 6));
      m.Add(Hull(_skin, .006, (s * .130, .150, .004), (s * .130, .098, .004), (s * .134, .122, -.026), (s * .190, .160, -.030), (s * .150, .122, .012)), Torus(.021, .007, Gold, 12, 6).Roll(90).Move(s * .146, .080, .004));
    }
    // A beard that was combed with a lamp.
    m.Add(Tube(Curve(3, (0, .018, .088), (0, -.052, .142), (0, -.070, .186), (0, -.036, .206)), [.026, .025, .023, .020, .017, .014, .011, .008, .005, .002], Ink, 7));
    m.Add(Bowl(Cream, 22, .012, 22));
    foreach (var (r, tube, lift, back, roll, cloth) in ((double, double, double, double, double, Paint)[])[(.126, .036, .074, -.026, 7, Cream), (.110, .037, .112, -.034, -8, Cream.Light), (.080, .036, .146, -.042, 6, Cream)]) m.Add(Torus(r, tube, cloth, 20, 8).Roll(roll).Tip(-20).Move(_center).Move(0, lift, back));
    m.Add(Lathe(10, Gold, .004, (.040, 0), (.034, .014)).Smooth(false).Tip(66).Move(0, .232, .114), Hull(GlowSpirit, .003, (0, .026, 0), (.020, 0, .004), (-.020, 0, .004), (0, -.026, 0), (0, 0, .018)).Tip(-24).Move(0, .237, .128));
    // The tail of hair that every genie has, because somebody drew the first one like that.
    return m.Add(Lathe(8, Gold, .003, (.052, -.022), (.046, .000), (.024, .008), (.024, .026)).Move(0, .312, -.052), Tube(Curve(3, (0, .326, -.052), (0, .392, -.070), (0, .388, -.150), (0, .320, -.176)), [.020, .024, .027, .028, .027, .024, .019, .013, .007, .001], Ink, 7));
  }

  // What they are made of ---------------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// An oil lamp with its spout towards +Z. It is a little wider than its <paramref name="size"/>, its mouth is .62 of it above the ground, and
  /// without the lid one can see how dark it is in there.
  /// </summary>
  private static Mesh Lamp(double size, bool lid = true, int sides = 12) {
    List<Ring> rings = [new(.36, 0, Brass), new(.40, .06), new(.22, .12, Brass.Shade), new(.22, .16, Brass), new(.46, .26), new(.545, .36, Tint), new(.555, .45, Brass), new(.48, .54), new(.35, .59, Gold), new(.36, .64)];
    rings.AddRange(lid ? [new(.31, .65, Brass), new(.27, .72), new(.13, .81), new(.07, .85), new(.105, .92), new(0, 1.0)] : [new(.27, .64, Ink), new(.24, .52, Ink)]);
    var m = Spun(sides, Brass, [.. rings]);
    m.Add(Tube(Curve(2, (0, .30, .34), (0, .30, .62), (0, .42, .86), (0, .62, .98)), [.20, .165, .130, .105, .090, .090, .112], Brass, sides * 2 / 3), Drop(.088, Ink, sides * 2 / 3, 1, .1, back: true).Tip(-60).Move(0, .634, .988));
    m.Add(Tube(Curve(2, (0, .46, -.46), (0, .64, -.70), (0, .56, -.98), (0, .30, -.90), (0, .24, -.54), (0, .28, -.44)), [.055, .054, .052, .050, .048], Brass, sides / 2));
    return m.Scale(size);
  }

  /// <summary>
  /// Smoke, in rings that lie on top of each other and never quite straight, as in a turban. It begins at <paramref name="low"/>, and what it ends in
  /// has a belt.
  /// </summary>
  private static Mesh Whirl(V3 low, V3 high, double from, double to, int rings, int sides = 14) {
    var step = (high - low) / rings;
    var m = Loft([.. Enumerable.Range(0, rings + 1).Select(i => { var r = (from + ((to - from) * i / rings)) * .92; return Enumerable.Range(0, 10).Select(k => { var (sin, cos) = Math.SinCos(k * Math.Tau / 10); return low + (step * i) + new V3(sin * r, 0, cos * r); }).ToArray(); })], Tint, true);
    for (var i = 0; i < rings; i++) {
      var (t, tube) = ((i + .5) / rings, step.Length * .66);
      m.Add(Torus(Math.Max(.004, from + ((to - from) * Math.Pow(t, .9)) - (tube * .42)), tube, i % 2 == 0 ? Tint.Light : Tint, sides, 7).Roll(i % 2 == 0 ? 9 : -8).Tip(i % 3 == 0 ? 6 : -5).Move(low + (step * (i + .5))));
    }
    return m;
  }

  /// <summary>A wisp that has lost its way.</summary>
  private static Mesh Wisp(double r, params V3[] through) {
    var path = Curve(4, through);
    return Tube(path, [.. path.Select((_, i) => r * Math.Pow(Math.Sin(Math.PI * (.16 + (.84 * i / (path.Length - 1)))), .8))], Tint.Light, 7);
  }

  /// <summary>From the belt up: a vest, and nothing under it. The neck comes out .198 above the origin.</summary>
  private static Mesh Chest(Paint? vest = null) {
    var cloth = vest ?? Cream;
    var m = Lathe(16, _skin, 0, (.076, .016), (.090, .060), (.101, .124), (.094, .156), (.070, .186), (.036, .208));
    static double Edge(V3 p) => p.Z < 0 ? .05 : Math.Abs(p.X) - .022 - (Math.Max(0, p.Y - .03) * .16);
    m.Stencil(p => p.Y > .176 ? -1 : Edge(p), _ => cloth).Stencil(p => p.Y > .176 ? -1 : .0055 - Math.Abs(Edge(p) - .0055), _ => Gold);
    return m.Add(Spun(16, Gold, (.070, -.006), (.086, -.004), (.091, .008), (.087, .022), (.074, .026)));
  }

  /// <summary>An arm with a bracelet. They have been taking them off only one at a time.</summary>
  private static Mesh Arm_(V3 shoulder, V3 hand, double k = 1, V3? elbow = null) {
    var s = Math.Sign(shoulder.X);
    var bend = elbow ?? (V3.Lerp(shoulder, hand, .52) + new V3(s * .030 * k, .004 * k, -.016 * k));
    return Mesh.Of(Ball(.039 * k, _skin, 9, 6).Move(shoulder), Tube([shoulder, bend, V3.Lerp(bend, hand, .92)], [.036 * k, .034 * k, .027 * k], _skin, 8), Ball(.034 * k, _skin, 9, 6).Move(hand),
      Lathe(9, Gold, .003 * k, (.0335 * k, -.014 * k), (.0360 * k, .014 * k)).Aim(hand - bend).Move(V3.Lerp(bend, hand, .58)));
  }

  /// <summary>Somebody who has just come out, with the belt at a place. Hands go wherever they are told.</summary>
  private static Mesh Genie(V3 belt, V3 right, V3 left, Paint? vest = null) => Mesh.Of(Chest(vest).Move(belt), Arm_(belt + new V3(-.096, .146, 0), right), Arm_(belt + new V3(.096, .146, 0), left));

  private static Mesh Scimitar(double length, double k = 1, double bend = 46) {
    var (back, edge, arc) = (new List<(double, double)>(), new List<(double, double)>(), bend * Math.PI / 180);
    const int STEPS = 7;
    for (var i = 0; i <= STEPS; i++) {
      var t = (double)i / STEPS;
      var (sin, cos) = Math.SinCos(t * arc);
      var (rho, w) = (length / arc, (.016 + (.018 * Math.Sin(Math.PI * Math.Min(1, .12 + (t * .72))))) * k);
      if (i == STEPS) back.Add((-rho * (1 - cos) - (w * .4), .03 + (rho * sin)));
      else {
        back.Add((-(rho * (1 - cos)) + (w * cos), .03 + (rho * sin) + (w * sin)));
        edge.Add((-(rho * (1 - cos)) - (w * cos), .03 + (rho * sin) - (w * sin)));
      }
    }
    edge.Reverse();
    return Mesh.Of(Plate([.. back, .. edge], .022 * k, Steel, .007 * k), Tube(Curve(2, (-.056 * k, .050 * k, 0), (-.034 * k, .030, 0), (.034 * k, .030, 0), (.056 * k, .010 * k, 0)), [.0085 * k, .0095 * k, .0110 * k, .0110 * k, .0110 * k, .0095 * k, .0085 * k], Gold, 6), Ball(.0115 * k, Gold, 6, 4).Move(-.058 * k, .052 * k, 0), Ball(.0115 * k, Gold, 6, 4).Move(.058 * k, .008 * k, 0),
      Peg(.0135 * k, .070, Walnut, 0, 7).Lift(-.040), Ball(.0190 * k, Gold, 8, 5).Lift(-.046));
  }

  // On foot, in a manner of speaking ---------------------------------------------------------------------------------------------------------

  private static readonly V3 _belt = (0, .212, .004), _neck = (0, .408, .006);

  private static Mesh Warrior() {
    V3 right = (-.194, .262, .104), left = (.172, .256, .118);
    var m = Mesh.Of(Stand(), Lamp(.150, lid: false).Turn(-38).Lift(.042), Whirl((.004, .122, 0), _belt, .040, .084, 3), Wisp(.024, (.030, .196, -.066), (.110, .172, -.080), (.150, .120, -.020), (.110, .088, .060)));
    m.Add(Genie(_belt, right, left), Scimitar(.30, 1, 42).Tip(-4).Roll(4).Move(right));
    // The lid. It wasn't needed any more, and he isn't going back in there.
    return m.Add(Spun(16, Brass, (.108, 0), (.118, .004), (.118, .014), (.106, .022, Tint), (.086, .038), (.050, .052, Gold), (.034, .054), (.020, .062), (.030, .074), (.018, .088), (0, .092)).Tip(90).Turn(16).Move(left + new V3(.018, -.002, .030)));
  }

  private static Mesh Puff(double r) => Puffs(Tint.Light, ((0, 0, 0), r), ((r * .8, r * .7, 0), r * .8), ((-r * .7, r * .9, r * .2), r * .7), ((r * .1, r * 1.6, 0), r * .62));

  private static Mesh Archer() {
    V3 right = (-.156, .246, .110), left = (.200, .296, .124);
    // There is a genie in every ring, too. They have less room, and shoot better.
    var m = Mesh.Of(Stand(), Torus(.078, .0170, Gold, 18, 7).Lift(.059), Lathe(8, Gold, .003, (.034, 0), (.028, .020)).Smooth(false).Tip(62).Move(0, .066, .084), Hull(GlowSpirit, .003, (-.022, 0, 0), (.022, 0, 0), (0, .022, 0), (0, -.022, 0), (0, 0, .026)).Tip(-28).Move(0, .076, .102));
    m.Add(Whirl((-.004, .048, 0), _belt, .054, .084, 5), Wisp(.024, (-.050, .150, -.050), (-.120, .130, -.030), (-.130, .080, .050), (-.090, .070, .090)));
    m.Add(Genie(_belt, right, left));
    var bow = Mesh.Of(Bow(.46, Gold, Cream));
    foreach (var s in _sides) bow.Add(Ball(.0130, Gold, 7, 5).Move(0, s * .230, -.045), Torus(.0195, .0050, Tint, 8, 5).Tip(s * -20).Move(0, s * .110, .026));
    m.Add(bow.Turn(72).Move(left));
    // What others do with feathers, he does with the rest of himself.
    var arrow = Mesh.Of(Peg(.0068, .250, Birch, 0, 5), Hull(Gold, .003, (-.018, .246, 0), (.018, .246, 0), (0, .246, .010), (0, .246, -.010), (0, .300, 0)), Puff(.0190).Lift(-.026));
    m.Add(arrow.Tip(62).Turn(-18).Move(right + new V3(.008, .004, -.046)));
    var quiver = Mesh.Of(Spun(10, Gold, (.034, 0), (.037, .010, Tint), (.042, .130, Gold), (.047, .150), (.047, .160), (.036, .160, Ink), (.034, .140)), Torus(.0400, .0050, Gold, 10, 4).Lift(.070));
    foreach (var (x, z, up) in ((double, double, double)[])[(-.020, .012, .206), (.022, .006, .222), (0, -.020, .194)]) quiver.Add(Peg(.0055, .090, Birch, 0, 5).Move(x, up - .090, z), Ball(.0190, Tint.Light, 8, 5).Move(x, up, z), Ball(.0130, Tint.Light, 7, 5).Move(x + .010, up + .020, z));
    return m.Add(quiver.Roll(-22).Tip(-10).Move(-.030, .214, -.116));
  }

  private static Mesh Defender() {
    V3 right = (-.204, .272, .082), left = (.126, .262, .150);
    var m = Mesh.Of(Stand(), Lamp(.150, lid: false).Turn(150).Move(0, .042, -.030), Whirl((0, .122, -.022), _belt, .040, .084, 3), Wisp(.022, (-.040, .170, -.060), (-.120, .150, -.070), (-.150, .090, -.010), (-.120, .064, .060)));
    m.Add(Genie(_belt, right, left));
    // A halberd: an axe, a spear and a hook. He couldn't decide either.
    var pole = Mesh.Of(Lathe(8, Walnut, .003, (.014, -.218), (.0125, .330)), Lathe(8, Gold, .002, (.019, .322), (.021, .336), (.016, .350)), Plate([(-.012, .344), (.012, .344), (.032, .382), (0, .470), (-.032, .382)], .020, Steel, .007), Ball(.018, Gold, 7, 5).Lift(-.216));
    pole.Add(Plate([(-.010, .252), (-.060, .222), (-.092, .216), (-.104, .270), (-.092, .324), (-.060, .318), (-.010, .288)], .018, Steel, .006), Plate([(.010, .286), (.044, .282), (.062, .250), (.036, .260), (.010, .258)], .016, Steel, .005), Lathe(8, Gold, .002, (.019, .246), (.019, .294)), Lathe(7, Tint, 0, (.026, .186), (.018, .232), (.012, .246)).Smooth(false));
    m.Add(pole.Tip(-3).Roll(3).Move(right));
    // The gate of the palace. The palace is still looking for it.
    static (double, double)[] Outline(double k, double low) => [(-.096 * k, low), (.096 * k, low), (.096 * k, -.010), (.118 * k, .040), (.108 * k, .090), (.060 * k, .134 + ((k - 1) * .06)), (0, .160 + ((k - 1) * .10)), (-.060 * k, .134 + ((k - 1) * .06)), (-.108 * k, .090), (-.118 * k, .040), (-.096 * k, -.010)];
    var gate = Mesh.Of(Plate(Outline(1.20, -.180), .024, Cream, .006), Plate(Outline(1, -.176), .036, Tint, .005).Move(0, 0, .009), Block(.0060, .300, .005, Tint.Shade, 0).Move(0, -.022, .0275));
    foreach (var s in _sides) {
      for (var i = 0; i < 9; i++) gate.Add(Drop(.0080, Gold, 6, 1, .8).Move(s * (i % 3 == 1 ? .074 : i % 3 == 0 ? .046 : .022), -.146 + (i / 3 * .066) + (i % 3 == 1 ? .033 : 0), .0265));
      gate.Add(Torus(.0190, .0045, Gold, 10, 5).Tip(82).Move(s * .036, .030, .0340), Ball(.0080, Gold, 6, 4).Move(s * .036, .046, .0290));
    }
    gate.Add(Plate(Star(8, .032, .020), .010, Gold, .003).Move(0, .098, .0300));
    return m.Add(gate.Tip(-5).Turn(9).Move(.058, .236, .204));
  }

  private static Mesh Swordsman() {
    // Two swords or a shield? Tea or coffee? With four arms one doesn't have to know.
    V3 belt = (0, .222, .000), right = (-.208, .356, .080), left = (.208, .356, .080), low = (-.106, .262, .124), cup = (.120, .252, .142);
    var m = Mesh.Of(Stand(), Box(.200, .074, .132, Walnut, .007).Move(0, .042, .006));
    foreach (var x in (double[])[-.074, .074]) m.Add(Box(.018, .080, .140, Brass, .003).Move(x, .040, .006));
    m.Add(Block(.034, .034, .012, Gold, .003).Move(0, .092, .076), Hull(Walnut, .006, (-.100, .112, -.062), (.100, .112, -.062), (-.100, .150, -.112), (.100, .150, -.112), (-.100, .186, -.096), (.100, .186, -.096), (-.100, .186, -.070), (.100, .186, -.070), (-.100, .118, -.044), (.100, .118, -.044)));
    foreach (var x in (double[])[-.074, .074]) m.Add(Hull(Brass, .002, (x - .009, .110, -.068), (x + .009, .110, -.068), (x - .009, .150, -.118), (x + .009, .150, -.118), (x - .009, .192, -.098), (x + .009, .192, -.098), (x - .009, .190, -.068), (x + .009, .190, -.068), (x - .009, .116, -.040), (x + .009, .116, -.040)));
    foreach (var (x, z, a, b) in ((double, double, double, double)[])[(-.070, .036, 20, 10), (-.040, .050, -30, 24), (.044, .046, 14, -20), (.074, .030, -16, 16), (-.078, .000, 26, -14), (.070, -.006, -24, -18)]) m.Add(Lathe(9, Gold, 0, (.021, 0), (.021, .007)).Smooth(false).Tip(a).Roll(b).Move(x, .114, z));
    m.Add(Whirl((0, .104, -.004), belt, .058, .086, 4), Units.Cape(Tint.Shade, .392, .090, .165).Move(0, 0, -.006));
    m.Add(Chest(Gold.Shade).Move(belt));
    foreach (var s in _sides) m.Add(Dome(.058, Gold, 10, 3, .85).Roll(s * -52).Move(s * .100, .372, -.002), Torus(.056, .0085, Tint, 12, 5).Roll(s * -52).Move(s * .100, .372, -.002), Ball(.0125, Tint, 6, 4).Move(s * .140, .404, -.002));
    // The upper two are at work, and the lower two are on their break.
    m.Add(Arm_((-.098, .366, 0), right, .98, (-.176, .330, .014)), Arm_((.098, .366, 0), left, .98, (.176, .330, .014)));
    m.Add(Arm_((-.092, .300, .004), low, .92, (-.166, .262, .040)), Arm_((.092, .300, .004), cup, .92, (.170, .254, .058)));
    m.Add(Scimitar(.40, 1.25, 38).Tip(-6).Roll(-7).Move(right), Scimitar(.40, 1.25, 38).Scale(-1, 1, 1).Tip(-6).Roll(7).Move(left));
    m.Add(Lathe(10, Cream, .002, (.013, .024), (.024, .034), (.027, .062, Gold), (.027, .068, Cream), (.022, .068, Mud), (.020, .060, Mud)).Move(cup), Torus(.0110, .0038, Cream, 8, 4).Tip(90).Turn(50).Move(cup + new V3(.022, .048, .024)), Puffs(Cream.Light, (cup + new V3(.004, .069, 0), .010), (cup + new V3(-.004, .085, .002), .012), (cup + new V3(.006, .101, 0), .009)));
    return m.Add(Ball(.030, _skin, 9, 6).Move(low));
  }

  /// <summary>A genie as large as the attention that it gets. The origin is the mouth of what it comes out of.</summary>
  private static Mesh Small(double k, bool least = false) {
    var m = Mesh.Of(Tube(Curve(2, (0, -.030, 0), (.036, .060, 0), (-.018, .130, 0), (0, .206, 0)), [.024, .034, .044, .050, .058, .068, .082], Tint, least ? 5 : 8), Lathe(least ? 6 : 10, _skin, 0, (.084, .206), (.100, .320), (.074, .384), (.036, .404)));
    if (!least) {
      m.Add(Lathe(10, Gold, 0, (.088, .196), (.094, .206), (.088, .222)));
      foreach (var s in _sides) m.Add(Tube([(s * .092, .346, 0), (s * .140, .310, .060), (s * .070, .300, .134)], [.036, .034, .030], _skin, 6), Hull(Cream, 0, (s * .030, .216, .086), (s * .094, .216, .040), (s * .094, .216, -.050), (s * .030, .216, -.090), (s * .040, .370, .076), (s * .098, .350, .030), (s * .098, .350, -.040), (s * .040, .370, -.080)));
    }
    var head = Mesh.Of(Ball(R, _skin, least ? 8 : 12, least ? 6 : 8).Move(_center), Lathe(least ? 7 : 12, Cream, 0, (.120, .150), (.168, .190), (.150, .234), (.130, .238), (.128, .270), (.070, .300), (0, .304)).Tip(-14), Tube([(0, .290, -.060), (0, .390, -.090), (0, .350, -.170)], [.028, .032, .002], Ink, 5), Tube([(0, .010, .108), (0, -.050, .150), (0, -.040, .200)], [.028, .022, .002], Ink, 5));
    foreach (var s in _sides) head.Add(Pin(Drop(.026, Ink, 6, 1, .4, back: true).Scale(1, 1.4, 1), s * 22, 2));
    if (!least) foreach (var s in _sides) head.Add(Tube([(s * .004, .078, .142), (s * .060, .068, .130), (s * .084, .104, .108)], [.012, .013, .003], Ink, 5));
    return m.Add(head.OnHead((0, .392, 0))).Scale(k);
  }

  private static Mesh MindBender() {
    V3 right = (-.202, .262, .092), left = (.190, .240, .124);
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .007, (.142, .058, Gold), (.148, .078, Tint), (.116, .180), (.100, .206, Gold), (.102, .222, Tint), (.108, .300), (.086, .366), (.05, .394)).Front(Cream, 20, .09, .37));
    // Even a robe has to end somewhere.
    m.Add(Puffs(Tint.Light, [.. Enumerable.Range(0, 11).Select(i => { var (sin, cos) = Math.SinCos(i * Math.Tau / 11); return ((V3)(sin * .126, .066 + (i % 3 * .006), cos * .126), .034 + (i % 2 * .007)); })]), Torus(.070, .0135, Gold, 14, 5).Lift(.380));
    foreach (var (hand, s) in ((V3, int)[])[(right, -1), (left, 1)]) {
      V3 shoulder = (s * .098, .332, 0);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .86)], [.036, .042, .060], Tint.Shade, 9), Lathe(9, Gold, .002, (.062, -.006), (.062, .008)).Aim(hand - shoulder).Move(V3.Lerp(shoulder, hand, .86)), Ball(.034, _skin, 9, 6).Move(hand));
    }
    m.Add(Staff(.62, .22).Move(right), Lathe(8, Gold, .003, (.020, .386), (.024, .398), (.018, .412)).Move(right));
    var moon = new List<(double, double)>();
    for (var i = 0; i <= 8; i++) moon.Add((Math.Sin((-150 + (i * 37.5)) * Math.PI / 180) * .062, -Math.Cos((-150 + (i * 37.5)) * Math.PI / 180) * .062));
    for (var i = 8; i >= 0; i--) moon.Add((Math.Sin((-140 + (i * 35)) * Math.PI / 180) * .040, .010 - (Math.Cos((-140 + (i * 35)) * Math.PI / 180) * .040)));
    m.Add(Plate([.. moon], .024, Gold, .006).Move(right + new V3(0, .462, 0)), Hull(GlowMagic, .004, (0, .038, 0), (.022, 0, .010), (-.022, 0, .010), (0, 0, -.022), (0, -.048, 0)).Move(right + new V3(0, .458, 0)));
    // He rubs a lamp. Out of it comes a genie who rubs a lamp. Out of that one comes a genie who has asked them all to stop.
    m.Add(Lamp(.126, lid: false, 9).Turn(20).Move(left + new V3(.010, .026, .004)));
    var second = Small(.40).Add(Lamp(.046, lid: false, 6).Turn(20).Move(.002, .114, .056), Small(.150, least: true).Move(.002, .140, .056));
    return m.Add(second.Turn(8).Move(left + new V3(.010, .098, .004)));
  }

  /// <summary>One of the forty. It stands on the ground, and what is in it isn't oil.</summary>
  private static Mesh Jar(bool full = true, bool eyes = true) {
    var m = Spun(16, Clay, (.084, 0), (.092, .012), (.128, .066), (.150, .130, Tint), (.153, .160), (.150, .188, Clay), (.132, .236), (.104, .272), (.100, .290, Clay.Light), (.116, .304), (.114, .314), (.094, .316, Ink), (.090, .270, Ink));
    // A zigzag, painted by somebody who had thirty-nine more to do.
    for (var i = 0; i < 12; i++) m.Add(Hull(Cream, 0, (-.036, .136, .1505), (.036, .136, .1505), (0, .180, .1505), (-.030, .137, .1555), (.030, .137, .1555), (0, .174, .1555)).Turn((i * 30) + 15));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .098, .286, 0), (s * .160, .290, 0), (s * .172, .236, 0), (s * .136, .214, 0)), [.0145], Clay.Shade, 7));
    if (!full) return m;
    m.Add(Ball(.090, Ink.Shade, 12, 7).Move(0, .318, 0));
    if (eyes) foreach (var s in _sides) m.Add(Ball(.0185, GlowWindow, 9, 6).Scale(1, .80, .5).Tip(-8).Turn(s * 24).Move(s * .036, .336, .0815), Ball(.0085, Ink, 7, 5).Scale(1, 1.1, .5).Move(s * .037, .336, .0920));
    return m;
  }

  /// <summary>The lid, with a hole for the hair. Origin where it lies on the jar.</summary>
  private static Mesh Lid(bool hair = true) => Spun(16, Clay.Shade, (.088, .000), (.116, .002, Clay), (.122, .010), (.118, .022, Tint), (.086, .040), (.040, .050, Gold), (.030, .058), (.020, .058, Ink), (.018, .050)).Add(!hair ? new Mesh() : Tube(Curve(3, (0, .046, 0), (0, .104, -.012), (0, .110, -.066), (0, .066, -.090)), [.015, .018, .021, .022, .021, .019, .015, .010, .005, .001], Ink, 7));

  private static Mesh Cloak() {
    var m = Mesh.Of(Stand(), Jar().Scale(1.04).Lift(.042), Lid().Scale(1.02).Tip(-9).Roll(4).Move(0, .408, -.010));
    foreach (var s in _sides) {
      // Whoever holds the lid up needs both hands for it.
      m.Add(Tube([(s * .064, .366, .040), (s * .084, .392, .066)], [.018, .017], _skin, 7));
      for (var i = 0; i < 3; i++) m.Add(Tube([(s * (.070 + (i * .017)), .386 + (i * .002), .070 - (i * .008)), (s * (.076 + (i * .018)), .402 + (i * .002), .094 - (i * .010)), (s * (.074 + (i * .017)), .420 + (i * .002), .098 - (i * .012))], [.0090, .0088, .0070], _skin, 5));
    }
    // A pool of what isn't oil.
    return m.Add(Lathe(11, Tint.Light, 0, (.052, .044), (.046, .049)).Scale(1.3, 1, 1).Move(.120, 0, .120));
  }

  private static Mesh Dagger() {
    // Open, sesame.
    V3 belt = (0, .250, .052), right = (-.186, .336, .120), left = (.176, .276, .164);
    var m = Mesh.Of(Stand(.205), Jar(full: false).Scale(.72).Tip(9).Move(0, .046, -.030), Whirl((0, .206, .010), belt, .064, .084, 2), Wisp(.022, (-.060, .250, .010), (-.126, .240, -.030), (-.146, .176, -.080), (-.100, .130, -.120)));
    m.Add(Chest().Tip(16).Move(belt), Arm_(belt + new V3(-.096, .140, .040), right), Arm_(belt + new V3(.096, .140, .040), left));
    foreach (var (hand, s, tip) in ((V3, int, double)[])[(right, -1, 12), (left, 1, 30)]) m.Add(Scimitar(.150, .82).Scale(-s, 1, 1).Tip(tip).Roll(s * -12).Move(hand));
    // The lid was in the way.
    return m.Add(Lid(hair: false).Scale(.74).Tip(62).Turn(48).Move(.108, .094, .078));
  }

  // The large ones ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>A date palm with <paramref name="fronds"/> leaves. The roots are for later.</summary>
  private static Mesh Palm(double h, double r, int fronds, double lean = 0, double leaf = .46) {
    var path = Curve(4, (0, 0, 0), (lean * .20, h * .45, 0), (lean, h, 0));
    var m = new Mesh();
    for (var i = 0; i + 1 < path.Length; i++) {
      var (way, k) = (path[i + 1] - path[i], 1 - (i * .045));
      m.Add(Lathe(7, i % 2 == 0 ? Clay : Clay.Shade, 0, (r * k * .84, 0), (r * k * 1.12, way.Length * 1.02)).Smooth(false).Aim(way).Move(path[i]));
    }
    for (var i = 0; i < fronds; i++) {
      // Each of them folded along the middle, and hanging down at the tip.
      var (l, w) = (h * leaf * (i % 2 == 0 ? 1 : .84), h * leaf * .17);
      var one = new Mesh();
      V3[] spine = [(0, 0, 0), (0, l * .16, l * .34), (0, l * .12, l * .70), (0, -l * .12, l)];
      for (var k = 0; k < 3; k++) {
        double a = k == 0 ? .35 : 1, b = k == 2 ? 0 : 1;
        foreach (var s in _sides) {
          V3 p = spine[k] + new V3(s * w * a, -w * .5 * a, 0), q = spine[k + 1] + new V3(s * w * b, -w * .5 * b, 0), under = (0, -l * .030, 0);
          foreach (var (v, paint) in ((V3[], Paint)[])[([spine[k], p, q, spine[k + 1]], Moss), ([spine[k + 1] + under, q + under, p + under, spine[k] + under], Moss.Shade), ([p, p + under, q + under, q], Moss.Shade)]) {
            V3[] face = [.. v.Where((c, n) => (c - v[(n + 1) % v.Length]).Length > 1e-6)];
            if (face.Length > 2) one.Polys.Add(new Poly(s < 0 ? face : [.. face.Reverse()], i % 2 == 0 ? paint : paint.Up));
          }
        }
      }
      m.Add(one.Turn(i * 360.0 / fronds).Move(path[^1]));
    }
    for (var i = 0; i < 4; i++) m.Add(Ball(r * .62, Pumpkin.Shade, 7, 5).Scale(1, 1.25, 1).Move(path[^1] + new V3(Math.Sin(i * 1.6) * r * 1.2, -r * (1.1 + (i % 2 * .5)), Math.Cos(i * 1.6) * r * 1.2)));
    return m;
  }

  private static Mesh Giant() {
    // Whoever has rubbed this one needed both arms, and a ladder.
    V3 belt = (0, .330, .000);
    var m = Mesh.Of(Stand(.295), Lamp(.290, lid: false).Turn(-34).Move(.000, .042, -.010));
    m.Add(Whirl((0, .200, -.010), belt, .092, .146, 3, 16), Wisp(.044, (-.100, .300, -.080), (-.230, .280, -.060), (-.250, .190, .060), (-.180, .150, .150)));
    m.Add(Chest().Scale(1.72, 1.46, 1.55).Move(belt));
    // A sash for the good days. So far there have been two.
    m.Add(Torus(.168, .022, Tint.Shade, 18, 6).Scale(1, 1.25, .92).Roll(-32).Move(0, .478, 0));
    V3 right = (-.292, .380, .150), left = (.168, .374, .150);
    m.Add(Arm_((-.176, .546, 0), right, 1.72, (-.296, .446, .010)), Arm_((.176, .546, 0), left, 1.72, (.326, .420, .010)));
    foreach (var s in _sides) m.Add(Torus(.074, .0135, Gold, 12, 5).Roll(s * -50).Move(s * .206, .522, .004));
    // The shade was included.
    m.Add(Palm(.560, .036, 8, -.030, .36).Lift(-.190).Tip(9).Roll(12).Move(right));
    for (var i = 0; i < 6; i++) m.Add(Tube(Curve(2, (0, -.190, .012), (0, -.226, .044), (0, -.240 + (i % 2 * .024), .078)), [.018, .014, .010, .006, .001], Clay.Shade, 5).Turn(i * 60).Tip(9).Roll(12).Move(right));
    return m;
  }

  /// <summary>It flies, but only if one isn't looking at the fringes.</summary>
  private static Mesh Carpet(double w, double l, double wave) {
    double Rise(double x, double z) => wave * (Math.Sin((z * 17) + (x * 3)) + (.35 * Math.Sin((z * 9) - (x * 8))));
    Mesh Laid(Mesh flat) => flat.Refine(.078).Map(p => p with { Y = p.Y + Rise(p.X, p.Z) });
    var m = Laid(Block(w, .020, l, Tint, .005).Lift(-.010));
    m.Add(Laid(Block(w - .034, .006, l - .034, Cream, 0).Lift(.0080)), Laid(Block(w - .056, .006, l - .056, Tint, 0).Lift(.0105)));
    foreach (var s in _sides) {
      m.Add(Laid(Block(w - .080, .006, .016, Gold, 0).Move(0, .0130, s * ((l / 2) - .060))));
      for (var i = 0; i < 9; i++) {
        var x = (i - 4) * (w - .020) / 8;
        m.Add(Cone(.0095, .040, Gold, 5).Tip(s > 0 ? 100 : -100).Move(x, Rise(x, s * l / 2) - .010, s * ((l / 2) - .004)));
      }
    }
    return m;
  }

  private static Mesh Rider() {
    var m = Mesh.Of(Stand(.225), Peg(.011, .150, Birch, .002, 7).Lift(.040), Lathe(8, Brass, .003, (.026, .040), (.022, .056)), Carpet(.330, .470, .012).Lift(.200));
    // From the belt down there is only smoke.
    V3 belt = (0, .310, 0), right = (-.180, .400, .074), left = (.130, .374, .130);
    m.Add(Lathe(12, Tint, 0, (.052, .206), (.108, .222), (.122, .246), (.108, .272), (.080, .312)), Wisp(.036, (.050, .238, .064), (.130, .246, .010), (.134, .248, -.090), (.060, .250, -.146), (-.040, .256, -.130)));
    return m.Add(Genie(belt, right, left), Spear(.62, .26, Gold).Tip(13).Roll(6).Move(right), Tube(Curve(3, left, (.114, .310, .198), (.120, .222, .226)), [.0055], Gold, 5));
  }

  private static Mesh Knight() {
    // It has more arms than he has. They get along.
    var m = LongStand(.210, .310);
    Paint shell = Basalt;
    m.Add(Hull(shell, .014, (-.070, .124, -.150), (.070, .124, -.150), (-.092, .120, .020), (.092, .120, .020), (-.080, .126, .140), (.080, .126, .140), (-.064, .210, -.150), (.064, .210, -.150), (-.084, .232, .010), (.084, .232, .010), (-.066, .210, .150), (.066, .210, .150)));
    // Plates of gold, one over the other, like those of a door.
    for (var i = 0; i < 4; i++) {
      double z = .100 - (i * .076), w = .098 - (Math.Abs(i - 1.2) * .007);
      m.Add(Hull(i % 2 == 0 ? Gold : Brass, .007, (-w, .180, z - .050), (w, .180, z - .050), (-w, .180, z + .034), (w, .180, z + .034), (-w * .72, .250 - (i * .004), z - .052), (w * .72, .250 - (i * .004), z - .052), (-w * .70, .240 - (i * .004), z + .030), (w * .70, .240 - (i * .004), z + .030)));
    }
    m.Add(Hull(shell, .010, (-.056, .150, .130), (.056, .150, .130), (-.050, .214, .130), (.050, .214, .130), (-.044, .152, .196), (.044, .152, .196), (-.036, .204, .190), (.036, .204, .190)), Hull(Gold, .006, (-.048, .204, .128), (.048, .204, .128), (-.036, .206, .194), (.036, .206, .194), (-.030, .226, .134), (.030, .226, .134), (-.022, .222, .176), (.022, .222, .176)));
    foreach (var s in _sides) {
      m.Add(Ball(.0125, Ink, 8, 5).Scale(.8, 1.2, .8).Move(s * .036, .190, .194), Ball(.0044, Snow.Edge, 5, 4).Move((s * .036) + .004, .198, .204), Cone(.010, .026, Cream, 5).Tip(150).Move(s * .016, .158, .194));
      // Two pairs of pliers.
      V3 elbow = (s * .150, .200, .176), wrist = (s * .132, .184, .226);
      m.Add(Tube([(s * .066, .176, .110), elbow, wrist], [.024, .026, .024], shell, 7), Ball(.030, shell.Light, 8, 6).Move(elbow));
      m.Add(Mesh.Of(Ball(.050, Gold, 9, 6).Scale(1.05, .72, 1.05).Move(0, 0, .024), Hull(Gold, .006, (.008, -.018, .040), (.050, -.018, .030), (.008, .018, .040), (.050, .018, .030), (.034, -.012, .108), (.062, -.012, .090), (.034, .012, .108), (.062, .012, .090), (.012, 0, .152)), Hull(Brass, .005, (-.010, -.014, .046), (-.050, -.014, .030), (-.010, .014, .046), (-.050, .014, .030), (-.034, 0, .106), (-.052, 0, .092), (-.014, 0, .132))).Scale(s, 1, 1).Outward().Turn(s * -4).Move(wrist));
      // Four legs on each side, and none of them in step.
      for (var i = 0; i < 4; i++) {
        var z = .084 - (i * .066);
        m.Add(Tube([(s * .070, .158, z), (s * .142, .176 + (i % 2 * .010), z + .020 - (i * .012)), (s * .160, .108, z + .026 - (i * .018)), (s * (.176 - (Math.Abs(i - 1.5) * .010)), .044, z + .030 - (i * .024))], [.0165, .0150, .0125, .0050], shell.Light, 6));
      }
    }
    // The tail has a lance of its own.
    V3[] tail = Curve(3, (0, .190, -.150), (.020, .220, -.250), (.070, .350, -.330), (.146, .500, -.306), (.188, .580, -.210));
    for (var i = 0; i + 1 < tail.Length; i++) {
      var (way, r) = (tail[i + 1] - tail[i], .044 - (i * .0022));
      m.Add(Lathe(8, i % 2 == 0 ? shell : Gold, 0, (r * .82, -.004), (r, way.Length * .45), (r * .84, way.Length + .004)).Aim(way).Move(tail[i]));
    }
    m.Add(Ball(.040, Gold, 9, 6).Move(.192, .590, -.192), Tube(Curve(3, (.194, .604, -.176), (.198, .626, -.116), (.190, .588, -.050)), [.026, .022, .017, .012, .007, .003, .001], Steel, 7));
    // Cloth, down to where the legs begin.
    m.Add(Hull(Tint, .009, (-.112, .148, -.082), (.112, .148, -.082), (-.112, .148, .058), (.112, .148, .058), (-.084, .268, -.082), (.084, .268, -.082), (-.082, .266, .056), (.082, .266, .056)), Block(.236, .012, .150, Cream, .003).Move(0, .152, -.012));
    foreach (var s in _sides) for (var i = 0; i < 4; i++) m.Add(Cone(.0095, .030, Gold, 5).Tip(180).Move(s * .112, .148, -.064 + (i * .036)));
    V3 belt = (0, .320, -.030), right = (-.172, .400, .060), left = (.128, .392, .078);
    m.Add(Lathe(12, Tint, 0, (.060, .262), (.092, .272), (.092, .296), (.078, .322)).Move(0, 0, -.030), Chest(Gold.Shade).Move(belt), Arm_(belt + new V3(-.096, .146, 0), right), Arm_(belt + new V3(.096, .146, 0), left));
    foreach (var s in _sides) m.Add(Dome(.052, Gold, 10, 3, .85).Roll(s * -54).Move(s * .098, .468, -.032));
    m.Add(Lance(Gold).Tip(24).Roll(5).Move(right));
    return m.Add(Spun(14, Gold, (.084, 0), (.092, .004), (.092, .014, Tint), (.076, .024), (.030, .032, Gold), (0, .040)).Smooth(false).Tip(90).Turn(34).Move(left + new V3(.020, 0, .025)));
  }

  private static Mesh Catapult() {
    // Your wish is my command. The wish was: over the wall with it.
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Block(.036, .046, .440, Oak, .009).Move(s * .110, .118, -.006));
      foreach (var z in (double[])[-.146, .146]) m.Add(Units.Wheel(.082).Roll(s * -90).Move(s * .130, .082, z));
      m.Add(Plate([(-.120, .010), (-.080, -.052), (-.040, .000), (0, -.052), (.040, .000), (.080, -.052), (.120, .010), (.120, .034), (-.120, .034)], .016, Tint, .005).Turn(90).Move(s * .134, .180, 0));
    }
    foreach (var z in (double[])[-.184, -.062, .062, .178]) m.Add(Block(.250, .034, .050, Walnut, .007).Move(0, .118, z));
    m.Add(Torus(.082, .016, Tint, 14, 6).Lift(.142), Lamp(.262, lid: true).Move(0, .136, -.030));
    // Out of the spout, once around the lid, and up.
    V3 wrist = (0, .486, -.090);
    m.Add(Sweep(Curve(5, (0, .286, .222), (0, .360, .260), (.030, .440, .180), (.010, .452, .040), wrist), 12, (i, k) => (.026 + (.026 * i / 20)) * (k % 3 == 0 ? 1.07 : .98), Tint, 14));
    m.Add(Lathe(10, Gold, .004, (.056, 0), (.060, .024)).Aim((0, .4, -1)).Move(0, .480, -.070));
    // A hand of smoke, and something for the neighbors in it.
    var hand = Mesh.Of(Hull(Tint, .014, (-.054, -.020, -.040), (.054, -.020, -.040), (-.058, .012, -.050), (.058, .012, -.050), (-.058, -.020, .046), (.058, -.020, .046), (-.066, .014, .054), (.066, .014, .054)));
    for (var i = 0; i < 4; i++) hand.Add(Tube(Curve(2, (-.051 + (i * .034), .000, -.036), (-.054 + (i * .036), .036, -.078), (-.050 + (i * .0335), .090, -.066)), [.0200, .0195, .0185, .0165, .0100], i % 2 == 0 ? Tint : Tint.Light, 7));
    hand.Add(Tube(Curve(2, (.052, .000, .020), (.096, .034, .030), (.086, .086, .022)), [.022, .021, .0195, .0170, .0105], Tint.Light, 7), Rock(.068, .064, .068, 20, 11, Stone, .006).Move(0, .074, .002));
    m.Add(hand.Scale(1.12).Tip(-16).Move(0, .504, -.114));
    return m.Add(Flag(.36, .15, .095).Move(-.108, .140, -.190));
  }

  private static Mesh Explorer() {
    V3 belt = (0, .184, 0), right = (-.186, .222, .112), left = (.122, .216, .158);
    var m = Mesh.Of(Lamp(.150, lid: false).Turn(-30), Whirl((0, .080, 0), belt, .040, .084, 4), Wisp(.022, (.050, .160, -.050), (.120, .130, -.050), (.130, .070, .030), (.080, .046, .090)));
    m.Add(Genie(belt, right, left, Sand), Torus(.066, .015, Tint, 14, 5).Lift(.352));
    // The bag of somebody who has been told that it would only take an afternoon.
    m.Add(Box(.170, .170, .100, Mud, .014).Move(0, .190, -.150), Box(.180, .046, .110, Mud.Light, .010).Move(0, .312, -.150), Block(.030, .064, .014, Brass, .003).Move(0, .306, -.206));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .060, .330, -.110), (s * .080, .372, -.020), (s * .082, .304, .088), (s * .070, .232, .070)), [.0110], Mud.Shade, 6), Box(.050, .080, .060, Mud, .010).Move(s * .108, .196, -.150));
    // It does fly. It just doesn't know the way either.
    m.Add(Lathe(11, Tint, .005, (.044, -.150, Cream), (.047, -.112, Tint), (.047, .112, Cream), (.044, .150)).Roll(90).Move(0, .404, -.150));
    foreach (var s in _sides) {
      m.Add(Lathe(11, Tint.Shade, 0, (.032, .150), (.030, .152)).Roll(s * -90).Move(0, .404, -.150), Lathe(11, Cream, 0, (.018, .151), (.016, .1535)).Roll(s * -90).Move(0, .404, -.150));
      for (var i = 0; i < 5; i++) m.Add(Cone(.0065, .024, Gold, 4).Roll(s * -90).Move(s * .146, .404 + (Math.Sin(i * 1.26) * .036), -.150 + (Math.Cos(i * 1.26) * .036)));
      m.Add(Torus(.0480, .0065, Mud.Shade, 11, 4).Roll(90).Move(s * .070, .404, -.150));
    }
    m.Add(Staff(.58, .222).Tip(-6).Roll(5).Move(right), Tube(Curve(3, (0, .352, 0), (0, .404, .008), (.020, .428, .040), (.004, .406, .062)), [.0150, .0145, .0140, .0135, .0125, .0110, .0095, .0075, .0050, .0030], Walnut, 6).Tip(-6).Roll(5).Move(right));
    // The palm trees grow downwards, and the sun is below them. He has noticed that something is odd about it.
    var map = Mesh.Of(Plate([(-.082, -.056), (-.030, -.050), (.030, -.058), (.082, -.050), (.080, .056), (.026, .050), (-.032, .058), (-.084, .050)], .010, Cream, .002), Block(.140, .0060, .003, Sea, 0).Move(0, .020, .0060));
    foreach (var (x, k) in ((double, double)[])[(-.044, 1), (-.022, .8)]) {
      map.Add(Block(.0050, .030 * k, .003, Mud, 0).Move(x, .004, .0060));
      foreach (var a in (double[])[-58, 0, 58]) map.Add(Hull(Leaf, 0, (-.0050, 0, 0), (.0050, 0, 0), (0, -.020 * k, 0), (-.0050, 0, .003), (.0050, 0, .003), (0, -.020 * k, .003)).Roll(a).Move(x, .004 - (.013 * k), .0055));
    }
    map.Add(Drop(.0105, GlowFire, 8, 1, .25).Move(.046, -.026, .0050));
    foreach (var a in (double[])[45, -45]) map.Add(Block(.022, .0055, .003, Brick, 0).Roll(a).Move(.020, .000, .0062));
    return m.Add(map.Tip(-34).Turn(-22).Move(left + new V3(-.050, .030, .018)), Ball(.012, _skin, 6, 4).Move(left + new V3(-.012, .030, .030)));
  }

  // On the water -----------------------------------------------------------------------------------------------------------------------------

  /// <summary>Somebody who sits on his own smoke. The neck comes out .286 above it, times <paramref name="k"/>.</summary>
  private static Mesh Crew(V3 at, double k, V3 right, V3 left) => Mesh.Of(Whirl(at, at + new V3(0, .088 * k, 0), .118 * k, .092 * k, 2), Chest().Scale(k).Move(at + new V3(0, .088 * k, 0)), Arm_(at + (new V3(-.096, .234, 0) * k), right, k * 1.05), Arm_(at + (new V3(.096, .234, 0) * k), left, k * 1.05));

  private static Mesh Oar(double length) => Mesh.Of(Peg(.0110, length, Walnut, .002, 6), Plate([(-.014, .012), (.014, .012), (.034, -.046), (.034, -.096), (0, -.134), (-.034, -.096), (-.034, -.046)], .016, Gold, .005));

  private static Mesh Raft() {
    // The only one in the shop that couldn't fly, and it can't swim either.
    var m = Carpet(.360, .480, .007).Lift(.082);
    foreach (var x in _sides) {
      foreach (var z in _sides) {
        var skin = Mesh.Of(Ball(.066, Sand, 10, 7).Scale(.98, .84, 1.20), Lathe(7, Sand.Shade, 0, (.020, 0), (.012, .016), (.020, .030)).Smooth(false).Tip(z * 72).Move(0, .006, z * .074), Torus(.0150, .0045, Mud, 8, 4).Tip(z * 72).Move(0, .010, z * .088));
        foreach (var a in _sides) foreach (var b in _sides) skin.Add(Cone(.014, .034, Sand.Shade, 5).Aim((a, -.5, b * .8)).Move(a * .044, -.022, b * .040));
        m.Add(skin.Move(x * .122, .014, z * .162), Rope([(x * .070, .080, z * .140), (x * .122, .074, z * .176), (x * .180, .078, z * .150)], .0045));
      }
    }
    m.Add(Lathe(8, Gold, .003, (.034, .086), (.028, .112)).Move(0, 0, -.140), Units.Mast(.500).Move(0, .086, -.140), Units.Yard(.340).Move(0, .566, -.128), Units.Yard(.300, .009).Move(0, .246, -.128), Units.Sail(.31, .315, .060, Tint, (u, _) => Math.Abs(u) < .30).Move(0, .248, -.118), Pennant(.12, .07).Move(.006, .585, -.140));
    m.Add(Plate(Star(8, .044, .026), .012, Gold, .003).Tip(-6).Move(0, .404, -.052));
    V3 at = (0, .092, .080), low = (-.262, .040, .190), way = new V3(.52, .84, -.06).Unit;
    return m.Add(Crew(at, .76, low + (way * .110), low + (way * .236)), Oar(.280).Aim(way).Move(low));
  }

  private static Mesh Scout() {
    // It still smells of olives. The light at the front is for the fish.
    var m = Dugout(.540, t => (.122 * Math.Pow(Math.Max(.02, 1 - Math.Pow(Math.Abs(t), 2.4)), .60), .092 + (.030 * t * t), -.052 + (.046 * Math.Pow(Math.Abs(t), 3))), Brass, Tint, Brass.Shade);
    m.Add(Tube(Curve(3, (0, .046, .216), (0, .066, .290), (0, .116, .330), (0, .176, .352)), [.050, .044, .038, .033, .029, .026, .025, .026, .029, .034], Brass, 8), Hull(GlowFire, .002, (-.016, 0, -.012), (.016, 0, -.012), (0, 0, .018), (-.012, .030, 0), (.014, .026, 0), (.002, .074, .004)).Move(0, .172, .352));
    m.Add(Tube(Curve(3, (0, .060, -.240), (0, .130, -.300), (0, .216, -.284), (0, .210, -.206), (0, .140, -.196)), [.020, .019, .018, .017, .016], Brass, 7));
    // The smoke goes where it wants to. So far that has been the right direction.
    m.Add(Tube(Curve(2, (0, .060, -.070), (.006, .360, -.070), (0, .680, -.070)), [.017, .016, .0145, .0130, .011], Walnut, 7), Ball(.0190, Gold, 8, 5).Move(0, .686, -.070));
    var sail = Mesh.Of(Plate([(.016, .012), (.120, .030), (.220, .036), (.300, .066), (.286, .130), (.226, .156), (.240, .200), (.190, .262), (.140, .280), (.128, .342), (.084, .398), (.050, .410), (.016, .470)], .018, Tint, .006), Plate([(.050, .076), (.150, .086), (.236, .096), (.206, .136), (.180, .190), (.120, .196), (.052, .186)], .026, Tint.Light, .004));
    m.Add(sail.Turn(62).Move(0, .160, -.070).Wind(p => .20), Tube((0, .172, -.070), (.150, .215, -.345), .009, Walnut, 6));
    m.Add(Wisp(.020, (.142, .240, -.316), (.176, .276, -.350), (.166, .320, -.342), (.140, .312, -.312)), Pennant(.13, .060).Turn(35).Move(0, .616, -.070));
    V3 at = (0, .070, .074), right = (-.118, .176, .158), left = (.112, .176, .150);
    return m.Add(Crew(at, .64, right, left), Oar(.200).Lift(-.128).Tip(16).Roll(-26).Move(right));
  }

  /// <summary>Whoever asks what the ram is has never met one. It looks to +Z.</summary>
  private static Mesh Ram() {
    var m = Mesh.Of(Hull(Gold, .012, (-.050, .040, -.080), (.050, .040, -.080), (-.054, -.050, -.080), (.054, -.050, -.080), (-.050, .064, .010), (.050, .064, .010), (-.052, -.034, .020), (.052, -.034, .020)), Hull(Gold, .010, (-.044, .060, .000), (.044, .060, .000), (-.046, -.030, .010), (.046, -.030, .010), (-.030, .022, .104), (.030, .022, .104), (-.032, -.038, .100), (.032, -.038, .100), (0, .016, .116)));
    m.Add(Hull(Brass.Shade, .003, (-.020, -.012, .104), (.020, -.012, .104), (0, -.026, .112), (0, -.010, .114)));
    foreach (var s in _sides) {
      m.Add(Ball(.0120, Ink, 8, 5).Scale(.7, 1.25, 1).Move(s * .043, .028, .046), Ball(.0042, Snow.Edge, 5, 4).Move(s * .050, .035, .052), Ball(.0060, Ink, 6, 4).Move(s * .014, .008, .114));
      // Once around the ear, and once more for the effect.
      m.Add(Tube(Curve(4, (s * .030, .056, -.010), (s * .070, .100, -.040), (s * .098, .052, -.092), (s * .102, -.024, -.062), (s * .106, -.030, .010), (s * .112, .018, .022), (s * .122, .026, -.016)), [.030, .031, .031, .031, .030, .029, .028, .027, .026, .025, .024, .023, .022, .021, .020, .018, .016, .014, .012, .010, .008, .006, .004, .002, .001], Cream, 7));
    }
    return m;
  }

  private static Mesh Rammer() {
    var m = Units.Boat(.70, .140, .110, Walnut, Tint, .15, .13);
    m.Add(Ram().Scale(1.10).Move(0, .046, .358), Lathe(9, Brass, .004, (.074, 0), (.072, .022)).Smooth(false).Tip(90).Move(0, .040, .284));
    m.Add(Units.Mast(.58, .018).Move(0, .09, -.090), Units.Yard(.40).Move(0, .600, -.076), Units.Sail(.38, .330, .080, Tint, (u, _) => Math.Abs(u) is > .24 and < .55).Move(0, .270, -.068), Plate(Star(8, .056, .034), .012, Gold, .003).Move(0, .174, .001).OnSail(.38, .330, .080).Move(0, .270, -.068));
    for (var i = 0; i < 4; i++) {
      var z = -.185 + (i * .098);
      foreach (var s in _sides) {
        m.Add(Spun(9, i % 2 == 0 ? Brass : Tint, (.043, 0), (.041, .010, i % 2 == 0 ? Tint : Brass), (.016, .015, Gold), (0, .020)).Smooth(false).Roll(s * -90).Move(s * (.139 - (.030 * Math.Pow((z + .02) / .3, 2))), .118, z));
        if (i < 3) m.Add(Tube((s * .118, .078, z + .049), (s * .262, -.028, z + .010), .0080, Walnut, 5), Plate(Petal(.038, .066, .5), .012, Gold, .004).Tip(90).Roll(s * -36).Move(s * .274, -.036, z - .020));
      }
    }
    m.Add(Pennant(.17, .08).Move(.006, .680, -.090), Tube(Curve(4, (0, .215, -.318), (0, .320, -.360), (0, .375, -.312), (0, .325, -.280)), [.026, .025, .024, .023, .022, .020, .018, .016, .014, .012, .010, .009, .001], Gold, 7));
    V3 at = (0, .104, .140), right = (-.112, .240, .226), left = (.112, .240, .226);
    return m.Add(Crew(at, .68, right, left), Tube((-.130, .240, .228), (.130, .240, .228), .0085, Gold, 6));
  }

  private static Mesh Fireball(double r) {
    var m = Rock(r, r, r, 16, 7, GlowFire, r * .08);
    for (var i = 0; i < 7; i++) {
      var (sin, cos) = Math.SinCos(i * 2.4);
      m.Add(Hull(i % 2 == 0 ? GlowLava : GlowFire, 0, (-r * .30, 0, -r * .20), (r * .30, 0, -r * .20), (0, 0, r * .34), (r * .10, r * .85, 0)).Aim((sin * (.4 + (i * .06)), .8, cos * (.4 + (i * .06)))).Move(new V3(sin * (.4 + (i * .06)), .8, cos * (.4 + (i * .06))).Unit * (r * .74)));
    }
    return m;
  }

  private static Mesh Bomber() {
    var m = Units.Boat(.66, .178, .130, Oak, Tint, .10, .09);
    // Three rubs for a wish, four for this.
    m.Add(Spun(14, Walnut, (.112, 0), (.112, .022, Gold), (.106, .028, Walnut), (0, .029)).Move(0, .126, .090), Lamp(.250).Tip(-34).Move(0, .146, .060), Fireball(.052).Move(0, .420, .192), Hull(GlowLava, 0, (-.020, .366, .166), (.020, .366, .166), (0, .366, .200), (0, .354, .182), (-.030, .402, .188), (.030, .402, .188)));
    foreach (var s in _sides) m.Add(Hull(Walnut, .007, (s * .108, .150, .020), (s * .108, .150, .130), (s * .130, .150, .020), (s * .130, .150, .130), (s * .118, .232, .046), (s * .134, .232, .046), (s * .118, .232, .092), (s * .134, .232, .092)));
    // A brazier with the rest of the evening in it.
    m.Add(Spun(10, Brass, (.030, .130), (.018, .150), (.050, .180), (.056, .196, Gold), (.056, .204), (.046, .200, Ink)).Move(-.106, 0, -.090), Fireball(.028).Move(-.114, .214, -.082), Fireball(.022).Move(-.088, .212, -.102));
    m.Add(Units.Mast(.56, .017).Move(0, .11, -.290), Units.Yard(.34).Move(0, .605, -.277), Units.Sail(.32, .290, .034, Tint, (_, v) => v is > .36 and < .62).Move(0, .315, -.271), Pennant(.15, .075).Move(.006, .665, -.290));
    V3 at = (.072, .134, -.042), right = (.022, .262, .048), left = (.176, .268, .040);
    return m.Add(Crew(at, .66, right, left), Rock(.030, .016, .034, 12, 4, Cream, .003).Tip(-20).Move(.016, .256, .074));
  }

  /// <summary>A dome like an onion, with a finial. The origin is where it stands.</summary>
  private static Mesh Onion(double r, Paint paint, int sides = 12) => Mesh.Of(Spun(sides, Gold, (r * .84, -r * .10), (r * .90, 0, paint), (r * 1.02, r * .34), (r * 1.00, r * .70), (r * .76, r * 1.08), (r * .40, r * 1.40), (r * .14, r * 1.66, Gold), (r * .08, r * 1.74), (r * .17, r * 1.90), (r * .06, r * 2.06), (0, r * 2.42)));

  /// <summary>An arch like a keyhole, looking to +Z.</summary>
  private static Mesh Keyhole(double w, double h, Paint fill, Paint frame) {
    static (double, double)[] Outline(double w, double h) => [(-w * .40, 0), (w * .40, 0), (w * .40, h * .46), (w * .52, h * .64), (w * .40, h * .84), (0, h), (-w * .40, h * .84), (-w * .52, h * .64), (-w * .40, h * .46)];
    return Mesh.Of(Plate(Outline(w * 1.42, h * 1.16), .014, frame, .003), Plate(Outline(w, h), .024, fill, .002));
  }

  private static Mesh Juggernaut() {
    // Sindbad had already lit a fire on it when the island opened one eye.
    Paint skin = Slate.Shade;
    V3[] Section(double z, double w, double low, double high) => [.. Enumerable.Range(0, 14).Select(i => { var (sin, cos) = Math.SinCos((i + .5) * Math.Tau / 14); return new V3(cos * w, ((low + high) / 2) + (Math.Sign(sin) * Math.Pow(Math.Abs(sin), .8) * (high - low) / 2), z); })];
    var m = Loft([Section(-.500, .030, .060, .110), Section(-.430, .074, .004, .124), Section(-.330, .140, -.044, .140), Section(-.180, .200, -.060, .158), Section(.020, .226, -.060, .168), Section(.200, .216, -.060, .172), Section(.360, .176, -.058, .160), Section(.460, .118, -.050, .124), Section(.510, .050, -.026, .070)], skin, true);
    // It smiles. That's what the crew finds so worrying.
    m.Repaint((c, _, p) => c.Y < .012 && c.Z > .02 ? Cream : p);
    foreach (var s in _sides) {
      m.Add(Tube(Curve(3, (0, .046, .520), (s * .106, .040, .474), (s * .176, .044, .370), (s * .204, .066, .282)), [.0070], Ink, 5));
      m.Add(Ball(.026, Cream.Light, 10, 7).Scale(.62, 1, 1.1).Move(s * .202, .100, .248), Ball(.0140, Ink, 8, 6).Scale(.7, 1.1, 1).Move(s * .214, .098, .254), Hull(skin.Light, .004, (s * .188, .106, .214), (s * .188, .106, .284), (s * .227, .108, .218), (s * .227, .108, .280), (s * .200, .136, .222), (s * .200, .136, .276)));
      m.Add(Hull(skin, .010, (s * .190, .020, .060), (s * .190, .020, .160), (s * .196, .044, .076), (s * .196, .044, .150), (s * .300, -.020, .010), (s * .296, -.020, .074), (s * .290, -.002, .020)));
      m.Add(Hull(skin.Light, .009, (0, .072, -.460), (0, .110, -.440), (0, .086, -.510), (s * .070, .150, -.520), (s * .150, .196, -.500), (s * .140, .174, -.560), (s * .040, .134, -.570)));
    }
    // Sand, palms, and everything else that a coast needs.
    m.Add(Rock(.186, .030, .300, 26, 13, Sand, .006, .06, 0).Move(0, .154, -.070), Rock(.156, .040, .126, 18, 21, Sand, .006, .06, 0).Move(0, .136, -.334), Rock(.050, .030, .044, 14, 5, Stone, .005).Move(.134, .176, .130), Rock(.034, .022, .034, 12, 7, Granite, .005).Move(-.124, .176, .164));
    foreach (var (x, z, h, turn, lean) in ((double, double, double, double, double)[])[(-.160, .156, .200, -70, .020), (.158, .160, .180, 70, .018)]) m.Add(Palm(h, .014, 7, lean).Turn(turn).Move(x, .162, z));
    // The palace came with the bay. It has a door towards the sea, and now it has one on every side.
    m.Add(Box(.250, .150, .200, Cream, .010, .240, .190).Move(0, .166, -.320), Box(.272, .024, .222, Gold, .005).Move(0, .310, -.320), Keyhole(.062, .104, Walnut, Tint).Move(0, .170, -.222));
    foreach (var s in _sides) {
      m.Add(Keyhole(.028, .050, GlowWindow, Tint).Move(s * .076, .206, -.224), Keyhole(.028, .050, GlowWindow, Tint).Turn(s * 90).Move(s * .124, .206, -.320));
      m.Add(Lathe(8, Cream, .003, (.034, .164), (.029, .392)).Smooth(false).Move(s * .134, 0, -.404), Lathe(8, Gold, .002, (.037, .386), (.037, .396)).Smooth(false).Move(s * .134, 0, -.404), Onion(.034, Tint, 8).Move(s * .134, .398, -.404));
      for (var i = 0; i < 3; i++) m.Add(Box(.030, .030, .020, Cream, .004).Move(s * (.026 + (i * .044)), .332, -.222));
    }
    m.Add(Units.Mast(.500, .024).Move(0, .170, .010), Units.Yard(.48, .014).Move(0, .610, .030), Units.Sail(.45, .290, .095, Tint, (u, _) => Math.Abs(u) < .22).Move(0, .322, .040), Pennant(.18, .080).Move(.010, .634, .010), Units.Mast(.360, .018).Move(0, .170, .225), Units.Yard(.30, .011).Move(0, .504, .240), Units.Sail(.27, .205, .058, Cream).Move(0, .300, .246));
    // Every now and then it clears its throat.
    m.Add(Lathe(8, Ink, 0, (.018, .160), (.016, .1675)).Move(0, 0, .356));
    for (var i = 0; i < 5; i++) m.Add(Tube(Curve(2, (0, .160, 0), (0, .232, .012), (0, .246, .052), (0, .206, .078)), [.0110, .0120, .0125, .0120, .0110, .0095, .0060], i % 2 == 0 ? Ice : Snow, 5).Turn(i * 72).Move(0, 0, .356));
    V3 at = (0, .334, -.322), right = (-.166, .512, -.216), left = (.160, .474, -.200);
    m.Add(Crew(at, .92, right, left), Scimitar(.190, .90).Tip(-4).Roll(-4).Move(right));
    return m;
  }

  private static Mesh Dinghy() {
    // Thirty-nine others have stayed at home, and they were right.
    var m = Jar(eyes: false).Move(0, -.150, 0).Scale(.86, 1.22, .80).Tip(74).Move(0, .050, -.010);
    foreach (var s in _sides) m.Add(Ball(.0200, GlowWindow, 9, 6).Scale(1, .85, .5).Tip(-10).Turn(s * 14).Move(s * .031, .126, .2850), Ball(.0092, Ink, 7, 5).Scale(1, 1.15, .5).Move(s * .031, .126, .2955));
    m.Add(Lathe(7, Gold, .002, (.026, .140), (.020, .156)).Smooth(false).Move(0, 0, -.110), Peg(.0085, .270, Walnut, 0, 6).Move(0, .140, -.110), Ball(.0130, Gold, 7, 5).Move(0, .414, -.110), Pennant(.140, .080).Move(.004, .318, -.110));
    foreach (var s in _sides) {
      V3 hand = (s * .156, .128, .066), bowl = (s * .286, -.028, .124);
      m.Add(Tube([(s * .064, .100, .176), (s * .116, .134, .130), hand], [.018, .018, .017], _skin, 7), Ball(.022, _skin, 8, 6).Move(hand), Tube([hand + new V3(s * -.040, .046, -.018), hand, bowl], [.0075], Walnut, 6));
      // Ladles. The kitchen has forty of them.
      m.Add(Lathe(9, Brass, 0, (0, -.028), (.026, -.018), (.034, .006, Brass.Light), (.028, .006, Brass.Shade), (0, -.014)).Tip(20).Roll(s * -34).Move(bowl + new V3(s * .010, .002, .004)));
    }
    return m;
  }

  private static Mesh Pirate() {
    var m = Units.Boat(.64, .140, .110, Ink, Tint, .10, .12);
    m.Add(Units.Mast(.60, .017).Move(0, .09, -.120), Units.Yard(.38).Move(0, .610, -.106), Units.Sail(.36, .330, .075, Ink).Move(0, .275, -.100));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .280, -.076), (x + .034, .280, -.076), (x, .215, -.082), (x - .03, .285, -.090), (x + .03, .285, -.090)));
    // On the sail: what they have stolen, and what they have stolen it with.
    Mesh Saber() => Mesh.Of(Plate([(-.008, -.040), (.009, -.040), (.015, .000), (.030, .040), (.034, .076), (.022, .112), (.012, .076), (.002, .040), (-.008, .000)], .012, Tint, .003), Block(.040, .010, .014, Tint.Light, .002).Move(.001, -.044, 0), Block(.013, .030, .013, Tint.Light, .002).Move(.001, -.064, 0));
    var loot = Mesh.Of(Saber().Roll(50).Move(.030, .187, 0), Saber().Scale(-1, 1, 1).Roll(-50).Move(-.030, .187, .005), Mesh.Of(Plate([(-.040, .006), (-.018, -.012), (.018, -.012), (.034, .002), (.058, .020), (.052, .026), (.032, .016), (.018, .020), (.006, .024), (.004, .034), (-.004, .034), (-.006, .024), (-.022, .020)], .014, Tint.Light, .003)).Scale(1.25).Move(-.010, .277, 0));
    m.Add(loot.OnSail(.36, .330, .075).Move(0, .275, -.100));
    // The one at the front was poured out by accident. He has never forgiven them.
    var shadow = Mesh.Of(Whirl((0, .010, -.030), (0, .110, .010), .030, .066, 3, 10).Repaint((_, _, p) => Ink with { Step = p.Step }), Lathe(10, Ink.Light, 0, (.060, .110), (.076, .160), (.078, .210), (.056, .250), (.030, .262)).Move(0, 0, .010), Ball(.064, Ink.Light, 12, 8).Move(0, .312, .022), Tube(Curve(2, (0, .366, .004), (0, .410, -.010), (0, .404, -.056)), [.016, .020, .018, .012, .001], Ink, 6));
    foreach (var s in _sides) shadow.Add(Tube([(s * .066, .226, .010), (s * .116, .230, .060), (s * .100, .262, .112)], [.026, .023, .017], Ink.Light, 7), Block(.020, .0095, .010, GlowMagic, .002).Roll(s * -16).Move(s * .023, .318, .0830), Cone(.0070, .026, Cream, 5).Tip(70).Move(s * .094, .268, .119), Cone(.0070, .026, Cream, 5).Tip(70).Move(s * .108, .264, .119));
    m.Add(shadow.Scale(.90).Tip(8).Move(0, .150, .262));
    // The captain is number one of the forty.
    m.Add(Jar().Scale(.66).Move(0, .098, .050), Lid().Scale(.66).Tip(-9).Move(0, .330, .044), Lathe(12, Gold, 0, (.0150, 0), (.0175, .004), (.0120, .004, Ink), (.0110, .002)).Tip(82).Turn(24).Move(.0245, .318, .1060));
    foreach (var s in _sides) m.Add(Lathe(8, Iron, .004, (.022, 0), (.018, .055), (.023, .068)).Roll(s * -90).Move(s * .114, .120, -.060));
    return m.Add(Pennant(.17, .085).Move(.006, .690, -.120));
  }

  public override IEnumerable<Figure> Cast() => [
    new("warrior", Warrior(), _neck), new("archer", Archer(), _neck), new("defender", Defender().Scale(.98), (0, _neck.Y * .98, 0), .98), new("swordsman", Swordsman(), (0, .418, .002)), new("mind_bender", MindBender(), (0, .394, 0)), new("cloak", Cloak()), new("dagger", Dagger().Scale(.95), (0, .4085, .097), .80),
    new("giant", Giant().Scale(.98), (0, .600, .010), 1.29), new("rider", Rider(), (0, .506, 0), .92), new("knight", Knight(), (0, .516, -.030), .92), new("catapult", Catapult()), new("explorer", Explorer(), (0, .380, 0)),
    new("raft", Raft(), (0, .310, .082), .80), new("scout", Scout(), (0, .252, .074), .64), new("rammer", Rammer(), (0, .298, .142), .66), new("bomber", Bomber(), (.072, .334, -.102), .68), new("juggernaut", Juggernaut(), (0, .596, -.322), .84), new("dinghy", Dinghy()), new("pirate", Pirate()),
  ];

  // The city ---------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // The second wish was a palace. He forgot to say where.
    var m = Lamp(.290, lid: false).Turn(135);
    m.Add(Puffs(Tint.Light, [.. Enumerable.Range(0, 10).Select(i => { var (sin, cos) = Math.SinCos((i * Math.Tau / 10) + .2); return ((V3)(sin * .088, .198 + (i % 3 * .008), cos * .088), .036 + (i % 2 * .009)); })]));
    // A door in the belly, for guests who can't come through the spout.
    m.Add(Keyhole(.058, .106, Walnut, Cream).Tip(14).Move(0, .040, .131), Ball(.0060, Gold, 6, 4).Move(.012, .086, .155), Box(.086, .030, .050, Cream, .005).Move(0, 0, .146), Box(.070, .014, .030, Cream.Light, .004).Move(0, .028, .136));
    m.Add(Keyhole(.030, .050, GlowWindow, Cream).Tip(4).Move(0, .092, .154).Turn(58), Keyhole(.030, .050, GlowWindow, Cream).Tip(4).Move(0, .092, .154).Turn(96));
    m.Add(Lathe(12, Cream, .004, (.086, .196), (.078, .330)).Smooth(false), Spun(12, Gold, (.084, .322), (.094, .330), (.094, .342), (.080, .346)).Smooth(false), Lathe(12, Cream, .003, (.070, .344), (.068, .372)).Smooth(false), Onion(.082, Tint, 14).Lift(.376));
    foreach (var a in (double[])[0, 45, 90]) m.Add(Keyhole(.032, .056, GlowWindow, Gold).Tip(-3).Move(0, .254, .0800).Turn(a));
    // Three towers that grew out of the same smoke. The fourth one is still on its way.
    foreach (var (a, r, h, k) in ((double, double, double, double)[])[(-52, .128, .330, 1), (142, .128, .360, 1), (232, .118, .300, .9)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      m.Add(Mesh.Of(Spun(8, Tint.Light, (.012, .150), (.034, .186), (.030, .210, Cream), (.025, h - .012), (.034, h - .006, Gold), (.034, h + .006)).Smooth(false), Onion(.031 * k, Tint, 9).Lift(h + .008), Block(.010, .028, .006, GlowWindow, .001).Move(0, h - .050, .0250).Turn(45 - a)).Move(sin * r, 0, cos * r));
    }
    return m.Standing();
  }

  public override Mesh House() {
    // Olives until last year. Now it's a family of five.
    var m = Spun(14, Clay, (.062, 0), (.070, .008), (.094, .050), (.106, .094, Tint), (.107, .112), (.104, .126, Clay), (.090, .158), (.074, .176), (.082, .186, Clay.Light), (.080, .194), (0, .194));
    for (var i = 0; i < 9; i++) m.Add(Hull(Cream, 0, (-.032, .097, .1040), (.032, .097, .1040), (0, .122, .1040), (-.026, .098, .1085), (.026, .098, .1085), (0, .118, .1085)).Turn((i * 40) + 20));
    m.Add(Onion(.070, Tint, 12).Lift(.200));
    m.Add(Keyhole(.038, .064, Walnut, Cream).Tip(14).Move(0, .010, .076), Ball(.0040, Gold, 5, 3).Move(.008, .036, .0960), Keyhole(.022, .036, GlowWindow, Cream).Tip(-26).Move(0, .136, .0970).Turn(90), Keyhole(.022, .036, GlowWindow, Cream).Tip(16).Move(0, .042, .0880).Turn(84));
    foreach (var s in _sides) m.Add(Tube(Curve(2, (0, .166, .080), (0, .172, .118), (0, .132, .124), (0, .122, .102)), [.0095], Clay.Shade, 6).Turn(s > 0 ? 138 : -48));
    return m.Add(Box(.052, .010, .026, Cream, 0).Move(0, 0, .092)).Standing().Scale(.90);
  }
}
