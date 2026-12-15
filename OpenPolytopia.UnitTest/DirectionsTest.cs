namespace OpenPolytopia;

using System.Linq;
using Common;
using Godot;
using Shouldly;

public class DirectionsTest {
  [Theory]
  [InlineData(Direction.Up, 0, -1)]
  [InlineData(Direction.Down, 0, 1)]
  [InlineData(Direction.Left, -1, 0)]
  [InlineData(Direction.Right, 1, 0)]
  [InlineData(Direction.UpLeft, -1, -1)]
  [InlineData(Direction.UpRight, 1, -1)]
  [InlineData(Direction.DownLeft, -1, 1)]
  [InlineData(Direction.DownRight, 1, 1)]
  public void TestDirectionVectors(Direction dir, int x, int y) => dir.ToVector2I().ShouldBe(new Vector2I(x, y));

  [Fact]
  public void TestDirectionRelationshipsAndAxes() {
    Direction.UpLeft.ToVector2I().ShouldBe(Direction.Up.ToVector2I() + Direction.Left.ToVector2I());
    Direction.UpRight.ToVector2I().ShouldBe(Direction.Up.ToVector2I() + Direction.Right.ToVector2I());
    Direction.DownLeft.ToVector2I().ShouldBe(Direction.Down.ToVector2I() + Direction.Left.ToVector2I());
    Direction.DownRight.ToVector2I().ShouldBe(Direction.Down.ToVector2I() + Direction.Right.ToVector2I());

    (Direction.Up.ToVector2I() + Direction.Down.ToVector2I()).ShouldBe(Vector2I.Zero);
    (Direction.Left.ToVector2I() + Direction.Right.ToVector2I()).ShouldBe(Vector2I.Zero);
    (Direction.UpLeft.ToVector2I() + Direction.DownRight.ToVector2I()).ShouldBe(Vector2I.Zero);
    (Direction.UpRight.ToVector2I() + Direction.DownLeft.ToVector2I()).ShouldBe(Vector2I.Zero);

    (WrapperDirection.Directions.Length, WrapperDirection.Directions.Distinct().Count()).ShouldBe((8, 8));
    WrapperDirection.Horizontal.ShouldBe([new Vector2I(-1, 0), new Vector2I(1, 0)]);
    WrapperDirection.Vertical.ShouldBe([new Vector2I(0, -1), new Vector2I(0, 1)]);
    WrapperDirection.Horizontal.Intersect(WrapperDirection.Vertical).ShouldBeEmpty();

    var neighbors = WrapperDirection.Directions.ToList();
    for (var x = -1; x <= 1; x++) {
      for (var y = -1; y <= 1; y++) {
        var expected = new Vector2I(x, y);
        neighbors.Count(n => n == expected).ShouldBe(expected == Vector2I.Zero ? 0 : 1);
      }
    }
  }
}
