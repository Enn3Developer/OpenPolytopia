namespace OpenPolytopia;

using System.Text.Json;
using Server;
using Shouldly;

public class TurnClockTest {
  private static readonly DateTimeOffset _start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
  private static readonly int[] _playerIds = [1, 2];

  private static TurnClock NewClock(TurnTimerMode mode = TurnTimerMode.Live) => new(mode, _playerIds);
  private static TurnClock StartedClock(TurnTimerMode mode = TurnTimerMode.Live) {
    var clock = NewClock(mode);
    clock.Begin(1, _start);
    return clock;
  }
  private static TurnClockState RoundTrip(TurnClockState state) =>
    JsonSerializer.Deserialize<TurnClockState>(JsonSerializer.Serialize(state)).ShouldNotBeNull();

  [Fact]
  public void TestInitialStateBeginAndValidation() {
    var clock = NewClock();
    (clock.Running, clock.IsExpired(_start.AddYears(1)), clock.Poll(_start.AddYears(1))).ShouldBe((false, false, TurnClockDecision.None));
    foreach (var id in _playerIds)
      (clock.BankOf(id, _start), clock.Players[id].Timeouts, clock.Players[id].Eliminated)
        .ShouldBe((TimeSpan.FromSeconds(TurnClock.INITIAL_BANK_SECONDS), 0, false));
    Should.Throw<ArgumentException>(() => clock.Begin(42, _start));
    Should.Throw<ArgumentException>(() => clock.BankOf(42, _start));
    Should.Throw<InvalidOperationException>(() => clock.Complete(0, 0, _start));

    clock.Begin(1, _start.ToOffset(TimeSpan.FromHours(5)));
    (clock.Running, clock.ActivePlayer, clock.TurnStartedUtc, clock.DeadlineUtc!.Value.Offset, clock.DeadlineUtc)
      .ShouldBe((true, 1, _start, TimeSpan.Zero, _start.AddSeconds(TurnClock.INITIAL_BANK_SECONDS)));
    (clock.BankOf(1, _start.AddSeconds(20)), clock.BankOf(2, _start.AddSeconds(20)))
      .ShouldBe((TimeSpan.FromSeconds(40), TimeSpan.FromSeconds(TurnClock.INITIAL_BANK_SECONDS)));
    Should.Throw<InvalidOperationException>(() => clock.Begin(2, _start));
  }

  [Fact]
  public void TestCompleteBonusClampingAndFullRound() {
    var clock = StartedClock();
    clock.Complete(2, 3, _start.AddSeconds(20)).ShouldBe(TurnClockDecision.Completed);
    var expected = 40d + TurnClock.TURN_BONUS_SECONDS + (2 * TurnClock.CITY_BONUS_SECONDS) + (3 * TurnClock.UNIT_BONUS_SECONDS);
    (clock.BankOf(1, _start.AddSeconds(20)), clock.Running, clock.DeadlineUtc == null).ShouldBe((TimeSpan.FromSeconds(expected), false, true));

    var late = StartedClock();
    (late.Complete(0, 0, _start.AddSeconds(90)), late.Players[1].Timeouts, late.Players[1].Eliminated)
      .ShouldBe((TurnClockDecision.Completed, 0, false));

    var clamped = StartedClock();
    clamped.Remaining(_start.AddSeconds(500)).ShouldBe(TimeSpan.Zero);
    clamped.Complete(0, 0, _start.AddSeconds(500));
    clamped.BankOf(1, _start).ShouldBe(TimeSpan.FromSeconds(TurnClock.TURN_BONUS_SECONDS));

    var round = NewClock();
    var now = _start;
    round.Begin(1, now);
    now = now.AddSeconds(15);
    round.Complete(1, 0, now).ShouldBe(TurnClockDecision.Completed);
    round.Begin(2, now);
    now = now.AddSeconds(25);
    round.Complete(1, 1, now).ShouldBe(TurnClockDecision.Completed);
    (round.BankOf(1, now), round.BankOf(2, now)).ShouldBe((TimeSpan.FromSeconds(45 + 8 + 12), TimeSpan.FromSeconds(35 + 8 + 12 + 1)));
    round.Begin(1, now);
    round.DeadlineUtc.ShouldBe(now.AddSeconds(65));
  }

  [Fact]
  public void TestLiveExpiryPollSkipAndElimination() {
    var clock = StartedClock();
    (clock.IsExpired(_start.AddSeconds(59)), clock.IsExpired(_start.AddSeconds(60))).ShouldBe((false, true));
    (clock.Poll(_start.AddSeconds(30)), clock.Poll(_start.AddSeconds(60)), clock.Running, clock.Players[1].Timeouts)
      .ShouldBe((TurnClockDecision.None, TurnClockDecision.TimedOut, true, 0));
    Should.Throw<InvalidOperationException>(() => clock.Skip(0, 0, _start.AddSeconds(30)));
    clock.Players[1].Timeouts.ShouldBe(0);

    (clock.Skip(1, 0, _start.AddSeconds(60)), clock.Players[1].Timeouts, clock.Players[1].Eliminated, clock.Running, clock.BankOf(1, _start))
      .ShouldBe((TurnClockDecision.TimedOut, 1, false, false, TimeSpan.FromSeconds(TurnClock.TURN_BONUS_SECONDS + TurnClock.CITY_BONUS_SECONDS)));

    for (var turn = 0; turn < 5; turn++) {
      clock.Begin(1, _start);
      clock.Complete(0, 0, _start.AddSeconds(1));
    }
    clock.Begin(1, _start);
    (clock.Skip(0, 0, _start.AddSeconds(1000)), clock.Players[1].Timeouts, clock.Players[1].Eliminated).ShouldBe((TurnClockDecision.TimedOut, 2, false));
    clock.Begin(1, _start);
    (clock.Skip(0, 0, _start.AddSeconds(1000)), clock.Players[1].Timeouts, clock.Players[1].Eliminated, clock.Players[2].Timeouts)
      .ShouldBe((TurnClockDecision.Eliminated, TurnClock.TIMEOUTS_BEFORE_ELIMINATION, true, 0));
    Should.Throw<ArgumentException>(() => clock.Begin(1, _start));
  }

  [Fact]
  public void TestDailyModeDeadlineSkipAndKick() {
    var clock = StartedClock(TurnTimerMode.Daily);
    (clock.DeadlineUtc, clock.Remaining(_start.AddHours(6))).ShouldBe((_start.AddHours(24), TimeSpan.FromHours(18)));
    clock.Complete(3, 4, _start.AddHours(6));
    clock.BankOf(1, _start).ShouldBe(TimeSpan.Zero);
    clock.Begin(1, _start.AddHours(6));
    clock.DeadlineUtc.ShouldBe(_start.AddHours(30));

    var late = _start.AddHours(36);
    (clock.IsExpired(late), clock.Poll(late), clock.Running, clock.ActivePlayer, clock.Players[1].Timeouts)
      .ShouldBe((true, TurnClockDecision.Overdue, true, 1, 0));
    (clock.Skip(0, 0, late), clock.Running, clock.Players[1].Timeouts).ShouldBe((TurnClockDecision.TimedOut, false, 1));
    for (var turn = 1; turn < 5; turn++) {
      var now = _start.AddDays(turn + 2);
      clock.Begin(1, now);
      clock.Skip(1, 1, now.AddDays(1)).ShouldBe(TurnClockDecision.TimedOut);
    }
    clock.Players[1].Eliminated.ShouldBeFalse();

    var dailyClock = StartedClock(TurnTimerMode.Daily);
    Should.Throw<InvalidOperationException>(() => dailyClock.Kick(_start.AddHours(23)));
    dailyClock.Players[1].Eliminated.ShouldBeFalse();
    (dailyClock.Kick(_start.AddHours(30)), dailyClock.Players[1].Eliminated, dailyClock.Players[1].Timeouts, dailyClock.Running)
      .ShouldBe((TurnClockDecision.Eliminated, true, TurnClock.TIMEOUTS_BEFORE_ELIMINATION, false));
  }

  [Fact]
  public void TestSnapshotRoundTripOfflineTimeCountersAndValidation() {
    var clock = StartedClock();
    clock.Complete(1, 2, _start.AddSeconds(10));
    clock.Begin(2, _start.AddSeconds(10));
    var r = TurnClock.FromSnapshot(RoundTrip(clock.ToSnapshot()));
    (r.Mode, r.ActivePlayer, r.DeadlineUtc, r.TurnStartedUtc, r.BankOf(1, _start))
      .ShouldBe((TurnTimerMode.Live, 2, clock.DeadlineUtc, clock.TurnStartedUtc, clock.BankOf(1, _start)));

    var offline = TurnClock.FromSnapshot(RoundTrip(StartedClock().ToSnapshot()));
    (offline.Remaining(_start.AddSeconds(45)), offline.IsExpired(_start.AddSeconds(45)), offline.Poll(_start.AddSeconds(61)))
      .ShouldBe((TimeSpan.FromSeconds(15), false, TurnClockDecision.TimedOut));

    var timedOut = NewClock();
    for (var i = 0; i < 2; i++) {
      timedOut.Begin(1, _start);
      timedOut.Skip(0, 0, _start.AddSeconds(1000));
    }
    var rt = TurnClock.FromSnapshot(RoundTrip(timedOut.ToSnapshot()));
    rt.Players[1].Timeouts.ShouldBe(2);
    rt.Begin(1, _start);
    rt.Skip(0, 0, _start.AddSeconds(1000)).ShouldBe(TurnClockDecision.Eliminated);

    var detached = NewClock();
    var snap = detached.ToSnapshot();
    (snap.Players[0].Timeouts, snap.ActivePlayer) = (7, 99);
    (detached.Players[_playerIds[0]].Timeouts, detached.ActivePlayer).ShouldBe((0, 0));

    var daily = TurnClock.FromSnapshot(RoundTrip(StartedClock(TurnTimerMode.Daily).ToSnapshot()));
    (daily.Mode, daily.Poll(_start.AddHours(25))).ShouldBe((TurnTimerMode.Daily, TurnClockDecision.Overdue));

    var invalid = NewClock().ToSnapshot();
    invalid.ActivePlayer = 1;
    Should.Throw<ArgumentException>(() => TurnClock.FromSnapshot(invalid));
  }
}
