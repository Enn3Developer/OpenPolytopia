namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>Where units look, and where they end up when somebody else takes their place.</summary>
public class PushTest {
  private static readonly Vector2I _north = P(0, -1), _east = P(1, 0), _south = P(0, 1), _west = P(-1, 0);

  private static void Put(Game game, Vector2I position, uint player, TroopType type) =>
    game.Troops.SpawnTroop(position, player, 0, type);

  private static void SetKind(Game game, TileKind kind, params Vector2I[] positions) {
    foreach (var position in positions) game.Grid.ModifyTile(position, (ref Tile t) => t.Kind = kind);
  }

  /// <summary>A super unit shows up in the capital of the first player.</summary>
  private static void Summon(Game game) {
    var capital = game.CityIdsOf(1).First();
    game.Cities.ModifyCity(capital, (ref CityData c) => (c.Level, c.PendingRewardLevel) = (5, 5));
    game.ChooseCityReward(1, CapitalPos(game, 1), 0).ShouldBe(GameActionResult.Ok);
    game.Troops[CapitalPos(game, 1)].Type.ShouldBe(TroopType.Giant);
  }

  [Fact]
  public void TestCompassPointsAndFansOut() {
    Compass.Towards(P(4, 4), P(4, 1)).ShouldBe(_north);
    Compass.Towards(P(4, 4), P(7, 5)).ShouldBe(_east);
    Compass.Towards(P(4, 4), P(2, 6)).ShouldBe(P(-1, 1));
    Compass.Towards(P(4, 4), P(4, 4)).ShouldBe(Vector2I.Zero);
    foreach (var way in Compass.Points) Compass.Towards(P(4, 4), P(4, 4) + way).ShouldBe(way);

    // North, then a step further to the left and to the right each time, and back at the end.
    Compass.FanOut(_north).ShouldBe([_north, P(-1, -1), P(1, -1), _west, _east, P(-1, 1), P(1, 1), _south]);
    Compass.FanOut(P(-1, -1)).First().ShouldBe(P(-1, -1));

    Compass.TowardsCenter(P(0, 0), 8).ShouldBe(P(1, 1));
    Compass.TowardsCenter(P(3, 3), 8).ShouldBe(P(1, 1));
    Compass.TowardsCenter(P(5, 5), 11).ShouldBe(Vector2I.Zero);
  }

  [Fact]
  public void TestUnitsLookWhereTheyGo() {
    var game = NewStartedGame();
    Put(game, P(2, 6), 1, TroopType.Rider);
    // Nobody has told it where to look yet: the middle of the map is as good as anything.
    game.FacingAt(P(2, 6)).ShouldBe(P(1, -1));
    game.MoveTroop(1, P(2, 6), P(2, 4)).ShouldBe(GameActionResult.Ok);
    game.FacingAt(P(2, 4)).ShouldBe(_north);

    // Around a corner, the last step is the one that counts.
    var bend = NewStartedGame();
    SetKind(bend, TileKind.Water, P(4, 3), P(4, 4), P(4, 5), P(3, 3), P(3, 5));
    Put(bend, P(3, 4), 1, TroopType.Rider);
    SetKind(bend, TileKind.Water, P(2, 3));
    bend.MoveTroop(1, P(3, 4), P(2, 6)).ShouldBe(GameActionResult.Ok);
    bend.FacingAt(P(2, 6)).ShouldBe(_south);
  }

  [Fact]
  public void TestFightersLookAtEachOther() {
    var game = NewStartedGame();
    Put(game, P(3, 4), 1, TroopType.Archer);
    Put(game, P(5, 4), 2, TroopType.Giant);
    game.Attack(1, P(3, 4), P(5, 4)).Result.ShouldBe(GameActionResult.Ok);
    (game.FacingAt(P(3, 4)), game.FacingAt(P(5, 4))).ShouldBe((_east, _west));
  }

  [Fact]
  public void TestOwnUnitsArePushedAhead() {
    var game = NewStartedGame();
    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    Put(game, capital + _west, 1, TroopType.Warrior);
    game.MoveTroop(1, capital + _west, capital).ShouldBe(GameActionResult.Ok);
    Summon(game);
    // It came from the west, so it goes on to the east. It has already moved this turn, and that doesn't change.
    var pushed = game.Troops[capital + _east];
    (pushed.Type, pushed.Player, pushed.Moved, pushed.Attacked).ShouldBe((TroopType.Warrior, 1u, true, false));
    game.FacingAt(capital + _east).ShouldBe(_east);
  }

  [Fact]
  public void TestBesiegersArePushedBackWhereTheyCameFrom() {
    var game = NewStartedGame();
    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    Put(game, capital + _south, 2, TroopType.Warrior);
    game.EndTurn(1);
    game.MoveTroop(2, capital + _south, capital).ShouldBe(GameActionResult.Ok);
    game.EndTurn(2);
    Summon(game);
    game.Troops[capital + _south].Player.ShouldBe(2u);
    game.Troops[capital + _north].IsValid().ShouldBeFalse();
    // It still looks at the city: only its own steps and blows turn a unit around, and it could be pushed again.
    game.FacingAt(capital + _south).ShouldBe(_north);
  }

  [Fact]
  public void TestUnitsThatNeverMovedKeepLookingTheSameWay() {
    var game = NewStartedGame();
    var capital = CapitalPos(game, 1);
    var ahead = game.FacingAt(capital);
    Summon(game);
    game.Troops[capital + ahead].Type.ShouldBe(TroopType.Warrior);
    game.FacingAt(capital + ahead).ShouldBe(ahead);
  }

  [Fact]
  public void TestBlockedWaysAreGoneAroundToTheLeftFirst() {
    var game = NewStartedGame();
    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    Put(game, capital + _west, 1, TroopType.Warrior);
    game.MoveTroop(1, capital + _west, capital).ShouldBe(GameActionResult.Ok);
    // East is taken, north-east is a mountain that nobody can climb: next comes south-east.
    Put(game, capital + _east, 1, TroopType.Archer);
    SetKind(game, TileKind.Mountain, capital + P(1, -1));
    Summon(game);
    game.Troops[capital + P(1, 1)].Type.ShouldBe(TroopType.Warrior);
  }

  [Fact]
  public void TestWithNowhereToGoAUnitIsGone() {
    var game = NewStartedGame();
    var capital = CapitalPos(game, 1);
    game.Troops.DeleteTroop(capital);
    Put(game, capital, 2, TroopType.Swordsman);
    SetKind(game, TileKind.Water, [.. game.NeighborsOf(capital)]);
    Summon(game);
    game.Troops.Troops().ShouldNotContain(e => e.Troop.Type == TroopType.Swordsman);
  }

  [Fact]
  public void TestShipsStayAfloatWhileTheyCan() {
    var ruin = P(3, 4);
    Game Wreck(params Vector2I[] sea) {
      var game = NewStartedGame();
      game.Random = new LoadedDice(0.99);
      SetKind(game, TileKind.Water, [ruin, .. sea]);
      game.Grid.ModifyTile(ruin, (ref Tile t) => t.Ruin = true);
      Put(game, ruin, 1, TroopType.Raft);
      game.ModifyTroopNote(ruin, (ref TroopNote note) => (note.Carried, note.Facing) = (TroopType.Archer, _north));
      return game;
    }

    // The crew of the wreck pushes the raft ahead, but there is land: the water behind it is better.
    var bay = Wreck(ruin + _south);
    bay.PerformTileAction(1, ruin, TileActionKind.ExamineRuin).ShouldBe(GameActionResult.Ok);
    bay.Troops[ruin].Type.ShouldBe(TroopType.Rammer);
    bay.Troops[ruin + _south].Type.ShouldBe(TroopType.Raft);

    // In a pond of one tile the only way is ashore.
    var pond = Wreck();
    pond.PerformTileAction(1, ruin, TileActionKind.ExamineRuin).ShouldBe(GameActionResult.Ok);
    pond.Troops[ruin].Type.ShouldBe(TroopType.Rammer);
    (pond.Troops[ruin + _north].Type, pond.CarriedTypeAt(ruin + _north)).ShouldBe((TroopType.Archer, null));
  }

  [Fact]
  public void TestBrokenPeaceSendsUnitsBackTheWayTheyCame() {
    var game = NewStartedGame();
    game.Grid.ModifyTile(P(4, 4), (ref Tile t) => t.Owner = 2);
    Put(game, P(4, 5), 1, TroopType.Warrior);
    game.MoveTroop(1, P(4, 5), P(4, 4)).ShouldBe(GameActionResult.Ok);
    foreach (var (player, other) in new[] { (1, 2), (2, 1) }) {
      game[player]!.TechTree.Research(TechIds.DIPLOMACY);
      game[player]!.MetPlayers.Add(other);
    }
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(1);
    game.PerformDiplomacyAction(2, 1, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(2);
    game.PerformDiplomacyAction(1, 2, DiplomacyAction.BreakPeace).ShouldBe(GameActionResult.Ok);
    game.Troops[P(4, 4)].IsValid().ShouldBeFalse();
    game.Troops[P(4, 5)].Type.ShouldBe(TroopType.Warrior);
  }
}
