namespace OpenPolytopia;

using System.Text.Json.Nodes;
using Common.Network.Packets;
using Server;
using Shouldly;

public class TimerMigrationTest {
  [Fact]
  public async Task PreTimerGameGetsOnePersistedDailyDeadlineOnUpgrade() {
    using var db = new TempDatabase();
    var time = new ManualTimeProvider(new DateTimeOffset(2026, 9, 5, 12, 0, 0, TimeSpan.Zero));
    ulong id;
    string token;
    await using (var server = await TestServer.StartAsync(db.Path, time)) {
      using var m = await server.StartMatchAsync("legacy_alice", "legacy_bob");
      (id, token) = (m.Id, m.A.Token);
    }

    using (var store = new ServerStore(db.Path)) {
      var state = JsonNode.Parse(store.LoadState()!)!;
      state["Version"] = 1;
      foreach (var game in state["Games"]!.AsArray()) game!.AsObject().Remove("Clock");
      store.SaveState(state.ToJsonString());
    }

    var deadline = time.GetUtcNow().Add(TurnClock.DailyTurnLength).ToUnixTimeMilliseconds();
    for (var restart = 0; restart < 2; restart++) {
      await using var server = await TestServer.StartAsync(db.Path, time);
      using var alice = await server.ResumeAsync(token);
      var clock = await alice.RequestAsync<GameClockPacket>(new JoinGamePacket { GameId = id }, p => p.GameId == id);
      (clock.TimerMode, clock.DeadlineUnixMilliseconds).ShouldBe(((uint)TurnTimerMode.Daily, deadline));
      using var store = new ServerStore(db.Path);
      JsonNode.Parse(store.LoadState()!)!["Version"]!.GetValue<int>().ShouldBe(2);
      time.Advance(TimeSpan.FromHours(1));
    }
  }
}
