namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Which cities trade with the capital, and which way goods go.</summary>
public class TradeNetworkTest {
  private const int SIZE = 16;
  private static readonly Vector2I _capital = P(2, 4), _port = P(3, 4);

  /// <summary>
  /// A sea with the capital of the first player on it, a port next to the capital, and another city of the same player
  /// to the east with a port of its own; <paramref name="water"/> tiles of sea lie between the two ports.
  /// </summary>
  private static (Game Game, uint Far) NewSea(int water, TileKind kind = TileKind.Water, byte team = 0) {
    var grid = new Grid(SIZE);
    for (var i = 0u; i < SIZE * SIZE; i++) grid.ModifyTile(i, (ref Tile t) => t.Kind = kind);
    var pieces = BuildPieces();
    var cities = new CityManager(grid);
    uint Settle(Vector2I position, int owner, bool capital) {
      var id = cities.RegisterCity(position);
      grid.ModifyTile(position, (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Village, (int)VillageTileModifier.City));
      cities.ModifyCity(id, (ref CityData c) => (c.Owner, c.Level, c.Capital) = (owner, 1, capital));
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++)
          grid.ModifyTile(position + P(dx, dy), (ref Tile t) => (t.Owner, t.City) = (owner, (int)id));
      }
      return id;
    }
    Settle(_capital, 1, capital: true);
    Settle(P(2, 13), 2, capital: true);
    var farPort = _port + P(water + 1, 0);
    var far = Settle(farPort + P(1, 0), 1, capital: false);
    var troops = new TroopManager(SIZE);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    var game = new Game(grid, cities, troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Imperius, 1, team), new Player(TribeType.Imperius, 2, team), new Player(TribeType.Imperius, 3)]);
    game.Start();
    ExploreAll(game);
    foreach (var port in new[] { _port, farPort })
      grid.ModifyTile(port, (ref Tile t) => (t.Kind, t.Building) = (TileKind.Water, (int)WaterTileBuilding.Port));
    return (game, far);
  }

  private static bool Trades(Game game, uint city) => TradeNetwork.Of(game, 1).Cities.Contains(city);

  [Theory]
  [InlineData(0, true)]
  [InlineData(1, true)]
  [InlineData(5, true)]
  [InlineData(6, false)]
  public void TestPortsReachFiveTilesOverTheWater(int water, bool isConnected) {
    var (game, far) = NewSea(water);
    Trades(game, far).ShouldBe(isConnected);
    var routes = TradeNetwork.Of(game, 1).Routes;
    routes.Count.ShouldBe(isConnected ? 1 : 0);
    if (!isConnected) return;
    // Straight ahead, both ports included.
    routes[0].Way.ShouldBe(TradeWay.Sea);
    routes[0].Tiles.ShouldBe(Enumerable.Range(0, water + 2).Select(step => _port + P(step, 0)));
  }

  [Fact]
  public void TestTheOceanIsForSailors() {
    var (game, far) = NewSea(3, TileKind.Ocean);
    Trades(game, far).ShouldBeFalse();
    game[1]!.TechTree.Research(TechIds.SAILING);
    Trades(game, far).ShouldBeTrue();
  }

  [Fact]
  public void TestGoodsKeepOutOfTheFogAndOfEnemyWaters() {
    var (game, far) = NewSea(3);
    for (var y = 0; y < SIZE; y++) game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(5, y));
    Trades(game, far).ShouldBeFalse();
    ExploreAll(game);
    for (var y = 0; y < SIZE; y++) game.Grid.ModifyTile(P(5, y), (ref Tile t) => t.Owner = 3);
    Trades(game, far).ShouldBeFalse();
  }

  [Fact]
  public void TestTeamMatesLendTheirWatersTheirPortsAndTheirRoads() {
    var (game, far) = NewSea(3, team: 1);
    for (var y = 0; y < SIZE; y++) game.Grid.ModifyTile(P(5, y), (ref Tile t) => t.Owner = 2);
    Trades(game, far).ShouldBeTrue();

    // Too far for one trip, but a friend has a harbor halfway.
    var (wide, coast) = NewSea(7, team: 1);
    Trades(wide, coast).ShouldBeFalse();
    wide.Grid.ModifyTile(P(7, 4), (ref Tile t) => (t.Owner, t.Building) = (2, (int)WaterTileBuilding.Port));
    Trades(wide, coast).ShouldBeTrue();
    TradeNetwork.Of(wide, 1).Routes.Count.ShouldBe(2);
  }

  [Fact]
  public void TestAPortHasToTouchTheCityOrARoad() {
    var (game, far) = NewSea(2);
    // The port moves a tile away from the city: it still belongs to it, but nothing leads there.
    var away = P(5, 6);
    game.Grid.ModifyTile(P(6, 4), (ref Tile t) => t.Building = 0);
    game.Grid.ModifyTile(away, (ref Tile t) => (t.Building, t.Owner, t.City) = ((int)WaterTileBuilding.Port, 1, (int)far));
    Trades(game, far).ShouldBeFalse();
    game.Grid.ModifyTile(P(6, 5), (ref Tile t) => (t.Kind, t.Roads) = (TileKind.Field, true));
    Trades(game, far).ShouldBeTrue();
  }

  [Fact]
  public void TestTradeComesAndGoesWithItsPeople() {
    var (game, far) = NewSea(3);
    var capital = game.CityIdsOf(1).First();
    (game.Cities[far].Connected, game.Cities[far].Population, game.Cities[capital].Population).ShouldBe((false, 0, 0));
    game.EndTurn(1);
    (game.Cities[far].Connected, game.Cities[far].Population, game.Cities[capital].Population).ShouldBe((true, 1, 1));

    // Somebody else settles in the middle of the way.
    for (var y = 0; y < SIZE; y++) game.Grid.ModifyTile(P(5, y), (ref Tile t) => t.Owner = 3);
    game.EndTurn(2);
    (game.Cities[far].Connected, game.Cities[far].Population, game.Cities[capital].Population).ShouldBe((false, 0, 0));
  }

  [Fact]
  public void TestALostCityTakesItsTradeWithIt() {
    var (game, far) = NewSea(3);
    var capital = game.CityIdsOf(1).First();
    game.EndTurn(1);
    var city = game.Grid.IndexToGridPosition(game.Cities.GetIndex(far));
    game.Troops.SpawnTroop(city, 2, 0, TroopType.Warrior);
    game.Capture(2, city).Result.ShouldBe(GameActionResult.Ok);
    (game.Cities[far].Connected, game.Cities[far].Population, game.Cities[capital].Population).ShouldBe((false, 0, 0));
  }

  [Fact]
  public void TestAHarborInBetweenMakesTwoShortTripsOutOfALongOne() {
    var (game, _) = NewSea(5);
    TradeNetwork.Of(game, 1).Routes.Count.ShouldBe(1);
    game.Grid.ModifyTile(P(6, 4), (ref Tile t) => (t.Owner, t.Building) = (1, (int)WaterTileBuilding.Port));
    var routes = TradeNetwork.Of(game, 1).Routes;
    routes.Select(route => route.Tiles.Count).ShouldBe([4, 4]);
  }
}
