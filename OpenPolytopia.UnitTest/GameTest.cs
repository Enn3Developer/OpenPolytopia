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
  public void TestStartSpawnsWarriorsAndGrantsIncome() {
    var game = NewGame(2);
    var p1 = game.Players[0];
    var startingStars = p1.Stars;
    game.Start();

    var income = game.Cities[game.CityIdsOf(p1.Id).Single()].Stars;
    (game.Income(p1.Id), p1.Stars).ShouldBe((income, startingStars + income));

    foreach (var player in game.Players) {
      var cityId = game.CityIdsOf(player.Id).Single(id => game.Cities[id].Capital);
      var t = game.Troops[CapitalPos(game, player.Id)];
      (t.IsValid(), t.Type, t.Player, t.Moved, t.Attacked, game.Cities[cityId].Troops)
        .ShouldBe((true, TroopType.Warrior, (uint)player.Id, false, false, 1));
    }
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
  public void TestMindBenderHealsAdjacentAlliesOnBeginTurn() {
    var game = NewStartedGame(2);
    var (healer, ally, cappedAlly, distantAlly, enemy) = (P(4, 4), P(5, 4), P(4, 5), P(7, 4), P(3, 4));
    game.Troops.SpawnTroop(healer, 1, 0, TroopType.MindBender);
    game.Troops.SpawnTroop(ally, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(cappedAlly, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(distantAlly, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(enemy, 2, 0, TroopType.Warrior);

    game.Troops.ModifyTroop(ally, (ref TroopData t) => {
      t.Hp = 3;
      t.Moved = true;
    });
    game.Troops.ModifyTroop(cappedAlly, (ref TroopData t) => {
      t.Hp = 8;
      t.Moved = true;
    });
    game.Troops.ModifyTroop(distantAlly, (ref TroopData t) => {
      t.Hp = 3;
      t.Moved = true;
    });
    game.Troops.ModifyTroop(enemy, (ref TroopData t) => {
      t.Hp = 3;
      t.Moved = true;
    });

    NextRound(game);
    game.Troops[ally].Hp.ShouldBe(7u);
    game.Troops[cappedAlly].Hp.ShouldBe(10u);
    game.Troops[distantAlly].Hp.ShouldBe(3u);
    game.Troops[enemy].Hp.ShouldBe(3u);

    game.Troops.SetVeteran(ally);
    game.Troops.ModifyTroop(ally, (ref TroopData t) => {
      t.Hp = 13;
      t.Moved = true;
    });
    NextRound(game);
    game.Troops[ally].Hp.ShouldBe(15u);
  }
}
