namespace OpenPolytopia;

using System.Collections;
using System.Reflection;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>Every match has a table of its own: what happens there keeps nobody else waiting, and what goes wrong there goes wrong only there.</summary>
public class TablesTest {
  /// <summary>Whoever looks at it first after somebody has put their hand on it stands there until it's gone.</summary>
  private sealed class CoveredClock : TimeProvider, IDisposable {
    private readonly ManualResetEventSlim _open = new(true);
    private int _isCovered;
    public void Cover() {
      _open.Reset();
      Volatile.Write(ref _isCovered, 1);
    }
    public void Uncover() {
      Volatile.Write(ref _isCovered, 0);
      _open.Set();
    }
    public bool SomebodyIsWaiting => Volatile.Read(ref _isCovered) == 0;
    public override DateTimeOffset GetUtcNow() {
      if (Interlocked.CompareExchange(ref _isCovered, 0, 1) == 1) _open.Wait(TimeSpan.FromSeconds(30));
      return base.GetUtcNow();
    }
    public void Dispose() => _open.Dispose();
  }

  [Fact]
  public async Task TestNobodyWaitsForAnotherMatch() {
    using var clock = new CoveredClock();
    await using var server = await TestServer.StartTempAsync(clock);
    using var slow = await server.StartMatchAsync("slow_clara", "slow_dario");
    using var quick = await server.StartMatchAsync("quick_bea", "quick_fern");
    var isFree = false;
    // Once a second the server looks at the clock by itself. Then everybody has to wait, and it's another try.
    for (var i = 0; i < 4 && !isFree; i++) {
      clock.Cover();
      await slow.A.SendAsync(new ChatMessagePacket { GameId = slow.Id, Text = "Hm." });
      await TestPolling.UntilAsync(() => Task.FromResult(clock.SomebodyIsWaiting), TimeSpan.FromSeconds(10), "Nobody has looked at the clock");
      await quick.A.SendAsync(new ChatMessagePacket { GameId = quick.Id, Text = $"Quick {i}" });
      isFree = await quick.B.TryReceiveAsync<ChatMessagePacket>(p => p.Text == $"Quick {i}", TimeSpan.FromSeconds(2)) != null;
      if (isFree) (await slow.B.TryReceiveAsync<ChatMessagePacket>(null, TimeSpan.Zero)).ShouldBeNull("The other one is still thinking");
      clock.Uncover();
      await slow.B.ExpectAsync<ChatMessagePacket>();
    }
    isFree.ShouldBeTrue("What somebody does in one match keeps the other one waiting");
  }

  /// <summary>Everybody hears everything that happens in their match, in the order in which it happens, and nothing of the others.</summary>
  [Fact]
  public async Task TestManyMatchesAtOnce() {
    const int MATCHES = 8, TURNS = 25;
    await using var server = await TestServer.StartTempAsync();
    var matches = new List<TestMatch>();
    for (var i = 0; i < MATCHES; i++) matches.Add(await server.StartMatchAsync($"many_a{i}", $"many_b{i}"));
    using var visitor = await server.RegisterAsync("many_visitor");
    var isOver = false;
    // Somebody comes and goes, sets tables and looks around in the meantime.
    var visiting = Task.Run(async () => {
      while (!Volatile.Read(ref isOver)) {
        var table = await visitor.CreateLobbyAsync();
        await visitor.GetMyGamesAsync();
        await visitor.RequestAsync<LeaveLobbyResponsePacket>(new LeaveLobbyPacket { LobbyId = table.LobbyId });
        using var another = await server.ResumeAsync(visitor.Token);
        await visitor.ShouldBeDisconnectedAsync();
        return;
      }
    });
    await Task.WhenAll(matches.Select(match => Task.Run(async () => {
      for (var turn = 1u; turn <= TURNS; turn++) {
        foreach (var (me, player) in ((TestClient, uint)[])[(match.A, 1), (match.B, 2)]) {
          (await me.EndTurnAsync(match.Id, turn)).Result.ShouldBe(GameActionResult.Ok);
          var next = (match.Id, player == 1 ? turn : turn + 1, player == 1 ? 2u : 1u);
          foreach (var listener in (TestClient[])[match.A, match.B]) {
            var news = await listener.ExpectAsync<TurnStartedPacket>();
            (news.GameId, news.Turn, news.PlayerId).ShouldBe(next);
          }
        }
      }
    })));
    Volatile.Write(ref isOver, true);
    await visiting;
    foreach (var match in matches) {
      var state = await match.A.GetStateAsync(match.Id);
      (state.Turn, state.CurrentPlayer).ShouldBe((TURNS + 1u, 1u));
      match.Dispose();
    }
    // When it stops it says whether any of them wasn't written down.
    await server.StopAsync();
    using var store = new ServerStore(server.DatabasePath);
    store.LoadState().Games.Values.Count(row => row.Contains($"\"Turn\":{TURNS + 1}", StringComparison.Ordinal)).ShouldBe(MATCHES);
  }

  [Fact]
  public async Task TestWhatGoesWrongAtOneTableIsNobodyElsesBusiness() {
    using var db = new TempDatabase();
    await using var server = await TestServer.StartAsync(db.Path);
    using var unlucky = await server.StartMatchAsync("bad_clara", "bad_dario");
    using var lucky = await server.StartMatchAsync("good_bea", "good_fern");
    db.ExecSql($"CREATE TRIGGER refuse BEFORE UPDATE ON games WHEN NEW.id = {unlucky.Id} BEGIN SELECT RAISE(ABORT, 'injected failure'); END;");
    await Task.WhenAll(unlucky.A.SendAsync(new EndTurnPacket { GameId = unlucky.Id }), lucky.A.SendAsync(new EndTurnPacket { GameId = lucky.Id }));
    (await lucky.A.ExpectAsync<EndTurnResponsePacket>()).Result.ShouldBe(GameActionResult.Ok);
    (await lucky.B.ExpectAsync<TurnStartedPacket>()).PlayerId.ShouldBe(2u);
    await unlucky.A.ShouldBeDisconnectedAsync();
    (await unlucky.A.TryReceiveAsync<EndTurnResponsePacket>(null, TimeSpan.Zero)).ShouldBeNull();
    (await unlucky.B.TryReceiveAsync<TurnStartedPacket>(null, TimeSpan.Zero)).ShouldBeNull("It has never happened");

    db.ExecSql("DROP TRIGGER refuse;");
    using var back = await server.ResumeAsync(unlucky.A.Token);
    (await back.JoinGameAsync(unlucky.Id)).CurrentPlayer.ShouldBe(1u);
    (await back.EndTurnAsync(unlucky.Id)).Result.ShouldBe(GameActionResult.Ok);
    (await unlucky.B.ExpectAsync<TurnStartedPacket>()).PlayerId.ShouldBe(2u, "He has been there all along");
  }

  /// <summary>Whoever asks for matches that don't exist doesn't get a table for each of them.</summary>
  [Fact]
  public async Task TestThereAreNoTablesForNothing() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("few_clara", "few_dario");
    (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    for (var i = 0u; i < 50; i++) (await match.A.GetStateAsync(1000 + i)).Result.ShouldBe(GameActionResult.GameNotFound);
    const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Instance;
    var inside = typeof(TestServer).GetField("_server", ANY)!.GetValue(server)!;
    ((ICollection)typeof(GameServer).GetField("_tables", ANY)!.GetValue(inside)!).Count.ShouldBeLessThanOrEqualTo(2, "One for the match, and the corner where people look things up");
  }
}
