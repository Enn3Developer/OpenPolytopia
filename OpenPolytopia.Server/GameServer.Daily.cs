namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The match of the day: one board for everybody, one try each.</summary>
public partial class GameServer {
  /// <summary>What the matches of the day come from, together with the date. Every server has a box of its own.</summary>
  private int _box = Random.Shared.Next(1, int.MaxValue);
  private int Today => DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime).DayNumber;
  private DailyMatch MatchOf(int day) => DailyMatch.Of(day, _box, [.. PlayableTribes().Select(tribe => (TribeType)tribe)]);
  private GameSession? DailySession(uint accountId, int day) => _gameManager.FindByAccount(accountId).FirstOrDefault(s => s.Day == day && !s.Game.Over);

  private void RegisterDailyHandlers() {
    _dispatcher.Register<GetDailyPacket>((c, _) => TellAboutToday(c));
    _dispatcher.Register<PlayDailyPacket>(ManagePlayDailyAsync);
  }

  private void TellAboutToday(NetworkConnection c) {
    var (account, today, now) = (AccountId(c), Today, _timeProvider.GetUtcNow());
    var match = MatchOf(today);
    var board = _store.GetDailyBoard(today, account);
    var yesterday = _store.GetDailyBoard(today - 1, account).Best.FirstOrDefault();
    SendTo(c.Id, new DailyPacket {
      Day = today, Name = match.Name, Tribe = (uint)match.Tribe, MapType = (uint)match.Map, WorldSize = match.WorldSize, Turns = match.Turns, Difficulty = match.Difficulty,
      Rivals = string.Join(", ", match.Rivals.Select(rival => rival.Name)), SecondsLeft = (uint)(TimeSpan.FromDays(1) - now.UtcDateTime.TimeOfDay).TotalSeconds,
      GameId = DailySession(account, today)?.Id ?? 0, MyPlace = board.MyPlace, MyScore = board.MyScore, MyGame = board.MyGame, HowMany = board.HowMany, Streak = _store.GetDailyStreak(account, today), Best = board.Best,
      YesterdayName = yesterday?.Name ?? "", YesterdayScore = yesterday?.Score ?? 0
    });
  }

  private async Task ManagePlayDailyAsync(NetworkConnection c, PlayDailyPacket _) {
    var (account, today) = (AccountId(c), Today);
    if (DailySession(account, today) is { } open) {
      SendTo(c.Id, new DailyReadyPacket { GameId = open.Id });
      return;
    }
    if (_store.GetDailyBoard(today, account).MyPlace > 0) {
      SendTo(c.Id, new DailyReadyPacket());
      return;
    }
    // Who is late for a day can still finish it, but not forever. Many never come back, so somebody else puts their pieces away.
    foreach (var old in _gameManager.Rows.Take(s => s.Day < today - 1 && !s.Game.Over)) {
      old.Game.Finish();
      EndGame(old);
    }
    var match = MatchOf(today);
    var table = match.SetFor(account, _playerNames.GetValueOrDefault(c.Id, ""), _lobbyManager.TakeId(), KitOf(account).Kit);
    var session = await _gameManager.CreateGameAsync(table, _gameData, match.Seed, new Dictionary<uint, uint> { [account] = c.Id }, _timeProvider.GetUtcNow(), match.Turns, today);
    SendTo(c.Id, new DailyReadyPacket { GameId = session.Id });
    ScheduleBotTurnIfNeeded(session);
  }

  /// <summary>Nobody sees the match of the day before having played it, not even how somebody else has done.</summary>
  private bool IsSpoiler(ulong gameId, uint account) => _store.FindDay(gameId, account) is { HasPlayed: false } of && of.Day >= Today;
}
