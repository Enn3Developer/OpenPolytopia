using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Units;

namespace ModelForge.Models.Special;

/// <summary>
/// Nobody. The armor went on fighting after the war was over, because whoever was in it had forgotten to tell it. What holds it together now is cold fire
/// in the color of the player, and birch pegs, because this is still a board game.
/// </summary>
public sealed class Vengir() : Edition("vengir") {
  // What is left ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>Open at the top: that's how far it burns.</summary>
  public override Mesh Head() {
    var h = Mesh.Of(Lathe(12, Iron, .008, (.112, .0), (.146, .045), (.150, .15), (.132, .206), (.112, .222, Iron.Shade), (.098, .200, Ink), (0, .180, Ink)));
    h.Add(Pin(Block(.158, .044, .030, Ink, .006), 0, 5, R + .004), Pin(Block(.028, .12, .028, Iron.Shade, .006), 0, -24, R + .010));
    foreach (var s in _sides) {
      h.Add(Slit(1).Scale(s, 1, 1).Outward().Turn(s * 17).Tip(-5).Move(On(s * 17, 5, R + .015)));
      h.Add(Horn(s), Lathe(10, Brass, .004, (.043, 0), (.043, .020)).Aim((s, .25, 0)).Move(s * .124, .163, 0));
    }
    return h.Add(Flame(.088, .190, 11, 6).Lift(.170));
  }

  private static Mesh Horn(int s, double k = 1) => Tube([.. Curve(4, (s * .125, .165, 0), (s * .200, .190, .0), (s * .235, .270, .010), (s * .205, .345, .030)).Select(p => p * k)], [.. ((double[])[.036, .036, .034, .032, .030, .027, .024, .021, .018, .014, .010, .006, .001]).Select(r => r * k)], Cream, 8);

  /// <summary>An eye without anybody behind it, for the left side of a face.</summary>
  private static Mesh Slit(double k) => Hull(Neon.Light, .002, (-.026 * k, -.012 * k, 0), (.024 * k, -.008 * k, 0), (-.022 * k, .004 * k, 0), (.026 * k, .018 * k, 0), (-.022 * k, -.008 * k, .010 * k), (.020 * k, .008 * k, .010 * k));

  private static Mesh Ember(double r, double h) => Hull(Neon, .002, (-r, 0, -r), (r, 0, -r), (-r, 0, r), (r, 0, r), (0, h, 0));

  /// <summary>A glove that remembers what it was holding, with fire where the arm would be and a peg through all of it.</summary>
  private static Mesh Glove(V3 at, V3 from, double k = 1) {
    var way = from - at;
    return Mesh.Of(Tube(at, from, .0095 * k, Birch, 7),
      Hull(Iron, .007 * k, (-.034 * k, -.034 * k, -.034 * k), (.034 * k, -.034 * k, -.034 * k), (-.034 * k, .034 * k, -.034 * k), (.034 * k, .034 * k, -.034 * k), (-.030 * k, -.030 * k, .034 * k), (.030 * k, -.030 * k, .034 * k), (-.030 * k, .030 * k, .034 * k), (.030 * k, .030 * k, .034 * k)).Move(at),
      Lathe(8, Iron, .004 * k, (.034 * k, 0), (.048 * k, .050 * k), (.040 * k, .052 * k)).Aim(way).Move(at + (way.Unit * (.020 * k))), Ember(.020 * k, .052 * k).Aim(way).Move(at + (way.Unit * (.066 * k))));
  }

  private static Mesh Boots(double k = 1) {
    var m = new Mesh();
    foreach (var s in _sides)
      m.Add(Hull(Iron, .008, (s * .028, 0, -.040), (s * .092, 0, -.040), (s * .026, 0, .090), (s * .096, 0, .090), (s * .034, .032, .070), (s * .088, .032, .070), (s * .034, .088, -.036), (s * .088, .088, -.036), (s * .034, .088, .024), (s * .088, .088, .024)), Lathe(8, Iron.Light, .004, (.036, 0), (.040, .016)).Move(s * .061, .080, -.006));
    return m.Scale(k);
  }

  /// <summary>Breastplate, shoulders and the skirt of plates, all of them where they were when somebody was still in them.</summary>
  private static Mesh Plates(Paint? skirt = null) {
    var m = Mesh.Of(Flame(.078, .30, 3, 6).Lift(.120), Peg(.013, .220, Birch, .002, 8).Lift(.040));
    foreach (var s in _sides) for (var i = 0; i < 3; i++) m.Add(Hull(i == 1 ? skirt ?? Tint : Iron, .007, (-.036, 0, -.006), (.036, 0, -.006), (-.036, 0, .010), (.036, 0, .010), (-.030, .076, -.012), (.030, .076, -.012), (-.030, .076, .004), (.030, .076, .004)).Tip(-6).Move(0, .168, .116).Turn(s * (30 + (i * 52))));
    m.Add(Chest());
    foreach (var s in _sides) m.Add(Dome(.064, Iron, 10, 3, .95).Roll(s * -58).Move(s * .118, .334, 0), Cone(.018, .058, Cream, 6).Roll(s * -58).Move(s * .168, .366, 0), Torus(.062, .009, Brass, 10, 5).Roll(s * -58).Move(s * .118, .334, 0));
    return m;
  }

  private static Mesh Chest() => Mesh.Of(
    Hull(Iron, .012, (-.082, .236, -.070), (.082, .236, -.070), (-.082, .236, .070), (.082, .236, .070), (-.118, .310, -.072), (.118, .310, -.072), (-.116, .310, .076), (.116, .310, .076), (-.086, .366, -.056), (.086, .366, -.056), (-.080, .362, .050), (.080, .362, .050), (0, .250, .098), (0, .330, .108)),
    Lathe(10, Iron.Shade, .004, (.066, .358), (.070, .374), (.058, .376)), Hull(Neon, .003, (0, .334, .110), (.022, .306, .106), (-.022, .306, .106), (0, .272, .102), (0, .306, .118)),
    // Between here and the helmet there's nothing, so there is a peg.
    Peg(.0155, .130, Birch, .003, 8).Lift(.350), Lathe(8, Birch.Shade, .003, (.024, .372), (.022, .384)));
  private static readonly V3 _peg = (0, .430, 0);

  /// <summary>What is left of a cape; it hangs down from the shoulders at the origin.</summary>
  private static Mesh Rags(double k = 1, Paint? cloth = null) => Plate([.. ((double X, double Y)[])[(-.086, .0), (.086, .0), (.150, -.210), (.118, -.262), (.096, -.216), (.062, -.290), (.024, -.226), (-.018, -.284), (-.052, -.220), (-.092, -.276), (-.116, -.214), (-.150, -.250)] is var cut ? cut.Select(p => (p.X * k, p.Y * k)) : []], .016, cloth ?? Tint, .005)
    .Tip(14).Wind(p => Math.Clamp(-.05 - (p.Y / k), 0, .3) * 3);

  /// <summary>Black iron with a vein of fire. Origin in the grip.</summary>
  private static Mesh Blade(double l = .34, double w = .036) => Mesh.Of(
    Plate([(-w * .72, .03), (w * .72, .03), (w, l * .30), (w * .66, l * .38), (w * .94, l * .70), (0, l), (-w * .94, l * .70), (-w * .66, l * .38), (-w, l * .30)], .024, Ink.Light, .009), Plate([(-w * .20, .05), (w * .20, .05), (w * .22, l * .68), (0, l * .86), (-w * .22, l * .68)], .029, Neon, .002),
    Block(w * 3.3, .024, .036, Brass, .007).Lift(.034), Peg(.0135, .062, Walnut, 0, 7).Lift(-.032), Ball(.019, Brass, 8, 5).Lift(-.040));

  private static Mesh Skull(double r) {
    var m = Mesh.Of(Ball(r, Cream, 12, 8).Scale(1, .94, 1.04), Hull(Cream, r * .10, (-r * .60, -r * .50, r * .20), (r * .60, -r * .50, r * .20), (-r * .46, -r * 1.12, r * .36), (r * .46, -r * 1.12, r * .36), (-r * .50, -r * .50, r * .86), (r * .50, -r * .50, r * .86), (-r * .38, -r * 1.12, r * .82), (r * .38, -r * 1.12, r * .82)));
    foreach (var s in _sides) m.Add(Ball(r * .27, Ink, 8, 6).Scale(1, 1.1, .5).Move(s * r * .40, -r * .06, r * .86), Ball(r * .12, Neon.Light, 6, 4).Move(s * r * .40, -r * .04, r * 1.00));
    m.Add(Hull(Ink, .001, (0, -r * .30, r * .92), (-r * .12, -r * .52, r * .94), (r * .12, -r * .52, r * .94), (0, -r * .44, r * 1.02)));
    for (var i = -1; i <= 1; i++) m.Add(Block(r * .05, r * .34, r * .06, Ink, 0).Move(i * r * .20, -r * .92, r * .85));
    return m;
  }

  // On foot, if one may say so -------------------------------------------------------------------------------------------------------------

  private static Mesh Face(double k) {
    // The shield has the only face of the family, and it isn't a nice one.
    var m = Mesh.Of(Lathe(12, Tint, .008, (.112, 0, Iron), (.114, .022, Iron), (.090, .027, Tint), (.03, .036)).Smooth(false).Tip(90), Plate([(-.040, -.026), (-.020, -.020), (0, -.030), (.020, -.020), (.040, -.026), (.020, -.040), (0, -.050), (-.020, -.040)], .012, Neon, .002).Move(0, 0, .030));
    foreach (var s in _sides) m.Add(Plate([(s * .044, .010), (s * .014, .004), (s * .010, .024), (s * .040, .034)], .012, Neon, .002).Move(0, .010, .030));
    return m.Scale(k);
  }

  private static Mesh Warrior() {
    V3 right = (-.200, .232, .104), left = (.176, .232, .118);
    return Mesh.Of(Stand(), Boots().Lift(.042), Plates(), Rags().Move(0, .352, -.082), Glove(right, (-.132, .316, .010)), Glove(left, (.132, .316, .010)), Blade().Tip(-4).Roll(13).Move(right), Face(1).Turn(16).Move(left + new V3(.020, .004, .044)));
  }

  private static Mesh Archer() {
    V3 right = (-.166, .226, .118), left = (.200, .275, .125);
    var m = Mesh.Of(Stand(), Boots().Lift(.042), Plates(), Glove(right, (-.128, .316, .010)), Glove(left, (.130, .318, .010)), Bow(.48, Ink.Light, Neon.Light).Turn(72).Move(left + new V3(-.010, 0, -.007)));
    foreach (var s in _sides) m.Add(Cone(.013, .044, Cream, 6).Aim((.3, s * 1.0, -.5)).Move(left + new V3(-.048, s * .226, -.020)));
    // It never runs out of arrows. That's what worries people.
    m.Add(Mesh.Of(Peg(.0075, .24, Birch, 0, 6), Ember(.017, .070).Lift(.236), Plate(Petal(.036, .056), .008, Ink.Light, .002).Lift(-.020), Plate(Petal(.036, .056), .008, Tint, .002).Turn(90).Lift(-.020)).Tip(62).Turn(-18).Move(right + new V3(0, -.004, -.046)));
    m.Add(Mesh.Of(Lathe(8, Iron, .006, (.036, 0), (.046, .160), (.050, .176, Iron.Light), (.042, .178, Ink), (0, .150, Ink)).Smooth(false), Flame(.036, .100, 5, 4).Lift(.150)).Roll(-22).Tip(-10).Move(-.024, .200, -.128));
    return m.Add(Rags(.80).Move(.010, .350, -.078));
  }

  private static Mesh Portcullis() {
    // They took the castle's gate along when they left. The castle has never been the same.
    var m = Mesh.Of(Block(.262, .046, .034, Iron, .008).Move(0, .186, 0), Block(.250, .030, .028, Iron.Shade, .006).Move(0, .058, 0), Block(.250, .030, .028, Iron.Shade, .006).Move(0, -.076, 0));
    for (var i = 0; i < 4; i++) {
      var x = -.102 + (i * .068);
      m.Add(Block(.028, .370, .026, Iron, .006).Move(x, .006, .004), Pyramid(.030, .052, .028, Steel, .003).Tip(180).Move(x, -.176, .004), Lathe(6, Brass, 0, (.010, 0), (.007, .007)).Tip(90).Move(x, .058, .015), Lathe(6, Brass, 0, (.010, 0), (.007, .007)).Tip(90).Move(x, -.076, .015));
    }
    for (var i = 0; i < 3; i++) m.Add(Flame(.034, .230 - (Math.Abs(i - 1) * -.030), 40 + i, 4).Scale(1, 1, .40).Move(-.068 + (i * .068), -.160, -.020));
    return m.Add(Plate([(-.050, .060), (.050, .060), (.050, 0), (0, -.050), (-.050, 0)], .022, Brass, .006).Move(0, .176, .022), Plate([(-.038, .050), (.038, .050), (.038, .004), (0, -.034), (-.038, .004)], .028, Tint, .004).Move(0, .176, .022));
  }

  private static Mesh Defender() {
    V3 right = (-.206, .238, .084), left = (.130, .240, .126);
    return Mesh.Of(Stand(), Boots().Lift(.042), Plates(), Glove(right, (-.132, .316, .004)), Glove(left, (.128, .316, .010)), Rags(.90).Move(0, .352, -.080),
      Mesh.Of(Peg(.0125, .62, Ink.Light, 0, 7).Lift(-.28), Plate([(-.012, 0), (.012, 0), (.040, .040), (.016, .060), (0, .150), (-.016, .060), (-.040, .040)], .022, Ink.Light, .007).Lift(.335), Ember(.012, .080).Lift(.350), Peg(.019, .03, Brass, .004, 8).Lift(.312)).Tip(-3).Roll(4).Move(right),
      Portcullis().Turn(12).Tip(-5).Move(.076, .236, .196));
  }

  private static Mesh Swordsman() {
    V3 right = (-.186, .240, .130), left = (.166, .206, .110);
    var m = Mesh.Of(Stand(), Boots(1.06).Lift(.042), Plates(), Glove(right, (-.136, .316, .012), 1.08), Glove(left, (.136, .312, .010), 1.08), Rags(1.16, Tint.Shade).Move(0, .362, -.090));
    foreach (var s in _sides) {
      // Two more helmets, one for each shoulder. They say that they were friends.
      m.Add(Mesh.Of(Lathe(9, Iron, .006, (.060, -.030), (.074, .006), (.066, .044), (.036, .066), (0, .070)).Smooth(false), Block(.082, .022, .020, Ink, .003).Move(0, .010, .066), Slit(.62).Move(.016, .008, .076), Slit(.62).Scale(-1, 1, 1).Outward().Move(-.016, .008, .076)).Roll(s * -24).Move(s * .134, .344, .004), Cone(.020, .066, Cream, 6).Roll(s * -46).Move(s * .172, .394, -.004));
    }
    m.Add(Tube([(-.080, .372, .056), (0, .352, .104), (.080, .372, .056)], [.013], Brass, 6));
    // The sword is as tall as they were.
    return m.Add(Blade(.560, .046).Tip(-6).Roll(16).Move(right));
  }

  private static Mesh MindBender() {
    // A robe, a crown, and an opinion.
    var m = Mesh.Of(Stand(), Lathe(12, Tint, .007, (.150, .044, Ink), (.154, .070, Tint), (.114, .200), (.102, .290), (.098, .340), (.110, .372, Brass), (.108, .384, Ink), (.060, .378, Ink), (0, .330, Ink)).Smooth(false).Front(Ink, 20, .07, .34));
    for (var i = 0; i < 9; i++) m.Add(Plate(Petal(.060, .092 - (i % 2 * .020), .4), .014, i % 2 == 0 ? Tint : Tint.Shade, .004).Tip(196).Move(0, .400, .094).Turn(i * 40).Wind(p => Math.Clamp((.38 - p.Y) * 5, 0, 1)));
    m.Add(Peg(.0150, .150, Birch, .003, 8).Lift(.345), Flame(.082, .200, 17, 7).Lift(.400));
    foreach (var s in _sides) m.Add(Slit(1.25).Scale(s, 1, 1).Outward().Turn(s * 16).Move(s * .036, .476, .088));
    // The crown stays up out of pure habit, and because of the peg.
    m.Add(Peg(.0095, .130, Birch, 0, 7).Lift(.480), Lathe(10, Gold, .004, (.088, .572), (.094, .578), (.098, .606), (.090, .610, Gold.Shade), (.084, .580)).Open().Smooth(false), Block(.176, .010, .014, Gold.Shade, 0).Lift(.592), Block(.014, .010, .176, Gold.Shade, 0).Lift(.592));
    for (var i = 0; i < 5; i++) m.Add(Mesh.Of(Hull(Gold, .003, (-.022, 0, -.005), (.022, 0, -.005), (-.022, 0, .005), (.022, 0, .005), (0, .060, 0)), Ball(.011, i == 0 ? Neon.Light : Gold.Light, 7, 5).Lift(.062)).Move(0, .604, .093).Turn(i * 72));
    V3 right = (-.200, .262, .092), left = (.184, .276, .108);
    foreach (var (at, from) in ((V3, V3)[])[(right, (-.090, .330, .004)), (left, (.090, .330, .004))]) m.Add(Tube([from, V3.Lerp(from, at, .45) + new V3(0, .006, 0), V3.Lerp(from, at, .74)], [.034, .040, .054], Tint.Shade, 8), Glove(at, V3.Lerp(from, at, .5), .92));
    // A lantern without oil, and nobody has ever seen anybody light it.
    m.Add(Mesh.Of(Peg(.0145, .54, Ink.Light, .003, 7).Lift(-.216), Tube(Curve(3, (0, .318, 0), (0, .392, .016), (0, .400, .074)), [.0125, .012, .0115, .011, .0105, .010, .009], Ink.Light, 6), Torus(.012, .0045, Brass, 8, 5).Tip(90).Move(0, .386, .078),
      Lathe(6, Iron, .003, (.040, .262), (.044, .272), (.012, .276)).Smooth(false).Move(0, 0, .078), Pyramid(.082, .036, .082, Iron, .004, .012).Move(0, .346, .078), Ember(.022, .062).Move(0, .274, .078)).Turn(-26).Move(right));
    for (var i = 0; i < 4; i++) m.Add(Peg(.0048, .076, Iron, 0, 4).Move((i < 2 ? -1 : 1) * .028, .272, .078 + ((i % 2 == 0 ? -1 : 1) * .028)).Turn(-26).Move(right));
    // A book that reads itself.
    var book = Mesh.Of(Block(.020, .110, .024, Ink.Light, .004), Peg(.008, .060, Birch, 0, 6).Lift(-.098));
    foreach (var s in _sides) book.Add(Hull(Tint.Shade, .004, (s * .004, -.056, -.010), (s * .092, -.056, .020), (s * .004, .056, -.010), (s * .092, .056, .020), (s * .004, -.056, .000), (s * .092, -.056, .030), (s * .004, .056, .000), (s * .092, .056, .030)), Hull(Cream, .003, (s * .006, -.048, .000), (s * .084, -.048, .026), (s * .006, .048, .000), (s * .084, .048, .026), (s * .010, -.048, .020), (s * .082, -.048, .038), (s * .010, .048, .020), (s * .082, .048, .038)));
    foreach (var s in _sides) for (var i = 0; i < 3; i++) book.Add(Block(.046 - (i % 2 * .012), .007, .004, Neon, 0).Turn(s * -16).Move(s * .046, .026 - (i * .024), .0335));
    return m.Add(book.Tip(-38).Turn(20).Move(left + new V3(.010, .112, .016)));
  }

  /// <summary>A hood with a draft in it.</summary>
  private static Mesh Hood(Paint cloth) {
    var m = Mesh.Of(Ball(.140, cloth, 14, 9).Scale(1, 1.02, 1).Move(0, .500, -.010), Tube(Curve(3, (0, .555, -.050), (0, .610, -.120), (0, .585, -.200)), [.108, .090, .072, .054, .036, .018, .001], cloth, 10),
      Ball(.106, Ink.Shade, 14, 8).Scale(1, 1.08, .62).Tip(-14).Move(0, .496, .072), Torus(.108, .021, cloth.Light, 16, 6).Scale(1, 1, 1.10).Tip(76).Move(0, .502, .078));
    foreach (var s in _sides) m.Add(Hull(Neon.Light, .002, (s * .018, .492, .126), (s * .056, .500, .122), (s * .022, .512, .128), (s * .060, .530, .116), (s * .052, .572, .112), (s * .036, .506, .146)));
    return m;
  }

  private static Mesh Shreds(Paint cloth, double r, double y, double h, int count, int seed) {
    var (m, dice) = (new Mesh(), new Dice(seed));
    for (var i = 0; i < count; i++) m.Add(Plate(Petal(r * 6.6 / count, h * dice.Range(.70, 1.05), .35), .014, i % 2 == 0 ? cloth : cloth.Shade, .004).Tip(188).Move(0, y, r).Turn(i * 360.0 / count).Wind(p => Math.Clamp((y - p.Y) / h, 0, 1)));
    return m;
  }

  private static Mesh Cloak() {
    // There is something in there. There isn't, but nobody has ever checked twice.
    var m = Mesh.Of(Stand(), Peg(.014, .180, Birch, .003, 8).Lift(.040), Lathe(8, Birch.Shade, .003, (.028, .040), (.024, .054)));
    m.Add(Lathe(12, Basalt, .007, (.136, .150, Tint), (.134, .172, Basalt), (.112, .270), (.092, .346), (.05, .392)).Smooth(false).Front(Tint, 20, .16, .36), Shreds(Basalt, .130, .168, .110, 11, 61), Ember(.050, .090).Lift(.110), Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374), Hood(Basalt));
    V3 right = (-.186, .235, .122), left = (.186, .235, .122);
    return m.Add(Glove(right, (-.100, .300, .02), .86), Glove(left, (.100, .300, .02), .86), Blade(.19, .020).Roll(180).Tip(24).Move(right), Blade(.19, .020).Tip(18).Roll(-14).Move(left));
  }

  private static Mesh Dagger_() {
    // They have left everything at home that isn't needed for this.
    var m = Mesh.Of(Stand(), Peg(.014, .330, Birch, .003, 8).Tip(5).Lift(.040), Lathe(8, Birch.Shade, .003, (.028, .040), (.024, .054)));
    m.Add(Mesh.Of(Lathe(12, Ink.Light, .006, (.112, .280, Tint), (.116, .298, Ink.Light), (.092, .356), (.05, .392)).Smooth(false), Shreds(Ink.Light, .108, .296, .084, 9, 71), Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374), Hood(Tint), Ember(.046, .100).Tip(180).Lift(.290)).Tip(7).Move(0, -.010, .010));
    V3 right = (-.176, .286, .110), left = (.170, .206, .142);
    return m.Add(Glove(right, (-.070, .300, .046), .92), Glove(left, (.070, .296, .046), .92), Blade(.20, .021).Tip(38).Roll(18).Move(right), Blade(.20, .021).Tip(52).Roll(-20).Move(left));
  }

  private static Mesh Giant() {
    // They poured it for a king who wanted to look taller. He did.
    var m = Mesh.Of(Stand(.295), Boots(1.62).Lift(.042), Peg(.024, .300, Birch, .004, 8).Lift(.040), Flame(.140, .460, 23, 8).Lift(.150));
    foreach (var s in _sides) for (var i = 0; i < 3; i++) m.Add(Hull(i == 1 ? Tint : Iron, .010, (-.066, 0, -.008), (.066, 0, -.008), (-.066, 0, .016), (.066, 0, .016), (-.054, .124, -.018), (.054, .124, -.018), (-.054, .124, .006), (.054, .124, .006)).Tip(-7).Move(0, .206, .188).Turn(s * (30 + (i * 54))));
    m.Add(Hull(Iron, .018, (-.138, .312, -.120), (.138, .312, -.120), (-.138, .312, .110), (.138, .312, .110), (-.196, .430, -.120), (.196, .430, -.120), (-.192, .430, .124), (.192, .430, .124), (-.144, .540, -.090), (.144, .540, -.090), (-.134, .534, .084), (.134, .534, .084), (0, .330, .150), (0, .470, .166)));
    // A stove with a door. One can hear it from afar.
    m.Add(Lathe(10, Ink, .004, (.066, 0), (.066, .020)).Smooth(false).Tip(90).Move(0, .424, .150), Lathe(10, Brass, .005, (.078, 0), (.078, .012), (.066, .018)).Smooth(false).Tip(90).Move(0, .424, .148), Hull(Neon, .003, (-.044, .384, .166), (.044, .384, .166), (-.050, .420, .166), (.050, .420, .166), (-.022, .462, .166), (.026, .474, .166), (0, .400, .182)));
    for (var i = -1; i <= 1; i++) m.Add(Block(.011, .130, .012, Iron.Shade, .003).Move(i * .034, .424, .182));
    // Cracks, from the time when that still worked.
    m.Add(Tube([(.090, .522, .098), (.112, .486, .122), (.100, .456, .132), (.128, .420, .128)], [.003, .006, .006, .002], Neon, 5), Tube([(-.100, .350, .118), (-.126, .386, .124), (-.116, .420, .130)], [.002, .006, .003], Neon, 5));
    m.Add(Lathe(10, Iron.Shade, .006, (.104, .530), (.110, .552), (.090, .556)), Peg(.024, .150, Birch, .004, 8).Lift(.500), Lathe(8, Birch.Shade, .004, (.038, .556), (.034, .570)), Rags(1.50).Move(0, .530, -.126));
    m.Add(Dome(.112, Iron, 10, 4, .95).Roll(54).Move(-.198, .486, 0), Torus(.108, .014, Brass, 12, 5).Roll(54).Move(-.198, .486, 0));
    foreach (var (a, h) in ((double, double)[])[(30, .10), (62, .12), (88, .09)]) m.Add(Cone(.026, h, Cream, 6).Lift(.098).Roll(a).Move(-.198, .486, 0));
    V3 right = (-.306, .330, .128), shoulder = (-.236, .456, .014);
    m.Add(Glove(right, shoulder, 1.72));
    // One arm is still somewhere in Imperius. The fire has got used to it.
    m.Add(Lathe(9, Iron, .006, (.076, 0), (.086, .036), (.070, .042, Ink)).Smooth(false).Aim((.8, -.55, .2)).Move(.186, .478, .008), Peg(.012, .230, Birch, .002, 7).Aim((.5, -.80, .34)).Move(.198, .470, .010));
    foreach (var (at, r, h, seed) in ((V3, double, double, int)[])[((.250, .388, .044), .052, .170, 81), ((.292, .320, .084), .044, .140, 82), ((.318, .250, .118), .046, .110, 83)]) m.Add(Flame(r, h, seed, 5).Move(at + new V3(0, -.030, 0)));
    // The bell of the last town that rang for help.
    V3 hang = (-.408, .598, .180);
    var chain = new Mesh();
    for (var i = 0; i < 5; i++) chain.Add(Torus(.022, .0075, Iron.Light, 9, 5).Scale(1, 1, 1.35).Roll(i % 2 * 90).Tip(90).Move(0, .040 + (i * .044), 0));
    m.Add(Lathe(8, Ink.Light, .004, (.020, -.080), (.020, .040)).Aim(hang - right).Move(right), chain.Aim(hang - right).Move(right));
    var bell = Mesh.Of(Lathe(14, Brass, .006, (.098, -.170), (.108, -.166), (.092, -.128), (.070, -.070), (.058, -.026), (.030, 0), (0, .006)), Lathe(14, Ink, 0, (0, -.150), (.092, -.150), (.092, -.169)), Ball(.028, Iron, 8, 6).Move(0, -.176, 0), Torus(.098, .009, Tint, 14, 5).Lift(-.142), Torus(.016, .007, Brass, 9, 5).Tip(90).Lift(.012));
    return m.Add(bell.Aim(right - hang).Scale(1).Move(hang + ((hang - right).Unit * .010)));
  }

  // On something else that isn't there -----------------------------------------------------------------------------------------------------

  /// <summary>The armor of a horse. The horse has gone to a better place, and its shoes have stayed to finish the ride.</summary>
  private static Mesh Horse_(bool heavy) {
    var m = new Mesh();
    m.Add(Hull(Neon.Shade, .003, (-.044, .176, -.130), (.044, .176, -.130), (-.044, .244, -.130), (.044, .244, -.130), (-.044, .176, .110), (.044, .176, .110), (-.044, .244, .110), (.044, .244, .110)));
    // Chest, flanks and rump, with a gap in between where one can see that nobody's home.
    m.Add(Hull(Iron, .010, (-.066, .150, .076), (.066, .150, .076), (-.072, .252, .066), (.072, .252, .066), (-.034, .284, .070), (.034, .284, .070), (-.050, .158, .148), (.050, .158, .148), (-.052, .246, .146), (.052, .246, .146), (0, .200, .172)), Hull(Iron, .010, (-.066, .162, -.166), (.066, .162, -.166), (-.072, .250, -.160), (.072, .250, -.160), (-.034, .282, -.130), (.034, .282, -.130), (-.074, .160, -.076), (.074, .160, -.076), (-.074, .254, -.072), (.074, .254, -.072), (-.036, .286, -.076), (.036, .286, -.076)));
    foreach (var s in _sides) {
      m.Add(Hull(Iron.Shade, .007, (s * .050, .158, -.054), (s * .078, .158, -.054), (s * .050, .158, .056), (s * .078, .158, .056), (s * .052, .236, -.050), (s * .074, .236, -.050), (s * .052, .236, .052), (s * .074, .236, .052)));
      foreach (var z in (double[])[-.120, .106]) m.Add(Tube((s * .044, .064, z), (s * .046, .180, z), .0105, Birch, 7), Hull(Iron, .006, (s * .022, .042, z - .026), (s * .068, .042, z - .026), (s * .020, .042, z + .036), (s * .070, .042, z + .036), (s * .030, .088, z - .016), (s * .060, .088, z - .016), (s * .030, .088, z + .016), (s * .060, .088, z + .016)), Ember(.016, .054).Move(s * .045, .088, z));
    }
    // Neck: a few plates on a peg. The mane is what one thinks it is.
    m.Add(Tube([(0, .240, .100), (0, .345, .130), (0, .390, .170)], [.014], Birch, 7));
    foreach (var (y, z, w, tip) in ((double, double, double, double)[])[(.286, .108, .050, 20), (.326, .118, .044, 22), (.364, .132, .038, 28)]) m.Add(Hull(Iron, .006, (-w, -.018, -.040), (w, -.018, -.040), (-w * .92, -.018, .038), (w * .92, -.018, .038), (-w * .8, .016, -.032), (w * .8, .016, -.032), (-w * .76, .016, .032), (w * .76, .016, .032)).Tip(tip).Move(0, y, z));
    for (var i = 0; i < 4; i++) m.Add(Flame(.030, .130 - (i * .008), 90 + i, 4).Tip(-46).Move(0, .292 + (i * .040), .064 + (i * .018)));
    m.Add(Flame(.040, .190, 97, 5).Tip(-118).Move(0, .254, -.156));
    // The mask knows the way.
    m.Add(Hull(heavy ? Ink.Light : Iron, .008, (-.036, .440, .130), (.036, .440, .130), (-.040, .372, .150), (.040, .372, .150), (-.030, .330, .272), (.030, .330, .272), (-.026, .296, .262), (.026, .296, .262), (-.036, .420, .184), (.036, .420, .184), (0, .432, .196)), Cone(.013, heavy ? .096 : .070, Cream, 6).Tip(32).Move(0, .430, .186), Block(.012, .100, .012, Brass, .003).Tip(56).Move(0, .386, .234));
    foreach (var s in _sides) m.Add(Hull(Ink, .002, (s * .030, .398, .186), (s * .032, .374, .204), (s * .042, .396, .174), (s * .042, .376, .188), (s * .040, .390, .196)), Ball(.0075, Neon.Light, 6, 4).Move(s * .0410, .386, .190), Hull(Iron, .004, (s * .014, .434, .130), (s * .036, .430, .130), (s * .026, .432, .150), (s * .032, .484, .124)));
    return m;
  }

  private static Mesh Seat(V3 at) {
    // From the knees up it's the same suit; whoever sat here took his legs along.
    var m = Mesh.Of(Chest().Move(0, -.236, 0).Scale(.86));
    foreach (var s in _sides) m.Add(Dome(.054, Iron, 10, 3, .95).Roll(s * -58).Move(s * .100, .084, 0), Torus(.052, .008, Brass, 10, 5).Roll(s * -58).Move(s * .100, .084, 0), Hull(Iron, .007, (s * .062, -.024, -.034), (s * .062, -.024, .050), (s * .106, -.050, -.026), (s * .106, -.050, .044), (s * .060, .010, -.030), (s * .062, .010, .044), (s * .110, -.010, -.020), (s * .110, -.010, .038)),
      Hull(Iron, .007, (s * .084, -.168, -.020), (s * .122, -.168, -.020), (s * .084, -.168, .062), (s * .122, -.168, .062), (s * .088, -.098, -.018), (s * .118, -.098, -.018), (s * .088, -.098, .020), (s * .118, -.098, .020)), Tube((s * .096, -.040, .010), (s * .102, -.110, .004), .0085, Birch, 6), Ember(.014, .044).Move(s * .102, -.098, .004));
    return m.Move(at);
  }

  private static Mesh Rider() {
    V3 right = (-.176, .408, .062), left = (.098, .392, .078), at = (0, .332, -.036);
    return Mesh.Of(LongStand(.200, .285), Horse_(false), Hull(Tint, .009, (-.088, .186, -.090), (.088, .186, -.090), (-.088, .186, .042), (.088, .186, .042), (-.050, .300, -.090), (.050, .300, -.090), (-.050, .300, .042), (.050, .300, .042)), Seat(at), Rags(.70).Move(0, .438, -.104),
      Glove(right, (-.104, .418, -.030), .86), Glove(left, (.104, .418, -.030), .86), Mesh.Of(Peg(.0125, .56, Ink.Light, 0, 7).Lift(-.29), Plate([(-.012, 0), (.012, 0), (.040, .040), (.016, .060), (0, .150), (-.016, .060), (-.040, .040)], .022, Ink.Light, .007).Lift(.268), Ember(.012, .080).Lift(.284), Peg(.019, .03, Brass, .004, 8).Lift(.246)).Tip(13).Roll(6).Move(right),
      Tube(Curve(3, left, (.060, .340, .150), (.030, .314, .236)), [.0050], Ink.Light, 4));
  }

  private static Mesh Knight() {
    V3 right = (-.166, .410, .066), left = (.128, .402, .054), at = (0, .336, -.046);
    var m = Mesh.Of(LongStand(.205, .300), Horse_(true));
    // The caparison has been through a lot, mostly through other people.
    m.Add(Hull(Tint, .010, (-.092, .176, -.182), (.092, .176, -.182), (-.092, .176, .122), (.092, .176, .122), (-.078, .270, -.170), (.078, .270, -.170), (-.078, .270, .100), (.078, .270, .100), (-.046, .304, -.140), (.046, .304, -.140), (-.046, .304, .084), (.046, .304, .084)));
    foreach (var s in _sides) for (var i = 0; i < 5; i++) m.Add(Plate(Petal(.070, .124 - (i % 2 * .030), .35), .014, i % 2 == 0 ? Tint : Tint.Shade, .003).Tip(184).Turn(s * 90).Move(s * .092, .186, -.150 + (i * .062)).Wind(p => Math.Clamp((.18 - p.Y) * 6, 0, 1)));
    foreach (var x in (double[])[-.054, 0, .054]) m.Add(Plate(Petal(.060, .120, .35), .014, x == 0 ? Tint.Shade : Tint, .004).Tip(176).Move(x, .186, -.184));
    m.Add(Seat(at), Rags(.76, Tint.Shade).Move(0, .444, -.116), Glove(right, (-.104, .422, -.040), .88), Glove(left, (.104, .422, -.040), .88));
    m.Add(Mesh.Of(Lathe(8, Ink.Light, .004, (.014, -.24, Ink.Light), (.016, -.05, Tint), (.036, -.01, Tint), (.021, .05, Ink.Light), (.018, .20, Tint), (.016, .34, Ink.Light), (.012, .50, Neon.Light), (0, .62)), Plate([(0, 0), (.120, .006), (.080, .030), (.130, .052), (.086, .066), (.112, .090), (0, .085)], .014, Tint, .004).Turn(180).Move(-.012, .36, 0).Wind(p => Math.Clamp((-p.X - .02) * 7, 0, .9))).Tip(24).Roll(5).Move(right));
    return m.Add(Face(.86).Turn(38).Move(left + new V3(.034, .004, .030)));
  }

  private static Mesh Catapult() {
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Block(.036, .046, .47, Ink.Light, .009).Move(s * .105, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Lathe(12, Ink.Light, .005, (.082, -.017, Iron), (.082, .017, Ink.Light), (.062, .017, Basalt), (.060, .012), (.022, .014, Brass), (.018, .026)).Smooth(false).Roll(s * -90).Move(s * .126, .082, z), Block(.012, .120, .016, Iron, .002).Move(s * .140, .082, z), Block(.012, .016, .120, Iron, .002).Move(s * .140, .082, z), Cone(.012, .034, Cream, 5).Roll(s * -90).Move(s * .150, .082, z));
      m.Add(Tube((s * .100, .130, .125), (s * .090, .400, .010), .018, Ink.Light, 6), Tube((s * .100, .130, -.095), (s * .090, .400, .010), .018, Ink.Light, 6), Cone(.018, .070, Cream, 6).Roll(s * -30).Move(s * .092, .404, .010));
      m.Add(Rags(.42).Turn(s * 90).Move(s * .118, .296, .012));
    }
    foreach (var z in (double[])[-.195, .195]) m.Add(Block(.25, .040, .040, Basalt, .008).Move(0, .118, z));
    for (var i = -1; i <= 1; i++) m.Add(Cone(.015, .056, Iron, 5).Tip(90).Move(i * .074, .118, .212));
    m.Add(Peg(.017, .220, Iron, .004, 8).Lift(-.110).Roll(90).Move(0, .390, .010));
    // The weight at the short end is a cage. What's in there would like to come down.
    V3 low = (0, .300, .105), high = (0, .560, -.170);
    m.Add(Tube(low, high, .022, Basalt, 7, .017), Tube((0, .296, .110), (0, .262, .118), .008, Iron, 5));
    m.Add(Box(.104, .014, .092, Iron, .003).Move(0, .130, .118), Pyramid(.110, .030, .098, Iron, .004, .02).Move(0, .236, .118), Ember(.034, .096).Move(0, .144, .118));
    for (var i = 0; i < 8; i++) { var (sin, cos) = Math.SinCos(i * Math.Tau / 8); m.Add(Peg(.0052, .100, Iron, 0, 4).Move(Math.Clamp(sin * .068, -.044, .044), .140, .118 + Math.Clamp(cos * .060, -.038, .038))); }
    // Cooked for the enemy, with love.
    m.Add(Lathe(10, Iron, .006, (.036, 0), (.068, .030), (.074, .052, Iron.Shade), (.056, .050), (.040, .030)).Tip(-34).Move(0, .556, -.178), Skull(.052).Tip(-14).Move(0, .642, -.206), Flame(.046, .084, 33, 6).Move(0, .674, -.220));
    return m.Add(Tube((0, .520, -.130), (0, .140, -.185), .005, Iron.Light, 4));
  }

  // Afloat, against all advice -------------------------------------------------------------------------------------------------------------

  private static Mesh Coffin(Paint wood, Paint edge) => Mesh.Of(Plate([(-.050, -.250), (.050, -.250), (.094, .090), (.052, .240), (-.052, .240), (-.094, .090)], .044, wood, .010), Plate([(-.036, -.228), (.036, -.228), (.076, .086), (.040, .220), (-.040, .220), (-.076, .086)], .054, edge, .005));

  /// <summary>Upper part of a suit that has something to hold on to.</summary>
  private static Mesh Crew(double k) {
    var m = Mesh.Of(Flame(.060, .20, 9, 5).Lift(-.010), Peg(.013, .240, Birch, .002, 8), Chest().Move(0, -.130, 0));
    foreach (var s in _sides) m.Add(Dome(.064, Iron, 10, 3, .95).Roll(s * -58).Move(s * .118, .204, 0), Glove((s * .150, .100, .108), (s * .124, .190, .010)));
    return m.Scale(k);
  }

  private static Mesh Raft() {
    var m = new Mesh();
    // Two lids. Nobody has asked where the rest is.
    foreach (var s in _sides) m.Add(Coffin(Ink.Light, Basalt).Tip(90).Turn(s > 0 ? 0 : 180).Move(s * .098, .016, 0));
    foreach (var z in (double[])[-.130, .130]) m.Add(Block(.390, .024, .038, Walnut, .007).Move(0, .052, z));
    m.Add(Mast(.54).Repaint((_, _, p) => p.Ramp == Walnut.Ramp ? Ink.Light with { Step = p.Step } : p).Move(0, .050, -.130), Yard(.34).Move(0, .550, -.120));
    m.Add(Sail(.30, .230, .055, Tint, (u, _) => Math.Abs(u) < .22, Ink.Light).Move(0, .316, -.112), Shreds2(.300, .322, -.104, 6, Tint, 51));
    m.Add(Crew(.80).Move(0, .064, .070));
    return m.Add(Mesh.Of(Peg(.011, .40, Birch, 0, 6), Plate([(-.040, 0), (.040, 0), (.044, -.060), (.020, -.110), (0, -.122), (-.020, -.110), (-.044, -.060)], .014, Iron, .005)).Roll(-34).Tip(8).Move(-.250, .060, .170), Plate([(0, 0), (.110, .006), (.070, .026), (.120, .046), (0, .070)], .014, Tint, .004).Move(.006, .580, -.130).Wind(p => p.X * 8));
  }

  /// <summary>The lower edge of a sail that has seen worse.</summary>
  private static Mesh Shreds2(double w, double y, double z, int count, Paint cloth, int seed) {
    var (m, dice) = (new Mesh(), new Dice(seed));
    for (var i = 0; i < count; i++) m.Add(Plate(Petal(w / count * 1.12, dice.Range(.050, .110), .3), .014, cloth, .003).Tip(176).Move((-w / 2) + ((i + .5) * w / count), y, z + (.050 * (1 - Math.Pow(((i + .5) / count * 2) - 1, 2)))).Wind(p => Math.Clamp((y - p.Y) * 6, 0, .6)));
    return m;
  }

  private static Mesh Scout() {
    // A ship on a diet.
    var m = Mesh.Of(Tube(Curve(4, (0, .240, .330), (0, .060, .270), (0, -.040, .120), (0, -.046, -.140), (0, .040, -.280), (0, .200, -.320)), [.018, .021, .023, .024, .024, .024, .024, .024, .024, .024, .024, .024, .024, .024, .024, .024, .023, .022, .021, .019, .016], Cream, 7));
    for (var i = 0; i < 7; i++) {
      double z = -.220 + (i * .072), w = .118 * Math.Sqrt(Math.Max(.1, 1 - Math.Pow((z - .000) / .300, 2)));
      foreach (var s in _sides) m.Add(Tube(Curve(3, (0, -.034 + (Math.Abs(z) * .16), z), (s * w * .80, -.010 + (Math.Abs(z) * .12), z), (s * w * 1.04, .070, z), (s * w * .86, .130, z)), [.014, .014, .0135, .013, .012, .011, .010, .009, .007, .004], Cream, 6));
    }
    foreach (var s in _sides) m.Add(Tube(Curve(4, (s * .010, .150, .285), (s * .098, .104, .130), (s * .116, .100, -.040), (s * .092, .112, -.200), (s * .012, .140, -.300)), [.010], Tint, 6));
    m.Add(Block(.120, .012, .330, Ink.Light, .003).Move(0, .046, -.010), Flame(.052, .120, 63, 6).Move(0, .040, .180), Flame(.044, .100, 64, 6).Move(0, .040, -.200));
    m.Add(Skull(.044).Tip(-8).Move(0, .262, .346), Mast(.58).Repaint((_, _, p) => p.Ramp == Walnut.Ramp ? Ink.Light with { Step = p.Step } : p).Move(0, .04, -.070));
    m.Add(Plate([(.020, .010), (.080, -.030), (.110, .020), (.160, -.016), (.210, .040), (.262, .020), (.300, .070), (.190, .235), (.020, .470)], .018, Tint, .005).Turn(62).Move(0, .160, -.070).Wind(p => .22), Tube((0, .172, -.070), (.150, .215, -.345), .009, Ink.Light, 6), Plate([(0, 0), (.130, .006), (.090, .026), (.150, .046), (0, .070)], .014, Tint, .004).Turn(35).Move(0, .640, -.070).Wind(p => .5));
    return m.Add(Crew(.68).Move(0, .056, .066));
  }

  private static Mesh Oars(int pairs, double from, double step, double wide) {
    var m = new Mesh();
    // Nobody rows them, and they are never out of step.
    for (var i = 0; i < pairs; i++) foreach (var s in _sides) m.Add(Tube((s * wide, .078, from + (i * step)), (s * (wide + .145), -.028, from - .038 + (i * step)), .0075, Ink.Light, 5), Block(.056, .010, .034, Ink.Light, .003).Roll(s * -36).Move(s * (wide + .161), -.036, from - .042 + (i * step)), Ball(.011, Neon.Light, 6, 4).Move(s * (wide + .010), .086, from + (i * step)));
    return m;
  }

  private static Mesh Rammer() {
    var m = Boat(.66, .140, .110, Ink.Light, Tint, .13, .13);
    // It used to say things. Now it only opens doors.
    m.Add(Skull(.082).Repaint((_, _, p) => p.Ramp == Cream.Ramp ? Iron with { Step = p.Step } : p).Tip(10).Move(0, .072, .350));
    foreach (var s in _sides) {
      m.Add(Horn(s, .46).Turn(s * 20).Tip(60).Move(s * .010, .060, .260));
      for (var i = 0; i < 4; i++) m.Add(Lathe(8, i % 2 == 0 ? Tint : Iron, .005, (.041, 0), (.036, .016)).Smooth(false).Roll(s * -90).Move(s * (.139 - (.030 * Math.Pow(((-.205 + (i * .098)) + .02) / .3, 2))), .118, -.205 + (i * .098)));
    }
    m.Add(Oars(3, -.156, .098, .118), Mast(.58, .018).Repaint((_, _, p) => p.Ramp == Walnut.Ramp ? Ink.Light with { Step = p.Step } : p).Move(0, .09, -.090), Yard(.40).Move(0, .600, -.076), Sail(.38, .270, .080, Tint, (u, _) => Math.Abs(u) is > .24 and < .55, Ink.Light).Move(0, .330, -.068), Shreds2(.380, .338, -.056, 7, Tint, 53));
    m.Add(Plate([(0, 0), (.130, .006), (.090, .028), (.150, .050), (0, .080)], .014, Tint, .004).Move(.006, .680, -.090).Wind(p => p.X * 7), Crew(.70).Move(0, .100, .110));
    foreach (var s in _sides) m.Add(Lathe(6, Iron, .003, (.024, .240), (.026, .250), (.008, .252)).Smooth(false).Move(s * .054, 0, -.300), Ember(.016, .060).Move(s * .054, .250, -.300));
    return m;
  }

  private static Mesh Bomber() {
    var m = Boat(.62, .182, .124, Ink.Light, Tint, .08, .08);
    // A dragon's head of iron, looking up. When it coughs, everybody else lies down.
    m.Add(Lathe(12, Basalt, .007, (.112, 0), (.102, .034)).Smooth(false).Move(0, .128, .080));
    var dragon = Mesh.Of(Lathe(10, Iron, .008, (.058, -.050), (.070, .000), (.060, .050), (.064, .110)).Smooth(false),
      Hull(Iron, .010, (-.056, .086, -.058), (.056, .086, -.058), (-.040, .226, -.060), (.040, .226, -.060), (-.054, .092, .000), (.054, .092, .000), (-.034, .232, -.024), (.034, .232, -.024), (-.034, .110, -.088), (.034, .110, -.088), (-.022, .180, -.084), (.022, .180, -.084)),
      Hull(Iron.Shade, .008, (-.050, .086, .060), (.050, .086, .060), (-.036, .196, .088), (.036, .196, .088), (-.050, .092, .018), (.050, .092, .018), (-.030, .202, .060), (.030, .202, .060)), Hull(Ink, .002, (-.044, .096, -.006), (.044, .096, -.006), (-.044, .096, .026), (.044, .096, .026), (0, .130, .010)), Flame(.036, .150, 35, 6).Lift(.100));
    foreach (var s in _sides) {
      dragon.Add(Ball(.0125, Neon.Light, 7, 5).Scale(.6, 1.3, 1).Move(s * .0530, .142, -.050), Tube([(s * .030, .104, -.082), (s * .048, .070, -.128), (s * .052, .096, -.166)], [.015, .012, .002], Cream, 6));
      for (var i = 0; i < 3; i++) dragon.Add(Cone(.010, .032, Cream, 5).Tip(90).Move(s * .034, .146 + (i * .034), -.028), Cone(.009, .026, Cream, 5).Tip(-90).Move(s * .031, .126 + (i * .028), .050));
      m.Add(Hull(Basalt, .007, (s * .068, .150, .010), (s * .068, .150, .130), (s * .094, .150, .010), (s * .094, .150, .130), (s * .068, .236, .050), (s * .094, .236, .050), (s * .068, .236, .090), (s * .094, .236, .090)));
    }
    m.Add(dragon.Tip(42).Move(0, .196, .070));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.112, .166, -.026), (-.066, .166, -.050), (-.090, .212, -.042), (-.116, .166, -.090)]) m.Add(Skull(.034).Turn(-20 + (x * 300)).Move(x, y, z));
    m.Add(Mast(.56, .017).Repaint((_, _, p) => p.Ramp == Walnut.Ramp ? Ink.Light with { Step = p.Step } : p).Move(0, .11, -.215), Yard(.34).Move(0, .605, -.202), Sail(.32, .240, .062, Tint, (_, v) => v is > .36 and < .62, Ink.Light).Move(0, .365, -.195), Shreds2(.320, .372, -.184, 6, Tint, 57));
    return m.Add(Plate([(0, 0), (.120, .006), (.080, .026), (.140, .046), (0, .072)], .014, Tint, .004).Move(.006, .665, -.215).Wind(p => p.X * 7), Crew(.66).Move(.094, .130, -.140));
  }

  /// <summary>A tower with somebody's light on, and nobody in it.</summary>
  private static Mesh Tower(double r, double h, double roof, bool broken = false) {
    var m = Mesh.Of(Lathe(6, Basalt, .006, (r, 0), (r * .82, h * .84), (r * 1.06, h * .92, Ink.Light), (r * 1.08, h)).Smooth(false));
    if (broken) m.Add(Lathe(6, Ink, 0, (r * .84, h - .004), (r * .84, h + .001)).Smooth(false), Flame(r * .74, roof, (int)(h * 1000), 6).Lift(h - .010), Rock(r * .44, r * .50, r * .44, 9, 5, Basalt, .003).Move(r * .74, h + (r * .20), 0), Rock(r * .40, r * .36, r * .40, 9, 6, Basalt, .003).Move(-r * .30, h + (r * .14), r * .66));
    else m.Add(Lathe(6, Tint, .005, (r * 1.30, h - .006), (r * 1.22, h + .008), (r * .52, h + (roof * .52)), (0, h + roof)).Smooth(false), Cone(r * .09, roof * .26, Iron, 5).Lift(h + (roof * .92)));
    foreach (var turn in (double[])[0, 90]) m.Add(Block(r * .30, r * .84, .010, Neon, .002).Move(0, h * .62, r * .82).Turn(turn), Block(r * .46, r * .14, .016, Ink.Light, .002).Move(0, (h * .62) + (r * .50), r * .82).Turn(turn));
    return m;
  }

  private static Mesh Juggernaut() {
    var m = Boat(.86, .215, .185, Ink.Light, Tint, .15, .10);
    m.Add(Hull(Iron, .013, (-.075, -.03, .335), (.075, -.03, .335), (-.066, .105, .350), (.066, .105, .350), (0, .035, .575), (0, -.015, .540), (0, .090, .530)));
    foreach (var s in _sides) {
      for (var i = 0; i < 6; i++) { var z = -.29 + (i * .105); m.Add(Ball(.013, Neon.Light, 6, 4).Move(s * .206 * (z > 0 ? Math.Pow(Math.Max(0, 1 - Math.Pow(z / .43, 2.3)), .72) : 1 - (.42 * Math.Pow(-z / .43, 2.6))), .085, z)); }
      foreach (var z in (double[])[-.08, .07]) m.Add(Lathe(8, Iron, .004, (.026, 0), (.022, .070), (.030, .085, Ink), (.016, .085)).Roll(s * -90).Move(s * .175, .160, z), Ember(.012, .040).Roll(s * -90).Move(s * .250, .160, z));
    }
    // They didn't want to leave the castle, so they left with it.
    m.Add(Box(.270, .150, .200, Basalt, .010, .250, .185).Move(0, .190, -.320), Box(.290, .026, .216, Ink.Light, .006).Move(0, .336, -.320), Cities.Arch(.070, .110, Neon.Shade, Ink.Light).Move(0, .196, -.218));
    foreach (var x in (double[])[-.086, .086]) m.Add(Block(.026, .044, .012, Neon, .002).Move(x, .272, -.222));
    m.Add(Tower(.066, .300, .160).Move(-.106, .190, -.392), Tower(.058, .250, .140).Move(.112, .190, -.396), Tower(.050, .200, .100, true).Move(.112, .190, -.252), Tower(.074, .230, .180).Move(0, .340, -.330));
    m.Add(Mast(.52, .024).Repaint((_, _, p) => p.Ramp == Walnut.Ramp ? Ink.Light with { Step = p.Step } : p).Move(0, .16, .010), Yard(.48, .014).Move(0, .640, .030), Sail(.45, .260, .095, Tint, (u, _) => Math.Abs(u) < .22, Ink.Light).Move(0, .375, .040), Shreds2(.450, .384, .052, 8, Tint, 59));
    m.Add(Mast(.40, .018).Repaint((_, _, p) => p.Ramp == Walnut.Ramp ? Ink.Light with { Step = p.Step } : p).Move(0, .17, .245), Yard(.30, .011).Move(0, .530, .260), Sail(.27, .180, .058, Basalt).Move(0, .345, .266), Shreds2(.270, .352, .278, 5, Basalt, 60));
    m.Add(Plate([(0, 0), (.140, .006), (.096, .030), (.170, .056), (0, .090)], .014, Tint, .004).Move(.006, .665, .010).Wind(p => p.X * 6), Plate([(0, 0), (.120, .006), (.080, .026), (.140, .046), (0, .074)], .014, Tint, .004).Move(.006, .570, .245).Wind(p => p.X * 7));
    return m.Add(Skull(.056).Tip(-6).Move(0, .330, .400), Lathe(6, Iron, .003, (.030, .196), (.034, .208), (.010, .212)).Smooth(false).Move(0, 0, .330), Ember(.022, .070).Move(0, .208, .330));
  }

  private static Mesh Dinghy() {
    // Comfortable, one owner, hardly used.
    static (double, double)[] Shape(double k) => [(-.074 * k, -.232 * k), (.074 * k, -.232 * k), (.126 * k, .070 * k), (.078 * k, .226 * k), (-.078 * k, .226 * k), (-.126 * k, .070 * k)];
    var m = Mesh.Of(Slab(Shape(1), .120, Ink.Light, .010, bevelBottom: true).Lift(-.050), Slab(Shape(.88), .010, Tint, .004).Lift(.066), Slab(Shape(1.06), .018, Basalt, .005).Lift(.052));
    m.Add(Rock(.070, .026, .040, 14, 8, Cream, .006).Move(0, .088, .158), Block(.215, .018, .050, Birch, .005).Move(0, .092, .062));
    m.Add(Lathe(12, Basalt, .007, (.128, .150, Tint), (.126, .172, Basalt), (.112, .270), (.092, .346), (.05, .392)).Smooth(false).Front(Tint, 20, .16, .36).Add(Shreds(Basalt, .124, .168, .090, 9, 65), Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374), Hood(Basalt)).Lift(-.110).Scale(.70).Move(0, .076, -.060));
    foreach (var s in _sides) {
      V3 hand = (s * .112, .186, .036);
      m.Add(Glove(hand, (s * .062, .236, -.050), .64), Tube((s * .072, .206, .024), (s * .280, -.004, .112), .0085, Birch, 6), Plate([(-.026, 0), (.026, 0), (.028, -.046), (.012, -.078), (0, -.086), (-.012, -.078), (-.028, -.046)], .011, Iron, .003).Roll(s * 45).Turn(s * -20).Move(s * .278, -.002, .112));
    }
    return m;
  }

  private static Mesh Pirate() {
    var m = Boat(.62, .140, .110, Ink, Tint, .14, .15);
    // It went down four times. It didn't agree with the result.
    foreach (var (s, y, z) in ((int, double, double)[])[(1, .050, .060), (-1, .040, -.090), (1, .046, -.150)]) m.Add(Hull(Neon, .002, (s * .120, y - .020, z - .028), (s * .126, y + .022, z - .016), (s * .124, y - .012, z + .026), (s * .128, y + .014, z + .024), (s * .140, y, z)));
    m.Add(Skull(.050).Tip(-10).Move(0, .262, .330), Tube(Curve(3, (0, .225, .270), (0, .200, .330), (0, .216, .350)), [.024, .022, .020, .018, .016, .014, .012], Ink.Light, 6));
    m.Add(Mast(.60, .017).Repaint((_, _, p) => p.Ramp == Walnut.Ramp ? Ink with { Step = p.Step } : p).Move(0, .09, -.120), Yard(.38).Move(0, .610, -.106), Sail(.36, .260, .075, Ink).Move(0, .345, -.100), Shreds2(.360, .354, -.090, 7, Ink, 67));
    m.Add(Slit(2.0).Move(.034, .500, -.020), Slit(2.0).Scale(-1, 1, 1).Outward().Move(-.034, .500, -.020), Plate([(-.060, 0), (-.034, .010), (-.018, -.004), (0, .012), (.018, -.004), (.034, .010), (.060, 0), (.030, -.022), (0, -.012), (-.030, -.022)], .014, Neon, .002).Move(0, .438, -.016));
    foreach (var (z, h) in ((double, double)[])[(-.290, .380), (.200, .300)]) m.Add(Peg(.009, h - .160, Ink.Light, 0, 6).Move(0, .150, z), Lathe(6, Iron, .003, (.026, h), (.028, h + .010), (.008, h + .012)).Smooth(false).Move(0, 0, z), Ember(.018, .056).Move(0, h + .008, z), Pyramid(.050, .024, .050, Iron, .003, .008).Move(0, h + .062, z), Peg(.004, .058, Iron, 0, 4).Move(.018, h + .008, z + .018), Peg(.004, .058, Iron, 0, 4).Move(-.018, h + .008, z - .018));
    m.Add(Plate([(0, 0), (.130, .006), (.090, .028), (.150, .050), (0, .080)], .014, Tint, .004).Move(.006, .690, -.120).Wind(p => p.X * 7));
    return m.Add(Lathe(12, Basalt, .007, (.118, .180, Basalt), (.112, .270), (.092, .346), (.05, .392)).Smooth(false).Front(Tint, 20, .16, .36).Add(Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374), Hood(Basalt)).Lift(-.170).Scale(.66).Move(0, .100, .090));
  }

  private static Mesh Explorer() {
    // Boots, gloves, a hat and a bag, on their way. Best not to ask them for directions.
    var m = Mesh.Of(Boots(.92).Repaint((_, _, p) => p.Ramp == Iron.Ramp ? Mud with { Step = p.Step } : p), Peg(.013, .540, Birch, .002, 8).Lift(.050), Tube([(-.056, .070, -.006), (0, .140, 0), (.056, .070, -.006)], [.010], Birch, 6), Flame(.050, .190, 77, 5).Lift(.140));
    m.Add(Lathe(12, Tint, .007, (.104, .290, Tint.Shade), (.108, .306, Tint), (.094, .356), (.060, .386)).Smooth(false), Shreds(Tint, .100, .304, .090, 9, 79));
    // The bag was packed for somebody who eats.
    m.Add(Box(.176, .170, .105, Basalt, .014).Move(0, .170, -.140), Box(.186, .046, .115, Basalt.Light, .010).Move(0, .312, -.140), Lathe(10, Tint, .006, (.036, -.115, Cream), (.038, -.075, Tint), (.038, .075, Cream), (.036, .115)).Roll(90).Move(0, .392, -.140), Lathe(12, Iron, .004, (.050, 0), (.054, .016)).Roll(90).Move(.100, .230, -.140));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .060, .330, -.092), (s * .080, .372, -.020), (s * .076, .318, .078), (s * .070, .250, .012)), [.010], Walnut, 5));
    V3 right = (-.180, .250, .118), left = (.166, .270, .106);
    m.Add(Glove(right, (-.080, .330, .014), .90), Glove(left, (.080, .330, .014), .90), Staff(.62, .240).Tip(-6).Roll(6).Move(right));
    m.Add(Lathe(6, Iron, .003, (.030, 0), (.034, .010), (.010, .012)).Smooth(false).Move(left + new V3(.004, -.118, .010)), Ember(.020, .056).Move(left + new V3(.004, -.108, .010)), Pyramid(.062, .028, .062, Iron, .004, .010).Move(left + new V3(.004, -.050, .010)), Torus(.014, .0045, Brass, 9, 5).Tip(90).Move(left + new V3(.004, -.016, .010)));
    foreach (var (x, z) in ((double, double)[])[(-.020, -.020), (.020, -.020), (-.020, .020), (.020, .020)]) m.Add(Peg(.0042, .062, Iron, 0, 4).Move(left + new V3(.004 + x, -.110, .010 + z)));
    m.Add(Flame(.074, .150, 78, 6).Lift(.440));
    foreach (var s in _sides) m.Add(Slit(1.3).Scale(s, 1, 1).Outward().Turn(s * 16).Move(s * .034, .496, .080));
    return m.Add(Lathe(16, Mud, .006, (.180, .572), (.184, .584), (.098, .602, Tint), (.094, .626, Mud), (.082, .676), (.044, .696), (0, .700)).Tip(-10).Move(0, .006, .100));
  }

  public override IEnumerable<Figure> Cast() => [
    new("warrior", Warrior(), _peg), new("archer", Archer(), _peg), new("defender", Defender(), _peg), new("swordsman", Swordsman(), _peg), new("mind_bender", MindBender()), new("cloak", Cloak()), new("dagger", Dagger_()),
    new("giant", Giant(), (0, .610, 0), 1.42), new("rider", Rider(), (0, .498, -.036), .90), new("knight", Knight(), (0, .502, -.046), .90), new("catapult", Catapult().Scale(.99)),
    new("raft", Raft(), (0, .304, .070), .80), new("scout", Scout(), (0, .260, .066), .66), new("rammer", Rammer(), (0, .310, .110), .68), new("bomber", Bomber(), (.094, .328, -.140), .66), new("juggernaut", Juggernaut()), new("dinghy", Dinghy()), new("pirate", Pirate()),
    new("explorer", Explorer()),
  ];

  // Where nobody lives ---------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    var m = Mesh.Of(Box(.380, .024, .380, Ink, .008), Box(.214, .280, .214, Basalt, .014, .180, .180).Move(-.020, .020, -.020));
    m.Add(Tower(.066, .330, .150).Move(-.128, .020, -.128), Tower(.060, .220, .120, true).Move(.122, .020, -.128), Tower(.060, .280, .130).Move(-.128, .020, .122), Tower(.052, .150, .090, true).Move(.128, .020, .128));
    m.Add(Hull(Tint, .010, (-.125, .296, -.125), (.085, .296, -.125), (-.125, .296, .085), (.085, .296, .085), (-.050, .400, -.050), (.010, .400, -.050), (-.050, .400, .010), (.010, .400, .010)), Lathe(6, Basalt, .005, (.046, .380), (.040, .440), (.050, .448), (.048, .462)).Smooth(false).Move(-.020, 0, -.020), Flame(.034, .120, 91, 6).Move(-.020, .452, -.020));
    // The gate is somebody's helmet. He won't need it.
    foreach (var turned in (double[])[0, 90]) {
      m.Add(Mesh.Of(Plate([(-.066, 0), (.066, 0), (.078, .070), (.070, .150), (.040, .190), (-.040, .190), (-.070, .150), (-.078, .070)], .030, Iron, .008), Plate([(-.034, 0), (.034, 0), (.034, .070), (-.034, .070)], .036, Neon.Shade, .003), Block(.110, .026, .036, Ink, .004).Move(0, .118, 0), Slit(.9).Move(.022, .116, .017), Slit(.9).Scale(-1, 1, 1).Outward().Move(-.022, .116, .017), Block(.014, .034, .040, Iron.Shade, .003).Move(0, .092, 0)).Move(turned == 0 ? -.020 : .020, .022, .092).Turn(turned));
      foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .070, .168, 0), (s * .112, .186, .012), (s * .104, .250, .026)), [.016, .016, .015, .013, .010, .006, .001], Cream, 6).Move(turned == 0 ? -.020 : .020, .010, .092).Turn(turned));
    }
    return m;
  }

  public override Mesh House() {
    // Two rooms, a view through the visor, a little drafty.
    var m = Mesh.Of(Box(.220, .018, .220, Ink, .005), Lathe(10, Iron, .007, (.088, .014), (.104, .050), (.104, .130), (.094, .164)).Smooth(false), Lathe(10, Tint, .007, (.118, .158), (.112, .172), (.052, .236), (.030, .256, Iron), (.034, .272)).Smooth(false), Ember(.018, .046).Lift(.268));
    foreach (var turned in (double[])[0, 90]) m.Add(Block(.108, .026, .020, Ink, .003).Move(0, .126, .096).Turn(turned), Slit(.85).Move(.020, .124, .106).Turn(turned), Slit(.85).Scale(-1, 1, 1).Outward().Move(-.020, .124, .106).Turn(turned));
    m.Add(Cities.Arch(.038, .066, Neon.Shade, Iron.Shade).Move(0, .016, .100), Block(.040, .008, .030, Iron.Shade, .002).Turn(90).Move(.100, .060, 0));
    foreach (var s in _sides) m.Add(Tube(Curve(2, (s * .076, .130, s * -.076), (s * .108, .150, s * -.100), (s * .112, .206, s * -.098)), [.017, .016, .013, .009, .001], Cream, 6));
    return m;
  }
}
