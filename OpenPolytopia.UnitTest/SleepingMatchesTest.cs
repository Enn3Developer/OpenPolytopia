namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>
/// Where everybody has a day for their turn, nobody is looking most of the time. The server puts such a match away, and nobody may be able to
/// tell when they come back.
/// </summary>
public class SleepingMatchesTest {
  private const uint DAILY = (uint)TurnTimerMode.Daily, LIVE = (uint)TurnTimerMode.Live;
  private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero));

  /// <summary>Goes around until everybody who can has gone to sleep.</summary>
  private async Task WaitForTheNightAsync(TestServer server) {
    await server.LookAroundAsync();
    _time.Advance(GameManager.BEDTIME);
    await server.LookAroundAsync();
  }

  private async Task<(TestServer Server, TestMatch Match)> BeginAsync(string who, uint timer = DAILY) {
    // Nobody goes around on their own here.
    var server = await TestServer.StartTempAsync(_time, round: TimeSpan.FromHours(1));
    return (server, await server.StartMatchAsync($"{who}_clara", $"{who}_dario", timer));
  }

  [Fact]
  public async Task TestNobodyNoticesThatAMatchHasBeenAsleep() {
    var (server, match) = await BeginAsync("sleepy");
    await using var _ = server;
    using var both = match;
    var (id, before) = (match.Id, await match.B.GetStateAsync(match.Id));
    await match.B.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = id });
    await match.A.SendAsync(new ReactionPacket { GameId = id, Reaction = Reaction.Duck });
    (await match.A.EndTurnAsync(id)).Result.ShouldBe(GameActionResult.Ok);
    await WaitForTheNightAsync(server);
    server.Inside.MatchesAwake.ShouldBe(1, "Clara is still looking at it");
    await match.A.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = id });
    await WaitForTheNightAsync(server);
    server.Inside.MatchesAwake.ShouldBe(0);

    foreach (var player in (TestClient[])[match.A, match.B]) {
      var mine = (await player.GetMyGamesAsync()).Games.ShouldHaveSingleItem();
      (mine.GameId, mine.Turn, mine.CurrentPlayer, mine.Players.Count).ShouldBe((id, 1u, 2u, 2));
    }
    (await match.A.RequestAsync<ActiveGamesPacket>(new GetActiveGamesPacket())).Games.ShouldHaveSingleItem().GameId.ShouldBe(id);
    server.Inside.MatchesAwake.ShouldBe(0, "Whoever only reads a list doesn't wake anybody");

    await match.B.SendAsync(new JoinGamePacket { GameId = id });
    (await match.B.ExpectAsync<MissedPacket>(p => p.GameId == id)).Count.ShouldBe(2u, "A duck, and the end of a turn");
    (await match.B.ExpectAsync<GameStatePacket>(p => p.GameId == id)).Tiles.ShouldBe(before.Tiles, "First as it was when Dario left");
    (await match.B.ExpectAsync<ReactionPacket>()).Reaction.ShouldBe(Reaction.Duck);
    (await match.B.ExpectAsync<TurnStartedPacket>()).PlayerId.ShouldBe(2u);
    (await match.B.ExpectAsync<GameStatePacket>(p => p.GameId == id)).CurrentPlayer.ShouldBe(2u);
    server.Inside.MatchesAwake.ShouldBe(1);
    (await match.B.EndTurnAsync(id)).Result.ShouldBe(GameActionResult.Ok);
  }

  /// <summary>Names and pieces change wherever somebody plays, also where nobody is looking.</summary>
  [Fact]
  public async Task TestANewNameGetsToAMatchThatIsAsleep() {
    var (server, match) = await BeginAsync("renamed");
    await using var _ = server;
    using var both = match;
    foreach (var player in (TestClient[])[match.A, match.B]) await player.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match.Id });
    await WaitForTheNightAsync(server);
    server.Inside.MatchesAwake.ShouldBe(0);
    (await match.A.RequestAsync<SetNameResponsePacket>(new SetNamePacket { Name = "Clara the Great" })).Ok.ShouldBeTrue();
    await WaitForTheNightAsync(server);
    server.Inside.MatchesAwake.ShouldBe(0, "It goes right back to sleep");
    (await match.B.RequestAsync<SetNameResponsePacket>(new SetNamePacket { Name = match.B.Name })).Ok.ShouldBeTrue();
    server.Inside.MatchesTaken.ShouldBe(0, "It's the name that he had before: there is nothing to write, and nobody has to look at it again");
    string NameIn(IEnumerable<GamePlayerInfo> players) => players.Single(player => player.PlayerId == 1).Name;
    NameIn((await match.B.GetMyGamesAsync()).Games.ShouldHaveSingleItem().Players).ShouldBe("Clara the Great");
    await server.RestartAsync();
    await match.B.ComeBackAsync();
    NameIn((await match.B.GetMyGamesAsync()).Games.ShouldHaveSingleItem().Players).ShouldBe("Clara the Great", "It's written down, too");
    (await match.B.JoinGameAsync(match.Id)).Players[0].Name.ShouldBe("Clara the Great");
  }

  /// <summary>A clock that ticks, a bot that has to play: that doesn't wait until somebody comes back.</summary>
  [Fact]
  public async Task TestWhereSomethingHappensNobodySleeps() {
    var (server, match) = await BeginAsync("awake", LIVE);
    await using var _ = server;
    using var both = match;
    foreach (var player in (TestClient[])[match.A, match.B]) await player.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match.Id });
    for (var i = 0; i < 3; i++) await WaitForTheNightAsync(server);
    server.Inside.MatchesAwake.ShouldBe(1, "The clock goes on without them");
    // They have a minute, and some seconds more for every turn; after three of those nobody waits for them any more.
    for (var i = 0; i < 9; i++) await WaitForTheNightAsync(server);
    server.Inside.MatchesAwake.ShouldBe(0);
    using (var store = new ServerStore(server.DatabasePath)) store.State.LoadMatchIds().ShouldBeEmpty("It's over, although nobody has asked");
    (await match.A.GetStateAsync(match.Id)).Over.ShouldBeTrue();
  }

  /// <summary>After a restart they all sleep until somebody comes: a server with thousands of them is there at once, and has room for more.</summary>
  [Fact]
  public async Task TestAfterARestartOnlyThoseWakeUpWhereSomebodyComes() {
    var (server, match) = await BeginAsync("restart");
    await using var _ = server;
    using var both = match;
    using var other = await server.StartMatchAsync("restart_bea", "restart_fern", DAILY);
    await server.RestartAsync();
    server.Inside.MatchesAwake.ShouldBe(0);
    await match.A.ComeBackAsync();
    (await match.A.JoinGameAsync(match.Id)).CurrentPlayer.ShouldBe(1u);
    server.Inside.MatchesAwake.ShouldBe(1);
    (await match.A.EndTurnAsync(match.Id)).Result.ShouldBe(GameActionResult.Ok);
    (await match.A.JoinGameAsync(other.Id, expectOk: false)).Result.ShouldBe(GameActionResult.NotInGame);
  }

  /// <summary>What a match was like is written down piece by piece, and it has to be all there in the end, however often somebody has slept.</summary>
  [Fact]
  public async Task TestARecordingHasNoHoles() {
    var (server, match) = await BeginAsync("whole");
    await using var _ = server;
    using var both = match;
    var turn = 1u;
    for (var night = 0; night < 3; night++) {
      for (var i = 0; i < 4; i++) turn = await TestGames.NextRoundAsync(match.Id, turn, match.A, match.B);
      foreach (var player in (TestClient[])[match.A, match.B]) await player.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = match.Id });
      await WaitForTheNightAsync(server);
      server.Inside.MatchesAwake.ShouldBe(0);
      if (night == 1) {
        await server.RestartAsync();
        await match.A.ComeBackAsync();
        await match.B.ComeBackAsync();
      }
      foreach (var player in (TestClient[])[match.A, match.B]) await player.JoinGameAsync(match.Id);
    }
    (await match.A.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = match.Id })).Result.ShouldBe(GameActionResult.Ok);
    var replay = Replay.Read(await match.A.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = match.Id })).ShouldNotBeNull();
    replay.Frames.Where(frame => frame.Event == ReplayEvent.Turn).Select(frame => (frame.Turn, frame.CurrentPlayer))
      .ShouldBe(Enumerable.Range(0, 24).Select(i => i % 2 == 0 ? ((uint)(i / 2) + 1, 2u) : ((uint)(i / 2) + 2, 1u)));
    replay.Frames[^1].Event.ShouldBe(ReplayEvent.End);
    using var store = new ServerStore(server.DatabasePath);
    store.State.LoadRecording(match.Id).ShouldBeEmpty("Its pages are bound now, and somewhere else");
  }
}
