namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>The board of a day: the best ones, and where the player is.</summary>
public sealed record DailyBoard(List<DailyEntry> Best, uint HowMany, uint MyPlace, int MyScore, ulong MyGame);

/// <summary>How the matches of the day went. Only the first try of everybody counts.</summary>
internal sealed class DailyResults(Database db) {
  /// <summary>How many are on the board, apart from whoever is looking.</summary>
  private const uint ON_THE_BOARD = 10;

  public void Add(CompletedMatchRecord match) {
    if (match.Day is not { } day || match.Players.FirstOrDefault(player => !player.IsBot) is not { } person) return;
    db.Execute("INSERT OR IGNORE INTO daily_results (day, account_id, game_id, score, won, finished_at) VALUES ($d, $a, $g, $s, $w, $f);",
      ("$d", day), ("$a", person.AccountId), ("$g", Database.TextOf(match.GameId)), ("$s", person.Score), ("$w", match.HasWon(person)),
      ("$f", match.FinishedAtUnixMs));
  }

  /// <summary>How a day went. With the same score, whoever got there first is ahead.</summary>
  public DailyBoard BoardOf(int day, uint account) {
    var places = db.Query("""
      SELECT r.account_id, a.display_name, r.score, r.won, r.game_id
      FROM daily_results r JOIN accounts a ON a.id = r.account_id WHERE r.day = $d ORDER BY r.score DESC, r.finished_at, r.account_id;
      """, row => (Game: row.GetString(4), Entry: new DailyEntry {
      AccountId = (uint)row.GetInt64(0), Name = row.GetString(1), Score = row.GetInt32(2), Won = row.GetBoolean(3)
    }), ("$d", day));
    var mine = places.FindIndex(place => place.Entry.AccountId == account);
    List<DailyEntry> best = [.. places.Take((int)ON_THE_BOARD).Select(place => place.Entry)];
    return mine < 0 ? new DailyBoard(best, (uint)places.Count, 0, 0, 0)
      : new DailyBoard(best, (uint)places.Count, (uint)mine + 1, places[mine].Entry.Score, Database.MatchOf(places[mine].Game));
  }

  /// <summary>
  /// The day that a match which is over was the one of, and whether somebody has already had their go at that day. Null for all the other
  /// matches.
  /// </summary>
  public (int Day, bool HasPlayed)? Find(ulong match, uint account) => db.Query<(int, bool)?>("""
    SELECT day, EXISTS (SELECT 1 FROM daily_results mine WHERE mine.day = r.day AND mine.account_id = $a)
    FROM daily_results r WHERE game_id = $g;
    """, row => (row.GetInt32(0), row.GetBoolean(1)), ("$a", account), ("$g", Database.TextOf(match))).FirstOrDefault();

  /// <summary>How many days in a row somebody has played. Today still has time: it only counts if it's done.</summary>
  public uint StreakOf(uint account, int today) {
    var days = db.Query("SELECT day FROM daily_results WHERE account_id = $a AND day <= $d ORDER BY day DESC;", row => row.GetInt32(0),
      ("$a", account), ("$d", today));
    var last = days.FirstOrDefault();
    return last < today - 1 ? 0 : (uint)days.TakeWhile((day, i) => day == last - i).Count();
  }
}
