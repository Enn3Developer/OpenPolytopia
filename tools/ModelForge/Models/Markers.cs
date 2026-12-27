using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>Tokens the game lays on the board to talk to the player, and the small things that fly around.</summary>
public static class Markers {
  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("move", Move), ("embark", Embark), ("drench", Drench), ("attack", Attack), ("convert", Convert), ("infiltrate", Infiltrate), ("select", Select), ("hover", Hover),
      ("ring", () => RingToken(.5, .070, .016)), ("ready", Ready), ("dial", Dial), ("team", () => RingToken(.262, .020, .010)), ("land", Land), ("land_edge", LandEdge), ("land_post", LandPost), ("pin", Pin), ("pin_alert", PinAlert),
    ]) yield return new Model("markers/" + name, build()) { Grounded = false, Wash = .5 };

    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("arrow", () => Arrow().Tip(90).Move(0, 0, -.15)), ("ice_arrow", IceArrow), ("bolt", Bolt), ("trident", Trident), ("boulder", Boulder), ("cannonball", Cannonball), ("ice_ball", IceBall), ("fireball", Fireball), ("water_ball", WaterBall), ("spell", Spell), ("venom", Venom),
      ("chip", () => Hull(Tint, .006, (-.040, 0, -.020), (.030, .008, -.030), (.042, -.006, .022), (-.026, .004, .034), (-.010, .026, .004), (.012, -.022, -.004))), ("star", () => Plate(Star(5, .075, .036), .030, Gold, .008)), ("heart", Heart),
      ("puff", () => Rock(.10, .086, .10, 26, 4, Snow, .006, .05).Zenith(.5, -.3)),
      ("frozen", Frozen), ("poisoned", Poisoned), ("boosted", Boosted), ("bubble", () => Ball(.335, GlowFrost, 28, 18).Scale(1, 1.06, 1).Lift(.345)), ("drop", Drop), ("wake", Wake), ("stealth", Stealth), ("merchant", Merchant), ("merchant_sled", MerchantSled),
      ("flake", () => Plate(Star(6, .044, .014), .010, Snow, .003)),
    ]) yield return new Model("fx/" + name, build()) { Grounded = false, Wash = .5 };
  }

  private static Mesh RingToken(double r, double w, double h) {
    var m = new Mesh();
    const int N = 32;
    var b = Math.Min(w, h) * .35;
    (double R, double Y, Paint P)[] profile = [(r - w, 0, Tint.Shade), (r - w, h - b, Tint.Light), (r - w + b, h, Tint), (r - b, h, Tint.Light), (r, h - b, Tint.Shade), (r, 0, Tint)];
    for (var k = 0; k + 1 < profile.Length; k++) {
      for (var i = 0; i < N; i++) {
        double a = i * Math.Tau / N, c = (i + 1) * Math.Tau / N;
        V3 P(double angle, (double R, double Y, Paint P) p) => new(Math.Sin(angle) * p.R, p.Y, Math.Cos(angle) * p.R);
        m.Polys.Add(new Poly([P(a, profile[k]), P(a, profile[k + 1]), P(c, profile[k + 1]), P(c, profile[k])], profile[k].P));
      }
    }
    return m.Outward();
  }

  /// <summary>Wooden disc with a dimple: a step is possible here.</summary>
  private static Mesh Move() => Mesh.Of(RingToken(.185, .036, .024), Lathe(20, Tint, .005, (.110, 0), (.104, .020)));

  private static Mesh Embark() {
    var m = RingToken(.250, .040, .024);
    m.Add(Shapes.Block(.028, .020, .250, Tint.Light, .005).Move(0, .012, .005), Shapes.Block(.130, .020, .028, Tint.Light, .005).Move(0, .012, -.062), RingToken(.042, .018, .0236).Move(0, 0, -.140));
    m.Add(Slab([(-.128, .035), (-.108, .020), (-.082, .078), (0, .112), (.082, .078), (.108, .020), (.128, .035), (.112, .110), (0, .160), (-.112, .110)], .022, Tint.Light, .005));
    return m;
  }

  /// <summary>A drop in a thin ring: there is nobody here to hit, but the ground can get wet.</summary>
  private static Mesh Drench() => RingToken(.170, .022, .018).Add(
    Slab([(0, -.112), (.030, -.056), (.062, -.004), (.070, .042), (.050, .082), (0, .100), (-.050, .082), (-.070, .042), (-.062, -.004), (-.030, -.056)], .024, Tint.Light, .006));

  /// <summary>Target drawn with four wedges closing in on the victim.</summary>
  private static Mesh Attack() {
    var m = RingToken(.400, .040, .022);
    for (var i = 0; i < 4; i++) m.Add(Slab([(0, .270), (.052, .352), (.052, .470), (-.052, .470), (-.052, .352)], .030, Tint.Light, .008).Turn((i * 90) + 45));
    return m;
  }

  private static Mesh Convert() {
    var m = RingToken(.400, .030, .022).Add(RingToken(.300, .018, .018));
    for (var i = 0; i < 6; i++) m.Add(Slab([(0, .300), (.030, .350), (0, .450), (-.030, .350)], .026, Tint.Light, .006).Turn(i * 60));
    return m;
  }

  private static Mesh Infiltrate() => Mesh.Of(RingToken(.400, .026, .020), Mesh.Of(
    Plate([(-.040, .10), (.040, .10), (.034, .30), (0, .42), (-.034, .30)], .030, Tint.Light, .011), Shapes.Block(.170, .034, .046, Gold, .009).Lift(.095), Peg(.021, .100, Plum, .004, 8), Ball(.032, Gold, 9, 6).Lift(-.014)).Roll(180).Turn(45).Lift(1.18));

  private static Mesh Select() {
    var m = new Mesh();
    for (var i = 0; i < 4; i++) m.Add(Slab([(.492, .236), (.492, .455), (.455, .492), (.236, .492), (.236, .440), (.424, .440), (.440, .424), (.440, .236)], .030, Tint, .009).Turn(i * 90));
    return m;
  }

  /// <summary>Sheet as big as a tile, without gaps: many of them side by side color the land of a city.</summary>
  private static Mesh Land() => Slab([(.5, -.5), (.5, .5), (-.5, .5), (-.5, -.5)], .004, Tint, 0);

  /// <summary>Rail on the +Z side of a tile, thick enough to be seen over the one that marks the owner.</summary>
  private static Mesh LandEdge() => Slab([(.5, .436), (.5, .5012), (-.5, .5012), (-.5, .436)], .0455, Tint, .012);

  /// <summary>It goes over the post of the owner like a hat, and all of it has to fit in.</summary>
  private static Mesh LandPost() => Lathe(8, Tint, .006, (.056, 0, Tint.Shade), (.052, .050), (.040, .066), (.038, .092), (0, .118, Tint.Light)).Smooth(false);

  private static Mesh Hover() {
    var m = new Mesh();
    const double A = .486, B = .458;
    for (var i = 0; i < 4; i++) {
      m.Add(Slab([(A, -.440), (A, .440), (B, .430), (B, -.430)], .017, Tint, .004).Turn(i * 90));
      m.Add(Slab([(A, .440), (.440, A), (.430, B), (B, .430)], .017, Tint, .004).Turn(i * 90));
    }
    return m;
  }

  /// <summary>Small beads around the stand of a piece that can still act. On sand they would be lost without the ink around them.</summary>
  private static Mesh Ready() {
    var m = new Mesh();
    for (var i = 0; i < 8; i++) {
      m.Add(Slab([(-.042, .011), (0, .046), (.042, .011), (.037, -.022), (0, .000), (-.037, -.022)], .005, Walnut.Shade, 0).Move(0, 0, .272).Turn(i * 45));
      m.Add(Slab([(-.034, .011), (0, .039), (.034, .011), (.030, -.014), (0, .008), (-.030, -.014)], .016, Tint, .003).Move(0, 0, .272).Turn(i * 45));
    }
    return m;
  }

  /// <summary>
  /// The band around the front of the stand of a wounded piece, tilted towards whoever sits at the table, on which one reads how much is
  /// left of it: miniatures have a dial there too. How far it goes is up to its paint.
  /// </summary>
  private static Mesh Dial() {
    var m = new Mesh();
    const int N = 48;
    const double HALF = Math.PI * .53;
    (double R, double Y) top = (.184, .050), bottom = (.250, .003);
    for (var i = 0; i < N; i++) {
      double a = HALF * ((i * 2.0 / N) - 1), c = HALF * (((i + 1) * 2.0 / N) - 1);
      V3 P(double angle, (double R, double Y) p) => new(Math.Sin(angle) * p.R, p.Y, Math.Cos(angle) * p.R);
      m.Polys.Add(new Poly([P(a, top), P(a, bottom), P(c, bottom), P(c, top)], Cream));
    }
    return m.Turn(45);
  }

  private static Mesh Pin() => Mesh.Of(
    Lathe(16, Tint, .004, (0, 0), (.020, .050), (.105, .235), (.150, .330), (.150, .400), (.105, .470), (.045, .498), (0, .502)), Lathe(16, Cream, .004, (.092, 0), (.088, .012)).Tip(90).Turn(45).Move(.098, .365, .098), Plate(Star(5, .062, .029), .016, Gold, .004).Turn(45).Move(.110, .362, .110));

  private static Mesh PinAlert() => Mesh.Of(
    Hull(Tint, .018, (-.050, .160, -.042), (.050, .160, -.042), (-.050, .160, .042), (.050, .160, .042), (-.092, .560, -.060), (.092, .560, -.060), (-.092, .560, .060), (.092, .560, .060), (0, .600, 0)).Turn(45), Ball(.066, Tint, 12, 8).Lift(.066));

  // Projectiles fly towards +Z ----------------------------------------------------------------------------------------

  private static Mesh IceArrow() => Mesh.Of(Lathe(6, GlowFrost, 0, (.004, -.16), (.012, -.05), (.012, .08), (.032, .09), (0, .20)).Smooth(false), Crystal(.012, .06, GlowFrost, 4).Roll(120).Lift(-.10), Crystal(.012, .06, GlowFrost, 4).Roll(-120).Lift(-.10)).Tip(90);
  private static Mesh Bolt() => Mesh.Of(Peg(.012, .22, Walnut, 0, 6).Lift(-.12), Cone(.028, .080, Steel, 5).Lift(.095), Plate([(-.026, 0), (.026, 0), (.018, .060), (-.018, .060)], .008, Tint, .002).Lift(-.1185), Plate([(-.026, 0), (.026, 0), (.018, .060), (-.018, .060)], .008, Tint, .002).Turn(90).Lift(-.1165)).Tip(90);
  private static Mesh Trident() => Mesh.Of(Peg(.012, .34, Gold, 0, 7).Lift(-.18), Shapes.Block(.100, .018, .020, Gold, .004).Lift(.150), Cone(.014, .105, Gold, 5).Lift(.155), Cone(.012, .080, Gold, 5).Move(-.042, .155, 0), Cone(.012, .080, Gold, 5).Move(.042, .155, 0)).Tip(90);
  private static Mesh Boulder() => Rock(.090, .084, .088, 16, 5, Granite, .010, .1);
  private static Mesh Cannonball() => Mesh.Of(Ball(.072, Iron, 12, 8), Lathe(7, GlowFire, 0, (0, -.270), (.022, -.200), (.050, -.110), (.030, -.070)).Smooth(false).Tip(90));
  private static Mesh IceBall() => Mesh.Of(Rock(.090, .090, .090, 20, 3, GlowFrost, .008, .1), Rock(.055, .055, .10, 12, 4, Snow, .004, .1).Move(0, 0, -.10));

  /// <summary>Ball of fire whose tongues all curl the same way, so that it looks right while it tumbles.</summary>
  private static Mesh Fireball() {
    var m = Rock(.074, .074, .074, 22, 7, GlowFire, .004, .06);
    const int TONGUES = 12;
    for (var i = 0; i < TONGUES; i++) {
      // Evenly spread over the ball and combed along the parallels.
      double y = 1 - ((i + .5) * 2 / TONGUES), r = Math.Sqrt(1 - (y * y)), a = i * Math.PI * (3 - Math.Sqrt(5));
      V3 up = (Math.Sin(a) * r, y, Math.Cos(a) * r), along = (Math.Cos(a), 0, -Math.Sin(a)), side = up.Cross(along);
      var size = i % 3 == 0 ? 1.12 : .92;
      m.Add(Lathe(6, i % 4 == 3 ? GlowFire : GlowLava, 0, (.040, 0), (.037, .026), (.027, .056), (.013, .086), (0, .112)).Smooth(false).Map(p => new V3(p.X, p.Y, p.Z + (p.Y * p.Y * 9)) * size).Map(p => (side * p.X) + (up * (p.Y + .034)) + (along * (p.Z - .020))).Outward());
    }
    return m.Scale(.88);
  }

  /// <summary>Wobbling ball of water that loses a few drops on the way.</summary>
  private static Mesh WaterBall() => Mesh.Of(
    Ball(.086, Sea, 14, 9).Scale(1, .92, 1.06).Repaint((c, _, p) => c.Y < -.034 ? Sea.Shade : c.Y > .030 ? Sky : p), Ball(.026, GlowFrost, 9, 5).Scale(1.4, .4, .9).Aim((.45, .8, .35)).Move(.034, .062, .032), Ball(.011, GlowFrost, 7, 5).Move(-.024, .070, .030),
    Lathe(8, Sea, 0, (0, -.040), (.018, -.012), (.023, .006), (.015, .022), (0, .028)).Tip(90).Move(.036, .034, -.128), Lathe(8, Sky.Light, 0, (0, -.030), (.014, -.009), (.018, .004), (.012, .016), (0, .021)).Tip(90).Move(-.048, -.006, -.140), Ball(.014, GlowFrost, 7, 5).Move(.002, .066, -.146));

  private static Mesh Spell() => Mesh.Of(Ball(.050, GlowMagic, 10, 7), Torus(.085, .008, Gold, 18, 5).Tip(60), Torus(.085, .008, GlowSpirit, 18, 5).Tip(-50).Turn(40));
  private static Mesh Venom() => Mesh.Of(Lathe(9, GlowToxic, 0, (0, -.120), (.020, -.060), (.050, .010), (.040, .050), (0, .070)).Tip(90), Ball(.020, GlowToxic, 7, 5).Move(.05, .03, -.10), Ball(.014, GlowToxic, 7, 5).Move(-.04, -.02, -.14));

  /// <summary>One of many, when something falls into the water.</summary>
  private static Mesh Drop() => Mesh.Of(Lathe(8, Sea, 0, (0, -.044), (.030, -.030), (.036, -.006, Sky), (.024, .024), (0, .062)), Ball(.010, GlowFrost, 6, 4).Move(.012, .004, .026));

  private static Mesh Heart() => Plate([(0, -.075), (.075, .005), (.085, .045), (.058, .072), (.024, .066), (0, .038), (-.024, .066), (-.058, .072), (-.085, .045), (-.075, .005)], .034, Crimson, .010);

  // Status -----------------------------------------------------------------------------------------------------------------

  /// <summary>Ice creeping up from the stand and holding the piece.</summary>
  private static Mesh Frozen() {
    var m = new Mesh();
    var dice = new Dice(5);
    for (var i = 0; i < 11; i++) {
      double a = (i * 360.0 / 11) + dice.Jitter(10), h = i % 3 == 0 ? .38 : dice.Range(.14, .28);
      m.Add(Crystal(.036 + (h * .05), h, i % 2 == 0 ? Sky : GlowFrost, 5).Zenith(.2, -.4).Tip(10).Move(0, 0, .222).Turn(a));
    }
    return m.Add(Lathe(11, Paints.Ice, .006, (.275, 0), (.235, .030)).Smooth(false));
  }

  /// <summary>
  /// Bubbles that come up around the feet: the shader of the game takes them one by one, so there is one in the middle of
  /// every sixth of the circle, all at the same distance.
  /// </summary>
  private static Mesh Poisoned() {
    var m = new Mesh();
    double[] sizes = [.040, .026, .034, .022, .037, .029];
    for (var i = 0; i < sizes.Length; i++) {
      var bubble = Mesh.Of(Ball(sizes[i], GlowToxic, 11, 8), Ball(sizes[i] * .34, GlowPearl, 7, 5).Scale(1, .5, 1).Aim((.5, .8, .5)).Move(sizes[i] * .50, sizes[i] * .72, sizes[i] * .42));
      m.Add(bubble.Move(Math.Sin((i + .5) * Math.PI / 3) * .235, .070, Math.Cos((i + .5) * Math.PI / 3) * .235));
    }
    return m;
  }

  /// <summary>Trading boat, much smaller than the ships that fight.</summary>
  private static Mesh Merchant() => Mesh.Of(
    Hull(Oak, .006, (-.040, .040, -.105), (.040, .040, -.105), (-.052, .046, 0), (.052, .046, 0), (0, .060, .135), (-.022, -.020, -.085), (.022, -.020, -.085), (-.028, -.020, .020), (.028, -.020, .020), (0, -.010, .085)),
    Shapes.Block(.086, .010, .190, Walnut, .003).Move(0, .046, -.010), Peg(.0065, .200, Walnut, 0, 6).Move(0, .040, .018),
    Hull(Tint, .004, (-.062, .085, .024), (.062, .085, .024), (-.044, .205, .022), (.044, .205, .022), (-.050, .100, .052), (.050, .100, .052), (0, .150, .062)),
    Crate(.042).Move(-.016, .050, -.062), Crate(.032, Birch).Move(.022, .050, -.036), Ball(.010, Gold, 7, 5).Move(0, .245, .018));

  /// <summary>The same merchant where the sea is frozen: a sled with a blanket over the crates, and a dog that knows the way.</summary>
  private static Mesh MerchantSled() {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube(Curve(3, (s * .036, .006, -.130), (s * .036, .005, .010), (s * .034, .038, .062)), [.0065], Birch, 5));
      foreach (var z in (double[])[-.095, -.020]) m.Add(Peg(.005, .024, Oak, 0, 5).Move(s * .036, .006, z));
      m.Add(Tube((s * .030, .034, .055), (s * .012, .046, .128), .003, Walnut, 4));
    }
    m.Add(Shapes.Block(.092, .010, .160, Walnut, .003).Move(0, .028, -.052));
    m.Add(Crate(.044).Move(-.018, .034, -.098), Crate(.034, Birch).Move(.022, .034, -.104));
    m.Add(Hull(Tint, .006, (-.044, .034, -.072), (.044, .034, -.072), (-.044, .034, .018), (.044, .034, .018), (-.034, .092, -.064), (.034, .092, -.064), (-.030, .080, .010), (.030, .080, .010), (0, .106, -.030)));
    m.Add(Peg(.0055, .175, Walnut, 0, 6).Move(-.030, .034, -.122), Plate([(0, 0), (-.084, .020), (0, .052)], .008, Tint.Light, .002).Turn(-90).Move(-.030, .150, -.124));
    return m.Add(Husky().Move(0, 0, .150));
  }

  private static Mesh Husky() {
    var m = Mesh.Of(Ball(.024, Slate, 9, 7).Scale(.82, .85, 1.55).Lift(.046), Ball(.019, Snow, 8, 6).Scale(.8, .9, 1).Move(0, .046, .024));
    foreach (var (x, z) in ((int, double)[])[(-1, .024), (1, .024), (-1, -.024), (1, -.024)]) m.Add(Peg(.0052, .034, Snow, 0, 5).Move(x * .011, 0, z));
    m.Add(Ball(.0185, Slate, 9, 7).Move(0, .078, .040), Ball(.011, Snow, 7, 5).Scale(.85, .8, 1.3).Move(0, .073, .058), Ball(.0036, Ink, 5, 4).Move(0, .075, .072));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Slate.Shade, .001, (s * .005, .092, .036), (s * .017, .088, .036), (s * .012, .110, .034), (s * .010, .091, .044)));
    return m.Add(Tube(Curve(3, (0, .052, -.034), (0, .078, -.052), (0, .096, -.036), (0, .088, -.022)), [.007, .009, .009, .008, .007, .006, .005, .004, .003], Snow, 5));
  }

  private static Mesh Boosted() {
    var m = RingToken(.290, .022, .012).Repaint((_, _, p) => GlowSpirit with { Step = p.Step });
    for (var i = 0; i < 4; i++) for (var k = 0; k < 2; k++) m.Add(Plate([(-.046, 0), (0, .038), (.046, 0), (.046, .026), (0, .066), (-.046, .026)], .016, GlowSpirit, .004).Move(0, .07 + (k * .075), .262).Turn((i * 90) + 45));
    return m;
  }

  private static Mesh Wake() {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(Snow, .003, (s * .105, 0, .200), (s * .125, 0, .185), (s * .205, 0, -.180), (s * .240, 0, -.200), (s * .185, 0, -.120), (s * .16, .014, .02), (s * .20, .012, -.14)));
      m.Add(Hull(Snow, .003, (s * .215, 0, -.215), (s * .270, 0, -.300), (s * .235, 0, -.300), (s * .235, .010, -.27)), Hull(Snow, .003, (s * .055, 0, -.300), (s * .085, 0, -.300), (s * .075, 0, -.400), (s * .07, .010, -.34)));
    }
    return m;
  }

  /// <summary>Swirl of dust around pieces that move unseen.</summary>
  private static Mesh Stealth() {
    var m = new Mesh();
    for (var i = 0; i < 3; i++) m.Add(Tube([.. Enumerable.Range(0, 9).Select(k => { var a = (i * 2.094) + (k * .20); var r = .255 + (k * .006); return new V3(Math.Sin(a) * r, .016 + (k * .006), Math.Cos(a) * r); })], [.002, .008, .012, .014, .014, .012, .009, .005, .001], Lilac, 5));
    return m;
  }
}
