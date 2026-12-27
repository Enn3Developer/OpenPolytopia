// cspell:words elo ffa
namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>Who plays against whom: nobody can compare a duel with a table full of people.</summary>
public enum Bracket : byte { Duel = 0, FreeForAll = 1, Teams = 2 }

internal static class Brackets {
  public static Bracket Of(bool hasTeams, int players) => hasTeams ? Bracket.Teams : players == 2 ? Bracket.Duel : Bracket.FreeForAll;
}

/// <summary>
/// How good somebody is, as a number. Whoever beats somebody better wins more, and whoever loses to somebody worse loses more. In the long
/// run everybody ends up where they belong.
/// </summary>
internal static class Elo {
  /// <summary>Nobody gets any lower than this.</summary>
  private const int LEAST = 100;
  /// <summary>The most that a match can change.</summary>
  private const double STAKES = 32.0;
  /// <summary>With so many points more somebody wins ten times as often as they lose.</summary>
  private const double TEN_TO_ONE = 400.0;

  /// <summary>Somebody in a match that is over.</summary>
  /// <param name="Rating">How good they were before it.</param>
  /// <param name="Team">0 for whoever plays alone.</param>
  /// <param name="HasWon">Whether they are the winner, or on their team.</param>
  /// <param name="Score">Who has done better among those who haven't won.</param>
  public readonly record struct Contestant(int Rating, byte Team, bool HasWon, int Score);

  /// <summary>
  /// What a match changes for everybody in it, in the same order. It's as if everybody had played against each of the others, for a share
  /// of what is at stake.
  /// </summary>
  public static List<int> Changes(IReadOnlyList<Contestant> people) => [.. people.Select((person, i) => {
    var rivals = people.Where((other, j) => j != i && (person.Team == 0 || other.Team != person.Team)).ToList();
    if (rivals.Count == 0) return 0;
    var change = STAKES * rivals.Average(rival => ResultOf(person, rival) - Expected(person.Rating, rival.Rating));
    return Math.Max(LEAST, person.Rating + (int)Math.Round(change, MidpointRounding.AwayFromZero)) - person.Rating;
  })];

  /// <summary>How often somebody should win against somebody else, from 0 to 1.</summary>
  private static double Expected(int mine, int theirs) => 1.0 / (1.0 + Math.Pow(10.0, (theirs - mine) / TEN_TO_ONE));

  private static double ResultOf(Contestant me, Contestant other) =>
    me.HasWon != other.HasWon ? (me.HasWon ? 1.0 : 0.0) : me.Score > other.Score ? 1.0 : me.Score < other.Score ? 0.0 : 0.5;
}

/// <summary>How good everybody is, and who is the best.</summary>
internal sealed class Rankings(Database db) {
  /// <summary>Where everybody begins. It's written in the database, too.</summary>
  private const int BEGINNER = 1000;

  /// <summary>The leaderboards that somebody has asked for, until they may have changed.</summary>
  private readonly Dictionary<(Bracket Bracket, uint Limit), List<LeaderboardEntry>> _known = [];
  private readonly Lock _lock = new();
  /// <summary>How often they have changed.</summary>
  private int _changes;

  private static string ColumnOf(Bracket bracket) => bracket switch {
    Bracket.FreeForAll => "elo_ffa",
    Bracket.Teams => "elo_team",
    _ => "elo_1v1"
  };

  /// <summary>Something has been written that is on the leaderboards.</summary>
  public void Forget() {
    lock (_lock) {
      _known.Clear();
      _changes++;
    }
  }

  /// <summary>
  /// The best players of a bracket. Only matches of that bracket count, and only the ones against other people: nobody climbs a leaderboard
  /// by beating bots. Nor do the ones with house rules.
  /// </summary>
  public List<LeaderboardEntry> BestOf(Bracket bracket, uint limit) {
    int changes;
    lock (_lock) {
      if (_known.TryGetValue((bracket, limit), out var known)) return known;
      changes = _changes;
    }
    var best = FindBest(bracket, limit);
    lock (_lock) {
      // Somebody may have won something while this one was being worked out.
      if (changes == _changes) _known[(bracket, limit)] = best;
    }
    return best;
  }

  /// <summary>
  /// Goes down the ranks until there are enough of them, and only counts the matches of those. Whoever counts all the matches that there have
  /// ever been needs more time for it with every one of them.
  /// </summary>
  private List<LeaderboardEntry> FindBest(Bracket bracket, uint limit) => db.Query($"""
    WITH played AS NOT MATERIALIZED (
      SELECT h.account_id, h.won, h.score, h.tribe FROM match_history h
      WHERE h.bracket = $bracket AND h.house = 0 AND EXISTS (
        SELECT 1 FROM match_history o WHERE o.game_id = h.game_id AND o.account_id <> h.account_id)
    ), best AS MATERIALIZED (
      SELECT s.account_id, s.{ColumnOf(bracket)} AS elo, (SELECT SUM(p.won) FROM played p WHERE p.account_id = s.account_id) AS wins
      FROM player_stats s WHERE EXISTS (SELECT 1 FROM played p WHERE p.account_id = s.account_id)
      ORDER BY s.{ColumnOf(bracket)} DESC, wins DESC, s.account_id ASC LIMIT $limit
    )
    SELECT b.account_id, a.display_name, b.elo, b.wins, (SELECT COUNT(*) FROM played p WHERE p.account_id = b.account_id) - b.wins,
      (SELECT MAX(p.score) FROM played p WHERE p.account_id = b.account_id),
      (SELECT p.tribe FROM played p WHERE p.account_id = b.account_id GROUP BY p.tribe ORDER BY COUNT(*) DESC, p.tribe ASC LIMIT 1)
    FROM best b JOIN accounts a ON a.id = b.account_id ORDER BY b.elo DESC, b.wins DESC, b.account_id ASC;
    """, row => new LeaderboardEntry {
    AccountId = (uint)row.GetInt64(0), Name = row.GetString(1), Elo = row.GetInt32(2), Wins = (uint)row.GetInt64(3),
    Losses = (uint)row.GetInt64(4), HighestScore = row.GetInt32(5), FavoriteTribe = (uint)row.GetInt64(6)
  }, ("$bracket", (long)bracket), ("$limit", limit));

  /// <summary>What there is to say about somebody, apart from the matches themselves.</summary>
  public MatchHistoryPacket StatsOf(uint account) => db.Query(
    "SELECT elo_1v1, elo_ffa, elo_team, wins, losses, highest_score FROM player_stats WHERE account_id = $a;",
    row => new MatchHistoryPacket {
      AccountId = account, Elo1v1 = row.GetInt32(0), EloFfa = row.GetInt32(1), EloTeam = row.GetInt32(2), Wins = (uint)row.GetInt64(3),
      Losses = (uint)row.GetInt64(4), HighestScore = row.GetInt32(5)
    }, ("$a", account)).FirstOrDefault()
      ?? new MatchHistoryPacket { AccountId = account, Elo1v1 = BEGINNER, EloFfa = BEGINNER, EloTeam = BEGINNER };

  /// <summary>Counts a match for the people who have played it, and returns how much better or worse each of them is now.</summary>
  public List<int> Count(CompletedMatchRecord match, IReadOnlyList<CompletedMatchPlayer> people) {
    var elo = ColumnOf(match.Bracket);
    foreach (var person in people) db.Execute("INSERT OR IGNORE INTO player_stats (account_id) VALUES ($a);", ("$a", person.AccountId));
    int RatingOf(CompletedMatchPlayer person) =>
      db.Query($"SELECT {elo} FROM player_stats WHERE account_id = $a;", row => row.GetInt32(0), ("$a", person.AccountId))[0];
    var changes = match.IsRanked
      ? Elo.Changes([.. people.Select(person => new Elo.Contestant(RatingOf(person), person.TeamId, match.HasWon(person), person.Score))])
      : [.. people.Select(_ => 0)];
    foreach (var (person, change) in people.Zip(changes)) {
      db.Execute($"""
        UPDATE player_stats SET {elo} = {elo} + $change, wins = wins + $won, losses = losses + 1 - $won,
          highest_score = CASE WHEN $house = 0 THEN MAX(highest_score, $score) ELSE highest_score END
        WHERE account_id = $a;
        """, ("$change", change), ("$won", match.HasWon(person)), ("$house", (long)match.House), ("$score", person.Score),
        ("$a", person.AccountId));
    }
    return changes;
  }
}
