namespace OpenPolytopia;

using System;
using Common;
using Shouldly;

public class BuildingTest {
  private static Building MakeBuilding() => new() { Kind = TileKind.Field, TileBuilding = 0, Cost = 1, Population = 0 };

  [Fact]
  public void TestRegistrationAndValidation() {
    var manager = new BuildingManager();
    manager.RegisterBuildings(EmbeddedResources.LoadBuildings().ShouldNotBeNull());
    foreach (var type in Enum.GetValues<BuildingType>()) {
      // Nobody can build a lighthouse.
      if (type == BuildingType.Lighthouse) manager[type].ShouldBeNull();
      else manager[type].ShouldNotBeNull($"{type} isn't registered");
    }

    var custom = new BuildingManager();
    custom.RegisterBuilding(BuildingType.Road, MakeBuilding());
    Should.Throw<ArgumentException>(() => custom.RegisterBuilding(BuildingType.Road, MakeBuilding()));
    Should.Throw<ArgumentException>(() => custom.RegisterBuilding((BuildingType)42, MakeBuilding()));
    BuildingManager.TryGetResourceTile(ResourceType.None, out _, out _).ShouldBeFalse();
  }

  [Theory]
  [InlineData(ResourceType.Fruit, TileKind.Field, (int)FieldTileModifier.Fruit)]
  [InlineData(ResourceType.Crop, TileKind.Field, (int)FieldTileModifier.Crop)]
  [InlineData(ResourceType.Animal, TileKind.Forest, (int)ForestTileModifier.Animal)]
  [InlineData(ResourceType.Fish, TileKind.Water, (int)WaterTileModifier.Fish)]
  [InlineData(ResourceType.Mineral, TileKind.Mountain, (int)MountainTileModifier.Ore)]
  public void TestResourceMapping(ResourceType resource, TileKind expectedKind, int expectedModifier) {
    BuildingManager.TryGetResourceTile(resource, out var kind, out var modifier).ShouldBeTrue();
    (kind, modifier).ShouldBe((expectedKind, expectedModifier));
  }
}
