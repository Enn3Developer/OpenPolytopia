namespace OpenPolytopia;

using Common.Network.Packets;
using Shouldly;

public class ServerPersistenceFailureTest {
  [Fact]
  public async Task FailedSaveSendsNoSuccessAndRestoresLobbyIdentity() {
    using var db = new TempDatabase();
    await using var server = await TestServer.StartAsync(db.Path);
    using var first = await server.RegisterAsync("rollback_player", unique: false);

    db.ExecSql("CREATE TRIGGER refuse_state BEFORE INSERT ON server_state BEGIN SELECT RAISE(FAIL, 'injected failure'); END;");
    await first.SendAsync(new CreateLobbyPacket { MaxPlayers = 2, WorldSize = 11 });
    await first.ShouldBeDisconnectedAsync();
    (await first.TryReceiveAsync<CreateLobbyResponsePacket>(null, TimeSpan.Zero)).ShouldBeNull();
    db.ExecSql("DROP TRIGGER refuse_state;");

    using var resumed = await server.ResumeAsync(first.Token);
    (await resumed.GetLobbiesAsync()).Lobbies.ShouldBeEmpty();
    var created = await resumed.CreateLobbyAsync();
    (created.Result, created.LobbyId).ShouldBe((LobbyActionResult.Ok, 1ul));
  }
}
