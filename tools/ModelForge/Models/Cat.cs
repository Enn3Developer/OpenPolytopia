using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Kit.Wax;

namespace ModelForge.Models;

/// <summary>
/// Where there is a board game there is a cat, and it sleeps next to it. Head and tail are models of their own, because now and then they move.
/// The coat has the color that the game wants, with stripes that are only darker or lighter, so that any cat can come. The front looks towards +Z.
/// </summary>
public static class Cat {
  /// <summary>Where the head turns on the neck, and where the tail begins.</summary>
  private static readonly V3 _neck = (.375, .250, .105), _rump = (-.505, .130, .320);

  public static IEnumerable<Model> All() {
    yield return new Model("table/cat", Body()) { Reach = .24, Wash = .8 }.Socket("head", _neck).Socket("tail", _rump);
    yield return new Model("table/cat_head", Head(awake: false)) { Grounded = false, Reach = .10, Wash = .6 };
    yield return new Model("table/cat_head_awake", Head(awake: true)) { Grounded = false, Reach = .10, Wash = .6 };
    yield return new Model("table/cat_tail", Tail()) { Reach = .10, Wash = .6 };
  }

  // Body -------------------------------------------------------------------------------------------------------------------

  /// <summary>Its back, from the rump around to the neck, and how fat it is there.</summary>
  private static readonly (V3 At, double R)[] _spine = Along(9,
    ((-.410, .240, .235), .232), ((-.510, .262, .000), .262), ((-.350, .280, -.250), .277), ((-.020, .282, -.345), .275), ((.285, .264, -.250), .252), ((.440, .240, -.020), .222), ((.380, .235, .150), .172));

  private static (V3, double)[] Along(int steps, params (V3 At, double R)[] keys) {
    var (places, radii) = (Curve(steps, [.. keys.Select(key => key.At)]), Curve(steps, [.. keys.Select(key => new V3(key.R, 0, 0))]));
    return [.. places.Zip(radii, (at, r) => (at, r.X))];
  }

  private static double Spine(V3 p) => Enumerable.Range(0, _spine.Length - 1).Min(i => Sausage(p, _spine[i].At, _spine[i + 1].At, _spine[i].R, _spine[i + 1].R));
  private static double Haunch(V3 p) => Egg(p, (-.270, .250, .200), (.222, .232, .250));

  /// <summary>The paws that one sees, from the ankle to the toes: one behind, and the two that the chin is on.</summary>
  private static readonly (V3 Ankle, V3 Toes, double Thick, double Thin)[] _paws = [
    ((-.330, .090, .400), (-.095, .082, .515), .090, .080), ((.330, .115, .260), (.120, .086, .500), .094, .082), ((.440, .120, .200), (.300, .088, .490), .096, .083),
  ];

  private static double Curled(V3 p) {
    var d = Spine(p);
    d = Melt(d, Egg(p, (0, .130, .020), (.360, .190, .300)), .10);
    d = Melt(d, Haunch(p), .045);
    d = Melt(d, Egg(p, (.400, .220, .010), (.205, .215, .220)), .06);
    // The chest, which fills what is below the chin.
    d = Melt(d, Egg(p, (.040, .040, .310), (.340, .100, .235)), .03);
    foreach (var (ankle, toes, thick, thin) in _paws) d = Melt(d, Sausage(p, ankle, toes, thick, thin), .030);
    return Math.Max(d, -p.Y);
  }

  /// <summary>Where a point is along the back, from 0 to 1, how far from the top of it (0 is above, 1 on the side, 2 below), and on which side.</summary>
  private static (double Along, double Round, bool Outer) OnBack(V3 p) {
    var (best, along, round, outer) = (double.MaxValue, 0.0, 0.0, false);
    for (var i = 0; i + 1 < _spine.Length; i++) {
      V3 a = _spine[i].At, way = _spine[i + 1].At - a;
      var t = Math.Clamp((p - a).Dot(way) / way.Dot(way), 0, 1);
      var off = p - (a + (way * t));
      if (off.Length >= best) continue;
      (best, along, round, outer) = (off.Length, (i + t) / (_spine.Length - 1), 1 - off.Unit.Y, off.Dot(way.Cross(V3.Up)) < 0);
    }
    return (along, round, outer);
  }

  /// <summary>A line along the back, and bars that leave it to both sides in turn and run out in a point. More than nothing where they are.</summary>
  private static double Bars(V3 p) {
    var (along, round, outer) = OnBack(p);
    if (Haunch(p) < Spine(p) - .012) {
      // On the haunch they follow the leg.
      var down = p.Dot(new V3(.62, -.30, .72).Unit);
      return Math.Cos((down * 6.6) * Math.Tau) - .28 - (Math.Max(0, .330 - p.Y) * 5);
    }
    var bar = Math.Cos(((along * 9) + (outer ? .5 : 0) + (round * .10)) * Math.Tau) - .46 - (round * .52);
    var line = along is > .06 and < .90 ? .0046 - round : -1;
    return along is < .02 or > .95 ? line : Math.Max(bar, line * 20);
  }

  private static Mesh Body() {
    var m = Skin(Curled, (-.900, -.060, -.760), (.800, .760, .700), .047, Tint);
    m.Polys.RemoveAll(p => p.Center.Y < .004);
    m.Stencil(Bars, _ => Tint.Shade);
    // Socks, and a light chest.
    foreach (var (ankle, toes, _, _) in _paws) m.Stencil(p => .150 - (p - V3.Lerp(ankle, toes, 1.06)).Length, _ => Tint.Edge);
    m.Stencil(p => Math.Min(.130 - p.Y, 1 - Math.Pow((p.X - .060) / .270, 2) - Math.Pow((p.Z - .360) / .300, 2)), p => p.Step == 3 ? p : Tint.Light);
    foreach (var (ankle, toes, _, _) in _paws) {
      // Toes: two lines over the front of every paw.
      V3 front = ((toes - ankle) with { Y = 0 }).Unit, side = front.Cross(V3.Up);
      foreach (var s in (int[])[-1, 1]) {
        m.Add(Tube([.. ((double[])[44, 27, 9, -10]).Select(a => {
          var (sin, cos) = Math.SinCos(a * Math.PI / 180);
          var way = (front * cos) + (V3.Up * sin);
          return Touch(Curled, toes + (side * (s * .026)) + (way * .25), -way) - (way * .0035);
        })], [.004, .0055, .0055, .0045], Tint.Shade, 5));
      }
    }
    return m;
  }

  // Head -------------------------------------------------------------------------------------------------------------------

  /// <summary>From the neck to the middle of the head, how large it is, and how the face is turned while it sleeps.</summary>
  private static readonly V3 _skull = (-.205, .088, .215);
  private const double LARGE = 1.13;
  private static V3 Turned(V3 p) => p.Rotate((0, 0, 1), 9).Rotate((1, 0, 0), -20).Rotate((0, 1, 0), -12);

  private static double Skull(V3 p) {
    var q = p with { X = Math.Abs(p.X) };
    var d = Egg(p, (0, 0, 0), (.246, .204, .210));
    d = Melt(d, Egg(q, (.116, -.062, .078), (.116, .092, .108)), .07);
    d = Melt(d, Egg(q, (.040, -.080, .190), (.056, .044, .052)), .020);
    return Melt(d, Egg(p, (0, -.122, .150), (.052, .038, .054)), .03);
  }

  private static Mesh Head(bool awake) {
    // Pricked up when it listens, a little to the side when it doesn't have to.
    V3 foot = (.132, .120, -.010), tip = awake ? (.176, .345, .016) : (.222, .312, -.022);
    double Ears(V3 p) {
      // Broad below, pointed above, and flat from front to back.
      var q = p with { X = Math.Abs(p.X) };
      var along = Math.Clamp((q - foot).Dot(tip - foot) / (tip - foot).Dot(tip - foot), 0, 1);
      var off = q - V3.Lerp(foot, tip, along);
      return Math.Sqrt((off.X * off.X) + (off.Y * off.Y) + (off.Z * off.Z * 5)) - ((.098 * Math.Pow(1 - along, .9)) + .010);
    }
    var m = Skin(p => Melt(Skull(p), Ears(p) * .55, .035), (-.360, -.260, -.280), (.360, .440, .300), .033, Tint);
    // Coat: bars on the forehead and on the cheeks, light lids, a light muzzle.
    m.Stencil(p => p.Z > -.16 ? Math.Cos(p.X * 62) - .35 - (Math.Max(0, (Math.Abs(p.X) < .05 ? .085 : .110) - p.Y) * 11) - (Math.Max(0, Math.Abs(p.X) - .110) * 80) : -1, _ => Tint.Shade);
    m.Stencil(p => Math.Abs(p.X) > .10 ? Math.Cos((p.Y - (p.Z * .30) + .015) * 78) - .35 - (Math.Max(0, .218 - Math.Abs(p.X)) * 26) - (Math.Max(0, p.Y - .045) * 60) - (Math.Max(0, -.110 - p.Y) * 60) : -1, _ => Tint.Shade);
    m.Stencil(p => p.Z > 0 ? 1 - Math.Pow((Math.Abs(p.X) - .102) / .066, 2) - Math.Pow((p.Y - .022) / .047, 2) : -1, _ => Tint.Light);
    m.Stencil(p => p.Z > .05 ? 1 - Math.Pow(p.X / .090, 2) - Math.Pow((p.Y + .096) / .058, 2) : -1, _ => Tint.Edge);
    // The inside of the ears.
    m.Stencil(p => {
      var q = p with { X = Math.Abs(p.X) };
      var along = (q - foot).Dot(tip - foot) / (tip - foot).Dot(tip - foot);
      var off = q - V3.Lerp(foot, tip, along);
      return off.Z < .002 ? -1 : Math.Min((.064 * (.86 - along)) - Math.Sqrt((off.X * off.X) + (off.Y * off.Y)), along - .22);
    }, _ => Rose);
    V3 On(double x, double y) => Touch(Skull, (x, y, .420), (0, 0, -1));
    foreach (var s in (int[])[-1, 1]) {
      if (awake) {
        // Turned on the lathe with the rim around it, and a slit in the middle.
        var eye = On(s * .102, .018) - new V3(0, 0, .024);
        m.Add(Lathe(16, Ink, 0, (.057, -.010), (.058, .010), (.052, .019, Lime.Shade), (.045, .025, Lime), (.030, .033, Lime.Light), (.012, .038), (0, .039)).Tip(90).Move(eye),
          Ball(.030, Ink, 10, 7).Scale(.52, 1.10, .50).Move(eye + new V3(0, 0, .0270)), Ball(.0120, Snow.Edge, 7, 5).Move(eye + new V3(-.018, .019, .0330)));
      }
      else {
        // Closed, and content.
        V3[] lid = [.. Enumerable.Range(0, 9).Select(i => { var t = -1 + (i / 4.0); return On((s * .102) + (t * .048), .024 - (.026 * (1 - (t * t)))) + new V3(0, 0, .002); })];
        m.Add(Tube(lid, [.004, .008, .0095, .0100, .0100, .0100, .0095, .008, .004], Ink, 6));
      }
      // The line of the mouth, and whiskers.
      m.Add(Tube([.. Enumerable.Range(0, 5).Select(i => { var t = i / 4.0; return On(s * t * .046, -.084 - (.022 * Math.Sin(t * Math.PI * .85))) + new V3(0, 0, .0085 * (1 - t)); })], [.0052], Ink, 5));
      foreach (var (y, rise) in ((double, double)[])[(-.060, .040), (-.080, -.012)]) m.Add(Tube(On(s * .078, y), On(s * .078, y) + new V3(s * .175, rise, -.035), .0036, Cream, 4, .0015));
    }
    m.Add(Tube([.. ((double[])[-.056, -.070, -.086]).Select(y => On(0, y) + new V3(0, 0, .0070))], [.0050], Ink, 5));
    var nose = On(0, -.044);
    m.Add(Hull(Rose, .004, nose + new V3(-.030, .018, -.012), nose + new V3(.030, .018, -.012), nose + new V3(-.027, .016, .011), nose + new V3(.027, .016, .011), nose + new V3(0, -.018, .013), nose + new V3(0, -.018, -.012)));
    m.Map(p => (Turned(p) * LARGE) + _skull);
    // It has a neck of its own, so that nothing opens when it's lifted.
    return m.Add(Skin(p => Sausage(p, (0, 0, 0), _skull * .62, .160, .160), (-.360, -.200, -.200), (.200, .280, .340), .055, Tint));
  }

  // Tail -------------------------------------------------------------------------------------------------------------------

  /// <summary>Lies in front of the paws. Its origin is where it leaves the body.</summary>
  private static Mesh Tail() {
    var path = Curve(5, (.060, .030, -.120), (-.010, -.010, .050), (.050, -.046, .205), (.260, -.058, .318), (.540, -.062, .335), (.800, -.060, .262), (.970, -.052, .100));
    var radii = path.Select((_, i) => .080 - (.022 * i / (path.Length - 1))).ToArray();
    var m = Mesh.Of(Tube(path, radii, Tint, 10), Ball(radii[^1], Tint, 10, 7).Move(path[^1]));
    // Rings, and a dark tip.
    return m.Stencil(p => Wax.Along(path, p).At is var t && t > .84 ? t - .925 : t < .20 ? -1 : Math.Cos(((t * 7) + .22) * Math.Tau) - .30, _ => Tint.Shade);
  }
}
