namespace OpenPolytopia;

using System.Globalization;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;
using Xunit;

/// <summary>The match of the day: the same one for everybody, and one try each.</summary>
public class DailyMatchTest {
  private static readonly DateTimeOffset _noon = DateTimeOffset.Parse("2026-12-24T12:00:00Z", CultureInfo.InvariantCulture);
  private static readonly TribeType[] _tribes = Enum.GetValues<TribeType>();
  private static int Day(string date) => DateOnly.Parse(date, CultureInfo.InvariantCulture).DayNumber;

  [Fact]
  public void TestADayIsTheSameForEverybodyAndNoTwoAreAlike() {
    var thursday = Day("2026-12-24");
    var (one, other) = (DailyMatch.Of(thursday, 7, _tribes), DailyMatch.Of(thursday, 7, _tribes));
    (one with { Rivals = [] }).ShouldBe(other with { Rivals = [] });
    one.Rivals.ShouldBe(other.Rivals);
    var year = Enumerable.Range(thursday, 365).Select(day => DailyMatch.Of(day, 7, _tribes)).ToList();
    year.Select(match => match.Seed).Distinct().Count().ShouldBe(365);
    year.Select(match => match.Tribe).Distinct().Count().ShouldBe(_tribes.Length, "Everybody gets their day");
    year.Select(match => match.Map).Distinct().Count().ShouldBe(6);
    foreach (var match in year) {
      match.Rivals.Select(rival => rival.Tribe).Append(match.Tribe).ShouldBeUnique();
      match.Rivals.Select(rival => rival.Name).ShouldBeUnique();
      string.Join(", ", match.Rivals.Select(rival => rival.Name)).Split(", ").Length.ShouldBe(match.Rivals.Count, "Names travel in one line");
    }
    DailyMatch.Of(thursday, 8, _tribes).Seed.ShouldNotBe(one.Seed, "Nobody can rehearse it somewhere else");
  }

  [Fact]
  public void TestTheWeekGetsHarder() {
    var week = Enumerable.Range(Day("2026-12-21"), 7).Select(day => DailyMatch.Of(day, 0, _tribes).Difficulty).ToList();
    week[0].ShouldBe((byte)1, "Mondays are hard enough");
    week[5].ShouldBe((byte)4);
    week[..6].ShouldBeInOrder(SortDirection.Ascending);
  }

  [Fact]
  public async Task TestEverybodyHasTheSameBoardAndOneTry() {
    var time = new ManualTimeProvider(_noon);
    await using var server = await TestServer.StartTempAsync(time);
    using var clara = await server.RegisterAsync("daily_clara");
    using var dario = await server.RegisterAsync("daily_dario");
    var today = await clara.RequestAsync<DailyPacket>(new GetDailyPacket());
    (today.Day, today.HowMany, today.MyPlace, today.GameId, today.SecondsLeft).ShouldBe((Day("2026-12-24"), 0u, 0u, 0ul, 12u * 3600));
    (await dario.RequestAsync<DailyPacket>(new GetDailyPacket())).Name.ShouldBe(today.Name);

    // They sit at two tables, and see the same thing.
    var hers = (await clara.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId;
    var his = (await dario.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId;
    his.ShouldNotBe(hers);
    var (mine, theirs) = (await clara.JoinGameAsync(hers), await dario.JoinGameAsync(his));
    mine.Tiles.ShouldBe(theirs.Tiles);
    mine.Players.Select(p => (p.Tribe, p.Name)).Skip(1).ShouldBe(theirs.Players.Select(p => (p.Tribe, p.Name)).Skip(1));
    mine.Players[0].Tribe.ShouldBe(today.Tribe);
    (await clara.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId.ShouldBe(hers, "She goes back to the same one");

    // Whoever gives up has had their try.
    await clara.SendAsync(new ResignGamePacket { GameId = hers });
    await clara.ExpectAsync<MembershipResultPacket>(result => result.GameId == hers);
    var after = await UntilPlayedAsync(clara);
    (after.MyPlace, after.HowMany, after.Streak, after.GameId, after.Best.Count).ShouldBe((1u, 1u, 1u, 0ul, 1));
    (await clara.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId.ShouldBe(0ul);
    var other = await dario.RequestAsync<DailyPacket>(new GetDailyPacket());
    (other.MyPlace, other.MyGame).ShouldBe((0u, 0ul));

    // She can show around how it went, and nobody who still has to play gets to know it from the server.
    after.MyGame.ShouldBe(hers);
    var tale = (await clara.RequestAsync<EndingPacket>(new GetEndingPacket { GameId = hers })).Tale;
    tale.Players.Select(player => player.Tribe).ShouldBe(mine.Players.Select(player => player.Tribe));
    (await dario.RequestAsync<EndingPacket>(new GetEndingPacket { GameId = hers })).Tale.Players.ShouldBeEmpty();

    // Tomorrow there is another one, and it says who was the best.
    time.Advance(TimeSpan.FromDays(1));
    var tomorrow = await clara.RequestAsync<DailyPacket>(new GetDailyPacket());
    (tomorrow.Day, tomorrow.HowMany, tomorrow.MyPlace, tomorrow.Streak, tomorrow.YesterdayName).ShouldBe((today.Day + 1, 0u, 0u, 1u, clara.Name));
    (await clara.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId.ShouldNotBe(0ul);
  }

  [Fact]
  public async Task TestADayCanBeFinishedLateButNotForever() {
    var time = new ManualTimeProvider(_noon);
    await using var server = await TestServer.StartTempAsync(time);
    using var clara = await server.RegisterAsync("late_clara");
    using var visitor = await server.RegisterAsync("late_visitor");
    await visitor.RequestAsync<DailyReadyPacket>(new PlayDailyPacket());
    var games = new List<ulong>();
    for (var day = 0; day < 4; day++) {
      games.Add((await clara.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId);
      await server.LookAroundAsync();
      (await clara.GetMyGamesAsync()).Games.Select(game => game.GameId).ShouldBe(games.TakeLast(2), ignoreOrder: true, "Today's and yesterday's");
      // Whoever never asks for another one doesn't leave their pieces on the table either.
      (await visitor.GetMyGamesAsync()).Games.Count.ShouldBe(day < 2 ? 1 : 0);
      time.Advance(TimeSpan.FromDays(1));
    }
  }

  [Fact]
  public async Task TestNobodySeesTheBoardBeforePlayingOnIt() {
    var time = new ManualTimeProvider(_noon);
    await using var server = await TestServer.StartTempAsync(time);
    using var clara = await server.RegisterAsync("spoiler_clara");
    using var dario = await server.RegisterAsync("spoiler_dario");
    async Task<(GameActionResult Replay, int Story)> LookAsync(ulong game) => (
      (await dario.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = game })).Result,
      (await dario.RequestAsync<EndingPacket>(new GetEndingPacket { GameId = game })).Tale.Players.Count);
    async Task<ulong> PlayAsync(TestClient player) {
      var game = (await player.RequestAsync<DailyReadyPacket>(new PlayDailyPacket())).GameId;
      await player.JoinGameAsync(game);
      await player.SendAsync(new ResignGamePacket { GameId = game });
      await player.ExpectAsync<GameOverPacket>(p => p.GameId == game);
      return game;
    }

    var hers = await PlayAsync(clara);
    (await clara.RequestAsync<MatchReplayPacket>(new GetMatchReplayPacket { GameId = hers })).Result.ShouldBe(GameActionResult.Ok, "She can look at her own");
    (await LookAsync(hers)).ShouldBe((GameActionResult.GameNotFound, 0), "It would be the same board, without clouds");
    await PlayAsync(dario);
    var after = await LookAsync(hers);
    after.Replay.ShouldBe(GameActionResult.Ok);
    after.Story.ShouldBeGreaterThan(1);

    // The day after there is nothing left to give away.
    time.Advance(TimeSpan.FromDays(1));
    var next = await PlayAsync(clara);
    (await LookAsync(next)).Replay.ShouldBe(GameActionResult.GameNotFound);
    time.Advance(TimeSpan.FromDays(1));
    (await LookAsync(next)).Replay.ShouldBe(GameActionResult.Ok);
  }

  /// <summary>The bots take a moment to notice that they are alone.</summary>
  private static async Task<DailyPacket> UntilPlayedAsync(TestClient player) {
    DailyPacket? board = null;
    await TestPolling.UntilAsync(async () => (board = await player.RequestAsync<DailyPacket>(new GetDailyPacket())).MyPlace > 0, TimeSpan.FromSeconds(20), "The match never ended");
    return board!;
  }
}
