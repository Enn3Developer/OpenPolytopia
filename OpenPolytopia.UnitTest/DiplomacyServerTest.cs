namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Shouldly;

/// <summary>Treaties between people on two ends of a line.</summary>
public class DiplomacyServerTest {
  [Fact]
  public async Task TestTreatiesOverTheWire() {
    await using var server = await TestServer.StartTempAsync();
    using var alice = await server.RegisterAsync("diplomacy_alice");
    using var bob = await server.RegisterAsync("diplomacy_bob");

    // Both Imperius so they begin with Organization and 5 stars; FogEnabled = false meets immediately.
    var gameId = await TestGames.StartMatchAsync([alice, bob], new() { FogEnabled = false });

    var initial = await alice.GetStateAsync(gameId);
    var turn = initial.Turn;
    turn.ShouldBe(1u);
    var aliceStars = initial.Players.Single(p => p.PlayerId == 1u).Stars;
    aliceStars.ShouldBe(5);

    // Establishing an embassy before researching diplomacy fails with TechLocked.
    var locked = await alice.RequestAsync<DiplomacyActionFailurePacket>(new DiplomacyActionPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TargetPlayerId = 2,
      Action = (byte)DiplomacyAction.EstablishEmbassy
    }, p => p.GameId == gameId);
    locked.Result.ShouldBe(GameActionResult.TechLocked);

    // Advance turns until Alice has at least 6 stars to research Strategy.
    while (aliceStars < 6) {
      turn = await TestGames.NextRoundAsync(gameId, turn, alice, bob);
      aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    }
    (await alice.RequestAsync<ResearchTechResponsePacket>(new ResearchTechPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TechId = TechIds.STRATEGY
    })).Result.ShouldBe(GameActionResult.Ok);
    await alice.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.TechId == TechIds.STRATEGY);

    // Advance turns until Alice has at least 7 stars to research Diplomacy.
    aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    while (aliceStars < 7) {
      turn = await TestGames.NextRoundAsync(gameId, turn, alice, bob);
      aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    }

    (await alice.RequestAsync<ResearchTechResponsePacket>(new ResearchTechPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TechId = TechIds.DIPLOMACY
    })).Result.ShouldBe(GameActionResult.Ok);
    await alice.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.TechId == TechIds.DIPLOMACY);

    // Advance turns until Alice can pay for an embassy.
    aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    while (aliceStars < Economy.EmbassyCost(0)) {
      turn = await TestGames.NextRoundAsync(gameId, turn, alice, bob);
      aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    }

    // Establish embassy.
    await alice.SendAsync(new DiplomacyActionPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TargetPlayerId = 2,
      Action = (byte)DiplomacyAction.EstablishEmbassy
    });
    var embassyAlice = await alice.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.EstablishEmbassy);
    var embassyBob = await bob.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.EstablishEmbassy);
    embassyAlice.PlayerId.ShouldBe(1u);
    embassyAlice.TargetPlayerId.ShouldBe(2u);
    embassyAlice.Update.Players.Single(p => p.PlayerId == 1u).Embassies.ShouldBe([2u]);
    embassyBob.Update.Players.Single(p => p.PlayerId == 1u).Embassies.ShouldBe([2u]);

    // Offer peace.
    await alice.SendAsync(new DiplomacyActionPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TargetPlayerId = 2,
      Action = (byte)DiplomacyAction.OfferPeace
    });
    var offerAlice = await alice.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.OfferPeace);
    var offerBob = await bob.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.OfferPeace);
    offerAlice.NewState.ShouldBe((byte)DiplomacyState.PeacePending);
    offerBob.NewState.ShouldBe((byte)DiplomacyState.PeacePending);
    offerBob.Update.Players.Single(p => p.PlayerId == 2u).PendingPeaceFrom.ShouldBe([1u]);

    // End Alice's turn; Bob accepts peace.
    (await alice.EndTurnAsync(gameId, turn)).Result.ShouldBe(GameActionResult.Ok);
    await alice.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.PlayerId == 2u && p.Turn == turn);
    await bob.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.PlayerId == 2u && p.Turn == turn);

    await bob.SendAsync(new DiplomacyActionPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TargetPlayerId = 1,
      Action = (byte)DiplomacyAction.AcceptPeace
    });
    var acceptAlice = await alice.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.AcceptPeace);
    var acceptBob = await bob.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.AcceptPeace);
    acceptAlice.NewState.ShouldBe((byte)DiplomacyState.Peace);
    acceptBob.NewState.ShouldBe((byte)DiplomacyState.Peace);
    acceptAlice.Update.Players.Single(p => p.PlayerId == 1u).PeaceAllies.ShouldBe([2u]);
    acceptAlice.Update.Players.Single(p => p.PlayerId == 2u).PeaceAllies.ShouldBe([1u]);

    // Bob breaks peace: state becomes War, embassies cleared, attack lock applied to Bob.
    await bob.SendAsync(new DiplomacyActionPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TargetPlayerId = 1,
      Action = (byte)DiplomacyAction.BreakPeace
    });
    var breakAlice = await alice.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.BreakPeace);
    var breakBob = await bob.ExpectAsync<DiplomacyActionSuccessPacket>(
      p => p.GameId == gameId && p.Action == (byte)DiplomacyAction.BreakPeace);
    breakAlice.NewState.ShouldBe((byte)DiplomacyState.War);
    breakBob.NewState.ShouldBe((byte)DiplomacyState.War);
    breakAlice.Update.Players.ShouldAllBe(p => p.Embassies.Count == 0);
    breakAlice.Update.Players.Single(p => p.PlayerId == 2u).AttackLockedTargets.ShouldBe([1u]);
    breakBob.Update.Players.Single(p => p.PlayerId == 2u).AttackLockedTargets.ShouldBe([1u]);
  }
}
