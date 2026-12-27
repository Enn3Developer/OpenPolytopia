namespace OpenPolytopia;

using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Shouldly;

/// <summary>Whether the server is still there, and whether what is on the screen is what happens there.</summary>
public class PulseTest {
  private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);

  /// <summary>Somebody who looks once a second, on a line where things can be heard at certain moments.</summary>
  private sealed class Night(bool answers) {
    private static readonly DateTime _begin = new(2026, 12, 27, 2, 0, 0, DateTimeKind.Utc);
    private readonly Vigil _vigil = new(_begin);
    private DateTime _now = _begin, _heard = _begin;
    public int Questions { get; private set; }
    public void Hears() => _heard = _now;
    public void Sleeps(double seconds) => _now = _now.AddSeconds(seconds);
    /// <returns>After how many looks it was over, or null if it never was.</returns>
    public int? Looks(int times, Func<int, bool>? hears = null) {
      for (var i = 1; i <= times; i++) {
        _now = _now.AddSeconds(1);
        if (hears?.Invoke(i) == true) _heard = _now.AddMilliseconds(-400);
        var (isOver, asks) = _vigil.Look(_heard, _now, answers);
        if (isOver) return i;
        if (asks) Questions++;
      }
      return null;
    }
  }

  [Fact]
  public void TestWhoeverStopsAnsweringIsNotThereAnyMore() {
    var night = new Night(answers: true);
    night.Hears();
    // An answer now and then is enough, and one that gets lost is no reason to hang up.
    night.Looks(300, i => i % 2 == 0).ShouldBeNull();
    night.Questions.ShouldBe(150);
    night.Looks(60, i => i % 6 == 0).ShouldBeNull();
    night.Looks(20).ShouldBe(Vigil.SILENT_LOOKS);
  }

  /// <summary>Servers before 0.5.1 don't know the question. They are there nevertheless, and say something every ten seconds.</summary>
  [Fact]
  public void TestNotEverybodyKnowsTheQuestion() {
    var night = new Night(answers: false);
    night.Looks(1, _ => true).ShouldBeNull();
    night.Looks(300, i => i % 10 == 0).ShouldBeNull();
    night.Looks(60).ShouldBe(30);
  }

  [Fact]
  public void TestEverybodyAnswersAGreeting() => new Night(answers: false).Looks(20).ShouldBe(Vigil.SILENT_LOOKS);

  /// <summary>Nobody has heard anything while the computer was asleep, and that doesn't mean that there was nothing.</summary>
  [Fact]
  public void TestSleepIsNotSilence() {
    var night = new Night(answers: true);
    night.Looks(4, _ => true).ShouldBeNull();
    night.Sleeps(20);
    night.Looks(6).ShouldBeNull();
    night.Looks(1, _ => true).ShouldBeNull();
    // After so long the server has given up.
    night.Sleeps(600);
    night.Looks(1).ShouldBe(1);
  }

  /// <summary>All of it together, with a server that answers as long as it feels like it.</summary>
  [Fact]
  public async Task TestTheLineIsWatched() {
    PacketRegistrar.RegisterAllPackets();
    using var server = new ServerConnection(0, "127.0.0.1");
    var (isTalking, match) = (true, 0ul);
    server.OnPacketReceived += (guest, packet) => {
      if (packet is HandshakePacket) {
        server.CompleteHandshake(guest.Id);
        server.SendTo(guest.Id, new HandshakeResponsePacket { Ok = true });
      }
      if (packet is not PulsePacket pulse) return Task.CompletedTask;
      match = pulse.GameId;
      if (Volatile.Read(ref isTalking)) server.SendTo(guest.Id, new PulseResponsePacket { Stamp = pulse.Stamp, GameId = pulse.GameId });
      return Task.CompletedTask;
    };
    _ = server.RunAsync();
    using var client = new ClientConnection("127.0.0.1", server.Port) { CheckInterval = TimeSpan.FromMilliseconds(400), Pulses = true, Watching = 7 };
    var hungUp = 0;
    client.OnDisconnected += () => Interlocked.Increment(ref hungUp);
    await client.ConnectAsync();
    await client.SendPacketAsync(new HandshakePacket { Version = NetworkConstants.VERSION });
    await UntilAsync(() => client.RoundTrip != null, "Nobody has answered");
    client.RoundTrip!.Value.ShouldBeInRange(TimeSpan.Zero, TimeSpan.FromSeconds(5));
    match.ShouldBe(7ul);
    Volatile.Write(ref isTalking, false);
    await UntilAsync(() => !client.Connected, "It never notices");
    await UntilAsync(() => Volatile.Read(ref hungUp) == 1, "Nobody hears about it");
  }

  private static Task UntilAsync(Func<bool> done, string what) => TestPolling.UntilAsync(() => Task.FromResult(done()), _timeout, what);

  /// <summary>All the tests that say what somebody doesn't hear count on this.</summary>
  [Fact]
  public async Task TestWhateverHasHappenedComesBeforeTheAnswer() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("fence_clara", "fence_dario");
    for (var turn = 1u; turn <= 25; turn++) {
      foreach (var (player, other) in ((TestClient, TestClient)[])[(match.A, match.B), (match.B, match.A)]) {
        (await player.EndTurnAsync(match.Id, turn)).Result.ShouldBe(GameActionResult.Ok);
        await other.CatchUpAsync(match.Id);
        other.Take<TurnStartedPacket>(news => news.PlayerId == (other == match.A ? 1u : 2u)).ShouldNotBeNull($"turn {turn}");
      }
    }
    await match.A.ShouldNotHearAsync<GameOverPacket>(match.Id);
    await match.A.SendAsync(new ChatMessagePacket { Text = "Hello?" });
    await match.A.CatchUpAsync();
    await match.B.CatchUpAsync();
    match.B.Take<ChatMessagePacket>().ShouldNotBeNull().Text.ShouldBe("Hello?");
  }

  [Fact]
  public async Task TestTheServerSaysHowTheMatchIsGoing() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("pulse_clara", "pulse_dario");
    Task<PulseResponsePacket> AskAsync(TestClient who, ulong game, uint stamp) => who.RequestAsync<PulseResponsePacket>(new PulsePacket { Stamp = stamp, GameId = game }, p => p.Stamp == stamp);
    void ShouldSay(PulseResponsePacket pulse, bool isThere, uint turn, uint player) => (pulse.IsThere, pulse.Turn, pulse.CurrentPlayer).ShouldBe((isThere, turn, player));

    ShouldSay(await AskAsync(match.A, match.Id, 1), true, 1, 1);
    // Whatever has happened before has been told before.
    await match.A.SendAsync(new EndTurnPacket { GameId = match.Id });
    await match.A.SendAsync(new PulsePacket { Stamp = 2, GameId = match.Id });
    var order = new List<string>();
    while (order.Count < 3) order.Add((await match.A.ExpectAsync<IPacket>(p => p is EndTurnResponsePacket or TurnStartedPacket or PulseResponsePacket)).GetType().Name);
    order.ShouldBe([nameof(EndTurnResponsePacket), nameof(TurnStartedPacket), nameof(PulseResponsePacket)]);
    ShouldSay(await AskAsync(match.B, match.Id, 3), true, 1, 2);

    // Somebody who has left hears that nobody tells them anything, and strangers don't get to know more than that.
    (await match.B.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match.Id })).Result.ShouldBe(GameActionResult.Ok);
    ShouldSay(await AskAsync(match.B, match.Id, 4), false, 0, 0);
    using var stranger = await server.RegisterAsync("pulse_mallory");
    ShouldSay(await AskAsync(stranger, match.Id, 5), false, 0, 0);
    ShouldSay(await AskAsync(stranger, 0, 6), false, 0, 0);
    await stranger.RequestAsync<GameStatePacket>(new SpectateGamePacket { GameId = match.Id });
    ShouldSay(await AskAsync(stranger, match.Id, 7), true, 0, 0);
    // At the door nobody is thrown out for asking.
    using var guest = await server.ConnectAsync();
    ShouldSay(await AskAsync(guest, 0, 8), false, 0, 0);
    guest.Connected.ShouldBeTrue();
  }
}
