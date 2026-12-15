namespace OpenPolytopia;

using Common;
using Shouldly;

public class TileTest {
  [Fact]
  public void TestTileProperties() {
    new Tile(TileKind.Mountain).Kind.ShouldBe(TileKind.Mountain);

    var t = new Tile(TileKind.Field);
    (t.Roads, t.Ruin, t.Modifier, t.Building, t.Owner, t.Biome, t.City, t.Wonder)
      .ShouldBe((false, false, 0, 0, 0, TribeType.Imperius, 0, Wonder.None));

    t.Roads = true;
    t.Ruin = true;
    t.SetTileModifier(FieldTileModifier.Fruit);
    t.SetTileBuilding(FieldTileBuilding.Market);
    t.Owner = 2;
    t.Biome = TribeType.Elyrion;
    t.City = 20;
    t.Wonder = Wonder.EmperorsTomb;

    (t.Roads, t.Ruin, t.GetTileModifier<FieldTileModifier>(), t.GetTileBuilding<FieldTileBuilding>(),
      t.Owner, t.Biome, t.City, t.Wonder)
      .ShouldBe((true, true, FieldTileModifier.Fruit, FieldTileBuilding.Market, 2, TribeType.Elyrion, 20, Wonder.EmperorsTomb));
  }
}
