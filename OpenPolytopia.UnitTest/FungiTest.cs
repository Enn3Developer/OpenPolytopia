namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Everything that Cymanti grow, and what it does to the others.</summary>
public class FungiTest {
  private static readonly Vector2I _field = P(2, 2);

  private static Game NewMatch(TribeType second = TribeType.Imperius) {
    var pieces = BuildPieces();
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Cymanti, 1), new Player(second, 2)]);
    game.Start();
    ExploreAll(game);
    game[1]!.Stars = 100;
    return game;
  }

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  /// <summary>People of the capital, the ones that made it grow included.</summary>
  private static int People(Game game) {
    var city = game.Cities[game.CityIdsOf(1).First()];
    return city.Population + Enumerable.Range(2, city.Level - 1).Sum();
  }

  private static void Plant(Game game, Vector2I position) {
    game.Grid.ModifyTile(position, (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
    game.Build(1, position, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestCymantiStartWithFungi() => NewMatch()[1]!.TechTree.ResearchedIds().ShouldBe(["fungi"]);

  [Fact]
  public void TestFungiGrowForTwoTurns() {
    var game = NewMatch();
    var people = People(game);
    Plant(game, _field);
    foreach (var level in new[] { 1, 2, 3, 3 }) {
      (People(game), Construction.LevelOf(game, _field)).ShouldBe((people + level, level));
      NextRound(game);
    }
    // Whoever tears them down loses all three.
    game[1]!.TechTree.Research("doomux");
    game.Cities.ModifyCity(game.CityIdsOf(1).First(), (ref CityData c) => c.Population = 4);
    game.PerformTileAction(1, _field, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    game.Cities[game.CityIdsOf(1).First()].Population.ShouldBe(1);
    // The spores are still in the ground.
    Construction.Check(game, 1, _field, BuildingType.Fungi).ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestSporesTurnForestsIntoFungi() {
    var game = NewMatch();
    game.Grid.ModifyTile(_field, (ref Tile t) => t.Kind = TileKind.Forest);
    Construction.Check(game, 1, _field, BuildingType.Fungi).ShouldBe(GameActionResult.WrongTile);
    game.SetOverlay(_field, TileOverlay.Spores);
    game.Build(1, _field, BuildingType.Fungi).Result.ShouldBe(GameActionResult.Ok);
    (game.Grid[_field].Kind, game.GetOverlay(_field)).ShouldBe((TileKind.Field, TileOverlay.None));
    Construction.TypeAt(game, _field).ShouldBe(BuildingType.Fungi);
  }

  [Fact]
  public void TestFungiPoisonWhoWalksButNotWhoFlies() {
    var game = NewMatch(TribeType.Elyrion);
    Plant(game, _field);
    game.Troops.SpawnTroop(P(3, 3), 2, 0, TroopType.Warrior);
    game.EndTurn(1);
    game.MoveTroop(2, P(3, 3), _field).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(_field).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();

    var sky = NewMatch(TribeType.Elyrion);
    Plant(sky, _field);
    sky.Troops.SpawnTroop(P(3, 3), 2, 0, TroopType.BabyDragon);
    sky.EndTurn(1);
    sky.MoveTroop(2, P(3, 3), _field).ShouldBe(GameActionResult.Ok);
    sky.GetTroopStatus(_field).HasFlag(TroopStatusFlags.Poisoned).ShouldBeFalse();
  }

  [Fact]
  public void TestAKitonPoisonsWhoeverAttacksIt() {
    var game = NewMatch();
    game.Troops.SpawnTroop(P(4, 4), 1, 0, TroopType.Kiton);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Swordsman);
    game.EndTurn(1);
    Combat.Forecast(game, P(5, 4), P(4, 4)).PoisonsBack.ShouldBeTrue();
    game.Attack(2, P(5, 4), P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(P(5, 4)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();
  }

  [Fact]
  public void TestMyceliumHealsItsFriends() {
    var game = NewMatch();
    game.Build(1, _field, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research("roads");
    game.Build(1, _field, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.Ok);
    Construction.TypeAt(game, _field).ShouldBe(BuildingType.Mycelium);
    // One for each city is enough.
    Construction.Check(game, 1, P(2, 1), BuildingType.Mycelium).ShouldBe(GameActionResult.BuildingAlreadyInCity);

    game.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(3, 2), 1, 0, TroopType.Archer);
    game.Troops.SpawnTroop(P(5, 5), 1, 0, TroopType.Warrior);
    foreach (var hurt in new[] { P(3, 3), P(3, 2), P(5, 5) }) {
      game.Troops.ModifyTroop(hurt, (ref TroopData t) => (t.Hp, t.Moved) = (3, true));
    }
    game.SetTroopStatus(P(3, 2), TroopStatusFlags.Poisoned);
    game.EndTurn(1);
    (game.Troops[P(3, 3)].Hp, game.Troops[P(3, 2)].Hp, game.Troops[P(5, 5)].Hp).ShouldBe((7u, 3u, 3u));
    game.GetTroopStatus(P(3, 2)).ShouldBe(TroopStatusFlags.None);
  }

  [Fact]
  public void TestRootsConnectCities() {
    var game = NewMatch();
    game[1]!.TechTree.Research("roads");
    var far = P(5, 2);
    var city = game.Cities.RegisterCity(far);
    game.Grid.ModifyTile(far, (ref Tile t) => (t.Kind, t.Modifier, t.Owner) = (TileKind.Village, (int)VillageTileModifier.City, 1));
    game.Cities.ModifyCity(city, (ref CityData c) => (c.Owner, c.Level) = (1, 1));
    game.Build(1, _field, BuildingType.Mycelium).Result.ShouldBe(GameActionResult.Ok);
    game.Cities[city].Connected.ShouldBeTrue();
    var routes = TradeNetwork.Of(game, 1).Routes;
    routes.ShouldAllBe(route => route.Way == TradeWay.Roots);
    routes.Select(route => route.Tiles.Count).Order().ShouldBe([2, 4]);
    // Nobody digs through a mountain, nor below the sea.
    foreach (var y in Enumerable.Range(0, (int)GameTestFixture.SIZE)) game.Grid.ModifyTile(P(4, y), (ref Tile t) => t.Kind = TileKind.Mountain);
    game.EndTurn(1);
    game.Cities[city].Connected.ShouldBeFalse();
  }

  [Fact]
  public void TestAClathrusLivesOnTheAlgaeAroundIt() {
    var game = NewMatch();
    foreach (var tech in new[] { "fishing", "trade" }) game[1]!.TechTree.Research(tech);
    foreach (var water in new[] { P(2, 0), P(2, 1), _field }) game.Grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    game.Build(1, P(2, 1), BuildingType.Clathrus).Result.ShouldBe(GameActionResult.Ok);
    Economy.Breakdown(game, 1).Markets.ShouldBe(0);
    game.Build(1, P(2, 0), BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, _field, BuildingType.Algae).Result.ShouldBe(GameActionResult.Ok);
    (Construction.StarsAt(game, P(2, 1)), Economy.Breakdown(game, 1).Markets).ShouldBe((2, 2));
    // Cymanti have it instead of the market, and roots instead of roads.
    foreach (var type in new[] { BuildingType.Market, BuildingType.Road, BuildingType.Bridge })
      game.Buildings[type]!.IsFor(TribeType.Cymanti).ShouldBeFalse();
  }
}
