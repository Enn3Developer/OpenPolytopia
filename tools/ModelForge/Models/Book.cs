using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>The rulebook that comes in the box: the little one that stands for it, the sheet of paper that turns, and the pin of the notes.</summary>
public static class Book {
  /// <summary>Strips across the sheet: enough to bend it without seeing where.</summary>
  private const int STRIPS = 40, BANDS = 8;

  public static IEnumerable<Model> All() {
    yield return new Model("tokens/rulebook", Rulebook()) { Grounded = false, Wash = .35 };
    yield return new Model("tokens/pin", Pin()) { Grounded = false, Wash = .35 };
    // Flat, one unit wide and long, with the spine along Z at x = 0: shaders/page.gdshader bends it and prints on it.
    yield return new Model("table/page", Page()) { Grounded = false, Wash = 0 };
  }

  /// <summary>Open, leaning on its cover, with the chapters that stick out on the right and a ribbon to find the place again.</summary>
  private static Mesh Rulebook() {
    var m = Mesh.Of(Shapes.Block(.056, .420, .034, Deep.Shade, .010).Move(0, 0, -.054));
    foreach (var side in (int[])[-1, 1]) {
      var half = Mesh.Of(
        Shapes.Block(.256, .420, .030, Deep, .012).Move(.128, 0, -.042),
        Shapes.Block(.216, .352, .034, Birch, .006).Move(.108, 0, -.012),
        Shapes.Block(.210, .346, .024, Cream, .010).Move(.105, .002, .014));
      if (side > 0) {
        foreach (var (i, paint) in ((int, Paint)[])[(0, Gold), (1, Crimson), (2, Leaf)]) half.Add(Shapes.Block(.080, .086, .020, paint, .008).Move(.246, .112 - (i * .112), .000));
        foreach (var (y, w) in ((double, double)[])[(.112, .146), (.062, .112), (.012, .146), (-.038, .146), (-.088, .080)]) half.Add(Shapes.Block(w, .026, .008, Walnut, .002).Move(.030 + (w / 2), y, .027));
      }
      else {
        // On the page in front there is a picture: a star, like everywhere else.
        half.Add(Plate(Star(5, .092, .042), .022, Gold, .006).Move(.106, .054, .034));
        foreach (var (y, w) in ((double, double)[])[(-.070, .146), (-.118, .100)]) half.Add(Shapes.Block(w, .026, .008, Walnut, .002).Move(.106, y, .027));
      }
      half.Turn(-17);
      m.Add(side > 0 ? half : half.Mirror());
    }
    m.Add(Hull(Crimson, .003, (-.022, -.150, .004), (.022, -.150, .004), (-.022, -.276, .012), (.022, -.250, .012), (0, -.150, .022), (0, -.258, .028)));
    return m.Turn(-10);
  }

  /// <summary>What holds a note: a turned head on a needle, that leans like all those pushed in by hand.</summary>
  private static Mesh Pin() => Mesh.Of(
    Lathe(8, Steel.Light, .001, (.005, -.205), (.013, -.150), (.013, .010)),
    Lathe(16, Crimson, .010, (.118, 0), (.126, .020), (.112, .044), (.060, .058), (.050, .100), (.056, .150), (.104, .176), (.112, .200), (.086, .222), (0, .230))).Tip(18).Roll(-34);

  private static Mesh Page() {
    var m = new Mesh();
    for (var i = 0; i < STRIPS; i++) {
      for (var k = 0; k < BANDS; k++) {
        double x = (double)i / STRIPS, next = (i + 1.0) / STRIPS, z = ((double)k / BANDS) - .5, far = ((k + 1.0) / BANDS) - .5;
        m.Polys.Add(new Poly([(x, 0, z), (x, 0, far), (next, 0, far), (next, 0, z)], Cream));
      }
    }
    return m;
  }
}
