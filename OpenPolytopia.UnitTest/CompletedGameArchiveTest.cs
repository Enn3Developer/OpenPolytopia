namespace OpenPolytopia;

using System.Text.Json;
using Common.Gameplay;
using Common.Network.Packets;
using Microsoft.Data.Sqlite;
using Server;
using Shouldly;

public class CompletedGameArchiveTest {
  [Fact]
  public async Task CompletedGameLeavesLiveSnapshotAndRemainsAccessibleAfterRestart() {
    using var db = new TempDatabase();
    ulong id;
    string token;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var m = await server.StartMatchAsync("archive_alice", "archive_bob");
      (id, token) = (m.Id, m.A.Token);
      (await m.A.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = id })).Result.ShouldBe(GameActionResult.Ok);
      using var store = new ServerStore(db.Path);
      using var snapshot = JsonDocument.Parse(store.LoadState()!);
      snapshot.RootElement.GetProperty("Games").GetArrayLength().ShouldBe(0);
      store.CompletedGameIds(m.A.AccountId).ShouldContain(id);
      store.LoadCompletedGame(id, uint.MaxValue).ShouldBeNull();
      (await m.A.RequestAsync<GameStatePacket>(new JoinGamePacket { GameId = id }, p => p.GameId == id && p.Over)).Result.ShouldBe(GameActionResult.Ok);
    }
    await using var restarted = await TestServer.StartAsync(db.Path);
    using var member = await restarted.ResumeAsync(token);
    (await member.GetMyGamesAsync()).GameIds.ShouldContain(id);
    (await member.RequestAsync<GameStatePacket>(new JoinGamePacket { GameId = id }, p => p.GameId == id)).Over.ShouldBeTrue();
  }

  [Fact]
  public void ArchiveFailureRollsBackLiveSnapshotAndAccountRename() {
    using var db = new TempDatabase();
    using var store = new ServerStore(db.Path);
    var auth = store.Register("archive_owner", TestGames.PASSWORD);
    store.SaveState("before");
    db.ExecSql("CREATE TRIGGER refuse_archive BEFORE INSERT ON completed_games BEGIN SELECT RAISE(FAIL, 'injected failure'); END;");
    Should.Throw<SqliteException>(() => store.SaveState("after",
      new Dictionary<uint, string> { [auth.Account.Id] = "renamed" }, [new ArchivedGame(ulong.MaxValue, "result", [auth.Account.Id])]));
    (store.LoadState(), store.Resume(auth.Token)!.DisplayName).ShouldBe(("before", "archive_owner"));
    store.CompletedGameIds(auth.Account.Id).ShouldBeEmpty();
    db.ExecSql("DROP TRIGGER refuse_archive");
    store.SaveState("after", completedGames: [new ArchivedGame(ulong.MaxValue, "result", [auth.Account.Id])]);
    store.LoadCompletedGame(ulong.MaxValue, auth.Account.Id).ShouldBe("result");
  }

  [Fact]
  public void VersionOneDatabaseMigratesWithoutLosingState() {
    using var db = new TempDatabase();
    using (var store = new ServerStore(db.Path)) store.SaveState("legacy");
    db.ExecSql("DROP TABLE completed_game_members; DROP TABLE completed_games; PRAGMA user_version = 1;");
    using var migrated = new ServerStore(db.Path);
    migrated.LoadState().ShouldBe("legacy");
    migrated.CompletedGameIds(1).ShouldBeEmpty();
  }
}
