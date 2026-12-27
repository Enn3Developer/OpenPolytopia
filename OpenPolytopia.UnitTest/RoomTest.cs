namespace OpenPolytopia;

using Server;
using Shouldly;

public class RoomTest {
  private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10), _moment = TimeSpan.FromMilliseconds(60);

  private static async Task ShouldWaitAsync(Task entering, string why) => (await Task.WhenAny(entering, Task.Delay(_moment))).ShouldNotBeSameAs(entering, why);

  [Fact]
  public async Task TestManyTogetherOrOneAlone() {
    using var room = new Room();
    await room.EnterAsync();
    await room.EnterAsync().WaitAsync(_timeout);
    var alone = room.EnterAloneAsync();
    await ShouldWaitAsync(alone, "Somebody is still inside");
    var late = room.EnterAsync();
    room.Leave();
    await ShouldWaitAsync(alone, "One of them is still there");
    await ShouldWaitAsync(late, "Whoever wants to be alone was here first");
    room.Leave();
    await alone.WaitAsync(_timeout);
    await ShouldWaitAsync(late, "Alone means alone");
    room.LeaveAlone();
    await late.WaitAsync(_timeout);
    room.Leave();
    await room.EnterAloneAsync().WaitAsync(_timeout);
    room.LeaveAlone();
  }

  [Fact]
  public async Task TestWhoeverGivesUpLeavesNothingBehind() {
    using var room = new Room();
    using var patience = new CancellationTokenSource();
    await room.EnterAsync();
    var alone = room.EnterAloneAsync(patience.Token);
    var late = room.EnterAsync(patience.Token);
    await patience.CancelAsync();
    await Should.ThrowAsync<OperationCanceledException>(alone);
    // The door may open a moment before this one gives up, too.
    try {
      await late;
      room.Leave();
    }
    catch (OperationCanceledException) { }
    await room.EnterAsync().WaitAsync(_timeout);
    room.Leave();
    room.Leave();
    await room.EnterAloneAsync().WaitAsync(_timeout);
    using var impatient = new CancellationTokenSource(_moment);
    await Should.ThrowAsync<OperationCanceledException>(room.EnterAsync(impatient.Token));
    room.LeaveAlone();
    await room.EnterAsync().WaitAsync(_timeout);
    room.Leave();
  }

  [Fact]
  public async Task TestNobodyIsEverInTheWay() {
    using var room = new Room();
    var (together, most, alone, mistakes) = (0, 0, 0, 0);
    await Task.WhenAll(Enumerable.Range(0, 24).Select(who => Task.Run(async () => {
      for (var i = 0; i < 300; i++) {
        if ((who + i) % 7 == 0) {
          await room.EnterAloneAsync();
          if (Interlocked.Increment(ref alone) != 1 || Volatile.Read(ref together) != 0) Interlocked.Increment(ref mistakes);
          if (i % 5 == 0) await Task.Yield();
          Interlocked.Decrement(ref alone);
          room.LeaveAlone();
          continue;
        }
        await room.EnterAsync();
        var now = Interlocked.Increment(ref together);
        for (var seen = Volatile.Read(ref most); now > seen; seen = Volatile.Read(ref most)) Interlocked.CompareExchange(ref most, now, seen);
        if (Volatile.Read(ref alone) != 0) Interlocked.Increment(ref mistakes);
        if (i % 3 == 0) await Task.Yield();
        Interlocked.Decrement(ref together);
        room.Leave();
      }
    }))).WaitAsync(_timeout);
    mistakes.ShouldBe(0);
    most.ShouldBeGreaterThan(1, "Many can be in it at the same time");
  }
}
