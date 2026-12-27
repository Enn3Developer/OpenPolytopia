using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Buildings;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// What a single tribe builds instead of a workshop, or next to it, in all its sizes. The sanctuary and the clathrus have one for every star
/// that they can earn, from 1 to 8. The ice bank goes up to level 30: it has five sizes, and the third is the one that everybody knows.
/// </summary>
public static class Rarities {
  public static IEnumerable<Model> All() {
    for (var level = 1; level <= 8; level++) {
      yield return new Model($"buildings/sanctuary_{level}", Sanctuary(level)) { Wades = true };
      yield return new Model($"buildings/clathrus_{level}", Clathrus(level)) { Wades = true };
    }
    for (var size = 1; size <= 5; size++) yield return new Model($"buildings/ice_bank_{size}", IceBank(size)) { Wades = true };
  }

  private static T At<T>(int level, params T[] values) => values[Math.Min(level, values.Length) - 1];

  private static double[] Taper(int points, params double[] keys) => [.. Enumerable.Range(0, points).Select(i => {
    var t = (double)i / (points - 1) * (keys.Length - 1);
    var k = Math.Min((int)t, keys.Length - 2);
    return keys[k] + ((keys[k + 1] - keys[k]) * (t - k));
  })];

  // Elyrion ------------------------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// Eight stones around a pool that glows, one for every wild animal that may live around it. The ones that have found theirs stand up and
  /// bow to the light, the others still sleep in the moss.
  /// </summary>
  private static Mesh Sanctuary(int level) {
    var (r, pool, ring) = (At(level, .320, .340, .360, .380, .390, .400), At(level, .092, .108, .124, .138, .146, .150), At(level, .238, .256, .276, .296, .304, .310));
    var m = Mesh.Of(Lathe(12, Stone, .008, (r, 0), (r - .015, .030, Moss)).Smooth(false), Lathe(12, Granite, .006, (pool + .065, .030), (pool + .055, .052)).Smooth(false), Lathe(14, GlowSpirit, 0, (pool, .054), (0, .055)), Torus(pool + .008, .014, Granite.Light, 16, 5).Lift(.054));
    // They wake up from the back to the front, on both sides.
    double[] order = [202.5, 247.5, 157.5, 292.5, 112.5, 337.5, 67.5, 22.5];
    Paint[] lights = [GlowSpirit, GlowMagic, GlowFrost, GlowSpirit, GlowMagic, GlowFrost, GlowSpirit, GlowMagic];
    var grown = .80 + (level * .055);
    for (var i = 0; i < order.Length; i++) {
      if (i >= level) {
        m.Add(Rock(.030, .030, .026, 11, 20 + i, Birch, .004, .1, 0).Move(0, .024, ring).Turn(order[i]), Rock(.026, .012, .024, 9, 30 + i, Moss, 0, .1, 0).Move(0, .046, ring).Turn(order[i]));
        continue;
      }
      var tall = grown * (i < 2 ? .345 : i < 4 ? .300 : i < 6 ? .240 : .185);
      m.Add(Mesh.Of(Hull(Birch, .012, (-.036, 0, -.026), (.036, 0, -.026), (-.032, 0, .026), (.032, 0, .026), (-.030, tall * .6, .000), (.030, tall * .6, .000), (-.026, tall * .6, .040), (.026, tall * .6, .040), (-.012, tall, .070), (.012, tall, .070), (0, tall * 1.04, .092)),
        Hull(lights[i], .001, (-.009, tall * .30, .029), (.009, tall * .30, .029), (0, tall * .48, .037), (0, tall * .20, .029), (0, tall * .32, .037))).Move(0, .026, -ring).Turn(order[i] + 180));
      // At the end they wear the colors of whoever looks after them.
      if (level == 8 && i < 6) m.Add(Mesh.Of(Block(.072, .026, .054, Tint, .004), Block(.076, .006, .058, Gold, .001).Lift(-.015)).Tip(12).Move(0, .026 + (tall * .60), -ring + .018).Turn(order[i] + 180));
    }
    // What they bow to.
    var (thick, high, up) = (.026 + (level * .0046), .100 + (level * .021), .150 + (level * .008));
    m.Add(Crystal(thick, high, GlowMagic, 6).Move(0, up, 0));
    var middle = up + (high * .45);
    if (level >= 3) m.Add(Torus(thick * 1.95, .0075, Gold, 18, 5).Tip(20).Roll(12).Lift(middle));
    if (level >= 6) m.Add(Torus(thick * 2.35, .0070, Gold, 20, 5).Tip(-28).Roll(-16).Lift(middle));
    if (level >= 8) m.Add(Torus(thick * 2.75, .0070, Gold, 22, 5).Tip(8).Roll(40).Lift(middle));
    for (var i = 0; i < level; i++) {
      var a = i * 137.5;
      m.Add(Crystal(.014, .046, i % 2 == 0 ? GlowSpirit : GlowFrost, 5).Move(new V3(0, .120 + (i * 37 % 5 * .024) + (level * .006), .090 + (i % 3 * .026)).Rotate((0, 1, 0), a)));
    }
    if (level >= 5) {
      // Garlands from stone to stone.
      foreach (var (from, to) in ((int, int)[])[(2, 0), (0, 1), (1, 3)]) {
        V3 Top(int i) => new V3(0, .030 + (grown * (i < 2 ? .300 : .262)), ring - .040).Rotate((0, 1, 0), order[i]);
        var (a, b) = (Top(from), Top(to));
        m.Add(Tube(Curve(3, a, V3.Lerp(a, b, .5) + new V3(0, -.036, 0), b), [.0065], Moss, 5));
        foreach (var t in (double[])[.25, .5, .75]) m.Add(Ball(.013, t == .5 ? Blossom : Lilac, 6, 4).Move(V3.Lerp(a, b, t) + new V3(0, -.036 * Math.Sin(Math.PI * t), 0)));
      }
    }
    foreach (var (x, z, k, p, seed) in (((double, double, double, Paint, int)[])[(.262, .215, 1, Lilac, 3), (.300, .140, .72, Magenta, 4), (.120, .322, .80, Lilac, 6), (-.330, -.010, .85, Magenta, 8)])[..At(level, 1, 1, 2, 2, 3, 3, 4)]) m.Add(Toadstool(.040 * k, .075 * k, p, p == Lilac ? GlowSpirit : Cream, seed, 4).Move(x * r / .400, .028, z * r / .400));
    return m.Add(Flag(At(level, .24, .26, .28, .30), .13, .085).Move(-.268 * r / .400, .028, .205 * r / .400));
  }

  // Cymanti -----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>It hatches out of an egg like all stinkhorns, spreads its arms, closes them into a cage, and pays in gold for being fed.</summary>
  private static Mesh Clathrus(int level) {
    var r = At(level, .290, .305, .320, .335, .345, .355);
    // High enough for a road to go through below.
    const double UP = .010;
    var m = Mesh.Of(Lathe(11, Mud, .008, (r + .008, -.014 - UP), (r - .035, .022, Olive)).Smooth(false).Whittle(.010, level >= 6 ? 5 : 4), Tuft(Moss, .070, 5, 8).Move(-.215, .016, .100));
    foreach (var (R, h, x, z, seed) in (((double, double, double, double, int)[])[(.046, .080, -.240, -.160, 33), (.052, .092, .255, .120, 31), (.036, .064, .175, .255, 32), (.032, .056, .220, -.210, 34), (.040, .072, -.290, .010, 35)])[..At(level, 1, 2, 3, 4, 4, 5)]) m.Add(Toadstool(R, h, Magenta, Cream, seed, 4).Move(x * r / .350, .014, z * r / .350));

    // The egg that it came out of, the core, and the arms.
    var cup = At(level, .088, .098, .108, .114, .120, .124, .128, .132);
    m.Add(Lathe(10, Cream, .006, (cup, .018), (cup * 1.12, .050), (cup * (level == 1 ? 1.06 : .94), level == 1 ? .118 : .082, Cream.Shade)).Smooth(false));
    var (core, cage) = (At(level, .058, .064, .070, .078, .090, .096, .102, .108), At(level, .094, .118, .142, .166, .188, .202, .216, .230));
    var y = At(level, .128, .156, .184, .216, .245, .262, .280, .300);
    m.Add(Ball(core, GlowToxic, 13, 9).Lift(y));
    // How far the arms reach around it: like a hand at first, closed on top later.
    var close = At(level, .52, .68, .86, 1.0);
    foreach (var way in (int[])[-1, 1]) {
      for (var i = 0; i < 5; i++) {
        var path = Enumerable.Range(0, 11).Select(k => { var t = k / 10.0 * close; var e = -1.12 + (t * 2.50); var a = (i * Math.Tau / 5) + (way * t * 1.9); var R = cage * Math.Cos(e); return new V3(Math.Sin(a) * R, y + (Math.Sin(e) * cage * 1.02), Math.Cos(a) * R); }).ToArray();
        var tube = cage / .188;
        m.Add(Tube(path, [.. Taper(11, .020, .027, .024, close < 1 ? .008 : .016).Select(t => t * tube)], way > 0 ? Coral : Crimson, 7));
        if (close < 1) m.Add(Ball(.013, Coral.Light, 6, 4).Move(path[^1]));
      }
    }
    if (close >= 1) m.Add(Ball(.034 * cage / .188, Crimson, 9, 6).Lift(y + (cage * 1.01)));
    if (level >= 7) m.Add(Torus(cage * 1.16, .010, Gold, 20, 5).Tip(level == 7 ? 14 : 18).Lift(y));
    if (level == 8) {
      // A crown for the queen, in the colors of her people.
      var top = y + (cage * 1.16);
      m.Add(Lathe(10, Gold, .003, (.050, top - .008), (.054, top + .012)).Smooth(false));
      for (var i = 0; i < 5; i++) m.Add(Cone(.014, .046, i % 2 == 0 ? Gold : Tint, 5).Move(0, top + .008, .044).Turn(i * 72));
    }
    // What the others have paid for the smell: as many coins as it earns, and as many again.
    (double X, double Z)[] piles = [(-.110, .240), (-.040, .272), (-.180, .186), (.045, .262)];
    for (var i = 0; i < level * 2; i++) {
      var (x, z) = piles[i % At(level, 1, 2, 2, 3, 3, 4)];
      m.Add(Lathe(10, i % 3 == 0 ? Gold.Light : Gold, .003, (.030, 0), (.030, .012)).Turn(i * 30).Move((x * r / .350) + (i * 5 % 3 * .003), .019 + (i / At(level, 1, 2, 2, 3, 3, 4) * .0125), z * r / .350));
    }
    foreach (var (x, up, z) in (((double, double, double)[])[(.170, .300, .120), (-.170, .360, .100), (.060, .470, .050), (.220, .420, -.040), (-.200, .240, -.120), (-.060, .520, -.080), (.140, .540, .060), (-.240, .460, .020)])[..level]) m.Add(Ball(.013, GlowToxic, 7, 5).Move(x * cage / .188, up * y / .245, z * cage / .188));
    // Whose it is has never been easy to see. The wind blows away from the smell.
    return m.Add(Flag(At(level, .230, .250, .270, .290, .310, .330, .350, .370), .125, .080).Turn(-135).Move(-.268 * r / .350, .016, .084 * r / .350)).Lift(UP);
  }

  // Polaris -------------------------------------------------------------------------------------------------------------------------------------

  /// <summary>A vault of ice blocks: a money box at first, and in the end a treasury with towers.</summary>
  private static Mesh IceBank(int size) {
    var (r, dome) = (At(size, .250, .300, .340, .365, .385), At(size, .150, .192, .232, .240, .246));
    var m = Mesh.Of(Lathe(10, Snow, .010, (r, 0), (r - .020, .034)).Smooth(false));
    // From the fourth size on it stands on a wall.
    var drum = size >= 4 ? At(size, 0, 0, 0, .072, .104) : 0;
    if (drum > 0) {
      m.Add(Lathe(10, Paints.Ice, .008, (dome + .020, .030), (dome + .012, .034 + drum)).Smooth(false), Lathe(10, Tint, .004, (dome + .022, .020 + drum), (dome + .020, .040 + drum)).Smooth(false));
    }
    void Vault(double radius, double foot, V3 at) {
      for (var ring = 0; ring < 4; ring++) {
        double e0 = ring * 20 * Math.PI / 180, e1 = (ring + 1) * 20 * Math.PI / 180;
        m.Add(Lathe(10, ring % 2 == 0 ? Paints.Ice : Snow, .006, (radius * Math.Cos(e0), (radius * Math.Sin(e0)) + foot), ((radius * Math.Cos(e1)) + .004, (radius * Math.Sin(e1)) + foot)).Smooth(false).Turn(ring * 18).Move(at));
      }
      var k = radius / .232;
      m.Add(Lathe(10, Tint, .006, (.088 * k, (.226 * k) + foot - .016), (.070 * k, (.226 * k) + foot + .016), (.018 * k, (.226 * k) + foot + .040)).Smooth(false).Move(at));
    }
    Vault(dome, .034 + drum, V3.Zero);
    var top = .034 + drum + (dome * 1.06);
    m.Add(Crystal(.030 * dome / .232, At(size, .070, .095, .120, .150, .180), GlowFrost, 5).Lift(top));

    // Round vault door with a star.
    var (d, y, z) = (At(size, .066, .088, .112, .118, .124), At(size, .094, .118, .138, .146, .156), At(size, .130, .168, .205, .226, .234));
    var door = Mesh.Of(Lathe(14, Iron, .007, (d, 0), (d * .964, .040)).Tip(90), Lathe(14, Steel, .005, (d * .786, .006), (d * .750, .052)).Tip(90), Plate(Star(5, d * .50, d * .241), .018, Gold, .005).Move(0, 0, .059));
    for (var i = 0; i < 6; i++) door.Add(Ball(.010, Brass, 6, 4).Move(Math.Sin(i * 1.047) * d * .884, Math.Cos(i * 1.047) * d * .884, .041));
    m.Add(door.Move(0, y, z));

    foreach (var (x, zz, rr, h, t) in (((double, double, double, double, double)[])[(-.245, .050, .042, .26, 12), (.250, -.040, .040, .23, -12), (-.200, -.170, .036, .20, 10), (.175, -.205, .034, .18, -10)])[..At(size, 1, 2, 4)]) {
      if (size >= 4 && Math.Abs(x) > .22) continue;
      m.Add(Crystal(rr, h * At(size, .62, .82, 1, 1.45, 1.75), Sky, 6).Zenith(.3, -.3).Roll(t).Move(x * r / .340, .015, zz * r / .340));
    }
    if (size >= 4) {
      // Two smaller vaults on the sides, because one isn't enough any more.
      foreach (var s in (int[])[-1, 1]) {
        Vault(At(size, 0, 0, 0, .104, .112), .034 + (size == 5 ? .050 : 0), (s * .268, 0, .030));
        if (size == 5) m.Add(Lathe(10, Paints.Ice, .006, (.122, .028), (.116, .088)).Smooth(false).Move(s * .268, 0, .030));
        m.Add(Crystal(.015, .070, GlowFrost, 5).Move(s * .268, size == 5 ? .196 : .138, .030), Lathe(10, Iron, .004, (.036, 0), (.034, .016)).Tip(90).Move(s * .268, .078 + (size == 5 ? .012 : 0), .126));
      }
    }
    if (size == 5) {
      // Towers of ice behind it, and the coin that everybody comes for on top.
      foreach (var (x, zz, h) in ((double, double, double)[])[(-.150, -.215, .480), (.150, -.215, .480), (0, -.262, .600)]) m.Add(Lathe(6, Paints.Ice, .005, (.056, .020), (.046, h), (.056, h + .012, Snow), (.056, h + .026)).Smooth(false).Move(x, 0, zz), Lathe(6, Tint, .005, (.066, h + .022), (.060, h + .034), (.010, h + .130)).Smooth(false).Move(x, 0, zz));
      m.Add(Lathe(16, Gold, .007, (.070, -.014), (.070, .014)).Tip(90).Move(0, top + .200, 0), Plate(Star(5, .044, .021), .042, Brass, .004).Move(0, top + .200, 0));
    }
    // What has been paid in: a coin for the first ice, heaps for all the rest.
    (double X, double Z, int Count)[] heaps = size switch {
      1 => [(.105, .195, 2)],
      2 => [(.125, .240, 3), (-.130, .235, 2)],
      3 => [(.145, .275, 3), (-.155, .268, 3)],
      4 => [(.150, .292, 5), (-.158, .288, 4), (.092, .318, 3), (-.098, .312, 2)],
      _ => [(.155, .300, 7), (-.162, .296, 6), (.092, .326, 5), (-.098, .322, 4), (.206, .262, 4), (-.212, .258, 3)],
    };
    foreach (var (x, zz, count) in heaps) for (var i = 0; i < count; i++) m.Add(Lathe(10, i % 2 == 0 ? Gold : Gold.Light, .003, (.032, 0), (.032, .013)).Move(x + (i % 2 * .005), .032 + (i * .0135), zz));
    return m.Turn(45);
  }
}
