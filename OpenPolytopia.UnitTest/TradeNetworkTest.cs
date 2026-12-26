namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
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

  /// <summary>Whether goods get to a city; whoever draws the ways has to agree with whoever counts the people.</summary>
  private static bool Trades(Game game, uint city) {
    var cities = TradeNetwork.CitiesOf(game, 1);
    cities.ShouldBe(TradeNetwork.Of(game, 1).Cities, ignoreOrder: true);
    return cities.Contains(city);
  }

  [Theory]
  [InlineData(0, true)]
  [InlineData(1, true)]
  [InlineData(5, true)]
  [InlineData(6, false)]
  public void TestPortsReachFiveTilesOverTheWater(int water, bool isConnected) {
    var (game, far) = NewSea(water);
    Trades(game, far).ShouldBe(isConnected);
    var routes = TradeNetwork.Of(game, 1).Routes;
    // Harbors that touch don't need a line to say so.
    routes.Count.ShouldBe(isConnected && water > 0 ? 1 : 0);
    if (routes.Count == 0) return;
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

  /// <summary>However many harbors there are around a bay, there are only as many lines on the map as it takes to get everywhere.</summary>
  [Fact]
  public void TestNobodyDrawsACobweb() {
    var (game, far) = NewSea(4);
    // Two more next to the first ones: goods get there along the pier.
    foreach (var (at, owner) in new[] { (_port + P(0, 1), 1), (P(8, 5), 1) })
      game.Grid.ModifyTile(at, (ref Tile t) => (t.Kind, t.Owner, t.Building) = (TileKind.Water, owner, (int)WaterTileBuilding.Port));
    Trades(game, far).ShouldBeTrue();
    TradeNetwork.Of(game, 1).Routes.ShouldHaveSingleItem().Tiles.Count.ShouldBe(6);

    // A third harbor out at sea is reached from the one that is closest, and not from everywhere.
    game.Grid.ModifyTile(P(6, 8), (ref Tile t) => (t.Owner, t.Building) = (1, (int)WaterTileBuilding.Port));
    var routes = TradeNetwork.Of(game, 1).Routes;
    routes.Count.ShouldBe(2);
    routes.Sum(route => route.Tiles.Count).ShouldBeLessThanOrEqualTo(10);
    // The map may leave lines out, but the rules know about every city.
    TradeNetwork.Of(game, 1).Cities.ShouldBe(TradeNetwork.CitiesOf(game, 1));
  }

  /// <summary>The rules ask after every step of everybody, and there may be hundreds of harbors: they only want to know which cities.</summary>
  [Fact]
  public void TestTheRulesDoNotDrawTheWays() {
    var (game, far) = NewSea(3);
    for (var y = 1; y < SIZE - 1; y += 2) {
      for (var x = 9; x < SIZE; x += 2) game.Grid.ModifyTile(P(x, y), (ref Tile t) => (t.Owner, t.Building) = (1, (int)WaterTileBuilding.Port));
    }
    Trades(game, far).ShouldBeTrue();
    // Thirty harbors hang together with a line less than there are of them, and three of them lie around the same city.
    TradeNetwork.Of(game, 1).Routes.Count.ShouldBe(Enumerable.Range(0, SIZE * SIZE).Count(i => Construction.IsPort(game.Grid[(uint)i])) - 1 - 2);

    static long MemoryFor(Action work) {
      work();
      var before = GC.GetAllocatedBytesForCurrentThread();
      work();
      return GC.GetAllocatedBytesForCurrentThread() - before;
    }
    MemoryFor(() => TradeNetwork.CitiesOf(game, 1)).ShouldBeLessThan(MemoryFor(() => TradeNetwork.Of(game, 1)) * 2 / 3);
  }

  /// <summary>Of all the roads there are, the ones that lead home are paved: the shortest from every city, and the harbors on the way.</summary>
  [Fact]
  public void TestTheShortestWayHomeIsPaved() {
    var (game, far) = NewSea(water: 2);
    var island = game.Grid.IndexToGridPosition(game.Cities.GetIndex(far));
    void Road(Vector2I at) => game.Grid.ModifyTile(at, (ref Tile t) => (t.Kind, t.Modifier, t.Building, t.Roads) = (TileKind.Field, 0, 0, true));
    // A city to the north, with a straight road to the capital and a long one, and a road that leads nowhere.
    var north = _capital + P(0, -3);
    var id = game.Cities.RegisterCity(north);
    game.Grid.ModifyTile(north, (ref Tile t) => (t.Kind, t.Modifier, t.Owner, t.City) = (TileKind.Village, (int)VillageTileModifier.City, 1, (int)id));
    game.Cities.ModifyCity(id, (ref CityData c) => (c.Owner, c.Level) = (1, 1));
    foreach (var at in (Vector2I[])[_capital + P(0, -1), _capital + P(0, -2), _capital + P(-1, -1), _capital + P(-2, -2), _capital + P(-1, -3), _capital + P(-1, 1), _capital + P(-2, 2)]) Road(at);
    ExploreAll(game);

    var trade = TradeNetwork.Of(game, 1);
    trade.Cities.ShouldBe([(uint)game.Grid[_capital].City, far, id], ignoreOrder: true);
    var way = new[] { _capital, _capital + P(0, -1), _capital + P(0, -2), north };
    foreach (var (from, to) in way.Zip(way.Skip(1))) {
      trade.Highways.ShouldContain((from, to));
      trade.Highways.ShouldContain((to, from), "Goods go both ways");
    }
    trade.Highways.ShouldContain((_port, _capital));
    trade.Highways.ShouldContain((island, island - P(1, 0)));
    // Three steps on the road, and one to each harbor.
    trade.Highways.Count.ShouldBe(5 * 2);

    // Without the straight one, the long one has to do.
    game.Grid.ModifyTile(_capital + P(0, -1), (ref Tile t) => t.Roads = false);
    game.Grid.ModifyTile(_capital + P(0, -2), (ref Tile t) => t.Roads = false);
    trade = TradeNetwork.Of(game, 1);
    trade.Highways.ShouldContain((_capital, _capital + P(-1, -1)));
    trade.Highways.ShouldNotContain((_capital, _capital + P(0, -1)));
    trade.Highways.ShouldNotContain((_capital, _capital + P(-1, 1)), "It leads nowhere");
  }

  /// <summary>Whole matches: after every step, a city is connected exactly when there is a way to its capital.</summary>
  [Theory]
  [InlineData(MapType.WaterWorld, 0, 6)]
  [InlineData(MapType.WaterWorld, 2, 5)]
  [InlineData(MapType.Archipelago, 0, 3)]
  [InlineData(MapType.Continents, 0, 7)]
  public async Task TestCitiesAreConnectedExactlyWhenThereIsAWay(MapType map, byte teams, int seed) {
    TribeType[] tribes = [TribeType.Kickoo, TribeType.Cymanti, TribeType.Polaris, TribeType.Imperius, TribeType.Aquarion, TribeType.Bardur];
    var lobby = new LobbyData { Id = 1, MaxPlayers = (uint)tribes.Length, WorldSize = 16, Teams = teams, MapType = (uint)map };
    foreach (var (tribe, index) in tribes.Select((tribe, index) => (tribe, index))) {
      lobby.Players.Add(new LobbyPlayerData {
        PlayerId = (uint)index + 1, Name = $"Bot {index}", Tribe = (uint)tribe, Ready = true, IsBot = true, BotDifficulty = 4, TeamId = teams == 0 ? (byte)0 : (byte)((index % teams) + 1)
      });
    }
    var session = await new GameManager().CreateGameAsync(lobby, GameData.LoadEmbedded(), seed);
    var game = session.Game;
    game.Random = new Random(seed);
    var traders = new HashSet<uint>();
    while (!game.Over && game.Turn <= 30) {
      var (player, context) = (game.CurrentPlayer, new BotTurnContext((int)game.Turn));
      while (!game.Over && game.CurrentPlayer == player) {
        BotBrain.ExecuteNextStep(session, player, context);
        foreach (var owner in game.Players.Where(owner => owner.Alive)) {
          var reached = TradeNetwork.Of(game, owner.Id).Cities;
          foreach (var city in game.CityIdsOf(owner.Id).Where(id => !game.Cities[id].Capital)) {
            if (reached.Contains(city)) traders.Add(city);
            game.Cities[city].Connected.ShouldBe(reached.Contains(city), $"city {city} of player {owner.Id} on turn {game.Turn}");
          }
        }
      }
    }
    traders.Count.ShouldBeGreaterThan(5, "hardly anybody has traded: this match proves nothing");
  }
}
