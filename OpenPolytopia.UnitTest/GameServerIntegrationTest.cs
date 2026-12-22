namespace OpenPolytopia;

using System.Text.Json;
using System.Text.Json.Nodes;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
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
      (await client.RequestAsync<SetTribeResponsePacket>(new SetTribePacket {
        LobbyId = lobbyId, Tribe = (uint)TribeType.Vengir
      })).Result.ShouldBe(LobbyActionResult.Ok);
    }
    await using var second = await TestServer.StartAsync(db.Path);
    using var alice = await second.ResumeAsync(token);
    var lobby = (await alice.GetLobbiesAsync()).Lobbies.SingleOrDefault(c => c.Id == lobbyId).ShouldNotBeNull();
    (lobby.MaxPlayers, lobby.WorldSize).ShouldBe((2u, TestGames.WORLD_SIZE));
    lobby.Players.Select(p => p.PlayerId).ShouldContain(accountId);
    lobby[accountId]!.Tribe.ShouldBe((uint)TribeType.Vengir);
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

  [Fact]
  public async Task TestChatMapPingsCityRewardsAndTileActionsOverTcp() {
    using var db = new TempDatabase();
    ulong gameId;
    string aliceToken, bobToken;
    Vector2I aliceCap;
    Vector2I growTile;

    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var alice = await first.RegisterAsync("chat_alice");
      using var bob = await first.RegisterAsync("chat_bob");
      using var outsider = await first.RegisterAsync("chat_outsider");
      (aliceToken, bobToken) = (alice.Token, bob.Token);

      // Lobby chat (GameId == 0) reaches all authenticated clients and trims whitespace.
      await alice.SendAsync(new ChatMessagePacket { GameId = 0, Text = "  hello lobby  " });
      foreach (var recipient in new[] { alice, bob, outsider }) {
        var msg = await recipient.ExpectAsync<ChatMessagePacket>(p => p.GameId == 0);
        (msg.SenderId, msg.SenderName, msg.Text).ShouldBe((alice.AccountId, alice.Name, "hello lobby"));
      }

      // Empty, whitespace, control-character, and overlong messages are rejected.
      foreach (var bad in new[] { "", "   ", "bad\ntext", new string('x', 201) }) {
        await alice.SendAsync(new ChatMessagePacket { GameId = 0, Text = bad });
      }
      (await bob.TryReceiveAsync<ChatMessagePacket>(p => p.GameId == 0, TimeSpan.FromMilliseconds(200))).ShouldBeNull();

      gameId = await TestGames.StartGameAsync(alice, bob);

      // In-game chat (GameId != 0) reaches only match members.
      await alice.SendAsync(new ChatMessagePacket { GameId = gameId, Text = "good game" });
      foreach (var member in new[] { alice, bob }) {
        var msg = await member.ExpectAsync<ChatMessagePacket>(p => p.GameId == gameId);
        (msg.SenderId, msg.SenderName, msg.Text).ShouldBe((alice.AccountId, alice.Name, "good game"));
      }
      (await outsider.TryReceiveAsync<ChatMessagePacket>(p => p.GameId == gameId, TimeSpan.FromMilliseconds(200)))
        .ShouldBeNull();

      // Tactical MapPing is fog-filtered to players who have explored the tile.
      var aliceState = await alice.GetStateAsync(gameId);
      var bobState = await bob.GetStateAsync(gameId);
      var size = (int)aliceState.WorldSize;
      var fogIdx = Enumerable.Range(0, aliceState.Tiles.Length)
        .First(i => aliceState.IsTileExplored((uint)i) && !bobState.IsTileExplored((uint)i));
      var fogTile = new Vector2I(fogIdx % size, fogIdx / size);
      await alice.SendAsync(new MapPingPacket { GameId = gameId, Tile = fogTile, PingKind = 2 });
      var ping = await alice.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == fogTile);
      (ping.SenderId, ping.PingKind).ShouldBe((1u, 2u));
      (await bob.TryReceiveAsync<MapPingPacket>(p => p.GameId == gameId, TimeSpan.FromMilliseconds(200))).ShouldBeNull();

      // Out-of-bounds ping is silently dropped.
      await alice.SendAsync(new MapPingPacket { GameId = gameId, Tile = new Vector2I(99, 99), PingKind = 1 });
      (await alice.TryReceiveAsync<MapPingPacket>(p => p.GameId == gameId, TimeSpan.FromMilliseconds(150))).ShouldBeNull();

      // Test ChooseCityRewardPacket and TileActionPacket over TCP against a deterministic persisted state.
      aliceCap = Enumerable.Range(0, aliceState.Tiles.Length)
        .Select(i => new Vector2I(i % size, i / size))
        .First(pos => {
          var t = new Tile { Raw = aliceState.Tiles[(pos.Y * size) + pos.X] };
          return t.Kind == TileKind.Village && t.Owner == 1 && t.GetCustomData<CityData>().Capital;
        });
      growTile = new Vector2I(2, 1);
    }

    // Seed a deterministic board with a pending Lv 2 reward and Spiritualism researched.
    var data = GameData.LoadEmbedded();
    const uint boardSize = 11;
    var grid = new Grid(boardSize);
    var cities = new CityManager(grid);
    var troops = new TroopManager(boardSize);
    troops.RegisterTroops(data.TroopsSerializedData);
    var cap1Pos = new Vector2I(2, 2);
    var cap2Pos = new Vector2I(8, 8);
    var cap1Id = cities.RegisterCity(cap1Pos);
    var cap2Id = cities.RegisterCity(cap2Pos);
    grid.ModifyTile(cap1Pos, (ref Tile t) => { t.Kind = TileKind.Village; t.Modifier = (int)VillageTileModifier.City; t.Owner = 1; });
    grid.ModifyTile(cap2Pos, (ref Tile t) => { t.Kind = TileKind.Village; t.Modifier = (int)VillageTileModifier.City; t.Owner = 2; });
    cities.ModifyCity(cap1Id, (ref CityData c) => { c.Owner = 1; c.Level = 2; c.Capital = true; c.PendingRewardLevel = 2; });
    cities.ModifyCity(cap2Id, (ref CityData c) => { c.Owner = 2; c.Level = 1; c.Capital = true; });
    grid.ModifyTile(growTile, (ref Tile t) => { t.Kind = TileKind.Field; t.Owner = 1; t.City = (int)cap1Id; });
    var crafted = new Game(grid, cities, troops, data.Tribes, data.Buildings, data.TechTreeDefinition,
      [new Player(TribeType.Imperius, 1), new Player(TribeType.Imperius, 2)]);
    crafted.Start();
    crafted[1]!.Stars = 50;
    crafted[1]!.TechTree.Research("spiritualism").ShouldBeTrue();
    aliceCap = cap1Pos;

    var json = new JsonSerializerOptions { IncludeFields = true };
    using (var store = new ServerStore(db.Path)) {
      var root = JsonNode.Parse(store.LoadState().ShouldNotBeNull()).ShouldNotBeNull();
      var match = root["Games"]!.AsArray().First(g => g?["Id"]?.GetValue<ulong>() == gameId).ShouldNotBeNull();
      match["Game"] = JsonSerializer.SerializeToNode(crafted.ToSnapshot(), json);
      store.SaveState(root.ToJsonString(json));
    }

    await using (var second = await TestServer.StartAsync(db.Path)) {
      using var alice = await second.ResumeAsync(aliceToken);
      using var bob = await second.ResumeAsync(bobToken);
      var state = await alice.JoinGameAsync(gameId);
      await bob.JoinGameAsync(gameId);
      var turn = state.Turn;

      (await alice.RequestAsync<ChooseCityRewardResponsePacket>(new ChooseCityRewardPacket {
        GameId = gameId, ExpectedTurn = turn, Position = aliceCap, Choice = 0
      })).Result.ShouldBe(GameActionResult.Ok);
      var rewardChosen = await alice.ExpectAsync<CityRewardChosenPacket>(p => p.GameId == gameId);
      (rewardChosen.PlayerId, rewardChosen.Position, rewardChosen.Level, rewardChosen.Choice)
        .ShouldBe((1u, aliceCap, 2u, 0u));

      (await alice.RequestAsync<TileActionResponsePacket>(new TileActionPacket {
        GameId = gameId, ExpectedTurn = turn, Position = growTile, Action = (uint)TileActionKind.BurnForest
      })).Result.ShouldBe(GameActionResult.TechLocked);

      (await alice.RequestAsync<TileActionResponsePacket>(new TileActionPacket {
        GameId = gameId, ExpectedTurn = turn, Position = growTile, Action = (uint)TileActionKind.GrowForest
      })).Result.ShouldBe(GameActionResult.Ok);
      var actionApplied = await alice.ExpectAsync<TileActionAppliedPacket>(p => p.GameId == gameId);
      (actionApplied.PlayerId, actionApplied.Position, actionApplied.Action)
        .ShouldBe((1u, growTile, (uint)TileActionKind.GrowForest));
    }

    // Verify SQLite persisted both ChooseCityRewardPacket and TileActionPacket across restart.
    await using var third = await TestServer.StartAsync(db.Path);
    using var aliceFinal = await third.ResumeAsync(aliceToken);
    var persisted = await aliceFinal.JoinGameAsync(gameId);
    var capTile = new Tile { Raw = persisted.Tiles[(aliceCap.Y * (int)persisted.WorldSize) + aliceCap.X] };
    var cityData = capTile.GetCustomData<CityData>();
    (cityData.Forge, cityData.PendingRewardLevel).ShouldBe((true, 0));
    new Tile { Raw = persisted.Tiles[(growTile.Y * (int)persisted.WorldSize) + growTile.X] }.Kind.ShouldBe(TileKind.Forest);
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
