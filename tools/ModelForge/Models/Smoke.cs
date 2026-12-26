using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>Smoke as players make it: cotton wool, pulled apart and painted black where the fire is.</summary>
public static class Smoke {
  private const int TUFTS = 13;

  public static IEnumerable<Model> All() {
    yield return new Model("fx/cotton", Cotton()) { Grounded = false, Wash = 0 };
  }

  /// <summary>
  /// All the tufts on the same spot. How still each of them stands in the wind says when it's its turn to go up, and the material takes them there.
  /// </summary>
  private static Mesh Cotton() {
    var m = new Mesh();
    for (var i = 0; i < TUFTS; i++) {
      var turn = (i + .5) / TUFTS;
      m.Add(Ball(.1, Snow, 10, 7).Turn(i * 47).Wind(_ => turn));
    }
    return m;
  }
}
