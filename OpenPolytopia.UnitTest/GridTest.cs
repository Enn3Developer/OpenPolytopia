namespace OpenPolytopia;

using Common;
using Godot;
using Shouldly;

public class GridTest {
  [Fact]
  public void TestGridIndexingAndModify() {
    var grid = new Grid(10);
    grid.GridPositionToIndex(new Vector2I(2, 2)).ShouldBe(22u);
    grid.IndexToGridPosition(22u).ShouldBe(new Vector2I(2, 2));
    grid.ModifyTile(0, (ref Tile tile) => tile.Owner = 2);
    grid[0].Owner.ShouldBe(2);
  }
}
