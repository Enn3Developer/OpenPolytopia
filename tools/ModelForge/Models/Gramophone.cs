using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// What one hears while playing comes out of this. The horn opens like a morning glory and has the color that the game wants; the record is
/// a model of its own, because it turns. The front looks towards +Z, like everything on the table.
/// </summary>
public static class Gramophone {
  /// <summary>Top of the box, and where the record lies on it.</summary>
  private const double DECK = .372;
  private static readonly V3 _record = (0, DECK + .034, .075);

  public static IEnumerable<Model> All() {
    yield return new Model("table/gramophone", Mesh.Of(Case(), Works(), Horn())) { Reach = .18, Wash = .85 }.Socket("record", _record);
    yield return new Model("table/record", Record()) { Grounded = false, Wash = .3 };
  }

  // Box ----------------------------------------------------------------------------------------------------------------

  private static Mesh Case() {
    var m = Mesh.Of(
      Moulding(1.020, .960, .060, .074).Lift(.040), Box(.920, .260, .860, Oak, .010).Lift(.080),
      Moulding(1.000, .940, .038, .060).Lift(.318), Box(.900, .032, .840, Oak, .008).Lift(DECK - .032));
    foreach (var x in (int[])[-1, 1]) {
      foreach (var z in (int[])[-1, 1]) {
        m.Add(Lathe(10, Walnut, .005, (.040, 0), (.058, .020), (.044, .044)).Move(x * .430, 0, z * .400));
        m.Add(Lathe(8, Birch, .004, (.034, .098, Walnut), (.034, .118), (.025, .128), (.029, .210), (.025, .292), (.034, .302, Walnut), (.034, .322)).Move(x * .448, 0, z * .418));
      }
    }
    // A panel on every side; the one in front has a star.
    foreach (var (turn, wide, far) in ((double, double, double)[])[(0, .350, .430), (180, .350, .430), (90, .320, .460), (270, .320, .460)]) {
      var panel = Mesh.Of(
        Plate([(-wide, .136), (wide, .136), (wide, .284), (-wide, .284)], .014, Walnut, .004), Plate([(-wide + .022, .156), (wide - .022, .156), (wide - .022, .264), (-wide + .022, .264)], .022, Birch, .003));
      if (turn == 0) {
        panel.Add(Plate(Star(8, .060, .026), .012, Gold, .003).Move(0, .210, .014));
        foreach (var s in (int[])[-1, 1]) {
          panel.Add(Plate([(-.150, 0), (0, -.020), (.090, 0), (0, .020)], .010, Oak, .002).Scale(s, 1, 1).Move(s * -.200, .210, .012), Ball(.010, Gold, 7, 4).Move(s * .092, .210, .014));
        }
      }
      m.Add(panel.Move(0, 0, far + .002).Turn(turn));
    }
    return m;
  }

  /// <summary>Four strips around something, mitred at the corners.</summary>
  private static Mesh Moulding(double w, double d, double h, double wide) {
    var m = new Mesh();
    foreach (var (turn, x, z) in ((int, double, double)[])[(0, w / 2, d / 2), (90, d / 2, w / 2), (180, w / 2, d / 2), (270, d / 2, w / 2)]) {
      m.Add(Hull(Walnut, .010, (-x, 0, z), (x, 0, z), (-x, h, z), (x, h, z), (-x + wide, 0, z - wide), (x - wide, 0, z - wide), (-x + wide, h, z - wide), (x - wide, h, z - wide)).Turn(turn));
    }
    return m;
  }

  // Works --------------------------------------------------------------------------------------------------------------

  /// <summary>Plate, arm and crank.</summary>
  private static Mesh Works() {
    var m = Mesh.Of(
      Lathe(32, Brass, .005, (.352, DECK - .002), (.372, DECK + .008), (.372, DECK + .020)).Move(_record.X, 0, _record.Z), Lathe(32, Moss.Shade, 0, (.360, DECK + .019), (.356, DECK + .0245)).Move(_record.X, 0, _record.Z),
      Peg(.0125, .054, Steel, .003, 8).Move(_record - new V3(0, .014, 0)));
    // The arm comes from under the horn, and its needle is in the groove.
    V3 needle = (.170, _record.Y + .010, .205);
    m.Add(Lathe(14, Brass, .006, (.085, DECK - .002), (.085, DECK + .018), (.052, DECK + .030), (.046, DECK + .125)).Move(0, 0, -.375));
    m.Add(Tube(Curve(5, (.020, DECK + .100, -.375), (.170, DECK + .112, -.335), (.268, DECK + .118, -.170), (.262, DECK + .112, .040), needle + new V3(.016, .060, -.060)), [.031, .030, .029, .028, .028, .027, .027, .026, .026, .025, .025, .024, .024, .023, .023, .022, .022, .021, .021, .020, .020], Gold, 9));
    m.Add(Ball(.036, Gold, 10, 7).Move(.020, DECK + .100, -.375));
    m.Add(Lathe(16, Brass, .005, (.060, -.020, Gold), (.066, -.014), (.066, .014, Gold), (.050, .022, Steel), (0, .024)).Tip(90).Turn(35).Move(needle + new V3(0, .066, 0)), Lathe(6, Steel, 0, (0, 0), (.009, .030), (.010, .050)).Move(needle - new V3(0, .008, 0)));
    // The crank sticks out on the right.
    m.Add(Lathe(12, Brass, .004, (.052, 0), (.048, .016), (.022, .024), (.020, .110)).Roll(-90).Move(.460, .215, .020));
    var arm = Mesh.Of(Block(.026, .260, .040, Brass.Light, .007).Lift(.110), Lathe(10, Brass, .004, (.030, -.018), (.030, .018)).Roll(-90), Lathe(10, Brass, .003, (.026, -.016), (.026, .016)).Roll(-90).Lift(.222));
    arm.Add(Lathe(12, Oak, .004, (.022, .018, Walnut), (.032, .034, Oak), (.036, .080), (.030, .130), (.036, .152), (.030, .172), (0, .178)).Roll(-90).Lift(.222));
    return m.Add(arm.Tip(62).Move(.580, .215, .020));
  }

  // Horn ---------------------------------------------------------------------------------------------------------------

  private const int PETALS = 8;
  /// <summary>Where the lead of the horn starts, and how it leans there and at the mouth, in degrees.</summary>
  private static readonly V3 _throat = (0, DECK + .100, -.375);
  private const double LEAN = 106, OPEN = 36, LONG = .980;
  /// <summary>From where on it is painted.</summary>
  private const double PAINTED = .62;

  /// <summary>How far along the horn, how wide it is there, and how deep the petals are cut. The rim rolls back.</summary>
  private static readonly (double At, double R, double Cut)[] _bell = [
    (0, .044, 0), (.10, .044, 0), (.24, .052, 0), (.38, .066, 0), (.50, .086, .01), (PAINTED, .118, .02), (.73, .164, .035), (.82, .222, .055), (.895, .298, .080), (.955, .395, .110), (1, .492, .135), (1.012, .545, .150), (.996, .574, .160),
  ];

  /// <summary>The middle of the horn at some point along it, and the way it goes there. The way is known, the place is the sum of it.</summary>
  private static (V3 At, V3 Way) Along(double t) {
    static V3 Way(double t) {
      var (sin, cos) = Math.SinCos((LEAN - ((LEAN - OPEN) * Math.Pow(t, 1.15))) * Math.PI / 180);
      return (0, sin, cos);
    }
    const int STEPS = 60;
    var at = _throat;
    for (var i = 0; i < STEPS; i++) at += Way((i + .5) / STEPS * t) * (LONG * t / STEPS);
    return (at, Way(t));
  }

  /// <summary>
  /// Goes up behind the record and bends forward until it looks at the player, who is above it. It falls into petals, and the gold of the
  /// throat runs up between them, like in the flower. The corners follow the edge of what is painted, or it would have steps.
  /// </summary>
  private static Mesh Horn() {
    // Across half a petal, from its middle to the cut: the vein, the paint, and what is left of the gold.
    static double[] Across(double t) {
      var painted = Math.Clamp(.95 * Math.Pow(Math.Max(0, (t - PAINTED) / (1 - PAINTED)), .62), .05, .95);
      return [0, painted * .13, painted * .56, painted, (painted + 1) / 2, 1];
    }
    const int HALF = 5, COLUMNS = PETALS * HALF * 2;
    // Which part of its petal a column is in, counted from the middle.
    static int Part(int column) => column % (HALF * 2) is var c && c < HALF ? c : (HALF * 2) - 1 - c;
    var rings = _bell.Select((ring, k) => {
      var ((at, way), across) = (Along(ring.At), Across(ring.At));
      V3 up = (0, way.Z, -way.Y);
      // The sheet is as thick as it is across itself. Where the horn opens, that is no longer towards its middle, but towards whoever listens.
      var (before, after) = (_bell[Math.Max(k - 1, 0)], _bell[Math.Min(k + 1, _bell.Length - 1)]);
      double on = (after.At - before.At) * LONG, wider = after.R - before.R, both = Math.Sqrt((on * on) + (wider * wider));
      V3[] Ring(double less) => [.. Enumerable.Range(0, COLUMNS).Select(i => {
        var (petal, c) = Math.DivRem(i, HALF * 2);
        var u = c <= HALF ? across[c] : 2 - across[(HALF * 2) - c];
        var (sin, cos) = Math.SinCos((petal + (u / 2)) * Math.Tau / PETALS);
        var far = (ring.R * (1 - (ring.Cut * (1 - Math.Pow(Math.Abs(Math.Cos(u * Math.PI / 2)), .55))))) - (less * on / both);
        return at + (way * (less * wider / both)) + new V3(sin * far, 0, 0) + (up * (cos * far));
      })];
      return (Outside: Ring(0), Inside: Ring(.0085), ring.At);
    }).ToArray();
    var (outside, inside) = (new Mesh(), new Mesh());
    for (var k = 0; k + 1 < rings.Length; k++) {
      var (a, b) = (rings[k], rings[k + 1]);
      for (var i = 0; i < COLUMNS; i++) {
        var (j, part) = ((i + 1) % COLUMNS, Part(i));
        outside.Polys.Add(new Poly([a.Outside[i], a.Outside[j], b.Outside[j], b.Outside[i]], k < 3 ? Gold : part == HALF - 1 ? Tint.Shade : Tint, smooth: true));
        inside.Polys.Add(new Poly([a.Inside[i], a.Inside[j], b.Inside[j], b.Inside[i]], a.At < .45 ? Brass.Shade : a.At < PAINTED ? Brass : part > 2 ? Gold : part == 0 ? Tint.Light : Tint, smooth: true));
      }
    }
    if (outside.Polys[0] is var first && first.Normal.Dot(first.Center - Along(.05).At) < 0) outside.Flip();
    else inside.Flip();
    // A wire around the rim, and two collars where it is screwed on.
    var (rim, mouth) = (rings[^1].Outside, Along(1).Way);
    var wire = rim.Select((p, i) => {
      var side = (rim[(i + 1) % rim.Length] - rim[(i + rim.Length - 1) % rim.Length]).Unit.Cross(mouth).Unit;
      return Enumerable.Range(0, 6).Select(q => { var (sin, cos) = Math.SinCos(q * Math.Tau / 6); return p + (side * (cos * .0115)) + (mouth * (sin * .0115)); }).ToArray();
    }).ToArray();
    var edge = new Mesh();
    for (var i = 0; i < wire.Length; i++) {
      for (var q = 0; q < 6; q++) edge.Polys.Add(new Poly([wire[i][q], wire[i][(q + 1) % 6], wire[(i + 1) % wire.Length][(q + 1) % 6], wire[(i + 1) % wire.Length][q]], Gold, smooth: true));
    }
    return Mesh.Of(outside, inside, edge.Outward(), Torus(.050, .013, Brass, 14, 6).Tip(-16).Move(Along(.06).At), Torus(.056, .010, Brass, 14, 6).Tip(-8).Move(Along(.20).At));
  }

  // Record --------------------------------------------------------------------------------------------------------------

  /// <summary>Its middle is the origin. The star on the label isn't in the middle, so one sees it go round.</summary>
  private static Mesh Record() {
    const double TOP = .0085;
    var m = Lathe(40, Ink, 0, (.348, -TOP), (.360, 0), (.348, TOP, Ink.Light), (.336, TOP, Ink), (.288, TOP, Ink.Light), (.282, TOP, Ink), (.226, TOP, Ink.Light), (.220, TOP, Ink), (.172, TOP, Ink.Light), (.166, TOP, Ink), (.142, TOP));
    m.Add(Lathe(28, Tint, 0, (.136, TOP), (.134, TOP + .003, Cream), (.122, TOP + .003, Tint), (.030, TOP + .003, Cream), (.024, TOP + .003, Ink), (.014, TOP + .003)));
    return m.Add(Plate(Star(5, .036, .0165), .006, Gold, .002).Tip(-90).Move(0, TOP + .004, .077), Plate([(-.040, -.007), (.040, -.007), (.040, .007), (-.040, .007)], .004, Cream, 0).Tip(-90).Move(0, TOP + .0035, -.070), Plate([(-.026, -.006), (.026, -.006), (.026, .006), (-.026, .006)], .004, Cream, 0).Tip(-90).Move(0, TOP + .0035, -.092));
  }
}
