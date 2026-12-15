namespace OpenPolytopia.Server;

using OpenPolytopia.Common;

/// <summary>Static gameplay data shared by every game on the server.</summary>
public class GameData(
  TribeManager tribes,
  TroopsSerializedData troopsSerializedData,
  BuildingManager buildings,
  TechTreeDefinition techTreeDefinition) {
  public TribeManager Tribes { get; } = tribes;
  public TroopsSerializedData TroopsSerializedData { get; } = troopsSerializedData;
  public BuildingManager Buildings { get; } = buildings;
  public TechTreeDefinition TechTreeDefinition { get; } = techTreeDefinition;

  public static GameData LoadEmbedded() {
    var tribes = new TribeManager();
    tribes.RegisterTribes(Require(EmbeddedResources.LoadTribes(), "tribes.json"));
    var troops = Require(EmbeddedResources.LoadTroops(), "troops.json");
    var buildings = new BuildingManager();
    buildings.RegisterBuildings(Require(EmbeddedResources.LoadBuildings(), "buildings.json"));
    var techTree = TechTreeDefinition.FromSerializedData(Require(EmbeddedResources.LoadTechTree(), "tech_tree.json"));
    return new GameData(tribes, troops, buildings, techTree);
  }

  private static T Require<T>(T? value, string name) =>
    value ?? throw new InvalidOperationException($"{name} is empty; can't load game data");
}
