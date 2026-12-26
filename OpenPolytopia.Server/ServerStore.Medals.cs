namespace OpenPolytopia.Server;

using System.Globalization;
using Microsoft.Data.Sqlite;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Medals, and what the past says about two people.</summary>
public sealed partial class ServerStore {
  /// <summary>Everybody gets a medal only once, from the first match that they deserve it in.</summary>
  private void GiveMedals(SqliteTransaction tx, CompletedMatchRecord match, CompletedMatchPlayer player, bool won) {
    foreach (var medal in MedalJudge.Judge(match, player, won, CareerOf(tx, player.AccountId, match.Day)))
      Execute("INSERT OR IGNORE INTO medals (account_id, medal, game_id, earned_at) VALUES ($a, $m, $g, $t);", tx,
        ("$a", (long)player.AccountId), ("$m", (long)medal), ("$g", match.GameId.ToString(CultureInfo.InvariantCulture)), ("$t", match.FinishedAtUnixMs));
  }

  /// <summary>Only matches by the book: with pockets full of coins everybody would be a champion.</summary>
  private Career CareerOf(SqliteTransaction? tx, uint accountId, int? today) {
    using var cmd = Command("SELECT COUNT(*), COUNT(DISTINCT CASE WHEN won THEN tribe END) FROM match_history WHERE account_id = $a AND house = 0;", tx, ("$a", (long)accountId));
    using var reader = cmd.ExecuteReader();
    reader.Read();
    return new Career((uint)reader.GetInt64(0), (uint)reader.GetInt64(1), today is { } day ? StreakOf(tx, accountId, day) : 0);
  }

  /// <summary>Everything that somebody can put on their shelf.</summary>
  /// <param name="accountId">Whose shelf it is.</param>
  /// <param name="today">The day it is, for the matches in a row.</param>
  /// <param name="isLooking">Whether they are in front of it: whatever is new now is not new any more the next time.</param>
  public MedalsPacket GetMedals(uint accountId, int today, bool isLooking) => WithTransaction(tx => {
    var career = CareerOf(tx, accountId, today);
    var packet = new MedalsPacket { Matches = career.Matches, Streak = career.Streak, Medals = ReadMedals(tx, accountId) };
    using (var cmd = Command("SELECT tribe, COUNT(*) FROM match_history WHERE account_id = $a AND won = 1 AND house = 0 GROUP BY tribe ORDER BY tribe;", tx, ("$a", (long)accountId))) {
      using var reader = cmd.ExecuteReader();
      while (reader.Read()) packet.Tribes.Add(new TribeWins { Tribe = (uint)reader.GetInt64(0), Wins = (uint)reader.GetInt64(1) });
    }
    // The keys stay new until their box is open: they don't hang on the shelf.
    if (isLooking) Execute($"UPDATE medals SET seen = 1 WHERE account_id = $a AND seen = 0 AND medal NOT BETWEEN {(byte)Medal.ImperiusKey} AND {(byte)Medal.LuxidoorKey};", tx, ("$a", (long)accountId));
    return packet;
  });

  /// <summary>Somebody has opened the box of a tribe, if they had the key.</summary>
  public void OpenBox(uint accountId, TribeType tribe) =>
    WithLock(() => Execute("UPDATE medals SET seen = 1 WHERE account_id = $a AND medal = $m;", null, ("$a", (long)accountId), ("$m", (long)Editions.KeyOf(tribe))));

  /// <summary>What somebody says their set looks like, without the special editions that they have no key for.</summary>
  public Kit WithoutLocked(uint accountId, Kit kit) => kit.Special == 0 ? kit
    : kit with { Special = (ushort)(kit.Special & Editions.OpenedBy(WithLock(() => ReadMedals(null, accountId)).Select(entry => entry.Medal))) };

  /// <summary>The medals that a match has given to somebody.</summary>
  public List<MedalEntry> GetMedalsOf(ulong gameId, uint accountId) => WithLock(() => ReadMedals(null, accountId, gameId));

  private List<MedalEntry> ReadMedals(SqliteTransaction? tx, uint accountId, ulong? gameId = null) {
    using var cmd = Command($"""
      SELECT m.medal, m.game_id, COALESCE(h.name, ''), m.earned_at, m.seen
      FROM medals m LEFT JOIN match_history h ON h.account_id = m.account_id AND h.game_id = m.game_id
      WHERE m.account_id = $a {(gameId == null ? "" : "AND m.game_id = $g")} ORDER BY m.earned_at, m.medal;
      """, tx, [("$a", (long)accountId), .. gameId is { } id ? [("$g", id.ToString(CultureInfo.InvariantCulture))] : Array.Empty<(string, object)>()]);
    using var reader = cmd.ExecuteReader();
    List<MedalEntry> medals = [];
    while (reader.Read()) {
      medals.Add(new MedalEntry {
        Medal = (Medal)reader.GetByte(0), AccountId = accountId, GameId = ulong.Parse(reader.GetString(1), CultureInfo.InvariantCulture), Match = reader.GetString(2),
        EarnedAtUnixMs = reader.GetInt64(3), IsNew = reader.GetInt64(4) == 0
      });
    }
    return medals;
  }

  /// <summary>
  /// How the matches between somebody and some others have gone. The ones that both have won, side by side, or that both have
  /// lost to somebody else, say nothing about the two of them.
  /// </summary>
  public List<HeadToHead> GetHeadToHead(uint accountId, IEnumerable<uint> others) => WithLock(() => {
    List<HeadToHead> versus = [];
    foreach (var other in others.Where(id => id != accountId).Distinct()) {
      using var cmd = Command("""
        SELECT COALESCE(SUM(m.won > o.won), 0), COALESCE(SUM(o.won > m.won), 0)
        FROM match_history m JOIN match_history o ON o.account_id = $b AND o.game_id = m.game_id WHERE m.account_id = $a;
        """, null, ("$a", (long)accountId), ("$b", (long)other));
      using var reader = cmd.ExecuteReader();
      reader.Read();
      versus.Add(new HeadToHead { AccountId = other, Won = (uint)reader.GetInt64(0), Lost = (uint)reader.GetInt64(1) });
    }
    return versus;
  });

  /// <summary>The people who have played a match that is over.</summary>
  public List<uint> PeopleOf(ulong gameId) => WithLock(() => {
    using var cmd = Command("SELECT account_id FROM match_history WHERE game_id = $g ORDER BY account_id;", null, ("$g", gameId.ToString(CultureInfo.InvariantCulture)));
    using var reader = cmd.ExecuteReader();
    List<uint> people = [];
    while (reader.Read()) people.Add((uint)reader.GetInt64(0));
    return people;
  });
}
