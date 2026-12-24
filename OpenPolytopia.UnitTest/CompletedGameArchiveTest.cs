namespace OpenPolytopia;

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
      store.LoadState().Games.ShouldBeEmpty();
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
    store.SaveState(new() { Games = { [1] = "before" } });
    db.ExecSql("CREATE TRIGGER refuse_archive BEFORE INSERT ON completed_games BEGIN SELECT RAISE(FAIL, 'injected failure'); END;");
    var changes = new StateChanges {
      Games = { [1] = null }, Renames = { [auth.Account.Id] = "renamed" }, CompletedGames = [new(ulong.MaxValue, "result", [auth.Account.Id])]
    };
    Should.Throw<SqliteException>(() => store.SaveState(changes));
    (store.LoadState().Games[1], store.Resume(auth.Token)!.DisplayName).ShouldBe(("before", "archive_owner"));
    store.CompletedGameIds(auth.Account.Id).ShouldBeEmpty();
    db.ExecSql("DROP TRIGGER refuse_archive");
    store.SaveState(changes);
    store.LoadCompletedGame(ulong.MaxValue, auth.Account.Id).ShouldBe("result");
    store.LoadState().Games.ShouldBeEmpty();
  }

  [Fact]
  public void VersionOneDatabaseMigratesWithoutLosingState() {
    using var db = new TempDatabase();
    using (var store = new ServerStore(db.Path)) store.SaveState(new() { Server = """{"NextLobbyId":3}""", Lobbies = { [3] = """{"Id":3}""" } });
    db.PutEverythingInOneRow();
    db.ExecSql("DROP TABLE completed_game_members; DROP TABLE completed_games; PRAGMA user_version = 1;");
    using var migrated = new ServerStore(db.Path);
    var state = migrated.LoadState();
    state.Server.ShouldBe("""{"NextLobbyId":3}""");
    state.Lobbies.ShouldBe([new(3, """{"Id":3}""")]);
    state.Games.ShouldBeEmpty();
    migrated.CompletedGameIds(1).ShouldBeEmpty();
  }
}
