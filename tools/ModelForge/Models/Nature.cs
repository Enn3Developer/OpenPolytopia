using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>Everything that can be gathered or that simply dresses the ground, one version per biome.</summary>
public static class Nature {
  public static readonly string[] Tribes = [
    "imperius", "bardur", "oumaji", "kickoo", "vengir", "elyrion", "xinxi", "zebasi", "hoodrick", "aimo", "quetzali", "yadakk", "polaris", "aquarion", "cymanti", "luxidoor",
  ];

  public static IEnumerable<Model> All() {
    foreach (var tribe in Tribes) {
      yield return new Model("animals/" + tribe, Animal(tribe)) { Reach = .20 };
      yield return new Model("fruit/" + tribe, Fruit(tribe)) { Reach = .18 };
      yield return new Model("crops/" + tribe, Crop(tribe)) { Reach = .16 };
      yield return new Model("ore/" + tribe, Ore(tribe)) { Reach = .18 };
      yield return new Model("ground/" + tribe, Ground(tribe)) { Reach = .14 };
    }
    yield return new Model("resources/fish", FishShoal()) { Grounded = false };
    yield return new Model("resources/starfish", Starfish()) { Grounded = false };
    yield return new Model("resources/kelp", Kelp()) { Grounded = false };
  }

  // Animals ---------------------------------------------------------------------------------------------------

  /// <summary>Proportions of a carved four-legged animal. Lengths are in tiles.</summary>
  private sealed record Beast(Paint Coat) {
    public double Length = .20, Width = .11, Height = .20, Belly = .085, LegSize = .034;
    public double NeckRise = .03, HeadSize = .085, Snout = .045;
    public Paint? Legs, Under, Muzzle, Paws, Mane;
    public double EarSize = .024;
    public bool RoundEars;
  }

  private static (Mesh Mesh, V3 Head) Carved(Beast b) {
    double l = b.Length / 2, w = b.Width / 2, top = b.Height, low = b.Belly;
    var under = b.Under ?? b.Coat.Shade;
    var m = Hull(b.Coat, .014,
      (-w * .80, low, -l), (w * .80, low, -l), (-w * .80, low, l), (w * .80, low, l),
      (-w, (low + top) / 2, -l * .92), (w, (low + top) / 2, -l * .92), (-w, (low + top) / 2, l * .92), (w, (low + top) / 2, l * .92),
      (-w * .55, top - .008, -l * .80), (w * .55, top - .008, -l * .80), (-w * .55, top, l * .72), (w * .55, top, l * .72)).Zenith(.7, -.4)
      .Repaint((c, n, p) => n.Y < -.5 ? under : p);
    foreach (var s in (int[])[-1, 1]) {
      foreach (var z in (double[])[-l * .72, l * .70]) {
        m.Add(Box(b.LegSize, low + .03, b.LegSize * 1.15, b.Legs ?? b.Coat, .006, b.LegSize * 1.15, b.LegSize * 1.25).Move(s * w * .62, 0, z));
        m.Add(Box(b.LegSize * 1.25, .022, b.LegSize * 1.56, b.Paws ?? b.Coat.Shade, .005).Move(s * w * .62, 0, z + (b.LegSize * .13)));
      }
    }
    var h = b.HeadSize / 2;
    V3 head = (0, top + b.NeckRise, l + (h * .55));
    // Neck, skull, muzzle, ears.
    m.Add(Hull(b.Mane ?? b.Coat, .010, (-w * .62, top - .055, l * .45), (w * .62, top - .055, l * .45), (-w * .55, low + .03, l * .95), (w * .55, low + .03, l * .95), (-h * .8, head.Y + (h * .6), head.Z - h), (h * .8, head.Y + (h * .6), head.Z - h), (-h * .8, head.Y - (h * .7), head.Z), (h * .8, head.Y - (h * .7), head.Z)));
    m.Add(Hull(b.Coat, .012, (-h, head.Y - (h * .7), head.Z - (h * .8)), (h, head.Y - (h * .7), head.Z - (h * .8)), (-h, head.Y + (h * .55), head.Z - (h * .7)), (h, head.Y + (h * .55), head.Z - (h * .7)), (-h * .62, head.Y + h, head.Z - (h * .5)), (h * .62, head.Y + h, head.Z - (h * .5)),
      (-h * .8, head.Y - (h * .7), head.Z + (h * .8)), (h * .8, head.Y - (h * .7), head.Z + (h * .8)), (-h * .78, head.Y + (h * .45), head.Z + (h * .7)), (h * .78, head.Y + (h * .45), head.Z + (h * .7))));
    m.Add(Block(h * 1.05, h * .80, b.Snout, b.Muzzle ?? b.Coat.Light, .007).Move(0, head.Y - (h * .28), head.Z + (h * .75) + (b.Snout * .4)));
    m.Add(Block(h * .55, h * .34, .012, Ink, .003).Move(0, head.Y - (h * .05), head.Z + (h * .75) + (b.Snout * .92)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.0105, Ink, 7, 5).Move(s * h * .62, head.Y + (h * .22), head.Z + (h * .76)));
      m.Add(b.RoundEars
        ? Lathe(8, b.Coat, .003, (b.EarSize, 0), (b.EarSize * .8, .014)).Tip(90).Move(s * h * .72, head.Y + (h * 1.02), head.Z - (h * .45))
        : Hull(b.Coat, .003, (s * h * .32, head.Y + (h * .8), head.Z - (h * .35)), (s * h * .95, head.Y + (h * .7), head.Z - (h * .35)), (s * h * .62, head.Y + (h * .75), head.Z - (h * .75)), (s * h * .78, head.Y + h + (b.EarSize * 1.7), head.Z - (h * .5))));
    }
    return (m, head);
  }

  private static Mesh Tail(Beast b, Paint paint, double r, params V3[] path) => Tube(Curve(3, path), [r, r, r * .95, r * .9, r * .8, r * .7, r * .5, r * .2], paint, 6).Move(0, b.Height, -b.Length / 2);

  private static Mesh Animal(string tribe) {
    Mesh m;
    V3 head;
    switch (tribe) {
      case "imperius": { // Boar
        var b = new Beast(Mud) { Length = .21, Width = .125, Height = .185, Belly = .070, NeckRise = -.035, HeadSize = .092, Snout = .065, Muzzle = Clay, EarSize = .018, Mane = Walnut };
        (m, head) = Carved(b);
        for (var i = 0; i < 5; i++) m.Add(Hull(Walnut, .003, (-.010, .172, .070 - (i * .036)), (.010, .172, .070 - (i * .036)), (0, .172, .036 - (i * .036)), (0, .222, .036 - (i * .036))));
        foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(2, (s * .030, head.Y - .022, head.Z + .060), (s * .046, head.Y - .012, head.Z + .080), (s * .040, head.Y + .024, head.Z + .086)), [.009, .008, .007, .005, .001], Cream, 5));
        return m.Add(Tail(b, Walnut, .008, (0, -.045, .015), (.01, -.040, -.025), (-.01, -.060, -.032)));
      }
      case "bardur": { // Bear
        var b = new Beast(Walnut) { Length = .22, Width = .145, Height = .225, Belly = .080, LegSize = .046, NeckRise = -.005, HeadSize = .108, Snout = .050, Muzzle = Clay, RoundEars = true };
        (m, _) = Carved(b);
        return m.Add(Ball(.020, Walnut, 7, 5).Move(0, .185, -.115));
      }
      case "oumaji": { // Fennec fox
        var b = new Beast(Sand) { Length = .16, Width = .085, Height = .150, Belly = .070, LegSize = .024, NeckRise = .030, HeadSize = .080, Snout = .040, Muzzle = Cream, Paws = Cream, EarSize = .052, Under = Cream };
        (m, _) = Carved(b);
        return m.Add(Tube(Curve(3, (0, .105, -.060), (.020, .135, -.130), (.050, .205, -.155)), [.018, .026, .032, .034, .032, .024, .004], Sand, 7), Ball(.020, Cream, 7, 5).Move(.052, .208, -.156));
      }
      case "kickoo": { // Spotted piglet
        var b = new Beast(Rose) { Length = .17, Width = .115, Height = .165, Belly = .062, LegSize = .030, NeckRise = -.005, HeadSize = .096, Snout = .036, Muzzle = Blossom, EarSize = .022, Paws = Mud };
        (m, _) = Carved(b);
        foreach (var (x, y, z) in ((double, double, double)[])[(.048, .125, -.03), (-.045, .140, .02), (.012, .162, -.045)]) m.Add(Rock(.026, .016, .022, 10, 3, Plum, .002).Aim((x * 4, .8, 0)).Move(x, y, z));
        return m.Add(Torus(.012, .005, Rose, 8, 5).Tip(90).Move(0, .130, -.083));
      }
      case "vengir": { // Dire wolf
        var b = new Beast(Ink) { Length = .21, Width = .105, Height = .200, Belly = .090, LegSize = .030, NeckRise = .015, HeadSize = .086, Snout = .062, Muzzle = Basalt, Mane = Basalt, EarSize = .030 };
        (m, head) = Carved(b);
        foreach (var s in (int[])[-1, 1]) m.Add(Block(.020, .009, .010, GlowLava, .002).Roll(s * -12).Move(s * .026, head.Y + .012, head.Z + .036));
        for (var i = 0; i < 4; i++) m.Add(Hull(Basalt, .003, (-.022, .19, .080 - (i * .034)), (.022, .19, .080 - (i * .034)), (0, .19, .040 - (i * .034)), (0, .236, .030 - (i * .034))));
        return m.Add(Tail(b, Basalt, .022, (0, -.045, .020), (0, -.045, -.055), (0, -.095, -.095)));
      }
      case "elyrion": { // Star fawn
        var b = new Beast(Lilac) { Length = .17, Width = .085, Height = .215, Belly = .120, LegSize = .022, NeckRise = .055, HeadSize = .074, Snout = .042, Muzzle = Snow, Under = Snow, Legs = Violet, EarSize = .028 };
        (m, head) = Carved(b);
        m.Add(Lathe(6, GlowPearl, 0, (.012, 0), (.001, .095)).Tip(18).Move(0, head.Y + .024, head.Z + .010));
        foreach (var (x, y, z) in ((double, double, double)[])[(.036, .190, .02), (-.036, .180, -.02), (.034, .175, -.05), (.0, .215, -.01), (-.030, .195, .045)]) m.Add(Ball(.009, GlowSpirit, 6, 4).Move(x, y, z));
        return m.Add(Ball(.018, Snow, 7, 5).Move(0, .195, -.092));
      }
      case "xinxi": { // Panda
        var b = new Beast(Snow) { Length = .19, Width = .145, Height = .205, Belly = .070, LegSize = .046, NeckRise = .000, HeadSize = .112, Snout = .038, Muzzle = Snow, Legs = Ink, Paws = Ink, Mane = Ink, RoundEars = true, EarSize = .023 };
        (m, head) = Carved(b);
        m.Repaint((c, _, p) => c.Y > head.Y + .050 && p.Ramp == Snow.Ramp && Math.Abs(c.X) > .030 && c.Z < head.Z - .01 ? Ink with { Step = p.Step } : p);
        foreach (var s in (int[])[-1, 1]) m.Add(Ball(.021, Ink, 8, 5).Scale(1, 1.2, .5).Roll(s * 20).Move(s * .035, head.Y + .010, head.Z + .040), Ball(.007, Snow, 6, 4).Move(s * .035, head.Y + .016, head.Z + .052));
        return m.Add(Tube([(.0572, 0, .1678), (.085, .20, .19)], [.009], Leaf, 5), Frond(.05, .03, Moss, 100).Tip(50).Move(.085, .19, .19), Frond(.05, .03, Moss, 100).Tip(50).Turn(130).Move(.083, .17, .187));
      }
      case "zebasi": { // Lion
        var b = new Beast(Mustard) { Length = .20, Width = .110, Height = .200, Belly = .085, LegSize = .034, NeckRise = .020, HeadSize = .086, Snout = .046, Muzzle = Cream, RoundEars = true, EarSize = .017 };
        (m, head) = Carved(b);
        for (var i = 0; i < 10; i++) {
          var a = i * 36.0;
          m.Add(Hull(Brick, .005, (-.026, .036, 0), (.026, .036, 0), (0, .094, -.014), (-.018, .040, -.040), (.018, .040, -.040), (0, .046, .010)).Roll(a).Move(0, head.Y + .002, head.Z - .030));
        }
        return m.Add(Tail(b, Mustard, .010, (0, -.045, .020), (0, -.010, -.055), (.01, .055, -.070)), Ball(.019, Brick, 7, 5).Move(.01, .257, -.170));
      }
      case "luxidoor": { // Elephant, dressed for the occasion
        var b = new Beast(Slate) { Length = .225, Width = .165, Height = .235, Belly = .085, LegSize = .054, NeckRise = .012, HeadSize = .120, Snout = .012, Muzzle = Slate, Paws = Stone.Light, EarSize = .001 };
        (m, head) = Carved(b);
        m.Add(Tube(Curve(3, (0, head.Y - .010, head.Z + .040), (0, head.Y - .050, head.Z + .090), (0, head.Y - .130, head.Z + .098), (0, head.Y - .150, head.Z + .140)), [.036, .034, .031, .028, .025, .022, .019, .017, .016, .015], Slate, 8));
        foreach (var s in (int[])[-1, 1]) {
          m.Add(Hull(Slate, .007, (s * .046, head.Y + .050, head.Z - .020), (s * .052, head.Y - .050, head.Z - .020), (s * .125, head.Y + .070, head.Z - .050), (s * .160, head.Y + .010, head.Z - .062), (s * .120, head.Y - .078, head.Z - .046), (s * .130, head.Y + .060, head.Z - .066), (s * .120, head.Y - .060, head.Z - .062)));
          m.Add(Hull(Rose, .003, (s * .070, head.Y + .036, head.Z - .020), (s * .072, head.Y - .038, head.Z - .020), (s * .120, head.Y + .046, head.Z - .041), (s * .140, head.Y + .006, head.Z - .050), (s * .112, head.Y - .050, head.Z - .038), (s * .10, head.Y, head.Z - .045)));
          m.Add(Tube(Curve(2, (s * .034, head.Y - .040, head.Z + .050), (s * .046, head.Y - .066, head.Z + .096), (s * .042, head.Y - .040, head.Z + .128)), [.012, .011, .009, .006, .001], Cream, 6));
        }
        // A saddlecloth with a hem of gold, and a plate on the forehead.
        m.Add(Hull(Gold, .004, (-.090, .110, -.070), (.090, .110, -.070), (-.090, .110, .062), (.090, .110, .062), (-.066, .246, -.070), (.066, .246, -.070), (-.066, .246, .062), (.066, .246, .062)), Hull(Violet, .004, (-.093, .126, -.058), (.093, .126, -.058), (-.093, .126, .050), (.093, .126, .050), (-.066, .252, -.058), (.066, .252, -.058), (-.066, .252, .050), (.066, .252, .050)));
        m.Add(Plate([(0, .034), (.026, .012), (.016, -.026), (0, -.040), (-.016, -.026), (-.026, .012)], .012, Gold, .003).Tip(-24).Move(0, head.Y + .036, head.Z + .044), Ball(.010, Crimson, 7, 5).Move(0, head.Y + .038, head.Z + .052));
        return m.Add(Tail(b, Slate, .008, (0, -.045, .010), (0, -.080, -.020), (.004, -.120, -.018)));
      }
      case "hoodrick": { // Stag
        var b = new Beast(Oak) { Length = .20, Width = .095, Height = .235, Belly = .130, LegSize = .024, NeckRise = .060, HeadSize = .076, Snout = .046, Muzzle = Birch, Under = Cream, EarSize = .024 };
        (m, head) = Carved(b);
        foreach (var s in (int[])[-1, 1]) {
          m.Add(Tube(Curve(3, (s * .018, head.Y + .034, head.Z - .012), (s * .062, head.Y + .085, head.Z - .030), (s * .058, head.Y + .150, head.Z - .012)), [.010, .010, .009, .008, .007, .005, .002], Birch, 6));
          m.Add(Tube([(s * .050, head.Y + .068, head.Z - .025), (s * .058, head.Y + .100, head.Z + .018)], [.008, .002], Birch, 5), Tube([(s * .062, head.Y + .100, head.Z - .028), (s * .108, head.Y + .135, head.Z - .030)], [.007, .002], Birch, 5));
        }
        return m.Add(Ball(.019, Cream, 7, 5).Move(0, .212, -.106));
      }
      case "aimo": { // Mountain ram
        var b = new Beast(Snow) { Length = .19, Width = .125, Height = .205, Belly = .085, LegSize = .026, NeckRise = .022, HeadSize = .076, Snout = .046, Muzzle = Granite, Legs = Granite, Paws = Ink, EarSize = .010 };
        (m, head) = Carved(b);
        foreach (var (x, y, z, r) in ((double, double, double, double)[])[(0, .195, -.02, .058), (.035, .165, -.055, .050), (-.035, .165, -.055, .050), (.038, .160, .030, .046), (-.038, .160, .030, .046)]) m.Add(Rock(r, r * .85, r, 14, (int)(r * 999) + (int)(x * 99), Snow, .004));
        foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(3, (s * .022, head.Y + .030, head.Z - .012), (s * .066, head.Y + .050, head.Z - .055), (s * .088, head.Y - .002, head.Z - .040), (s * .078, head.Y - .018, head.Z + .012)), [.019, .019, .019, .018, .017, .015, .013, .010, .007, .001], Birch, 7));
        return m;
      }
      case "quetzali": { // Jaguar
        var b = new Beast(Pumpkin) { Length = .22, Width = .105, Height = .185, Belly = .080, LegSize = .034, NeckRise = .000, HeadSize = .088, Snout = .044, Muzzle = Cream, Under = Cream, RoundEars = true, EarSize = .017 };
        (m, _) = Carved(b);
        var dice = new Dice(5);
        for (var i = 0; i < 12; i++) {
          double z = Math.Max(-.084, -.095 + (i * .016)), s = i % 2 == 0 ? 1 : -1, k = dice.Range(0, 1);
          m.Add(Ball(.0125, Ink, 6, 4).Scale(1, .5, 1.2).Aim((s * (.4 + k), 1.2 - k, 0)).Move(s * (.020 + (k * .034)), .186 - (k * k * .052), z));
        }
        return m.Add(Tail(b, Pumpkin, .012, (0, -.045, .020), (0, -.030, -.055), (.02, .035, -.095)), Ball(.014, Ink, 6, 4).Move(.020, .221, -.205));
      }
      case "yadakk": { // Steppe horse
        var b = new Beast(Adobe) { Length = .21, Width = .100, Height = .225, Belly = .120, LegSize = .027, NeckRise = .068, HeadSize = .072, Snout = .062, Muzzle = Cream, Paws = Ink, Legs = Adobe, EarSize = .018 };
        (m, head) = Carved(b);
        m.Add(Hull(Walnut, .004, (-.009, head.Y + .056, head.Z + .008), (.009, head.Y + .056, head.Z + .008), (-.009, head.Y + .040, head.Z - .055), (.009, head.Y + .040, head.Z - .055), (-.009, .225, .040), (.009, .225, .040), (-.009, .220, .080), (.009, .220, .080)));
        return m.Add(Tail(b, Walnut, .018, (0, -.040, .020), (0, -.035, -.035), (0, -.120, -.050)));
      }
      case "polaris": { // Polar bear
        var b = new Beast(Snow) { Length = .23, Width = .145, Height = .215, Belly = .080, LegSize = .046, NeckRise = .000, HeadSize = .100, Snout = .058, Muzzle = Snow, Paws = Slate, RoundEars = true, EarSize = .020, Under = Ice };
        (m, _) = Carved(b);
        return m.Add(Ball(.019, Snow, 7, 5).Move(0, .180, -.120));
      }
      case "aquarion": { // Sea turtle
        m = Mesh.Of(Lathe(10, Jungle, .010, (.092, .045, Straw), (.125, .062, Jungle), (.118, .088), (.080, .128), (0, .148)).Smooth(false).Zenith(.7, -.3), Lathe(10, Straw, .004, (.060, .025), (.100, .050)));
        foreach (var (x, z, r) in ((double, double, double)[])[(0, 0, .036), (.062, .036, .024), (-.062, .036, .024), (.062, -.036, .024), (-.062, -.036, .024), (0, .074, .022), (0, -.074, .022)]) m.Add(Lathe(6, Moss, .003, (r, 0), (r * .7, .008)).Smooth(false).Aim((x * 5, 1, z * 5)).Move(x, .146 - (((x * x) + (z * z)) * 5.6), z));
        m.Add(Hull(SkinTide, .012, (-.032, .055, .100), (.032, .055, .100), (-.036, .085, .165), (.036, .085, .165), (-.026, .058, .185), (.026, .058, .185), (-.022, .105, .135), (.022, .105, .135)));
        foreach (var s in (int[])[-1, 1]) {
          m.Add(Ball(.011, Ink, 7, 5).Move(s * .033, .088, .160));
          m.Add(Hull(SkinTide, .006, (s * .080, .040, .060), (s * .075, .055, .030), (s * .200, .012, .030), (s * .185, .010, .085), (s * .110, .045, .090), (s * .20, .022, .05)), Hull(SkinTide, .005, (s * .060, .046, -.044), (s * .042, .056, -.068), (s * .130, .010, -.130), (s * .100, .010, -.145), (s * .11, .03, -.08)));
        }
        return m.Lift(-.011);
      }
      default: { // Cymanti beetle
        m = Mesh.Of(Lathe(10, Magenta, .010, (.080, .040, Ink), (.105, .062, Magenta), (.098, .098), (.060, .135), (0, .150)).Smooth(false).Scale(1, 1, 1.22).Zenith(.7, -.3), Block(.010, .020, .20, Ink, .002).Move(0, .142, -.005));
        foreach (var (x, z, r) in ((double, double, double)[])[(.052, .035, .021), (-.052, .035, .021), (.050, -.050, .024), (-.050, -.050, .024)]) m.Add(Ball(r, GlowToxic, 8, 4).Scale(1, .4, 1).Aim((x * 9, 1, z * 4)).Move(x, .146 - (((x * x) + (z * z * .6)) * 6.4), z));
        m.Add(Ball(.055, Ink, 9, 6).Move(0, .078, .125));
        foreach (var s in (int[])[-1, 1]) {
          m.Add(Ball(.014, GlowToxic, 7, 5).Move(s * .030, .100, .165), Tube(Curve(2, (s * .020, .110, .155), (s * .050, .165, .190), (s * .085, .170, .225)), [.005], Ink, 4));
          foreach (var z in (double[])[-.065, .0, .065]) m.Add(Tube([(s * .080, .060, z), (s * .140, .085, z * 1.3), (s * .175, .002, z * 1.6)], [.010, .009, .003], Ink, 5));
        }
        return m;
      }
    }
  }

  // Harvest --------------------------------------------------------------------------------------------------------

  private static Mesh Bush(Paint leaf, int seed, double k = 1) => Mesh.Of(
    Rock(.120 * k, .098 * k, .115 * k, 24, seed, leaf, .006, .1, -.06 * k).Lift(.060 * k), Rock(.078 * k, .066 * k, .078 * k, 18, seed + 1, leaf, .005, .1).Move(.095 * k, .045 * k, .055 * k), Rock(.072 * k, .060 * k, .070 * k, 18, seed + 2, leaf.Down, .005, .1).Move(-.092 * k, .042 * k, .050 * k)).Soften();

  private static Mesh Berries(Paint fruit, double r, Paint? stem = null, double squash = 1) {
    var m = new Mesh();
    foreach (var (x, y, z) in ((double, double, double)[])[(.040, .125, .075), (-.045, .110, .085), (.122, .085, .110), (-.010, .165, .010), (.085, .135, -.010), (-.100, .070, .105), (-.085, .130, .015), (.020, .070, .125)]) {
      m.Add(Ball(r, fruit, 9, 6, squash).Move(x, y, z));
      m.Add(Peg(.004, .018, stem ?? Mud, 0, 4).Move(x, y + (r * squash * .9), z));
    }
    return m;
  }

  private static Mesh Fruit(string tribe) => tribe switch {
    "imperius" => Mesh.Of(Bush(Leaf, 3), Berries(Crimson, .025)),
    "bardur" => Mesh.Of(Bush(Pine, 6), Berries(Navy, .020), Rock(.060, .020, .050, 12, 4, Snow, .003).Move(-.02, .148, -.03)),
    "oumaji" => PricklyPear(),
    "kickoo" => Pineapples(),
    "vengir" => Mesh.Of(Bush(Basalt, 9), Berries(GlowLava, .021, Ink)),
    "elyrion" => Mesh.Of(Bush(Violet, 12), Berries(GlowSpirit, .022, Birch)),
    "xinxi" => Mesh.Of(Bush(Leaf, 15), Berries(Blossom, .030, Mud)),
    "zebasi" => Mesh.Of(Bush(Olive, 18), Berries(Mustard, .028, Mud, 1.2)),
    "hoodrick" => Mesh.Of(Bush(Brick, 21), Berries(Gold, .025)),
    "aimo" => Mesh.Of(Bush(Teal, 24), Berries(Pumpkin, .023)),
    "quetzali" => Cacao(),
    "yadakk" => Mesh.Of(Bush(Moss, 30), Berries(Pumpkin, .026)),
    "polaris" => Mesh.Of(Bush(Snow, 33), Berries(Deep, .021, Slate)),
    "aquarion" => Clams(),
    "luxidoor" => Grapes().Scale(1.22),
    _ => Mesh.Of(Bush(Olive, 39), Berries(GlowToxic, .024, Plum)),
  };

  private static Mesh PricklyPear() {
    var m = new Mesh();
    foreach (var (x, y, z, r, turn, roll) in ((double, double, double, double, double, double)[])[(0, .070, 0, .072, 10, 0), (.062, .155, .010, .056, 25, -24), (-.058, .145, .015, .054, -15, 22), (.090, .045, .060, .050, 50, -18), (-.085, .043, .055, .048, -40, 16)]) {
      m.Add(Plate(Circle(r, 9, .5, .82, 1), .034, Moss, .012).Roll(roll).Turn(turn).Move(x, y, z));
      foreach (var k in (double[])[-.5, 0, .5]) m.Add(Ball(.016, Magenta, 7, 5).Scale(1, 1.3, 1).Move(k * r, r * (1 - (k * k * .7)), 0).Roll(roll).Turn(turn).Move(x, y, z));
    }
    return m;
  }

  /// <summary>Grapes on a little pergola: nobody has to bend down.</summary>
  private static Mesh Grapes() {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) m.Add(Peg(.010, .185, Oak, .002, 6).Move(s * .105, 0, 0));
    m.Add(Block(.250, .014, .022, Oak, .003).Lift(.186), Tube(Curve(3, (.105, 0, .012), (.090, .090, .020), (.060, .180, .010)), [.010, .009, .008, .007, .006], Mud, 5));
    foreach (var (x, r, seed) in ((double, double, int)[])[(-.070, .062, 3), (.012, .072, 5), (.086, .056, 8)]) m.Add(Rock(r, r * .50, r * .88, 18, seed, seed == 5 ? Leaf : Moss, .005, .1).Soften().Move(x, .212, 0));
    foreach (var (x, z, k, p) in ((double, double, double, Paint)[])[(-.062, .034, 1.0, Violet), (.018, .046, 1.15, Plum), (.074, .030, .90, Violet)]) {
      var bunch = new Mesh();
      foreach (var (gx, gy, gz) in ((double, double, double)[])[(-.022, 0, 0), (.022, 0, 0), (0, 0, .020), (0, .002, -.018), (-.013, -.026, .010), (.014, -.026, .008), (0, -.028, -.010), (0, -.050, .004)]) bunch.Add(Ball(.0185, p, 8, 5).Move(gx, gy, gz));
      m.Add(bunch.Scale(k).Move(x, .160, z));
    }
    return m;
  }

  private static Mesh Pineapples() {
    var m = new Mesh();
    foreach (var (x, z, k, turn) in ((double, double, double, double)[])[(0, 0, 1.0, 0), (.120, .040, .78, 40), (-.105, .070, .72, 90)]) {
      var one = Mesh.Of(Lathe(8, Mustard, .004, (.030, .02), (.054, .05, Gold), (.058, .09, Mustard), (.052, .13, Gold), (.030, .160)).Smooth(false));
      for (var i = 0; i < 7; i++) one.Add(Frond(.110, .030, i % 2 == 0 ? Jungle : Leaf, 330, .009).Tip(12 + (i % 2 * 22)).Turn(i * 51.4).Lift(.150));
      for (var i = 0; i < 6; i++) one.Add(Frond(.130, .034, Jungle, 280, .010).Tip(52).Turn(i * 60));
      m.Add(one.Scale(k).Turn(turn).Move(x, 0, z));
    }
    return m;
  }

  private static Mesh Cacao() {
    var m = Mesh.Of(Tube(Curve(2, (0, -.01, 0), (.015, .10, 0), (-.01, .20, 0)), [.024, .020, .018, .016, .014], Mud, 6, smooth: false));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(-.01, .235, 0, .100), (.080, .190, .030, .066), (-.085, .195, .025, .064)]) m.Add(Rock(r, r * .62, r, 20, (int)(r * 1000), Jungle, .006, .1).Soften().Move(x, y, z));
    foreach (var (x, y, z, p, roll) in ((double, double, double, Paint, double)[])[(.040, .105, .030, Pumpkin, -14), (-.016, .085, .026, Crimson, 12), (.015, .145, .050, Mustard, 4), (.085, .029, .080, Pumpkin, -70), (-.080, .026, .070, Crimson, 75)]) m.Add(Lathe(7, p, 0, (0, -.050), (.022, -.022), (.026, .010), (.014, .040), (0, .052)).Smooth(false).Roll(roll).Move(x, y, z));
    return m;
  }

  private static Mesh Clams() {
    var m = new Mesh();
    foreach (var (x, z, k, turn, open) in ((double, double, double, double, bool)[])[(0, 0, 1.0, 25, true), (.115, .055, .66, 70, true), (-.110, .050, .60, -20, false)]) {
      Mesh Shell(Paint p) {
        var outline = Enumerable.Range(0, 11).Select(i => { var a = (-80 + (i * 16)) * Math.PI / 180; var r = i % 2 == 0 ? .100 : .088; return (Math.Sin(a) * r, Math.Cos(a) * r); }).Append((.018, -.012)).Append((-.018, -.012)).ToArray();
        return Plate(outline, .026, p, .009);
      }
      var clam = Mesh.Of(Shell(Cream).Tip(82).Move(0, .020, -.045), Shell(Coral).Tip(open ? 28 : 74).Move(0, .038, -.050));
      if (open) clam.Add(Ball(.028, GlowPearl, 10, 7).Move(0, .060, .014), Rock(.060, .014, .042, 12, 3, Blossom, .003).Move(0, .036, .010));
      m.Add(clam.Scale(k).Turn(turn).Move(x, 0, z));
    }
    return m;
  }

  /// <summary>Saffron: three threads in every flower, and each of them has a price.</summary>
  private static Mesh Saffron() {
    var m = new Mesh();
    var dice = new Dice(7);
    for (var row = -1; row <= 1; row++) {
      for (var i = -2; i <= 2; i++) {
        double x = (row * .125) + dice.Jitter(.010), z = (i * .070) + dice.Jitter(.010), h = .045 * dice.Range(.85, 1.15);
        var flower = Mesh.Of(Hull(Leaf, 0, (-.040, 0, -.014), (.040, 0, -.014), (0, 0, .034), (-.007, h, 0), (.007, h, 0)), Hull(Leaf.Light, 0, (-.006, 0, 0), (.006, 0, 0), (0, 0, .008), (.040, .050, .012)), Hull(Leaf.Light, 0, (-.006, 0, 0), (.006, 0, 0), (0, 0, .008), (-.038, .046, .014)));
        for (var k = 0; k < 6; k++) flower.Add(Hull(k % 2 == 0 ? Violet.Light : Lilac, 0, (-.010, 0, .004), (.010, 0, .004), (0, 0, .014), (-.019, .042, .030), (.019, .042, .030), (0, .074, .040), (0, .040, .018)).Turn(k * 60).Lift(h * .92));
        flower.Add(Hull(Pumpkin, 0, (-.007, h, 0), (.007, h, 0), (0, h, .008), (-.014, h + .074, .006), (.014, h + .078, 0), (0, h + .082, -.010)));
        m.Add(flower.Roll(dice.Jitter(8)).Tip(dice.Jitter(8)).Turn(dice.Range(0, 360)).Move(x, 0, z));
      }
    }
    return m.Wind(p => p.Y * 3.2);
  }

  /// <summary>Three short rows, so a farm can repeat the crop of its biome.</summary>
  private static Mesh Crop(string tribe) {
    if (tribe == "luxidoor") return Saffron();
    var (stalk, grain, tall, fat) = tribe switch {
      "bardur" => (Moss, Straw, .15, 1.0),
      "oumaji" => (Straw, Gold, .15, 1.0),
      "kickoo" => (Leaf, Mustard, .20, 1.7),
      "vengir" => (Basalt, GlowFire, .14, 1.0),
      "elyrion" => (Violet, GlowSpirit, .16, 1.0),
      "xinxi" => (Leaf, Straw, .13, .8),
      "zebasi" => (Straw, Brick, .18, 1.3),
      "hoodrick" => (Olive, Pumpkin, .16, 1.0),
      "aimo" => (Mint, Magenta, .15, 1.0),
      "quetzali" => (Jungle, Mustard, .21, 1.8),
      "yadakk" => (Olive, Straw, .16, 1.0),
      "polaris" => (Ice, Sky, .13, 1.0),
      "aquarion" => (Teal, GlowPearl, .15, 1.0),
      "cymanti" => (Olive, GlowToxic, .15, 1.2),
      _ => (Moss, Gold, .16, 1.0),
    };
    var m = new Mesh();
    var dice = new Dice(7);
    for (var row = -1; row <= 1; row++) {
      for (var i = -2; i <= 2; i++) {
        double x = (row * .125) + dice.Jitter(.010), z = (i * .070) + dice.Jitter(.012), h = tall * dice.Range(.88, 1.12);
        var tuft = Hull(stalk, 0, (-.020, 0, -.014), (.020, 0, -.014), (0, 0, .022), (-.006, h * .70, 0), (.006, h * .70, 0));
        if (fat > 1.5) {
          // Maize: one thick cob between broad leaves.
          tuft.Add(Lathe(6, grain, 0, (0, h * .52), (.022, h * .64), (.020, h * .86), (0, h * 1.02)).Smooth(false).Zenith(.4, -.2));
          for (var k = 0; k < 3; k++) tuft.Add(Frond(h * .62, .036, stalk, 420, .007).Tip(26).Turn((k * 120) + dice.Range(0, 60)));
        }
        else {
          for (var k = 0; k < 4; k++) {
            var (sin, cos) = Math.SinCos((k * 1.571) + dice.Range(0, 1));
            V3 tip = (sin * .034, h * dice.Range(.72, .95), cos * .034);
            tuft.Add(Hull(stalk.Light, 0, (-.004, 0, 0), (.004, 0, 0), (0, 0, .006), tip));
            tuft.Add(Lathe(4, grain, 0, (0, 0), (.0135 * fat, h * .14), (.0095 * fat, h * .30), (0, h * .42)).Smooth(false).Zenith(.4, -.2).Aim((sin * .55, 1, cos * .55)).Move(tip - new V3(0, h * .08, 0)));
          }
        }
        m.Add(tuft.Roll(dice.Jitter(7)).Tip(dice.Jitter(7)).Turn(dice.Range(0, 360)).Move(x, 0, z));
      }
    }
    return m.Wind(p => p.Y * 3.2);
  }

  private static Mesh Ore(string tribe) {
    var (rock, vein) = tribe switch {
      "bardur" => (Slate, Steel),
      "oumaji" => (Terracotta, Gold),
      "kickoo" => (Granite, Gold),
      "vengir" => (Ink, GlowLava),
      "elyrion" => (Violet, GlowMagic),
      "xinxi" => (Slate, Mint),
      "zebasi" => (Clay, Gold),
      "hoodrick" => (Mud, Brass),
      "aimo" => (Stone, Teal),
      "quetzali" => (Stone, Mint),
      "yadakk" => (Sand, Brass),
      "polaris" => (Sky, GlowFrost),
      "aquarion" => (Teal, GlowPearl),
      "cymanti" => (Olive, GlowToxic),
      "luxidoor" => (Cream, Crimson),
      _ => (Stone, Gold),
    };
    var m = Mesh.Of(Rock(.105, .085, .095, 18, 3, rock, .009, .12, -.02).Lift(.020), Rock(.066, .055, .062, 16, 5, rock, .007, .12, -.01).Move(.115, .010, .035), Rock(.050, .042, .050, 14, 8, rock, .006, .12, -.01).Move(-.105, .010, .045));
    foreach (var (x, y, z, r, tip, turn) in ((double, double, double, double, double, double)[])[(.030, .080, .062, .034, 40, 30), (-.045, .070, .060, .028, 50, -40), (.0, .100, -.005, .030, 5, 0), (.118, .050, .068, .024, 45, 20), (-.112, .035, .080, .018, 45, -20), (.060, .035, .085, .020, 60, 35)])
      m.Add(Lathe(5, vein, 0, (r * .7, -.012), (r, r * .5), (r * .55, r * 1.25), (0, r * 1.5)).Smooth(false).Zenith(.5, -.2).Tip(tip).Turn(turn).Move(x, y, z));
    return m;
  }

  // Ground dressing: small, low and quiet ------------------------------------------------------------------------------

  private static Mesh Tuft(Paint paint, double h, int blades, int seed, double w = .016) {
    var dice = new Dice(seed);
    var m = new Mesh();
    for (var i = 0; i < blades; i++) {
      var t = h * dice.Range(.65, 1.1);
      m.Add(Hull(i % 3 == 0 ? paint.Light : paint, 0, (-w / 2, 0, 0), (w / 2, 0, 0), (0, 0, w * .6), (dice.Jitter(.012), t, t * .35)).Turn((i * 360.0 / blades) + dice.Jitter(20)).Move(dice.Jitter(.018), 0, dice.Jitter(.018)));
    }
    return m.Wind(p => p.Y * 5);
  }

  private static Mesh Daisy(Paint petals, double h = .055) => Mesh.Of(Peg(.004, h, Moss, 0, 4), Lathe(6, petals, 0, (.020, h), (.016, h + .007)).Smooth(false), Ball(.007, Gold, 6, 4).Lift(h + .008)).Wind(p => p.Y * 4);
  private static Mesh Pebble(double r, Paint paint, int seed) => Rock(r, r * .62, r * .9, 12, seed, paint, r * .1, .14, 0);

  private static Mesh Ground(string tribe) => tribe switch {
    "bardur" => Mesh.Of(Pebble(.045, Slate, 2), Rock(.062, .020, .050, 12, 5, Snow, .003, .1, 0).Move(.095, 0, .030), Tuft(Pine, .070, 5, 3).Move(-.080, 0, .040), Peg(.022, .040, Mud, .003, 7).Move(-.03, 0, -.090)),
    "oumaji" => Mesh.Of(Tuft(Straw, .085, 7, 4, .012), Rock(.120, .018, .036, 14, 6, Sand, .004, .1, 0).Turn(24).Move(.075, 0, .070), Rock(.090, .014, .030, 14, 7, Sand, .003, .1, 0).Turn(18).Move(-.075, 0, -.060), Pebble(.026, Adobe, 3).Move(-.09, 0, .05)),
    "kickoo" => Mesh.Of(Frond(.130, .050, Jungle, 380, .009).Tip(35), Frond(.120, .046, Leaf, 380, .009).Tip(40).Turn(120), Frond(.125, .048, Jungle, 380, .009).Tip(38).Turn(240), Daisy(Coral, .050).Move(.095, 0, .050), Lathe(7, Cream, .002, (.022, 0), (.014, .012), (0, .022)).Move(-.080, 0, .070)),
    "vengir" => Mesh.Of(Pebble(.050, Ink, 2), Pebble(.030, Basalt, 6).Move(.080, 0, .035), Hull(GlowLava, 0, (-.010, 0, .10), (.012, 0, .10), (.03, 0, .045), (.0, .008, .07)), Hull(GlowLava, 0, (-.085, 0, -.03), (-.050, 0, -.045), (-.070, .007, -.04), (-.060, 0, -.010)), Tuft(Basalt, .060, 4, 8, .014).Move(-.070, 0, .070)),
    "elyrion" => Mesh.Of(Tuft(Teal, .070, 5, 5), Toadstool(.030, .065, Lilac, GlowSpirit, 4, 3).Move(.080, 0, .030), Toadstool(.020, .045, Magenta, GlowSpirit, 5, 3).Move(.110, 0, -.010), Daisy(Lilac).Move(-.080, 0, .050)),
    "xinxi" => Mesh.Of(Tuft(Leaf, .070, 6, 6), Pebble(.036, Granite, 4).Move(.085, 0, .025), Pebble(.024, Granite, 5).Move(.085, .019, .025), Daisy(Blossom, .045).Move(-.075, 0, .055), Daisy(Blossom, .060).Move(-.050, 0, -.070)),
    "zebasi" => Mesh.Of(Tuft(Straw, .125, 8, 7, .012), Tuft(Mustard, .085, 6, 9, .012).Move(.080, 0, .040), Pebble(.030, Clay, 3).Move(-.080, 0, .050)),
    "hoodrick" => Mesh.Of(Tuft(Olive, .065, 5, 8), Leaflet(Pumpkin).Move(.070, 0, .030), Leaflet(Mustard).Turn(70).Move(-.070, 0, .050), Leaflet(Brick).Turn(160).Move(.030, 0, .090), Toadstool(.026, .050, Crimson, Cream, 3, 4).Move(-.060, 0, -.060)),
    "aimo" => Mesh.Of(Pebble(.048, Stone, 3), Pebble(.034, Stone, 4).Lift(.026), Pebble(.022, Granite, 5).Lift(.0445), Tuft(Mint, .060, 5, 9).Move(.085, 0, .045), Daisy(Snow, .045).Move(-.080, 0, .050)),
    "quetzali" => Mesh.Of(Frond(.140, .072, Jungle, 340, .010).Tip(42), Frond(.130, .066, Leaf, 340, .010).Tip(46).Turn(95), Frond(.135, .070, Jungle, 340, .010).Tip(44).Turn(190), Frond(.120, .060, Leaf, 340, .010).Tip(40).Turn(280), Daisy(Crimson, .070).Move(.080, 0, .060)),
    "yadakk" => Mesh.Of(Tuft(Olive, .095, 7, 11, .012), Tuft(Straw, .070, 5, 12, .012).Move(-.080, 0, .035), Pebble(.030, Sand, 6).Move(.080, 0, .040), Daisy(Violet, .050).Move(.030, 0, -.080)),
    "polaris" => Mesh.Of(Rock(.090, .026, .070, 14, 5, Snow, .004, .1, 0), Crystal(.018, .070, Ice, 5).Tip(12).Move(.085, 0, .030), Crystal(.013, .048, Sky, 5).Tip(-14).Move(.105, 0, .055), Rock(.045, .015, .040, 12, 8, Snow, .003, .1, 0).Move(-.085, 0, .055)),
    "aquarion" => Mesh.Of(Tube([(0, 0, 0), (.005, .060, 0)], [.012, .009], Coral, 6), Tube([(.0, .025, 0), (.032, .055, .004)], [.009, .007], Coral, 5), Ball(.011, Blossom, 6, 4).Move(.005, .064, 0), Ball(.009, Blossom, 6, 4).Move(.033, .058, .004), Lathe(7, Cream, .002, (.024, 0), (.016, .013), (0, .024)).Move(-.075, 0, .050), Tuft(Teal, .080, 5, 13, .014).Move(.080, 0, -.045), Plate(Star(5, .030, .013), .012, Pumpkin, .003).Tip(-86).Move(.050, .008, .085)),
    // Somebody has dropped a coin, and nobody has noticed.
    "luxidoor" => Mesh.Of(Tuft(Moss, .060, 5, 15), Slab([(-.045, -.045), (.045, -.045), (.045, .045), (-.045, .045)], .008, Cream, .002).Turn(18).Move(.080, 0, .040), Slab([(-.022, -.022), (.022, -.022), (.022, .022), (-.022, .022)], .012, Teal, .002).Turn(63).Move(.080, 0, .040),
      Lathe(10, Gold, .002, (.018, 0), (.018, .007)).Smooth(false).Tip(8).Move(-.070, .001, .065), Leaflet(Magenta).Move(-.080, 0, -.040), Leaflet(Rose).Turn(70).Move(.030, 0, -.085)),
    "cymanti" => Mesh.Of(Toadstool(.034, .070, Plum, GlowToxic, 6, 3), Tuft(Olive, .070, 5, 14).Move(.080, 0, .035), Ball(.018, Lime, 7, 5).Move(-.075, .012, .050), Ball(.012, GlowToxic, 6, 4).Move(-.095, .008, .025), Ball(.010, Lime, 6, 4).Move(-.055, .008, .075)),
    _ => Mesh.Of(Tuft(Leaf, .070, 6, 1), Tuft(Moss, .055, 5, 2).Move(.085, 0, .045), Daisy(Cream).Move(-.070, 0, .055), Daisy(Gold, .045).Move(-.045, 0, -.065), Pebble(.022, Granite, 9).Move(.060, 0, -.060)),
  };

  private static Mesh Leaflet(Paint paint) => Hull(paint, .001, (0, .004, -.026), (.018, .008, 0), (-.018, .010, 0), (0, .004, .026), (0, .001, 0));

  // Sea ------------------------------------------------------------------------------------------------------------------

  private static Mesh OneFish(Paint body, Paint fin, double k) => Mesh.Of(
    Hull(body, .010, (0, 0, .095), (-.026, .006, .040), (.026, .006, .040), (0, .044, .025), (0, -.038, .025), (-.014, 0, -.060), (.014, 0, -.060), (0, .016, -.060), (0, -.016, -.060)),
    Hull(fin, .003, (0, 0, -.036), (-.006, .050, -.110), (.006, .050, -.110), (-.006, -.042, -.105), (.006, -.042, -.105), (0, .0, -.085)),
    Hull(fin, .003, (-.005, .029, .035), (.005, .029, .035), (0, .072, -.010), (0, .018, -.030)),
    Ball(.009, Ink, 6, 4).Move(.018, .014, .057), Ball(.009, Ink, 6, 4).Move(-.018, .014, .057)).Scale(k);

  /// <summary>Two fish leaping through a carved ring of foam. Waterline at y = 0.</summary>
  private static Mesh FishShoal() => Mesh.Of(
    OneFish(Pumpkin, Cream, 1.75).Tip(-30).Turn(-20).Move(-.070, .120, .020), OneFish(Coral, Cream, 1.30).Tip(26).Turn(-10).Move(.125, .050, -.030),
    Torus(.135, .012, Snow, 14, 5).Scale(1, .7, 1).Move(-.070, .004, -.030), Torus(.085, .010, Snow, 12, 5).Scale(1, .7, 1).Move(.125, .004, .040),
    Ball(.012, Snow, 6, 4).Move(-.17, .045, .07), Ball(.009, Snow, 6, 4).Move(-.12, .075, .12), Ball(.010, Snow, 6, 4).Move(.19, .035, -.02));

  /// <summary>One plant of kelp: a leaf that waves as it rises, with the golden bladders that keep it afloat.</summary>
  internal static Mesh KelpPlant(double h, Paint leaf, int seed) {
    var dice = new Dice(seed);
    var side = Enumerable.Range(0, 7).Select(i => (.030 * (1 + (i % 2 * .5)) * (1 - (i / 7.0 * .5)), h * i / 6.0)).ToList();
    var outline = side.Concat([(0, h * 1.12)]).Concat(side.AsEnumerable().Reverse().Select(p => (-p.Item1, p.Item2))).ToArray();
    var m = Plate(outline, .013, leaf, .004).Refine(h * .24).Map(p => new V3(p.X + (p.Y * p.Y * .30), p.Y, p.Z + (Math.Sin((p.Y * 15) + seed) * .020)));
    for (var i = 0; i < 3; i++) {
      var y = h * (.42 + (i * .22));
      m.Add(Ball(.021 - (i * .003), Gold, 8, 5, 1.25).Move((i % 2 == 0 ? .034 : -.026) + (y * y * .30), y, (Math.Sin((y * 15) + seed) * .020) + .012));
    }
    return m.Turn(dice.Range(0, 360));
  }

  /// <summary>A forest of kelp that breaks the surface of the open sea.</summary>
  private static Mesh Kelp() {
    var m = Mesh.Of(Torus(.150, .010, Snow, 16, 5).Scale(1.25, .6, 1).Move(.010, .002, .010), Torus(.075, .009, Snow, 12, 5).Scale(1, .6, 1).Move(-.215, .002, .165));
    foreach (var (x, z, h, paint, seed) in ((double, double, double, Paint, int)[])[(-.060, -.060, .33, Moss, 1), (.070, -.030, .27, Olive, 2), (.010, .070, .23, Moss, 3), (.150, .060, .18, Olive, 4), (-.140, .050, .20, Moss, 5), (-.215, .165, .15, Olive, 6)])
      m.Add(KelpPlant(h, paint, seed).Move(x, -.020, z));
    return m.Wind(p => p.Y * 2.4);
  }

  /// <summary>Golden starfish drifting on the water, the sea's own treasure.</summary>
  private static Mesh Starfish() {
    var m = Mesh.Of(Plate(Star(5, .150, .062), .044, Gold, .016).Tip(-90).Lift(.0225));
    for (var i = 0; i < 5; i++) {
      for (var d = 0; d < 3; d++) m.Add(Ball(.013 - (d * .002), Cream, 6, 4).Move(0, .0445, -.040 - (d * .034)).Turn(i * 72));
    }
    return m.Add(Ball(.020, GlowPearl, 8, 5).Move(0, .0465, 0), Torus(.175, .010, Snow, 18, 5).Scale(1, .6, 1).Lift(.002));
  }
}
