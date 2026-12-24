namespace OpenPolytopia.Common.Gameplay;

public partial class Game {
  /// <summary>Counts again what everybody has. It happens by itself after everything that anybody does.</summary>
  public void CountPoints() {
    foreach (var player in Players) {
      player.Score = (Points.SEEN_TILE * player.ExploredTiles.Count) + (Points.TECHNOLOGY * player.TechTree.Depth);
      foreach (var cityId in CityIdsOf(player.Id)) {
        var city = Cities[cityId];
        player.Score += Points.CITY + (Points.CITY_LEVEL * (city.Level - 1)) + (Points.PERSON * city.Population) + (Points.PARK * city.Parks);
      }
    }

    var cells = Grid.Size * Grid.Size;
    for (var index = 0u; index < cells; index++) {
      if (this[Grid[index].Owner] is { } owner) owner.Score += PointsOfTile(index);
      // On a ship it's who is aboard that counts.
      if (Troops[index] is var troop && troop.IsValid() && this[(int)troop.Player] is { } leader)
        leader.Score += Points.STAR_OF_UNIT * Points.StarsOf(Troops, _troopNotes[index].Carried ?? troop.Type);
    }
  }

  private int PointsOfTile(uint index) {
    var position = Grid.IndexToGridPosition(index);
    if (Construction.TypeAt(this, position) is not { } type || Buildings[type] is not { } building) return Points.OWN_TILE;
    return Points.OWN_TILE + (building.IsTemple ? Points.TEMPLE_LEVEL * (int)Construction.TempleLevel(this, position)
      : building.Wonder != Wonder.None ? Points.MONUMENT : 0);
  }
}
