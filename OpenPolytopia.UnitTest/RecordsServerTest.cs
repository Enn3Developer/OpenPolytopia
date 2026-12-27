// cspell:words AUTOINCREMENT elo ffa
namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Microsoft.Data.Sqlite;
using Server;
using Shouldly;

/// <summary>What is left of a match: the history, the ranking and the recording.</summary>
public class RecordsServerTest {
  [Fact]
  public async Task TestAMatchGoesIntoTheBooks() {
    // 1. Schema migration check: a v2 SQLite database upgrades cleanly.
    using (var v2Db = new TempDatabase()) {
      v2Db.ExecSql("""
        CREATE TABLE accounts (id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT NOT NULL UNIQUE, display_name TEXT NOT NULL,
          salt BLOB NOT NULL, hash BLOB NOT NULL, iterations INTEGER NOT NULL) STRICT;
        CREATE TABLE sessions (token_hash BLOB PRIMARY KEY, account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
          created_at INTEGER NOT NULL, expires_at INTEGER NOT NULL) STRICT;
        CREATE INDEX sessions_account_id ON sessions(account_id);
        CREATE TABLE server_state (id INTEGER PRIMARY KEY CHECK (id = 0), state TEXT NOT NULL) STRICT;
        CREATE TABLE completed_games (id TEXT PRIMARY KEY, state TEXT NOT NULL) STRICT;
        CREATE TABLE completed_game_members (game_id TEXT NOT NULL REFERENCES completed_games(id), account_id INTEGER NOT NULL,
          PRIMARY KEY(account_id, game_id)) STRICT;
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

    var rankedGameId = await TestGames.StartMatchAsync([p1, p2], new(), [TribeType.Imperius, TribeType.Bardur]);
    uint turn = 1;
    turn = await TestGames.NextRoundAsync(rankedGameId, turn, p1, p2); // -> Turn 2
    turn = await TestGames.NextRoundAsync(rankedGameId, turn, p1, p2); // -> Turn 3
    turn = await TestGames.NextRoundAsync(rankedGameId, turn, p1, p2); // -> Turn 4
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
    replay.GridSize.ShouldBe(TestGames.WORLD_SIZE);
    replay.StaticTerrain.Length.ShouldBe((int)(TestGames.WORLD_SIZE * TestGames.WORLD_SIZE));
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
    var unrankedGameId = await TestGames.StartMatchAsync([p1, p2], new(), [TribeType.Imperius, TribeType.Bardur]);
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
