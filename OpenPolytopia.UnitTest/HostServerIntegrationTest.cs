namespace OpenPolytopia;

using Common;
using Common.Network.Packets;
using Shouldly;

/// <summary>The same table, seen by people who are connected to it.</summary>
public class HostServerIntegrationTest {
  private static async Task<ulong> SetTableAsync(TestClient host, uint seats, uint timer, params TestClient[] guests) {
    var id = (await host.CreateLobbyAsync(seats, timer)).LobbyId;
    foreach (var guest in guests)
      (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = id, Tribe = 1 })).Result.ShouldBe(LobbyActionResult.Ok);
    return id;
  }

  [Fact]
  public async Task TestEverybodySeesWhoIsThereAndTheNextOneTakesOver() {
    await using var server = await TestServer.StartTempAsync();
    var clara = await server.RegisterAsync("clara");
    using var dario = await server.RegisterAsync("dario");
    var id = await SetTableAsync(clara, 4, 0, dario);

    clara.Dispose();
    var alone = await dario.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == id && p.Lobby[clara.AccountId] is { Online: false });
    alone.Lobby.Host!.PlayerId.ShouldBe(dario.AccountId);
    (await dario.RequestAsync<HostActionResponsePacket>(new EmptySeatPacket { LobbyId = id, PlayerId = clara.AccountId })).Result.ShouldBe(LobbyActionResult.Ok);
    (await dario.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == id && p.Lobby[clara.AccountId] == null)).Lobby.Players.Single().PlayerId.ShouldBe(dario.AccountId);

    using var again = await server.ResumeAsync(clara.Token);
    (await again.GetLobbiesAsync()).Lobbies.Single(l => l.Id == id).Players.Single().Online.ShouldBeTrue();
    (await again.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.NotHost);
  }

  [Fact]
  public async Task TestTheMatchStartsWithoutTheFreeSeatsAndIsInTheListOfBoth() {
    var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56));
    await using var server = await TestServer.StartTempAsync(time);
    using var clara = await server.RegisterAsync("clara");
    using var dario = await server.RegisterAsync("dario");
    var id = await SetTableAsync(clara, 6, 1, dario);
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.NotEverybodyReady);
    (await dario.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = id, Ready = true })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.Ok);
    foreach (var player in (TestClient[])[clara, dario]) (await player.ExpectAsync<GameStartedPacket>(p => p.LobbyId == id)).Players.Count.ShouldBe(2);

    var games = await dario.GetMyGamesAsync();
    var game = games.Games.ShouldHaveSingleItem();
    (game.GameId, game.WorldSize, game.TimerMode, game.CurrentPlayer).ShouldBe((id, TestGames.WORLD_SIZE, 1u, 1u));
    game.Players.Select(p => (p.PlayerId, p.AccountId, p.Name, p.Alive, p.IsBot)).ShouldBe([(1u, clara.AccountId, clara.Name, true, false), (2u, dario.AccountId, dario.Name, true, false)]);
    TimeSpan.FromMilliseconds(game.DeadlineUnixMilliseconds - games.ServerUnixMilliseconds).TotalHours.ShouldBeInRange(23.9, 24.1);
    (await clara.EndTurnAsync(id)).Result.ShouldBe(Common.Gameplay.GameActionResult.Ok);
    (await dario.GetMyGamesAsync()).Games.Single().CurrentPlayer.ShouldBe(2u);
  }

  [Fact]
  public async Task TestTheNameOfTheTableStaysWithTheMatch() {
    await using var server = await TestServer.StartTempAsync();
    using var clara = await server.RegisterAsync("clara");
    using var dario = await server.RegisterAsync("dario");
    var id = await SetTableAsync(clara, 2, 1, dario);
    var first = (await dario.GetLobbiesAsync()).Lobbies.Single().Name;
    (await dario.RequestAsync<HostActionResponsePacket>(new RollNamePacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.NotHost);
    (await clara.RequestAsync<HostActionResponsePacket>(new RollNamePacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.Ok);
    var name = (await dario.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == id && p.Lobby.Name != first)).Lobby.Name;

    (await dario.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = id, Ready = true })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.Ok);
    await clara.ExpectAsync<GameStartedPacket>(p => p.LobbyId == id);
    (await dario.GetMyGamesAsync()).Games.ShouldHaveSingleItem().Name.ShouldBe(name);
    (await dario.RequestAsync<ActiveGamesPacket>(new GetActiveGamesPacket())).Games.ShouldHaveSingleItem().Name.ShouldBe(name);
    (await dario.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = id })).Result.ShouldBe(Common.Gameplay.GameActionResult.Ok);
    (await clara.RequestAsync<MatchHistoryPacket>(new GetMatchHistoryPacket())).Matches.ShouldHaveSingleItem().Name.ShouldBe(name);
  }

  [Fact]
  public async Task TestABotAnswersWhoCallsIt() {
    await using var server = await TestServer.StartTempAsync();
    using var clara = await server.RegisterAsync("clara");
    var id = await SetTableAsync(clara, 2, 2);
    (await clara.RequestAsync<BotActionResponsePacket>(new AddBotPacket { LobbyId = id, Difficulty = 1, Tribe = 1 })).Result.ShouldBe(LobbyActionResult.Ok);
    var bot = (await clara.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.PlayersCount == 2)).Lobby.Players[1];
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.Ok);
    var state = await clara.ExpectAsync<GameStatePacket>(p => p.GameId == id);
    state.Players[1].Name.ShouldBe(bot.Name);
    (await clara.TryReceiveAsync<GameClockPacket>(null, TimeSpan.FromMilliseconds(100))).ShouldBeNull("Without a clock there is nothing to tell");
    await clara.SendAsync(new ChatMessagePacket { GameId = id, Text = $"Hi {bot.Name}, sleep well?" });
    (await clara.ExpectAsync<ChatMessagePacket>(p => p.SenderId == clara.AccountId)).GameId.ShouldBe(id);
    var answer = await clara.ExpectAsync<ChatMessagePacket>(p => p.SenderId == bot.PlayerId);
    (answer.GameId, answer.SenderName).ShouldBe((id, bot.Name));
    Server.BotTalk.Lines(Server.BotCast.TemperOf(bot.Name), Server.BotTalk.Topic.Answer).ShouldContain(answer.Text);
  }

  [Fact]
  public async Task TestWhoLeavesTheBotsAloneSeesHowItEnded() {
    await using var server = await TestServer.StartTempAsync();
    using var clara = await server.RegisterAsync("resign_clara");
    var table = await clara.CreateLobbyAsync(maxPlayers: 3, timerMode: 2);
    for (var i = 0; i < 2; i++) await clara.RequestAsync<BotActionResponsePacket>(new AddBotPacket { LobbyId = table.LobbyId, Difficulty = 1, Tribe = uint.MaxValue });
    await clara.SendAsync(new StartLobbyPacket { LobbyId = table.LobbyId });
    await clara.ExpectAsync<GameStatePacket>(timeout: TimeSpan.FromSeconds(30));
    await clara.SendAsync(new ResignGamePacket { GameId = table.LobbyId });
    var end = await clara.ExpectAsync<GameOverPacket>();
    end.Winner.ShouldBeOneOf(2u, 3u);
    (await clara.GetMyGamesAsync()).Games.ShouldBeEmpty();
  }

  [Fact]
  public async Task TestABotGivesAdviceWithoutTouchingAnything() {
    var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56));
    await using var server = await TestServer.StartTempAsync(time);
    using var clara = await server.RegisterAsync("advice_clara");
    var table = await clara.CreateLobbyAsync(timerMode: 2);
    await clara.RequestAsync<BotActionResponsePacket>(new AddBotPacket { LobbyId = table.LobbyId, Difficulty = 1, Tribe = uint.MaxValue });
    await clara.SendAsync(new StartLobbyPacket { LobbyId = table.LobbyId });
    var before = await clara.ExpectAsync<GameStatePacket>(timeout: TimeSpan.FromSeconds(30));
    var advice = await clara.RequestAsync<AdvicePacket>(new AskAdvicePacket { GameId = table.LobbyId });
    (advice.GameId, advice.Adviser).ShouldBe((table.LobbyId, 2u));
    advice.Advice.ShouldNotBe(Advice.EndTurn, "At the beginning there is always something to do");
    var after = await clara.GetStateAsync(table.LobbyId);
    (after.Turn, after.CurrentPlayer, after.Players[0].Stars).ShouldBe((before.Turn, before.CurrentPlayer, before.Players[0].Stars));
    after.Tiles.ShouldBe(before.Tiles);
    after.Troops.ShouldBe(before.Troops);

    // Not all the time, and not when it's somebody else's turn.
    await clara.SendAsync(new AskAdvicePacket { GameId = table.LobbyId });
    (await clara.TryReceiveAsync<AdvicePacket>(null, TimeSpan.FromMilliseconds(150))).ShouldBeNull();
    time.Advance(TimeSpan.FromSeconds(1));
    await clara.RequestAsync<AdvicePacket>(new AskAdvicePacket { GameId = table.LobbyId });

    // People who play against each other have to think with their own heads.
    using var match = await server.StartMatchAsync("advice_dario", "advice_bea");
    await match.A.SendAsync(new AskAdvicePacket { GameId = match.Id });
    (await match.A.TryReceiveAsync<AdvicePacket>(null, TimeSpan.FromMilliseconds(150))).ShouldBeNull();
  }

  [Fact]
  public async Task TestTokensAreThrownByWhoIsPlayingAndNotAllAtOnce() {
    var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56));
    await using var server = await TestServer.StartTempAsync(time);
    using var match = await server.StartMatchAsync("token_clara", "token_dario");
    using var stranger = await server.RegisterAsync("token_eve");
    await stranger.SendAsync(new ReactionPacket { GameId = match.Id, Reaction = Reaction.Angry });
    await match.B.SendAsync(new ReactionPacket { GameId = match.Id, PlayerId = 1, Reaction = Reaction.Duck });
    foreach (var player in (TestClient[])[match.A, match.B]) {
      var seen = await player.ExpectAsync<ReactionPacket>();
      (seen.GameId, seen.PlayerId, seen.Reaction).ShouldBe((match.Id, 2u, Reaction.Duck), "It was Dario, whatever he says");
    }
    await match.B.SendAsync(new ReactionPacket { GameId = match.Id, Reaction = Reaction.Laugh });
    await match.A.SendAsync(new ReactionPacket { GameId = match.Id, Reaction = (Reaction)99 });
    (await match.A.TryReceiveAsync<ReactionPacket>(null, TimeSpan.FromMilliseconds(200))).ShouldBeNull("One at a time");
    time.Advance(TimeSpan.FromSeconds(2));
    await match.B.SendAsync(new ReactionPacket { GameId = match.Id, Reaction = Reaction.Laugh });
    (await match.A.ExpectAsync<ReactionPacket>()).Reaction.ShouldBe(Reaction.Laugh);
    (await stranger.TryReceiveAsync<ReactionPacket>(null, TimeSpan.Zero)).ShouldBeNull();
  }

  [Fact]
  public async Task TestWhatIsSaidAtATableStaysThere() {
    await using var server = await TestServer.StartTempAsync();
    using var clara = await server.RegisterAsync("clara");
    using var dario = await server.RegisterAsync("dario");
    using var stranger = await server.RegisterAsync("eve");
    var id = await SetTableAsync(clara, 4, 0, dario);
    await stranger.SendAsync(new ChatMessagePacket { LobbyId = id, Text = "let me in" });
    await dario.SendAsync(new ChatMessagePacket { LobbyId = id, Text = "ciao" });
    foreach (var player in (TestClient[])[clara, dario]) {
      var said = await player.ExpectAsync<ChatMessagePacket>();
      (said.LobbyId, said.GameId, said.SenderName, said.Text).ShouldBe((id, 0ul, dario.Name, "ciao"));
    }
    (await stranger.TryReceiveAsync<ChatMessagePacket>(null, TimeSpan.FromMilliseconds(200))).ShouldBeNull();
  }

  [Fact]
  public async Task TestAnEmptyLiveTableIsClearedAway() {
    var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56));
    await using var server = await TestServer.StartTempAsync(time);
    var clara = await server.RegisterAsync("clara");
    using var dario = await server.RegisterAsync("dario");
    var (live, daily) = (await SetTableAsync(clara, 2, 0), await SetTableAsync(clara, 2, 1));
    clara.Dispose();
    await dario.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Id == live && !p.Lobby.Players[0].Online);
    // The server looks around once a second, and its time starts running when it notices.
    LobbyDeletedPacket? gone = null;
    for (var i = 0; gone == null && i < 10; i++) {
      time.Advance(Server.GameServer.ABANDONED_LOBBY_TIMEOUT);
      gone = await dario.TryReceiveAsync<LobbyDeletedPacket>(null, TimeSpan.FromSeconds(2));
    }
    gone.ShouldNotBeNull().LobbyId.ShouldBe(live);
    (await dario.GetLobbiesAsync()).Lobbies.Select(l => l.Id).ShouldBe([daily]);
  }
}
