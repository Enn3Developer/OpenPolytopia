namespace OpenPolytopia;

using System.Text.Json.Nodes;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

public class ServerPersistenceFailureTest {
  /// <summary>
  /// While somebody holds it, it breaks every second time that anybody looks at it. The server looks once before it does something and once
  /// afterwards, so everything goes wrong when it's already done.
  /// </summary>
  private sealed class BrokenClock : TimeProvider {
    private int _looks;
    private volatile bool _isHeld;
    public void Hold(bool isHeld) => (_looks, _isHeld) = (0, isHeld);
    public override DateTimeOffset GetUtcNow() => _isHeld && Interlocked.Increment(ref _looks) % 2 == 0 ? throw new InvalidOperationException("The clock is broken") : base.GetUtcNow();
  }

  /// <summary>
  /// A match that goes back to what was saved last loses what isn't saved: the news for whoever is away, and the past of whoever watches it
  /// with a delay. Whoever doesn't play in it can't make that happen, whatever they ask for and however badly it ends.
  /// </summary>
  [Fact]
  public async Task TestAStrangerCannotTurnAMatchBack() {
    var clock = new BrokenClock();
    await using var server = await TestServer.StartTempAsync(clock);
    using var match = await server.StartMatchAsync("back_clara", "back_dario");
    string token;
    using (var stranger = await server.RegisterAsync("back_mallory")) token = stranger.Token;
    (await match.A.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match.Id })).Result.ShouldBe(GameActionResult.Ok);
    await match.B.RequestAsync<ChatMessagePacket>(new ChatMessagePacket { GameId = match.Id, Text = "Take your time" });

    var id = match.Id;
    foreach (var packet in (IPacket[])[
      new RenameCityPacket { GameId = id, Name = "Mine" }, new ChatMessagePacket { GameId = id, Text = "Hello" }, new MapPingPacket { GameId = id }, new JoinGamePacket { GameId = id },
      new GetGameStatePacket { GameId = id }, new SpectateGamePacket { GameId = id }, new StopSpectatePacket { GameId = id }, new LeaveGamePacket { GameId = id }, new ResignGamePacket { GameId = id },
      new HurryPacket { GameId = id }, new ReactionPacket { GameId = id, Reaction = Reaction.Duck }, new AskAdvicePacket { GameId = id }, new EndTurnPacket { GameId = id },
      new DiplomacyActionPacket { GameId = id, TargetPlayerId = 1 }]) {
      using var stranger = await server.ResumeAsync(token);
      clock.Hold(true);
      await stranger.SendAsync(packet);
      await stranger.ShouldBeDisconnectedAsync();
      clock.Hold(false);

      await match.A.SendAsync(new JoinGamePacket { GameId = id });
      (await match.A.ExpectAsync<IPacket>(p => p is MissedPacket or GameStatePacket)).ShouldBeOfType<MissedPacket>($"{packet.GetType().Name} has turned it back").Count.ShouldBe(1u);
      await match.A.ExpectAsync<ChatMessagePacket>();
      await match.A.ExpectAsync<GameStatePacket>();
      await match.A.ExpectAsync<GameStatePacket>();
      // And once more: she goes away, and he says it again.
      await match.A.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = id });
      await match.B.RequestAsync<ChatMessagePacket>(new ChatMessagePacket { GameId = id, Text = "Take your time" });
    }
  }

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
    var (ends, isBusy) = (0, true);
    Outcome Count(GameSession session, int bot, BotTurnContext context) {
      var step = BotBrain.ExecuteNextStep(session, bot, context);
      if (session.Game.CurrentPlayer != 3) return step;
      // Just before it's written down.
      if (Volatile.Read(ref isBusy)) db.ExecSql("CREATE TRIGGER IF NOT EXISTS busy BEFORE UPDATE ON games BEGIN SELECT RAISE(ABORT, 'busy'); END;");
      Interlocked.Increment(ref ends);
      return step;
    }
    await using var server = await TestServer.StartAsync(db.Path, brain: Count);
    using var clara = await server.RegisterAsync("stuck_clara");
    var game = (await clara.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId;
    await clara.JoinGameAsync(game);
    (await clara.EndTurnAsync(game)).Result.ShouldBe(GameActionResult.Ok);
    await TestPolling.UntilAsync(() => Task.FromResult(Volatile.Read(ref ends) > 1), TimeSpan.FromSeconds(20), "It doesn't even try again");
    Volatile.Write(ref isBusy, false);
    db.ExecSql("DROP TRIGGER busy;");
    await TestPolling.UntilAsync(async () => (await clara.JoinGameAsync(game)).CurrentPlayer == 1, TimeSpan.FromSeconds(10), "The bot never wakes up again");
  }

  /// <summary>A match is worth more than its replay. If somebody can't read the recording any more it begins anew, and everybody can go on.</summary>
  [Theory]
  [InlineData(true), InlineData(false)]
  public async Task TestABadRecordingIsOnlyARecording(bool isFromBefore) {
    using var db = new TempDatabase();
    string clara;
    ulong id;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var match = await server.StartMatchAsync("torn_clara", "torn_dario");
      (clara, id) = (match.A.Token, match.Id);
      await TestGames.NextRoundAsync(id, 1, match.A, match.B);
    }
    if (isFromBefore) {
      db.UnfoldMatches();
      db.ExecSql($"UPDATE games SET state = json_set(state, '$.Recording', '{Convert.ToBase64String([1, 2, 3, 4, 5])}') WHERE id = {id};");
    }
    else db.ExecSql($"UPDATE recordings SET bytes = x'0102030405' WHERE game_id = {id} AND page = 0;");
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var player = await server.ResumeAsync(clara);
      (await player.JoinGameAsync(id)).Turn.ShouldBe(2u);
      (await player.EndTurnAsync(id)).Result.ShouldBe(GameActionResult.Ok);
      (await player.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = id })).Result.ShouldBe(GameActionResult.Ok);
      var replay = Replay.Read(await player.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = id })).ShouldNotBeNull();
      (replay.Frames[0].Event, replay.Frames[0].Turn, replay.Frames[^1].Event).ShouldBe((ReplayEvent.Board, 2u, ReplayEvent.End), "From here on it's all there");
    }
  }

  /// <summary>Whatever somebody has done to a row of the old database, the others move to the new one.</summary>
  [Fact]
  public async Task TestABadRowDoesNotKeepAnybodyInTheOldDatabase() {
    using var db = new TempDatabase();
    string clara;
    ulong good, bad;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var one = await server.StartMatchAsync("moves_clara", "moves_dario");
      using var two = await server.StartMatchAsync("stays_bea", "stays_fern");
      (clara, good, bad) = (one.A.Token, one.Id, two.Id);
    }
    db.UnfoldMatches();
    db.ExecSql($"UPDATE games SET state = 'half a ma' WHERE id = {bad};");
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var player = await server.ResumeAsync(clara);
      await player.JoinGameAsync(good);
      (await player.EndTurnAsync(good)).Result.ShouldBe(GameActionResult.Ok);
    }
    using var store = db.Open();
    store.State.LoadMatch(bad).ShouldBe("half a ma");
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
    db.ChangeMatch(bad, match => match["Game"]!["Players"]![0]!["ResearchedTechs"] = new JsonArray("a_technology_that_is_gone"));
    string Kept() {
      using var store = db.Open();
      return store.State.LoadMatch(bad).ShouldNotBeNull();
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
