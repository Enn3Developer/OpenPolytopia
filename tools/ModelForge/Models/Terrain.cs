using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// The board itself. Tiles are one unit wide and have their playing surface at y = 0; pieces that run along an
/// edge are drawn on the +Z edge of the tile, roads run from the center towards +Z.
/// </summary>
public static class Terrain {
  private const double TILE = .4925;

  public static IEnumerable<Model> All() {
    foreach (var (i, seed) in ((string, int)[])[("a", 3), ("b", 8), ("c", 21)]) yield return new Model("terrain/land_" + i, Land(seed)) { Grounded = false, Wash = .55 };
    yield return new Model("terrain/water", Water()) { Grounded = false, Wash = 0 };
    foreach (var (i, emblem) in ((string, Func<Mesh>)[])[("a", Compass), ("b", Swirl), ("c", Knot)]) yield return new Model("terrain/fog_" + i, Fog(emblem())) { Grounded = false, Wash = .55 };
    yield return new Model("terrain/shore", Shore()) { Grounded = false, Wash = .4 };
    yield return new Model("terrain/shore_corner", ShoreCorner()) { Grounded = false, Wash = .4 };
    foreach (var (i, puffs) in ((string, (double X, double Z, double R)[])[])[("a", _heap), ("b", _bank), ("c", _tuft)]) yield return new Model("terrain/cloud_" + i, Cloud(puffs)) { Grounded = false, Wash = .5 };
    yield return new Model("terrain/ruin_flame", RuinFlame()) { Grounded = false, Wash = .3 };

    yield return new Model("terrain/road", Road(.5)) { Reach = .1 };
    yield return new Model("terrain/road_diagonal", Road(.7071)) { Reach = .1 };
    yield return new Model("terrain/road_hub", RoadHub()) { Reach = .1 };
    yield return new Model("terrain/bridge", Bridge(.5)) { Grounded = false, Reach = .2 };
    yield return new Model("terrain/bridge_diagonal", Bridge(.7071)) { Grounded = false, Reach = .2 };
    yield return new Model("terrain/bridge_hub", BridgeHub()) { Grounded = false, Reach = .2 };

    yield return new Model("terrain/route", Dash()) { Grounded = false, Wash = 0 };
    yield return new Model("terrain/root", Root(.5)) { Reach = .06 };
    yield return new Model("terrain/root_diagonal", Root(.7071)) { Reach = .06 };

    yield return new Model("terrain/border", BorderRail()) { Reach = .06 };
    yield return new Model("terrain/border_post", BorderPost()) { Reach = .06 };
    yield return new Model("terrain/border_buoys", BorderBuoys()) { Grounded = false, Reach = .06 };
    yield return new Model("terrain/border_buoy", Buoy()) { Grounded = false, Reach = .06 };

    yield return new Model("terrain/ice", Ice()) { Reach = .1 };
    yield return new Model("terrain/algae", AlgaeMat()) { Reach = .1 };
    yield return new Model("terrain/flooded", Flooded()) { Reach = .06 };
    yield return new Model("terrain/canal", Canal()) { Reach = .06 };
    yield return new Model("terrain/spores", Spores()) { Reach = .1 };
    yield return new Model("terrain/reef", Reef()) { Grounded = false, Reach = .1 };
  }

  /// <summary>Square with cut corners, as every block of the board is sawn.</summary>
  private static (double, double)[] Sawn(double s, double c) => [(s, c), (c, s), (-c, s), (-s, c), (-s, -c), (-c, -s), (c, -s), (s, -c)];

  /// <summary>
  /// Block of wood: a painted top glued on raw layers. The top is planed by hand, so it is never perfectly flat
  /// (at most 4 thousandths below y = 0, always flush in the rim).
  /// </summary>
  private static Mesh Block(int seed, Paint top, Paint rim, Paint cliff, Paint glue, Paint body) {
    var m = new Mesh();
    var dice = new Dice(seed);
    const int N = 5;
    const double IN = TILE - .020;
    var grid = new V3[N + 1, N + 1];
    for (var i = 0; i <= N; i++) {
      for (var j = 0; j <= N; j++) {
        var edge = i is 0 or N || j is 0 or N;
        double x = -IN + (2 * IN * i / N), z = -IN + (2 * IN * j / N);
        grid[i, j] = edge ? new V3(x, 0, z) : new V3(x + dice.Jitter(.045), -dice.Range(0, .0045), z + dice.Jitter(.045));
      }
    }
    // Cut corners.
    const double C = .026;
    for (var i = 0; i < N; i++) {
      for (var j = 0; j < N; j++) {
        V3 a = grid[i, j], b = grid[i + 1, j], c = grid[i + 1, j + 1], d = grid[i, j + 1];
        var cell = new Mesh();
        if (i == 0 && j == 0) cell.Polys.Add(new Poly([a + new V3(0, 0, C), d, c, b, a + new V3(C, 0, 0)], top));
        else if (i == N - 1 && j == 0) cell.Polys.Add(new Poly([a, d, c, b + new V3(0, 0, C), b - new V3(C, 0, 0)], top));
        else if (i == N - 1 && j == N - 1) cell.Polys.Add(new Poly([a, d, c - new V3(C, 0, 0), c - new V3(0, 0, C), b], top));
        else if (i == 0 && j == N - 1) cell.Polys.Add(new Poly([a, d - new V3(0, 0, C), d + new V3(C, 0, 0), c, b], top));
        else if (((i + j) & 1) == 0) { cell.Polys.Add(new Poly([a, d, c], top)); cell.Polys.Add(new Poly([a, c, b], top)); }
        else { cell.Polys.Add(new Poly([a, d, b], top)); cell.Polys.Add(new Poly([b, d, c], top)); }
        m.Add(cell);
      }
    }
    var side = new Mesh();
    // Rounded rim, painted cliff, a line of glue and the raw wood below.
    void Band(double s0, double c0, double y0, double s1, double c1, double y1, Paint paint) {
      var (lo, hi) = (Sawn(s1, c1), Sawn(s0, c0));
      for (var k = 0; k < 8; k++) {
        var n = (k + 1) % 8;
        side.Polys.Add(new Poly([(hi[k].Item1, y0, hi[k].Item2), (lo[k].Item1, y1, lo[k].Item2), (lo[n].Item1, y1, lo[n].Item2), (hi[n].Item1, y0, hi[n].Item2)], paint));
      }
    }
    Band(IN, IN - C, 0, TILE - .006, TILE - .034, -.006, rim);
    Band(TILE - .006, TILE - .034, -.006, TILE, TILE - .032, -.022, rim);
    Band(TILE, TILE - .032, -.022, TILE, TILE - .032, -.085, cliff);
    Band(TILE, TILE - .032, -.085, TILE - .004, TILE - .036, -.090, glue);
    Band(TILE - .004, TILE - .036, -.090, TILE - .004, TILE - .036, -.112, glue);
    Band(TILE - .004, TILE - .036, -.112, TILE, TILE - .032, -.117, body);
    Band(TILE, TILE - .032, -.117, TILE, TILE - .032, -.360, body);
    return m.FaceUp().Add(side.Outward());
  }

  private static Mesh Land(int seed) => Block(seed, Tint, Tint.Light, Tint.Shade, Birch, Clay);

  /// <summary>Plain slab: the waves are painted by its own shader.</summary>
  private static Mesh Water() {
    var m = new Mesh();
    const double S = .5;
    m.Polys.Add(new Poly([(-S, 0, -S), (-S, 0, S), (S, 0, S), (S, 0, -S)], Sea));
    for (var i = 0; i < 4; i++) m.Polys.Add(new Poly([new V3(-S, 0, S).Rotate((0, 1, 0), i * 90), new V3(-S, -.36, S).Rotate((0, 1, 0), i * 90), new V3(S, -.36, S).Rotate((0, 1, 0), i * 90), new V3(S, 0, S).Rotate((0, 1, 0), i * 90)], Sea.Shade));
    return m;
  }

  // Unexplored tiles lie face down ----------------------------------------------------------------------------

  private static Mesh Fog(Mesh emblem) {
    var m = Block(5, Tint, Tint.Light, Tint.Shade, Birch, Clay);
    // Printed frame.
    foreach (var (s, w) in ((double, double)[])[(.415, .010)]) {
      for (var i = 0; i < 4; i++) m.Add(Hull(Tint.Light, 0, (-s + .055, .0002, s - w), (s - .055, .0002, s - w), (-s + .055, .0002, s), (s - .055, .0002, s), (0, .0022, s - (w / 2))).Turn(i * 90));
      for (var i = 0; i < 4; i++) m.Add(Hull(Tint.Light, 0, (s - .055, .0002, s - w), (s - .055, .0002, s), (s - w, .0002, s - .055), (s, .0002, s - .055), (s - .03, .0022, s - .03)).Turn(i * 90));
    }
    return m.Add(emblem.Lift(.0005));
  }

  private static Mesh Inlay((double X, double Y)[] outline, Paint paint) => Slab([.. outline.Select(p => (p.X, p.Y))], .0028, paint, .0012);

  private static Mesh Compass() {
    var m = new Mesh();
    for (var i = 0; i < 4; i++) {
      m.Add(Inlay([(0, .045), (.026, .070), (.030, .100), (0, .255), (-.030, .100), (-.026, .070)], Tint.Light).Turn(i * 90));
      m.Add(Inlay([(0, .070), (.018, .090), (0, .165), (-.018, .090)], Tint.Light).Turn((i * 90) + 45));
    }
    return m.Add(Ring(.190, .010), Inlay(Circle(.030, 8), Tint.Light));
  }

  private static Mesh Ring(double r, double w) {
    var m = new Mesh();
    for (var i = 0; i < 24; i++) {
      double a = i * Math.Tau / 24, b = (i + 1) * Math.Tau / 24;
      V3 P(double angle, double radius, double y) => new(Math.Sin(angle) * radius, y, Math.Cos(angle) * radius);
      m.Polys.Add(new Poly([P(a, r - w, .002), P(a, r, .002), P(b, r, .002), P(b, r - w, .002)], Tint.Light));
    }
    return m.FaceUp();
  }

  private static Mesh Swirl() {
    var m = Ring(.250, .010);
    // Three breaking waves chasing each other.
    for (var i = 0; i < 3; i++) {
      var wave = new List<(double, double)>();
      for (var k = 0; k <= 10; k++) { var t = k / 10.0; var a = t * 3.6; var r = .215 - (.150 * t); wave.Add((Math.Sin(a) * r, Math.Cos(a) * r)); }
      for (var k = 10; k >= 0; k--) { var t = k / 10.0; var a = t * 3.6; var r = .215 - (.150 * t) - (.052 * Math.Sin(Math.PI * (.12 + (.88 * (1 - t))))); wave.Add((Math.Sin(a) * r, Math.Cos(a) * r)); }
      for (var k = 0; k < 10; k++) {
        (double, double) A = wave[k], B = wave[k + 1], C = wave[20 - k], D = wave[21 - k];
        m.Polys.Add(new Poly([(A.Item1, .002, A.Item2), (B.Item1, .002, B.Item2), (C.Item1, .002, C.Item2), (D.Item1, .002, D.Item2)], Tint.Light));
      }
      m = m.FaceUp().Turn(120);
    }
    return m;
  }

  private static Mesh Knot() {
    var m = Ring(.235, .010);
    for (var i = 0; i < 6; i++) {
      m.Add(Inlay([(0, .055), (.040, .125), (0, .205), (-.040, .125)], Tint.Light).Turn(i * 60));
      m.Add(Inlay(Circle(.016, 6), Tint.Light).Move(0, 0, .185).Turn((i * 60) + 30));
    }
    return m.Add(Inlay(Star(6, .044, .022, .5), Tint.Light));
  }

  // A tall one in the middle of smaller ones, or it looks like a caterpillar.
  private static readonly (double X, double Z, double R)[] _heap = [(0, -.02, .235), (.225, .030, .160), (-.215, .020, .170), (.085, .135, .135), (-.105, .125, .125)];
  private static readonly (double X, double Z, double R)[] _bank = [(.090, -.02, .225), (-.140, 0, .185), (.310, .035, .130), (-.320, .030, .115), (-.010, .130, .130), (.190, .115, .110)];
  private static readonly (double X, double Z, double R)[] _tuft = [(0, 0, .195), (.170, .030, .120), (-.165, .025, .130), (.030, .115, .105)];

  /// <summary>Turned balls glued together and planed flat below: a cloud that rests on the unexplored tiles, its front towards +Z.</summary>
  private static Mesh Cloud((double X, double Z, double R)[] puffs) {
    var m = new Mesh();
    foreach (var (x, z, r) in puffs) {
      // The bigger, the higher it rises; whatever hangs below the table is cut away.
      m.Add(Ball(r, Snow, 18, 12).Scale(1, .92, 1).Move(x, r * .40, z).Map(p => p with { Y = Math.Max(0, p.Y) }));
    }
    return m.Repaint((c, n, p) => c.Y < .050 ? Sky.Light : n.Y < .18 ? Snow : Snow.Light);
  }

  /// <summary>The colors that Elyrion see dance over a ruin, even through the clouds.</summary>
  private static Mesh RuinFlame() {
    var m = Mesh.Of(Lathe(12, GlowPearl, 0, (.105, 0), (.085, .016), (0, .022)));
    foreach (var (paint, turn, away, size, lean) in ((Paint, double, double, double, double)[])[
      (GlowFire, 20, .020, 1.00, 6), (GlowMagic, 110, .070, .78, 13), (GlowSpirit, 200, .070, .84, 13), (GlowLava, 290, .070, .70, 13), (GlowFrost, 335, .085, .56, 17), (GlowToxic, 65, .085, .52, 17),
    ]) {
      m.Add(Lathe(8, paint, 0, (.012, 0), (.056, .060), (.062, .110), (.046, .190), (.022, .285), (0, .380)).Scale(size)
        .Map(p => new V3(p.X + (Math.Sin(p.Y * 13) * .018), p.Y, p.Z)).Tip(lean).Move(0, .010, away).Turn(turn).Wind(p => p.Y * 2.4));
    }
    foreach (var (x, y, z, paint) in ((double, double, double, Paint)[])[(.090, .330, .030, GlowMagic), (-.075, .390, .050, GlowFire), (.020, .450, -.050, GlowSpirit), (-.110, .260, -.060, GlowFrost)]) m.Add(Ball(.013, paint, 7, 5).Move(x, y, z).Wind(_ => 1));
    return m;
  }

  // Coast -------------------------------------------------------------------------------------------------------

  /// <summary>Low beach along the foot of a tile, reaching into the water. Top at the height of the water (y = 0).</summary>
  private static Mesh Shore() {
    var dice = new Dice(4);
    const int N = 9;
    var m = new Mesh();
    V3[] back = new V3[N + 1], crest = new V3[N + 1], tip = new V3[N + 1];
    for (var i = 0; i <= N; i++) {
      var x = -.5 + ((double)i / N);
      var inner = i is 0 or N ? 0 : dice.Jitter(.012);
      back[i] = (x, .046, .478);
      crest[i] = (x, .034, .530 + inner);
      tip[i] = (x, -.012, .592 + (inner * 1.6));
    }
    for (var i = 0; i < N; i++) {
      m.Polys.Add(new Poly([back[i], crest[i], crest[i + 1], back[i + 1]], Tint.Light));
      m.Polys.Add(new Poly([crest[i], tip[i], tip[i + 1], crest[i + 1]], Tint));
    }
    return m.FaceUp();
  }

  /// <summary>Fills the outer corner between two beaches (tile corner +X +Z).</summary>
  private static Mesh ShoreCorner() {
    var m = new Mesh();
    V3 At(double a, double r, double y) => new(.5 + (Math.Sin(a) * r), y, .5 + (Math.Cos(a) * r));
    for (var i = 0; i < 4; i++) {
      double a = i * Math.PI / 8, b = (i + 1) * Math.PI / 8;
      m.Polys.Add(new Poly([(.480, .046, .480), At(a, .030, .034), At(b, .030, .034)], Tint.Light));
      m.Polys.Add(new Poly([At(a, .030, .034), At(a, .092, -.012), At(b, .092, -.012), At(b, .030, .034)], Tint));
    }
    return m.FaceUp();
  }

  // Roads: flagstones set in the ground ----------------------------------------------------------------------------

  private static Mesh Road(double length) {
    var dice = new Dice(length > .6 ? 12 : 7);
    var m = Hull(Sand.Shade, .002, (-.068, 0, .030), (.068, 0, .030), (-.068, 0, length), (.068, 0, length), (-.062, .006, .030), (.062, .006, .030), (-.062, .006, length), (.062, .006, length));
    var rows = (int)Math.Round((length - .05) / .085);
    var step = (length - .060) / rows;
    for (var i = 0; i < rows; i++) {
      var z = .060 + ((i + .5) * step);
      var split = dice.Jitter(.022);
      foreach (var (x0, x1) in ((double, double)[])[(-.060, split - .004), (split + .004, .060)]) {
        double w = x1 - x0, cx = (x0 + x1) / 2, d = step - .010;
        m.Add(Box(w, .016 + dice.Jitter(.003), d, dice.Next() < .3 ? Sand.Light : Cream, .004, w * .90, d * .90).Turn(dice.Jitter(3)).Move(cx, .002, z));
      }
    }
    return m;
  }

  private static Mesh RoadHub() {
    var m = Lathe(14, Sand.Shade, .002, (.088, 0), (.082, .007)).Smooth(false);
    m.Add(Lathe(7, Cream, .004, (.036, .002), (.032, .020)).Smooth(false));
    for (var i = 0; i < 6; i++) m.Add(Hull(i % 2 == 0 ? Sand.Light : Cream, .004, (-.013, .002, .042), (.013, .002, .042), (-.027, .002, .078), (.027, .002, .078), (-.012, .017, .044), (.012, .017, .044), (-.024, .017, .075), (.024, .017, .075)).Turn((i * 60) + 12));
    return m;
  }

  // Bridges: the deck is level with the land, .16 above the water -----------------------------------------------------------

  private const double DECK = .160;

  private static Mesh Bridge(double length) {
    var dice = new Dice(5);
    var m = new Mesh();
    var planks = (int)Math.Round((length - .060) / .062);
    var step = (length - .050) / planks;
    for (var i = 0; i < planks; i++) m.Add(Box(.172 + dice.Jitter(.006), .018, step - .008, dice.Next() < .4 ? Oak.Light : Oak, .004).Move(dice.Jitter(.003), DECK - .012, .050 + ((i + .5) * step)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Block2(.018, .022, length - .02, Walnut).Move(s * .066, DECK - .024, (length / 2) + .01));
      // Posts and rope rail.
      foreach (var z in (double[])[.110, length - .060]) m.Add(Lathe(7, Walnut, .003, (.014, -.10), (.012, DECK + .058)).Smooth(false).Move(s * .084, 0, z), Ball(.013, Birch, 6, 4).Move(s * .084, DECK + .062, z));
      m.Add(Tube(Curve(3, (s * .084, DECK + .048, .110), (s * .084, DECK + .030, (.05 + length) / 2), (s * .084, DECK + .048, length - .060)), [.0045], Cream, 4));
    }
    return m;
  }

  private static Mesh Block2(double w, double h, double d, Paint paint) => Shapes.Block(w, h, d, paint, .004);

  private static Mesh BridgeHub() {
    var m = Lathe(10, Oak, .004, (.106, DECK - .012), (.104, DECK + .006)).Smooth(false);
    m.Add(Lathe(10, Oak.Light, .003, (.070, DECK), (.067, DECK + .010)).Smooth(false));
    foreach (var a in (double[])[45, 135, 225, 315]) m.Add(Lathe(7, Walnut, .003, (.016, -.10), (.014, DECK - .006)).Smooth(false).Move(Math.Sin(a * Math.PI / 180) * .080, 0, Math.Cos(a * Math.PI / 180) * .080));
    return m;
  }

  // Trade -------------------------------------------------------------------------------------------------------------------------

  /// <summary>Little plank floating along +Z: many of them in a row are a way over the sea.</summary>
  private static Mesh Dash() => Slab([(.021, -.050), (.021, .050), (0, .068), (-.021, .050), (-.021, -.050), (0, -.068)], .013, Tint, .004);

  /// <summary>Roots of a mycelium, from the middle of the tile towards +Z, half out of the ground.</summary>
  private static Mesh Root(double length) {
    var m = new Mesh();
    foreach (var (side, wave, r, paint) in ((double, double, double, Paint)[])[(.018, .034, .0185, Plum), (-.024, -.030, .0125, Plum.Light)]) {
      var path = Enumerable.Range(0, 9).Select(i => { var t = i / 8.0; return new V3((side * (1 - t)) + (Math.Sin(t * Math.PI * (length > .6 ? 3 : 2)) * wave), .006 + (.005 * Math.Sin(t * 11)), t * length); }).ToArray();
      m.Add(Tube(path, [r], paint, 6));
    }
    foreach (var (t, x) in ((double, double)[])[(.22, .040), (.55, -.042), (.80, .032)]) m.Add(Ball(.012, GlowToxic, 7, 4).Move(x, .012, t * length));
    return m;
  }

  // Territory -----------------------------------------------------------------------------------------------------------------

  private const double RAIL = .468;

  /// <summary>Painted rail on a pale strip along the +Z edge of the tile.</summary>
  private static Mesh BorderRail() => Mesh.Of(
    Hull(Cream, 0, (-.500, 0, RAIL - .031), (.500, 0, RAIL - .031), (-.500, 0, RAIL + .031), (.500, 0, RAIL + .031), (-.500, .008, RAIL - .031), (.500, .008, RAIL - .031), (-.500, .008, RAIL + .031), (.500, .008, RAIL + .031)),
    Hull(Tint, .005, (-.500, 0, RAIL - .022), (.500, 0, RAIL - .022), (-.500, 0, RAIL + .022), (.500, 0, RAIL + .022), (-.500, .034, RAIL - .016), (.500, .034, RAIL - .016), (-.500, .034, RAIL + .016), (.500, .034, RAIL + .016)),
    BorderPin(-.250), BorderPin(.250));

  private static Mesh BorderPin(double x) => Lathe(8, Tint.Light, .003, (.014, .028), (.012, .044)).Smooth(false).Move(x, 0, RAIL);

  /// <summary>Turned post for the corners of the territory, centered on the origin.</summary>
  private static Mesh BorderPost() => Lathe(10, Tint, .004, (.038, 0, Cream), (.036, .010, Cream), (.033, .012), (.030, .044), (.019, .053), (.028, .072), (.021, .093), (0, .104)).Smooth(false);

  /// <summary>On water the border is a rope with painted floats.</summary>
  private static Mesh BorderBuoys() {
    var m = Tube(Curve(5, (-.500, .012, RAIL), (-.250, .002, RAIL - .006), (0, .010, RAIL + .004), (.250, .002, RAIL - .004), (.500, .012, RAIL)), [.0075], Cream, 5);
    foreach (var x in (double[])[-.375, -.125, .125, .375]) m.Add(Lathe(9, Tint, .003, (0, -.040), (.021, -.026, Tint), (.026, -.006, Tint), (.026, .006, Cream), (.021, .022, Tint), (0, .038)).Smooth(false).Roll(90).Move(x, .010, RAIL));
    return m;
  }

  private static Mesh Buoy() => Lathe(10, Tint, .004, (.024, -.036), (.040, -.004, Tint), (.040, .016, Cream), (.033, .034, Tint), (.013, .070), (0, .080)).Smooth(false);

  // Overlays ----------------------------------------------------------------------------------------------------------------------

  private static Mesh Ice() => FrozenSheet();

  private static Mesh FrozenSheet() {
    var m = Slab([(.482, .30), (.468, .442), (.36, .482), (.05, .470), (-.28, .484), (-.452, .460), (-.484, .30), (-.470, -.02), (-.482, -.33), (-.448, -.462), (-.25, -.480), (.12, -.470), (.40, -.484), (.472, -.44), (.484, -.18), (.470, .06)], .036, Sky, .012, top: Paints.Ice);
    // Cracks and drifts of snow.
    foreach (var path in (V3[][])[[(-.40, 0, -.22), (-.18, 0, -.12), (-.05, 0, .06), (.17, 0, .10), (.36, 0, .30)], [(-.05, 0, .06), (-.14, 0, .24), (-.10, 0, .40)], [(-.18, 0, -.12), (-.10, 0, -.34)], [(.17, 0, .10), (.30, 0, -.10), (.28, 0, -.30)]]) {
      for (var i = 0; i + 1 < path.Length; i++) {
        V3 d = (path[i + 1] - path[i]).Unit, side = new V3(d.Z, 0, -d.X) * .0045;
        m.Add(Hull(Sky.Shade, 0, path[i] - side + new V3(0, .0355, 0), path[i] + side + new V3(0, .0355, 0), path[i + 1] - side + new V3(0, .0355, 0), path[i + 1] + side + new V3(0, .0355, 0), V3.Lerp(path[i], path[i + 1], .5) + new V3(0, .0372, 0)));
      }
    }
    foreach (var (x, z, r, seed) in ((double, double, double, int)[])[(-.33, .33, .10, 2), (.36, -.38, .085, 4), (.39, .02, .06, 6)]) m.Add(Rock(r, .022, r * .8, 14, seed, Snow, .003, .1, 0).Move(x, .033, z));
    return m;
  }

  private static Mesh AlgaeMat() {
    var dice = new Dice(9);
    var m = new Mesh();
    foreach (var (x, z, r, p) in ((double, double, double, Paint)[])[(-.16, -.14, .27, Moss), (.20, .10, .25, Moss), (-.20, .25, .20, Leaf), (.24, -.26, .18, Leaf), (.02, .02, .16, Lime), (-.36, .02, .11, Lime), (.06, .36, .11, Lime)]) {
      var phase = dice.Range(0, 9);
      m.Add(Slab([.. Enumerable.Range(0, 13).Select(i => { var a = i * Math.Tau / 13; var k = r * (1 + (.16 * Math.Sin((a * 3) + phase)) + dice.Jitter(.07)); return (Math.Sin(a) * k, Math.Cos(a) * k); })], .012 + (r < .19 ? .010 : 0), p, .004).Move(x, r < .12 ? .006 : 0, z));
    }
    foreach (var (x, z, r) in ((double, double, double)[])[(-.28, -.30, .020), (.33, .28, .024), (.10, -.12, .017), (-.06, .22, .020), (.38, -.10, .015)]) m.Add(Ball(r, GlowToxic, 7, 4).Move(x, .020, z));
    return m;
  }

  /// <summary>A pool as wide as the tile lets it be: the land goes on around it, and below it.</summary>
  private static Mesh Flooded() {
    const double SQUARE = 3.6;
    const int SIDES = 24;
    static (double, double)[] Shore(double k, double wobble) => [.. Enumerable.Range(0, SIDES).Select(i => {
      var a = (i + .5) * Math.Tau / SIDES;
      var (sin, cos) = Math.SinCos(a);
      var r = k / Math.Pow(Math.Pow(Math.Abs(sin), SQUARE) + Math.Pow(Math.Abs(cos), SQUARE), 1 / SQUARE) * (1 + (wobble * (Math.Sin((a * 3) + 1) + (.6 * Math.Sin((a * 7) + 2)))));
      return (sin * r, cos * r);
    })];
    var m = Mesh.Of(Slab(Shore(.418, .010), .0045, Snow, 0), Slab(Shore(.398, .012), .0060, Sea.Light, 0), Slab(Shore(.300, .035), .0072, Sea, 0));
    // Two sandbanks in opposite corners, and a few strokes where the water moves.
    foreach (var (x, z, w, d, turn) in ((double, double, double, double, double)[])[(-.262, -.252, .070, .040, 38), (.270, .240, .052, .030, 50)]) m.Add(Slab([.. Enumerable.Range(0, 10).Select(i => { var a = i * Math.Tau / 10; return (Math.Sin(a) * w, Math.Cos(a) * d); })], .0105, Sand.Light, 0).Turn(turn).Move(x, 0, z));
    foreach (var (x, z, w) in ((double, double, double)[])[(.190, -.215, .060), (-.200, .150, .070), (.040, .285, .045)]) m.Add(Slab([(-w, .004), (-w * .3, -.006), (w * .4, -.007), (w, .003), (w * .4, .001), (-w * .3, .002)], .0080, Snow, 0).Turn(-45).Move(x, 0, z));
    return m;
  }

  /// <summary>
  /// The canal from the pool of a tile to the edge towards +Z, where the next one begins. Its water is a hair lower than the one of
  /// the pool, and higher than the foam that it has to cut through.
  /// </summary>
  private static Mesh Canal() {
    static (double, double)[] Bed(double w) => [(w, .300), (w * 1.02, .380), (w * .96, .440), (w, .5), (-w, .5), (-w * 1.04, .440), (-w * .98, .380), (-w, .300)];
    return Mesh.Of(Slab(Bed(.152), .0040, Snow, 0), Slab(Bed(.132), .0055, Sea.Light, 0), Slab([(.060, .270), (.066, .400), (.058, .5), (-.058, .5), (-.068, .400), (-.060, .270)], .0068, Sea, 0));
  }

  /// <summary>
  /// What the people of the sea build on where there is nothing to build on: a table of coral, planed until a house stands
  /// straight. The waterline is at y = 0.
  /// </summary>
  private static Mesh Reef() {
    const double TOP = .050;
    var m = Mesh.Of(Torus(.448, .012, Snow, 28, 5).Scale(1, .6, 1).Lift(.002), Lathe(11, Coral.Shade, .010, (.400, -.090), (.436, -.010, Coral), (.428, .026, Sand), (.402, TOP, Sand.Light)).Smooth(false).Whittle(.010, 6));
    foreach (var (a, h, p) in ((double, double, Paint)[])[(28, .085, Magenta), (118, .110, Coral), (152, .070, Magenta), (232, .095, Coral), (300, .080, Magenta)]) {
      var (sin, cos) = Math.SinCos(a * Math.PI / 180);
      double x = sin * .418, z = cos * .418;
      m.Add(Tube([(x, .010, z), (x * 1.01, .020 + h, z * 1.01)], [.019, .014], p, 6), Ball(.017, p.Light, 7, 5).Move(x * 1.01, .022 + h, z * 1.01));
      m.Add(Tube([(x, .020 + (h * .4), z), (x + (cos * .036), .024 + (h * .86), z - (sin * .036))], [.012, .009], p, 5), Ball(.012, p.Light, 6, 4).Move(x + (cos * .036), .026 + (h * .86), z - (sin * .036)));
    }
    return m.Add(Plate(Star(5, .044, .020), .014, Pumpkin, .004).Tip(-90).Turn(20).Move(.285, TOP + .004, .270));
  }

  private static Mesh Spores() => Mesh.Of(
    Toadstool(.050, .085, Plum, GlowToxic, 3, 4).Move(-.375, 0, -.330), Toadstool(.034, .055, Plum, GlowToxic, 4, 3).Move(-.300, 0, -.395), Toadstool(.044, .075, Magenta, GlowToxic, 5, 4).Move(.380, 0, -.355), Toadstool(.030, .050, Plum, GlowToxic, 6, 3).Move(.395, 0, -.255), Toadstool(.036, .060, Plum, GlowToxic, 7, 3).Move(-.390, 0, .350),
    Ball(.012, GlowToxic, 6, 4).Move(-.23, .10, -.36), Ball(.010, GlowToxic, 6, 4).Move(.31, .13, -.33), Ball(.009, GlowToxic, 6, 4).Move(-.36, .12, -.22), Ball(.011, GlowToxic, 6, 4).Move(.36, .02, .37), Ball(.009, GlowToxic, 6, 4).Move(-.31, .015, .40),
    Slab([.. Enumerable.Range(0, 11).Select(i => { var a = i * Math.Tau / 11; var k = .10 * (1 + (.2 * Math.Sin(a * 3))); return (Math.Sin(a) * k, Math.Cos(a) * k); })], .004, Olive, .001).Move(-.36, 0, -.35),
    Slab([.. Enumerable.Range(0, 11).Select(i => { var a = i * Math.Tau / 11; var k = .085 * (1 + (.2 * Math.Sin((a * 3) + 1))); return (Math.Sin(a) * k, Math.Cos(a) * k); })], .004, Olive, .001).Move(.375, 0, -.32));
}
