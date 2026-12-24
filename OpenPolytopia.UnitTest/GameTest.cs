namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Shouldly;
using static GameTestFixture;

public class GameTest {
  private static void NextRound(Game game) {
    game.EndTurn(1);
    game.EndTurn(2);
  }

  [Fact]
  public void TestEverybodyStartsWithAWarriorAndTheStarsOfTheTribe() {
    var game = NewGame(2);
    var stars = game.Players.Select(player => player.Stars).ToArray();
    game.Start();

    foreach (var player in game.Players) {
      var cityId = game.CityIdsOf(player.Id).Single(id => game.Cities[id].Capital);
      var t = game.Troops[CapitalPos(game, player.Id)];
      (t.IsValid(), t.Type, t.Player, t.Moved, t.Attacked, game.Cities[cityId].Troops)
        .ShouldBe((true, TroopType.Warrior, (uint)player.Id, false, false, 1));
    }

    // Cities pay from the second turn on: what one has on the first is what the tribe has brought along.
    game.Players.Select(player => player.Stars).ShouldBe(stars);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Players.Select(player => player.Stars).ShouldBe(stars);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    var income = game.Cities[game.CityIdsOf(1).Single()].Stars;
    (game.Turn, game.Income(1), income).ShouldBe((2u, 2, 2));
    game.Players.Select(player => player.Stars).ShouldBe([stars[0] + income, stars[1]]);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Players.Select(player => player.Stars).ShouldBe([stars[0] + income, stars[1] + income]);
  }

  [Fact]
  public void TestTurnOrderAndHealing() {
    var g3 = NewStartedGame(3);
    (g3.EndTurn(2).Result, g3.CurrentPlayer, g3.Turn).ShouldBe((GameActionResult.NotYourTurn, 1, 1u));
    (g3.EndTurn(1).NextPlayer, g3.Turn).ShouldBe((2, 1u));
    (g3.EndTurn(2).NextPlayer, g3.Turn).ShouldBe((3, 1u));
    (g3.EndTurn(3).NextPlayer, g3.Turn).ShouldBe((1, 2u));

    var game = NewStartedGame(2);
    var (cap, neutral) = (CapitalPos(game, 1), P(4, 4));
    game.Troops.ModifyTroop(cap, (ref TroopData t) => t.Hp = 5);
    game.Troops.SpawnTroop(neutral, 1, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(neutral, (ref TroopData t) => t.Hp = 5);
    NextRound(game);
    (game.Troops[cap].Hp, game.Troops[neutral].Hp).ShouldBe((9u, 7u));

    NextRound(game);
    game.Troops[cap].Hp.ShouldBe(10u);

    game.Troops.ModifyTroop(cap, (ref TroopData t) => {
      t.Hp = 5;
      t.Moved = true;
    });
    NextRound(game);
    (game.Troops[cap].Hp, game.Troops[cap].Moved).ShouldBe((5u, false));
  }

  [Fact]
  public void TestResignEliminationAndWinConditions() {
    var g2 = NewStartedGame(2);
    var p1 = g2.Players[0];
    var capId = g2.CityIdsOf(p1.Id).Single();
    p1.Score.AddScore(ScoreType.ClaimedTile);
    g2.Resign(p1.Id);
    (p1.Score.ScoreValue, g2.Cities[capId].Troops)
      .ShouldBe((ScoreType.ClaimedTile.ToInt() - ScoreType.TroopSpawned(1, 2).ToInt(), 0));

    var g3 = NewStartedGame(3);
    var r1 = g3.Resign(1);
    (r1.Result, r1.GameOver, r1.NextPlayer, g3.CurrentPlayer, g3[1]!.Alive, g3.Over)
      .ShouldBe((GameActionResult.Ok, false, 2, 2, false, false));

    var r2 = g3.Resign(2);
    (r2.Result, r2.GameOver, r2.Winner, g3.Over, g3.Winner, g3[3]!.Alive)
      .ShouldBe((GameActionResult.Ok, true, 3, true, 3, true));

    var timed = NewStartedGame(2, new GameSettings { MaxTurns = 1 });
    timed[2]!.Score.AddScore(ScoreType.ClaimedTile);
    (timed.EndTurn(1).GameOver, timed.Turn).ShouldBe((false, 1u));
    var end = timed.EndTurn(2);
    (end.Result, end.GameOver, end.Winner, timed.Over, timed.Winner, timed.CurrentPlayer)
      .ShouldBe((GameActionResult.Ok, true, 2, true, 2, 2));
  }

  [Fact]
  public void TestIdleTroopsRecoverAtTheEndOfTheirTurn() {
    var game = NewStartedGame(2);
    var (home, away, busy, enemy) = (P(0, 0), P(4, 4), P(4, 6), P(7, 7));
    game.Troops.SpawnTroop(home, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(away, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(busy, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(enemy, 2, 0, TroopType.Warrior);
    foreach (var position in new[] { home, away, busy, enemy })
      game.Troops.ModifyTroop(position, (ref TroopData t) => t.Hp = 3);
    game.MoveTroop(1, busy, busy + P(-1, 0)).ShouldBe(GameActionResult.Ok);

    // Right away, not a turn later: more on friendly land, nothing for who has been busy or isn't playing.
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    (game.Troops[home].Hp, game.Troops[away].Hp, game.Troops[busy + P(-1, 0)].Hp, game.Troops[enemy].Hp)
      .ShouldBe((7u, 5u, 3u, 3u));
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    (game.Troops[home].Hp, game.Troops[enemy].Hp).ShouldBe((7u, 5u));
  }

  [Fact]
  public void TestRecoverOnRequestTakesTheTurn() {
    var game = NewStartedGame(2);
    var troop = P(4, 4);
    game.Troops.SpawnTroop(troop, 1, 0, TroopType.Warrior);
    game.PerformTileAction(1, troop, TileActionKind.Recover).ShouldBe(GameActionResult.NothingToDo);

    game.Troops.ModifyTroop(troop, (ref TroopData t) => t.Hp = 3);
    game.PerformTileAction(1, troop, TileActionKind.Recover).ShouldBe(GameActionResult.Ok);
    game.Troops[troop].Hp.ShouldBe(5u);
    game.PerformTileAction(1, troop, TileActionKind.Recover).ShouldBe(GameActionResult.TroopAlreadyActed);
    game.MoveTroop(1, troop, P(5, 4)).ShouldBe(GameActionResult.TroopAlreadyMoved);

    // It has already had its rest for this turn.
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Troops[troop].Hp.ShouldBe(5u);
  }

  [Fact]
  public void TestMindBenderHealsOthersOnRequestOrWhenIdle() {
    var game = NewStartedGame(2);
    var (healer, ally, cappedAlly, distantAlly, enemy) = (P(4, 4), P(5, 4), P(4, 5), P(7, 4), P(3, 4));
    game.Troops.SpawnTroop(healer, 1, 0, TroopType.MindBender);
    game.PerformTileAction(1, healer, TileActionKind.HealOthers).ShouldBe(GameActionResult.NothingToDo);
    foreach (var position in new[] { ally, cappedAlly, distantAlly })
      game.Troops.SpawnTroop(position, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(enemy, 2, 0, TroopType.Warrior);
    foreach (var (position, hp) in new[] { (ally, 3u), (cappedAlly, 8u), (distantAlly, 3u), (enemy, 3u) }) {
      game.Troops.ModifyTroop(position, (ref TroopData t) => {
        t.Hp = hp;
        t.Moved = true;
      });
    }

    game.PerformTileAction(1, healer, TileActionKind.HealOthers).ShouldBe(GameActionResult.Ok);
    (game.Troops[ally].Hp, game.Troops[cappedAlly].Hp, game.Troops[distantAlly].Hp, game.Troops[enemy].Hp)
      .ShouldBe((7u, 10u, 3u, 3u));
    game.PerformTileAction(1, healer, TileActionKind.HealOthers).ShouldBe(GameActionResult.TroopAlreadyActed);

    // A healer without orders looks after its neighbors on its own.
    NextRound(game);
    game.Troops.ModifyTroop(ally, (ref TroopData t) => {
      t.Hp = 3;
      t.Moved = true;
    });
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Troops[ally].Hp.ShouldBe(7u);
  }

  [Fact]
  public void TestPerfectionModeDefaultsToThirtyTurnsAndRespectsCustomLimit() {
    var defaultSettings = new GameSettings { Mode = GameMode.Perfection };
    defaultSettings.EffectiveMaxTurns.ShouldBe(30u);
    defaultSettings.EffectiveMaxTurns.ShouldBe(GameSettings.DEFAULT_PERFECTION_TURNS);

    var game = NewStartedGame(2, defaultSettings);
    game[2]!.Score.AddScore(ScoreType.ClaimedTile);
    for (var round = 1; round < 30; round++) {
      var r1 = game.EndTurn(1);
      var r2 = game.EndTurn(2);
      (r1.GameOver, r2.GameOver, game.Turn).ShouldBe((false, false, (uint)(round + 1)));
    }

    game.Turn.ShouldBe(30u);
    game.EndTurn(1).GameOver.ShouldBeFalse();
    var end = game.EndTurn(2);
    (end.Result, end.GameOver, end.Turn, end.NextPlayer, end.Winner, game.Over, game.Winner)
      .ShouldBe((GameActionResult.Ok, true, 30u, 0, 2, true, 2));

    var customSettings = new GameSettings { Mode = GameMode.Perfection, MaxTurns = 2 };
    customSettings.EffectiveMaxTurns.ShouldBe(2u);
    var customGame = NewStartedGame(2, customSettings);
    customGame[1]!.Score.AddScore(ScoreType.MonumentsBuilt);
    NextRound(customGame);
    customGame.Over.ShouldBeFalse();
    customGame.Turn.ShouldBe(2u);
    customGame.EndTurn(1).GameOver.ShouldBeFalse();
    var customEnd = customGame.EndTurn(2);
    (customEnd.Result, customEnd.GameOver, customEnd.Winner, customGame.Over, customGame.Winner)
      .ShouldBe((GameActionResult.Ok, true, 1, true, 1));
  }

  [Fact]
  public void TestGloryModeEndsOnTargetScoreAndIgnoresEliminatedPlayers() {
    var settings = new GameSettings { Mode = GameMode.Glory, GloryScoreTarget = 400 };
    var game = NewStartedGame(3, settings);

    game[1]!.Score.AddScore(ScoreType.MonumentsBuilt);
    game.Resign(1).GameOver.ShouldBeFalse();
    game[1]!.Alive.ShouldBeFalse();

    // Eliminated player reaching the target must not end the game.
    var r2 = game.EndTurn(2);
    (r2.Result, r2.GameOver, r2.NextPlayer, game.Over).ShouldBe((GameActionResult.Ok, false, 3, false));

    // Highest alive player wins when the score target is reached.
    game[2]!.Score.AddScore(ScoreType.MonumentsBuilt);
    game[2]!.Score.AddScore(ScoreType.ClaimedTile);
    game[3]!.Score.AddScore(ScoreType.MonumentsBuilt);
    var end = game.EndTurn(3);
    (end.Result, end.GameOver, end.Turn, end.NextPlayer, end.Winner, game.Over, game.Winner)
      .ShouldBe((GameActionResult.Ok, true, 1u, 0, 2, true, 2));
  }

  [Fact]
  public void TestStartingUnitAndTribeEnumValues() {
    ((int)TribeType.Imperius).ShouldBe(0);
    ((int)TribeType.Bardur).ShouldBe(1);
    ((int)TribeType.Oumaji).ShouldBe(2);
    ((int)TribeType.Kickoo).ShouldBe(3);
    ((int)TribeType.Vengir).ShouldBe(4);
    ((int)TribeType.Elyrion).ShouldBe(5);
    ((int)TribeType.XinXi).ShouldBe(6);
    ((int)TribeType.Zebasi).ShouldBe(7);
    ((int)TribeType.Hoodrick).ShouldBe(8);
    ((int)TribeType.AiMo).ShouldBe(9);
    ((int)TribeType.Quetzali).ShouldBe(10);
    ((int)TribeType.Yadakk).ShouldBe(11);
    ((int)TribeType.Polaris).ShouldBe(12);
    ((int)TribeType.Aquarion).ShouldBe(13);
    ((int)TribeType.Cymanti).ShouldBe(14);
    ((int)TribeType.Luxidoor).ShouldBe(15);
    Enum.GetValues<TribeType>().Length.ShouldBe(16);

    var pieces = BuildPieces(3);
    var customTribes = new TribeManager();
    var spawn = new SpawnRate { FruitRate = 0, CropRate = 0, AnimalRate = 0, FishRate = 0, MineralRate = 0 };
    var terrain = new TerrainRate { ForestRate = 0, MountainRate = 0, WaterRate = 0 };
    customTribes.RegisterTribe(TribeType.Oumaji, new Tribe {
      StartingBranch = BranchType.Riding, SpawnRate = spawn, TerrainRate = terrain, StartingStars = 5, StartingUnit = TroopType.Rider
    });
    customTribes.RegisterTribe(TribeType.Hoodrick, new Tribe {
      StartingBranch = BranchType.Hunting, SpawnRate = spawn, TerrainRate = terrain, StartingStars = 5, StartingUnit = TroopType.Archer
    });
    customTribes.RegisterTribe(TribeType.Quetzali, new Tribe {
      StartingBranch = BranchType.Organization, SpawnRate = spawn, TerrainRate = terrain, StartingStars = 5, StartingUnit = TroopType.Defender
    });
    IReadOnlyList<Player> players = [
      new(TribeType.Oumaji, 1),
      new(TribeType.Hoodrick, 2),
      new(TribeType.Quetzali, 3),
    ];

    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, customTribes, pieces.Buildings, pieces.TechTree, players);
    game.Start();

    game.Troops[CapitalPos(game, 1)].Type.ShouldBe(TroopType.Rider);
    game.Troops[CapitalPos(game, 2)].Type.ShouldBe(TroopType.Archer);
    game.Troops[CapitalPos(game, 3)].Type.ShouldBe(TroopType.Defender);
  }

  [Fact]
  public void TestStartRevealsInitialCapitalAreaWithoutInflatingScoreOrStars() {
    var game = NewGame(2);
    var p1 = game.Players[0];
    var p2 = game.Players[1];
    var p1StartStars = p1.Stars;
    var p2StartStars = p2.Stars;

    game.Start();

    var p1Cap = CapitalPos(game, 1);
    var p2Cap = CapitalPos(game, 2);
    (p1.Score.ScoreValue, p2.Score.ScoreValue, p1.Stars, p2.Stars).ShouldBe((0, 0, p1StartStars, p2StartStars));

    for (var dy = -2; dy <= 2; dy++) {
      for (var dx = -2; dx <= 2; dx++) {
        var pos = p1Cap + P(dx, dy);
        // The lighthouse in the corner is there to be found.
        if (pos == P(0, 0)) p1.ExploredTiles.ShouldNotContain(0u);
        else if (pos.X is >= 0 and < (int)SIZE && pos.Y is >= 0 and < (int)SIZE)
          p1.ExploredTiles.ShouldContain(game.Grid.GridPositionToIndex(pos));
      }
    }
    p1.ExploredTiles.ShouldNotContain(game.Grid.GridPositionToIndex(p2Cap));
    p1.MetPlayers.ShouldBeEmpty();
    p2.MetPlayers.ShouldBeEmpty();
  }
}
