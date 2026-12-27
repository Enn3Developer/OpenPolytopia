namespace OpenPolytopia;

using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>Whoever only watches, live or two turns late.</summary>
public class SpectatorServerTest {
  private const uint WORLD_SIZE = TestGames.WORLD_SIZE;

  [Fact]
  public async Task TestWatchersSeeWhatTheyMayAndTouchNothing() {
    await using var server = await TestServer.StartTempAsync();
    using var a1 = await server.RegisterAsync("spec_a1");
    using var a2 = await server.RegisterAsync("spec_a2");
    using var b1 = await server.RegisterAsync("spec_b1");
    using var b2 = await server.RegisterAsync("spec_b2");
    using var c1 = await server.RegisterAsync("spec_c1");
    using var c2 = await server.RegisterAsync("spec_c2");
    using var spec = await server.RegisterAsync("spectator");

    var gameA = await TestGames.StartMatchAsync([a1, a2], new() { AllowSpectators = false });
    var gameB = await TestGames.StartMatchAsync([b1, b2], new());
    var gameC = await TestGames.StartMatchAsync([c1, c2], new() { SpectatorDelay = true });

    // Active games listing exposes B (live) and C (delayed), omits A.
    var active = await spec.RequestAsync<ActiveGamesPacket>(new GetActiveGamesPacket());
    active.Games.ShouldNotContain(g => g.GameId == gameA);
    active.Games.Single(g => g.GameId == gameB).SpectatorDelayed.ShouldBeFalse();
    active.Games.Single(g => g.GameId == gameC).SpectatorDelayed.ShouldBeTrue();

    // Disallowed game and active participant self-spectating are rejected.
    (await spec.RequestAsync<GameStatePacket>(new SpectateGamePacket { GameId = gameA }, p => p.GameId == gameA))
      .Result.ShouldBe(GameActionResult.SpectatorsNotAllowed);
    (await b1.RequestAsync<GameStatePacket>(new SpectateGamePacket { GameId = gameB }, p => p.GameId == gameB))
      .Result.ShouldBe(GameActionResult.SpectatorsNotAllowed);

    // Join live game B -> unmasked state with IsSpectator = true.
    var liveState = await spec.RequestAsync<GameStatePacket>(
      new SpectateGamePacket { GameId = gameB }, p => p.GameId == gameB);
    liveState.Result.ShouldBe(GameActionResult.Ok);
    liveState.IsSpectator.ShouldBeTrue();
    liveState.SpectatorDelayed.ShouldBeFalse();
    liveState.FogMask.ShouldBeEmpty();

    // Spectator mutations are blocked with NotInGame.
    (await spec.RequestAsync<EndTurnResponsePacket>(new EndTurnPacket { GameId = gameB, ExpectedTurn = 1 }))
      .Result.ShouldBe(GameActionResult.NotInGame);
    (await spec.RequestAsync<MoveTroopResponsePacket>(new MoveTroopPacket {
      GameId = gameB, ExpectedTurn = 1, From = new Vector2I(0, 0), To = new Vector2I(1, 0)
    })).Result.ShouldBe(GameActionResult.NotInGame);
    (await spec.RequestAsync<DiplomacyActionFailurePacket>(new DiplomacyActionPacket {
      GameId = gameB, ExpectedTurn = 1, TargetPlayerId = 2, Action = (byte)DiplomacyAction.OfferPeace
    }, p => p.GameId == gameB)).Result.ShouldBe(GameActionResult.NotInGame);

    // Live broadcast reaches spectator when P1 ends turn.
    (await b1.EndTurnAsync(gameB, 1)).Result.ShouldBe(GameActionResult.Ok);
    var liveTurn = await spec.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameB && p.PlayerId == 2u);
    liveTurn.Turn.ShouldBe(1u);

    // Stop spectating removes spectator from future broadcasts.
    (await spec.RequestAsync<MembershipResultPacket>(new StopSpectatePacket { GameId = gameB }, p => p.GameId == gameB))
      .Result.ShouldBe(GameActionResult.Ok);
    (await b2.EndTurnAsync(gameB, 1)).Result.ShouldBe(GameActionResult.Ok);
    await b1.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameB && p.Turn == 2u && p.PlayerId == 1u);
    await spec.ShouldNotHearAsync<TurnStartedPacket>(gameB, p => p.GameId == gameB);

    // Join delayed game C -> starts on turn 1 snapshot.
    var delayedInitial = await spec.RequestAsync<GameStatePacket>(
      new SpectateGamePacket { GameId = gameC }, p => p.GameId == gameC);
    delayedInitial.Result.ShouldBe(GameActionResult.Ok);
    delayedInitial.IsSpectator.ShouldBeTrue();
    delayedInitial.SpectatorDelayed.ShouldBeTrue();
    delayedInitial.Turn.ShouldBe(1u);

    // Find a valid move for c1's starting unit so we verify live troop moves don't leak either.
    var c1State = await c1.GetStateAsync(gameC);
    var c1Unit = c1State.TroopsOf(1u).First();
    Vector2I? movedTo = null;
    for (var dy = -1; dy <= 1 && movedTo == null; dy++) {
      for (var dx = -1; dx <= 1 && movedTo == null; dx++) {
        if (dx == 0 && dy == 0) continue;
        var candidate = c1Unit + new Vector2I(dx, dy);
        if ((uint)candidate.X >= WORLD_SIZE || (uint)candidate.Y >= WORLD_SIZE) continue;
        if (c1State.TroopAt(candidate).IsValid()) continue;
        var moveRes = await c1.RequestAsync<MoveTroopResponsePacket>(new MoveTroopPacket {
          GameId = gameC, ExpectedTurn = 1, From = c1Unit, To = candidate
        });
        if (moveRes.Result == GameActionResult.Ok) movedTo = candidate;
      }
    }
    movedTo.ShouldNotBeNull();
    await c1.ExpectAsync<TroopMovedPacket>(p => p.GameId == gameC && p.From == c1Unit && p.To == movedTo.Value);

    // Ending c1's turn on turn 1 must NOT leak move or turn packets to delayed spectator.
    (await c1.EndTurnAsync(gameC, 1)).Result.ShouldBe(GameActionResult.Ok);
    await c1.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameC && p.Turn == 1u && p.PlayerId == 2u);
    await c2.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameC && p.Turn == 1u && p.PlayerId == 2u);
    await spec.ShouldNotHearAsync<TroopMovedPacket>(gameC, p => p.GameId == gameC);
    await spec.ShouldNotHearAsync<TurnStartedPacket>(gameC, p => p.GameId == gameC);

    // Finish Turn 1 -> Turn 2, Turn 2 -> Turn 3, Turn 3 -> Turn 4.
    (await c2.EndTurnAsync(gameC, 1)).Result.ShouldBe(GameActionResult.Ok);
    await c1.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameC && p.Turn == 2u && p.PlayerId == 1u);
    await c2.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameC && p.Turn == 2u && p.PlayerId == 1u);
    await TestGames.NextRoundAsync(gameC, 2u, c1, c2);
    await TestGames.NextRoundAsync(gameC, 3u, c1, c2);

    // At Turn 4, delayed spectator receives the Turn 2 snapshot (strictly 2 turns behind).
    var delayedSnapshot = await spec.ExpectAsync<GameStatePacket>(
      p => p.GameId == gameC && p.IsSpectator && p.SpectatorDelayed && p.Turn == 2u);
    delayedSnapshot.Turn.ShouldBe(2u);
    delayedSnapshot.SpectatorDelayed.ShouldBeTrue();
    delayedSnapshot.IsSpectator.ShouldBeTrue();
  }
}
