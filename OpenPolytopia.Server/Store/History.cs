namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>What everybody has played, and how it went: a line for each person in each match that is over.</summary>
internal sealed class History(Database db) {
  private const int LONGEST_SUMMARY = 256;

  /// <summary>Whether a match is in here already. Nothing is written down twice.</summary>
  public bool Knows(ulong match) => db.Has("SELECT 1 FROM match_history WHERE game_id = $g LIMIT 1;", ("$g", Database.TextOf(match)));

  /// <param name="match">The match that is over.</param>
  /// <param name="person">Somebody who has played it.</param>
  /// <param name="eloChange">What it has done to their place in the rankings.</param>
  public void Add(CompletedMatchRecord match, CompletedMatchPlayer person, int eloChange) {
    var summary = string.Join(", ", match.Players.OrderByDescending(player => player.Score)
      .Select(player => $"{player.Name}: {player.Score}"));
    if (summary.Length > LONGEST_SUMMARY) summary = summary[..LONGEST_SUMMARY];
    db.Execute("""
      INSERT OR IGNORE INTO match_history (
        game_id, account_id, name, game_mode, map_type, world_size, house, turns, player_count, bracket, is_ranked, tribe, score, won,
        elo_delta, winner_player_id, winner_team_id, finished_at, has_replay, summary
      ) VALUES (
        $game, $account, $name, $mode, $map, $size, $house, $turns, $players, $bracket, $ranked, $tribe, $score, $won, $elo,
        $winner, $winners, $finished, $replay, $summary
      );
      """,
      ("$game", Database.TextOf(match.GameId)), ("$account", person.AccountId), ("$name", match.Name), ("$mode", match.GameMode),
      ("$map", match.MapType), ("$size", match.WorldSize), ("$house", (long)match.House), ("$turns", match.Turns),
      ("$players", match.Players.Count), ("$bracket", (long)match.Bracket), ("$ranked", match.IsRanked), ("$tribe", person.Tribe),
      ("$score", person.Score), ("$won", match.HasWon(person)), ("$elo", eloChange), ("$winner", match.WinnerPlayerId),
      ("$winners", match.WinnerTeamId), ("$finished", match.FinishedAtUnixMs), ("$replay", match.HasReplay), ("$summary", summary));
  }

  /// <summary>The last matches of somebody, the newest one first.</summary>
  public List<MatchHistoryEntry> LastOf(uint account, uint limit) => db.Query("""
    SELECT game_id, name, game_mode, map_type, world_size, turns, player_count, is_ranked, elo_delta, winner_player_id, winner_team_id,
      finished_at, has_replay, summary
    FROM match_history WHERE account_id = $a ORDER BY finished_at DESC LIMIT $limit;
    """, row => new MatchHistoryEntry {
    GameId = Database.MatchOf(row.GetString(0)), Name = row.GetString(1), GameMode = (uint)row.GetInt64(2), MapType = (uint)row.GetInt64(3),
    WorldSize = (uint)row.GetInt64(4), Turns = (uint)row.GetInt64(5), PlayerCount = (uint)row.GetInt64(6), IsRanked = row.GetBoolean(7),
    MyEloDelta = row.GetInt32(8), WinnerPlayerId = (uint)row.GetInt64(9), WinnerTeamId = row.GetByte(10),
    FinishedAtUnixMs = row.GetInt64(11), HasReplay = row.GetBoolean(12), Summary = row.GetString(13)
  }, ("$a", account), ("$limit", limit));

  /// <summary>The people who have played a match.</summary>
  public List<uint> PeopleOf(ulong match) => db.Query("SELECT account_id FROM match_history WHERE game_id = $g ORDER BY account_id;",
    row => (uint)row.GetInt64(0), ("$g", Database.TextOf(match)));

  /// <summary>
  /// How the matches between somebody and some others have gone. The ones that both have won, side by side, or that both have lost to
  /// somebody else, say nothing about the two of them.
  /// </summary>
  public List<HeadToHead> Between(uint account, IEnumerable<uint> others) => [
    .. others.Where(other => other != account).Distinct().SelectMany(other => db.Query("""
      SELECT COALESCE(SUM(m.won > o.won), 0), COALESCE(SUM(o.won > m.won), 0)
      FROM match_history m JOIN match_history o ON o.account_id = $b AND o.game_id = m.game_id WHERE m.account_id = $a;
      """, row => new HeadToHead { AccountId = other, Won = (uint)row.GetInt64(0), Lost = (uint)row.GetInt64(1) },
      ("$a", account), ("$b", other)))
  ];

  // Only matches by the book: with pockets full of coins everybody would be a champion.

  /// <summary>How many matches somebody has played, and with how many tribes they have won.</summary>
  public (uint Matches, uint Tribes) CountOf(uint account) => db.Query(
    "SELECT COUNT(*), COUNT(DISTINCT CASE WHEN won THEN tribe END) FROM match_history WHERE account_id = $a AND house = 0;",
    row => ((uint)row.GetInt64(0), (uint)row.GetInt64(1)), ("$a", account))[0];

  /// <summary>How often somebody has won with each of the tribes.</summary>
  public List<TribeWins> WinsOf(uint account) => db.Query(
    "SELECT tribe, COUNT(*) FROM match_history WHERE account_id = $a AND won = 1 AND house = 0 GROUP BY tribe ORDER BY tribe;",
    row => new TribeWins { Tribe = (uint)row.GetInt64(0), Wins = (uint)row.GetInt64(1) }, ("$a", account));
}
