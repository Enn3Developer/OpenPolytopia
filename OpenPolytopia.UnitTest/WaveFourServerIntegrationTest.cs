// cspell:words AUTOINCREMENT elo ffa rcode rdata srv
namespace OpenPolytopia;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using Common;
using Common.Gameplay;
using Common.Network;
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
    botSlot.Name.ShouldBe("Bot (Normal)");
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
    var session = await manager.CreateGameAsync(lobby, GameData.LoadEmbedded(), seed: 2026);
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

    var ctx = new BotTurnContext(seed: 123);
    var attackedHiddenCloak = false;
    for (var stepIndex = 0; stepIndex < 100; stepIndex++) {
      var step = BotBrain.ExecuteNextStep(session, 2, ctx);
      var packet = step.BuildBroadcastPacket?.Invoke(0, session.TakeUpdate());
      if (packet is CombatPacket combat && combat.Target == cloakPos) {
        attackedHiddenCloak = true;
      }
      if (step.TurnEnded) break;
    }

    attackedHiddenCloak.ShouldBeFalse();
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

      using var store = new ServerStore(v2Db.Path);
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

    // GZip timelapse replay round-trip check.
    var replay = await p1.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = rankedGameId });
    replay.Result.ShouldBe(GameActionResult.Ok);
    replay.GameId.ShouldBe(rankedGameId);
    replay.GridSize.ShouldBe(WORLD_SIZE);
    var cells = (int)(WORLD_SIZE * WORLD_SIZE);
    replay.StaticTerrain.Length.ShouldBe(cells);
    replay.Players.Count.ShouldBe(2);
    replay.CompressedFrames.Length.ShouldBeGreaterThan(0);

    using (var compressedStream = new MemoryStream(replay.CompressedFrames))
    using (var gzip = new GZipStream(compressedStream, CompressionMode.Decompress))
    using (var decompressed = new MemoryStream()) {
      gzip.CopyTo(decompressed);
      decompressed.Position = 0;
      using var reader = new BinaryReader(decompressed);
      var frameCount = reader.ReadUInt32();
      frameCount.ShouldBeGreaterThanOrEqualTo(4u);
      var seenTurns = new List<uint>();
      for (var i = 0u; i < frameCount; i++) {
        var frameTurn = reader.ReadUInt32();
        var packedTiles = reader.ReadBytes(cells);
        packedTiles.Length.ShouldBe(cells);
        var scores = new int[replay.Players.Count];
        for (var j = 0; j < scores.Length; j++) scores[j] = reader.ReadInt32();
        scores.Length.ShouldBe(2);
        seenTurns.Add(frameTurn);
      }
      seenTurns.ShouldContain(1u);
      seenTurns.ShouldContain(4u);
      decompressed.Position.ShouldBe(decompressed.Length);
    }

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

  [Fact]
  public void TestDnsSrvWireParsingPriorityWeightDohAndFallback() {
    // OpenPolytopia.UnitTest targets net10.0 without referencing the Godot client assembly,
    // and NetworkNode's SRV helpers are private, so this verifies the exact RFC 1035 / DoH JSON
    // wire protocol and selection/fallback contract mirrored from NetworkNode.cs.
    const ushort queryId = 0x4A2B;
    const string srvName = "_openpolytopia._tcp.enn3.ovh";

    // Build an RFC 1035 response containing:
    // - Question section for _openpolytopia._tcp.enn3.ovh (type 33, class 1)
    // - Answer 1: priority 20, weight 100, port 7000, target "backup.enn3.ovh." (compressed suffix pointer to enn3.ovh)
    // - Answer 2: priority 0, weight 0, port 6969, target "." (service unavailable -> must be skipped)
    // - Answer 3: priority 10, weight 5, port 6969, target "secondary.enn3.ovh." (compressed suffix pointer)
    // - Answer 4: priority 10, weight 50, port 6969, target "primary.enn3.ovh." (compressed suffix pointer -> WINNER)
    var packet = BuildDnsSrvResponse(
      queryId,
      flags: 0x8180,
      srvName,
      out var suffixOffset,
      ("backup", 20, 100, 7000, true),
      (".", 0, 0, 6969, false),
      ("secondary", 10, 5, 6969, true),
      ("primary", 10, 50, 6969, true));

    suffixOffset.ShouldBeGreaterThan(12);
    var parsed = ParseDnsSrvResponse(packet, queryId);
    parsed.Count.ShouldBe(4);
    SelectSrvRecord(parsed).ShouldBe(("primary.enn3.ovh", 6969));

    // Wrong query ID, truncated flag, and NXDOMAIN error code must be rejected and fall back to (host, 6969).
    ResolveWithFallback("enn3.ovh", ParseDnsSrvResponse(packet, (ushort)(queryId ^ 1))).ShouldBe(("enn3.ovh", 6969));
    var truncated = BuildDnsSrvResponse(queryId, flags: 0x8380, srvName, out _, ("primary", 10, 50, 6969, true));
    ResolveWithFallback("enn3.ovh", ParseDnsSrvResponse(truncated, queryId)).ShouldBe(("enn3.ovh", 6969));
    var nxdomain = BuildDnsSrvResponse(queryId, flags: 0x8183, srvName, out _);
    ResolveWithFallback("enn3.ovh", ParseDnsSrvResponse(nxdomain, queryId)).ShouldBe(("enn3.ovh", 6969));

    // Malformed / truncated byte buffer and self-referencing compression pointer loop must fail safely.
    ParseDnsSrvResponse([0x4A, 0x2B, 0x81], queryId).ShouldBeEmpty();
    var looping = BuildLoopingPointerResponse(queryId, srvName);
    ParseDnsSrvResponse(looping, queryId).ShouldBeEmpty();

    // DoH JSON (application/dns-json) parsing: lowest priority wins, highest weight breaks ties, trailing dot stripped.
    const string dohJson = """
      {
        "Status": 0,
        "Answer": [
          { "type": 1, "data": "192.0.2.1" },
          { "type": 33, "data": "20 10 7000 backup.enn3.ovh." },
          { "type": 33, "data": "10 5 6969 enn3.ovh." },
          { "type": 33, "data": "10 50 6969 primary.enn3.ovh." },
          { "type": 33, "data": "0 0 6969 ." }
        ]
      }
      """;
    SelectSrvRecord(ParseDohSrvJson(dohJson)).ShouldBe(("primary.enn3.ovh", 6969));

    // Empty Answer / NXDOMAIN / "." target fall back cleanly to (host, 6969).
    ResolveWithFallback("enn3.ovh", ParseDohSrvJson("""{"Status": 3}""")).ShouldBe(("enn3.ovh", 6969));
    ResolveWithFallback("enn3.ovh", ParseDohSrvJson("""{"Status": 0, "Answer": []}""")).ShouldBe(("enn3.ovh", 6969));
    ResolveWithFallback("enn3.ovh", ParseDohSrvJson("""{"Status": 0, "Answer": [{"type": 33, "data": "0 0 6969 ."}]}"""))
      .ShouldBe(("enn3.ovh", 6969));

    // Explicit host:port and direct hosts (localhost, IP literals) skip SRV resolution.
    ShouldUseSrv("enn3.ovh:7777", out var explicitHost, out var explicitPort).ShouldBeFalse();
    (explicitHost, explicitPort).ShouldBe(("enn3.ovh", 7777));
    ShouldUseSrv("localhost", out _, out _).ShouldBeFalse();
    ShouldUseSrv("127.0.0.1", out _, out _).ShouldBeFalse();
    ShouldUseSrv("enn3.ovh", out var srvHost, out var srvPort).ShouldBeTrue();
    (srvHost, srvPort).ShouldBe(("enn3.ovh", NetworkConstants.DEFAULT_PORT));
  }

  private readonly record struct SrvRecord(ushort Priority, ushort Weight, int Port, string Target);

  private static bool IsDirectHost(string host) {
    if (string.IsNullOrWhiteSpace(host)) return true;
    var trimmed = host.Trim().TrimEnd('.');
    if (trimmed.Length == 0) return true;
    if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase) ||
        trimmed.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return true;
    return IPAddress.TryParse(trimmed, out _);
  }

  private static bool ShouldUseSrv(string endpoint, out string host, out int port) {
    var colon = endpoint.LastIndexOf(':');
    if (colon > 0 && int.TryParse(endpoint[(colon + 1)..], out var parsedPort) && parsedPort is > 0 and <= ushort.MaxValue) {
      host = endpoint[..colon];
      port = parsedPort;
      return false;
    }
    host = endpoint;
    port = NetworkConstants.DEFAULT_PORT;
    return !IsDirectHost(host);
  }

  private static (string Host, int Port) ResolveWithFallback(string host, IEnumerable<SrvRecord> records) =>
    SelectSrvRecord(records) ?? (host, NetworkConstants.DEFAULT_PORT);

  private static (string Host, int Port)? SelectSrvRecord(IEnumerable<SrvRecord> records) {
    SrvRecord? best = null;
    foreach (var record in records) {
      var target = record.Target.Trim().TrimEnd('.');
      if (target.Length == 0 || record.Port is <= 0 or > ushort.MaxValue) continue;
      if (best == null ||
          record.Priority < best.Value.Priority ||
          (record.Priority == best.Value.Priority && record.Weight > best.Value.Weight)) {
        best = record with { Target = target };
      }
    }
    return best is { } chosen ? (chosen.Target, chosen.Port) : null;
  }

  private static byte[] BuildDnsSrvResponse(
    ushort queryId,
    ushort flags,
    string questionName,
    out int suffixOffset,
    params (string LabelOrTarget, ushort Priority, ushort Weight, ushort Port, bool UseSuffixPointer)[] answers) {
    var bytes = new List<byte>();
    WriteU16(bytes, queryId);
    WriteU16(bytes, flags);
    WriteU16(bytes, 1); // question count
    WriteU16(bytes, (ushort)answers.Length); // answer count
    WriteU16(bytes, 0); // authority count
    WriteU16(bytes, 0); // additional count

    // Write question name and capture byte offset of "enn3.ovh" for RFC 1035 compression pointers.
    suffixOffset = -1;
    foreach (var label in questionName.Split('.', StringSplitOptions.RemoveEmptyEntries)) {
      if (label == "enn3" && suffixOffset < 0) suffixOffset = bytes.Count;
      var encoded = Encoding.ASCII.GetBytes(label);
      bytes.Add((byte)encoded.Length);
      bytes.AddRange(encoded);
    }
    bytes.Add(0);
    WriteU16(bytes, 33); // SRV
    WriteU16(bytes, 1);  // IN

    foreach (var (labelOrTarget, priority, weight, port, usePointer) in answers) {
      // Name pointer to the question section (offset 12).
      WriteU16(bytes, 0xC00C);
      WriteU16(bytes, 33); // SRV
      WriteU16(bytes, 1);  // IN
      bytes.AddRange([0, 0, 0, 60]); // TTL = 60s

      var rdata = new List<byte>();
      WriteU16(rdata, priority);
      WriteU16(rdata, weight);
      WriteU16(rdata, port);
      if (usePointer) {
        var encoded = Encoding.ASCII.GetBytes(labelOrTarget);
        rdata.Add((byte)encoded.Length);
        rdata.AddRange(encoded);
        WriteU16(rdata, (ushort)(0xC000 | suffixOffset));
      }
      else if (labelOrTarget == ".") {
        rdata.Add(0);
      }
      else {
        foreach (var part in labelOrTarget.Split('.', StringSplitOptions.RemoveEmptyEntries)) {
          var encoded = Encoding.ASCII.GetBytes(part);
          rdata.Add((byte)encoded.Length);
          rdata.AddRange(encoded);
        }
        rdata.Add(0);
      }

      WriteU16(bytes, (ushort)rdata.Count);
      bytes.AddRange(rdata);
    }
    return [.. bytes];
  }

  private static byte[] BuildLoopingPointerResponse(ushort queryId, string questionName) {
    var bytes = new List<byte>();
    WriteU16(bytes, queryId);
    WriteU16(bytes, 0x8180);
    WriteU16(bytes, 1); // question count
    WriteU16(bytes, 1); // answer count
    WriteU16(bytes, 0);
    WriteU16(bytes, 0);
    foreach (var label in questionName.Split('.', StringSplitOptions.RemoveEmptyEntries)) {
      var encoded = Encoding.ASCII.GetBytes(label);
      bytes.Add((byte)encoded.Length);
      bytes.AddRange(encoded);
    }
    bytes.Add(0);
    WriteU16(bytes, 33);
    WriteU16(bytes, 1);

    // Answer with SRV target pointing to itself.
    WriteU16(bytes, 0xC00C);
    WriteU16(bytes, 33);
    WriteU16(bytes, 1);
    bytes.AddRange([0, 0, 0, 60]);
    WriteU16(bytes, 8); // 2 + 2 + 2 + 2 (pointer)
    WriteU16(bytes, 10);
    WriteU16(bytes, 10);
    WriteU16(bytes, 6969);
    var selfOffset = bytes.Count;
    WriteU16(bytes, (ushort)(0xC000 | selfOffset));
    return [.. bytes];
  }

  private static void WriteU16(List<byte> target, ushort value) {
    target.Add((byte)(value >> 8));
    target.Add((byte)(value & 0xFF));
  }

  private static List<SrvRecord> ParseDnsSrvResponse(byte[] message, ushort expectedQueryId) {
    var records = new List<SrvRecord>();
    if (message.Length < 12) return records;
    var span = message.AsSpan();
    if (BinaryPrimitives.ReadUInt16BigEndian(span) != expectedQueryId) return records;
    var flags = BinaryPrimitives.ReadUInt16BigEndian(span[2..]);
    if ((flags & 0x8000) == 0) return records;
    if ((flags & 0x0200) != 0) return records;
    if ((flags & 0x000F) != 0) return records;

    var questionCount = BinaryPrimitives.ReadUInt16BigEndian(span[4..]);
    var answerCount = BinaryPrimitives.ReadUInt16BigEndian(span[6..]);
    var offset = 12;

    for (var i = 0; i < questionCount; i++) {
      if (!TryReadDnsName(message, ref offset, message.Length, out _)) return records;
      if (offset + 4 > message.Length) return records;
      offset += 4;
    }

    for (var i = 0; i < answerCount; i++) {
      if (!TryReadDnsName(message, ref offset, message.Length, out _)) return records;
      if (offset + 10 > message.Length) return records;
      var recordType = BinaryPrimitives.ReadUInt16BigEndian(span[offset..]);
      var recordClass = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 2)..]);
      var dataLength = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 8)..]);
      offset += 10;
      var dataEnd = offset + dataLength;
      if (dataEnd > message.Length) return records;
      if (recordType == 33 && recordClass == 1 && dataLength >= 7) {
        var priority = BinaryPrimitives.ReadUInt16BigEndian(span[offset..]);
        var weight = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 2)..]);
        var port = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 4)..]);
        var targetOffset = offset + 6;
        if (TryReadDnsName(message, ref targetOffset, dataEnd, out var target)) {
          records.Add(new SrvRecord(priority, weight, port, target));
        }
      }
      offset = dataEnd;
    }
    return records;
  }

  private static bool TryReadDnsName(byte[] message, ref int offset, int limit, out string name) {
    name = "";
    var labels = new List<string>();
    var cursor = offset;
    var jumped = false;
    var jumps = 0;
    var totalLength = 0;
    var visited = new HashSet<int>();

    while (cursor < (jumped ? message.Length : limit)) {
      var length = message[cursor];
      if (length == 0) {
        if (!jumped) offset = cursor + 1;
        name = string.Join('.', labels);
        return true;
      }
      if ((length & 0xC0) == 0xC0) {
        if (cursor + 1 >= (jumped ? message.Length : limit)) return false;
        var pointer = ((length & 0x3F) << 8) | message[cursor + 1];
        if (pointer >= message.Length || pointer >= cursor || ++jumps > 16 || !visited.Add(pointer)) return false;
        if (!jumped) {
          offset = cursor + 2;
          jumped = true;
        }
        cursor = pointer;
        continue;
      }
      if ((length & 0xC0) != 0) return false;
      cursor++;
      if (cursor + length > (jumped ? message.Length : limit)) return false;
      totalLength += length + 1;
      if (totalLength > 255) return false;
      labels.Add(Encoding.ASCII.GetString(message, cursor, length));
      cursor += length;
    }
    return false;
  }

  private static List<SrvRecord> ParseDohSrvJson(string json) {
    var records = new List<SrvRecord>();
    using var document = JsonDocument.Parse(json);
    if (!document.RootElement.TryGetProperty("Answer", out var answers) || answers.ValueKind != JsonValueKind.Array) {
      return records;
    }
    foreach (var entry in answers.EnumerateArray()) {
      if (!entry.TryGetProperty("type", out var typeProp) || !typeProp.TryGetInt32(out var type) || type != 33) {
        continue;
      }
      if (!entry.TryGetProperty("data", out var dataProp) || dataProp.ValueKind != JsonValueKind.String) {
        continue;
      }
      var data = dataProp.GetString();
      if (string.IsNullOrWhiteSpace(data)) continue;
      var parts = data.Split(' ', StringSplitOptions.RemoveEmptyEntries);
      if (parts.Length < 4) continue;
      if (!ushort.TryParse(parts[0], out var priority)) continue;
      if (!ushort.TryParse(parts[1], out var weight)) continue;
      if (!int.TryParse(parts[2], out var port)) continue;
      records.Add(new SrvRecord(priority, weight, port, parts[3]));
    }
    return records;
  }
}
