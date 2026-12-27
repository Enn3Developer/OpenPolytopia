namespace OpenPolytopia;

using System.Diagnostics;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>Many people at the same time: nobody has to wait for somebody whom they have nothing to do with, and nobody is left standing without a word.</summary>
public class FullHouseTest {
  /// <summary>Somebody takes forever over the rules of a table, or the disk does. Whoever plays has other worries.</summary>
  [Fact]
  public async Task TestNobodyWaitsForTheHall() {
    await using var server = await TestServer.StartTempAsync(round: TimeSpan.FromHours(1));
    using var match = await server.StartMatchAsync("hall_clara", "hall_dario");
    using var visitor = await server.RegisterAsync("hall_visitor");
    var isDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var talking = server.Inside.InTheHallAsync("a long talk", () => isDone.Task);
    var table = visitor.CreateLobbyAsync();
    (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    (await match.B.ExpectAsync<TurnStartedPacket>()).PlayerId.ShouldBe(2u);
    table.IsCompleted.ShouldBeFalse("In the hall it's one after the other");
    isDone.SetResult();
    await talking;
    (await table).Result.ShouldBe(LobbyActionResult.Ok);
  }

  /// <summary>
  /// Many people in the hall stand in line outside of the room. With all of them inside, somebody who needs the whole room would wait until the last one
  /// has had their turn, and whoever plays would stand behind them.
  /// </summary>
  [Fact]
  public async Task TestALongLineInTheHallKeepsNobodyFromPlaying() {
    await using var server = await TestServer.StartTempAsync(round: TimeSpan.FromHours(1));
    using var match = await server.StartMatchAsync("line_clara", "line_dario");
    using var visitor = await server.RegisterAsync("line_visitor");
    var done = 0;
    var hall = Enumerable.Range(0, 60).Select(_ => server.Inside.InTheHallAsync("a wish", async () => {
      await Task.Delay(20);
      Interlocked.Increment(ref done);
    })).ToList();
    for (var turn = 1u; turn <= 2; turn++) {
      foreach (var player in (TestClient[])[match.A, match.B]) {
        // It needs the whole room.
        var mine = visitor.GetMyGamesAsync();
        (await player.EndTurnAsync(match.Id, turn)).Result.ShouldBe(GameActionResult.Ok);
        await mine;
      }
    }
    Volatile.Read(ref done).ShouldBeLessThan(45, "They have waited for all of them");
    await Task.WhenAll(hall);
  }

  /// <summary>
  /// With a thousand people in their matches, and somebody changing a table every moment, almost everything that the server says would be for
  /// people who don't want to know.
  /// </summary>
  [Fact]
  public async Task TestWhoeverPlaysOnlyHearsAboutTheirOwnTables() {
    await using var server = await TestServer.StartTempAsync();
    using var visitor = await server.RegisterAsync("news_visitor");
    using var clara = await server.RegisterAsync("news_clara");
    using var dario = await server.RegisterAsync("news_dario");
    var theirs = (await clara.CreateLobbyAsync(maxPlayers: 4)).LobbyId;
    var match = await TestGames.StartGameAsync(clara, dario);
    foreach (var player in (TestClient[])[clara, dario]) {
      await player.CatchUpAsync(match);
      while (player.Take<LobbyUpdatedPacket>() != null) { }
    }

    var table = (await visitor.CreateLobbyAsync(maxPlayers: 4)).LobbyId;
    (await visitor.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == table)).Lobby.PlayersCount.ShouldBe(1u);
    await clara.ShouldNotHearAsync<LobbyUpdatedPacket>(match, because: "Clara is playing");
    (await visitor.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = theirs, Tribe = 1 })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == theirs)).Lobby.PlayersCount.ShouldBe(2u, "Somebody has sat down at the table that is hers");
    await dario.ShouldNotHearAsync<LobbyUpdatedPacket>(match);

    await dario.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match });
    (await dario.GetLobbiesAsync()).Lobbies.Select(lobby => lobby.Id).ShouldBe([theirs, table], ignoreOrder: true, "Whoever comes back sees all of them");
    (await visitor.RequestAsync<LeaveLobbyResponsePacket>(new LeaveLobbyPacket { LobbyId = table })).Result.ShouldBe(LobbyActionResult.Ok);
    await dario.ExpectAsync<LobbyDeletedPacket>(p => p.LobbyId == table);
    await clara.ShouldNotHearAsync<LobbyDeletedPacket>(match, p => p.LobbyId == table);
  }

  /// <summary>When a new version comes out everybody wants to get in at once. They stand in line, and nobody has to press the button again.</summary>
  [Fact]
  public async Task TestEverybodyGetsTheirTurnAtTheDoor() {
    await using var server = await TestServer.StartTempAsync();
    var people = await Task.WhenAll(Enumerable.Range(0, 60).Select(_ => server.ConnectAsync()));
    var answers = await Task.WhenAll(people.Select((person, i) => person.RegisterAsync($"line_{i}")));
    answers.ShouldAllBe(answer => answer.Ok);
    foreach (var person in people) person.Dispose();
  }

  [Fact]
  public async Task TestAFullHouseSaysSo() {
    using var db = new TempDatabase();
    using var server = new GameServer(0, "127.0.0.1", db.Path) { MostPeople = 1, PasswordRounds = TestServer.PASSWORD_ROUNDS, RoundInterval = TimeSpan.FromMilliseconds(20) };
    var run = server.RunAsync();
    var port = await server.Listening;
    using (var clara = await TestClient.ConnectAsync(port))
    using (var dario = await TestClient.ConnectAsync(port)) {
      (await clara.RegisterAsync("full_clara")).Ok.ShouldBeTrue();
      var answer = await dario.RegisterAsync("full_dario");
      (answer.Ok, answer.Retryable).ShouldBe((false, true), "There is no room, and it's nobody's fault");
      await clara.RequestAsync<AuthenticationPacket>(new LogoutPacket());
      (await dario.RegisterAsync("full_dario")).Ok.ShouldBeTrue("The name is still theirs, and they have been waiting at the door");
      (await clara.LoginAsync("full_clara")).ShouldSatisfyAllConditions(late => late.Ok.ShouldBeFalse(), late => late.Retryable.ShouldBeTrue());

      using var again = await TestClient.ConnectAsync(port);
      (await again.ResumeAsync(dario.Token)).Ok.ShouldBeTrue("Their line has gone, and they aren't one more: it's their own chair");
      await dario.ShouldBeDisconnectedAsync();
    }
    server.Stop();
    await run;
  }

  /// <summary>When even taking something back goes wrong the server stops, and says that it didn't want to: then somebody starts it again.</summary>
  [Fact]
  public async Task TestGivingUpIsNotStopping() {
    using var db = new TempDatabase();
    using (var server = new GameServer(0, "127.0.0.1", db.Path)) {
      var run = server.RunAsync();
      await server.Listening;
      server.GiveUp(new IOException("the disk is gone"));
      (await Should.ThrowAsync<InvalidOperationException>(run.WaitAsync(TimeSpan.FromSeconds(20)))).InnerException.ShouldBeOfType<IOException>();
    }
    using (var server = new GameServer(0, "127.0.0.1", db.Path)) {
      var run = server.RunAsync();
      await server.Listening;
      server.Stop();
      await run.WaitAsync(TimeSpan.FromSeconds(20));
    }
  }

  /// <summary>Somebody writes for a long time, and whoever only wants to look something up doesn't have to wait with them.</summary>
  [Fact]
  public async Task TestReadingDoesNotWaitForWriting() {
    using var db = new TempDatabase();
    using var store = db.Open();
    var clara = store.Accounts.Register("reads_clara", TestGames.PASSWORD);
    using var stranger = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db.Path};Pooling=False");
    stranger.Open();
    void Do(string sql) {
      using var command = stranger.CreateCommand();
      command.CommandText = sql;
      command.ExecuteNonQuery();
    }
    Do("BEGIN IMMEDIATE;");
    var writing = Task.Run(() => store.SaveState(new() { Games = { [1] = "a match" } }));
    var clock = Stopwatch.StartNew();
    for (var i = 0; i < 20; i++) store.Accounts.Resume(clara.Token).ShouldNotBeNull();
    store.State.LoadMatch(1).ShouldBeNull("Nobody has written it yet");
    clock.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    writing.IsCompleted.ShouldBeFalse();
    Do("COMMIT;");
    await writing;
    store.State.LoadMatch(1).ShouldBe("a match");
  }
}
