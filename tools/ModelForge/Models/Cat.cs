using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Kit.Wax;

namespace ModelForge.Models;

/// <summary>
/// Where there is a board game there is a cat, and it sleeps next to it: its chin on its paws, and its tail around everything. Head and tail are models
/// of their own, because now and then they move. The coat has the color that the game wants, with stripes that are only darker or lighter, so that any
/// cat can come. The front looks towards +Z. From there, and from above, the player sees it: that's where the ears have to stand out over the back.
/// </summary>
public static class Cat {
  /// <summary>Where the head turns on the neck, and where the tail begins.</summary>
  private static readonly V3 _neck = (.360, .235, .050), _rump = (-.500, .150, -.285);

  public static IEnumerable<Model> All() {
    yield return new Model("table/cat", Body()) { Reach = .24, Wash = .8 }.Socket("head", _neck).Socket("tail", _rump);
    yield return new Model("table/cat_head", Head(awake: false)) { Grounded = false, Reach = .10, Wash = .6 };
    yield return new Model("table/cat_head_awake", Head(awake: true)) { Grounded = false, Reach = .10, Wash = .6 };
    yield return new Model("table/cat_tail", Tail()) { Reach = .10, Wash = .6 };
  }

  // Body -------------------------------------------------------------------------------------------------------------------

  /// <summary>Its back, from the rump to the neck: a hill behind, and lower towards the shoulders.</summary>
  private static readonly V3[] _back = [(-.385, .235, -.030), (-.310, .275, -.130), (-.110, .280, -.215), (.120, .243, -.200), (.300, .208, -.100), (.380, .205, .020)];
  /// <summary>The same with how fat it is there; and once more, so fine that no bar across it has corners.</summary>
  private static readonly (V3 At, double R)[] _spine = [.. Curve(8, _back).Zip(Curve(8, (.235, 0, 0), (.262, 0, 0), (.256, 0, 0), (.228, 0, 0), (.198, 0, 0), (.175, 0, 0)), (at, r) => (at, r.X))];
  private static readonly V3[] _ridge = Curve(36, _back);

  private static double Spine(V3 p) => Enumerable.Range(0, _spine.Length - 1).Min(i => Sausage(p, _spine[i].At, _spine[i + 1].At, _spine[i].R, _spine[i + 1].R));

  /// <summary>The leg that it has drawn up, where that is and how fat. Without it a cat that sleeps is a cushion.</summary>
  private static readonly V3 _hip = (-.320, .205, .120), _thigh = (.268, .222, .220);
  private static V3 OnHip(V3 p) => (p - _hip).Rotate((0, 0, 1), -24);
  private static double Haunch(V3 p) => Egg(OnHip(p), V3.Zero, _thigh);

  /// <summary>The paws that one sees, from the ankle to the toes: one behind, and the two that the chin is on.</summary>
  private static readonly (V3 Ankle, V3 Toes, double Thick, double Thin)[] _paws = [
    ((-.330, .072, .270), (-.110, .064, .395), .082, .068), ((.330, .085, .170), (.108, .070, .425), .090, .076), ((.485, .095, .170), (.235, .072, .505), .095, .078),
  ];

  private static double Curled(V3 p) {
    var d = Spine(p);
    // The belly, and the shoulder that carries the head.
    d = Melt(d, Egg(p, (-.040, .120, .020), (.400, .150, .230)), .10);
    d = Melt(d, Egg(p, (.405, .140, .085), (.170, .150, .170)), .05);
    d = Melt(d, Haunch(p), .065);
    // Where the tail begins.
    d = Melt(d, Sausage(p, (-.400, .205, -.190), (-.490, .158, -.268), .140, .060), .06);
    // Every paw grows out of the body. The two in front touch each other, the one behind doesn't.
    double[] grown = [.. _paws.Select(paw => Melt(d, Sausage(p, paw.Ankle, paw.Toes, paw.Thick, paw.Thin), .080))];
    return Math.Max(Math.Min(grown[0], Melt(grown[1], grown[2], .035)), -p.Y);
  }

  /// <summary>Where a point is along the back, from 0 to 1, and how far from the top of it: 0 is above, 1 on the side, 2 below.</summary>
  private static (double Along, double Round) OnBack(V3 p) {
    var (best, along, round) = (double.MaxValue, 0.0, 0.0);
    for (var i = 0; i + 1 < _ridge.Length; i++) {
      V3 a = _ridge[i], way = _ridge[i + 1] - a;
      var t = Math.Clamp((p - a).Dot(way) / way.Dot(way), 0, 1);
      var off = p - (a + (way * t));
      if (off.Length < best) (best, along, round) = (off.Length, (i + t) / (_ridge.Length - 1), 1 - off.Unit.Y);
    }
    return (along, round);
  }

  /// <summary>Bars across the back that run out in a point on both sides: where each is, how wide, how far down it goes, and how much it leans.</summary>
  private static readonly (double At, double Wide, double Long, double Lean)[] _bars = [
    (.20, .028, .98, .03), (.33, .031, .84, .02), (.46, .029, 1.04, .00), (.59, .029, .84, -.02), (.72, .025, .98, -.03), (.85, .020, .70, -.03),
  ];
  /// <summary>The same for the leg, where they come in from its outline: which way from the middle, how wide, and how close to the middle they get.</summary>
  private static readonly (double At, double Wide, double Deep)[] _wedges = [(1.72, .105, .50), (2.30, .110, .38), (2.88, .100, .52)];

  /// <summary>The coat: more than nothing where it's dark.</summary>
  private static double Bars(V3 p) {
    var q = OnHip(p);
    var (far, around) = (Math.Sqrt(Math.Pow(q.X / _thigh.X, 2) + Math.Pow(q.Y / _thigh.Y, 2)), Math.Atan2(q.Y, q.X));
    var leg = q.Z < 0 ? -1 : _wedges.Max(wedge => (wedge.Wide * Math.Min((far - wedge.Deep) * 2.4, (1.16 - far) * 5)) - (Math.Abs(around - wedge.At + ((1 - far) * .45)) * far));
    var (along, round) = OnBack(p);
    // Across the back they end before the leg begins.
    var room = Math.Clamp((Haunch(p) - Spine(p)) * 8, 0, 1);
    return Math.Max(leg * .1, _bars.Max(bar => (bar.Wide * (1 - Math.Pow(round / bar.Long, 3)) * room) - Math.Abs(along - bar.At - (bar.Lean * round))));
  }

  private static Mesh Body() {
    var m = Skin(Curled, (-.900, -.060, -.760), (.800, .760, .700), .040, Tint);
    // Nobody sees what lies on the table.
    m.Polys.RemoveAll(p => p.V.All(corner => corner.Y < .0005));
    m.Stencil(Bars, _ => Tint.Shade);
    foreach (var (ankle, toes, _, _) in _paws) {
      // Socks, and two lines over the front of every paw.
      m.Stencil(p => .118 - (p - V3.Lerp(ankle, toes, 1.02)).Length, _ => Tint.Edge);
      V3 front = ((toes - ankle) with { Y = 0 }).Unit, side = front.Cross(V3.Up);
      foreach (var s in (int[])[-1, 1]) {
        m.Add(Tube([.. ((double[])[48, 30, 12, -6]).Select(a => {
          var (sin, cos) = Math.SinCos(a * Math.PI / 180);
          var way = (front * cos) + (V3.Up * sin);
          return Touch(Curled, toes + (side * (s * .024)) + (way * .10), -way) - (way * .0035);
        })], [.004, .0055, .0055, .0045], Tint.Shade, 5));
      }
    }
    return m;
  }

  // Head -------------------------------------------------------------------------------------------------------------------

  /// <summary>From the neck to the middle of the head, how large it is, and how the face is turned while it sleeps.</summary>
  private static readonly V3 _skull = (.010, .066, .205);
  private const double LARGE = 1.10;
  private static V3 Turned(V3 p) => p.Rotate((0, 0, 1), -7).Rotate((1, 0, 0), -14).Rotate((0, 1, 0), -8);

  private static double Skull(V3 p) {
    var q = p with { X = Math.Abs(p.X) };
    var d = Egg(p, (0, .008, -.010), (.268, .205, .218));
    d = Melt(d, Egg(q, (.142, -.066, .056), (.130, .096, .118)), .07);
    d = Melt(d, Egg(q, (.046, -.086, .196), (.064, .050, .054)), .022);
    return Melt(d, Egg(p, (0, -.132, .160), (.052, .036, .050)), .03);
  }

  /// <summary>The place on the face that somebody in front of it points at.</summary>
  private static V3 On(double x, double y) => Touch(Skull, (x, y, .420), (0, 0, -1));

  /// <summary>Lanes across an ear, from one rim to the other.</summary>
  private static readonly double[] _lanes = [-1, -.72, -.36, 0, .36, .72, 1];

  /// <summary>
  /// An ear: broad below, pointed above, and hollow in front, like half of a cone. The rim is lighter, like every edge that a knife has made.
  /// </summary>
  /// <param name="foot">The middle of where it leaves the head.</param>
  /// <param name="tip">Its point.</param>
  /// <param name="wide">Half of its width below.</param>
  /// <param name="open">How far it is turned to the side, in degrees.</param>
  private static Mesh Ear(V3 foot, V3 tip, double wide, double open) {
    double[] steps = [-.30, -.08, .10, .28, .46, .62, .76, .87, .95, 1];
    var up = (tip - foot).Unit;
    var front = new V3(0, 0, 1).Rotate(V3.Up, open);
    front = (front - (up * front.Dot(up))).Unit;
    var across = up.Cross(front);
    V3[] Ring(double t) {
      var w = t < 0 ? 1 - (t * .25) : Math.Pow(1 - t, .74) + (.05 * t);
      V3 At(double lane, double z) => V3.Lerp(foot, tip, t) + (across * (lane * w * wide)) + (front * z);
      double Deep(double lane) => .060 * w * (1 - (lane * lane));
      return [.. _lanes.Select(lane => At(lane, .012 - Deep(lane))), .. _lanes.Reverse().Select(lane => At(lane, -.010 - (Deep(lane) * 1.25)))];
    }
    var m = Loft([.. steps.Select(Ring)], Tint, smooth: true);
    var n = _lanes.Length * 2;
    for (var i = 0; i < n * (steps.Length - 1); i++) {
      var (row, lane) = (i / n, i % n);
      if (lane is > 0 and < 5 && row < 7) m.Polys[i].P = Rose.Light;
      else if (lane is 6 or 13) m.Polys[i].P = Tint.Light;
    }
    return m;
  }

  /// <summary>Three bars from the nape between the ears down to the brows, the longest one in the middle: where each is, how wide, and how far down it goes.</summary>
  private static readonly (double At, double Wide, double Low)[] _brows = [(0, .018, .062), (-.064, .016, .092), (.064, .016, .092)];
  private static double Brows(V3 p) =>
    _brows.Max(bar => (bar.Wide * Math.Min(1, Math.Min((p.Y - bar.Low) * 14, (p.Z + .19) * 9))) - Math.Abs(p.X - (bar.At * (.80 + (p.Y * 1.6)))));

  /// <summary>Two on each cheek, from behind the eye to below the ear: how high each is, and from where to where it goes.</summary>
  private static readonly (double Y, double From, double To)[] _cheeks = [(-.008, .125, -.110), (-.076, .115, -.075)];
  private static double Cheeks(V3 p) => Math.Abs(p.X) < .15 || p.Y > .08 ? -1
    : _cheeks.Max(bar => (.015 * Math.Min(1, Math.Min(bar.From - p.Z, p.Z - bar.To) * 14)) - Math.Abs(p.Y - bar.Y - (p.Z * .22)));

  /// <summary>
  /// Something round that is painted on the face, one ring in the other: it follows the skin, and stands out of it no more than a drop of lacquer.
  /// </summary>
  /// <param name="x">Its middle.</param>
  /// <param name="y">How high that is.</param>
  /// <param name="wide">Half of its width.</param>
  /// <param name="high">Half of its height.</param>
  /// <param name="thick">How far the middle stands out.</param>
  /// <param name="slant">How much higher the outer end is.</param>
  /// <param name="rings">How far out each ring begins, from the rim to the middle, and its paint above and below.</param>
  private static Mesh Drop(double x, double y, double wide, double high, double thick, double slant, params (double From, Paint Above, Paint Below)[] rings) {
    const int SIDES = 18;
    var m = new Mesh();
    V3 At(double far, int i) {
      var (sin, cos) = Math.SinCos(i * Math.Tau / SIDES);
      var p = On(x + (wide * far * cos), y + (high * far * sin) + (slant * far * cos));
      return p + (Out(Skull, p) * ((thick * Math.Sqrt(1 - (far * far))) - .002));
    }
    for (var r = 0; r < rings.Length; r++) {
      var (far, near) = (rings[r].From, r + 1 < rings.Length ? rings[r + 1].From : 0);
      for (var i = 0; i < SIDES; i++) {
        var paint = i < SIDES / 2 ? rings[r].Above : rings[r].Below;
        V3[] corners = near > 0 ? [At(far, i), At(far, i + 1), At(near, i + 1), At(near, i)] : [At(far, i), At(far, i + 1), At(0, 0)];
        m.Polys.Add(new Poly(corners, paint, smooth: true));
      }
    }
    return m;
  }

  private static Mesh Head(bool awake) {
    var m = Skin(Skull, (-.360, -.260, -.280), (.360, .300, .320), .029, Tint);
    m.Stencil(p => p.Z > .05 ? 1 - Math.Pow(p.X / .098, 2) - Math.Pow((p.Y + .104) / .062, 2) : -1, _ => Tint.Edge);
    m.Stencil(Brows, _ => Tint.Shade).Stencil(Cheeks, _ => Tint.Shade);
    foreach (var s in (int[])[-1, 1]) {
      // Pricked up when it listens, and lying back a little when it doesn't have to.
      m.Add(awake ? Ear((s * .160, .122, -.010), (s * .216, .362, -.030), .116, s * 12) : Ear((s * .164, .116, -.014), (s * .238, .356, -.080), .116, s * 16));
      if (awake) {
        m.Add(Drop(s * .112, .018, .064, .056, .018, s * .008, (1, Ink, Ink), (.86, Lime.Shade, Lime), (.66, Lime, Lime.Light)));
        m.Add(Drop(s * .108, .016, .025, .046, .021, 0, (1, Ink, Ink), (.5, Ink, Ink)), Drop((s * .108) - .022, .037, .016, .015, .026, 0, (1, Snow.Edge, Snow.Edge)));
      }
      else {
        // Closed, and content.
        V3[] lid = [.. Enumerable.Range(0, 9).Select(i => { var t = -1 + (i / 4.0); return On((s * .110) + (t * .058), .022 - (.030 * (1 - (t * t)))) + new V3(0, 0, .002); })];
        // Below it a lighter line: ink can't be seen on a black cat.
        m.Add(Tube(lid, [.005, .010, .012, .0125, .0125, .0125, .012, .010, .005], Ink, 6), Tube([.. lid.Select(p => On(p.X, p.Y - .013))], [.003, .007, .009, .0095, .0095, .0095, .009, .007, .003], Tint.Edge, 5));
      }
      // The line of the mouth, and whiskers.
      m.Add(Tube([.. Enumerable.Range(0, 5).Select(i => { var t = i / 4.0; return On(s * t * .050, -.092 - (.022 * Math.Sin(t * Math.PI * .85))) + new V3(0, 0, .0085 * (1 - t)); })], [.0056], Ink, 5));
      foreach (var (y, rise) in ((double, double)[])[(-.066, .040), (-.088, -.012)]) m.Add(Tube(On(s * .084, y), On(s * .084, y) + new V3(s * .175, rise, -.035), .0036, Cream, 4, .0015));
    }
    m.Add(Tube([.. ((double[])[-.062, -.076, -.094]).Select(y => On(0, y) + new V3(0, 0, .0070))], [.0054], Ink, 5));
    // The nose looks where the skin does.
    V3 nose = On(0, -.050), away = Out(Skull, nose), up = V3.Up - (away * away.Y);
    V3 Of(double x, double y, double z) => nose + new V3(x, 0, 0) + (up.Unit * y) + (away * z);
    m.Add(Hull(Rose, .004, Of(-.036, .020, -.014), Of(.036, .020, -.014), Of(-.031, .017, .013), Of(.031, .017, .013), Of(-.010, -.021, .013), Of(.010, -.021, .013), Of(-.010, -.024, -.014), Of(.010, -.024, -.014)));
    m.Map(p => (Turned(p) * LARGE) + _skull);
    // It has a neck of its own, so that nothing opens when it's lifted.
    return m.Add(Skin(p => Sausage(p, (0, 0, 0), _skull * .62, .136, .160), (-.300, -.255, -.255), (.300, .320, .340), .055, Tint));
  }

  // Tail -------------------------------------------------------------------------------------------------------------------

  /// <summary>Around the haunch and up to the paws. Its origin is where it leaves the body.</summary>
  private static Mesh Tail() {
    var path = Curve(5, (.090, .055, .070), (-.030, -.010, -.012), (-.150, -.066, .035), (-.225, -.086, .195), (-.225, -.088, .390), (-.140, -.088, .580), (.060, -.088, .735), (.300, -.088, .822), (.500, -.086, .842), (.615, -.056, .812));
    // Broad where it leaves the body, and from there on almost the same.
    double Thick(double t) => .064 - (.010 * t) + (.034 * Math.Exp(-t * 13));
    double[] radii = [.. path.Select((_, i) => Thick(i / (path.Length - 1.0)))];
    // The end is round.
    var (end, way, r) = (path[^1], (path[^1] - path[^2]).Unit, radii[^1]);
    var m = Tube([.. path, end + (way * (r * .45)), end + (way * (r * .80)), end + (way * r)], [.. radii, r * .89, r * .60, r * .08], Tint, 10);
    // Rings, and a dark tip.
    return m.Stencil(p => Wax.Along(path, p).At is var t && t > .84 ? t - .900 : t < .20 ? -1 : Math.Cos(((t * 7) + .22) * Math.Tau) - .30, _ => Tint.Shade);
  }
}
