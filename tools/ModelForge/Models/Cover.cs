using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// What tells that a piece is hard to hit where it stands: something real around the back and the sides of its stand. The front belongs to
/// the ivory dial, and the ground around the stand to the beads of those who can still act: they lie at every 45 degrees, so there is room
/// between two of them. What stands behind a piece nobody sees; what counts is on its two sides, turned to the player.
/// </summary>
public static class Cover {
  /// <summary>Between the stand of a warrior and the beads there isn't much room.</summary>
  private const double INSIDE = .221, OUTSIDE = .249;
  /// <summary>Straight away from the player, and how far from there the middle between two beads is on both sides.</summary>
  private const double BEHIND = 225, SIDE = 67.5;

  public static IEnumerable<Model> All() => [
    new Model("markers/cover", Shields()) { Grounded = false, Reach = .1, Wash = .6 },
    new Model("markers/cover_wall", Wall()) { Grounded = false, Reach = .1, Wash = .6 },
  ];

  /// <summary>Puts something on the ring: how far from the middle, and at which angle from the back.</summary>
  private static Mesh On(Mesh part, double angle, double r) => part.Move(0, 0, r).Turn(BEHIND + angle);

  /// <summary>Puts something on the ring and turns its front to the player.</summary>
  private static Mesh Facing(Mesh part, double angle, double r, double aside) => part.Turn(BEHIND - 180 + aside).Move(new V3(0, 0, r).Rotate((0, 1, 0), BEHIND + angle));

  /// <summary>Two tall shields planted in the ground, and a row of stakes behind the piece from one to the other.</summary>
  private static Mesh Shields() {
    var m = new Mesh();
    for (var i = -4; i <= 4; i++) {
      var h = .128 - (Math.Abs(i) * .007) + (i % 2 * .008);
      m.Add(On(Mesh.Of(Lathe(6, Birch, 0, (.0145, 0, Birch), (.0135, h * .46, Tint), (.0135, h * .70, Birch), (.0125, h * .78, Birch.Light), (0, h))).Tip(4), i * 12.5, INSIDE + .013));
    }
    foreach (var s in (int[])[-1, 1]) {
      // Whoever holds them has gone for something to eat.
      var shield = Shield(Cream).Add(Stick((0, .150, -.008), (s * .010, .002, -.062), .007));
      m.Add(Facing(shield.Tip(-8), s * SIDE, .302, s * -10));
    }
    return m;
  }

  /// <summary>Pointed, and painted in two halves: nothing else on the table has this shape. The tip is at the origin.</summary>
  private static Mesh Shield(Paint rim) {
    var m = Plate([(-.070, .176), (0, .188), (.070, .176), (.069, .098), (.048, .046), (0, .004), (-.048, .046), (-.069, .098)], .016, rim, .004);
    foreach (var half in (int[])[-1, 1]) m.Add(Plate([(0, .172), (half * .055, .163), (half * .054, .100), (half * .038, .057), (0, .024)], .025, half < 0 ? Tint.Light : Tint, 0));
    return m.Add(Lathe(7, Brass, .002, (.017, 0), (.009, .011)).Tip(90).Move(0, .106, .012));
  }

  private static Mesh Stick(V3 from, V3 to, double r) => Tube(from, to, r, Walnut, 4);

  /// <summary>
  /// A stretch of wall between two towers. In a city there are roofs everywhere, in the same colors: so the towers have none, and the shields
  /// hang high enough to be seen over the houses.
  /// </summary>
  private static Mesh Wall() {
    var m = new Mesh();
    const int PARTS = 9;
    const double SPAN = 56, HIGH = .132;
    for (var i = 0; i < PARTS; i++) {
      var angle = -SPAN + ((i + .5) * 2 * SPAN / PARTS);
      var wide = 2 * OUTSIDE * Math.Tan(SPAN / PARTS * Math.PI / 180);
      m.Add(On(Box(wide, HIGH, OUTSIDE - INSIDE - .004, i % 3 == 1 ? Stone.Light : Stone, 0), angle, (INSIDE + OUTSIDE) / 2), On(Box(wide + .001, .012, OUTSIDE - INSIDE, Granite.Light, 0).Lift(HIGH - .004), angle, (INSIDE + OUTSIDE) / 2));
      m.Add(On(Box(wide * .56, .032, OUTSIDE - INSIDE - .004, Stone.Light, .003).Lift(HIGH + .006), angle, (INSIDE + OUTSIDE) / 2));
    }
    foreach (var s in (int[])[-1, 1]) {
      const double TOP = .262;
      var tower = Mesh.Of(Lathe(8, Stone, .005, (.062, 0), (.054, .040), (.050, TOP)).Smooth(false), Lathe(8, Granite.Light, .003, (.062, TOP - .004), (.062, TOP + .012)).Smooth(false));
      for (var i = 0; i < 8; i++) tower.Add(Box(.026, .032, .016, Stone.Light, 0).Move(0, TOP + .010, .052).Turn(i * 45));
      m.Add(Facing(tower.Add(Shield(Gold).Tip(-4).Move(0, .076, .066)), s * SIDE, .294, s * -8));
    }
    return m;
  }
}
