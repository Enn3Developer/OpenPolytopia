namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>A centipede is one animal, however long.</summary>
public class CentipedeTest {
  private static Game NewMatch() {
    var pieces = BuildPieces();
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(TribeType.Cymanti, 1), new Player(TribeType.Imperius, 2)]);
    game.Start();
    ExploreAll(game);
    return game;
  }

  private static void NextRound(Game game) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }

  /// <summary>Lets a centipede eat its way along a row, from the left: head at x = length + 1, segments behind it.</summary>
  private static Game Feed(int length, int row = 4) {
    var game = NewMatch();
    game.Troops.SpawnTroop(P(1, row), 1, 0, TroopType.Centipede);
    for (var x = 2; x <= length + 1; x++) {
      game.Troops.SpawnTroop(P(x, row), 2, 0, TroopType.Warrior);
      game.Troops.ModifyTroop(P(x, row), (ref TroopData t) => t.Hp = 1);
      game.Attack(1, P(x - 1, row), P(x, row)).DefenderKilled.ShouldBeTrue();
      NextRound(game);
    }
    game.GetCentipedeSegments(P(length + 1, row)).Count.ShouldBe(length);
    return game;
  }

  [Fact]
  public void TestSegmentsFollowAndLookAhead() {
    var game = Feed(2);
    var head = P(3, 4);
    // Around the corner, one behind the other.
    foreach (var to in new[] { P(4, 5), P(4, 6) }) {
      game.MoveTroop(1, head, to).ShouldBe(GameActionResult.Ok);
      head = to;
      NextRound(game);
    }
    game.GetCentipedeSegments(head).ShouldBe([P(4, 5), P(3, 4)]);
    (game.FacingAt(P(4, 5)), game.FacingAt(P(3, 4))).ShouldBe((P(0, 1), P(1, 1)));
    var (first, last) = (game.GetTroopNote(P(4, 5)), game.GetTroopNote(P(3, 4)));
    (game.GetTroopNote(head).Tail, first.Dragged, first.Tail, last.Dragged, last.Tail).ShouldBe((2u, true, 1u, true, 0u));
  }

  [Fact]
  public void TestATailMeansOneStepAtATimeAndNoShips() {
    var game = Feed(1);
    game.SetTroopStatus(P(2, 4), TroopStatusFlags.Boosted);
    game.Grid.ModifyTile(P(3, 4), (ref Tile t) => (t.Kind, t.Building, t.Owner) = (TileKind.Water, (int)WaterTileBuilding.Port, 1));
    var reach = game.ReachableTiles(1, P(2, 4));
    reach.ShouldAllBe(to => MatchExtensions.Distance(P(2, 4), to) == 1);
    reach.ShouldNotContain(P(3, 4));

    // Without one it is as free as anybody else, but Cymanti never go aboard.
    game.PerformTileAction(1, P(1, 4), TileActionKind.Explode).ShouldBe(GameActionResult.Ok);
    game.ReachableTiles(1, P(2, 4)).ShouldNotContain(P(3, 4));
    game.ReachableTiles(1, P(2, 4)).ShouldContain(to => MatchExtensions.Distance(P(2, 4), to) == 3);
  }

  [Fact]
  public void TestWhoEatsInAPortStaysAshore() {
    var game = NewMatch();
    game.Grid.ModifyTile(P(3, 4), (ref Tile t) => (t.Kind, t.Building, t.Owner) = (TileKind.Water, (int)WaterTileBuilding.Port, 1));
    game.Troops.SpawnTroop(P(2, 4), 1, 0, TroopType.Centipede);
    game.Troops.SpawnTroop(P(3, 4), 2, 0, TroopType.Raft);
    game.Troops.ModifyTroop(P(3, 4), (ref TroopData t) => t.Hp = 1);
    game.Attack(1, P(2, 4), P(3, 4)).DefenderKilled.ShouldBeTrue();
    // Cymanti don't go aboard, and what is left behind would be dragged into the sea.
    game.Troops[P(2, 4)].Type.ShouldBe(TroopType.Centipede);
    (game.Troops[P(3, 4)].IsValid(), game.GetCentipedeSegments(P(2, 4)).Count).ShouldBe((false, 0));
  }

  /// <summary>Algae can be walked on, also where there is a port below them.</summary>
  [Theory]
  [InlineData(TroopType.Warrior)]
  [InlineData(TroopType.Centipede)]
  public void TestAPortFullOfAlgaeIsNotAShip(TroopType type) {
    var game = NewMatch();
    var (from, port) = (P(2, 4), P(3, 4));
    game.Grid.ModifyTile(port, (ref Tile t) => (t.Kind, t.Building, t.Owner) = (TileKind.Water, (int)WaterTileBuilding.Port, 1));
    game.SetOverlay(port, TileOverlay.Algae);
    game.Troops.SpawnTroop(from, 1, 0, type);
    if (type == TroopType.Centipede) {
      game.Troops.SpawnTroop(port, 2, 0, TroopType.Raft);
      game.Troops.ModifyTroop(port, (ref TroopData t) => t.Hp = 1);
      game.Attack(1, from, port).DefenderKilled.ShouldBeTrue();
      game.GetCentipedeSegments(port).ShouldBe([from]);
    }
    else game.MoveTroop(1, from, port).ShouldBe(GameActionResult.Ok);
    game.Troops[port].Type.ShouldBe(type);
  }

  [Fact]
  public void TestSegmentsHaveNoWillOfTheirOwn() {
    var game = Feed(1);
    var segment = P(1, 4);
    game.ReachableTiles(1, segment).ShouldBeEmpty();
    game.MoveTroop(1, segment, P(1, 5)).ShouldBe(GameActionResult.Unreachable);
    game.Troops.SpawnTroop(P(1, 5), 2, 0, TroopType.Warrior);
    game.Attack(1, segment, P(1, 5)).Result.ShouldBe(GameActionResult.CannotAttack);
    game.Troops.ModifyTroop(segment, (ref TroopData t) => t.Hp = 3);
    TileActions.Check(game, 1, segment, TileActionKind.Recover).ShouldNotBe(GameActionResult.Ok);
    TileActions.Check(game, 1, segment, TileActionKind.Explode).ShouldBe(GameActionResult.Ok);
    // In a city it cuts the enemy off, and that's all.
    game.Grid.ModifyTile(segment, (ref Tile t) => t.Kind = TileKind.Village);
    game.Cities.RegisterCity(segment);
    game.Capture(1, segment).Result.ShouldNotBe(GameActionResult.Ok);
  }

  [Fact]
  public void TestWhatIsCutOffGoesOnByItself() {
    var game = Feed(3);
    // From the head at (4, 4) back to (1, 4): the one at (2, 4) is hit, the last one is hurt.
    game.EndTurn(1);
    game.Troops.ModifyTroop(P(2, 4), (ref TroopData t) => t.Hp = 1);
    game.Troops.ModifyTroop(P(1, 4), (ref TroopData t) => t.Hp = 4);
    game.Troops.SpawnTroop(P(2, 5), 2, 0, TroopType.Giant);
    game.Attack(2, P(2, 5), P(2, 4)).DefenderKilled.ShouldBeTrue();
    game.GetCentipedeSegments(P(4, 4)).ShouldBe([P(3, 4)]);
    // Six wounds before, six wounds after.
    (game.Troops[P(1, 4)].Type, game.Troops[P(1, 4)].Hp).ShouldBe((TroopType.Centipede, 14u));
    game.EndTurn(2);
    game.ReachableTiles(1, P(1, 4)).ShouldNotBeEmpty();
  }

  [Fact]
  public void TestSegmentsGoOffOneAfterTheOther() {
    var game = Feed(3);
    game.Troops.SpawnTroop(P(1, 5), 2, 0, TroopType.Giant);
    game.PerformTileAction(1, P(2, 4), TileActionKind.Explode).ShouldBe(GameActionResult.Ok);
    foreach (var gone in new[] { P(2, 4), P(1, 4) }) {
      game.Troops[gone].IsValid().ShouldBeFalse();
      game.GetOverlay(gone).ShouldBe(TileOverlay.Spores);
    }
    game.GetCentipedeSegments(P(4, 4)).ShouldBe([P(3, 4)]);
    // The giant was next to both.
    game.Troops[P(1, 5)].Hp.ShouldBeLessThan(39u);
    game.GetTroopStatus(P(1, 5)).HasFlag(TroopStatusFlags.Poisoned).ShouldBeTrue();
  }

  [Fact]
  public void TestTalkingToOnePartConvincesTheWholeAnimal() {
    var game = Feed(2);
    game.Troops.SpawnTroop(P(1, 5), 2, 0, TroopType.MindBender);
    game.EndTurn(1);
    game.Attack(2, P(1, 5), P(1, 4)).Result.ShouldBe(GameActionResult.Ok);
    foreach (var part in new[] { P(1, 4), P(2, 4), P(3, 4) }) game.Troops[part].Player.ShouldBe(2u);
    game.GetCentipedeSegments(P(3, 4)).ShouldBe([P(2, 4), P(1, 4)]);
    game.EndTurn(2);
    game.EndTurn(1);
    game.MoveTroop(2, P(3, 4), P(4, 4)).ShouldBe(GameActionResult.Ok);
    game.GetCentipedeSegments(P(4, 4)).ShouldBe([P(3, 4), P(2, 4)]);
  }

  /// <summary>Whoever has it now may know all about ships: with a tail it doesn't fit on any.</summary>
  [Theory]
  [InlineData(TileOverlay.None)]
  [InlineData(TileOverlay.Algae)]
  public void TestATailDoesNotGoAboardForAnybody(TileOverlay overlay) {
    var game = Feed(1);
    var (head, port) = (P(2, 4), P(3, 4));
    game.Troops.SpawnTroop(P(1, 5), 2, 0, TroopType.MindBender);
    game.EndTurn(1);
    game.Attack(2, P(1, 5), head).Result.ShouldBe(GameActionResult.Ok);
    game.Grid.ModifyTile(port, (ref Tile t) => (t.Kind, t.Building, t.Owner) = (TileKind.Water, (int)WaterTileBuilding.Port, 2));
    game.SetOverlay(port, overlay);
    Teach(game, 2, TechIds.FISHING);
    game.EndTurn(2);
    game.EndTurn(1);
    // On algae it can walk, port or not.
    game.MoveTroop(2, head, port).ShouldBe(overlay == TileOverlay.Algae ? GameActionResult.Ok : GameActionResult.Unreachable);
    var now = overlay == TileOverlay.Algae ? port : head;
    (game.Troops[now].Type, game.GetCentipedeSegments(now).Count).ShouldBe((TroopType.Centipede, 1));

    // Without it, it gets on like everybody else.
    game.Troops.SpawnTroop(P(4, 6), 2, 0, TroopType.Centipede);
    game.Grid.ModifyTile(P(5, 6), (ref Tile t) => (t.Kind, t.Building, t.Owner) = (TileKind.Water, (int)WaterTileBuilding.Port, 2));
    game.MoveTroop(2, P(4, 6), P(5, 6)).ShouldBe(GameActionResult.Ok);
    (game.Troops[P(5, 6)].Type, game.CarriedTypeAt(P(5, 6))).ShouldBe((TroopType.Raft, TroopType.Centipede));
  }

  [Fact]
  public void TestBrokenCentipedesOfOlderMatchesArePutBackTogether() {
    var game = Feed(2);
    var data = game.Troops;
    // The head left on a ship, as it could before.
    data.ModifyTroop(P(3, 4), (ref TroopData t) => t.Type = TroopType.Raft);
    var snapshot = game.ToSnapshot();
    var troops = new TroopManager(snapshot.GridSize);
    var pieces = BuildPieces();
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    var restored = Game.Restore(snapshot, troops, pieces.Tribes, pieces.Buildings, pieces.TechTree);
    restored.Troops[P(2, 4)].Type.ShouldBe(TroopType.Centipede);
    restored.GetCentipedeSegments(P(2, 4)).ShouldBe([P(1, 4)]);
    restored.GetCentipedeSegments(P(3, 4)).ShouldBeEmpty();
  }
}
