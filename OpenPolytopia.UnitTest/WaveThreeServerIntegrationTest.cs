namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

public class WaveThreeServerIntegrationTest {
  private const uint WORLD_SIZE = TestGames.WORLD_SIZE;
  private static readonly TimeSpan START_TIMEOUT = TimeSpan.FromSeconds(60);
  private static readonly TimeSpan NO_PACKET_TIMEOUT = TimeSpan.FromMilliseconds(350);

  private static async Task<ulong> StartCustomGameAsync(
    TestClient[] players,
    uint[]? tribes = null,
    byte[]? teams = null,
    int mapSeed = 0,
    byte tribeDraftMode = 0,
    bool fogEnabled = true,
    bool allowSpectators = true,
    bool spectatorDelay = false,
    uint timerMode = 1) {
    var created = await players[0].RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = (uint)players.Length,
      WorldSize = WORLD_SIZE,
      Tribe = tribes?[0] ?? 0u,
      TimerMode = timerMode,
      MapSeed = mapSeed,
      TribeDraftMode = tribeDraftMode,
      FogEnabled = fogEnabled,
      AllowSpectators = allowSpectators,
      SpectatorDelay = spectatorDelay,
      TeamId = teams?[0] ?? 0
    });
    created.Result.ShouldBe(LobbyActionResult.Ok);

    for (var i = 1; i < players.Length; i++) {
      var joined = await players[i].RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
        LobbyId = created.LobbyId,
        Tribe = tribes?[i] ?? 0u,
        TeamId = teams?[i] ?? 0
      });
      joined.Result.ShouldBe(LobbyActionResult.Ok);
    }

    foreach (var player in players) {
      var ready = await player.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket {
        LobbyId = created.LobbyId,
        Ready = true
      });
      ready.Result.ShouldBe(LobbyActionResult.Ok);
    }

    foreach (var player in players) {
      await player.ExpectAsync<GameStartedPacket>(p => p.LobbyId == created.LobbyId, START_TIMEOUT);
      await player.ExpectAsync<GameStatePacket>(p => p.GameId == created.LobbyId, START_TIMEOUT);
    }
    return created.LobbyId;
  }

  private static async Task<uint> AdvanceFullTurnAsync(ulong gameId, uint currentTurn, params TestClient[] turnOrder) {
    uint nextTurn = currentTurn;
    for (var i = 0; i < turnOrder.Length; i++) {
      var end = await turnOrder[i].EndTurnAsync(gameId, currentTurn);
      end.Result.ShouldBe(GameActionResult.Ok);
      var expectedNextPlayer = (uint)((i + 1) % turnOrder.Length + 1);
      var turnPacket = await turnOrder[0].ExpectAsync<TurnStartedPacket>(
        p => p.GameId == gameId && p.PlayerId == expectedNextPlayer &&
             (i < turnOrder.Length - 1 ? p.Turn == currentTurn : p.Turn == currentTurn + 1));
      foreach (var other in turnOrder[1..]) {
        await other.ExpectAsync<TurnStartedPacket>(
          p => p.GameId == gameId && p.Turn == turnPacket.Turn && p.PlayerId == turnPacket.PlayerId);
      }
      nextTurn = turnPacket.Turn;
    }
    return nextTurn;
  }

  [Fact]
  public async Task TestCustomLobbyDraftModesSeedAndSetTeamOverTcp() {
    await using var server = await TestServer.StartTempAsync();
    using var host = await server.RegisterAsync("host");
    using var guest = await server.RegisterAsync("guest");

    var uniqueCreated = await host.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 2,
      WorldSize = WORLD_SIZE,
      Tribe = (uint)TribeType.Imperius,
      TimerMode = 1,
      MapSeed = 1337,
      TribeDraftMode = 1,
      FogEnabled = false,
      AllowSpectators = true,
      SpectatorDelay = false,
      TeamId = 1
    });
    uniqueCreated.Result.ShouldBe(LobbyActionResult.Ok);
    var uniqueLobbyUpdate = await host.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == uniqueCreated.LobbyId);
    uniqueLobbyUpdate.Lobby.MapSeed.ShouldBe(1337);
    uniqueLobbyUpdate.Lobby.TribeDraftMode.ShouldBe((byte)1);
    uniqueLobbyUpdate.Lobby.FogEnabled.ShouldBeFalse();
    uniqueLobbyUpdate.Lobby.AllowSpectators.ShouldBeTrue();
    uniqueLobbyUpdate.Lobby.SpectatorDelay.ShouldBeFalse();
    uniqueLobbyUpdate.Lobby[host.AccountId]!.TeamId.ShouldBe((byte)1);

    // Duplicate tribe rejected in UniqueOnly draft mode.
    (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
      LobbyId = uniqueCreated.LobbyId,
      Tribe = (uint)TribeType.Imperius,
      TeamId = 2
    })).Result.ShouldBe(LobbyActionResult.TribeTaken);

    // Distinct tribe succeeds.
    (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
      LobbyId = uniqueCreated.LobbyId,
      Tribe = (uint)TribeType.Bardur,
      TeamId = 2
    })).Result.ShouldBe(LobbyActionResult.Ok);

    // Nobody has to leave to change their mind about the tribe, as long as nobody else has it.
    (await guest.RequestAsync<SetTribeResponsePacket>(new SetTribePacket {
      LobbyId = uniqueCreated.LobbyId, Tribe = (uint)TribeType.Imperius
    })).Result.ShouldBe(LobbyActionResult.TribeTaken);
    (await guest.RequestAsync<SetTribeResponsePacket>(new SetTribePacket {
      LobbyId = uniqueCreated.LobbyId, Tribe = 99
    })).Result.ShouldBe(LobbyActionResult.InvalidParameters);
    (await guest.RequestAsync<SetTribeResponsePacket>(new SetTribePacket {
      LobbyId = uniqueCreated.LobbyId, Tribe = (uint)TribeType.Oumaji
    })).Result.ShouldBe(LobbyActionResult.Ok);
    await host.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == uniqueCreated.LobbyId &&
                                                    p.Lobby[guest.AccountId]?.Tribe == (uint)TribeType.Oumaji);

    // Valid SetTeam succeeds and broadcasts updated lobby state.
    (await guest.RequestAsync<SetTeamResponsePacket>(new SetTeamPacket {
      LobbyId = uniqueCreated.LobbyId,
      TeamId = 3
    })).Result.ShouldBe(LobbyActionResult.Ok);
    var hostSawTeam = await host.ExpectAsync<LobbyUpdatedPacket>(
      p => p.Lobby.Id == uniqueCreated.LobbyId && p.Lobby[guest.AccountId]?.TeamId == 3);
    var guestSawTeam = await guest.ExpectAsync<LobbyUpdatedPacket>(
      p => p.Lobby.Id == uniqueCreated.LobbyId && p.Lobby[guest.AccountId]?.TeamId == 3);
    hostSawTeam.Lobby[guest.AccountId]!.TeamId.ShouldBe((byte)3);
    guestSawTeam.Lobby[guest.AccountId]!.TeamId.ShouldBe((byte)3);

    // Invalid team rejected.
    (await guest.RequestAsync<SetTeamResponsePacket>(new SetTeamPacket {
      LobbyId = uniqueCreated.LobbyId,
      TeamId = 5
    })).Result.ShouldBe(LobbyActionResult.InvalidParameters);

    // MirrorMatch forces joining player's tribe to match the host's tribe.
    var mirrorCreated = await host.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 2,
      WorldSize = WORLD_SIZE,
      Tribe = (uint)TribeType.Bardur,
      TimerMode = 1,
      TribeDraftMode = 2,
      FogEnabled = false
    });
    mirrorCreated.Result.ShouldBe(LobbyActionResult.Ok);
    (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
      LobbyId = mirrorCreated.LobbyId,
      Tribe = (uint)TribeType.Imperius
    })).Result.ShouldBe(LobbyActionResult.Ok);
    var mirrorLobby = await host.ExpectAsync<LobbyUpdatedPacket>(
      p => p.Lobby.Id == mirrorCreated.LobbyId && p.Lobby.PlayersCount == 2);
    mirrorLobby.Lobby[guest.AccountId]!.Tribe.ShouldBe((uint)TribeType.Bardur);

    // In a mirror match the host picks for everybody.
    (await guest.RequestAsync<SetTribeResponsePacket>(new SetTribePacket {
      LobbyId = mirrorCreated.LobbyId, Tribe = (uint)TribeType.Vengir
    })).Result.ShouldBe(LobbyActionResult.InvalidParameters);
    (await host.RequestAsync<SetTribeResponsePacket>(new SetTribePacket {
      LobbyId = mirrorCreated.LobbyId, Tribe = (uint)TribeType.Vengir
    })).Result.ShouldBe(LobbyActionResult.Ok);
    await guest.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == mirrorCreated.LobbyId &&
                                                     p.Lobby.Players.All(x => x.Tribe == (uint)TribeType.Vengir));

    // Deterministic MapSeed produces identical Tiles arrays across two separate games.
    using var p1 = await server.RegisterAsync("seed_one");
    using var p2 = await server.RegisterAsync("seed_two");
    using var p3 = await server.RegisterAsync("seed_three");
    using var p4 = await server.RegisterAsync("seed_four");

    var gameOne = await StartCustomGameAsync([p1, p2], mapSeed: 1337, fogEnabled: false);
    var gameTwo = await StartCustomGameAsync([p3, p4], mapSeed: 1337, fogEnabled: false);
    var stateOne = await p1.GetStateAsync(gameOne);
    var stateTwo = await p3.GetStateAsync(gameTwo);
    stateOne.Result.ShouldBe(GameActionResult.Ok);
    stateTwo.Result.ShouldBe(GameActionResult.Ok);
    stateOne.Tiles.ShouldBe(stateTwo.Tiles);
  }

  [Fact]
  public async Task TestDiplomacyOverTcp() {
    await using var server = await TestServer.StartTempAsync();
    using var alice = await server.RegisterAsync("diplomacy_alice");
    using var bob = await server.RegisterAsync("diplomacy_bob");

    // Both Imperius so they begin with Organization and 5 stars; FogEnabled = false meets immediately.
    var gameId = await StartCustomGameAsync(
      [alice, bob],
      tribes: [(uint)TribeType.Imperius, (uint)TribeType.Imperius],
      fogEnabled: false);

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
      turn = await AdvanceFullTurnAsync(gameId, turn, alice, bob);
      aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    }
    (await alice.RequestAsync<ResearchTechResponsePacket>(new ResearchTechPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TechId = "strategy"
    })).Result.ShouldBe(GameActionResult.Ok);
    await alice.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.TechId == "strategy");
    await bob.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.TechId == "strategy");

    // Advance turns until Alice has at least 7 stars to research Diplomacy.
    aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    while (aliceStars < 7) {
      turn = await AdvanceFullTurnAsync(gameId, turn, alice, bob);
      aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    }

    (await alice.RequestAsync<ResearchTechResponsePacket>(new ResearchTechPacket {
      GameId = gameId,
      ExpectedTurn = turn,
      TechId = "diplomacy"
    })).Result.ShouldBe(GameActionResult.Ok);
    await alice.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.TechId == "diplomacy");
    await bob.ExpectAsync<TechResearchedPacket>(p => p.GameId == gameId && p.TechId == "diplomacy");

    // Advance turns until Alice has at least 5 stars to establish an embassy.
    aliceStars = (await alice.GetStateAsync(gameId)).Players.Single(p => p.PlayerId == 1u).Stars;
    while (aliceStars < 5) {
      turn = await AdvanceFullTurnAsync(gameId, turn, alice, bob);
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

  [Fact]
  public async Task TestTeamSharedFogAndCloakStealthOverTcp() {
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("fog_one");
    using var p2 = await server.RegisterAsync("fog_two");
    using var p3 = await server.RegisterAsync("fog_three");

    var gameId = await StartCustomGameAsync(
      [p1, p2, p3],
      teams: [1, 1, 2],
      mapSeed: 2025,
      fogEnabled: true);

    var s1 = await p1.GetStateAsync(gameId);
    var s2 = await p2.GetStateAsync(gameId);
    var s3 = await p3.GetStateAsync(gameId);

    s1.FogEnabled.ShouldBeTrue();
    s1.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)1, (byte)2]);
    s2.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)1, (byte)2]);
    s3.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)1, (byte)2]);

    // Teammates share identical fog masks and can see each other's starting positions.
    s1.FogMask.ShouldBe(s2.FogMask);
    var p1Start = s1.TroopsOf(1u).First();
    var p2Start = s2.TroopsOf(2u).First();
    var p3Start = s3.TroopsOf(3u).First();
    var p1Idx = (uint)((p1Start.Y * (int)WORLD_SIZE) + p1Start.X);
    var p2Idx = (uint)((p2Start.Y * (int)WORLD_SIZE) + p2Start.X);
    var p3Idx = (uint)((p3Start.Y * (int)WORLD_SIZE) + p3Start.X);

    s1.IsTileExplored(p2Idx).ShouldBeTrue();
    s2.IsTileExplored(p1Idx).ShouldBeTrue();
    s1.TroopAt(p2Start).Player.ShouldBe(2u);
    s2.TroopAt(p1Start).Player.ShouldBe(1u);

    // Enemy team 2 does not share team 1's fog.
    s3.FogMask.ShouldNotBe(s1.FogMask);
    var hiddenFromP3 = Enumerable.Range(0, (int)(WORLD_SIZE * WORLD_SIZE))
      .Select(i => (uint)i)
      .FirstOrDefault(i => s1.IsTileExplored(i) && !s3.IsTileExplored(i), uint.MaxValue);
    hiddenFromP3.ShouldNotBe(uint.MaxValue);
    s3.IsTileExplored(p3Idx).ShouldBeTrue();

    // Direct GameSession Cloak stealth masking check (BuildState + FilterUpdateFor).
    var gameManager = new GameManager();
    var session = await gameManager.CreateGameAsync(new LobbyData {
      Id = 42,
      MaxPlayers = 3,
      WorldSize = WORLD_SIZE,
      FogEnabled = true,
      Players = [
        new() { PlayerId = 10, Name = "One", Tribe = 0, TeamId = 1 },
        new() { PlayerId = 11, Name = "Two", Tribe = 0, TeamId = 1 },
        new() { PlayerId = 12, Name = "Three", Tribe = 0, TeamId = 2 }
      ]
    }, GameData.LoadEmbedded(), seed: 4096);

    var team1Units = session.Game.Troops.Troops()
      .Where(e => e.Troop.Player is 1u or 2u)
      .Select(e => session.Game.Grid.IndexToGridPosition(e.Index))
      .ToList();

    // Choose three horizontal tiles far (>2 Chebyshev) from all existing team 1 units.
    Vector2I cloakPos = default;
    Vector2I nearPos = default;
    Vector2I farPos = default;
    var foundTriple = false;
    for (var y = 0; y < (int)WORLD_SIZE && !foundTriple; y++) {
      for (var x = 0; x < (int)WORLD_SIZE - 2 && !foundTriple; x++) {
        var c = new Vector2I(x, y);
        var n = new Vector2I(x + 1, y);
        var f = new Vector2I(x + 2, y);
        if (session.Game.Troops[c].IsValid() || session.Game.Troops[n].IsValid() || session.Game.Troops[f].IsValid())
          continue;
        if (team1Units.Any(u => Math.Max(Math.Abs(u.X - c.X), Math.Abs(u.Y - c.Y)) <= 2))
          continue;
        if (team1Units.Any(u => Math.Max(Math.Abs(u.X - n.X), Math.Abs(u.Y - n.Y)) <= 1))
          continue;
        cloakPos = c;
        nearPos = n;
        farPos = f;
        foundTriple = true;
      }
    }
    foundTriple.ShouldBeTrue();

    // Normalize the three tiles to empty Field terrain and mark them explored by player 1.
    foreach (var pos in new[] { cloakPos, nearPos, farPos }) {
      session.Game.Grid.ModifyTile(pos, (ref Tile t) => {
        t.Kind = TileKind.Field;
        t.Modifier = 0;
        t.Building = 0;
        t.Ruin = false;
      });
      session.Game.Players[0].ExploredTiles.Add(session.Game.Grid.GridPositionToIndex(pos));
    }

    var cloakIdx = session.Game.Grid.GridPositionToIndex(cloakPos);
    session.Game.Players[2].ExploredTiles.Add(cloakIdx);
    session.Game.Troops.SpawnTroop(cloakPos, 3u, 0u, TroopType.Cloak);
    session.Game.Troops.SpawnTroop(farPos, 1u, 0u, TroopType.Warrior);
    session.TakeUpdate();

    // Far (>2 tiles from team 1): masked for both player 1 and teammate player 2, visible to owner player 3.
    var p1Hidden = session.BuildState(1);
    var p2Hidden = session.BuildState(2);
    var p3Owner = session.BuildState(3);
    p1Hidden.Troops[cloakIdx].ShouldBe(0u);
    p2Hidden.Troops[cloakIdx].ShouldBe(0u);
    var ownerCloak = new TroopData { Raw = p3Owner.Troops[cloakIdx] };
    ownerCloak.IsValid().ShouldBeTrue();
    ownerCloak.Type.ShouldBe(TroopType.Cloak);

    // Move friendly unit adjacent (distance 1) to enemy Cloak -> revealed in FilterUpdateFor and BuildState.
    session.Game.MoveTroop(1, farPos, nearPos).ShouldBe(GameActionResult.Ok);
    var revealUpdate = session.FilterUpdateFor(1, session.TakeUpdate());
    revealUpdate.Tiles.ShouldContain(t => t.Index == cloakIdx && new TroopData { Raw = t.Troop }.Type == TroopType.Cloak);
    new TroopData { Raw = session.BuildState(1).Troops[cloakIdx] }.Type.ShouldBe(TroopType.Cloak);

    // Move friendly unit back away (distance 2) -> re-masked back to 0u in FilterUpdateFor.
    session.Game.Troops.ModifyTroop(nearPos, (ref TroopData d) => d.Moved = false);
    session.Game.MoveTroop(1, nearPos, farPos).ShouldBe(GameActionResult.Ok);
    var hideUpdate = session.FilterUpdateFor(1, session.TakeUpdate());
    hideUpdate.Tiles.ShouldContain(t => t.Index == cloakIdx && t.Troop == 0u);
    session.BuildState(1).Troops[cloakIdx].ShouldBe(0u);
  }

  [Fact]
  public async Task TestSpectatorLiveDelayedListingAndMutationBlockingOverTcp() {
    await using var server = await TestServer.StartTempAsync();
    using var a1 = await server.RegisterAsync("spec_a1");
    using var a2 = await server.RegisterAsync("spec_a2");
    using var b1 = await server.RegisterAsync("spec_b1");
    using var b2 = await server.RegisterAsync("spec_b2");
    using var c1 = await server.RegisterAsync("spec_c1");
    using var c2 = await server.RegisterAsync("spec_c2");
    using var spec = await server.RegisterAsync("spectator");

    var gameA = await StartCustomGameAsync([a1, a2], fogEnabled: true, allowSpectators: false, spectatorDelay: false);
    var gameB = await StartCustomGameAsync([b1, b2], fogEnabled: true, allowSpectators: true, spectatorDelay: false);
    var gameC = await StartCustomGameAsync([c1, c2], fogEnabled: true, allowSpectators: true, spectatorDelay: true);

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
    (await spec.TryReceiveAsync<TurnStartedPacket>(p => p.GameId == gameB, NO_PACKET_TIMEOUT)).ShouldBeNull();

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
    (await spec.TryReceiveAsync<TroopMovedPacket>(p => p.GameId == gameC, NO_PACKET_TIMEOUT)).ShouldBeNull();
    (await spec.TryReceiveAsync<TurnStartedPacket>(p => p.GameId == gameC, NO_PACKET_TIMEOUT)).ShouldBeNull();

    // Finish Turn 1 -> Turn 2, Turn 2 -> Turn 3, Turn 3 -> Turn 4.
    (await c2.EndTurnAsync(gameC, 1)).Result.ShouldBe(GameActionResult.Ok);
    await c1.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameC && p.Turn == 2u && p.PlayerId == 1u);
    await c2.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameC && p.Turn == 2u && p.PlayerId == 1u);
    await AdvanceFullTurnAsync(gameC, 2u, c1, c2);
    await AdvanceFullTurnAsync(gameC, 3u, c1, c2);

    // At Turn 4, delayed spectator receives the Turn 2 snapshot (strictly 2 turns behind).
    var delayedSnapshot = await spec.ExpectAsync<GameStatePacket>(
      p => p.GameId == gameC && p.IsSpectator && p.SpectatorDelayed && p.Turn == 2u);
    delayedSnapshot.Turn.ShouldBe(2u);
    delayedSnapshot.SpectatorDelayed.ShouldBeTrue();
    delayedSnapshot.IsSpectator.ShouldBeTrue();
  }

  /// <summary>Without clouds everybody can see the tile: that's not a reason to tell the others where one is going.</summary>
  [Fact]
  public async Task TestPointingAtATileIsOnlyForTheTeam() {
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("finger_one");
    using var p2 = await server.RegisterAsync("finger_two");
    using var p3 = await server.RegisterAsync("finger_three");
    var gameId = await StartCustomGameAsync([p1, p2, p3], teams: [1, 1, 2], mapSeed: 7777, fogEnabled: false);
    var target = (await p3.GetStateAsync(gameId)).TroopsOf(3u).First();

    await p1.SendAsync(new MapPingPacket { GameId = gameId, Tile = target, PingKind = 1 });
    await p1.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == target);
    await p2.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == target);
    await p3.SendAsync(new MapPingPacket { GameId = gameId, Tile = target, PingKind = 2 });
    // The first one that arrives is their own.
    (await p3.ExpectAsync<MapPingPacket>(p => p.GameId == gameId)).SenderId.ShouldBe(3u);
    (await p1.TryReceiveAsync<MapPingPacket>(p => p.GameId == gameId, NO_PACKET_TIMEOUT)).ShouldBeNull();
  }

  [Fact]
  public async Task TestMapPingUnexploredTileGuardAndTeamFogOverTcp() {
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("ping_one");
    using var p2 = await server.RegisterAsync("ping_two");
    using var p3 = await server.RegisterAsync("ping_three");

    var gameId = await StartCustomGameAsync(
      [p1, p2, p3],
      teams: [1, 1, 2],
      mapSeed: 7777,
      fogEnabled: true);

    var s1 = await p1.GetStateAsync(gameId);
    var s2 = await p2.GetStateAsync(gameId);
    var s3 = await p3.GetStateAsync(gameId);

    var p1Cap = s1.TroopsOf(1u).First();
    var p2Cap = s2.TroopsOf(2u).First();
    var p3Cap = s3.TroopsOf(3u).First();
    var p2CapIdx = (uint)((p2Cap.Y * (int)WORLD_SIZE) + p2Cap.X);
    var p3CapIdx = (uint)((p3Cap.Y * (int)WORLD_SIZE) + p3Cap.X);

    // Verify fixture prerequisites: team 1 sees P2's capital but not P3's; P3 does not see P2's.
    s1.IsTileExplored(p3CapIdx).ShouldBeFalse();
    s2.IsTileExplored(p3CapIdx).ShouldBeFalse();
    s1.IsTileExplored(p2CapIdx).ShouldBeTrue();
    s3.IsTileExplored(p2CapIdx).ShouldBeFalse();
    s1.IsTileExplored((uint)((p1Cap.Y * (int)WORLD_SIZE) + p1Cap.X)).ShouldBeTrue();

    // Ping on P3's unexplored capital must be dropped for everyone.
    await p1.SendAsync(new MapPingPacket { GameId = gameId, Tile = p3Cap, PingKind = 1 });
    (await p1.TryReceiveAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p3Cap, NO_PACKET_TIMEOUT)).ShouldBeNull();
    (await p2.TryReceiveAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p3Cap, NO_PACKET_TIMEOUT)).ShouldBeNull();
    (await p3.TryReceiveAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p3Cap, NO_PACKET_TIMEOUT)).ShouldBeNull();

    // Ping on P2's capital (visible to P1 via shared team fog) reaches P1 and P2, not P3.
    await p1.SendAsync(new MapPingPacket { GameId = gameId, Tile = p2Cap, PingKind = 2 });
    var p1Ping = await p1.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p2Cap);
    var p2Ping = await p2.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p2Cap);
    p1Ping.SenderId.ShouldBe(1u);
    p1Ping.PingKind.ShouldBe(2u);
    p2Ping.SenderId.ShouldBe(1u);
    p2Ping.PingKind.ShouldBe(2u);
    (await p3.TryReceiveAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p2Cap, NO_PACKET_TIMEOUT)).ShouldBeNull();
  }
}
