namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The match of the day: one board for everybody, one try each.</summary>
public sealed partial class GameServer {
  /// <summary>What the matches of the day come from, together with the date. Every server has a box of its own.</summary>
  private int _box = Random.Shared.Next(1, int.MaxValue);

  private int Today => DateOnly.FromDateTime(Now.UtcDateTime).DayNumber;
  /// <summary>The tribes always come in the same order, or it would be another match.</summary>
  private DailyMatch MatchOf(int day) => DailyMatch.Of(day, _box, [.. _gameData.Tribes.Types.Order()]);
  /// <summary>The match of a day that somebody has begun; 0 if they haven't, or if it's over.</summary>
  private ulong DailyOf(uint account, int day) => _gameManager.FindByAccount(account).FirstOrDefault(match => match.Day == day).About?.GameId ?? 0;

  private void RegisterDailyHandlers() {
    _dispatcher.Register<GetDailyPacket>((c, _) => TellAboutToday(c));
    _dispatcher.Register<PlayDailyPacket>(ManagePlayDailyAsync);
  }

  private void TellAboutToday(NetworkConnection c) {
    var (account, today) = (AccountOf(c), Today);
    var match = MatchOf(today);
    var board = _store.Days.BoardOf(today, account);
    var yesterday = _store.Days.BoardOf(today - 1, account).Best.FirstOrDefault();
    SendTo(c.Id, new DailyPacket {
      Day = today, Name = match.Name, Tribe = (uint)match.Tribe, MapType = (uint)match.Map, WorldSize = match.WorldSize,
      Turns = match.Turns, Difficulty = match.Difficulty, Rivals = string.Join(", ", match.Rivals.Select(rival => rival.Name)),
      SecondsLeft = (uint)(TimeSpan.FromDays(1) - Now.UtcDateTime.TimeOfDay).TotalSeconds, GameId = DailyOf(account, today),
      MyPlace = board.MyPlace, MyScore = board.MyScore, MyGame = board.MyGame, HowMany = board.HowMany,
      Streak = _store.Days.StreakOf(account, today), Best = board.Best, YesterdayName = yesterday?.Name ?? "",
      YesterdayScore = yesterday?.Score ?? 0
    });
  }

  private async Task ManagePlayDailyAsync(NetworkConnection c, PlayDailyPacket _) {
    var (guest, today) = (_guests[c.Id], Today);
    if (DailyOf(guest.Account, today) is > 0 and var open) {
      SendTo(c.Id, new DailyReadyPacket { GameId = open });
      return;
    }
    if (_store.Days.BoardOf(today, guest.Account).MyPlace > 0) {
      SendTo(c.Id, new DailyReadyPacket());
      return;
    }
    var daily = MatchOf(today);
    var table = daily.SetFor(guest.Account, guest.Name, _lobbyManager.TakeId(), KitOf(guest.Account).Kit);
    var session = await GameManager.LayAsync(table, _gameData, daily.Seed, daily.Turns, today);
    _gameManager.Open(session, new Dictionary<uint, uint> { [guest.Account] = c.Id }, Now);
    SendTo(c.Id, new DailyReadyPacket { GameId = session.Id });
    _bots.Wake(session);
  }

  /// <summary>
  /// Who is late for a day can still finish it, but not forever. Many never come back, so somebody else puts their pieces away.
  /// </summary>
  private void FinishForgotten(ulong id) {
    if (Take(id) is not { Game.Over: false } match) return;
    match.Game.Finish();
    EndGame(match);
  }

  /// <summary>Nobody sees the match of the day before having played it, not even how somebody else has done.</summary>
  private bool IsSpoiler(ulong gameId, uint account) => _store.Days.Find(gameId, account) is { HasPlayed: false } of && of.Day >= Today;
}
