namespace OpenPolytopia;

using System.IO.Compression;
using System.Reflection;
using System.Text.Json.Nodes;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Shouldly;

/// <summary>
/// The databases of real servers of older versions, each with a match in the middle, one that is over and a table where two people are sitting. They
/// all go on where they were, whatever has been invented since then.
/// </summary>
public class OldServerTest {
  private static Stream Open(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name).ShouldNotBeNull($"{name} is missing");

  [Theory]
  [InlineData("server_0.4.1", false)]
  [InlineData("server_0.5.0", true)]
  public async Task TestEverybodyGoesOnWhereTheyWere(string before, bool hasPaint) {
    using var db = new TempDatabase();
    await using (var packed = new GZipStream(Open($"{before}.db.gz"), CompressionMode.Decompress)) await using (var file = File.Create(db.Path)) await packed.CopyToAsync(file);
    using var reader = new StreamReader(Open($"{before}.json"));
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
      state.Players.ShouldAllBe(player => player.Paint > 0 == hasPaint && player.Kit == default, "Everybody has the color that they had");
      for (var round = 0; round < 4; round++) foreach (var player in new[] { clara, dario }) (await player.EndTurnAsync(duel)).Result.ShouldBe(GameActionResult.Ok);
      await TellTheWholeStoryAsync(clara, lost);
      (await clara.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = duel })).Result.ShouldBe(GameActionResult.Ok);
      await TellTheWholeStoryAsync(clara, duel);

      var lobby = (await clara.GetLobbiesAsync()).Lobbies.Single(lobby => lobby.Id == table);
      (lobby.Players.Count, lobby.House).ShouldBe((2, HouseRules.None));
      lobby.Players.Select(player => player.Paint).Distinct().Count().ShouldBe(2, "Two people can't have the same paint, even if nobody had asked them yet");
    }

    using var store = db.Open();
    store.GetMatchHistory(1).Matches.Select(match => match.GameId).ShouldBe([duel, lost]);
    store.GetLeaderboard(0).Count.ShouldBe(2, "Old matches were by the book");
    store.Medals.Show(1, 0, false).Matches.ShouldBe(2u);
    store.Accounts.KitOf(1).ShouldBe((default, 0L));
  }

  /// <summary>Whoever watches a match again sees every turn of it, whichever version of the server has written them down.</summary>
  private static async Task TellTheWholeStoryAsync(TestClient player, ulong match) {
    var end = await player.GetStateAsync(match);
    end.Over.ShouldBeTrue();
    var replay = Replay.Read(await player.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = match })).ShouldNotBeNull();
    List<uint> turns = [.. replay.Frames.Where(frame => frame.Event == ReplayEvent.Turn && frame.CurrentPlayer == 2).Select(frame => frame.Turn)];
    turns.ShouldBe(Enumerable.Range(1, turns.Count).Select(turn => (uint)turn));
    turns.Count.ShouldBeInRange((int)end.Turn - 1, (int)end.Turn);
    replay.Frames[^1].Event.ShouldBe(ReplayEvent.End);
  }
}
