using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Bestiary;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Special.Props;

namespace ModelForge.Models.Special;

/// <summary>
/// They say that the stones walked down to the sea by themselves. The stones say nothing. They have a topknot and a skirt in the color of the
/// player, flowers around the neck, and all the time in the world.
/// </summary>
public sealed class Kickoo() : Edition("kickoo") {
  private static readonly V3 _neck = (0, .372, 0);
  private static readonly Paint _rock = Stone.Light;

  public override Mesh Head() => Idol().Move(0, -.120, 0).Tip(5).Move(0, .120, 0);

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), _neck);
    yield return new Figure("archer", Archer(), _neck) { Look = (8, -28, 0) };
    yield return new Figure("defender", Defender(), _neck);
    yield return new Figure("swordsman", Swordsman());
    yield return new Figure("mind_bender", MindBender());
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Pebble());
    yield return new Figure("giant", Giant());
    yield return new Figure("rider", Rider(), (0, .516, -.070), .88);
    yield return new Figure("knight", Knight(), (0, .478, -.052), .88);
    yield return new Figure("catapult", Catapult());
    yield return new Figure("raft", Raft(), At((-.062, .246, .070), _list), .74) { Look = (4, 0, 7) };
    yield return new Figure("scout", Scout(), (.050, .282, .050), .62);
    yield return new Figure("rammer", Rammer(), (0, .318, .092), .64);
    yield return new Figure("bomber", Bomber(), (.092, .352, -.076), .66);
    yield return new Figure("juggernaut", Juggernaut(), (0, .597, -.140), .80);
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer(), (0, .344, 0));
  }

  // Faces ----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// A face that has been looking out to sea for eight hundred years, from the neck at the origin. How wide it is, how tall, out of which rock,
  /// and how much it minds: the brows go down by so much in the middle.
  /// </summary>
  private static Mesh Idol(double w = 1, double t = 1, Paint? of = null, double frown = 0, bool snarl = false, bool knot = true) {
    var rock = of ?? _rock;
    V3 P(double x, double y, double z) => (x * w, y * t, z);
    var m = Mesh.Of(
      Twin(rock, .014, P(.092, -.020, -.070), P(.086, -.020, .074), P(.114, .130, -.088), P(.108, .130, .080), P(.100, .262, -.082), P(.098, .262, .060), P(.080, .290, -.060), P(.080, .290, .036)).Repaint((_, n, p) => n.Z > .7 ? rock.Edge : p),
      Twin(rock, .009, P(.022, .230 - frown, .060), P(.020, .224 - frown, .104), P(.044, .108, .060), P(.040, .104, .116), P(.026, .114, .142), P(.024, .102, .136)),
      Twin(rock, .009, P(.082, -.022, .040), P(.066, -.024, .100), P(.074, .030, .060), P(.060, .026, .102)));
    if (frown == 0) m.Add(Twin(rock, .010, P(.114, .206, .030), P(.108, .256, .030), P(.098, .212, .096), P(.090, .248, .084)));
    foreach (var s in _sides) {
      if (frown > 0) m.Add(Hull(rock, .008, P(s * .116, .206 + frown, .030), P(s * .110, .254 + frown, .030), P(s * .102, .212 + frown, .098), P(s * .094, .248 + frown, .086), P(0, .200 - frown, .040), P(0, .246 - frown, .040), P(0, .204 - frown, .106), P(0, .240 - frown, .096)));
      m.Add(Hull(rock.Shade, .008, P(s * .100, .076, -.030), P(s * .100, .076, .014), P(s * .130, .070, -.026), P(s * .130, .070, .010), P(s * .096, .232, -.044), P(s * .096, .232, .026), P(s * .128, .238, -.038), P(s * .128, .238, .020)));
      m.Add(Ball(.0215, Ink, 10, 7).Scale(1, 1.30, .45).Move(s * .058 * w, .176 * t, .0755), Ball(.0066, Snow.Edge, 5, 4).Move((s * .058 * w) + .007, (.176 * t) + .012, .0850), Ball(.009, Ink, 6, 4).Move(s * .020 * w, .104 * t, .128));
      m.Add(Ball(.019, Rose, 8, 5).Scale(1.1, .7, .22).Turn(s * 10).Move(s * .080 * w, .126 * t, .0785));
    }
    if (snarl) {
      m.Add(Block(.116 * w, .046, .034, rock, .006).Move(0, .066 * t, .080), Block(.098 * w, .030, .036, Ink, 0).Move(0, .066 * t, .0815));
      for (var i = -2; i <= 2; i++) m.Add(Hull(Cream.Light, 0, (-.0085, .0142, .0975), (.0085, .0142, .0975), (-.0085, .0142, .1035), (.0085, .0142, .1035), (0, -.004, .1005)).Move(i * .019 * w, .066 * t, 0));
      foreach (var s in _sides) m.Add(Hull(Cream.Light, 0, (-.008, -.0142, .0975), (.008, -.0142, .0975), (-.008, -.0142, .1035), (.008, -.0142, .1035), (0, .005, .1005)).Move(s * .028 * w, .066 * t, 0));
    }
    else m.Add(Block(.092 * w, .017, .026, rock, .004).Move(0, .081 * t, .080), Block(.084 * w, .017, .026, rock, .004).Move(0, .055 * t, .080), Block(.078 * w, .011 * t, .018, Ink, 0).Move(0, .068 * t, .080));
    // Somebody carved a fish on the back of its head, a long time ago. It has noticed.
    m.Add(Layer([(-.046, 0), (-.026, .020), (.006, .024), (.032, .006), (.054, .024), (.048, 0), (.054, -.024), (.032, -.006), (.006, -.024), (-.026, -.020)], .004, rock.Shade, 0).Turn(180).Move(0, .176 * t, -.0850), Layer(Circle(.0055, 6), .005, rock.Light, 0).Turn(180).Move(.024, (.176 * t) + .006, -.0865));
    return knot ? m.Add(Topknot().Move(0, (.290 * t) - .290, 0), Bloom(.050, Cream, Gold).Turn(38).Tip(-8).Move(.100 * w, .268 * t, .058)) : m;
  }

  /// <summary>Red stone from the other side of the island, or whatever color the war is in. It weighs as much as an ox.</summary>
  private static Mesh Topknot(double k = 1) => Mesh.Of(
    Lathe(14, Tint, .009, (.100, 0), (.112, .018), (.110, .064), (.096, .080, Tint.Light), (.052, .086, Tint), (.050, .106), (.030, .118), (0, .120)).Move(0, .288, -.014),
    Lathe(14, Straw, 0, (.088, .004), (.116, .010), (.116, .022), (.104, .028)).Open().Smooth(false).Move(0, .284, -.014)).Map(p => p with { X = p.X * k, Z = p.Z * k });

  /// <summary>The same face for those who are only as large as a thumb: chin at the origin, a head of .30, and a topknot.</summary>
  private static Mesh Little(Paint? of = null, bool bust = false) {
    var rock = of ?? _rock;
    var m = Mesh.Of(Twin(rock, 0, (.092, -.020, -.070), (.086, -.020, .062), (.114, .130, -.088), (.108, .130, .066), (.098, .270, -.074), (.096, .270, .040)).Repaint((_, n, p) => n.Z > .7 ? rock.Edge : p), Twin(rock.Light, 0, (.114, .206, .030), (.108, .256, .030), (.098, .212, .104), (.090, .248, .092)),
      Twin(rock.Light, 0, (.020, .226, .070), (.044, .108, .060), (.040, .104, .130), (.020, .118, .156)), Twin(rock, 0, (.080, -.022, .040), (.062, -.024, .112), (.074, .036, .050), (.058, .034, .116)), Block(.096, .046, .050, rock, 0).Move(0, .068, .076), Block(.084, .010, .052, Ink, 0).Move(0, .068, .078),
      Lathe(9, Tint, 0, (.098, .262), (.114, .286), (.110, .340), (.054, .352), (.044, .382), (0, .386)));
    foreach (var s in _sides) m.Add(Hull(rock.Shade, 0, (s * .100, .076, -.030), (s * .100, .076, .014), (s * .132, .070, -.010), (s * .096, .232, -.044), (s * .096, .232, .026), (s * .130, .238, -.010)), Ball(.024, Ink, 7, 4).Scale(1, 1.25, .5).Move(s * .058, .172, .0650), Ball(.0085, Snow.Edge, 4, 3).Move((s * .058) + .008, .186, .0760));
    return bust ? m.Add(Lathe(8, rock, 0, (.128, -.200), (.140, -.080), (.100, -.018), (.080, .000)).Smooth(false)) : m;
  }

  // What they wear -------------------------------------------------------------------------------------------------------------------------

  /// <summary>Five petals out of one piece, looking towards +Z.</summary>
  private static Mesh Bloom(double r, Paint petals, Paint heart) => Mesh.Of(
    Layer(Enumerable.Range(0, 20).Select(i => { var (a, k) = i % 4 == 0 ? (-36, .40) : i % 4 == 1 ? (-19, .86) : i % 4 == 2 ? (0, 1.0) : (19, .86); var (sin, cos) = Math.SinCos(((i / 4 * 72) + a) * Math.PI / 180); return (sin * r * k, cos * r * k); }), r * .15, petals, 0, back: true),
    Drop(r * .27, heart, 6, 1, .7).Move(0, 0, r * .14));

  /// <summary>Flowers on a string. They are fresh every morning; nobody has ever seen how.</summary>
  private static Mesh Lei(double r = .118, double y = .330, double size = .044, int n = 11, double dip = .040, double ahead = .020) {
    var m = new Mesh();
    for (var i = 0; i < n; i++) {
      var (sin, cos) = Math.SinCos(i * Math.Tau / n);
      m.Add(Bloom(size, i % 2 == 0 ? Tint.Light : Cream, Gold).Tip(-28).Turn(i * 360.0 / n).Move(sin * r, y - (dip * cos), (cos * r * .95) + ahead));
    }
    return m;
  }

  /// <summary>Long leaves around the hips, dyed in the color of whoever is in charge of the beach.</summary>
  private static Mesh Skirt(double r = .144, double low = .080, double high = .214, double waist = .86, int leaves = 22) {
    int At(V3 p, double shift) => (int)Math.Round((((Math.Atan2(p.X, p.Z) / Math.Tau) + 1) * leaves) - shift);
    var m = Lathe(leaves, Tint, (r, low), (r * .975, low + ((high - low) * .45)), (r * waist, high)).Open().Smooth(false).Repaint((c, _, _) => At(c, 0) % 2 == 0 ? Tint : Tint.Light);
    m.Map(p => Math.Abs(p.Y - low) > 1e-6 ? p : At(p, .5) % 2 == 0 ? new V3(p.X * 1.05, low - (r * .09), p.Z * 1.05) : new V3(p.X * .97, low + (r * .09), p.Z * .97));
    // There are legs in it, and one can see them from below. The belt hides where it ends.
    m.Lined(p => p with { X = p.X * .955, Z = p.Z * .955 }, p => p.Up, p => p.Shade).Polys.RemoveAll(p => p.V.All(v => v.Y > high - 1e-6));
    return m.Add(Spun(14, Straw, ((r * waist) - .012, high - .010), ((r * waist) + .008, high - .006), ((r * waist) + .008, high + .008), ((r * waist) - .046, high + .012)).Open().Smooth(false));
  }

  /// <summary>As straight as on the day it was cut. Skirt, flowers, feet; the head goes on at .372.</summary>
  private static Mesh Body(double wide = 1, Paint? of = null, bool lei = true) {
    var rock = of ?? _rock;
    var m = Mesh.Of(Lathe(12, rock, .010, (.110, .096), (.112, .200), (.126, .300), (.100, .356), (.060, .376)).Smooth(false).Scale(1.04, 1, .96), Skirt());
    if (lei) m.Add(Lei());
    foreach (var s in _sides) m.Add(Foot(rock).Turn(s * 9).Move(s * .058, .042, .030));
    return m.Scale(wide, 1, wide);
  }

  private static Mesh Foot(Paint rock, double k = 1) => Mesh.Of(Twin(rock, .009, (.038, 0, -.060), (.041, 0, .070), (.032, .056, -.056), (.034, .046, .030), (.036, .022, .074)), Block(.005, .018, .012, rock.Shade, 0).Move(-.012, .012, .068), Block(.005, .018, .012, rock.Shade, 0).Move(.012, .012, .068)).Scale(k);

  private static Mesh Arm(V3 shoulder, V3 hand, Paint? of = null, double r = .036, Paint? cuff = null) {
    var (rock, bend) = (of ?? _rock, V3.Lerp(shoulder, hand, .5) + new V3(Math.Sign(shoulder.X) * .020, .004, -.012));
    return Mesh.Of(Tube([shoulder, bend, V3.Lerp(bend, hand, .84)], [r * 1.14, r, r * .94], rock, 7).Smooth(false), Ball(r * 1.06, rock, 8, 6).Smooth(false).Move(hand), Cuff(bend, hand, .56, r * 1.24, cuff ?? Straw, .018, 8));
  }

  // Things from the beach ------------------------------------------------------------------------------------------------------------------

  /// <summary>It gets them to the next island, and through a conversation.</summary>
  private static Mesh Paddle(double shaft = .100) => Mesh.Of(Peg(.0135, shaft + .110, Walnut, .003, 7).Lift(-.090), Ball(.020, Walnut, 8, 5).Lift(-.094), Lathe(8, Tint, .003, (.0190, shaft - .030), (.0190, shaft)),
    Plate([(-.016, 0), (.016, 0), (.052, .080), (.058, .150), (.038, .230), (0, .258), (-.038, .230), (-.058, .150), (-.052, .080)], .022, Oak, .008).Lift(shaft), Plate([(-.006, .030), (.006, .030), (.010, .140), (0, .220), (-.010, .140)], .030, Walnut, .003).Lift(shaft),
    Plate([(-.045, .150), (0, .178), (.045, .150), (.045, .168), (0, .196), (-.045, .168)], .0285, Tint, 0).Lift(shaft));

  /// <summary>As good as any other shield, and it finds its way back to the beach by itself. It hasn't been asked.</summary>
  private static Mesh Turtle(double r) {
    Paint skin = Olive;
    var m = Lathe(12, Tint, 0, (r * .94, -.004, Straw), (r, .006, Tint.Shade), (r * .90, .026, Tint), (r * .50, .050, Tint.Light), (0, .058)).Smooth(false).Stencil(p => {
      var (q, a) = (Math.Sqrt((p.X * p.X) + (p.Z * p.Z)), (((Math.Atan2(p.X, p.Z) * 180 / Math.PI) + 390) % 60) - 30);
      var line = r * .036;
      return p.Y < .008 ? -1 : Math.Max(line - Math.Abs((q * Math.Cos(a * Math.PI / 180)) - (r * .46)), q < r * .47 ? -1 : line - Math.Abs(q * Math.Sin((a < 0 ? a + 30 : a - 30) * Math.PI / 180)));
    }, _ => Cream).Tip(90);
    m.Add(Tube([(0, r * .80, .012), (0, r * 1.22, .024)], [.022, .019], skin, 7).Smooth(false), Ball(.0315, skin, 9, 6).Scale(.95, 1, .90).Move(0, r * 1.36, .030), Hull(skin.Shade, 0, (-.007, -.004, .056), (.007, -.004, .056), (0, -.012, .062), (0, .002, .060)).Move(0, r * 1.33, 0));
    foreach (var s in _sides) {
      m.Add(Ball(.0092, Ink, 7, 5).Scale(1, 1.2, .5).Move(s * .0140, r * 1.385, .0555), Ball(.0028, Snow.Edge, 4, 3).Move((s * .0140) + .003, (r * 1.385) + .004, .0600), Hull(skin.Light, 0, (s * .004, .010, .050), (s * .026, .015, .044), (s * .004, .017, .050), (s * .026, .021, .042), (s * .005, .011, .062), (s * .024, .016, .056)).Move(0, r * 1.36, 0));
      m.Add(Plate([(s * r * .60, r * .58), (s * r * .86, r * .92), (s * r * 1.22, r * 1.06), (s * r * 1.46, r * .84), (s * r * 1.40, r * .66), (s * r * 1.14, r * .72), (s * r * .84, r * .36)], .014, skin, .004).Move(0, 0, .008), Plate([(s * r * .50, -r * .74), (s * r * .76, -r * 1.12), (s * r * .98, -r * 1.10), (s * r * .82, -r * .50)], .012, skin, .003).Move(0, 0, .006));
    }
    return m.Add(Hull(skin, 0, (-.010, -r * .92, .002), (.010, -r * .92, .002), (0, -r * 1.20, .004), (0, -r * .92, .014)));
  }

  /// <summary>A leaf of a palm that reaches out from the origin towards +Z: a row of teeth on both sides of a rib, which is all that it has below.</summary>
  private static Mesh Frond(double l, double w, Paint paint, double rise = .16, double drop = .30, int n = 5) {
    V3 Spine(double t) => (0, l * ((rise * 4 * t * (1 - t)) - (drop * t * t)), l * t * (1 - (.12 * t)));
    var m = new Mesh();
    for (var i = 0; i < n; i++) {
      foreach (var s in _sides) {
        double a = (double)i / n, b = (i + 1.0) / n, wide = w * Math.Pow(Math.Sin(Math.PI * (.20 + (.70 * a))), .7);
        V3 from = Spine(a), to = Spine(b), tip = to + new V3(s * wide, -wide * .42, l * .09), rib = V3.Lerp(from, to, .5) - new V3(0, w * .12, 0);
        foreach (var (p, q, r, one) in ((V3, V3, V3, Paint)[])[(from, to, tip, i % 2 == 0 ? paint : paint.Light), (to, rib, tip, paint.Shade), (rib, from, tip, paint.Shade)]) m.Polys.Add(new Poly(s > 0 ? [p, q, r] : [r, q, p], one));
      }
    }
    return m;
  }

  /// <summary>A palm along a path; the leaves go wherever <paramref name="fronds"/> says, in degrees around its end.</summary>
  private static Mesh Palm(V3[] path, double r, double leaf, double[] fronds, int nuts = 3) {
    var m = Tube(path, [.. path.Select((_, i) => r * (1 - (.35 * i / (path.Length - 1))))], Clay, 7).Smooth(false).Banded(7, Clay, Clay.Shade);
    var crown = new Mesh();
    for (var i = 0; i < fronds.Length; i++) crown.Add(Frond(leaf * (i % 2 == 0 ? 1 : .86), leaf * .25, i % 2 == 0 ? Moss : Leaf).Tip(i % 2 == 0 ? -20 : 8).Turn(fronds[i]));
    for (var i = 0; i < nuts; i++) crown.Add(Ball(Math.Max(.012, r * .82), Walnut, 7, 5).Move(0, -r * .5, r * 1.1).Turn((i * 360.0 / nuts) + 30));
    return m.Add(crown.Aim(path[^1] - path[^2]).Move(path[^1]));
  }

  private static Mesh Coconut(double r) => Mesh.Of(Ball(r, Walnut, 9, 6), Drop(r * .15, Ink, 5, 1, .6).Move(0, 0, r * .955).Tip(-13).Turn(-18), Drop(r * .15, Ink, 5, 1, .6).Move(0, 0, r * .955).Tip(-13).Turn(18), Drop(r * .19, Ink, 5, 1, .5).Move(0, 0, r * .955).Tip(12));

  /// <summary>Has found a place where nobody ever moves.</summary>
  private static Mesh Gull(double k = 1) {
    var m = Mesh.Of(Ball(.027, Snow, 9, 6).Scale(.86, .88, 1.45).Tip(-14).Lift(.035), Ball(.0185, Snow, 9, 6).Move(0, .064, .028), Cone(.0062, .028, Gold, 5).Tip(98).Move(0, .062, .042), Hull(Snow.Shade, 0, (-.009, .026, -.032), (.009, .026, -.032), (0, .036, -.030), (-.014, .018, -.066), (.014, .018, -.066)));
    foreach (var s in _sides) m.Add(Hull(Iron.Light, .002, (s * .018, .052, .016), (s * .026, .036, .016), (s * .021, .024, -.004), (s * .012, .046, -.030), (s * .018, .026, -.034), (s * .008, .032, -.054)), Hull(Ink, 0, (s * .010, .041, -.040), (s * .017, .027, -.040), (s * .006, .034, -.042), (s * .008, .030, -.076)), Ball(.0036, Ink, 5, 4).Move(s * .0125, .069, .0385), Tube((s * .008, 0, .002), (s * .008, .014, .002), .0026, Pumpkin, 4), Hull(Pumpkin, 0, (s * .004, 0, .012), (s * .013, 0, .012), (s * .008, .003, 0), (s * .008, 0, 0)));
    return m.Scale(k);
  }

  /// <summary>Half a shell with ribs, the hinge at the origin, opening upwards, its back towards +Z.</summary>
  private static Mesh Scallop(double r, Paint one, Paint other) {
    var m = new Mesh();
    for (var i = -3; i <= 3; i++) m.Add(Hull(i % 2 == 0 ? one : other, 0, (-r * .07, 0, 0), (r * .07, 0, 0), (-r * .20, r * (1 - (i * i * .012)), 0), (r * .20, r * (1 - (i * i * .012)), 0), (0, r * (1.05 - (i * i * .012)), 0), (0, r * .60, r * .30), (0, r * .10, r * .16), (0, r * .96, r * .14)).Move(0, 0, i % 2 == 0 ? 0 : r * .020).Roll(i * 23));
    return m.Add(Block(r * .52, r * .20, r * .16, one, 0).Move(0, -r * .02, r * .06));
  }

  private static Mesh Starfish(double r, Paint paint) => Hull(paint, 0, (0, 0, r * .3), (0, 0, 0), (r * .4, 0, 0), (-r * .4, 0, 0), (0, r * .4, 0), (0, -r * .4, 0)).Add(Layer(Star(5, r, r * .42), r * .18, paint, r * .05, back: true));

  // On foot --------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Warrior() {
    V3 right = (-.196, .250, .094), left = (.168, .222, .112);
    return Mesh.Of(Stand(), Body(), Arm((-.112, .318, 0), right), Arm((.112, .318, 0), left), Paddle().Tip(-5).Roll(12).Move(right), Turtle(.102).Turn(16).Move(left + new V3(.020, .004, .036)));
  }

  private static Mesh Archer() {
    // The bird sat down on the arrow this morning. He can wait. He has waited for longer than that.
    V3 right = (-.152, .216, .106), left = (.196, .270, .122);
    var m = Mesh.Of(Stand(), Body(.96), Arm((-.106, .318, 0), right, r: .033), Arm((.106, .318, 0), left, r: .033));
    const double h = .235;
    var path = Curve(4, (0, -h, -.045), (0, -h * .72, .030), (0, 0, .052), (0, h * .72, .030), (0, h, -.045));
    var bow = Mesh.Of(Palm(path, .0195, .110, [0, 60, 120, 180, 240, 300], 2), Tube(path[0], path[^1], .0035, Cream, 4), Lathe(8, Straw, .002, (.0205, -.030), (.0205, .030)).Smooth(false).Move(0, 0, .051));
    foreach (var a in (double[])[20, 140, 260]) bow.Add(Tube([(0, .010, 0), (0, -.012, .018), (0, -.012, .034)], [.010, .008, .002], Clay.Shade, 5).Turn(a).Move(path[0]));
    m.Add(bow.Turn(72).Move(.186, .275, .116));
    m.Add(Arrow().Scale(1.12).Tip(62).Turn(-18).Move(-.150, .216, .060), Gull(.98).Turn(140).Move(-.1965, .3030, .2030));
    // A piece of bamboo is a quiver. Several pieces of bamboo are a harbor.
    var quiver = Lathe(8, Olive, .003, (.036, 0, Olive), (.039, .008), (.036, .016, Olive.Light), (.036, .076, Olive), (.040, .084, Olive), (.036, .092, Olive.Light), (.036, .160, Olive), (.041, .168, Olive.Light), (.038, .178, Ink)).Smooth(false);
    foreach (var (x, z, up) in ((double, double, double)[])[(-.014, .010, .235), (.016, .006, .250), (.0, -.014, .226)]) quiver.Add(Peg(.0055, .10, Birch, 0, 5).Move(x, up - .10, z), Plate([(-.017, 0), (.017, 0), (.017, .044), (0, .060), (-.017, .044)], .007, Tint.Light, .002).Turn(35 + (x * 2000)).Move(x, up - .045, z));
    return m.Add(quiver.Roll(-22).Tip(-10).Move(-.026, .186, -.140), Torus(.128, .0070, Walnut, 14, 5).Scale(1, 1, .94).Roll(-34).Move(0, .285, 0));
  }

  /// <summary>The flattest fish there is. One side of it has both eyes, and the other one has never seen the sun.</summary>
  private static Mesh Flounder() {
    Paint skin = Birch;
    (double X, double Y)[] half = [(.026, .196), (.062, .172), (.098, .112), (.110, .030), (.098, -.060), (.062, -.128), (.028, -.158)];
    (double, double)[] body = [.. half, .. half.Reverse().Select(p => (-p.X, p.Y))];
    // Fins all the way around, one ray after the other.
    var fringe = new List<(double, double)>();
    foreach (var (x, y) in Curve(4, [.. half.Skip(1).Select(p => new V3(p.X, p.Y, 0))]).Select((p, i) => (p.X * (i % 2 == 0 ? 1.34 : 1.20), p.Y * 1.02))) fringe.Add((x, y));
    fringe.AddRange([(.030, -.160), (.066, -.222), (.034, -.212), (0, -.226)]);
    fringe.AddRange([.. Enumerable.Reverse(fringe).Skip(1).Select(p => (-p.Item1, p.Item2))]);
    var m = Mesh.Of(Plate([.. fringe], .012, Tint, .002).Move(0, 0, -.004), Layer(body, .020, skin, .007, back: true), Layer([.. body.Select(p => (p.Item1 * .97, p.Item2 * .97))], .012, Cream, .004).Turn(180).Move(0, 0, -.004));
    foreach (var (x, y, r, p) in ((double, double, double, Paint)[])[(-.058, .006, .023, Tint), (.056, -.030, .025, Tint), (-.030, -.082, .021, Tint), (-.074, -.050, .011, Cream), (.080, .024, .013, Cream), (.034, -.112, .012, Cream), (-.070, .070, .013, Tint), (.026, -.070, .009, Cream)]) m.Add(Layer(Circle(r, 9, .5, 1, 1.12), .0225, p, .002).Move(x, y, 0));
    // The small fin in the middle is for waving.
    foreach (var (turn, l) in ((double, double)[])[(-34, .052), (-6, .062), (22, .054)]) m.Add(Hull(turn == -6 ? Tint : Tint.Light, 0, (-.007, 0, .018), (.007, 0, .018), (0, .004, .026), (-.012, -l * .72, .019), (.012, -l * .72, .019), (0, -l, .019), (0, -l * .62, .029)).Roll(turn).Move(-.004, .058, 0));
    // The mouth has stayed where it was. The eyes have moved in together.
    m.Add(Hull(skin.Light, .004, (-.044, .180, .000), (.012, .190, .000), (-.044, .180, .024), (.012, .190, .024), (-.036, .208, .003), (.004, .214, .003), (-.036, .206, .020), (.004, .212, .020)), Hull(Ink, 0, (-.045, .190, .003), (.013, .200, .003), (-.045, .190, .0255), (.013, .200, .0255), (-.043, .1955, .003), (.012, .2055, .003), (-.043, .1955, .0250), (.012, .2055, .0250)));
    foreach (var (x, y, k) in ((double, double, double)[])[(-.004, .128, 1), (.048, .108, .92)]) m.Add(Ball(.0270 * k, skin.Light, 10, 6).Move(x, y, .017), Lathe(10, Snow, 0, (.0205 * k, 0), (.0190 * k, .007), (.0120 * k, .0095, Ink), (0, .0110)).Tip(76).Move(x, y - .002, .0365), Ball(.0040, Snow.Edge, 4, 3).Move(x + .004, y + .006, .0480));
    return m.Add(Tube([(-.020, .070, -.012), (-.010, .040, -.038), (-.010, -.040, -.038), (-.020, -.072, -.012)], [.009], Straw, 6));
  }

  /// <summary>Shark's teeth on both sides, because one side is for beginners.</summary>
  private static Mesh Toothed(double length = .70, double grip = .28) {
    var m = Mesh.Of(Peg(.0125, length - .04, Walnut, 0, 7).Lift(-grip), Plate([(-.012, 0), (.012, 0), (.026, .040), (.022, .130), (0, .180), (-.022, .130), (-.026, .040)], .020, Oak, .006).Lift(length - grip - .060), Lathe(8, Tint, .003, (.0195, 0), (.0205, .034)).Lift(length - grip - .066));
    foreach (var s in _sides) for (var i = 0; i < 4; i++) m.Add(Hull(Cream, 0, (s * (.0235 - (i * .0014)), i * .026, -.004), (s * (.0235 - (i * .0014)), i * .026, .004), (s * (.0225 - (i * .0014)), .024 + (i * .026), 0), (s * (.046 - (i * .0025)), .016 + (i * .026), 0)).Lift(length - grip - .026));
    return m.Add(Ribbon(.022, .085, Tint).Turn(-30).Move(-.012, length - grip - .050, .014), Ribbon(.020, .066, Cream).Turn(30).Move(.010, length - grip - .050, .016));
  }

  private static Mesh Defender() {
    V3 right = (-.200, .238, .078);
    return Mesh.Of(Stand(), Body(1.02), Arm((-.114, .318, 0), right, r: .038), Arm((.114, .318, 0), (.072, .235, .146), r: .038),
      Toothed(.615, .195).Tip(-3).Roll(4).Move(right), Flounder().Roll(-4).Turn(12).Tip(-5).Move(.064, .256, .190));
  }

  /// <summary>A row of feathers around somebody's back, from one angle to another: they hang from a height, and stand off by some degrees.</summary>
  private static Mesh Feathers(int n, double r, double y, double l, double w, double lean, double from, double to, params Paint[] paints) {
    var m = new Mesh();
    for (var i = 0; i < n; i++) m.Add(Hull(paints[i % paints.Length], 0, (-w * .34, 0, 0), (w * .34, 0, 0), (-w * .5, -l * .62, 0), (w * .5, -l * .62, 0), (0, -l, 0), (0, -l * .60, .010), (0, 0, .008)).Tip(-lean).Move(0, y, r).Turn(from + ((to - from) * i / (n - 1))));
    return m;
  }

  private static Mesh Swordsman() {
    // It's a swordfish. The name isn't his fault.
    V3 right = (-.186, .240, .128), left = (.170, .214, .108);
    var m = Mesh.Of(Stand(), Body(1.08, lei: false), Arm((-.122, .316, .010), right, r: .040), Arm((.122, .316, .010), left, r: .040));
    // Ten thousand feathers. The birds got a receipt.
    foreach (var (y, r, l, n) in ((double, double, double, int)[])[(.156, .150, .092, 11), (.212, .146, .088, 10), (.268, .146, .086, 11), (.322, .136, .082, 10), (.362, .104, .076, 9)])
      m.Add(Feathers(n, r, y, l, .500 / n * (r / .106), y > .35 ? 26 : 11, 84, 276, y is > .20 and < .22 ? [Cream] : [Tint, Tint.Light]));
    m.Add(Spun(14, Straw, (.117, .341, Straw.Shade), (.131, .348, Straw), (.121, .367, Cream), (.084, .381, Straw), (.066, .384)).Open().Smooth(false));
    foreach (var s in _sides) m.Add(Scallop(.122, Cream.Light, Birch).Tip(-90).Turn(s * -90).Roll(s * -36).Move(s * .062, .366, .014));
    m.Add(Swordfish().Tip(-4).Roll(15).Move(right));
    var head = Idol(1.06, .96, Granite, .010, knot: false);
    head.Add(Twin(Tint, .009, (.106, .226, -.090), (.110, .238, .058), (.088, .292, -.076), (.088, .292, .040), (.112, .160, -.094)));
    (double, double)[] arc = [.. Enumerable.Range(0, 9).Select(i => Math.SinCos((10 + (i * 22)) * Math.PI / 180)).Select(a => (a.Cos * .166, a.Sin * .150)), .. Enumerable.Range(0, 5).Select(i => Math.SinCos((186 - (i * 44)) * Math.PI / 180)).Select(a => (a.Cos * .092, a.Sin * .036))];
    foreach (var (k, thick, paint) in ((double, double, Paint)[])[(1, .036, Tint), (1.07, .018, Gold)]) head.Add(Plate([.. arc.Select((p, i) => i < 9 ? (p.Item1 * k, p.Item2 * k) : (p.Item1 * (1 + ((k - 1) * .3)), p.Item2 * (1 + ((k - 1) * .3))))], thick, paint, .005).Turn(-90).Move(0, .240, -.016));
    return m.Add(head.Move(0, -.12, 0).Tip(-10).Move(0, .12, 0).Move(0, .376, 0));
  }

  /// <summary>By the tail, blade up. It's as surprised as everybody else.</summary>
  private static Mesh Swordfish() {
    Paint skin = Slate;
    double[] y = [-.028, .010, .040, .090, .140, .190, .226, .250], r = [.015, .0135, .022, .040, .049, .044, .032, .015];
    var m = Tube([.. y.Select(v => new V3(0, v, 0))], r, skin, 10).Scale(1, 1, .72).Stencil(p => p.X - .012, _ => Cream);
    m.Add(Plate([(-.008, .236), (.010, .236), (.0085, .440), (0, .505), (-.0085, .440)], .013, Steel, .004), Plate([(-.003, -.020), (.003, -.020), (.046, -.066), (.062, -.104), (.028, -.076), (0, -.050), (-.028, -.076), (-.062, -.104), (-.046, -.066)], .012, skin.Shade, .003));
    m.Add(Plate([(-.040, .172), (-.074, .176), (-.104, .152), (-.092, .118), (-.066, .098), (-.044, .092)], .011, Tint, .003), Plate([(.034, .150), (.060, .126), (.086, .082), (.058, .096), (.036, .110)], .010, skin.Shade, .003));
    foreach (var s in _sides) m.Add(Lathe(10, Snow, 0, (.0170, 0), (.0150, .006), (.0085, .0075, Ink), (0, .0085)).Tip(s * 90).Move(-.006, .206, s * .0275), Tube([(.024, .176, s * .029), (.004, .168, s * .0345), (-.020, .176, s * .030)], [.0026], skin.Shade, 4), Hull(skin.Shade, 0, (.006, .150, s * .034), (.010, .132, s * .035), (.030, .098, s * .046), (.010, .140, s * .040)));
    return m;
  }

  private static Mesh MindBender() {
    // The small one does the thinking. The large one is only there for the view.
    Paint old = Granite;
    V3 right = (-.196, .262, .090), left = (.190, .300, .104);
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .008, (.146, .040, Straw), (.150, .060, Tint), (.145, .082), (.139, .106), (.133, .130), (.127, .154), (.118, .190), (.112, .290), (.094, .350), (.060, .376)).Border(_ => .172, .008, Straw));
    for (var i = 0; i < 14; i++) foreach (var (y, z, tall, p) in ((double, double, double, Paint)[])[(.078, .1435, .044, Cream), (.156, .1235, -.036, Tint.Light)]) m.Add(Layer([(-.026, 0), (.026, 0), (0, tall)], .0030, p, 0).Tip(-14).Move(0, y, z).Turn(i * 360.0 / 14));
    m.Add(Lei(.112, .336, .046, 11, .030, .014));
    foreach (var (s, hand) in ((int, V3)[])[(-1, right), (1, left)]) {
      V3 shoulder = (s * .100, .322, 0);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .88)], [.038, .044, .062], Tint.Shade, 9), Ball(.036, old, 8, 6).Smooth(false).Move(hand));
    }
    // A pearl that is still at home.
    m.Add(Lathe(7, Walnut, .003, (.015, -.220), (.013, .150), (.018, .330)).Smooth(false).Whittle(.002, 4).Move(right), Tube([(.0, .150, .012), (.020, .180, .013), (.004, .210, .018), (-.020, .240, .008), (.0, .270, -.014)], [.0050], Straw, 5).Move(right));
    m.Add(Mesh.Of(Scallop(.088, Tint, Tint.Light).Turn(180).Tip(-12), Scallop(.076, Cream, Birch).Tip(74), Ball(.026, GlowPearl, 10, 7).Move(0, .034, .036)).Turn(10).Move(right + new V3(0, .338, .004)));
    m.Add(Tube(left + new V3(0, .016, .004), left + new V3(0, .090, .008), .0060, Birch, 6), Little().Scale(.36).Tip(-8).Turn(14).Move(left + new V3(0, .092, .006)));
    // Moss instead of a beard, and ears down to the shoulders: he has heard it all.
    var head = Idol(.94, 1.08, old);
    foreach (var (x, y, z, l) in ((double, double, double, double)[])[(-.046, .010, .090, .080), (-.022, .000, .104, .108), (.004, -.004, .106, .122), (.028, .000, .102, .100), (.050, .012, .088, .074)]) head.Add(Hull((x > 0) ^ (l > .1) ? Moss : Olive, 0, (x - .017, y + .012, z - .014), (x + .017, y + .012, z - .014), (x - .015, y + .008, z + .010), (x + .015, y + .008, z + .010), (x - .012, y - (l * .5), z + .012), (x + .012, y - (l * .5), z + .012), (x, y - l, z + .004), (x, y - (l * .4), z - .016)));
    foreach (var s in _sides) head.Add(Torus(.020, .006, Gold, 10, 5).Tip(90).Turn(70).Move(s * .112, .056, -.008));
    return m.Add(head.Move(0, -.12, 0).Tip(-10).Move(0, .12, 0).Move(0, .372, 0));
  }

  /// <summary>What is above the ground of somebody who has dug himself in.</summary>
  private static Mesh Buried(double k, double sunk, double floor) {
    var m = Idol(1.02, .98).Scale(k).Lift(-sunk);
    m.Map(p => p with { Y = Math.Max(p.Y, floor) });
    m.Polys.RemoveAll(p => p.V.All(v => v.Y < floor + 1e-6));
    return m;
  }

  private static Mesh Cloak() {
    // Everybody digs for the rest of him. That's when he comes from behind.
    var m = Mesh.Of(Stand(), Lathe(14, Sand, 0, (.200, .040), (.192, .058), (.168, .078), (.140, .098), (0, .104)).Whittle(.0045, 5));
    m.Add(Buried(1.24, .046, .062).Turn(8), Gull(1.15).Turn(-38).Move(.004, .4515, -.018), Lei(.166, .100, .046, 13, .006, 0));
    // The spade is still here. He couldn't take it down with him.
    m.Add(Mesh.Of(Tube((0, .020, 0), (0, .200, 0), .0085, Oak, 6), Block(.058, .017, .017, Oak.Light, .003).Lift(.202), Plate([(-.026, -.050), (.026, -.050), (.030, .024), (.012, .034), (-.012, .034), (-.030, .024)], .010, Walnut, .003)).Tip(-12).Roll(-20).Turn(20).Move(.150, .100, .104));
    m.Add(Starfish(.034, Terracotta).Tip(-68).Turn(-30).Move(-.118, .086, .138));
    foreach (var (x, z, turn) in ((double, double, double)[])[(-.166, -.050, 20), (.120, -.128, 70)]) for (var i = -1; i <= 1; i++) m.Add(Hull(i == 0 ? Moss : Olive, 0, (-.007, 0, -.004), (.007, 0, -.004), (0, 0, .006), (i * .016, .066 - (Math.Abs(i) * .018), 0)).Move(i * .006, 0, i * i * -.003).Turn(turn).Move(x, .070, z));
    return m;
  }

  /// <summary>A shell that somebody has sharpened, from the grip at the origin upwards.</summary>
  private static Mesh Shard() => Mesh.Of(Plate([(-.011, .018), (.013, .018), (.030, .060), (.034, .104), (.022, .156), (-.004, .204), (-.004, .150), (-.014, .090)], .013, Slate, .005), Plate([(-.004, .036), (.010, .036), (.022, .068), (.025, .104), (.016, .144), (.004, .168), (.003, .120), (-.005, .080)], .0165, Cream.Light, 0), Lathe(7, Straw, .002, (.0125, -.034, Walnut), (.0140, -.028, Straw), (.0140, .024)).Smooth(false));

  private static Mesh Pebble() {
    // Has been stepped on. Once.
    var m = Mesh.Of(Stand(.20), Idol(1.20, .80, null, .022, snarl: true).Scale(1.08).Move(0, .176, 0), Lathe(8, _rock, 0, (.112, .110), (.121, .166)).Smooth(false).Move(0, 0, -.006), Skirt(.148, .098, .166, .90, 20).Move(0, 0, -.006));
    foreach (var s in _sides) {
      V3 hand = (s * .196, s < 0 ? .306 : .240, .088);
      m.Add(Arm((s * .122, .240, -.004), hand, r: .032, cuff: Tint), Shard().Scale(s, 1, 1).Tip(s < 0 ? 4 : 30).Roll(s * -16).Move(hand));
    }
    m.Add(Tube([(-.056, .150, 0), (-.060, .080, .030)], [.038, .033], _rock, 7).Smooth(false), Foot(_rock, .92).Turn(-10).Move(-.062, .042, .044), Tube([(.056, .150, -.010), (.064, .104, -.064)], [.038, .032], _rock, 7).Smooth(false), Foot(_rock, .92).Tip(52).Turn(8).Move(.066, .078, -.082));
    return m;
  }

  // The large one --------------------------------------------------------------------------------------------------------------------------

  /// <summary>One room, one door, and the light is on.</summary>
  private static Mesh Hut(double k) => Mesh.Of(Box(.120, .070, .100, Birch, 0).Lift(.014), Box(.150, .014, .130, Oak, 0), Hull(Tint, .004, (-.092, .078, -.080), (.092, .078, -.080), (-.092, .078, .080), (.092, .078, .080), (-.074, .150, 0), (.074, .150, 0)), Block(.170, .012, .014, Straw, 0).Lift(.152), Box(.030, .050, .006, GlowWindow, 0).Move(0, .014, .050), Box(.026, .026, .006, GlowWindow, 0).Turn(90).Move(.060, .036, 0)).Scale(k);

  /// <summary>From the stern, which is a handle now, to the bow. The balancer is still on it.</summary>
  private static Mesh Canoe() {
    var m = Dugout(.56, t => (.062 * Math.Pow(Math.Max(.03, 1 - Math.Pow(Math.Abs(t), 2.6)), .7), .030 + (.050 * Math.Pow(Math.Abs(t), 3)), -.040 + (.040 * t * t)), Oak, Tint, Birch, .014, .60, 10, 7);
    foreach (var z in (double[])[-.110, .030, .160]) m.Add(Block(.094, .012, .022, Walnut, .002).Move(0, .020, z));
    foreach (var z in (double[])[-.080, .100]) m.Add(Tube([(.050, .034, z), (-.080, .044, z), (-.128, .010, z)], [.0075], Birch, 5));
    m.Add(Tube([(-.130, -.004, -.150), (-.130, 0, -.120), (-.130, 0, .150), (-.130, .010, .200)], [.006, .017, .017, .004], Birch, 6), Lathe(8, Walnut, .003, (.022, 0), (.021, .160), (.031, .172), (.026, .200)).Tip(-90).Move(0, .010, -.250));
    return m.Tip(-90).Turn(180).Lift(.330);
  }

  private static Mesh Giant() {
    // An island went for a walk. The people who live on it have been told.
    var rock = _rock;
    var m = Mesh.Of(Stand(.295), Lathe(12, rock, .014, (.166, .120), (.180, .220), (.212, .390), (.204, .480), (.150, .570), (.096, .600)).Smooth(false).Scale(1, 1, .92), Skirt(.224, .118, .300, .88, 26), Lei(.176, .520, .074, 13, .070, .030));
    foreach (var s in _sides) m.Add(Foot(rock, 1.62).Turn(s * 9).Move(s * .100, .042, .044));
    V3 right = (-.272, .306, .160), left = (.262, .300, .142);
    foreach (var (s, hand) in ((int, V3)[])[(-1, right), (1, left)]) {
      V3 shoulder = (s * .178, .478, 0), elbow = (s * .304, .388, .030);
      m.Add(Tube(Curve(2, shoulder, elbow, V3.Lerp(elbow, hand, .86)), [.080, .074, .070, .066, .062], rock, 8).Smooth(false), Ball(.069, rock, 9, 7).Smooth(false).Move(hand), Cuff(elbow, hand, .56, .080, Straw, .034, 9));
      for (var i = 0; i < 4; i++) m.Add(Block(.029, .050, .030, rock.Light, .007).Move((i - 1.5) * .0305, -.006, .056 - (Math.Pow(i - 1.5, 2) * .0045)).Turn(s * -8).Move(hand));
    }
    m.Add(Canoe().Tip(-10).Roll(18).Move(right));
    // The village on the shoulder: one hut, one palm, and the washing.
    m.Add(Rock(.116, .050, .104, 18, 5, Moss, .006).Soften().Move(.206, .522, -.020), Hut(.74).Turn(12).Move(.214, .560, .014), Palm(Curve(3, (.262, .550, -.070), (.306, .640, -.080), (.318, .760, -.060)), .0175, .160, [0, 51, 103, 154, 206, 257, 309]), Tube([(.214, .604, -.034), (.290, .612, -.077)], [.0025], Straw, 4));
    foreach (var (x, y, z, p) in ((double, double, double, Paint)[])[(.236, .6063, -.0465, Cream), (.258, .6086, -.0589, Tint)]) m.Add(Layer([(-.008, 0), (.008, 0), (.009, -.028), (-.009, -.028)], .003, p, 0, back: true).Turn(29).Move(x, y, z));
    var head = Idol(1.06, .98, rock);
    head.Add(Rock(.046, .014, .036, 12, 4, Moss, 0).Soften().Move(-.076, .282, .030), Rock(.030, .044, .012, 12, 9, Moss, 0).Soften().Move(-.082, .080, -.086));
    return m.Add(head.Move(0, -.12, 0).Tip(-9).Move(0, .12, 0).Scale(1.38).Move(0, .580, .016));
  }

  // Those who are carried ------------------------------------------------------------------------------------------------------------------

  /// <summary>Somebody who sits, from the seat at the origin; the neck is .220 higher.</summary>
  private static Mesh Perched(bool crossed = false) {
    var m = Mesh.Of(Lathe(10, _rock, .008, (.080, .010), (.086, .070), (.096, .140), (.080, .190), (.048, .220)).Smooth(false), Skirt(.104, .006, .074, .90, 18), Lei(.092, .182, .036, 10, .022, .012));
    foreach (var s in _sides) {
      if (crossed) m.Add(Tube([(s * .050, .030, .030), (s * .118, .026, .070), (s * -.010, .020, .112)], [.036, .034, .026], _rock, 7).Smooth(false), Foot(_rock, .60).Turn(s * -112).Move(s * -.040, .004 + (s * .006), .112));
      else m.Add(Tube([(s * .040, .026, .010), (s * .102, .008, .050), (s * .114, -.086, .040)], [.038, .036, .029], _rock, 7).Smooth(false), Foot(_rock, .72).Turn(s * 8).Move(s * .115, -.120, .052));
    }
    return m;
  }

  private static Mesh Rider() {
    // It can't fly, and after today it can't run either.
    Paint fur = Mud.Light, shin = Adobe;
    var m = LongStand(.195, .285);
    V3[] spine = [(0, .180, -.200), (0, .188, -.162), (0, .196, -.092), (0, .200, -.012), (0, .212, .052), (0, .240, .104), (0, .262, .146), (0, .262, .186), (0, .258, .204)];
    m.Add(Tube(spine, [.012, .066, .106, .106, .082, .056, .052, .038, .016], fur, 10));
    var dice = new Dice(6);
    for (var row = 0; row < 4; row++) {
      for (var i = 0; i < 7; i++) {
        var a = -108 + (i * 36) + (row % 2 * 18);
        var r = row is 1 or 2 ? .104 : .082;
        m.Add(Hull((i + row) % 3 == 0 ? Mud : (i + row) % 3 == 1 ? Clay : fur, 0, (-.017, -.004, .024), (.017, -.004, .024), (0, .008, .010), (0, .002 + dice.Range(0, .006), -.056)).Move(0, r, 0).Roll(-a).Move(0, .196, -.142 + (row * .052)));
      }
    }
    foreach (var s in _sides) {
      // Knees out, toes in.
      V3 hip = (s * .058, .136, -.020), knee = (s * .116, .104, .020), foot = (s * .078, .052, -.010);
      m.Add(Tube([hip, knee], [.042, .020], fur, 7), Ball(.0205, shin, 7, 5).Move(knee), Tube([knee, foot], [.0165, .0150], shin, 7));
      foreach (var a in (double[])[-44, -14, 16]) m.Add(Hull(shin, 0, (-.009, -.010, -.010), (.009, -.010, -.010), (0, .010, -.006), (-.005, -.010, .046), (.005, -.010, .046), (0, -.002, .042)).Turn(a * s).Move(foot));
      m.Add(Ball(.0225, Snow, 10, 7).Move(s * .037, .284, .168), Ball(.0105, Ink, 8, 5).Scale(.6, 1, 1).Turn(s * -28).Move(s * .0530, .285, .1800), Ball(.0034, Snow.Edge, 4, 3).Move(s * .0590, .291, .1840));
      m.Add(Tube(Curve(2, (0, .256 + (s * .006), .196), (0, .240 + (s * .012), .262), (0, .176 + (s * .014), .322)), [.0140, .0120, .0098, .0070, .0030], s > 0 ? Cream : Cream.Shade, 6));
      m.Add(Lathe(5, Ice, 0, (0, -.012), (.0070, -.002), (0, .016)).Roll(s * -40).Move(s * .078, .330, .160), Lathe(5, Ice, 0, (0, -.010), (.0060, -.002), (0, .013)).Roll(s * -70).Move(s * .092, .290, .176));
      m.Add(Tube(Curve(2, (.098, .392, .046), (.070 + (s * .020), .330, .086), (s * .048, .256, .104)), [.0042], Walnut, 4));
    }
    m.Add(Torus(.0570, .0085, Tint, 12, 5).Tip(58).Move(0, .238, .102));
    m.Add(Twin(Tint, .008, (.114, .206, -.134), (.114, .206, .000), (.084, .286, -.134), (.082, .286, .000), (.040, .308, -.134), (.040, .308, .000)).Stencil(p => Math.Abs(p.X) < .075 ? -1 : .0055 - Math.Abs(p.Y - .228 - (Math.Abs((((p.Z + 10) / .0335) % 1) - .5) * .036)), _ => Cream));
    m.Add(Perched().Move(0, .300, -.070));
    V3 right = (-.172, .400, .030), left = (.092, .390, .040);
    return m.Add(Arm((-.088, .470, -.066), right, r: .031), Arm((.088, .470, -.066), left, r: .031), Toothed(.66, .32).Tip(12).Roll(6).Move(right));
  }

  /// <summary>One hand of a crab, from the wrist at the origin upwards, the thumb towards +X.</summary>
  private static Mesh Pincer(Paint shell) => Mesh.Of(
    Hull(shell, .008, (-.020, -.004, -.016), (.020, -.004, -.016), (-.020, -.004, .016), (.020, -.004, .016), (-.054, .052, -.026), (.046, .050, -.026), (-.054, .052, .026), (.046, .050, .026), (-.044, .092, -.020), (.030, .080, -.020), (-.044, .092, .020), (.030, .080, .020)),
    Tube(Curve(2, (-.030, .078, 0), (-.054, .128, 0), (-.012, .178, 0)), [.026, .025, .021, .013, .002], shell, 6).Smooth(false).Repaint((c, _, p) => c.Y > .142 ? Cream : p), Tube(Curve(2, (.028, .064, 0), (.060, .106, 0), (.030, .156, 0)), [.021, .020, .016, .011, .002], shell, 6).Smooth(false).Repaint((c, _, p) => c.Y > .126 ? Cream : p));

  private static Mesh Knight() {
    // The enemy is over there. The crab knows. This is how it gets there.
    Paint shell = Clay.Light;
    var m = LongStand(.240, .300);
    var crab = Mesh.Of(Twin(shell, .012, (.110, .084, -.084), (.142, .124, -.050), (.134, .120, .050), (.080, .086, .090), (.118, .190, -.066), (.114, .186, .040), (.066, .160, .104)),
      Twin(Cream, .005, (.154, .138, -.074), (.148, .134, .052), (.066, .158, .117), (.146, .160, -.076), (.140, .156, .052), (.064, .182, .114)),
      Twin(Tint, .010, (.149, .152, -.071), (.143, .148, .049), (.125, .212, -.078), (.119, .208, .044), (.066, .256, -.064), (.062, .250, .032), (.064, .172, .112), (.050, .224, .090)));
    foreach (var s in _sides) {
      foreach (var (z, far, up) in ((double, double, double)[])[(-.052, -.012, .000), (-.006, .000, .012), (.040, .022, .000)]) crab.Add(Tube([(s * .108, .122, z), (s * .184, .168 + up, z + far), (s * .224, .100, z + (far * 1.6)), (s * .232, .042, z + (far * 1.8))], [.027, .023, .016, .003], shell, 6).Smooth(false).Repaint((c, _, p) => c.Y < .100 ? Clay.Shade : p));
      crab.Add(Tube([(s * .044, .196, .092), (s * .074, .256, .142)], [.0110, .0095], shell, 6), Ball(.0255, Cream, 10, 7).Move(s * .077, .274, .150), Ball(.0140, Ink, 8, 5).Scale(1, 1.25, .6).Turn(-30).Move((s * .077) - .0110, .275, .1695), Ball(.0044, Snow.Edge, 5, 4).Move((s * .077) - .0110, .283, .1780));
      V3 wrist = (s * .148, .136, .142);
      crab.Add(Tube([(s * .094, .112, .070), (s * .152, .102, .106), wrist], [.028, .026, .022], shell, 7).Smooth(false), Pincer(shell).Scale(s < 0 ? 1.06 : .88).Scale(-s, 1, 1).Outward().Roll(s * -16).Tip(26).Move(wrist));
      // War paint, two strokes on either side of the only thing that it finds funny.
      foreach (var (x, y) in ((double, double)[])[(.030, .204), (.044, .190)]) crab.Add(Stroke(.0060, Cream, 2, (s * x, y + .012, .1010), (s * (x + .024), y + .008, .0900), (s * (x + .048), y - .006, .0760)));
    }
    crab.Add(Stroke(.0055, Ink, 3, (-.034, .128, .1000), (0, .120, .1050), (.034, .128, .1000)));
    m.Add(crab.Turn(38).Move(-.006, 0, -.024));
    // He has no knees to speak of, but sitting down is his strong point.
    m.Add(Lathe(12, Straw, .003, (.106, .240), (.110, .252, Sand), (.104, .264)).Smooth(false).Move(0, 0, -.052), Perched(crossed: true).Move(0, .262, -.052));
    V3 right = (-.164, .376, .062), left = (.118, .352, .060);
    return m.Add(Arm((-.088, .432, -.048), right, r: .032), Arm((.088, .432, -.048), left, r: .032), Lance(Cream).Tip(22).Roll(5).Move(right), Tube(Curve(2, left, (.106, .300, .084), (.070, .240, .070)), [.0045], Walnut, 4));
  }

  private static Mesh Catapult() {
    // How do stones get from one end of the island to the other? Rollers. And how do they get to the next island?
    var m = new Mesh();
    foreach (var z in (double[])[-.180, -.062, .062, .180]) m.Add(Lathe(9, Oak, .003, (.034, -.170, Birch), (.038, -.160, Oak), (.038, .160, Birch), (.034, .170, Birch)).Smooth(false).Turn(z * 200).Roll(90).Move(0, .038, z));
    foreach (var s in _sides) {
      m.Add(Hull(Walnut, .008, (s * .078, .078, -.236), (s * .118, .078, -.236), (s * .078, .078, .196), (s * .118, .078, .196), (s * .078, .120, -.236), (s * .118, .120, -.236), (s * .078, .150, .250), (s * .118, .150, .250), (s * .078, .110, .246), (s * .118, .110, .246)));
      m.Add(Tube((s * .096, .112, .096), (s * .022, .322, .070), .0165, Birch, 6), Tube((s * .096, .112, -.040), (s * .022, .322, .052), .0165, Birch, 6));
      m.Add(Layer([(-.150, .112), (.120, .112), (.120, .066), (.075, .040), (.030, .066), (-.015, .040), (-.060, .066), (-.105, .040), (-.150, .066)], .008, Tint, 0, back: true).Turn(s * 90).Move(s * .1175, 0, 0), Layer([(-.148, .102), (.118, .102), (.118, .092), (-.148, .092)], .0095, Cream, 0).Turn(s * 90).Move(s * .1175, 0, 0));
    }
    foreach (var z in (double[])[-.206, -.020, .150]) m.Add(Block(.252, .030, .046, Oak, .006).Move(0, .126, z));
    m.Add(Tube([(-.052, .330, .060), (.052, .330, .060)], [.018], Walnut, 7), Torus(.030, .008, Straw, 10, 5).Tip(66).Move(0, .345, .062));
    V3[] trunk = Curve(4, (0, .110, .166), (0, .230, .140), (0, .368, .040), (0, .452, -.120));
    m.Add(Palm(trunk, .038, .190, [66, 104, 142, 180, 218, 256, 294], 0), Rock(.062, .030, .056, 14, 7, Mud, .004).Move(0, .136, .164));
    // The volunteer. He has asked for the seat by the window.
    var seat = Mesh.Of(Lathe(10, Straw, 0, (.050, -.030, Straw.Shade), (.074, .000, Straw), (.080, .026, Sand), (.070, .028, Straw.Shade), (.050, .002)).Smooth(false), Little().Scale(.52).Move(0, .010, 0), Lei(.054, .016, .034, 9, 0, 0));
    m.Add(seat.Tip(-20).Move(0, .488, -.150));
    m.Add(Tube([(0, .440, -.150), (0, .150, -.226)], [.0060], Straw, 5), Lathe(8, Walnut, .003, (.022, -.080), (.022, .080)).Roll(90).Move(0, .150, -.226), Torus(.024, .008, Straw, 9, 5).Roll(90).Move(0, .150, -.226));
    foreach (var s in _sides) m.Add(Block(.014, .060, .034, Birch, .003).Move(s * .076, .148, -.226), Block(.010, .090, .012, Oak, .002).Tip(s * 34).Move(s * .092, .150, -.226));
    return m.Add(Flag(.34, .15, .095).Move(.104, .134, -.200));
  }

  // Afloat ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>At the helm, and not going to discuss it. The neck is at .330 times the size.</summary>
  private static Mesh Mate(V3 right, V3 left, double k = .64) => Mesh.Of(Lathe(10, _rock, .008, (.104, .010), (.106, .150), (.120, .250), (.096, .310), (.056, .332)).Smooth(false), Skirt(.132, .010, .136, .88, 18), Lei(.110, .286, .046, 10, .034, .016),
    Arm((-.104, .278, 0), right, r: .036), Arm((.104, .278, 0), left, r: .036)).Scale(k);

  private static readonly V3 _steer = (.108, .190, .110);
  private static V3 Mirrored(V3 at) => at with { X = -at.X };

  /// <summary>How a raft lies in the water when somebody made of stone stands on one corner: some degrees to the side, and some to the front.</summary>
  private static readonly (double Roll, double Tip) _list = (7, 4);
  private static V3 At(V3 p, (double Roll, double Tip) list) => p.Rotate((0, 0, 1), list.Roll).Rotate((1, 0, 0), list.Tip);

  /// <summary>
  /// The sail of the islands, a claw between two bent spars: in the plane of the picture, opening to +X, the lower end at the origin.
  /// </summary>
  private static Mesh Claw(double h, Paint? cloth = null, Paint? paint = null, bool torn = false) {
    (double X, double Y)[] mast = [(0, 0), (.050, .150), (.062, .310), (.030, .470)], boom = [(0, 0), (.135, .075), (.250, .215), (.330, .395)];
    (double, double)[] top = torn ? [(.060, .400), (.084, .418), (.110, .352), (.140, .378), (.166, .330), (.200, .366), (.232, .330), (.280, .374)] : [(.078, .392), (.140, .348), (.215, .340), (.280, .362)];
    var k = h / .47;
    var m = Plate([.. ((double X, double Y)[])[.. mast, .. top, .. boom.Skip(1).Reverse()]], .014, cloth ?? Tint, .003);
    // Teeth, as on everything that has to look dangerous out here.
    foreach (var (far, n, from, to, w, tall) in ((double, int, double, double, double, double)[])[(.196, 4, 19, 51, .0180, .052), (.318, 5, 15.5, 47.5, .0215, -.056)]) {
      for (var i = 0; i < n; i++) {
        var a = from + ((to - from) * i / (n - 1));
        var (sin, cos) = Math.SinCos(a * Math.PI / 180);
        m.Add(Plate([(-w, 0), (w, 0), (0, tall)], .0205, paint ?? Cream, 0).Roll(-a).Move(sin * far, cos * far, 0));
      }
    }
    foreach (var spar in ((double X, double Y)[][])[mast, boom]) m.Add(Tube(Curve(2, [.. spar.Select(p => new V3(p.X, p.Y, 0)), new V3(spar[^1].X + ((spar[^1].X - spar[^2].X) * .12), spar[^1].Y + ((spar[^1].Y - spar[^2].Y) * .12), 0)]), [.0105, .0105, .0105, .0105, .0100, .0095, .0090, .0080, .0070], Walnut, 6));
    return m.Scale(k).Wind(p => Math.Clamp(p.Y, 0, 1) * .30);
  }

  private static double Beam(double t, double wide) => wide * Math.Pow(Math.Max(.04, 1 - Math.Pow(Math.Abs(t), 2.8)), .75);

  /// <summary>A slim hull that goes up at both ends, along Z, the water at 0.</summary>
  private static Mesh Hollow(double length, double wide, double rim, double rise, Paint? side = null) =>
    Dugout(length, t => (Beam(t, wide), rim + (rise * Math.Pow(Math.Abs(t), 3.2)), -.052 + (.046 * Math.Pow(Math.Abs(t), 2.4))), side ?? Oak, Tint, Birch, .013, .42, 12, 8);

  /// <summary>A row of teeth along the sides of such a hull, some way under its rim.</summary>
  private static Mesh Along(double length, double wide, double rim, double rise, double tall, int n = 11) {
    var m = new Mesh();
    for (var i = 0; i < n; i++) {
      var t = ((i + .5) / n * 1.5) - .75;
      double z = t * length / 2, w = Beam(t, wide), y = rim + (rise * Math.Pow(Math.Abs(t), 3.2)) - .010, step = .75 * length / n;
      var turn = Math.Atan2(Beam(t - .02, wide) - Beam(t + .02, wide), .02 * length) * 180 / Math.PI;
      foreach (var s in _sides) m.Add(Layer([(-step * .5, 0), (step * .5, 0), (0, -tall)], .0050, i % 2 == 0 ? Cream : Tint, 0, back: true).Tip(7).Turn(s * (90 - turn)).Move(s * (w + .0005), y, z));
    }
    return m;
  }

  private static Mesh Raft() {
    // Stones can't swim. Nobody has had the heart to tell this one, but the raft is trying.
    var m = new Mesh();
    for (var i = -2; i <= 2; i++) {
      var l = i % 2 == 0 ? .235 : .215;
      V3[] path = [(i * .080, .046, -l - .020), (i * .080, .020, -l + .030), (i * .080, .008, -l * .4), (i * .080, .008, l * .4), (i * .080, .020, l - .030), (i * .080, .054, l + .020)];
      m.Add(Tube(path, [.012, .035, .043, .043, .035, .012], i % 2 == 0 ? Straw : Sand, 8).Smooth(false));
      foreach (var z in (double[])[-.130, 0, .130]) m.Add(Lathe(8, Tint, 0, (.034, -.012), (z == 0 ? .0465 : .0435, -.009), (z == 0 ? .0465 : .0435, .009), (.034, .012)).Open().Smooth(false).Tip(90).Move(i * .080, z == 0 ? .008 : .011, z));
    }
    foreach (var z in (double[])[-.165, .165]) m.Add(Block(.400, .020, .030, Walnut, .005).Move(0, .050, z));
    m.Add(Units.Mast(.525).Move(.040, .021, -.120), Units.Yard(.33).Move(.040, .516, -.110), Units.Yard(.29, .009).Move(.040, .216, -.110), Units.Sail(.30, .290, .050, Tint).Repaint((c, _, p) => c.Y is < .045 or > .240 ? Cream : ((int)Math.Floor((c.X / .150 + 1) * 4) + (int)Math.Floor(c.Y / .058)) % 2 == 0 ? Tint.Light : p).Move(.040, .222, -.100), Pennant(.12, .07).Move(.046, .546, -.120));
    V3 right = (-.140, .206, .100);
    m.Add(Mate(right, _steer, .58).Move(-.062, .054, .070), Paddle(.150).Scale(.80).Roll(180).Tip(8).Roll(-14).Move((right * .58) + new V3(-.062, .140, .070)));
    // Everything else is on the other side.
    m.Add(Lathe(9, Oak, .003, (.050, 0, Oak), (.060, .030, Tint), (.060, .040, Oak), (.064, .062, Oak.Shade), (.052, .060)).Smooth(false).Move(.130, .046, -.040));
    foreach (var (x, y, z, turn) in ((double, double, double, double)[])[(.106, .112, -.026, 20), (.152, .112, -.040, 60), (.128, .114, -.070, 10), (.130, .150, -.044, 38)]) m.Add(Coconut(.027).Turn(turn).Move(x, y, z));
    m.Add(Gull(.95).Turn(30).Move(.150, .058, .150));
    return m.Map(p => At(p, _list));
  }

  /// <summary>Along Z, the nose towards +Z, the water at 0. It's here for the fish.</summary>
  private static Mesh Dolphin(double l) {
    Paint skin = Iron.Light;
    V3[] path = Curve(3, (0, -.080, -.47), (0, .020, -.30), (0, .090, -.02), (0, .070, .26), (0, .020, .42));
    double[] r = [.014, .022, .034, .050, .066, .080, .090, .094, .093, .088, .076, .056, .028];
    var m = Tube(path, r, skin, 10).Stencil(p => .052 - p.Y - (Math.Abs(p.Z) * .16), _ => Cream);
    m.Add(Tube([(0, .030, .380), (0, .012, .450), (0, -.004, .530)], [.046, .030, .016], skin, 8).Stencil(p => .012 - p.Y - ((p.Z - .4) * .12), _ => Cream), Hull(skin.Shade, .006, (-.012, .150, -.090), (.012, .150, -.090), (-.012, .164, .050), (.012, .164, .050), (0, .272, -.120), (0, .250, -.080)));
    foreach (var s in _sides) m.Add(Hull(skin.Shade, .004, (0, -.070, -.440), (0, -.084, -.480), (s * .110, -.100, -.560), (s * .140, -.106, -.530), (s * .040, -.080, -.450), (0, -.096, -.460)), Hull(skin.Shade, .004, (s * .070, .020, .110), (s * .070, .000, .060), (s * .180, -.040, -.010), (s * .160, -.044, -.040), (s * .080, .030, .050)), Ball(.0150, Ink, 7, 5).Move(s * .068, .072, .316), Ball(.0052, Snow.Edge, 4, 3).Move(s * .080, .082, .322), Tube([(s * .018, .000, .528), (s * .040, .010, .440), (s * .068, .040, .366)], [.0045], Ink, 4));
    return m.Scale(l);
  }

  private static Mesh Scout() {
    // Every boat of this kind has a second hull. This one is a volunteer.
    const double x = .056, d = -.158;
    var m = Mesh.Of(Hollow(.68, .062, .078, .090).Move(x, 0, 0), Dolphin(.44).Move(d, .006, .030));
    foreach (var z in (double[])[-.070, .070]) m.Add(Tube(Curve(3, (x + .062, .088, z), (-.010, .124, z), (-.100, .116, z + .010), (d, .060, z + .016)), [.0085], Birch, 6), Lathe(10, Tint, 0, (.012, -.011), (.0475, -.007), (.0475, .007), (.012, .011)).Open().Smooth(false).Tip(z > 0 ? 100 : 78).Move(d, .044, z + .016));
    foreach (var z in (double[])[-.190, .160]) m.Add(Block(.098, .010, .034, Birch.Shade, .002).Move(x, .068, z));
    m.Add(Along(.68, .062, .078, .090, .034).Move(x, 0, 0));
    m.Add(Peg(.012, .470, Walnut, .003, 7).Move(x, .030, -.100), Claw(.50).Turn(62).Move(x, .150, -.072), Pennant(.15, .07).Turn(35).Move(x + .004, .664, -.100), Tube((x, .440, -.100), (x, .740, -.100), .0075, Walnut, 6), Ball(.013, Brass, 7, 5).Move(x, .742, -.100));
    return m.Add(Mate(Mirrored(_steer), _steer, .62).Move(x, .078, .050), Bloom(.030, Cream, Gold).Tip(-60).Move(x, .172, .318));
  }

  private static Mesh Rammer() {
    // A hammer with a shark behind it.
    Paint skin = Iron;
    var m = Units.Boat(.66, .138, .110, skin, Tint, .05, .04).Repaint((c, n, p) => n.Y < -.35 ? Cream : p);
    m.Add(Twin(skin, .012, (.186, .046, .336), (.190, .058, .388), (.176, .080, .340), (.180, .080, .378), (.070, .026, .292), (.066, .118, .284), (.066, .036, .424), (.060, .084, .412)), Twin(Cream, .006, (.150, .022, .336), (.150, .024, .384), (.176, .048, .340), (.176, .048, .380), (.066, .006, .286), (.056, .014, .404)), Twin(skin, .012, (.110, .114, .190), (.112, .006, .190), (.064, .128, .310), (.068, .008, .330)));
    foreach (var s in _sides) {
      m.Add(Ball(.0260, skin, 10, 6).Scale(.8, 1, 1).Move(s * .1820, .064, .362), Lathe(10, Snow, 0, (.0225, 0), (.0200, .007), (.0120, .0085, Ink), (0, .0095)).Tip(90).Turn(s * 62).Move(s * .1980, .066, .372), Drop(.0075, Ink, 6, 1).Turn(s * 12).Move(s * .092, .052, .4105));
      for (var i = 0; i < 3; i++) m.Add(Block(.004, .046, .009, Ink, 0).Tip(-14).Turn(s * -20).Move(s * (.1000 + (i * .0052)), .058, .236 - (i * .024)));
    }
    m.Add(Hull(Ink, 0, (-.056, .034, .4180), (.056, .034, .4180), (-.046, .004, .4080), (.046, .004, .4080), (-.056, .034, .390), (.056, .034, .390), (-.046, .004, .380), (.046, .004, .380)));
    for (var i = -2; i <= 2; i++) m.Add(Hull(Cream.Light, 0, (-.010, 0, -.002), (.010, 0, -.002), (-.010, 0, .004), (.010, 0, .004), (0, -.021, 0)).Move(i * .0215, .036, .4190));
    foreach (var s in _sides) m.Add(Hull(Cream.Light, 0, (-.009, 0, -.002), (.009, 0, -.002), (-.009, 0, .004), (.009, 0, .004), (0, .016, 0)).Move(s * .012, .005, .4090));
    // The rest of the shark.
    m.Add(Hull(skin, .007, (-.012, .100, -.150), (.012, .100, -.150), (-.012, .100, -.240), (.012, .100, -.240), (0, .240, -.252), (0, .226, -.222)), Plate([(-.330, .060), (-.360, .190), (-.392, .300), (-.420, .290), (-.404, .160), (-.396, .080), (-.424, -.010), (-.402, -.022), (-.340, .010)], .018, skin, .006).Turn(-90));
    m.Add(Units.Mast(.52, .017).Move(0, .09, -.105), Units.Yard(.36).Move(0, .570, -.092), Jaws(.34, .270, .056).Move(0, .290, -.084), Pennant(.16, .08).Move(.006, .620, -.105));
    for (var i = 0; i < 3; i++) {
      foreach (var s in _sides) {
        var z = -.140 + (i * .105);
        m.Add(Tube((s * .100, .150, z + .040), (s * .262, -.018, z - .004), .0080, Birch, 5), Plate([(-.010, 0), (.010, 0), (.026, -.040), (.020, -.080), (0, -.092), (-.020, -.080), (-.026, -.040)], .010, Tint, .003).Turn(90).Roll(s * -44).Tip(12).Move(s * .254, -.006, z - .002));
      }
    }
    return m.Add(Mate(Mirrored(_steer), _steer, .66).Move(0, .100, .092));
  }

  /// <summary>Square, with two rows of teeth across it.</summary>
  private static Mesh Jaws(double w, double h, double belly, int teeth = 6) {
    var m = Units.Sail(w, h, belly, Tint);
    for (var i = 0; i < teeth; i++) {
      foreach (var s in _sides) {
        double u = ((i + .5) / teeth * 1.8) - .9, v = .50 + (s * .17);
        double Bulge(double vv) => belly * (1 - (u * u * .85)) * Math.Sin(Math.PI * ((vv * .86) + .07));
        m.Add(Layer([(-w * .064, s * h * .06), (w * .064, s * h * .06), (0, -s * h * .10)], .0080, Cream, 0, back: true).Tip((Bulge(v + .1) - Bulge(v - .1)) / (.2 * h) * 57).Turn(u * belly * 640).Move(u * w * .5 * (1 - (.12 * v)), (v * h) - (.035 * h * (1 - v) * (1 - (u * u))), Bulge(v) - .0010).Wind(_ => .20));
      }
    }
    return m;
  }

  /// <summary>A sea snail's old house, point down and mouth up, with one lip larger than the other. Whoever blows into the point has to be made of stone.</summary>
  private static Mesh Conch() {
    var m = Lathe(12, Cream, 0, (.005, -.236, Cream.Shade), (.024, -.196, Tint), (.021, -.186, Cream), (.044, -.146, Tint), (.039, -.134, Cream), (.070, -.090, Tint), (.064, -.074, Cream), (.106, -.010, Cream.Light), (.104, .030, Tint), (.094, .066, Cream), (.094, .110, Cream.Light), (.108, .142, Blossom), (.090, .148, Rose), (.066, .080, Rose.Shade), (.050, .020, Ink), (0, .016)).Smooth(false);
    for (var i = 0; i < 6; i++) m.Add(Cone(.020, .050, Cream.Light, 5).Tip(62).Move(0, -.006, .092).Turn((i * 60) + 30));
    return m.Map(p => p.Y < .06 ? p : p + new V3(-Math.Pow((p.Y - .06) / .088, 2) * Math.Max(0, (-p.X + (p.Z * .5)) / .11) * .070, 0, 0));
  }

  private static Mesh Bomber() {
    // One of them blows in at one end, and a coconut comes out at the other. The rest is mathematics.
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Mesh.Of(Hollow(.64, .064, .074, .062), Along(.64, .064, .074, .062, .034, 9)).Move(s * .124, 0, -.010));
    for (var i = 0; i < 10; i++) m.Add(Block(.330, .018, .036, i % 2 == 0 ? Birch : Oak.Light, .004).Move(i % 3 * .003, .094, -.258 + (i * .046)));
    foreach (var s in _sides) m.Add(Block(.020, .016, .440, Walnut, .004).Move(s * .140, .110, -.050));
    foreach (var s in _sides) m.Add(Hull(Walnut, .006, (s * .070, .102, .000), (s * .098, .102, .000), (s * .070, .102, .130), (s * .098, .102, .130), (s * .082, .200, .040), (s * .102, .200, .040), (s * .082, .200, .096), (s * .102, .200, .096)).Turn(-24).Move(-.016, 0, .046));
    m.Add(Mesh.Of(Conch(), Coconut(.064).Tip(-90).Move(-.010, .092, .004)).Tip(44).Turn(-24).Move(-.026, .246, .106));
    foreach (var (x, y, z, turn) in ((double, double, double, double)[])[(-.128, .134, -.106, 20), (-.076, .134, -.122, 60), (-.112, .134, -.162, -20), (-.102, .176, -.130, 30)]) m.Add(Coconut(.031).Turn(turn).Move(x, y, z));
    m.Add(Units.Mast(.50, .016).Move(-.020, .10, -.262), Units.Yard(.32).Move(-.020, .556, -.250), Units.Sail(.30, .270, .040, Tint, (_, v) => v is > .36 and < .62).Move(-.020, .280, -.242), Pennant(.15, .075).Move(-.014, .606, -.262));
    // Hands over his ears. There is a lot of ear.
    return m.Add(Mate((-.150, .424, .004), (.150, .424, .004), .66).Move(.092, .134, -.076));
  }

  private static Mesh Juggernaut() {
    // Two boats, one house, and the whole family. The anchor is an uncle.
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Mesh.Of(Hollow(.88, .084, .100, .150), Along(.88, .084, .100, .150, .044, 11)).Move(s * .150, 0, 0), Little(bust: true).Scale(.36).Tip(-4).Turn(s * 6).Move(s * .150, .250, .404));
      m.Add(Tube(Curve(3, (s * .150, .200, -.420), (s * .150, .290, -.452), (s * .150, .330, -.420), (s * .150, .300, -.396)), [.024, .022, .020, .018, .016, .014, .012, .010, .007, .003], Oak, 6));
    }
    for (var i = 0; i < 12; i++) m.Add(Block(.400, .022, .046, i % 2 == 0 ? Birch : Oak.Light, .005).Move(i % 3 * .003, .128, -.330 + (i * .052)));
    m.Add(Box(.236, .104, .180, Birch.Light, .005).Move(0, .136, .064));
    foreach (var x in (double[])[-.100, -.040, .040, .100]) m.Add(Block(.012, .104, .010, Walnut, 0).Move(x, .188, .1560));
    foreach (var z in (double[])[.000, .128]) m.Add(Block(.010, .104, .012, Walnut, 0).Move(.1200, .188, z));
    m.Add(Cities.Arch(.050, .080, GlowWindow, Walnut).Move(0, .140, .1550), Cities.Pane(.040, .040, null, Walnut).Turn(90).Move(.1190, .192, .064), Cities.Pane(.040, .040, null, Walnut).Turn(-90).Move(-.1190, .192, .064));
    foreach (var (r0, y0, r1, y1) in ((double, double, double, double)[])[(.244, .222, .130, .286), (.164, .272, .080, .336)]) m.Add(Hem(r0, y0, r1, y1, whole: true).Scale(1, 1, .84).Move(0, 0, .064));
    // The bridge, with a view over the roof.
    m.Add(Box(.200, .200, .130, Oak, .008).Move(0, .136, -.140), Box(.228, .018, .156, Tint, .005).Move(0, .334, -.140), Mate(Mirrored(_steer), _steer, .74).Move(0, .352, -.140));
    foreach (var y in (double[])[.200, .270]) m.Add(Block(.206, .010, .136, Walnut, .002).Move(0, y, -.140));
    m.Add(Peg(.020, .640, Walnut, .004, 8).Move(0, .110, -.286), Claw(.54).Scale(-1, 1, 1).Outward().Turn(-14).Move(.012, .270, -.268), Claw(.46, Cream, Tint).Turn(14).Move(.004, .250, -.268), Pennant(.17, .085).Move(.006, .690, -.286), Ball(.022, Brass, 8, 5).Move(0, .756, -.286));
    // Fresh flowers from bow to bow, whatever the weather.
    V3[] rope = Curve(3, (-.128, .262, .430), (-.050, .222, .446), (.050, .222, .446), (.128, .262, .430));
    m.Add(Tube(rope, [.0040], Straw, 4));
    for (var i = 1; i < 9; i++) m.Add(Bloom(.036, i % 2 == 0 ? Cream : Tint.Light, Gold).Tip(-10).Move(rope[i] + new V3(0, -.004, .004 + (i % 2 * .003))));
    foreach (var s in _sides) m.Add(Peg(.0085, .130, Walnut, 0, 6).Move(s * .150, .132, .230), Lathe(7, Oak, .001, (.010, .258), (.020, .280)).Move(s * .150, 0, .230), Rock(.017, .028, .017, 10, 3, GlowFire, 0).Move(s * .150, .296, .230));
    foreach (var (x, y, z, turn) in ((double, double, double, double)[])[(-.040, .164, .204, 20), (.022, .164, .210, 60), (-.010, .208, .206, -20)]) m.Add(Coconut(.029).Turn(turn).Move(x, y, z));
    return m.Add(Tube([(.186, .136, .170), (.246, .184, .170), (.276, .176, .170), (.276, .140, .170)], [.0055], Straw, 5), Little().Scale(.29).Turn(58).Move(.276, .032, .170));
  }

  private static Mesh Dinghy() {
    // The other half was lunch.
    var m = Lathe(12, Walnut, 0, (.050, -.050), (.110, -.030), (.148, .016), (.152, .064, Cream), (.146, .072, Cream), (.128, .070, Cream.Light), (.110, .030), (0, .020)).Whittle(.0035, 3).Repaint((c, n, p) => p.Ramp == Walnut.Ramp && (int)Math.Floor((Math.Atan2(c.X, c.Z) * 4) + 20) % 3 == 0 ? Mud : p);
    m.Add(Buried(.86, .026, .028).Move(0, 0, -.006), Gull(.95).Turn(-32).Move(0, .3185, -.018), Lei(.112, .080, .036, 11, 0, 0));
    foreach (var s in _sides) {
      V3 hand = (s * .176, .140, .070);
      m.Add(Arm((s * .092, .092, .010), hand, r: .026, cuff: Tint), Mesh.Of(Tube((0, .080, 0), (0, -.150, 0), .0080, Birch, 6), Plate([(-.010, 0), (.010, 0), (.030, -.040), (.026, -.086), (0, -.100), (-.026, -.086), (-.030, -.040)], .012, Oak, .004).Lift(-.140)).Turn(90).Roll(s * 48).Tip(8).Move(hand));
    }
    return m;
  }

  private static Mesh Pirate() {
    // From far away one sees a black sail. From below one sees a manta. Nobody has seen it from the side twice.
    Paint skin = Ink;
    var m = Mesh.Of(Twin(skin, .012, (.030, .044, -.250), (.120, .060, -.120), (.140, .062, .040), (.090, .054, .170), (.060, .100, -.120), (.066, .106, .060), (.040, .080, .170), (.110, -.030, -.060), (.090, -.034, .100), (.020, -.020, -.220), (.060, .000, .180)));
    foreach (var s in _sides) {
      m.Add(Hull(skin, .006, (s * .100, .066, -.110), (s * .110, .066, .080), (s * .100, .010, -.100), (s * .110, .006, .080), (s * .220, .076, -.090), (s * .216, .076, .030), (s * .220, .050, -.086), (s * .216, .050, .026)), Hull(skin, .004, (s * .212, .078, -.092), (s * .208, .078, .030), (s * .212, .052, -.088), (s * .208, .052, .024), (s * .300, .034, -.112), (s * .296, .030, -.080)));
      m.Add(Hull(skin.Light, .004, (s * .046, .034, .160), (s * .086, .034, .150), (s * .046, .066, .160), (s * .086, .062, .150), (s * .056, .010, .262), (s * .074, .012, .256), (s * .054, .034, .268), (s * .074, .034, .262)), Lathe(8, Snow, 0, (.0150, 0), (.0130, .005), (.0070, .0060, Ink), (0, .007)).Tip(90).Turn(s * 62).Move(s * .0905, .040, .1510));
      m.Add(Hull(Tint, .003, (s * .112, .060, .056), (s * .112, .060, -.020), (s * .206, .066, .014), (s * .208, .066, -.030), (s * .112, .0725, .056), (s * .112, .0725, -.020), (s * .206, .0805, .014), (s * .208, .0805, -.030)), Hull(Tint.Light, .002, (s * .112, .060, -.036), (s * .112, .060, -.070), (s * .206, .066, -.044), (s * .206, .066, -.062), (s * .112, .0725, -.036), (s * .112, .0725, -.070), (s * .206, .0805, -.044), (s * .206, .0805, -.062)));
    }
    m.Add(Tube(Curve(3, (0, .044, -.230), (0, .040, -.310), (.020, .060, -.370)), [.020, .016, .013, .010, .007, .005, .002], skin, 6), Hull(Crimson.Shade, 0, (-.040, .030, .1830), (.040, .030, .1830), (-.030, .006, .1800), (.030, .006, .1800), (0, .02, .170)));
    for (var i = -2; i <= 2; i++) m.Add(Hull(Cream, 0, (-.007, 0, -.002), (.007, 0, -.002), (-.007, 0, .003), (.007, 0, .003), (0, -.014, 0)).Move(i * .0150, .032, .1850));
    m.Add(Lathe(12, Walnut, .004, (.084, .096), (.088, .110)).Smooth(false).Scale(1, 1, 1.25).Move(0, 0, -.030));
    m.Add(Peg(.015, .560, Walnut, .004, 7).Move(0, .100, -.120), Claw(.54, Ink, Tint, torn: true).Turn(58).Move(.004, .176, -.108), Pennant(.16, .08).Move(.006, .664, -.120), Ball(.017, Brass, 8, 5).Move(0, .666, -.120));
    // The captain. Rumor has it that he fell overboard with everybody's treasure, and walked home with it.
    var captain = Mesh.Of(Buried(.62, -.012, .002), Hull(Ink, 0, (.018, .134, .062), (.054, .140, .058), (.022, .098, .058), (.050, .100, .054), (.036, .116, .066)));
    return m.Add(captain.Move(0, .108, .026), Block(.072, .040, .050, Mud, .004).Move(-.004, .130, -.090));
  }

  private static Mesh Explorer() {
    // He walked here. All the way, along the bottom.
    V3 right = (-.186, .216, .112), left = (.170, .226, .112);
    var m = Mesh.Of(Body(.96).Lift(-.042 + .014), Arm((-.108, .290, 0), right, r: .034), Arm((.108, .290, 0), left, r: .034));
    m.Add(Lathe(7, Birch, .002, (.013, -.214), (.012, .100), (.015, .310)).Smooth(false).Whittle(.0025, 6).Tip(-5).Roll(6).Move(right), Conch().Scale(.34).Tip(-24).Roll(30).Move(right + new V3(-.036, .336, -.028)));
    // The way, as far as it's known: sticks are currents, shells are islands.
    var chart = new Mesh();
    foreach (var x in (double[])[-.058, 0, .058]) chart.Add(Tube((x, -.066, 0), (x * 1.06, .066, 0), .0056, Birch, 5));
    foreach (var y in (double[])[-.050, 0, .050]) chart.Add(Tube((-.074, y, .008), (.074, y, .008), .0056, Oak, 5));
    chart.Add(Tube(Curve(2, (-.066, -.044, .016), (.010, .004, .018), (.070, .044, .016)), [.0046], Cream, 4));
    foreach (var (x, y, p) in ((double, double, Paint)[])[(-.029, 0, Cream), (.032, -.050, Tint), (.058, .050, Cream), (-.058, -.050, Tint), (0, .050, Tint)]) chart.Add(Drop(.0145, p, 7, 1, .7, back: true).Move(x, y, .010));
    m.Add(chart.Tip(-30).Turn(20).Move(left + new V3(.036, .042, -.020)));
    // The provisions followed him by themselves, one way or another.
    var net = new Mesh();
    foreach (var (x, y, z, turn, roll, p) in ((double, double, double, double, double, Paint)[])[(-.040, .030, -.040, 210, 10, Steel), (.046, .040, -.030, 140, -20, Slate), (0, .004, -.066, 180, 4, Terracotta), (-.056, -.044, -.030, 230, -14, Slate), (.050, -.040, -.040, 130, 20, Steel), (0, .078, -.030, 185, 60, Straw), (0, -.070, -.050, 170, -8, Steel)]) {
      var fish = Mesh.Of(Hull(p, 0, (0, 0, .066), (0, .034, .010), (0, -.030, .010), (.021, 0, .014), (-.021, 0, .014), (0, 0, -.044)), Hull(p.Shade, 0, (0, .004, -.036), (0, -.004, -.036), (0, .028, -.074), (0, -.028, -.074), (.004, 0, -.050), (-.004, 0, -.050)));
      foreach (var s in _sides) fish.Add(Drop(.0085, Snow, 6, 1, .6).Tip(-31).Turn(s * 68).Move(s * .0062, .0085, .0335), Drop(.0045, Ink, 5, 1, .5).Tip(-31).Turn(s * 68).Move(s * .0096, .0108, .0349));
      net.Add(fish.Tip(roll).Turn(turn).Move(x, y, z));
    }
    V3[] Loop(Func<double, V3> at) => [.. Enumerable.Range(0, 11).Select(i => at(i % 10 * Math.Tau / 10))];
    foreach (var a in (double[])[0, 45, 90, 135]) net.Add(Sweep(Loop(t => (Math.Sin(t) * .104, Math.Cos(t) * .112, 0)), 4, (_, _) => .0042, Straw).Turn(a));
    foreach (var (y, r) in ((double, double)[])[(-.064, .080), (0, .105), (.064, .080)]) net.Add(Sweep(Loop(t => (Math.Sin(t) * r, y, Math.Cos(t) * r)), 4, (_, _) => .0042, Straw));
    m.Add(net.Move(0, .216, -.178), Torus(.126, .0085, Straw, 14, 5).Scale(1, 1, .96).Roll(-32).Move(0, .240, -.010));
    m.Add(Lathe(10, Tint, .005, (.034, -.110, Cream), (.036, -.076, Tint), (.036, .076, Cream), (.034, .110)).Roll(90).Move(0, .366, -.158));
    // What has come along: weed, a starfish, and somebody who has found a hat.
    var guests = Mesh.Of(Starfish(.036, Terracotta).Roll(12).Turn(58).Move(.104, .150, .060));
    foreach (var (x, z, l, a) in ((double, double, double, double)[])[(-.100, .040, .200, -70), (-.112, -.010, .240, -92), (-.096, -.060, .180, -112), (.092, -.066, .200, 118)]) guests.Add(Hull(Pine.Light, 0, (-.014, 0, 0), (.014, 0, 0), (-.018, -l * .5, .006), (.018, -l * .5, .006), (0, -l, .002), (0, -l * .5, .016), (0, 0, .012)).Turn(a).Move(x, .330, z - .014));
    guests.Add(Ball(.050, Coral, 10, 7).Scale(1, 1.05, 1).Move(0, .462, -.014));
    for (var i = 0; i < 7; i++) guests.Add(Tube([(0, .436, .030), (0, .424, .074), (0, .376, .108), (0, .350 + (i % 2 * .016), .128)], [.018, .015, .011, .003], i % 2 == 0 ? Coral : Coral.Light, 5).Turn((i * 51.4) + 26).Move(0, 0, -.014));
    foreach (var s in _sides) guests.Add(Ball(.0125, Snow, 8, 5).Move(s * .020, .470, .030), Ball(.0068, Ink, 6, 4).Move(s * .021, .470, .0395));
    return m.Add(guests.OnTheHead((0, .344, 0)));
  }

  // At home --------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // The family. There was room for a house between them, so somebody built one. Nobody has said anything against it.
    var m = Mesh.Of(Box(.452, .022, .452, Granite, .006), Box(.416, .016, .416, Granite.Light, .005).Lift(.022));
    const double floor = .038;
    m.Add(Mesh.Of(Lathe(10, _rock, .008, (.110, .000), (.116, .110), (.104, .190), (.076, .236)).Smooth(false), Lei(.100, .206, .040, 11, .020, .014), Idol().Scale(.80).Tip(-5).Lift(.226)).Turn(45).Move(-.106, floor, -.106));
    foreach (var (x, z, turn, k, rock) in ((double, double, double, double, Paint)[])[(-.143, .144, 22, .53, Granite), (.143, -.143, 68, .545, _rock)]) m.Add(Little(rock, bust: true).Scale(k).Move(0, .2 * k, 0).Turn(turn).Move(x, floor, z));
    // The youngest has brought something to stand on, for the picture.
    foreach (var (i, w) in ((int, double)[])[(0, .106), (1, .094), (2, .100)]) m.Add(Box(w, .016, w * .9, i == 1 ? Clay : Oak, .003).Turn(45 + ((i - 1) * 11)).Move(.158, floor + (i * .0162), .158));
    m.Add(Little(Granite, bust: true).Scale(.35).Move(0, .070, 0).Turn(45).Move(.158, floor + .048, .158));
    // Woven walls, and a door for those who bend.
    var hut = Box(.196, .150, .196, Birch, .004);
    foreach (var turned in (double[])[0, 90]) {
      foreach (var x in (double[])[-.092, -.044, .044, .092]) hut.Add(Block(.010, .146, .010, Walnut, 0).Move(x, .075, .0980).Turn(turned));
      foreach (var y in (double[])[.040, .108]) hut.Add(Block(.190, .008, .008, Oak, 0).Move(0, y, .0980).Turn(turned));
    }
    hut.Add(Cities.Arch(.052, .090, GlowWindow, Walnut).Move(-.020, 0, .0990), Cities.Pane(.046, .046, null, Walnut).Turn(90).Move(.0990, .058, -.020));
    foreach (var (r0, y0, r1, y1) in ((double, double, double, double)[])[(.226, .124, .128, .216), (.158, .200, .030, .290)]) hut.Add(Hem(r0, y0, r1, y1));
    hut.Add(Block(.052, .016, .016, Straw, .003).Turn(45).Lift(.292), Block(.052, .016, .016, Straw, .003).Turn(-45).Lift(.294));
    foreach (var turned in (double[])[0, 90]) for (var i = -1; i <= 1; i++) hut.Add(Bloom(.024, i == 0 ? Tint.Light : Cream, Gold).Tip(-18).Move(i * .062, .134, .1570).Turn(turned));
    m.Add(hut.Move(.022, floor, .022));
    foreach (var (x, z) in ((double, double)[])[(-.054, .200), (.200, -.054)]) m.Add(Peg(.007, .070, Walnut, 0, 6).Move(x, floor, z), Lathe(7, Oak, .001, (.008, .066), (.016, .084)).Move(x, floor, z), Rock(.013, .022, .013, 10, 3, GlowFire, 0).Move(x, floor + .096, z));
    return m;
  }

  /// <summary>One layer of a roof of leaves with four sides, from the eaves to where the next one begins.</summary>
  /// <param name="whole">Whether it's closed below, because it isn't always the ground that is there.</param>
  private static Mesh Hem(double r0, double y0, double r1, double y1, int sides = 4, int teeth = 8, bool whole = false) {
    // The leaves have grown to different lengths.
    var rim = new List<V3>();
    V3 Corner(int i) { var (sin, cos) = Math.SinCos((i + .5) * Math.Tau / sides); return new V3(sin * r0, y0, cos * r0); }
    for (var i = 0; i < sides; i++) for (var k = 0; k < teeth; k++) rim.Add(V3.Lerp(Corner(i), Corner(i + 1), (double)k / teeth) + new V3(0, k % 2 == 0 ? -.010 : .004, 0));
    var top = r1 / r0;
    var m = new Mesh();
    for (var i = 0; i < rim.Count; i++) {
      V3 a = rim[i], b = rim[(i + 1) % rim.Count], c = new(b.X * top, y1, b.Z * top), d = new(a.X * top, y1, a.Z * top), down = (0, -.012, 0);
      var paint = i % teeth / 2 % 2 == 0 ? Tint : Tint.Light;
      m.Polys.Add(new Poly([a, b, c, d], paint));
      m.Polys.Add(new Poly([a + down, b + down, b, a], Straw));
      m.Polys.Add(new Poly(whole ? [a + down, new V3(0, y0 + .010, 0), b + down] : [a + down, new V3(a.X * .80, y0 + .010, a.Z * .80), new V3(b.X * .80, y0 + .010, b.Z * .80), b + down], Straw.Shade));
      m.Polys.Add(new Poly([d, c, new V3(0, y1 + .002, 0)], Tint.Light));
    }
    return m;
  }

  public override Mesh House() {
    // Come in. Mind the teeth.
    Paint rock = _rock;
    var m = Mesh.Of(Lathe(8, Sand, .003, (.122, 0), (.116, .010)).Smooth(false), Twin(rock, .009, (.084, .006, -.074), (.082, .006, .066), (.094, .080, -.082), (.090, .080, .070), (.080, .164, -.070), (.078, .164, .056)));
    m.Add(Twin(rock.Light, .006, (.090, .124, .040), (.084, .150, .040), (.078, .126, .092), (.072, .148, .084)), Twin(rock.Light, .006, (.014, .136, .060), (.028, .074, .060), (.024, .072, .100), (.013, .082, .112)));
    foreach (var s in _sides) m.Add(Block(.034, .034, .010, Walnut, 0).Move(s * .046, .106, .0660), Block(.026, .026, .014, GlowWindow, 0).Move(s * .046, .106, .0670), Hull(rock.Shade, .004, (s * .086, .046, -.022), (s * .086, .046, .012), (s * .104, .042, -.018), (s * .104, .042, .008), (s * .082, .136, -.030), (s * .082, .136, .018), (s * .102, .140, -.024), (s * .102, .140, .012)));
    m.Add(Block(.034, .036, .010, Walnut, 0).Turn(90).Move(.0915, .100, .044), Block(.026, .028, .014, GlowWindow, 0).Turn(90).Move(.0920, .100, .044));
    // The mouth is the door, and the tongue is the carpet.
    m.Add(Box(.080, .062, .016, rock.Light, .004).Move(0, .006, .0720), Box(.062, .052, .018, Ink, 0).Move(0, .006, .0730));
    for (var i = -1; i <= 1; i++) m.Add(Hull(Cream, 0, (-.009, .0572, .0800), (.009, .0572, .0800), (-.009, .0572, .0840), (.009, .0572, .0840), (0, .044, .0820)).Move(i * .020, 0, 0));
    m.Add(Hull(Tint, .002, (-.022, .010, .078), (.022, .010, .078), (-.022, .015, .078), (.022, .015, .078), (-.022, .005, .118), (.022, .005, .118), (-.022, .010, .118), (.022, .010, .118), (0, .008, .125)));
    m.Add(Hem(.127, .158, .070, .218, 9, 2), Hem(.098, .212, .012, .288, 9, 2).Turn(20), Lathe(7, Straw, 0, (.020, .276), (.026, .286), (.010, .304), (0, .306)).Smooth(false));
    m.Add(Layer([(-.046, 0), (-.026, .020), (.006, .024), (.032, .006), (.054, .024), (.048, 0), (.054, -.024), (.032, -.006), (.006, -.024), (-.026, -.020)], .004, rock.Shade, 0).Scale(.8, .8, 1).Turn(180).Move(0, .100, -.0790));
    return m.Add(Bloom(.024, Cream, Gold).Turn(40).Move(.074, .152, .094));
  }
}
