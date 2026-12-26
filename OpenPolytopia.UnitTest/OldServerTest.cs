namespace OpenPolytopia;

using System.IO.Compression;
using System.Reflection;
using System.Text.Json.Nodes;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>
/// The database of a real server of version 0.4.1, with a match in the middle, one that is over and a table where two people are sitting. They all go
/// on where they were, whatever has been invented since then.
/// </summary>
public class OldServerTest {
  private const string BEFORE = "server_0.4.1";

  private static Stream Open(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name).ShouldNotBeNull($"{name} is missing");

  [Fact]
  public async Task TestEverybodyGoesOnWhereTheyWere() {
    using var db = new TempDatabase();
    await using (var packed = new GZipStream(Open($"{BEFORE}.db.gz"), CompressionMode.Decompress)) await using (var file = File.Create(db.Path)) await packed.CopyToAsync(file);
    using var reader = new StreamReader(Open($"{BEFORE}.json"));
    var notes = JsonNode.Parse(await reader.ReadToEndAsync())!;
    var (duel, lost, table) = ((ulong)notes["duel"]!, (ulong)notes["lost"]!, (ulong)notes["table"]!);

    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var clara = await server.ConnectAsync();
      using var dario = await server.ConnectAsync();
      (await clara.LoginAsync("clara")).Ok.ShouldBeTrue();
      (await dario.LoginAsync("dario")).Ok.ShouldBeTrue();
      var state = await clara.JoinGameAsync(duel);
      await dario.JoinGameAsync(duel);
      (state.Turn, state.House, state.CityNames.Count).ShouldBe(((uint)notes["turn"]!, HouseRules.None, 0));
      state.Tiles.ShouldBe(notes["tiles"]!.AsArray().Select(tile => (ulong)tile!), "The land is the one they know");
      state.Troops.ShouldBe(notes["troops"]!.AsArray().Select(troop => (uint)troop!));
      state.Players.Select(player => player.Score).ShouldBe(notes["scores"]!.AsArray().Select(score => (int)score!));
      state.Players.ShouldAllBe(player => player.Paint == 0 && player.Kit == default, "Everybody has the color of their seat, as before");
      for (var round = 0; round < 4; round++) foreach (var player in new[] { clara, dario }) (await player.EndTurnAsync(duel)).Result.ShouldBe(GameActionResult.Ok);
      (await clara.GetStateAsync(lost)).Over.ShouldBeTrue();

      var lobby = (await clara.GetLobbiesAsync()).Lobbies.Single(lobby => lobby.Id == table);
      (lobby.Players.Count, lobby.House).ShouldBe((2, HouseRules.None));
      lobby.Players.Select(player => player.Paint).Distinct().Count().ShouldBe(2, "Two people can't have the same paint, even if nobody had asked them yet");
    }

    using var store = new ServerStore(db.Path);
    store.GetMatchHistory(1).Matches.ShouldHaveSingleItem().GameId.ShouldBe(lost);
    store.GetLeaderboard(0).Count.ShouldBe(2, "Old matches were by the book");
    store.GetMedals(1, 0, false).Matches.ShouldBe(1u);
    store.GetKit(1).ShouldBe((default, 0L));
  }
}
