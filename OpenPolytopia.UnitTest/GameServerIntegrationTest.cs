namespace OpenPolytopia;

using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

public class GameServerIntegrationTest {
  [Fact]
  public async Task TestAccountRegistrationLoginDuplicateAndUnauthenticatedKick() {
    await using var server = await TestServer.StartTempAsync();
    using var first = await server.ConnectAsync();
    var username = TestGames.UniqueName("alice");
    var reg = await first.RegisterAsync(username);
    (reg.Ok, reg.Name, reg.PlayerId != 0, string.IsNullOrEmpty(reg.Token)).ShouldBe((true, username, true, false));

    using var second = await server.ConnectAsync();
    (await second.RegisterAsync(username)).Ok.ShouldBeFalse();
    (await second.RegisterAsync(username.ToUpperInvariant())).Ok.ShouldBeFalse();
    (await second.LoginAsync(username, "wrong password!")).Ok.ShouldBeFalse();
    (await second.LoginAsync(TestGames.UniqueName("nobody"))).Ok.ShouldBeFalse();
    var login = await second.LoginAsync(username);
    (login.Ok, login.PlayerId).ShouldBe((true, reg.PlayerId));

    using var unauth = await server.ConnectAsync();
    await unauth.SendAsync(new GetLobbiesPacket());
    await unauth.ShouldBeDisconnectedAsync();
  }

  [Fact]
  public async Task TestSessionResumesAfterDisconnectAndAcrossRestart() {
    using var db = new TempDatabase();
    string token, username;
    uint accountId;
    await using (var first = await TestServer.StartAsync(db.Path)) {
      using (var client = await first.RegisterAsync("dave")) (token, accountId, username) = (client.Token, client.AccountId, client.Name);
      using var reconnected = await first.ConnectAsync();
      var same = await reconnected.ResumeAsync(token);
      (same.Ok, same.PlayerId, same.Name).ShouldBe((true, accountId, username));
    }
    await using var second = await TestServer.StartAsync(db.Path);
    using var resuming = await second.ResumeAsync(token);
    resuming.AccountId.ShouldBe(accountId);
    using var logging = await second.ConnectAsync();
    (await logging.LoginAsync(username)).PlayerId.ShouldBe(accountId);
  }

  [Fact]
  public async Task TestLobbyMembershipSurvivesRestartAndMultipleLobbiesWork() {
    using var db = new TempDatabase();
    ulong lobbyId;
    string token;
    uint accountId;
    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var client = await first.RegisterAsync("frank");
      (token, accountId) = (client.Token, client.AccountId);
      var created = await client.CreateLobbyAsync();
      created.Result.ShouldBe(LobbyActionResult.Ok);
      lobbyId = created.LobbyId;
    }
    await using var second = await TestServer.StartAsync(db.Path);
    using var alice = await second.ResumeAsync(token);
    var lobby = (await alice.GetLobbiesAsync()).Lobbies.SingleOrDefault(c => c.Id == lobbyId).ShouldNotBeNull();
    (lobby.MaxPlayers, lobby.WorldSize).ShouldBe((2u, TestGames.WORLD_SIZE));
    lobby.Players.Select(p => p.PlayerId).ShouldContain(accountId);
    (await alice.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = lobbyId, Tribe = 0 }))
      .Result.ShouldBe(LobbyActionResult.AlreadyJoinedLobby);

    using var bob = await second.RegisterAsync("hank");
    var other = await bob.CreateLobbyAsync();
    (other.Result, other.LobbyId != lobbyId).ShouldBe((LobbyActionResult.Ok, true));
    (await alice.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = other.LobbyId, Tribe = 0 }))
      .Result.ShouldBe(LobbyActionResult.Ok);
    (await alice.GetLobbiesAsync()).Lobbies.Count(l => l[alice.AccountId] != null).ShouldBe(2);
    (await alice.RequestAsync<LeaveLobbyResponsePacket>(new LeaveLobbyPacket { LobbyId = other.LobbyId }))
      .Result.ShouldBe(LobbyActionResult.Ok);
    var mine = (await alice.GetLobbiesAsync()).Lobbies.Where(l => l[alice.AccountId] != null).ToList();
    (mine.Count, mine[0].Id).ShouldBe((1, lobbyId));
  }

  [Fact]
  public async Task TestTwoPlayerGameStartsKeepsRunningAndRefusesNonMembers() {
    await using var server = await TestServer.StartTempAsync();
    using var m = await server.StartMatchAsync("iris", "jack");
    var state = await m.A.GetStateAsync(m.Id);
    (state.Result, state.WorldSize, state.Over, state.CurrentPlayer, state.Players.Count, state.Tiles.Length)
      .ShouldBe((GameActionResult.Ok, TestGames.WORLD_SIZE, false, 1u, 2, (int)(TestGames.WORLD_SIZE * TestGames.WORLD_SIZE)));
    state.Players.Single(p => p.Name == m.A.Name).PlayerId.ShouldBe(1u);
    state.Players.Single(p => p.Name == m.B.Name).PlayerId.ShouldBe(2u);
    state.Players.ShouldAllBe(p => p.Alive);
    (await m.A.GetLobbiesAsync()).Lobbies.ShouldNotContain(l => l.Id == m.Id);

    using var stranger = await server.RegisterAsync("mallory");
    var refused = await stranger.JoinGameAsync(m.Id, expectOk: false);
    (refused.Result, refused.Tiles.Length).ShouldBe((GameActionResult.NotInGame, 0));
    (await stranger.JoinGameAsync(m.Id + 1000, expectOk: false)).Result.ShouldBe(GameActionResult.GameNotFound);
    (await stranger.GetStateAsync(m.Id)).Result.ShouldBe(GameActionResult.NotInGame);
    (await stranger.EndTurnAsync(m.Id)).Result.ShouldBe(GameActionResult.NotInGame);
    (await stranger.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = m.Id })).Result.ShouldBe(GameActionResult.NotInGame);
    (await stranger.GetMyGamesAsync()).GameIds.ShouldBeEmpty();

    (await m.A.TryReceiveAsync<GameOverPacket>(null, TimeSpan.FromSeconds(7))).ShouldBeNull();
    (await m.A.TryReceiveAsync<TurnStartedPacket>(null, TimeSpan.Zero)).ShouldBeNull();
    (await m.A.GetStateAsync(m.Id)).Turn.ShouldBe(state.Turn);
  }

  [Fact]
  public async Task TestLeavingKeepsSeatAndAnAccountKeepsOneSeatPerGame() {
    await using var server = await TestServer.StartTempAsync();
    using var m = await server.StartMatchAsync("nina", "oscar");
    var before = await m.A.GetStateAsync(m.Id);

    var left = await m.A.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = m.Id });
    (left.Result, left.GameId).ShouldBe((GameActionResult.Ok, m.Id));
    (await m.A.GetMyGamesAsync()).GameIds.ShouldContain(m.Id);
    (await m.A.GetStateAsync(m.Id)).Result.ShouldBe(GameActionResult.NotInGame);

    var rejoined = await m.A.JoinGameAsync(m.Id);
    (rejoined.GameId, rejoined.Turn, rejoined.CurrentPlayer).ShouldBe((m.Id, before.Turn, before.CurrentPlayer));
    rejoined.Tiles.ShouldBe(before.Tiles);
    rejoined.Troops.ShouldBe(before.Troops);
    rejoined.Players.Single(p => p.PlayerId == 1).Alive.ShouldBeTrue();

    var second = await TestGames.StartGameAsync(m.B, m.A);
    second.ShouldNotBe(m.Id);
    (await m.A.GetMyGamesAsync()).GameIds.OrderBy(id => id).ShouldBe(new[] { m.Id, second }.OrderBy(id => id));
    (await m.A.GetStateAsync(m.Id)).Players.Single(p => p.Name == m.A.Name).PlayerId.ShouldBe(1u);
    (await m.A.GetStateAsync(second)).Players.Single(p => p.Name == m.A.Name).PlayerId.ShouldBe(2u);
    (await m.A.EndTurnAsync(second)).Result.ShouldBe(GameActionResult.NotYourTurn);
    (await m.A.EndTurnAsync(m.Id)).Result.ShouldBe(GameActionResult.Ok);
    (await m.B.ExpectAsync<TurnStartedPacket>(p => p.GameId == m.Id)).PlayerId.ShouldBe(2u);
    (await m.A.GetStateAsync(second)).CurrentPlayer.ShouldBe(1u);
  }

  [Fact]
  public async Task TestMovesAndTurnsSurviveAServerRestart() {
    using var db = new TempDatabase();
    ulong gameId;
    string aliceToken, bobToken;
    uint movedTurn;
    Vector2I destination;
    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var m = await first.StartMatchAsync("rita", "sam");
      (gameId, aliceToken, bobToken) = (m.Id, m.A.Token, m.B.Token);
      var state = await m.A.GetStateAsync(gameId);
      destination = await MoveAnyTroopAsync(m.A, m.B, gameId, state);
      movedTurn = state.Turn;
      (await m.A.EndTurnAsync(gameId)).Result.ShouldBe(GameActionResult.Ok);
      (await m.A.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId)).PlayerId.ShouldBe(2u);
    }
    await using var second = await TestServer.StartAsync(db.Path);
    using var alice = await second.ResumeAsync(aliceToken);
    (await alice.GetMyGamesAsync()).GameIds.ShouldContain(gameId);
    var restored = await alice.JoinGameAsync(gameId);
    (restored.GameId, restored.CurrentPlayer, restored.TroopAt(destination).Player, restored.Players.Count).ShouldBe((gameId, 2u, 1u, 2));
    restored.Turn.ShouldBeGreaterThanOrEqualTo(movedTurn);
    restored.Players.ShouldAllBe(p => p.Alive);
    (await alice.EndTurnAsync(gameId)).Result.ShouldBe(GameActionResult.NotYourTurn);

    using var bob = await second.ResumeAsync(bobToken);
    (await bob.JoinGameAsync(gameId)).CurrentPlayer.ShouldBe(2u);
    (await bob.EndTurnAsync(gameId)).Result.ShouldBe(GameActionResult.Ok);
  }

  [Fact]
  public async Task TestResignationEliminatesThePlayerAndEndsTheGame() {
    await using var server = await TestServer.StartTempAsync();
    using var m = await server.StartMatchAsync("tina", "user");
    var resigned = await m.B.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = m.Id });
    (resigned.Result, resigned.GameId).ShouldBe((GameActionResult.Ok, m.Id));
    (await m.A.ExpectAsync<PlayerEliminatedPacket>(p => p.GameId == m.Id)).PlayerId.ShouldBe(2u);
    var over = await m.A.ExpectAsync<GameOverPacket>(p => p.GameId == m.Id);
    (over.Winner, over.Players.Single(p => p.PlayerId == 2).Alive, over.Players.Single(p => p.PlayerId == 1).Alive).ShouldBe((1u, false, true));
    (await m.B.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = m.Id })).Result.ShouldNotBe(GameActionResult.Ok);
    (await m.A.EndTurnAsync(m.Id)).Result.ShouldNotBe(GameActionResult.Ok);
    var final = await m.A.GetStateAsync(m.Id);
    (final.Over, final.Winner).ShouldBe((true, 1u));
    (await m.A.GetMyGamesAsync()).GameIds.ShouldContain(m.Id);
  }

  private static async Task<Vector2I> MoveAnyTroopAsync(TestClient mover, TestClient observer, ulong gameId, GameStatePacket state) {
    var size = (int)state.WorldSize;
    Vector2I[] dirs = [new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1)];
    foreach (var from in state.TroopsOf(1)) {
      foreach (var to in dirs.Select(d => from + d).Where(p => p.X >= 0 && p.Y >= 0 && p.X < size && p.Y < size)) {
        if ((await mover.RequestAsync<MoveTroopResponsePacket>(new MoveTroopPacket { GameId = gameId, From = from, To = to })).Result != GameActionResult.Ok) continue;
        var moved = await mover.ExpectAsync<TroopMovedPacket>(p => p.GameId == gameId);
        (moved.PlayerId, moved.From, moved.To).ShouldBe((1u, from, to));
        moved.Update.Tiles.ShouldNotBeEmpty();

        var observerState = await observer.GetStateAsync(gameId);
        var fromIdx = (uint)((from.Y * size) + from.X);
        var toIdx = (uint)((to.Y * size) + to.X);
        if (observerState.IsTileExplored(fromIdx) || observerState.IsTileExplored(toIdx)) {
          var seen = await observer.ExpectAsync<TroopMovedPacket>(p => p.GameId == gameId);
          (seen.PlayerId, seen.From, seen.To).ShouldBe((1u, from, to));
        } else {
          (await observer.TryReceiveAsync<TroopMovedPacket>(p => p.GameId == gameId, TimeSpan.FromMilliseconds(200))).ShouldBeNull();
        }
        (await mover.GetStateAsync(gameId)).TroopAt(to).Player.ShouldBe(1u);
        return to;
      }
    }
    throw new Xunit.Sdk.XunitException("no troop of player 1 could move anywhere on the generated world");
  }
}
