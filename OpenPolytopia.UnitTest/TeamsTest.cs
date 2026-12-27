namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Shouldly;
using static GameTestFixture;

/// <summary>People on the same side see, heal and win together.</summary>
public class TeamsTest {
  [Fact]
  public void TestTeamMatchesSharedFogHealingMovementAndVictory() {
    var game = NewTeamGame();
    game.AreTeammates(1, 2).ShouldBeTrue();
    game.AreTeammates(3, 4).ShouldBeTrue();
    game.AreTeammates(1, 3).ShouldBeFalse();
    game.AreTeammates(1, 1).ShouldBeFalse();
    game.AreFriends(1, 2).ShouldBeTrue();
    game.AreFriends(1, 3).ShouldBeFalse();

    game[1]!.TechTree.Research(TechIds.DIPLOMACY).ShouldBeTrue();
    game[1]!.Stars = 20;
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.EstablishEmbassy).ShouldBe(GameActionResult.DiplomacyBlocked);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.DiplomacyBlocked);

    var visible1 = game.GetVisibleTiles(1);
    var expectedUnion = new HashSet<uint>(game[1]!.ExploredTiles);
    expectedUnion.UnionWith(game[2]!.ExploredTiles);
    visible1.SetEquals(expectedUnion).ShouldBeTrue();
    visible1.ShouldContain(game.Grid.GridPositionToIndex(CapitalPos(game, 2)));
    visible1.ShouldNotContain(game.Grid.GridPositionToIndex(CapitalPos(game, 3)));
    visible1.ShouldNotContain(game.Grid.GridPositionToIndex(CapitalPos(game, 4)));

    // Shared allied roads and ports.
    ExploreAll(game);
    foreach (var roadPos in new[] { P(0, 3), P(1, 3), P(2, 3) }) {
      game.Grid.ModifyTile(roadPos, (ref Tile t) => {
        t.Kind = TileKind.Field;
        t.Roads = true;
        t.Owner = 2;
      });
    }
    game.Grid.ModifyTile(P(0, 4), (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.Building = (int)WaterTileBuilding.Port;
      t.Owner = 2;
    });
    game.Troops.SpawnTroop(P(0, 3), 1, 0, TroopType.Warrior);
    Teach(game, 1, TechIds.FISHING);
    var roadReachable = game.ReachableTiles(1, P(0, 3));
    roadReachable.ShouldContain(P(2, 3));
    roadReachable.ShouldContain(P(0, 4));

    // Teammates ignore each other's ZOC inside a closed corridor.
    foreach (var block in new[] { P(3, 2), P(4, 2), P(5, 2), P(3, 4), P(5, 4) })
      game.Grid.ModifyTile(block, (ref Tile t) => t.Kind = TileKind.Ocean);
    game.Troops.SpawnTroop(P(3, 3), 1, 0, TroopType.Rider);
    game.Troops.SpawnTroop(P(4, 4), 2, 0, TroopType.Warrior);
    game.ReachableTiles(1, P(3, 3)).ShouldContain(P(5, 3));

    // An idle mind bender looks after teammates too.
    game.Troops.SpawnTroop(P(0, 0), 1, 0, TroopType.MindBender);
    game.Troops.SpawnTroop(P(0, 1), 2, 0, TroopType.Warrior);
    game.Troops.ModifyTroop(P(0, 1), (ref TroopData t) => {
      t.Hp = 3;
      t.Moved = true;
    });
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.Troops[P(0, 1)].Hp.ShouldBe(7u);
    // On the land of a teammate a unit rests as well as it does at home.
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    game.Troops[P(0, 1)].Hp.ShouldBe(10u);

    // Team Might victory ends as soon as Team 2 is eliminated.
    var might = NewTeamGame();
    might.Resign(3).GameOver.ShouldBeFalse();
    var endMight = might.Resign(4);
    (endMight.GameOver, might.Over).ShouldBe((true, true));
    (might.Winner is 1 or 2).ShouldBeTrue();

    // Team Glory victory scales target by team size (1000 * 2 = 2000).
    var glory = NewTeamGame(new GameSettings { Mode = GameMode.Glory, GloryScoreTarget = 1000 });
    GiveParks(glory, 1, 1);
    glory.EndTurn(1).GameOver.ShouldBeFalse();
    glory.EndTurn(2).GameOver.ShouldBeFalse();
    GiveParks(glory, 2, 5);
    var endGlory = glory.EndTurn(3);
    (endGlory.GameOver, glory.Over, glory.Winner).ShouldBe((true, true, 2));

    // Team Perfection victory sums alive teammates' scores (2 + 2 parks > 3).
    var perf = NewTeamGame(new GameSettings { Mode = GameMode.Perfection, MaxTurns = 1 });
    foreach (var (player, parks) in ((int, int)[])[(1, 2), (2, 2), (3, 3)]) GiveParks(perf, player, parks);
    perf.EndTurn(1).GameOver.ShouldBeFalse();
    perf.EndTurn(2).GameOver.ShouldBeFalse();
    perf.EndTurn(3).GameOver.ShouldBeFalse();
    var endPerf = perf.EndTurn(4);
    (endPerf.GameOver, perf.Over, perf.Winner).ShouldBe((true, true, 1));
  }
}
