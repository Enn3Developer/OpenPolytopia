namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Who works for whom: what a building needs before it can be put up, and what nobody builds while somebody is watching.</summary>
public class WorkshopsTest {
  // The capital of the first player is on (1, 1), and everything up to (2, 2) belongs to it.
  private static readonly Vector2I _here = P(2, 1), _next = P(2, 2), _behind = P(3, 2);

  private static void Put(Game game, Vector2I at, TileKind kind, BuildingType? type = null, int? owner = null) => game.Grid.ModifyTile(at, (ref Tile t) => {
    (t.Kind, t.Modifier) = (kind, 0);
    if (owner is { } somebody) (t.Owner, t.City) = (somebody, (int)game.CityIdsOf(somebody).First());
    if (type is { } building) Construction.Place(ref t, building, game.Buildings[building]!);
  });

  private static Game Learned(TribeType tribe = TribeType.Kickoo) {
    var game = NewDuel(tribe);
    LearnEverything(game, 1);
    LearnEverything(game, 2);
    return game;
  }

  [Theory]
  [InlineData(BuildingType.Sawmill, BuildingType.LumberHut, TileKind.Forest)]
  [InlineData(BuildingType.Windmill, BuildingType.Farm, TileKind.Field)]
  [InlineData(BuildingType.Forge, BuildingType.Mine, TileKind.Mountain)]
  [InlineData(BuildingType.Market, BuildingType.Windmill, TileKind.Field)]
  public void TestAWorkshopNeedsSomethingToDo(BuildingType workshop, BuildingType feeder, TileKind land) {
    var game = Learned();
    Construction.Check(game, 1, _here, workshop).ShouldBe(GameActionResult.MissingResource, "There is nothing around it");
    // The wrong kind of work is none.
    Put(game, _next, TileKind.Field, BuildingType.Temple);
    Construction.Check(game, 1, _here, workshop).ShouldBe(GameActionResult.MissingResource);

    Put(game, _next, land, feeder);
    // A mill that stands still has nothing to sell either.
    if (workshop == BuildingType.Market) {
      Construction.Check(game, 1, _here, workshop).ShouldBe(GameActionResult.MissingResource);
      Put(game, P(1, 2), TileKind.Field, BuildingType.Farm);
    }
    game.Build(1, _here, workshop).Result.ShouldBe(GameActionResult.Ok);

    // Whatever it lived on can go again: the workshop stays, and does nothing.
    game.PerformTileAction(1, _next, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    (Construction.TypeAt(game, _here), Construction.LevelOf(game, _here), Construction.StarsAt(game, _here)).ShouldBe((workshop, 0, 0));
  }

  [Fact]
  public void TestNobodySawsTheWoodOfAnEnemy() {
    var game = Learned();
    Put(game, _behind, TileKind.Forest, BuildingType.LumberHut, owner: 2);
    Construction.Check(game, 1, _next, BuildingType.Sawmill).ShouldBe(GameActionResult.MissingResource);

    Put(game, _here, TileKind.Forest, BuildingType.LumberHut);
    var people = PeopleOf(game);
    game.Build(1, _next, BuildingType.Sawmill).Result.ShouldBe(GameActionResult.Ok);
    (Construction.LevelOf(game, _next), PeopleOf(game)).ShouldBe((1, people + 1));

    // One more behind the border doesn't change anything over here.
    game.EndTurn(1);
    game[2]!.Stars = 50;
    Put(game, P(3, 1), TileKind.Forest, owner: 2);
    people = PeopleOf(game);
    game.Build(2, P(3, 1), BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
    (Construction.LevelOf(game, _next), PeopleOf(game)).ShouldBe((1, people));
    game.PerformTileAction(2, P(3, 1), TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.Ok);
    PeopleOf(game).ShouldBe(people);
  }

  [Fact]
  public void TestTeamMatesShareTheWork() {
    var pieces = BuildPieces();
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Kickoo, 1, 1), new Player(TribeType.Hoodrick, 2, 1)]);
    game.Start();
    ExploreAll(game);
    LearnEverything(game, 1);
    game[1]!.Stars = 50;
    Put(game, _behind, TileKind.Forest, BuildingType.LumberHut, owner: 2);
    game.Build(1, _next, BuildingType.Sawmill).Result.ShouldBe(GameActionResult.Ok);
    Construction.LevelOf(game, _next).ShouldBe(1);
  }

  /// <summary>A city next door changes hands with its huts, and the sawmill on this side of the border gets some more to do.</summary>
  [Fact]
  public void TestWhoeverTakesTheLandTakesTheWork() {
    var game = Learned();
    var town = P(4, 2);
    var id = game.Cities.RegisterCity(town);
    game.Cities.ModifyCity(id, (ref CityData city) => (city.Owner, city.Level) = (2, 1));
    game.Grid.ModifyTile(town, (ref Tile t) => (t.Kind, t.Modifier, t.Owner, t.City) = (TileKind.Village, (int)VillageTileModifier.City, 2, (int)id));
    foreach (var at in new[] { P(3, 1), P(3, 2), P(3, 3) })
      game.Grid.ModifyTile(at, (ref Tile t) => (t.Kind, t.Building, t.Owner, t.City) = (TileKind.Forest, (int)ForestTileBuilding.LumberHut, 2, (int)id));
    Put(game, _here, TileKind.Forest, BuildingType.LumberHut);
    game.Build(1, _next, BuildingType.Sawmill).Result.ShouldBe(GameActionResult.Ok);
    var people = PeopleOf(game);

    game.Troops.SpawnTroop(town, 1, 0, TroopType.Warrior);
    game.Capture(1, town).Result.ShouldBe(GameActionResult.Ok);
    (Construction.LevelOf(game, _next), PeopleOf(game)).ShouldBe((4, people + 3));

    // And back again.
    game.EndTurn(1);
    game.Troops.DeleteTroop(town);
    game.Troops.SpawnTroop(town, 2, 0, TroopType.Warrior);
    people = PeopleOf(game);
    game.Capture(2, town).Result.ShouldBe(GameActionResult.Ok);
    (Construction.LevelOf(game, _next), PeopleOf(game)).ShouldBe((1, people - 3));
  }

  [Fact]
  public void TestNobodyWorksBelowTheFeetOfAnEnemy() {
    var game = Learned();
    Put(game, _here, TileKind.Forest);
    Put(game, _next, TileKind.Field, BuildingType.Farm);
    game.Grid.ModifyTile(P(1, 2), (ref Tile t) => (t.Kind, t.Modifier) = (TileKind.Field, (int)FieldTileModifier.Fruit));
    foreach (var at in new[] { _here, _next, P(1, 2) }) game.Troops.SpawnTroop(at, 2, 0, TroopType.Warrior);

    game.Build(1, _here, BuildingType.LumberHut).Result.ShouldBe(GameActionResult.TileOccupied);
    game.Build(1, _here, BuildingType.Road).Result.ShouldBe(GameActionResult.TileOccupied);
    game.Build(1, P(1, 2), BuildingType.Fruit).Result.ShouldBe(GameActionResult.TileOccupied);
    game.PerformTileAction(1, _here, TileActionKind.ClearForest).ShouldBe(GameActionResult.TileOccupied);
    game.PerformTileAction(1, _next, TileActionKind.DestroyBuilding).ShouldBe(GameActionResult.TileOccupied);

    // One's own people move over.
    foreach (var at in new[] { _here, P(1, 2) }) {
      game.Troops.DeleteTroop(at);
      game.Troops.SpawnTroop(at, 1, 0, TroopType.Warrior);
    }
    game.Build(1, _here, BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
    game.Build(1, P(1, 2), BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
  }

  /// <summary>Otherwise everybody would look for spies with a pile of bricks.</summary>
  [Fact]
  public void TestWhoeverHidesIsNotGivenAwayByTheBuilders() {
    var game = Learned();
    var spot = P(0, 2);
    Put(game, spot, TileKind.Forest);
    foreach (var (index, _) in game.Troops.Troops().ToList()) game.Troops.DeleteTroop(game.Grid.IndexToGridPosition(index));
    game.Troops.SpawnTroop(spot, 2, 0, TroopType.Cloak);
    game.IsTroopHiddenFrom(1, spot).ShouldBeTrue();
    game.Build(1, spot, BuildingType.LumberHut).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestMonumentsStandRightNextToTheRoad() {
    var game = Learned();
    game.Cities.ModifyCity(game.CityIdsOf(1).First(), (ref CityData city) => city.Level = 5);
    game.Build(1, _here, BuildingType.Road).Result.ShouldBe(GameActionResult.Ok);
    // There is nothing between a bridge and the water that one could build on.
    Put(game, _next, TileKind.Water);
    game.Grid.ModifyTile(_next, (ref Tile t) => t.Roads = true);
    game.Build(1, _next, BuildingType.ParkOfFortune).Result.ShouldBe(GameActionResult.TileOccupied);
    game.Build(1, _here, BuildingType.ParkOfFortune).Result.ShouldBe(GameActionResult.Ok);
    (game.Grid[_here].Wonder, game.Grid[_here].Roads).ShouldBe((Wonder.ParkOfFortune, true));
  }

  [Fact]
  public void TestPeaceOnlyCountsForWhoHasMeditated() {
    var game = NewDuel(TribeType.Kickoo);
    void Rounds(int count) {
      for (var i = 0; i < count; i++) {
        game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
        game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
      }
    }
    MonumentTask Altar() => Monuments.TasksOf(game, 1).Single(task => task.Wonder == Wonder.AltarOfPeace);
    Rounds(7);
    Altar().Progress.ShouldBe(0u, "Nobody knows yet what it is good for");

    game[1]!.Stars = 100;
    foreach (var tech in new[] { TechIds.CLIMBING, TechIds.MEDITATION }) game.ResearchTech(1, tech).ShouldBe(GameActionResult.Ok);
    Rounds(4);
    (Altar().Progress, Altar().Ready).ShouldBe((4u, false));
    Rounds(1);
    Altar().Ready.ShouldBeTrue();
  }
}
