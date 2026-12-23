namespace OpenPolytopia;

using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Monuments, lighthouses and starfish.</summary>
public class AchievementsTest {
  private static MonumentTask TaskOf(Game game, Wonder wonder, int player = 1) =>
    Monuments.TasksOf(game, player).Single(t => t.Wonder == wonder);

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestMonumentsAreEarnedAndBuiltOnce() {
    var game = NewStartedGame();
    var site = P(0, 0);
    game.Build(1, site, BuildingType.EmperorsTomb).Result.ShouldBe(GameActionResult.TechLocked);
    game[1]!.Stars = 100;
    game[1]!.TechTree.Research("riding");
    game.EndTurn(1);
    TaskOf(game, Wonder.EmperorsTomb).ShouldBe(new MonumentTask(Wonder.EmperorsTomb, 100, 100, TechIds.TRADE, false, false));

    game[1]!.TechTree.Research(TechIds.TRADE);
    game.EndTurn(2);
    // Once earned it stays available, even when the stars are gone.
    game[1]!.Stars = 0;
    TaskOf(game, Wonder.EmperorsTomb).Ready.ShouldBeTrue();
    var (score, city) = (game[1]!.Score.ScoreValue, game.CityIdsOf(1).First());
    game.Grid.ModifyTile(P(1, 0), (ref Tile t) => t.Modifier = (int)FieldTileModifier.Fruit);
    game.Build(1, P(1, 0), BuildingType.EmperorsTomb).Result.ShouldBe(GameActionResult.WrongTile);
    game.Build(1, P(4, 4), BuildingType.EmperorsTomb).Result.ShouldBe(GameActionResult.TileNotOwned);
    game.Build(1, site, BuildingType.EmperorsTomb).Result.ShouldBe(GameActionResult.Ok);
    (game.Grid[site].Wonder, game.Cities[city].Level, game.Cities[city].Population).ShouldBe((Wonder.EmperorsTomb, 2, 1));
    game[1]!.Score.ScoreValue.ShouldBe(score + 400 + 50);
    TaskOf(game, Wonder.EmperorsTomb).Built.ShouldBeTrue();
    game.Build(1, P(2, 0), BuildingType.EmperorsTomb).Result.ShouldBe(GameActionResult.BuildingAlreadyInCity);
    game.Build(1, site, BuildingType.Windmill).Result.ShouldBe(GameActionResult.TileOccupied);
  }

  [Fact]
  public void TestPeaceHasToLastToDeserveAnAltar() {
    var game = NewStartedGame();
    game[1]!.TechTree.Research(TechIds.MEDITATION);
    for (var round = 0; round < 3; round++) NextRound(game);
    TaskOf(game, Wonder.AltarOfPeace).Progress.ShouldBe(3u);

    game.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Giant);
    game.Attack(1, P(3, 4), P(4, 4)).Result.ShouldBe(GameActionResult.Ok);
    TaskOf(game, Wonder.AltarOfPeace).Progress.ShouldBe(0u);
    NextRound(game);
    TaskOf(game, Wonder.AltarOfPeace).Progress.ShouldBe(0u);
    game.Troops.DeleteTroop(P(3, 4));
    for (var round = 0; round < 5; round++) NextRound(game);
    TaskOf(game, Wonder.AltarOfPeace).Ready.ShouldBeTrue();
  }

  [Fact]
  public void TestKillsCitiesAndKnowledgeEarnMonuments() {
    var game = NewStartedGame();
    for (var kill = 1u; kill <= 10; kill++) {
      TaskOf(game, Wonder.GateOfPower).Ready.ShouldBeFalse();
      game.Troops.SpawnTroop(P(3, 4), 1, 0, TroopType.Archer);
      game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Warrior);
      game.Troops.ModifyTroop(P(5, 4), (ref TroopData t) => t.Hp = 1);
      game.Attack(1, P(3, 4), P(5, 4)).DefenderKilled.ShouldBeTrue();
      game.Troops.DeleteTroop(P(3, 4));
      TaskOf(game, Wonder.GateOfPower).Progress.ShouldBe(kill);
    }
    TaskOf(game, Wonder.GateOfPower).Ready.ShouldBeTrue();

    game.Cities.ModifyCity(game.CityIdsOf(1).First(), (ref CityData c) => c.Level = 5);
    foreach (var id in game[1]!.TechTree.Definition[BranchType.Climbing]) game[1]!.TechTree.Research(id);
    game.EndTurn(1);
    TaskOf(game, Wonder.ParkOfFortune).Ready.ShouldBeTrue();
    var wisdom = TaskOf(game, Wonder.TowerOfWisdom);
    (wisdom.Progress, wisdom.Goal, wisdom.Ready).ShouldBe((6u, 25u, false));
    TaskOf(game, Wonder.GrandBazaar).ShouldBe(new MonumentTask(Wonder.GrandBazaar, 0, 5, null, false, false));
  }

  [Fact]
  public void TestLighthousesWaitInTheCorners() {
    var game = NewStartedGame(explored: false);
    var capital = game.CityIdsOf(1).First();
    game[1]!.ExploredTiles.ShouldNotContain(0u);
    game.Troops.DeleteTroop(P(1, 1));
    game.Troops.SpawnTroop(P(2, 2), 1, 0, TroopType.Warrior);
    var population = game.Cities[capital].Population;
    game.MoveTroop(1, P(2, 2), P(1, 1)).ShouldBe(GameActionResult.Ok);
    game[1]!.ExploredTiles.ShouldContain(0u);
    (game[1]!.Lighthouses, game.Cities[capital].Population).ShouldBe((1u, population + 1));
    TaskOf(game, Wonder.EyeOfGod).Progress.ShouldBe(1u);

    // With the whole map in sight from the start there is nothing to look for.
    var clear = NewStartedGame(settings: new GameSettings { FogEnabled = false });
    clear[1]!.Lighthouses.ShouldBe(0u);
    Monuments.TasksOf(clear, 1).ShouldNotContain(t => t.Wonder == Wonder.EyeOfGod);
  }

  [Fact]
  public void TestTeamMatesShareTheirLighthouses() {
    var pieces = BuildPieces(3);
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Imperius, 1, 1), new Player(TribeType.Bardur, 2, 1), new Player(TribeType.Oumaji, 3, 2)]);
    game.Start();
    int People(int player) => game.Cities[game.CityIdsOf(player).First()].Population;
    game.Troops.DeleteTroop(P(1, 1));
    game.Troops.SpawnTroop(P(2, 2), 1, 0, TroopType.Warrior);
    game.MoveTroop(1, P(2, 2), P(1, 1)).ShouldBe(GameActionResult.Ok);
    game.Players.Select(p => p.Lighthouses).ShouldBe([1u, 1u, 0u]);
    game.Players.Select(p => People(p.Id)).ShouldBe([1, 1, 0]);

    // Matches from before left the team mate out: opening them again makes up for it, once.
    game.Cities.ModifyCity(game.CityIdsOf(2).First(), (ref CityData c) => c.Population = 0);
    var json = JsonSerializer.Serialize(game.ToSnapshot());
    var second = json.IndexOf("\"Id\":2", StringComparison.Ordinal);
    json = json[..second] + new Regex("\"Lighthouses\":1").Replace(json[second..], "\"Lighthouses\":0", 1);
    for (var time = 0; time < 2; time++) {
      var snapshot = time == 0 ? JsonSerializer.Deserialize<GameSnapshot>(json)! : game.ToSnapshot();
      var troops = new TroopManager(snapshot.GridSize);
      troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
      game = Game.Restore(snapshot, troops, pieces.Tribes, pieces.Buildings, pieces.TechTree);
      (game[2]!.Lighthouses, People(2), People(1)).ShouldBe((1u, 1, 1));
    }
  }

  [Fact]
  public void TestStarfishAreForSailorsWhoCanNavigate() {
    var game = NewStartedGame();
    var (reef, open) = (P(3, 4), P(4, 4));
    foreach (var water in new[] { reef, open }) game.Grid.ModifyTile(water, (ref Tile t) => t.Kind = TileKind.Water);
    game.Grid.ModifyTile(open, (ref Tile t) => t.Modifier = (int)WaterTileModifier.Star);
    game.Troops.SpawnTroop(reef, 1, 0, TroopType.Scout);
    game.PerformTileAction(1, reef, TileActionKind.HarvestStarfish).ShouldBe(GameActionResult.WrongTile);
    game.MoveTroop(1, reef, open).ShouldBe(GameActionResult.Ok);
    game.PerformTileAction(1, open, TileActionKind.HarvestStarfish).ShouldBe(GameActionResult.TechLocked);
    game[1]!.TechTree.Research(TechIds.NAVIGATION);
    game.PerformTileAction(1, open, TileActionKind.HarvestStarfish).ShouldBe(GameActionResult.TroopAlreadyActed);

    NextRound(game);
    var stars = game[1]!.Stars;
    game.PerformTileAction(1, open, TileActionKind.HarvestStarfish).ShouldBe(GameActionResult.Ok);
    (game[1]!.Stars, game.Grid[open].Modifier, game.Troops[open].Moved).ShouldBe((stars + 8, 0, true));
  }
}
