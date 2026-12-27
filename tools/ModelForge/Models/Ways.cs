using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// The ways between cities. Every tile has a hub in its middle and an arm towards each neighbor, from the center towards +Z: .5 long, or .7071
/// where it goes across a corner. Nobody should see where one piece ends and the next begins, so all of them have the same section where they
/// meet, and are a little higher in the middle than at the sides: where two arms lie over each other they cross in a clean line.
/// <para>
/// The plain ones are trodden earth with stones in it. The ones called <c>_paved</c> carry the trade of a city: the same earth below, but
/// covered with light flagstones, and a stud of gold wherever a coin could have fallen. No curbs and nothing at regular distances from one
/// side to the other: that would be a railway. What touches the ground is dyed with the color of the ground, not of a player.
/// </para>
/// </summary>
public static class Ways {
  private const double SIDE = .5, CORNER = .7071;
  /// <summary>Half of the width of the bed, how far the grass around it is trodden down, and how much higher the middle is.</summary>
  private const double HALF = .080, VERGE = .034, CROWN = .0052;
  /// <summary>
  /// How high slabs are. No cobble is that high, so where both kinds of road meet, none comes out between them. And they aren't higher than the rim
  /// of a city's square (.014), nor than the ground of a building (.024, or .017 when somebody stands next to it): roads go through below both.
  /// </summary>
  private const double PAVED = CROWN + .0072;
  /// <summary>How much the planks of a bridge are bent.</summary>
  private const double ARCH = .0065;
  /// <summary>Where the hub ends and the stones of the arms begin.</summary>
  private const double HUB = .100;
  /// <summary>The deck of a bridge is as high as the land, over the water.</summary>
  private const double DECK = .160;

  public static IEnumerable<Model> All() {
    foreach (var paved in (bool[])[false, true]) {
      var finish = paved ? "_paved" : "";
      foreach (var (name, length) in ((string, double)[])[("way_arm", SIDE), ("way_arm_diagonal", CORNER)])
        yield return new Model($"terrain/{name}{finish}", Arm(length, paved)) { Grounded = false, Reach = .05, Wash = .5, Neighbor = Arm(length, paved).Turn(180).Move(0, 0, length * 2) };
      foreach (var (name, mesh) in ((string, Mesh)[])[("way_hub", Hub(paved)), ("way_end", End(paved))])
        yield return new Model($"terrain/{name}{finish}", mesh) { Grounded = false, Reach = .05, Wash = .5 };
      foreach (var (name, mesh) in ((string, Mesh)[])[("way_bridge_hub", BridgeHub(paved)), ("way_bridge", Bridge(SIDE, paved)), ("way_bridge_diagonal", Bridge(CORNER, paved))])
        yield return new Model($"terrain/{name}{finish}", mesh) { Grounded = false, Reach = .14, Wash = .8 };
    }
  }

  private static double Crown(double x, double high = CROWN) => high * Math.Max(0, 1 - (x * x / (HALF * HALF)));

  /// <summary>Lays something flat on the back of the road.</summary>
  private static Mesh Bent(Mesh mesh, double high = CROWN) => mesh.Map(p => p with { Y = p.Y + Crown(p.X, high) });

  // On land ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// The bed from one end to the other, and the trodden ground on both sides of it. The edges wander, but at both ends they are where
  /// everybody expects them.
  /// </summary>
  private static Mesh Bed(double length, Paint paint, int seed, Func<double, double>? narrow = null) {
    var dice = new Dice(seed);
    var parts = (int)Math.Round(length / .058);
    var m = new Mesh();
    // Across: outer edge of the grass, edge of the bed, and three points on its back.
    double[] across = [-1, -.55, 0, .55, 1];
    var rows = new List<(double Z, double Left, double Right, double Out, double In)>();
    for (var i = 0; i <= parts; i++) {
      var ends = i == 0 || i == parts;
      double J(double amount) => ends ? 0 : dice.Jitter(amount);
      rows.Add((length * i / parts, J(.008), J(.008), J(.010), J(.010)));
    }
    for (var i = 0; i < parts; i++) {
      var (a, b) = (rows[i], rows[i + 1]);
      double Wide(double z) => narrow?.Invoke(z / length) ?? 1;
      V3 P((double Z, double Left, double Right, double Out, double In) row, double at) {
        var x = at * HALF * Wide(row.Z);
        if (at <= -1) x += row.Left * Wide(row.Z);
        if (at >= 1) x += row.Right * Wide(row.Z);
        return (x, Math.Abs(at) >= 1 ? .0015 : Crown(at * HALF) + .0015, row.Z);
      }
      V3 G((double Z, double Left, double Right, double Out, double In) row, int side) =>
        (side * ((HALF + (VERGE * Verge(row.Z))) * Wide(row.Z) + (side < 0 ? row.Out : row.In)), -.0065, row.Z);
      // Across a corner there may be water on both sides: grass would hang in the air there.
      double Verge(double z) => length > SIDE ? Math.Clamp((length - z) / .11, .03, 1) : 1;
      for (var k = 0; k + 1 < across.Length; k++) m.Polys.Add(new Poly([P(a, across[k]), P(b, across[k]), P(b, across[k + 1]), P(a, across[k + 1])], paint, smooth: true));
      m.Polys.Add(new Poly([G(a, -1), G(b, -1), P(b, -1), P(a, -1)], Tint.Shade, smooth: true));
      m.Polys.Add(new Poly([P(a, 1), P(b, 1), G(b, 1), G(a, 1)], Tint.Shade, smooth: true));
    }
    return m.FaceUp();
  }

  /// <summary>
  /// Flat stone with uneven corners, lying on the back of the road. The fitted ones leave less room between them and are almost level: if they
  /// really were, two roads of them would lie in one plane where they cross, and flicker.
  /// </summary>
  private static Mesh Cobble(double x, double z, double w, double d, Dice dice, Paint paint, bool fitted = false) {
    double J() => fitted ? dice.Range(.93, 1.02) : dice.Range(.80, 1.06);
    double hw = w / 2, hd = d / 2, cut = fitted ? dice.Range(.68, .84) : dice.Range(.35, .65);
    (double, double)[] outline = [(x + (hw * J()), z - (hd * cut)), (x + (hw * J()), z + (hd * cut)), (x + (hw * cut), z + (hd * J())), (x - (hw * cut), z + (hd * J())), (x - (hw * J()), z + (hd * cut)), (x - (hw * J()), z - (hd * cut)), (x - (hw * cut), z - (hd * J())), (x + (hw * cut), z - (hd * J()))];
    return fitted ? Slab(outline, PAVED, paint, .0026).Map(p => p with { Y = p.Y + (Crown(p.X) * .15) }) : Bent(Slab(outline, .0070, paint, .0026));
  }

  /// <summary>Never two of the same color next to each other, and as many of each: a patch of one color would come back on every tile.</summary>
  private static Paint StonePaint(int row, int across) => (((row * 3) + (across * 2)) % 5) switch { 0 => Granite.Light, 1 => Sand, 2 => Cream.Shade, 3 => Granite, _ => Sand.Light };
  private static Paint FlagPaint(Dice dice) => dice.Next() switch { < .40 => Cream, < .80 => Cream.Light, < .92 => Cream.Shade, _ => Sand.Light };
  /// <summary>Round, like the money that goes by. Between slabs they hardly stand out: in a village without a city there is sand right above them.</summary>
  private static Mesh Stud(double z, double on = CROWN, double high = .0084) => Lathe(8, Gold, .0022, (.0185, on), (.0170, on + high)).Smooth(false).Move(0, 0, z);

  private static Mesh Arm(double length, bool paved) {
    var m = Bed(length, Clay, length > .6 ? 12 : 7);
    var far = length > .6;
    var dice = new Dice(far ? 31 : 26);
    var rows = far ? 8 : 5;
    var step = (length - HUB) / rows;
    if (paved) {
      // Laid in bond: no joint goes from one side to the other, except where the neighbor begins.
      foreach (var s in (int[])[-1, 1]) {
        var z = HUB - .012;
        while (z < length - .001) {
          var next = length - z < step * 1.45 ? length : z + (step * (s > 0 && z < HUB ? .55 : dice.Range(.84, 1.14)));
          m.Add(Cobble(s * .0372, (z + next) / 2, .0730, next - z - .0045, dice, FlagPaint(dice), fitted: true));
          z = next;
        }
      }
      var studs = far ? 6 : 4;
      for (var i = 0; i < studs; i++) m.Add(Stud(HUB + ((length - HUB) * (i + .5) / studs)));
      return m;
    }
    for (var i = 0; i < rows; i++) {
      var z = HUB + ((i + .5) * step);
      // Two or three across, never in line with the ones before.
      if ((i + rows) % 2 == 0) {
        var split = dice.Jitter(.010);
        m.Add(Cobble(-.036 + (split / 2), z, .066 + split, step * .92, dice, StonePaint(i, 0)), Cobble(.036 + (split / 2), z + dice.Jitter(.004), .066 - split, step * .86, dice, StonePaint(i, 1)));
      }
      else {
        m.Add(Cobble(dice.Jitter(.006), z, .058, step * .94, dice, StonePaint(i, 1)), Cobble(-.053, z + dice.Jitter(.008), .038, step * .74, dice, StonePaint(i, 0)), Cobble(.053, z + dice.Jitter(.008), .038, step * .78, dice, StonePaint(i, 2)));
      }
    }
    return m;
  }

  /// <summary>What lies in the middle, whatever comes from the sides. It isn't wider than the road: a road isn't a row of buttons.</summary>
  private static Mesh Hub(bool paved) {
    var m = new Mesh();
    const int SIDES = 16;
    var dice = new Dice(paved ? 8 : 5);
    V3 P(int i, double r, double y) => new V3(0, y, r).Rotate((0, 1, 0), i * 360.0 / SIDES);
    var (flat, edge, grass) = (.062, HALF + .004, HALF + VERGE);
    for (var i = 0; i < SIDES; i++) {
      m.Polys.Add(new Poly([(0, CROWN + .0022, 0), P(i, flat, CROWN + .0018), P(i + 1, flat, CROWN + .0018)], Clay, smooth: true));
      m.Polys.Add(new Poly([P(i, flat, CROWN + .0018), P(i, edge, .0015), P(i + 1, edge, .0015), P(i + 1, flat, CROWN + .0018)], Clay, smooth: true));
      m.Polys.Add(new Poly([P(i, edge, .0015), P(i, grass, -.0065), P(i + 1, grass, -.0065), P(i + 1, edge, .0015)], Tint.Shade, smooth: true));
    }
    m.FaceUp();
    // They lie flat here: there is no left and no right.
    Mesh Flat(Mesh stone) => stone.Map(p => p with { Y = p.Y - Crown(p.X) + CROWN + .0004 });
    if (paved) {
      // Six flagstones cut to fit around a seventh, with a larger stud in it. They lie on whatever comes from the sides.
      const double UP = .0014;
      for (var i = 0; i < 6; i++) {
        const double GAP = 2.4;
        (double, double) Q(double angle, double r) { var (sin, cos) = Math.SinCos(angle * Math.PI / 180); return (sin * r, cos * r); }
        m.Add(Flat(Slab([Q(GAP + 1.5, .036), Q(30, .038), Q(60 - GAP - 1.5, .036), Q(60 - GAP, .088), Q(30, .0915), Q(GAP, .088)], .0070, i % 3 == 1 ? Cream : i == 5 ? Cream.Shade : Cream.Light, .0026).Turn(i * 60)).Map(p => p with { Y = p.Y + Crown(p.X) + UP }));
      }
      return m.Add(Lathe(6, Cream, .0026, (.0325, CROWN), (.0325, CROWN + .0074 + UP)).Smooth(false).Turn(30), Lathe(10, Gold, .0024, (.0225, CROWN + .004), (.0210, CROWN + .0098)).Smooth(false));
    }
    for (var i = 0; i < 5; i++) m.Add(Flat(Cobble(0, 0, .050, .044, dice, StonePaint(i, i % 2))).Move(0, 0, .058).Turn((i * 72) + dice.Jitter(6)));
    return m.Add(Flat(Cobble(0, 0, .050, .046, dice, Sand.Light)));
  }

  /// <summary>For a way that goes no farther yet: from the middle towards +Z it gets narrower, and ends in the grass.</summary>
  private static Mesh End(bool paved) {
    const double LENGTH = .300;
    var m = Bed(LENGTH, Clay, 15, t => t < .35 ? 1 : Math.Sqrt(Math.Max(.0004, 1 - Math.Pow((t - .35) / .65, 2))));
    var dice = new Dice(18);
    if (paved) return m.Add(Cobble(-.036, .128, .068, .072, dice, Cream, fitted: true), Cobble(.036, .118, .068, .052, dice, Cream.Light, fitted: true), Cobble(.034, .180, .060, .062, dice, Cream, fitted: true), Cobble(-.030, .200, .056, .062, dice, Cream.Light, fitted: true), Cobble(.010, .254, .050, .036, dice, Cream.Shade), Stud(.150));
    return m.Add(Cobble(-.034, .140, .060, .062, dice, Sand.Light), Cobble(.036, .146, .056, .058, dice, Granite.Light), Cobble(.006, .208, .056, .052, dice, Sand), Cobble(-.046, .204, .030, .036, dice, Cream.Shade), Cobble(.010, .316, .034, .030, dice, Sand.Light).Lift(-.004), Cobble(-.040, .286, .024, .022, dice, Sand).Lift(-.004));
  }

  // Over the water ----------------------------------------------------------------------------------------------------------------------

  private static Mesh Bridge(double length, bool paved) {
    var dice = new Dice(5);
    var m = new Mesh();
    var planks = (int)Math.Round((length - .060) / .055);
    var step = (length - .040) / planks;
    for (var i = 0; i < planks; i++) {
      var wood = paved ? (i % 2 == 0 ? Birch : Birch.Light) : dice.Next() switch { < .35 => Oak.Light, < .55 => Clay, _ => Oak };
      m.Add(Bent(Box(.176 + dice.Jitter(.006), .018, step - .006, wood, .0035).Refine(.09).Move(dice.Jitter(.003), DECK - .018, .040 + ((i + .5) * step)), ARCH));
      if (paved && i % 2 == 1) m.Add(Stud(.040 + ((i + .5) * step), ARCH, .0092).Lift(DECK + .0005 - ARCH));
    }
    foreach (var s in (int[])[-1, 1]) {
      // Beams below, and a rail that sags a little from post to post.
      m.Add(Shapes.Block(.020, .026, length - .02, Walnut, .003).Move(s * .062, DECK - .028, (length / 2) + .01));
      double[] posts = length > .6 ? [.140, .400, length - .050] : [.140, length - .050];
      foreach (var z in posts) {
        m.Add(Lathe(7, Walnut, .003, (.0150, -.10), (.0125, DECK + .062)).Smooth(false).Move(s * .0872, 0, z), Lathe(7, paved ? Gold : Birch, .002, (.0165, DECK + .058), (.0165, DECK + .068), (.004, DECK + .080)).Smooth(false).Move(s * .086, 0, z));
      }
      for (var i = 0; i + 1 < posts.Length; i++) m.Add(Tube(Curve(3, (s * .086, DECK + .048, posts[i]), (s * .087, DECK + .034, (posts[i] + posts[i + 1]) / 2), (s * .086, DECK + .048, posts[i + 1])), [.0055], Cream, 4));
      // A brace from the last post to the beam.
      m.Add(Box(.013, .110, .013, Walnut, 0).Aim((0, .75, -.66)).Move(s * .076, DECK - .100, length - .052));
    }
    return m;
  }

  private static Mesh BridgeHub(bool paved) {
    var m = Lathe(12, Walnut, .003, (.100, DECK - .030), (.104, DECK - .012)).Smooth(false).Add(Lathe(12, paved ? Birch : Oak, .004, (.110, DECK - .018), (.108, DECK + .0078)).Smooth(false));
    m.Add(Lathe(12, paved ? Birch.Light : Oak.Light, .003, (.074, DECK + .004), (.072, DECK + .0100)).Smooth(false));
    m.Add(paved ? Lathe(10, Gold, .0024, (.0225, DECK + .006), (.0210, DECK + .0140)).Smooth(false) : Lathe(8, Clay, .002, (.026, DECK + .006), (.024, DECK + .0120)).Smooth(false));
    foreach (var a in (double[])[45, 135, 225, 315]) m.Add(Lathe(7, Walnut, .003, (.019, -.10), (.016, DECK - .008)).Smooth(false).Move(0, 0, .078).Turn(a));
    return m;
  }
}
