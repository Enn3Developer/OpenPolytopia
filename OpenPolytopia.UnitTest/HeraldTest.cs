namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;
using static GameTestFixture;

/// <summary>Who hears about what somebody does, whether it's a person or a bot. Listener 0 is whoever writes everything down.</summary>
public class HeraldTest {
  private const int CLARA = 1, DARIO = 2, ELENA = 3;
  private static readonly Vector2I _hers = P(1, 1), _nextToHers = P(2, 2), _south = P(1, 6);

  /// <summary>Three people who know all of the land, except for Elena: she has never seen these places.</summary>
  private static GameSession NewFoggyMatch(params Vector2I[] places) {
    var game = NewMatch(TribeType.Imperius, TribeType.Bardur, TribeType.Oumaji);
    foreach (var player in game.Players) player.Stars = 100;
    foreach (var place in places) game[ELENA]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(place));
    return Watch(game, CLARA, DARIO, ELENA);
  }

  private static int[] ListenersOf(GameSession match, Outcome outcome) {
    outcome.Result.ShouldBe(GameActionResult.Ok);
    var (tell, update) = (outcome.Tell.ShouldNotBeNull(), match.TakeUpdate());
    return [.. Enumerable.Range(0, match.Game.Players.Count + 1).Where(listener => tell(listener, update) != null)];
  }

  [Fact]
  public void TestWhoeverKnowsTheLandHearsWhatHappensThere() {
    var match = NewFoggyMatch(_hers, _nextToHers);
    ListenersOf(match, Herald.Move(match, CLARA, _hers, _nextToHers)).ShouldBe([0, CLARA, DARIO]);
    ListenersOf(match, Herald.Train(match, CLARA, _hers, TroopType.Warrior)).ShouldBe([0, CLARA, DARIO]);

    match = NewFoggyMatch(_hers);
    ListenersOf(match, Herald.Move(match, CLARA, _hers, _nextToHers))
      .ShouldBe([0, CLARA, DARIO, ELENA], "She sees somebody come out of the fog");
  }

  [Fact]
  public void TestWhoeverLosesACityHearsAboutIt() {
    var match = NewFoggyMatch(_south);
    match.Game.Troops.DeleteTroop(_south);
    Put(match.Game, _south, CLARA, TroopType.Warrior);
    ListenersOf(match, Herald.Capture(match, CLARA, _south))
      .ShouldBe([0, CLARA, DARIO, ELENA], "It was hers, even if she has never seen it");
  }

  [Fact]
  public void TestWhatSomebodyLearnsIsTheirOwnBusiness() {
    var game = NewTeamGame();
    ExploreAll(game);
    game[1]!.Stars = 100;
    var match = Watch(game, 1, 2, 3, 4);
    ListenersOf(match, Herald.Learn(match, 1, TechIds.HUNTING)).ShouldBe([0, 1, 2], "Her friend may know, and nobody else");
  }

  [Fact]
  public void TestNobodyHearsWhoIsHiding() {
    var match = NewFoggyMatch();
    var game = match.Game;
    game.Troops.DeleteTroop(_hers);
    Put(game, P(4, 4), CLARA, TroopType.Cloak);
    match.TakeUpdate();
    game.IsTroopHiddenFrom(DARIO, P(4, 4)).ShouldBeTrue();
    ListenersOf(match, Herald.Move(match, CLARA, P(4, 4), P(4, 3))).ShouldBe([0, CLARA]);
  }

  [Fact]
  public void TestEverybodyHearsAboutTreatiesAndWhoIsNext() {
    var match = NewFoggyMatch(_hers);
    match.Game[CLARA]!.MetPlayers.Add(DARIO);
    LearnEverything(match.Game, CLARA);
    ListenersOf(match, Herald.Negotiate(match, CLARA, DARIO, DiplomacyAction.OfferPeace)).ShouldBe([0, CLARA, DARIO, ELENA]);

    var end = Herald.EndTurn(match, CLARA);
    end.EndsTurn.ShouldBeTrue();
    ListenersOf(match, end).ShouldBe([0, CLARA, DARIO, ELENA]);
    end.Tell!(ELENA, new GameUpdate()).ShouldBeOfType<TurnStartedPacket>().PlayerId.ShouldBe((uint)DARIO);
  }

  [Fact]
  public void TestThereIsNothingToTellAboutWhatTheRulesHaveRefused() {
    var match = NewFoggyMatch();
    Outcome[] refused = [
      Herald.Move(match, DARIO, P(6, 1), P(5, 1)), Herald.EndTurn(match, DARIO), Herald.Capture(match, CLARA, _hers),
      Herald.Learn(match, CLARA, "Nobody has ever heard of it"), Herald.Negotiate(match, CLARA, CLARA, DiplomacyAction.OfferPeace)
    ];
    foreach (var outcome in refused) {
      outcome.Result.ShouldNotBe(GameActionResult.Ok);
      (outcome.Tell, outcome.EndsTurn).ShouldBe((null, false), $"{outcome.Result}");
    }
  }

  [Fact]
  public void TestWhenItsOverNobodyIsNext() {
    var match = NewFoggyMatch();
    match.Game.Finish();
    var end = Herald.NextTurn(match);
    (end.Result, end.Tell, end.EndsTurn).ShouldBe((GameActionResult.Ok, null, true));
  }
}
