namespace OpenPolytopia;

using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>What Aquarion build in the water, and what the sea gives them.</summary>
public class AquacultureTest {
  private static readonly Vector2I _deep = P(2, 1), _shallow = P(1, 2);

  /// <summary>A capital of Aquarion in the corner of the map, with the ocean on one side and shallow water on another.</summary>
  private static Game NewMatch(bool knowsAquaculture = true, TribeType second = TribeType.Imperius) {
    var game = NewDuel(TribeType.Aquarion, second);
    Flood(game, _deep, TileKind.Ocean);
    Flood(game, _shallow, TileKind.Water);
    if (knowsAquaculture) Learn(game);
    return game;
  }

  private static void Flood(Game game, Vector2I position, TileKind kind) {
    game.Grid.ModifyTile(position, (ref Tile t) => (t.Kind, t.Modifier) = (kind, 0));
    game.Board.SetOverlay(position, TileOverlay.None);
  }

  private static void Learn(Game game) {
    game[1]!.TechTree.Research(TechIds.FISHING).ShouldBeTrue();
    game[1]!.TechTree.Research("aquaculture").ShouldBeTrue();
  }

  private static void GrowKelp(Game game, Vector2I position) =>
    game.Grid.ModifyTile(position, (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Ocean, (int)OceanTileModifier.Kelp));

  /// <summary>People of the capital, the ones that made it grow included.</summary>
  private static int People(Game game) {
    var city = game.Cities[game.CityIdsOf(1).First()];
    return city.Population + Enumerable.Range(2, city.Level - 1).Sum();
  }

  [Fact]
  public void TestAquacultureTakesThePlaceOfRamming() {
    var game = NewMatch(knowsAquaculture: false);
    var tree = game[1]!.TechTree;
    tree.Find(TechIds.RAMMING).ShouldBeNull();
    GrowKelp(game, _deep);
    game.Build(1, _deep, BuildingType.AquaFarm).Result.ShouldBe(GameActionResult.TechLocked);
    game.Build(1, _shallow, BuildingType.Atoll).Result.ShouldBe(GameActionResult.TechLocked);
    Learn(game);
    game.Build(1, _deep, BuildingType.AquaFarm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, _shallow, BuildingType.Atoll).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestAnAquaFarmNeedsKelp() {
    var game = NewMatch();
    Construction.Check(game, 1, _deep, BuildingType.AquaFarm).ShouldBe(GameActionResult.MissingResource);
    Construction.Check(game, 1, _shallow, BuildingType.AquaFarm).ShouldBe(GameActionResult.WrongTile);
    // Fish have the same number in the water next to land, and starfish aren't food.
    game.Grid.ModifyTile(_deep, (ref Tile t) => t.Modifier = (int)OceanTileModifier.Star);
    Construction.Check(game, 1, _deep, BuildingType.AquaFarm).ShouldBe(GameActionResult.MissingResource);

    GrowKelp(game, _deep);
    var people = People(game);
    game.Build(1, _deep, BuildingType.AquaFarm).Result.ShouldBe(GameActionResult.Ok);
    (People(game), Construction.TypeAt(game, _deep), game[1]!.Stars).ShouldBe((people + 2, BuildingType.AquaFarm, 95));
    // It doesn't depend on who has the land.
    game.Grid.ModifyTile(_deep, (ref Tile t) => t.Owner = 2);
    Construction.TypeAt(game, _deep).ShouldBe(BuildingType.AquaFarm);
  }

  [Fact]
  public void TestWindmillsGrindKelpToo() {
    var game = NewMatch();
    var mill = P(2, 2);
    foreach (var tech in (string[])[TechIds.ORGANIZATION, TechIds.FARMING, TechIds.CONSTRUCTION])
      game[1]!.TechTree.Research(tech).ShouldBeTrue();
    game.Grid.ModifyTile(mill, (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Field, 0));
    GrowKelp(game, _deep);
    var people = People(game);
    game.Build(1, mill, BuildingType.Windmill).Result.ShouldBe(GameActionResult.MissingResource, "There is nothing to grind yet");
    game.Build(1, _deep, BuildingType.AquaFarm).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, mill, BuildingType.Windmill).Result.ShouldBe(GameActionResult.Ok);
    People(game).ShouldBe(people + 3);
    Construction.LevelOf(game, mill).ShouldBe(1);
  }

  [Fact]
  public void TestAnAtollTakesThePlaceOfTheKelp() {
    var game = NewMatch();
    GrowKelp(game, _deep);
    var people = People(game);
    game.Build(1, _deep, BuildingType.Atoll).Result.ShouldBe(GameActionResult.Ok);
    (People(game), Construction.TypeAt(game, _deep)).ShouldBe((people + 1, BuildingType.Atoll));
    Construction.HasKelp(game.Grid[_deep]).ShouldBeFalse();
    // A city can have as many as it likes, but not on land.
    game.Build(1, _shallow, BuildingType.Atoll).Result.ShouldBe(GameActionResult.Ok);
    Construction.TypeAt(game, _shallow).ShouldBe(BuildingType.Atoll);
    Construction.Check(game, 1, P(2, 2), BuildingType.Atoll).ShouldBe(GameActionResult.WrongTile);
  }

  [Fact]
  public void TestNobodyElseBuildsThem() {
    var (tribes, buildings) = (Field.Data.Tribes, Field.Data.Buildings);
    foreach (var tribe in Enum.GetValues<TribeType>()) {
      buildings[BuildingType.Atoll]!.IsFor(tribe).ShouldBe(tribe == TribeType.Aquarion);
      buildings[BuildingType.AquaFarm]!.IsFor(tribe).ShouldBe(tribe == TribeType.Aquarion);
    }
    // Who swims has no use for a port.
    buildings[BuildingType.Port]!.IsFor(TribeType.Aquarion).ShouldBeFalse();
    tribes[TribeType.Aquarion]!.TechOverrides!.ShouldContain(o => o.Replaces == TechIds.RAMMING && o.Id == "aquaculture");
  }

  /// <summary>Two cities of the same player on an ocean, <paramref name="distance"/> tiles from each other, and an atoll between them.</summary>
  private static (Game Game, uint Far) NewOcean(int distance, Vector2I atoll) {
    var field = new Field(16, TileKind.Ocean);
    field.City(P(2, 4), 1, isCapital: true, land: 0);
    field.City(P(2, 13), 2, isCapital: true, land: 0);
    var far = field.City(P(2 + distance, 4), 1, land: 0);
    var game = field.Start(TribeType.Aquarion, TribeType.Imperius);
    ExploreAll(game);
    game.Grid.ModifyTile(atoll, (ref Tile t) => (t.Owner, t.Building) = (1, (int)OceanTileBuilding.Reef));
    return (game, far);
  }

  [Theory]
  [InlineData(6, 5, true)]
  [InlineData(6, 4, false)]
  [InlineData(7, 5, false)]
  public void TestCurrentsReachThreeTiles(int distance, int atoll, bool isConnected) {
    var (game, far) = NewOcean(distance, P(atoll, 4));
    // Nobody needs to know how to sail: it's the water that moves.
    game[1]!.TechTree.Unlocks(TechIds.SAILING).ShouldBeFalse();
    var trade = TradeNetwork.Of(game, 1);
    trade.Cities.Contains(far).ShouldBe(isConnected);
    trade.Routes.ShouldAllBe(route => route.Way == TradeWay.Currents);
    trade.Routes.Count.ShouldBe(isConnected ? 2 : 1);
  }

  [Fact]
  public void TestCurrentsGoFromAtollToAtollAndThroughFloodedLand() {
    var (game, far) = NewOcean(9, P(5, 4));
    TradeNetwork.Of(game, 1).Cities.ShouldNotContain(far);
    game.Grid.ModifyTile(P(8, 4), (ref Tile t) => (t.Owner, t.Building) = (1, (int)OceanTileBuilding.Reef));
    TradeNetwork.Of(game, 1).Cities.ShouldContain(far);

    // A wall of dry land stops them, until somebody floods it.
    for (var y = 0; y < 16; y++) game.Grid.ModifyTile(P(7, y), (ref Tile t) => t.Kind = TileKind.Field);
    TradeNetwork.Of(game, 1).Cities.ShouldNotContain(far);
    game.Board.SetOverlay(P(7, 4), TileOverlay.Flooded);
    TradeNetwork.Of(game, 1).Cities.ShouldContain(far);

    // An atoll that somebody else has taken only works for them.
    game.Grid.ModifyTile(P(8, 4), (ref Tile t) => t.Owner = 2);
    TradeNetwork.Of(game, 1).Cities.ShouldNotContain(far);
  }

  private static async Task<(Grid Grid, CityManager Cities)> NewMapAsync(MapType map, int seed, params TribeType[] tribes) {
    var field = Field.OfMap(map, 18, seed, tribes);
    return (field.Grid, field.Cities);
  }

  [Theory]
  [InlineData(MapType.Dryland)]
  [InlineData(MapType.Lakes)]
  [InlineData(MapType.Continents)]
  [InlineData(MapType.Archipelago)]
  [InlineData(MapType.Pangea)]
  [InlineData(MapType.WaterWorld)]
  public async Task TestFishFollowAquarionEverywhere(MapType map) {
    for (var seed = 1; seed <= 6; seed++) {
      var (grid, cities) = await NewMapAsync(map, seed, TribeType.Bardur, TribeType.Aquarion, TribeType.Oumaji);
      var capital = cities.Cities.First(i => grid[i].GetCustomData<CityData>() is { Capital: true, Owner: 2 });
      var fish = 0;
      grid.IndexToGridPosition(capital, out var x, out var y);
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++) {
          var at = P((int)x + dx, (int)y + dy);
          if (at.X < 0 || at.Y < 0 || at.X >= grid.Size || at.Y >= grid.Size) continue;
          if (grid[at] is { Kind: TileKind.Water, Modifier: (int)WaterTileModifier.Fish }) fish++;
        }
      }
      fish.ShouldBeGreaterThanOrEqualTo(2, $"{map} {seed}");
    }
  }

  [Fact]
  public async Task TestKelpOnlyGrowsForAquarion() {
    var kelp = 0;
    for (var seed = 1; seed <= 8; seed++) {
      var (theirs, cities) = await NewMapAsync(MapType.Continents, seed, TribeType.Bardur, TribeType.Aquarion, TribeType.Oumaji);
      var (others, _) = await NewMapAsync(MapType.Continents, seed, TribeType.Bardur, TribeType.Kickoo, TribeType.Oumaji);
      for (var i = 0u; i < 18 * 18; i++) {
        Construction.HasKelp(others[i]).ShouldBeFalse();
        if (!Construction.HasKelp(theirs[i])) continue;
        kelp++;
        var at = theirs.IndexToGridPosition(i);
        cities.Cities.Min(city => MatchExtensions.Distance(theirs.IndexToGridPosition(city), at)).ShouldBeLessThanOrEqualTo(2);
      }
    }
    kelp.ShouldBeInRange(8 * 4, 8 * 25);
  }

  [Fact]
  public void TestAMatchFromBeforeAquacultureGoesOn() {
    var saved = JsonSerializer.Serialize(NewMatch().ToSnapshot());
    saved.ShouldContain("aquaculture");
    var snapshot = JsonSerializer.Deserialize<GameSnapshot>(saved.Replace("aquaculture", TechIds.RAMMING, StringComparison.Ordinal))!;
    var restored = Field.Reopen(snapshot);
    restored[1]!.TechTree.HasResearched("aquaculture").ShouldBeTrue();
  }
}
