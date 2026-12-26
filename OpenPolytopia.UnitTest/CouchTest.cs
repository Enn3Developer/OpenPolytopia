namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Server;
using Shouldly;
using Xunit;

/// <summary>Who goes away and comes back, and who shares a computer with others.</summary>
public class CouchTest {
  /// <summary>What comes for somebody who opens a match again: how they left it, the news, and how it is now.</summary>
  private static async Task<(GameStatePacket Then, List<IPacket> News, GameStatePacket Now)> ComeBackAsync(TestClient player, ulong gameId) {
    await player.SendAsync(new JoinGamePacket { GameId = gameId });
    return await ReadStoryAsync(player, gameId);
  }

  private static async Task<(GameStatePacket Then, List<IPacket> News, GameStatePacket Now)> ReadStoryAsync(TestClient player, ulong gameId) {
    var missed = await player.ExpectAsync<MissedPacket>(p => p.GameId == gameId);
    var then = await player.ExpectAsync<GameStatePacket>(p => p.GameId == gameId);
    List<IPacket> news = [];
    for (var i = 0; i < missed.Count; i++) news.Add(await player.ExpectAsync<IPacket>(p => p is TurnStartedPacket or TroopMovedPacket or ChatMessagePacket or ReactionPacket or TroopTrainedPacket or TechResearchedPacket));
    return (then, news, await player.ExpectAsync<GameStatePacket>(p => p.GameId == gameId));
  }

  [Fact]
  public async Task TestWhoComesBackGetsToSeeWhatTheyMissed() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("away_clara", "away_dario");
    await match.B.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match.Id });

    // While Dario is out of the room, Clara says something and ends her turn.
    await match.A.SendAsync(new ChatMessagePacket { GameId = match.Id, Text = "Take your time" });
    await match.A.ExpectAsync<ChatMessagePacket>();
    (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    await match.A.ExpectAsync<TurnStartedPacket>();

    var (then, news, now) = await ComeBackAsync(match.B, match.Id);
    (then.CurrentPlayer, now.CurrentPlayer).ShouldBe((1u, 2u));
    news.Select(packet => packet.GetType()).ShouldBe([typeof(ChatMessagePacket), typeof(TurnStartedPacket)]);
    then.Players.Single(p => p.PlayerId == 2).ResearchedTechs.ShouldBe(now.Players.Single(p => p.PlayerId == 2).ResearchedTechs);

    // Now that he is there he has not missed anything.
    await match.B.SendAsync(new JoinGamePacket { GameId = match.Id });
    await match.B.ExpectAsync<GameStatePacket>(p => p.GameId == match.Id);
    (await match.B.TryReceiveAsync<MissedPacket>(null, TimeSpan.FromMilliseconds(100))).ShouldBeNull();
  }

  [Fact]
  public async Task TestFriendsShareAComputer() {
    await using var server = await TestServer.StartTempAsync(house: TestGames.PASSWORD);
    using var clara = await server.RegisterAsync("couch_clara");
    var table = await clara.CreateLobbyAsync(maxPlayers: 2, timerMode: 2);
    async Task<LobbyActionResult> SeatAsync(string name) =>
      (await clara.RequestAsync<HostActionResponsePacket>(new SeatFriendPacket { LobbyId = table.LobbyId, Name = name, Tribe = uint.MaxValue })).Result;
    (await SeatAsync("no spaces, please")).ShouldBe(LobbyActionResult.InvalidParameters);
    (await SeatAsync("Dario")).ShouldBe(LobbyActionResult.Ok);
    (await SeatAsync("Dario")).ShouldBe(LobbyActionResult.AlreadyJoinedLobby);
    (await SeatAsync("Bea")).ShouldBe(LobbyActionResult.LobbyFull);
    var lobby = (await clara.GetLobbiesAsync()).Lobbies.Single();
    var dario = lobby.Players[1];
    (dario.Name, dario.Ready, dario.Online, dario.IsBot).ShouldBe(("Dario", true, true, false));

    // Clara puts him in another tribe because he asks her to, and he stays ready.
    var tribe = (dario.Tribe + 1) % 12;
    (await clara.RequestAsync<HostActionResponsePacket>(new ChangeSeatPacket { LobbyId = table.LobbyId, PlayerId = dario.PlayerId, Tribe = tribe })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = table.LobbyId })).Result.ShouldBe(LobbyActionResult.Ok);
    var hers = await clara.ExpectAsync<GameStatePacket>(p => p.GameId == table.LobbyId, TimeSpan.FromSeconds(30));
    hers.Players[1].Tribe.ShouldBe(tribe);
    (await clara.EndTurnAsync(table.LobbyId)).Result.ShouldBe(GameActionResult.Ok);
    (await clara.EndTurnAsync(table.LobbyId)).Result.ShouldBe(GameActionResult.NotYourTurn);

    // It's Dario's turn: he takes the computer, and sees his own land from the beginning.
    await clara.SendAsync(new SitDownPacket { GameId = table.LobbyId, PlayerId = 2 });
    var sat = await clara.ExpectAsync<SatDownPacket>();
    (sat.AccountId, sat.Name).ShouldBe((dario.PlayerId, "Dario"));
    var (_, news, his) = await ReadStoryAsync(clara, table.LobbyId);
    news.Single().ShouldBeOfType<TurnStartedPacket>().PlayerId.ShouldBe(2u);
    his.FogMask.ShouldNotBe(hers.FogMask, "Not what Clara sees");
    (await clara.EndTurnAsync(table.LobbyId)).Result.ShouldBe(GameActionResult.Ok);

    // Then it's hers again, and in the lobby too.
    await clara.SendAsync(new SitDownPacket { GameId = table.LobbyId, PlayerId = 1 });
    (await clara.ExpectAsync<SatDownPacket>()).AccountId.ShouldBe(clara.AccountId);
    await clara.SendAsync(new SitDownPacket { GameId = table.LobbyId, PlayerId = 2 });
    await clara.ExpectAsync<SatDownPacket>();
    await clara.SendAsync(new SitDownPacket());
    (await clara.ExpectAsync<SatDownPacket>()).Name.ShouldBe(clara.Name);
  }

  [Fact]
  public async Task TestEverybodyAtTheComputerPaintsTheirOwnSet() {
    await using var server = await TestServer.StartTempAsync(house: TestGames.PASSWORD);
    using var clara = await server.RegisterAsync("brush_clara");
    var table = await clara.CreateLobbyAsync(maxPlayers: 2, timerMode: (uint)TurnTimerMode.None);
    (await clara.RequestAsync<HostActionResponsePacket>(new SeatFriendPacket { LobbyId = table.LobbyId, Name = "Dario", Tribe = uint.MaxValue })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = table.LobbyId })).Result.ShouldBe(LobbyActionResult.Ok);
    await clara.ExpectAsync<GameStatePacket>(p => p.GameId == table.LobbyId, TimeSpan.FromSeconds(30));
    async Task<(Kit, long)> SitAsync(uint player) {
      await clara.SendAsync(new SitDownPacket { GameId = table.LobbyId, PlayerId = player });
      var sat = await clara.ExpectAsync<SatDownPacket>();
      return (sat.Kit, sat.KitChangedAt);
    }

    var (hers, his, now) = (new Kit { Paint = 3, Symbol = CrestSymbol.Owl }, new Kit { Paint = 9, Symbol = CrestSymbol.Crab }, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    await clara.SendAsync(new SetKitPacket { Kit = hers, ChangedAt = now });
    (await SitAsync(2)).ShouldBe((default, 0L), "Dario has never held a brush");
    await clara.SendAsync(new SetKitPacket { Kit = his, ChangedAt = now - 1 });
    (await SitAsync(1)).ShouldBe((hers, now));
    (await SitAsync(2)).ShouldBe((his, now - 1));
  }

  [Fact]
  public async Task TestWhoIsSomewhereElseIsCalledBack() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("busy_clara", "busy_dario");
    await match.B.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match.Id });
    (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    var call = await match.B.ExpectAsync<YourTurnPacket>();
    (call.GameId, call.PlayerName, call.GameName.Length > 0).ShouldBe((match.Id, match.B.Name, true));

    // Nobody has to be called when they are there, and nobody hears about the turns of the others.
    await match.B.SendAsync(new JoinGamePacket { GameId = match.Id });
    await match.B.ExpectAsync<GameStatePacket>(p => p.GameId == match.Id);
    (await match.B.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    (await match.B.TryReceiveAsync<YourTurnPacket>(null, TimeSpan.FromMilliseconds(150))).ShouldBeNull();
    (await match.A.TryReceiveAsync<YourTurnPacket>(null, TimeSpan.FromMilliseconds(50))).ShouldBeNull();
  }

  [Fact]
  public async Task TestWhoIsReplacedKnowsWhy() {
    await using var server = await TestServer.StartTempAsync();
    using var clara = await server.RegisterAsync("double_clara");
    using var again = await TestClient.ConnectAsync(server);
    (await again.LoginAsync(clara.Name)).Ok.ShouldBeTrue();
    await clara.ExpectAsync<ElsewherePacket>();
    (await again.GetMyGamesAsync()).Games.ShouldBeEmpty("The last one who comes in stays");
  }

  [Fact]
  public async Task TestABotStandsUpForAFriend() {
    await using var server = await TestServer.StartTempAsync(house: TestGames.PASSWORD);
    using var clara = await server.RegisterAsync("polite_clara");
    var table = await clara.CreateLobbyAsync(maxPlayers: 3, timerMode: 2);
    async Task<LobbyActionResult> SeatAsync(string name) =>
      (await clara.RequestAsync<HostActionResponsePacket>(new SeatFriendPacket { LobbyId = table.LobbyId, Name = name, Tribe = uint.MaxValue })).Result;
    async Task<List<LobbyPlayerData>> PlayersAsync() => (await clara.GetLobbiesAsync()).Lobbies.Single().Players;
    for (var i = 0; i < 2; i++) await clara.SendAsync(new AddBotPacket { LobbyId = table.LobbyId, Difficulty = 2, Tribe = uint.MaxValue });
    (await SeatAsync("Dario")).ShouldBe(LobbyActionResult.Ok);
    var players = await PlayersAsync();
    players.Count.ShouldBe(3);
    (players[1].IsBot, players[2].Name).ShouldBe((true, "Dario"), "The last one that came");

    // Nobody stands up for who is sitting already, nor for a name that can't be.
    (await SeatAsync("Dario")).ShouldBe(LobbyActionResult.AlreadyJoinedLobby);
    (await SeatAsync("not a name")).ShouldBe(LobbyActionResult.InvalidParameters);
    (await PlayersAsync()).Count(p => p.IsBot).ShouldBe(1);
    (await SeatAsync("Bea")).ShouldBe(LobbyActionResult.Ok);
    (await SeatAsync("Tom")).ShouldBe(LobbyActionResult.LobbyFull, "People don't stand up");
  }

  [Fact]
  public async Task TestNobodyTakesTheSeatOfSomebodyElseOnARealServer() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("real_clara", "real_dario");
    await match.A.SendAsync(new SitDownPacket { GameId = match.Id, PlayerId = 2 });
    (await match.A.TryReceiveAsync<SatDownPacket>(null, TimeSpan.FromMilliseconds(200))).ShouldBeNull();
    (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok, "She is still herself");
    var table = await match.A.CreateLobbyAsync();
    (await match.A.RequestAsync<HostActionResponsePacket>(new SeatFriendPacket { LobbyId = table.LobbyId, Name = "Bea" })).Result.ShouldBe(LobbyActionResult.InvalidParameters);
    (await match.A.CreateLobbyAsync(timerMode: (uint)TurnTimerMode.None)).Result.ShouldBe(LobbyActionResult.InvalidParameters, "Somebody would go away, and nobody could go on");
  }

  [Fact]
  public void TestALongAbsenceOnlyKeepsTheEnd() {
    var absence = new Absence([1, 2, 3]);
    var news = new ChatMessagePacket { Text = new string('x', 200) };
    var count = 0;
    while (!absence.IsTooLong) {
      absence.Add(news);
      count++;
    }
    count.ShouldBeInRange(100, 400);
    absence.Count.ShouldBe(count);
    // A connection only has room for 256 things that are waiting to be sent, and closes when there are more.
    var parcels = absence.Parcels.ToList();
    parcels.Count.ShouldBeLessThan(10);
    parcels.Sum(parcel => parcel.Length).ShouldBe(count * PacketProtocol.FramePacket(news).Length);
  }

  [Fact]
  public async Task TestATableAtHomeGoesAwayWithWhoSetIt() {
    await using var server = await TestServer.StartTempAsync(house: TestGames.PASSWORD);
    using var clara = await server.RegisterAsync("ghost_clara");
    var table = await clara.CreateLobbyAsync(maxPlayers: 3, timerMode: (uint)TurnTimerMode.None);
    (await clara.RequestAsync<HostActionResponsePacket>(new SeatFriendPacket { LobbyId = table.LobbyId, Name = "Dario", Tribe = uint.MaxValue })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.RequestAsync<LeaveLobbyResponsePacket>(new LeaveLobbyPacket { LobbyId = table.LobbyId })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.GetLobbiesAsync()).Lobbies.ShouldBeEmpty("Dario was only there because of her");
  }

  [Fact]
  public async Task TestTheSamePersonCanBeInTwoWindows() {
    await using var server = await TestServer.StartTempAsync(house: TestGames.PASSWORD);
    using var clara = await server.RegisterAsync("twice_clara");
    using var dario = await server.RegisterAsync("twice_dario");
    var table = await clara.CreateLobbyAsync(timerMode: (uint)TurnTimerMode.None);
    (await clara.RequestAsync<HostActionResponsePacket>(new SeatFriendPacket { LobbyId = table.LobbyId, Name = dario.Name, Tribe = uint.MaxValue })).Result.ShouldBe(LobbyActionResult.Ok);
    (await clara.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = table.LobbyId })).Result.ShouldBe(LobbyActionResult.Ok);
    await clara.ExpectAsync<GameStatePacket>(p => p.GameId == table.LobbyId, TimeSpan.FromSeconds(30));
    (await clara.EndTurnAsync(table.LobbyId)).Result.ShouldBe(GameActionResult.Ok);
    await clara.SendAsync(new SitDownPacket { GameId = table.LobbyId, PlayerId = 2 });
    (await clara.ExpectAsync<SatDownPacket>()).AccountId.ShouldBe(dario.AccountId);

    // In the other window Dario wants to play against a bot.
    var other = await dario.CreateLobbyAsync(timerMode: (uint)TurnTimerMode.None);
    (await dario.RequestAsync<BotActionResponsePacket>(new AddBotPacket { LobbyId = other.LobbyId, Difficulty = 1, Tribe = uint.MaxValue })).Result.ShouldBe(LobbyActionResult.Ok);
    (await dario.RequestAsync<HostActionResponsePacket>(new StartLobbyPacket { LobbyId = other.LobbyId })).Result.ShouldBe(LobbyActionResult.Ok);
    await TestPolling.UntilAsync(async () => (await dario.GetMyGamesAsync()).Games.Any(game => game.GameId == other.LobbyId), TimeSpan.FromSeconds(30), "The match never starts");
  }
}
