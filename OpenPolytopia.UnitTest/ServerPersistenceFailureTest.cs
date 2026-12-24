namespace OpenPolytopia;

using Common.Gameplay;
using Common.Network.Packets;
using Server;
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

  /// <summary>A full disk, or somebody else with the file: when it's over the match goes on by itself.</summary>
  [Fact]
  public async Task TestABotGoesOnAfterASaveThatFailed() {
    using var db = new TempDatabase();
    await using var server = await TestServer.StartAsync(db.Path);
    using var clara = await server.RegisterAsync("stuck_clara");
    var game = (await clara.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId;
    await clara.JoinGameAsync(game);
    db.ExecSql("CREATE TRIGGER busy BEFORE UPDATE ON games WHEN json_extract(NEW.state, '$.Game.CurrentPlayer') = 3 BEGIN SELECT RAISE(ABORT, 'busy'); END;");
    (await clara.EndTurnAsync(game)).Result.ShouldBe(GameActionResult.Ok);
    await Task.Delay(700);
    db.ExecSql("DROP TRIGGER busy;");
    await TestPolling.UntilAsync(async () => (await clara.JoinGameAsync(game)).CurrentPlayer == 1, TimeSpan.FromSeconds(10), "The bot never wakes up again");
  }

  [Fact]
  public async Task TestOneBadMatchDoesNotKeepEverybodyOut() {
    using var db = new TempDatabase();
    string clara, bea;
    ulong good, bad;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var one = await server.StartMatchAsync("good_clara", "good_dario");
      using var two = await server.StartMatchAsync("bad_bea", "bad_fern");
      ((clara, good), (bea, bad)) = ((one.A.Token, one.Id), (two.A.Token, two.Id));
      await server.StopAsync();
    }
    db.ExecSql($"UPDATE games SET state = json_set(state, '$.Game.Players[0].ResearchedTechs', json('[\"a_technology_that_is_gone\"]')) WHERE id = {bad};");
    string Kept() {
      using var store = new ServerStore(db.Path);
      return store.LoadState().Games[bad];
    }
    var before = Kept();
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var player = await server.ResumeAsync(clara);
      await player.JoinGameAsync(good);
      (await player.EndTurnAsync(good)).Result.ShouldBe(GameActionResult.Ok);
      using var other = await server.ResumeAsync(bea);
      (await other.GetMyGamesAsync()).Games.ShouldBeEmpty();
      (await other.JoinGameAsync(bad, expectOk: false)).Result.ShouldBe(GameActionResult.GameNotFound);
      await server.StopAsync();
    }
    Kept().ShouldBe(before, "It stays as it is, for a version that can read it");
  }
}
