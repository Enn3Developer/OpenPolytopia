// cspell:words AUTOINCREMENT elo ffa rcode rdata srv
namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Microsoft.Data.Sqlite;
using Server;
using Shouldly;

public class WaveFourServerIntegrationTest {
  private const uint WORLD_SIZE = TestGames.WORLD_SIZE;
  private static readonly TimeSpan START_TIMEOUT = TimeSpan.FromSeconds(60);

  private static async Task<ulong> StartFogGameAsync(TestClient p1, TestClient p2, uint timerMode = 1) {
    var created = await p1.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket {
      MaxPlayers = 2,
      WorldSize = WORLD_SIZE,
      Tribe = (uint)TribeType.Imperius,
      TimerMode = timerMode,
      FogEnabled = true
    });
    created.Result.ShouldBe(LobbyActionResult.Ok);

    var joined = await p2.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket {
      LobbyId = created.LobbyId,
      Tribe = (uint)TribeType.Bardur
    });
    joined.Result.ShouldBe(LobbyActionResult.Ok);

    foreach (var player in new[] { p1, p2 }) {
      var ready = await player.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket {
        LobbyId = created.LobbyId,
        Ready = true
      });
      ready.Result.ShouldBe(LobbyActionResult.Ok);
    }

    foreach (var player in new[] { p1, p2 }) {
      await player.ExpectAsync<GameStartedPacket>(p => p.LobbyId == created.LobbyId, START_TIMEOUT);
      await player.ExpectAsync<GameStatePacket>(p => p.GameId == created.LobbyId, START_TIMEOUT);
    }
    return created.LobbyId;
  }

  private static async Task<uint> AdvanceFullTurnAsync(ulong gameId, uint currentTurn, TestClient p1, TestClient p2) {
    var end1 = await p1.EndTurnAsync(gameId, currentTurn);
    end1.Result.ShouldBe(GameActionResult.Ok);
    await p1.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.Turn == currentTurn && p.PlayerId == 2);
    await p2.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.Turn == currentTurn && p.PlayerId == 2);

    var end2 = await p2.EndTurnAsync(gameId, currentTurn);
    end2.Result.ShouldBe(GameActionResult.Ok);
    var nextTurn = currentTurn + 1;
    await p1.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.Turn == nextTurn && p.PlayerId == 1);
    await p2.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && p.Turn == nextTurn && p.PlayerId == 1);
    return nextTurn;
  }

  [Fact]
  public async Task TestBotLobbyAddRemoveDraftModesAndAutonomousTurnOverTcp() {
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

    // 3. Direct BotBrain fog-honesty check: bot must NOT attack a hidden enemy Cloak.
    await VerifyBotDoesNotAttackHiddenCloakAsync();
  }

  private static async Task VerifyBotDoesNotAttackHiddenCloakAsync() {
    const uint size = 16;
    var lobby = new LobbyData {
      Id = 42,
      MaxPlayers = 2,
      WorldSize = size,
      TimerMode = 1,
      FogEnabled = true,
      Players = [
        new LobbyPlayerData { PlayerId = 1, Name = "Human", Tribe = (uint)TribeType.Imperius, Ready = true },
        new LobbyPlayerData {
          PlayerId = LobbyManager.BOT_ID_BASE | 1u, Name = "Bot (Hard)", Tribe = (uint)TribeType.Bardur,
          Ready = true, IsBot = true, BotDifficulty = 3
        }
      ]
    };

    var manager = new GameManager();
    var session = await manager.CreateGameAsync(lobby, Field.Data, seed: 2026);
    var game = session.Game;

    // Place a hidden enemy Cloak far from all bot units and a bot Catapult at distance 2 on a Mountain
    // (so the Cloak tile IS inside the bot's visible set and Catapult attack range, yet remains hidden).
    var botUnits = game.Troops.Troops()
      .Where(t => t.Troop.IsValid() && t.Troop.Player == 2u)
      .Select(t => game.Grid.IndexToGridPosition(t.Index))
      .ToList();

    Vector2I cloakPos = default;
    Vector2I catapultPos = default;
    var found = false;
    for (var y = 0; y < (int)size && !found; y++) {
      for (var x = 0; x + 2 < (int)size && !found; x++) {
        var c = new Vector2I(x, y);
        var m = new Vector2I(x + 2, y);
        if (game.Troops[c].IsValid() || game.Troops[m].IsValid()) continue;
        if (botUnits.Any(u => Math.Max(Math.Abs(u.X - c.X), Math.Abs(u.Y - c.Y)) <= 4)) continue;
        cloakPos = c;
        catapultPos = m;
        found = true;
      }
    }
    found.ShouldBeTrue();

    game.Grid.ModifyTile(cloakPos, (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Modifier = 0;
      t.Building = 0;
      t.Ruin = false;
      t.Owner = 0;
      t.City = 0;
    });
    game.Grid.ModifyTile(catapultPos, (ref Tile t) => {
      t.Kind = TileKind.Mountain;
      t.Modifier = 0;
      t.Building = 0;
      t.Ruin = false;
      t.Owner = 0;
      t.City = 0;
    });

    game.Troops.SpawnTroop(cloakPos, 1u, 0u, TroopType.Cloak);
    game.Troops.SpawnTroop(catapultPos, 2u, 0u, TroopType.Catapult);
    var cloakMaxHp = game.Troops[TroopType.Cloak].MaxHp;
    var cloakIdx = game.Grid.GridPositionToIndex(cloakPos);
    var catapultIdx = game.Grid.GridPositionToIndex(catapultPos);
    game.Players[0].ExploredTiles.Add(cloakIdx);
    game.Players[1].ExploredTiles.Add(cloakIdx);
    game.Players[1].ExploredTiles.Add(catapultIdx);

    // Advance from Player 1 to Player 2 (bot).
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.CurrentPlayer.ShouldBe(2);

    game.GetVisibleTiles(2).Contains(cloakIdx).ShouldBeTrue();
    game.IsTroopHiddenFrom(2, cloakPos).ShouldBeTrue();

    var fights = new BotMatch(session, 123).OneTurn().Select(move => move.Story).OfType<CombatPacket>().ToList();
    fights.ShouldNotContain(fight => fight.Target == cloakPos);
    var cloakAfter = game.Troops[cloakPos];
    cloakAfter.IsValid().ShouldBeTrue();
    cloakAfter.Player.ShouldBe(1u);
    cloakAfter.Type.ShouldBe(TroopType.Cloak);
    cloakAfter.Hp.ShouldBe(cloakMaxHp);
  }

  [Fact]
  public async Task TestSqliteV3MigrationEloLeaderboardHistoryAndGzipReplayOverTcp() {
    // 1. Schema migration check: a v2 SQLite database upgrades cleanly.
    using (var v2Db = new TempDatabase()) {
      v2Db.ExecSql("""
        CREATE TABLE accounts (id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT NOT NULL UNIQUE, display_name TEXT NOT NULL, salt BLOB NOT NULL, hash BLOB NOT NULL, iterations INTEGER NOT NULL) STRICT;
        CREATE TABLE sessions (token_hash BLOB PRIMARY KEY, account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE, created_at INTEGER NOT NULL, expires_at INTEGER NOT NULL) STRICT;
        CREATE INDEX sessions_account_id ON sessions(account_id);
        CREATE TABLE server_state (id INTEGER PRIMARY KEY CHECK (id = 0), state TEXT NOT NULL) STRICT;
        CREATE TABLE completed_games (id TEXT PRIMARY KEY, state TEXT NOT NULL) STRICT;
        CREATE TABLE completed_game_members (game_id TEXT NOT NULL REFERENCES completed_games(id), account_id INTEGER NOT NULL, PRIMARY KEY(account_id, game_id)) STRICT;
        PRAGMA user_version = 2;
        """);

      using var store = v2Db.Open();
      store.GetLeaderboard(0).ShouldBeEmpty();
      var emptyHistory = store.GetMatchHistory(1);
      emptyHistory.Elo1v1.ShouldBe(1000);
      emptyHistory.Matches.ShouldBeEmpty();
      store.LoadMatchReplay(1).ShouldBeNull();

      using var conn = new SqliteConnection($"Data Source={v2Db.Path};Pooling=False");
      conn.Open();
      using var cmd = conn.CreateCommand();
      cmd.CommandText = "PRAGMA user_version;";
      Convert.ToInt64(cmd.ExecuteScalar()).ShouldBe((long)ServerStore.SCHEMA_VERSION);
    }

    // 2. Full TCP ranked 1v1 ELO, leaderboard, match history, and GZip replay round-trip.
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("ranked_one");
    using var p2 = await server.RegisterAsync("ranked_two");

    var rankedGameId = await StartFogGameAsync(p1, p2, timerMode: 1);
    uint turn = 1;
    turn = await AdvanceFullTurnAsync(rankedGameId, turn, p1, p2); // -> Turn 2
    turn = await AdvanceFullTurnAsync(rankedGameId, turn, p1, p2); // -> Turn 3
    turn = await AdvanceFullTurnAsync(rankedGameId, turn, p1, p2); // -> Turn 4
    turn.ShouldBe(4u);

    // Player 2 resigns on Turn 4 -> Player 1 wins a ranked 1v1 match.
    (await p2.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = rankedGameId }))
      .Result.ShouldBe(GameActionResult.Ok);
    var p1Over = await p1.ExpectAsync<GameOverPacket>(p => p.GameId == rankedGameId);
    await p2.ExpectAsync<GameOverPacket>(p => p.GameId == rankedGameId);
    p1Over.Winner.ShouldBe(1u);

    // Leaderboard check: Player 1 (#1, 1016 ELO, 1W/0L), Player 2 (#2, 984 ELO, 0W/1L).
    var leaderboard = await p1.RequestAsync<LeaderboardPacket>(new GetLeaderboardPacket { Bracket = 0, Limit = 10 });
    leaderboard.Bracket.ShouldBe((byte)0);
    leaderboard.Entries.Count.ShouldBe(2);
    leaderboard.Entries[0].AccountId.ShouldBe(p1.AccountId);
    leaderboard.Entries[0].Elo.ShouldBe(1016);
    leaderboard.Entries[0].Wins.ShouldBe(1u);
    leaderboard.Entries[0].Losses.ShouldBe(0u);
    leaderboard.Entries[1].AccountId.ShouldBe(p2.AccountId);
    leaderboard.Entries[1].Elo.ShouldBe(984);
    leaderboard.Entries[1].Wins.ShouldBe(0u);
    leaderboard.Entries[1].Losses.ShouldBe(1u);

    // Match history check for Player 1 (AccountId = 0 queries own account).
    var history = await p1.RequestAsync<MatchHistoryPacket>(new GetMatchHistoryPacket { AccountId = 0, Limit = 10 });
    history.AccountId.ShouldBe(p1.AccountId);
    history.Elo1v1.ShouldBe(1016);
    history.Wins.ShouldBe(1u);
    history.Losses.ShouldBe(0u);
    var rankedEntry = history.Matches.Single(m => m.GameId == rankedGameId);
    rankedEntry.IsRanked.ShouldBeTrue();
    rankedEntry.MyEloDelta.ShouldBe(16);
    rankedEntry.HasReplay.ShouldBeTrue();
    rankedEntry.Turns.ShouldBe(4u);
    rankedEntry.WinnerPlayerId.ShouldBe(1u);

    // Everybody can watch the match again, from the first turn to the end.
    var replay = await p1.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = rankedGameId });
    replay.Result.ShouldBe(GameActionResult.Ok);
    replay.GameId.ShouldBe(rankedGameId);
    replay.GridSize.ShouldBe(WORLD_SIZE);
    replay.StaticTerrain.Length.ShouldBe((int)(WORLD_SIZE * WORLD_SIZE));
    replay.Players.Count.ShouldBe(2);
    var frames = Replay.Read(replay).ShouldNotBeNull().Frames;
    frames[0].Event.ShouldBe(ReplayEvent.Board);
    frames[0].Update.Tiles.Count(tile => new Tile { Raw = tile.Tile } is { Kind: TileKind.Village, Owner: > 0 }).ShouldBe(2);
    frames[0].Update.Tiles.Count(tile => tile.Troop != 0).ShouldBe(2);
    frames.Where(frame => frame.Event == ReplayEvent.Turn).Select(frame => (frame.Turn, frame.Player))
      .ShouldBe([(1u, 2u), (2u, 1u), (2u, 2u), (3u, 1u), (3u, 2u), (4u, 1u)]);
    frames[^1].Event.ShouldBe(ReplayEvent.End);
    frames[^1].Player.ShouldBe(1u);

    // 3. Unranked match check: resigning on Turn 1 (Turns < 4) does not change ELO.
    var unrankedGameId = await StartFogGameAsync(p1, p2, timerMode: 1);
    (await p2.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = unrankedGameId }))
      .Result.ShouldBe(GameActionResult.Ok);
    await p1.ExpectAsync<GameOverPacket>(p => p.GameId == unrankedGameId);
    await p2.ExpectAsync<GameOverPacket>(p => p.GameId == unrankedGameId);

    var afterUnrankedHistory = await p1.RequestAsync<MatchHistoryPacket>(
      new GetMatchHistoryPacket { AccountId = p1.AccountId, Limit = 10 });
    var unrankedEntry = afterUnrankedHistory.Matches.Single(m => m.GameId == unrankedGameId);
    unrankedEntry.IsRanked.ShouldBeFalse();
    unrankedEntry.MyEloDelta.ShouldBe(0);
    unrankedEntry.Turns.ShouldBe(1u);
    afterUnrankedHistory.Elo1v1.ShouldBe(1016);

    var afterUnrankedBoard = await p1.RequestAsync<LeaderboardPacket>(
      new GetLeaderboardPacket { Bracket = 0, Limit = 10 });
    afterUnrankedBoard.Entries.Single(e => e.AccountId == p1.AccountId).Elo.ShouldBe(1016);
    afterUnrankedBoard.Entries.Single(e => e.AccountId == p2.AccountId).Elo.ShouldBe(984);

    // 4. Unknown replay returns GameNotFound.
    var missingReplay = await p1.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = 999_999 });
    missingReplay.Result.ShouldBe(GameActionResult.GameNotFound);
    missingReplay.GameId.ShouldBe(999_999UL);
  }
}
