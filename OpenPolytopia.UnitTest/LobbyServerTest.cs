namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>A table over the wire: what people agree on, who sits where, and the bots.</summary>
public class LobbyServerTest {
  private const uint WORLD_SIZE = TestGames.WORLD_SIZE;
  private static readonly TimeSpan START_TIMEOUT = TimeSpan.FromSeconds(60);

  [Fact]
  public async Task TestTribesAndTeamsAtATable() {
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
      Teams = 3,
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

    var gameOne = await TestGames.StartMatchAsync([p1, p2], new() { MapSeed = 1337, FogEnabled = false });
    var gameTwo = await TestGames.StartMatchAsync([p3, p4], new() { MapSeed = 1337, FogEnabled = false });
    var stateOne = await p1.GetStateAsync(gameOne);
    var stateTwo = await p3.GetStateAsync(gameTwo);
    stateOne.Result.ShouldBe(GameActionResult.Ok);
    stateTwo.Result.ShouldBe(GameActionResult.Ok);
    stateOne.Tiles.ShouldBe(stateTwo.Tiles);
  }

  [Fact]
  public async Task TestBotsComeAndGoAndPlayTheirTurns() {
    await using var server = await TestServer.StartTempAsync();
    using var host = await server.RegisterAsync("host");
    using var nonHost = await server.RegisterAsync("non_host");

    // 1. Create a 3-player Daily UniqueOnly lobby with Imperius.
    var firstLobby = await host.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 3,
      WorldSize = WORLD_SIZE,
      Tribe = (uint)TribeType.Imperius,
      TimerMode = 1,
      TribeDraftMode = 1,
      FogEnabled = true
    });
    firstLobby.Result.ShouldBe(LobbyActionResult.Ok);
    await host.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == firstLobby.LobbyId);

    // Non-host cannot add a bot.
    var rejectedAdd = await nonHost.RequestAsync<BotActionResponsePacket>(new AddBotPacket {
      LobbyId = firstLobby.LobbyId,
      Difficulty = 2,
      Tribe = uint.MaxValue
    });
    rejectedAdd.Result.ShouldBe(LobbyActionResult.InvalidParameters);

    // Host adds a Normal bot with random unique tribe.
    var added = await host.RequestAsync<BotActionResponsePacket>(new AddBotPacket {
      LobbyId = firstLobby.LobbyId,
      Difficulty = 2,
      Tribe = uint.MaxValue
    });
    added.Result.ShouldBe(LobbyActionResult.Ok);
    added.BotSlotId.ShouldBeGreaterThanOrEqualTo(LobbyManager.BOT_ID_BASE);

    var afterAdd = await host.ExpectAsync<LobbyUpdatedPacket>(
      p => p.Lobby.Id == firstLobby.LobbyId && p.Lobby[added.BotSlotId] != null);
    var botSlot = afterAdd.Lobby[added.BotSlotId].ShouldNotBeNull();
    botSlot.IsBot.ShouldBeTrue();
    botSlot.BotDifficulty.ShouldBe((byte)2);
    botSlot.Ready.ShouldBeTrue();
    BotCast.Names.ShouldContain(botSlot.Name);
    botSlot.Tribe.ShouldNotBe((uint)TribeType.Imperius);

    // Host removes the bot.
    var removed = await host.RequestAsync<BotActionResponsePacket>(new RemoveBotPacket {
      LobbyId = firstLobby.LobbyId,
      BotSlotId = added.BotSlotId
    });
    removed.Result.ShouldBe(LobbyActionResult.Ok);
    await host.ExpectAsync<LobbyUpdatedPacket>(
      p => p.Lobby.Id == firstLobby.LobbyId && p.Lobby[added.BotSlotId] == null);

    // Leave the first lobby cleanly before starting the 2-player bot game.
    (await host.RequestAsync<LeaveLobbyResponsePacket>(new LeaveLobbyPacket {
      LobbyId = firstLobby.LobbyId
    })).Result.ShouldBe(LobbyActionResult.Ok);

    // 2. Create a 2-player Daily lobby with fog enabled, add a Normal bot, and ready up to start.
    var botLobby = await host.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 2,
      WorldSize = WORLD_SIZE,
      Tribe = (uint)TribeType.Imperius,
      TimerMode = 1,
      FogEnabled = true
    });
    botLobby.Result.ShouldBe(LobbyActionResult.Ok);

    var addBot2 = await host.RequestAsync<BotActionResponsePacket>(new AddBotPacket {
      LobbyId = botLobby.LobbyId,
      Difficulty = 2,
      Tribe = uint.MaxValue
    });
    addBot2.Result.ShouldBe(LobbyActionResult.Ok);

    (await host.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket {
      LobbyId = botLobby.LobbyId,
      Ready = true
    })).Result.ShouldBe(LobbyActionResult.Ok);

    var started = await host.ExpectAsync<GameStartedPacket>(p => p.LobbyId == botLobby.LobbyId, START_TIMEOUT);
    started.Players.Count.ShouldBe(2);

    var state = await host.ExpectAsync<GameStatePacket>(p => p.GameId == botLobby.LobbyId, START_TIMEOUT);
    var player2 = state.Players.Single(p => p.PlayerId == 2);
    player2.IsBot.ShouldBeTrue();
    player2.BotDifficulty.ShouldBe((byte)2);

    var cells = (int)(state.WorldSize * state.WorldSize);
    state.TileOverlays.Length.ShouldBe(cells);
    state.TroopStatuses.Length.ShouldBe(cells);

    // Host ends Turn 1 -> Bot plays Turn 1 autonomously over TCP and hands Turn 2 back to Player 1.
    var endTurn1 = await host.EndTurnAsync(botLobby.LobbyId, 1);
    endTurn1.Result.ShouldBe(GameActionResult.Ok);

    var turn2 = await host.ExpectAsync<TurnStartedPacket>(
      p => p.GameId == botLobby.LobbyId && p.Turn == 2 && p.PlayerId == 1,
      TimeSpan.FromSeconds(30));
    turn2.Turn.ShouldBe(2u);
    turn2.PlayerId.ShouldBe(1u);
  }

  [Fact]
  public async Task TestTheMatchIsPlayedByTheRulesOfTheTable() {
    await using var server = await TestServer.StartTempAsync();
    using var host = await server.RegisterAsync("mode_host");
    using var guest = await server.RegisterAsync("mode_guest");
    var created = await host.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 2,
      WorldSize = TestGames.WORLD_SIZE,
      Tribe = (uint)TribeType.Elyrion,
      TimerMode = 1,
      GameMode = (uint)GameMode.Glory,
      MapType = (uint)MapType.Lakes,
    });
    created.Result.ShouldBe(LobbyActionResult.Ok);
    var lobby = (await host.GetLobbiesAsync()).Lobbies.Single(l => l.Id == created.LobbyId);
    lobby.GameMode.ShouldBe((uint)GameMode.Glory);
    lobby.MapType.ShouldBe((uint)MapType.Lakes);

    (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
      LobbyId = created.LobbyId, Tribe = (uint)TribeType.Imperius
    })).Result.ShouldBe(LobbyActionResult.Ok);
    (await host.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = created.LobbyId, Ready = true }))
      .Result.ShouldBe(LobbyActionResult.Ok);
    (await guest.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = created.LobbyId, Ready = true }))
      .Result.ShouldBe(LobbyActionResult.Ok);

    var timeout = TimeSpan.FromSeconds(60);
    await host.ExpectAsync<GameStartedPacket>(p => p.LobbyId == created.LobbyId, timeout);
    var state = await host.ExpectAsync<GameStatePacket>(p => p.GameId == created.LobbyId, timeout);
    state.Result.ShouldBe(GameActionResult.Ok);
    state.Over.ShouldBeFalse();
  }
}
