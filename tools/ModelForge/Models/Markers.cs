using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>Tokens the game lays on the board to talk to the player, and the small things that fly around.</summary>
public static class Markers {
  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("move", Move), ("embark", Embark), ("attack", Attack), ("convert", Convert), ("infiltrate", Infiltrate), ("select", Select), ("hover", Hover),
      ("ring", () => RingToken(.5, .070, .016)), ("ready", Ready), ("team", () => RingToken(.262, .020, .010)), ("pin", Pin), ("pin_alert", PinAlert),
    ]) yield return new Model("markers/" + name, build()) { Grounded = false, Wash = .5 };

    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("arrow", () => Arrow().Tip(90).Move(0, 0, -.15)), ("ice_arrow", IceArrow), ("bolt", Bolt), ("trident", Trident), ("boulder", Boulder), ("cannonball", Cannonball), ("ice_ball", IceBall), ("spell", Spell), ("venom", Venom),
      ("chip", () => Hull(Tint, .006, (-.040, 0, -.020), (.030, .008, -.030), (.042, -.006, .022), (-.026, .004, .034), (-.010, .026, .004), (.012, -.022, -.004))), ("star", () => Plate(Star(5, .075, .036), .030, Gold, .008)), ("heart", Heart),
      ("puff", () => Rock(.10, .086, .10, 26, 4, Snow, .006, .05).Zenith(.5, -.3)),
      ("frozen", Frozen), ("poisoned", Poisoned), ("boosted", Boosted), ("wake", Wake), ("stealth", Stealth),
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
    m.Add(Shapes.Block(.028, .020, .250, Tint.Light, .005).Move(0, .012, .005), Shapes.Block(.130, .020, .028, Tint.Light, .005).Move(0, .012, -.062), RingToken(.042, .018, .022).Move(0, 0, -.140));
    m.Add(Slab([(-.128, .035), (-.108, .020), (-.082, .078), (0, .112), (.082, .078), (.108, .020), (.128, .035), (.112, .110), (0, .160), (-.112, .110)], .022, Tint.Light, .005));
    return m;
  }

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

  private static Mesh Hover() {
    var m = new Mesh();
    const double A = .486, B = .458;
    for (var i = 0; i < 4; i++) {
      m.Add(Slab([(A, -.440), (A, .440), (B, .430), (B, -.430)], .016, Tint, .004).Turn(i * 90));
      m.Add(Slab([(A, .440), (.440, A), (.430, B), (B, .430)], .016, Tint, .004).Turn(i * 90));
    }
    return m;
  }

  /// <summary>Small beads around the stand of a piece that can still act.</summary>
  private static Mesh Ready() {
    var m = new Mesh();
    for (var i = 0; i < 8; i++) m.Add(Slab([(-.030, .010), (0, .034), (.030, .010), (.026, -.012), (0, .008), (-.026, -.012)], .014, Tint, .003).Move(0, 0, .272).Turn(i * 45));
    return m;
  }

  private static Mesh Pin() => Mesh.Of(
    Lathe(16, Tint, .004, (0, 0), (.020, .050), (.105, .235), (.150, .330), (.150, .400), (.105, .470), (.045, .498), (0, .502)), Lathe(16, Cream, .004, (.092, 0), (.088, .012)).Tip(90).Turn(45).Move(.098, .365, .098), Plate(Star(5, .062, .029), .016, Gold, .004).Turn(45).Move(.110, .362, .110));

  private static Mesh PinAlert() => Mesh.Of(
    Hull(Tint, .018, (-.050, .160, -.042), (.050, .160, -.042), (-.050, .160, .042), (.050, .160, .042), (-.092, .560, -.060), (.092, .560, -.060), (-.092, .560, .060), (.092, .560, .060), (0, .600, 0)).Turn(45), Ball(.066, Tint, 12, 8).Lift(.066));

  // Projectiles fly towards +Z ----------------------------------------------------------------------------------------

  private static Mesh IceArrow() => Mesh.Of(Lathe(6, GlowFrost, 0, (.004, -.16), (.012, -.05), (.012, .08), (.032, .09), (0, .20)).Smooth(false), Crystal(.012, .06, GlowFrost, 4).Roll(120).Lift(-.10), Crystal(.012, .06, GlowFrost, 4).Roll(-120).Lift(-.10)).Tip(90);
  private static Mesh Bolt() => Mesh.Of(Peg(.012, .22, Walnut, 0, 6).Lift(-.12), Cone(.028, .080, Steel, 5).Lift(.095), Plate([(-.026, 0), (.026, 0), (.018, .060), (-.018, .060)], .008, Tint, .002).Lift(-.12), Plate([(-.026, 0), (.026, 0), (.018, .060), (-.018, .060)], .008, Tint, .002).Turn(90).Lift(-.12)).Tip(90);
  private static Mesh Trident() => Mesh.Of(Peg(.012, .34, Gold, 0, 7).Lift(-.18), Shapes.Block(.100, .018, .020, Gold, .004).Lift(.150), Cone(.014, .105, Gold, 5).Lift(.155), Cone(.012, .080, Gold, 5).Move(-.042, .155, 0), Cone(.012, .080, Gold, 5).Move(.042, .155, 0)).Tip(90);
  private static Mesh Boulder() => Rock(.090, .084, .088, 16, 5, Granite, .010, .1);
  private static Mesh Cannonball() => Mesh.Of(Ball(.072, Iron, 12, 8), Lathe(7, GlowFire, 0, (.030, -.070), (.050, -.110), (.022, -.200), (0, -.270)).Smooth(false).Tip(90));
  private static Mesh IceBall() => Mesh.Of(Rock(.090, .090, .090, 20, 3, GlowFrost, .008, .1), Rock(.055, .055, .10, 12, 4, Snow, .004, .1).Move(0, 0, -.10));
  private static Mesh Spell() => Mesh.Of(Ball(.050, GlowMagic, 10, 7), Torus(.085, .008, Gold, 18, 5).Tip(60), Torus(.085, .008, GlowSpirit, 18, 5).Tip(-50).Turn(40));
  private static Mesh Venom() => Mesh.Of(Lathe(9, GlowToxic, 0, (0, -.120), (.020, -.060), (.050, .010), (.040, .050), (0, .070)).Tip(90), Ball(.020, GlowToxic, 7, 5).Move(.05, .03, -.10), Ball(.014, GlowToxic, 7, 5).Move(-.04, -.02, -.14));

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

  private static Mesh Poisoned() {
    var m = Slab([.. Enumerable.Range(0, 16).Select(i => { var a = i * Math.Tau / 16; var r = i % 2 == 0 ? .285 : .238; return (Math.Sin(a) * r, Math.Cos(a) * r); })], .014, GlowToxic, .004);
    foreach (var (a, y, r) in ((double, double, double)[])[(20, .10, .034), (75, .30, .026), (130, .18, .022), (170, .42, .020), (215, .12, .030), (260, .34, .024), (320, .24, .028)]) m.Add(Ball(r, GlowToxic, 9, 6).Move(Math.Sin(a * Math.PI / 180) * .235, y, Math.Cos(a * Math.PI / 180) * .235));
    return m;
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
