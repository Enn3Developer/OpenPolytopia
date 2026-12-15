namespace OpenPolytopia;

using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

public class GameServerTimerIntegrationTest {
  private static readonly DateTimeOffset _epoch = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);
  private const uint LIVE = (uint)TurnTimerMode.Live;
  private const uint DAILY = (uint)TurnTimerMode.Daily;
  private static readonly TimeSpan INITIAL_BANK = TimeSpan.FromSeconds(TurnClock.INITIAL_BANK_SECONDS);
  private static readonly TimeSpan QUIET = TimeSpan.FromSeconds(3);

  [Fact]
  public async Task TestLiveDeadlineSurvivesAReconnectAndARestart() {
    using var db = new TempDatabase();
    var time = new ManualTimeProvider(_epoch);
    ulong gameId;
    string aliceToken;
    long deadline;
    await using (var first = await TestServer.StartAsync(db.Path, time)) {
      using var bob = await first.RegisterAsync("timer_bob");
      using (var alice = await first.RegisterAsync("timer_alice")) {
        aliceToken = alice.Token;
        gameId = await TestGames.StartGameAsync(alice, bob, LIVE);
        var started = await ClockAsync(alice, gameId, 1, time.UnixMilliseconds);
        (started.TimerMode, started.ServerUnixMilliseconds, started.DeadlineUnixMilliseconds)
          .ShouldBe((LIVE, time.UnixMilliseconds, time.UnixMilliseconds + (long)INITIAL_BANK.TotalMilliseconds));
        deadline = started.DeadlineUnixMilliseconds;
        time.Advance(TimeSpan.FromSeconds(20));
      }
      using var reconnected = await first.ResumeAsync(aliceToken);
      (await reconnected.JoinGameAsync(gameId)).CurrentPlayer.ShouldBe(1u);
      var resumed = await ClockAsync(reconnected, gameId, 1, time.UnixMilliseconds);
      (resumed.DeadlineUnixMilliseconds, resumed.ServerUnixMilliseconds, resumed.DeadlineUnixMilliseconds - resumed.ServerUnixMilliseconds)
        .ShouldBe((deadline, time.UnixMilliseconds, 40_000));
    }
    time.Advance(TimeSpan.FromSeconds(20));
    await using var second = await TestServer.StartAsync(db.Path, time);
    using var restarted = await second.ResumeAsync(aliceToken);
    var state = await restarted.JoinGameAsync(gameId);
    (state.CurrentPlayer, state.Over).ShouldBe((1u, false));
    var restored = await ClockAsync(restarted, gameId, 1, time.UnixMilliseconds);
    (restored.DeadlineUnixMilliseconds, restored.DeadlineUnixMilliseconds - restored.ServerUnixMilliseconds).ShouldBe((deadline, 20_000));
    (await restarted.TryReceiveAsync<TurnStartedPacket>(null, QUIET)).ShouldBeNull();
    (await restarted.GetStateAsync(gameId)).CurrentPlayer.ShouldBe(1u);
  }

  [Fact]
  public async Task TestALateEndTurnCannotUndoALiveTimeout() {
    var time = new ManualTimeProvider(_epoch);
    await using var server = await TestServer.StartTempAsync(time);
    using var m = await server.StartMatchAsync("late_alice", "late_bob", LIVE);
    var before = await m.A.GetStateAsync(m.Id);
    before.CurrentPlayer.ShouldBe(1u);
    time.Advance(INITIAL_BANK + TimeSpan.FromSeconds(1));
    (await m.A.EndTurnAsync(m.Id, before.Turn)).Result.ShouldBe(GameActionResult.NotYourTurn);

    var passed = await m.B.ExpectAsync<TurnStartedPacket>(p => p.GameId == m.Id);
    (passed.PlayerId, passed.Turn).ShouldBe((2u, before.Turn));
    var after = await m.A.GetStateAsync(m.Id);
    (after.CurrentPlayer, after.Turn, after.Over).ShouldBe((2u, before.Turn, false));
    after.Players.ShouldAllBe(p => p.Alive);
    (await ClockAsync(m.B, m.Id, 2, time.UnixMilliseconds)).DeadlineUnixMilliseconds
      .ShouldBe(_epoch.ToUnixTimeMilliseconds() + (long)(2 * INITIAL_BANK.TotalMilliseconds));

    (await m.B.EndTurnAsync(m.Id, after.Turn)).Result.ShouldBe(GameActionResult.Ok);
    var punished = await ClockAsync(m.A, m.Id, 1, time.UnixMilliseconds);
    var left = punished.DeadlineUnixMilliseconds - punished.ServerUnixMilliseconds;
    left.ShouldBeGreaterThan(0);
    left.ShouldBeLessThan((long)INITIAL_BANK.TotalMilliseconds);
  }

  [Fact]
  public async Task TestEndingATurnVoluntarilyBanksTheBonus() {
    var time = new ManualTimeProvider(_epoch);
    await using var server = await TestServer.StartTempAsync(time);
    using var m = await server.StartMatchAsync("bank_alice", "bank_bob", LIVE);
    var before = await m.A.GetStateAsync(m.Id);
    time.Advance(TimeSpan.FromSeconds(10));
    (await m.A.EndTurnAsync(m.Id, before.Turn)).Result.ShouldBe(GameActionResult.Ok);
    var passed = await m.B.ExpectAsync<TurnStartedPacket>(p => p.GameId == m.Id);
    passed.PlayerId.ShouldBe(2u);
    var handed = await ClockAsync(m.B, m.Id, 2, time.UnixMilliseconds);
    (handed.DeadlineUnixMilliseconds - handed.ServerUnixMilliseconds).ShouldBe((long)INITIAL_BANK.TotalMilliseconds);

    time.Advance(TimeSpan.FromSeconds(5));
    (await m.B.EndTurnAsync(m.Id, passed.Turn)).Result.ShouldBe(GameActionResult.Ok);
    var refilled = await ClockAsync(m.A, m.Id, 1, time.UnixMilliseconds);
    var left = refilled.DeadlineUnixMilliseconds - refilled.ServerUnixMilliseconds;
    var minBonus = (long)(TurnClock.TURN_BONUS_SECONDS + TurnClock.CITY_BONUS_SECONDS + TurnClock.UNIT_BONUS_SECONDS) * 1000;
    left.ShouldBeGreaterThanOrEqualTo((long)INITIAL_BANK.TotalMilliseconds - 10_000 + minBonus);
    left.ShouldBeGreaterThan((long)INITIAL_BANK.TotalMilliseconds);
  }

  [Fact]
  public async Task TestThreeLiveTimeoutsEliminateThePlayer() {
    var time = new ManualTimeProvider(_epoch);
    await using var server = await TestServer.StartTempAsync(time);
    using var m = await server.StartMatchAsync("afk_alice", "afk_bob", LIVE);
    time.Advance(INITIAL_BANK);
    (await m.B.ExpectAsync<TurnStartedPacket>(p => p.GameId == m.Id)).PlayerId.ShouldBe(2u);
    (await m.B.TryReceiveAsync<PlayerEliminatedPacket>(null, QUIET)).ShouldBeNull();
    (await m.B.GetStateAsync(m.Id)).Players.ShouldAllBe(p => p.Alive);

    time.Advance(TimeSpan.FromHours(2));
    foreach (var expected in new[] { 1u, 2u, 1u })
      (await m.B.ExpectAsync<TurnStartedPacket>(p => p.GameId == m.Id)).PlayerId.ShouldBe(expected);
    (await m.B.ExpectAsync<PlayerEliminatedPacket>(p => p.GameId == m.Id)).PlayerId.ShouldBe(1u);
    var over = await m.B.ExpectAsync<GameOverPacket>(p => p.GameId == m.Id);
    (over.Winner, over.Players.Single(p => p.PlayerId == 1).Alive, over.Players.Single(p => p.PlayerId == 2).Alive).ShouldBe((2u, false, true));
    (await m.B.TryReceiveAsync<TurnStartedPacket>(null, QUIET)).ShouldBeNull();
    var final = await m.A.GetStateAsync(m.Id);
    (final.Over, final.Winner).ShouldBe((true, 2u));
  }

  [Fact]
  public async Task TestAnOverdueDailyTurnOnlyMovesWhenAnEligibleMemberAsks() {
    var time = new ManualTimeProvider(_epoch);
    await using var server = await TestServer.StartTempAsync(time);
    using var alice = await server.RegisterAsync("daily_alice");
    using var bob = await server.RegisterAsync("daily_bob");
    using var carol = await server.RegisterAsync("daily_carol");
    var gameId = await TestGames.StartGameAsync(DAILY, alice, bob, carol);
    var opened = await ClockAsync(alice, gameId, 1, time.UnixMilliseconds);
    (opened.TimerMode, opened.DeadlineUnixMilliseconds).ShouldBe((DAILY, time.UnixMilliseconds + (long)TurnClock.DailyTurnLength.TotalMilliseconds));
    var before = await alice.GetStateAsync(gameId);
    (before.Turn, before.CurrentPlayer).ShouldBe((1u, 1u));

    (await carol.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = gameId })).Result.ShouldBe(GameActionResult.Ok);
    foreach (var client in new[] { alice, bob, carol }) {
      (await client.ExpectAsync<PlayerEliminatedPacket>(p => p.GameId == gameId)).PlayerId.ShouldBe(3u);
      (await client.ExpectAsync<GameStatePacket>(p => p.GameId == gameId)).Over.ShouldBeFalse();
    }

    time.Advance(TurnClock.DailyTurnLength + TimeSpan.FromHours(1));
    using var stranger = await server.RegisterAsync("daily_stranger");
    (TestClient Client, ulong Id, uint Turn, uint Player, GameActionResult Expected)[] refusals = [
      (alice, gameId, before.Turn, 1, GameActionResult.InvalidParameters),
      (carol, gameId, before.Turn, 1, GameActionResult.PlayerEliminated),
      (stranger, gameId, before.Turn, 1, GameActionResult.NotInGame),
      (bob, gameId + 1000, before.Turn, 1, GameActionResult.GameNotFound),
      (bob, gameId, before.Turn + 7, 1, GameActionResult.InvalidParameters),
      (bob, gameId, before.Turn, 2, GameActionResult.InvalidParameters)
    ];
    foreach (var r in refusals) (await ResolveAsync(r.Client, r.Id, false, r.Turn, r.Player)).ShouldBe(r.Expected);
    (await alice.GetStateAsync(gameId)).CurrentPlayer.ShouldBe(1u);

    (await ResolveAsync(bob, gameId, false, before.Turn, 1, matchGame: true)).ShouldBe(GameActionResult.Ok);
    (await alice.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId)).PlayerId.ShouldBe(2u);
    (await ClockAsync(bob, gameId, 2, time.UnixMilliseconds)).DeadlineUnixMilliseconds
      .ShouldBe(time.UnixMilliseconds + (long)TurnClock.DailyTurnLength.TotalMilliseconds);
    var after = await alice.GetStateAsync(gameId);
    (after.CurrentPlayer, after.Players.Single(p => p.PlayerId == 1).Alive).ShouldBe((2u, true));
    (await ResolveAsync(bob, gameId, false, before.Turn, 1)).ShouldBe(GameActionResult.InvalidParameters);
    (await alice.GetStateAsync(gameId)).CurrentPlayer.ShouldBe(2u);
  }

  [Fact]
  public async Task TestADailyTurnNeverExpiresOnItsOwnAndAKickEndsATwoPlayerGame() {
    var time = new ManualTimeProvider(_epoch);
    await using var server = await TestServer.StartTempAsync(time);
    using var m = await server.StartMatchAsync("kick_alice", "kick_bob", DAILY);
    var before = await m.A.GetStateAsync(m.Id);
    time.Advance(TurnClock.DailyTurnLength + TimeSpan.FromHours(12));
    (await m.B.TryReceiveAsync<TurnStartedPacket>(null, QUIET)).ShouldBeNull();
    (await m.B.TryReceiveAsync<PlayerEliminatedPacket>(null, TimeSpan.Zero)).ShouldBeNull();
    (await m.B.TryReceiveAsync<GameOverPacket>(null, TimeSpan.Zero)).ShouldBeNull();
    var idle = await m.B.GetStateAsync(m.Id);
    (idle.Turn, idle.CurrentPlayer, idle.Over).ShouldBe((before.Turn, before.CurrentPlayer, false));

    (await ResolveAsync(m.B, m.Id, true, before.Turn, 1, matchGame: true)).ShouldBe(GameActionResult.Ok);
    foreach (var client in new[] { m.A, m.B }) {
      (await client.ExpectAsync<PlayerEliminatedPacket>(p => p.GameId == m.Id)).PlayerId.ShouldBe(1u);
      var over = await client.ExpectAsync<GameOverPacket>(p => p.GameId == m.Id);
      (over.Winner, over.Players.Single(p => p.PlayerId == 1).Alive).ShouldBe((2u, false));
    }
    var final = await m.A.GetStateAsync(m.Id);
    (final.Over, final.Winner).ShouldBe((true, 2u));
    (await ResolveAsync(m.B, m.Id, true, before.Turn, 1)).ShouldBe(GameActionResult.GameOver);
    (await m.B.TryReceiveAsync<GameClockPacket>(p => p.ServerUnixMilliseconds >= time.UnixMilliseconds, QUIET)).ShouldBeNull();
  }

  private static async Task<GameActionResult> ResolveAsync(TestClient client, ulong gameId, bool kick, uint turn,
    uint player, bool matchGame = false) =>
    (await client.RequestAsync<MembershipResultPacket>(
      new ResolveOverdueTurnPacket { GameId = gameId, Kick = kick, ExpectedTurn = turn, ExpectedPlayer = player },
      matchGame ? p => p.GameId == gameId : null)).Result;

  private static Task<GameClockPacket> ClockAsync(TestClient client, ulong gameId, uint playerId, long notBefore) =>
    client.ExpectAsync<GameClockPacket>(p => p.GameId == gameId && p.PlayerId == playerId && p.ServerUnixMilliseconds >= notBefore);
}
