namespace OpenPolytopia;

using System.Text.Json;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>
/// Somebody goes around the tables once a second. Whatever they find at one of them, the others get what they are waiting for.
/// </summary>
public class RoundsTest {
  private static readonly JsonSerializerOptions _json = new() { IncludeFields = true };

  [Fact]
  public async Task TestATableThatCannotBeLaidIsOnlyAProblemForItsPeople() {
    using var db = new TempDatabase();
    string clara;
    using (var store = new ServerStore(db.Path)) {
      (var hers, clara) = store.Register("rounds_clara", TestGames.PASSWORD);
      var people = new[] { hers, store.Register("rounds_dario", TestGames.PASSWORD).Account };
      // Nobody can agree on a fourth way to win. Not with this version, at least.
      string Table(ulong id, uint mode) => JsonSerializer.Serialize(new LobbyData {
        Id = id, Name = $"Table {id}", MaxPlayers = 2, WorldSize = TestGames.WORLD_SIZE, GameMode = mode, Starting = true,
        Players = [.. people.Select(who => new LobbyPlayerData { PlayerId = who.Id, Name = who.DisplayName, Ready = true })]
      }, _json);
      var lobbies = new Dictionary<ulong, string?> { [1] = Table(1, mode: 3), [2] = Table(2, mode: 0) };
      store.SaveState(new() { Server = """{"Version":2,"NextLobbyId":2,"Box":1}""", Lobbies = lobbies });
    }

    await using var server = await TestServer.StartAsync(db.Path);
    using var player = await server.ResumeAsync(clara);
    async Task<bool> HasBegunAsync() => (await player.GetMyGamesAsync()).Games.Count > 0;
    await TestPolling.UntilAsync(HasBegunAsync, TimeSpan.FromSeconds(30), "The good one never begins");
    (await player.GetMyGamesAsync()).Games.ShouldHaveSingleItem().GameId.ShouldBe(2ul);
    var table = (await player.GetLobbiesAsync()).Lobbies.ShouldHaveSingleItem();
    (table.Id, table.Starting, table.ReadyCount).ShouldBe((1ul, false, 0u));
    var other = new ChangeLobbyPacket { LobbyId = 1, MaxPlayers = 2, WorldSize = TestGames.WORLD_SIZE, TimerMode = 1 };
    (await player.RequestAsync<HostActionResponsePacket>(other)).Result.ShouldBe(LobbyActionResult.Ok, "They can agree on something else");
  }

  [Fact]
  public async Task TestABotThatLosesTheThreadLosesItsTurn() {
    var (failures, purses) = (0, new List<int>());
    BotStepResult Confused(GameSession session, int bot, BotTurnContext context) {
      lock (purses) purses.Add(session.Game[bot]!.Stars);
      if (session.Game.Turn > 1) return BotBrain.ExecuteNextStep(session, bot, context);
      session.Game[bot]!.Stars += 1000;
      failures++;
      throw new InvalidOperationException("What was I doing?");
    }

    await using var server = await TestServer.StartTempAsync(brain: Confused);
    using var clara = await server.RegisterAsync("confused_clara");
    var table = await clara.CreateLobbyAsync();
    await clara.RequestAsync<BotActionResponsePacket>(new AddBotPacket { LobbyId = table.LobbyId, Difficulty = 2, Tribe = uint.MaxValue });
    await clara.SendAsync(new StartLobbyPacket { LobbyId = table.LobbyId });
    await clara.ExpectAsync<GameStatePacket>(p => p.GameId == table.LobbyId);
    for (var turn = 1u; turn <= 2; turn++) {
      (await clara.EndTurnAsync(table.LobbyId, turn)).Result.ShouldBe(GameActionResult.Ok);
      await clara.ExpectAsync<TurnStartedPacket>(p => p.PlayerId == 1 && p.Turn == turn + 1);
    }
    failures.ShouldBe(1, "Whatever has confused it would confuse it again");
    lock (purses) purses.ShouldAllBe(stars => stars < 1000, "What it did in that moment has never happened");
  }

  [Fact]
  public async Task TestNobodySuffersFromSomebodyWhoTalksTooMuch() {
    await using var server = await TestServer.StartTempAsync();
    using var talker = await server.RegisterAsync("talker");
    using var clara = await server.RegisterAsync("patient_clara");
    for (var i = 0; i < 400; i++) await talker.SendAsync(new ChatMessagePacket { Text = $"And another thing, number {i}" });
    await clara.ExpectAsync<ChatMessagePacket>();
    await clara.GetLobbiesAsync();
    var heard = 1;
    while (await clara.TryReceiveAsync<ChatMessagePacket>(null, TimeSpan.Zero) != null) heard++;
    heard.ShouldBeInRange(1, 100, "They hear the first few, and then one now and then");
    (talker.Connected, clara.Connected).ShouldBe((true, true), "Nobody is thrown out for talking");
  }
}
