namespace OpenPolytopia;

using System.Text.Json.Nodes;
using Common.Gameplay;
using Common.Network.Packets;
using Microsoft.Data.Sqlite;
using Server;
using Shouldly;

/// <summary>What ends up in the database, and what is left of it when something goes wrong half way.</summary>
public class SavedStateIntegrationTest {
  /// <summary>Nothing that a database upgrade should stumble on.</summary>
  private const string NAME = "Bob \"è\" 🎲";

  private static async Task EndTurnAsync(TestClient player, ulong gameId) =>
    (await player.EndTurnAsync(gameId)).Result.ShouldBe(GameActionResult.Ok);

  /// <summary>Which rows have been written since the last time.</summary>
  private static List<string> Written(TempDatabase db) {
    using var connection = new SqliteConnection($"Data Source={db.Path};Pooling=False");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT DISTINCT what FROM written ORDER BY what;";
    List<string> rows = [];
    using (var reader = command.ExecuteReader()) while (reader.Read()) rows.Add(reader.GetString(0));
    command.CommandText = "DELETE FROM written;";
    command.ExecuteNonQuery();
    return rows;
  }

  [Fact]
  public async Task TestAnActionOnlyWritesWhatItHasChanged() {
    using var db = new TempDatabase();
    await using var server = await TestServer.StartAsync(db.Path);
    using var first = await server.StartMatchAsync("rows_alice", "rows_bob");
    using var second = await server.StartMatchAsync("rows_carol", "rows_dave");
    var table = (await first.A.CreateLobbyAsync(4)).LobbyId;
    var other = (await second.A.CreateLobbyAsync(4)).LobbyId;
    db.ExecSql("CREATE TABLE written (what TEXT);" + string.Concat(((string[])["lobbies", "games", "server_state"]).Select(name => $"""
      CREATE TRIGGER {name}_new AFTER INSERT ON {name} BEGIN INSERT INTO written VALUES ('{name} ' || new.id); END;
      CREATE TRIGGER {name}_old AFTER UPDATE ON {name} BEGIN INSERT INTO written VALUES ('{name} ' || new.id); END;
      CREATE TRIGGER {name}_gone AFTER DELETE ON {name} BEGIN INSERT INTO written VALUES ('{name} without ' || old.id); END;
      """)));

    // Looking around changes nothing.
    await first.A.GetStateAsync(first.Id);
    await first.A.GetLobbiesAsync();
    await first.A.GetMyGamesAsync();
    await first.B.SendAsync(new ChatMessagePacket { GameId = first.Id, Text = "hello" });
    await first.A.ExpectAsync<ChatMessagePacket>(p => p.GameId == first.Id);
    (await server.ConnectAsync()).Dispose();
    Written(db).ShouldBeEmpty();

    await EndTurnAsync(first.A, first.Id);
    Written(db).ShouldBe([$"games {first.Id}"]);
    (await second.B.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = other, Tribe = 1 })).Result.ShouldBe(LobbyActionResult.Ok);
    Written(db).ShouldBe([$"lobbies {other}"]);

    // A name is written everywhere its owner has a seat.
    (await first.A.RequestAsync<SetNameResponsePacket>(new SetNamePacket { Name = "Alice the Great" })).Ok.ShouldBeTrue();
    Written(db).ShouldBe([$"games {first.Id}", $"lobbies {table}"]);

    var next = (await first.B.CreateLobbyAsync()).LobbyId;
    Written(db).ShouldBe([$"lobbies {next}", "server_state 0"], "The last id belongs to nobody in particular");
    (await first.B.RequestAsync<LeaveLobbyResponsePacket>(new LeaveLobbyPacket { LobbyId = next })).Result.ShouldBe(LobbyActionResult.Ok);
    Written(db).ShouldBe([$"lobbies without {next}"]);

    (await second.A.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = second.Id })).Result.ShouldBe(GameActionResult.Ok);
    Written(db).ShouldBe([$"games without {second.Id}"]);
  }

  [Fact]
  public async Task TestAMatchThatCannotBeSavedDoesNotTouchTheOthers() {
    using var db = new TempDatabase();
    await using var server = await TestServer.StartAsync(db.Path);
    using var first = await server.StartMatchAsync("broken_alice", "broken_bob");
    using var second = await server.StartMatchAsync("fine_carol", "fine_dave");
    db.ExecSql($"CREATE TRIGGER refuse BEFORE UPDATE ON games WHEN new.id = {first.Id} BEGIN SELECT RAISE(FAIL, 'injected failure'); END;");

    await first.A.SendAsync(new EndTurnPacket { GameId = first.Id });
    await first.A.ShouldBeDisconnectedAsync();
    (await first.A.TryReceiveAsync<EndTurnResponsePacket>(null, TimeSpan.Zero)).ShouldBeNull();
    await EndTurnAsync(second.A, second.Id);
    await EndTurnAsync(second.B, second.Id);

    db.ExecSql("DROP TRIGGER refuse;");
    using var again = await server.ResumeAsync(first.A.Token);
    var state = await again.JoinGameAsync(first.Id);
    (state.Turn, state.CurrentPlayer).ShouldBe((1u, 1u), "It never happened");
    await EndTurnAsync(again, first.Id);
    // Who had nothing to do with it is still sitting there.
    await first.B.ExpectAsync<TurnStartedPacket>(p => p.GameId == first.Id && p.PlayerId == 2);
  }

  [Fact]
  public async Task TestATableThatCannotBecomeAMatchStaysATable() {
    using var db = new TempDatabase();
    await using var server = await TestServer.StartAsync(db.Path);
    using var host = await server.RegisterAsync("table_host");
    using var guest = await server.RegisterAsync("table_guest");
    db.ExecSql("CREATE TRIGGER refuse BEFORE INSERT ON games BEGIN SELECT RAISE(FAIL, 'injected failure'); END;");
    var table = (await host.CreateLobbyAsync()).LobbyId;
    (await guest.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = table, Tribe = 1 })).Result.ShouldBe(LobbyActionResult.Ok);
    foreach (var player in new[] { host, guest })
      (await player.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = table, Ready = true })).Result.ShouldBe(LobbyActionResult.Ok);

    // It tries once a second.
    (await host.TryReceiveAsync<GameStartedPacket>(null, TimeSpan.FromSeconds(1.5))).ShouldBeNull();
    (await host.GetLobbiesAsync()).Lobbies.ShouldHaveSingleItem().PlayersCount.ShouldBe(2u);
    (await host.GetMyGamesAsync()).GameIds.ShouldBeEmpty();
    using (var store = new ServerStore(db.Path)) {
      var state = store.LoadState();
      (state.Lobbies.Keys.Single(), state.Games.Count).ShouldBe((table, 0));
    }

    db.ExecSql("DROP TRIGGER refuse;");
    await guest.ExpectAsync<GameStartedPacket>(p => p.LobbyId == table);
    (await host.GetLobbiesAsync()).Lobbies.ShouldBeEmpty();
    using (var store = new ServerStore(db.Path)) {
      var state = store.LoadState();
      (state.Lobbies.Count, state.Games.Keys.Single()).ShouldBe((0, table));
    }
  }

  [Fact]
  public async Task TestADatabaseWithEverythingInOneRowGoesOnFromThere() {
    using var db = new TempDatabase();
    ulong gameId, table;
    string hostToken, guestToken;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var match = await server.StartMatchAsync("before_alice", "before_bob");
      (gameId, hostToken, guestToken) = (match.Id, match.A.Token, match.B.Token);
      await EndTurnAsync(match.A, gameId);
      (await match.B.RequestAsync<SetNameResponsePacket>(new SetNamePacket { Name = NAME })).Ok.ShouldBeTrue();
      table = (await match.B.CreateLobbyAsync(4)).LobbyId;
    }
    StoredState before, after;
    using (var store = new ServerStore(db.Path)) before = store.LoadState();
    db.PutEverythingInOneRow();
    using (var store = new ServerStore(db.Path)) after = store.LoadState();
    after.Server.ShouldBe(before.Server);
    (after.Games.Keys.Single(), after.Lobbies.Keys.Single()).ShouldBe((gameId, table));
    // Tiles use all of their 64 bits: not one can be lost on the way.
    JsonNode.Parse(after.Games[gameId])!["Game"]!["Tiles"]!.ToJsonString().ShouldBe(JsonNode.Parse(before.Games[gameId])!["Game"]!["Tiles"]!.ToJsonString());
    JsonNode.DeepEquals(JsonNode.Parse(after.Games[gameId]), JsonNode.Parse(before.Games[gameId])).ShouldBeTrue();
    JsonNode.DeepEquals(JsonNode.Parse(after.Lobbies[table]), JsonNode.Parse(before.Lobbies[table])).ShouldBeTrue();

    db.PutEverythingInOneRow();
    db.ExecSql("UPDATE server_state SET state = json_remove(state, '$.Lobbies[0].Name', '$.Games[0].Name');");
    string name;
    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var carol = await first.ResumeAsync(hostToken);
      name = (await carol.GetMyGamesAsync()).Games.ShouldHaveSingleItem().Name;
      name.ShouldNotBeEmpty("Matches had no name then");
    }
    await using var upgraded = await TestServer.StartAsync(db.Path);
    using var alice = await upgraded.ResumeAsync(hostToken);
    using var bob = await upgraded.ResumeAsync(guestToken);
    var open = (await alice.GetLobbiesAsync()).Lobbies.ShouldHaveSingleItem();
    open.Players.ShouldHaveSingleItem().Name.ShouldBe(NAME);
    open.Name.ShouldNotBeOneOf("", name);
    (await alice.GetMyGamesAsync()).Games.ShouldHaveSingleItem().Name.ShouldBe(name, "It keeps the first one it gets");
    var state = await alice.JoinGameAsync(gameId);
    (state.Turn, state.CurrentPlayer).ShouldBe((1u, 2u));
    await bob.JoinGameAsync(gameId);
    await EndTurnAsync(bob, gameId);
    (await alice.CreateLobbyAsync()).LobbyId.ShouldBe(table + 1);
  }
}
