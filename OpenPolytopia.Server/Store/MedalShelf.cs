namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The medals of everybody, and the keys that hang next to them.</summary>
internal sealed class MedalShelf(Database db, History history, DailyResults days) {
  /// <summary>Everybody gets a medal only once, from the first match that they deserve it in.</summary>
  public void Give(CompletedMatchRecord match, CompletedMatchPlayer person) {
    foreach (var medal in MedalJudge.Judge(match, person, match.HasWon(person), CareerOf(person.AccountId, match.Day))) {
      db.Execute("INSERT OR IGNORE INTO medals (account_id, medal, game_id, earned_at) VALUES ($a, $m, $g, $t);", ("$a", person.AccountId),
        ("$m", (long)medal), ("$g", Database.TextOf(match.GameId)), ("$t", match.FinishedAtUnixMs));
    }
  }

  private Career CareerOf(uint account, int? today) {
    var (matches, tribes) = history.CountOf(account);
    return new Career(matches, tribes, today is { } day ? days.StreakOf(account, day) : 0);
  }

  /// <summary>Everything that somebody can put on their shelf.</summary>
  /// <param name="account">Whose shelf it is.</param>
  /// <param name="today">The day it is, for the matches in a row.</param>
  /// <param name="isLooking">Whether they are in front of it: whatever is new now is not new any more the next time.</param>
  public MedalsPacket Show(uint account, int today, bool isLooking) => db.Transaction(() => {
    var career = CareerOf(account, today);
    var shelf = new MedalsPacket {
      Matches = career.Matches, Streak = career.Streak, Tribes = history.WinsOf(account), Medals = Read(account)
    };
    // The keys stay new until their box is open: they don't hang on the shelf.
    if (isLooking)
      db.Execute($"""
        UPDATE medals SET seen = 1
        WHERE account_id = $a AND seen = 0 AND medal NOT BETWEEN {(byte)Medal.ImperiusKey} AND {(byte)Medal.LuxidoorKey};
        """, ("$a", account));
    return shelf;
  });

  /// <summary>The medals that a match has given to somebody.</summary>
  public List<MedalEntry> From(ulong match, uint account) => Read(account).FindAll(medal => medal.GameId == match);

  /// <summary>Somebody has opened the box of a tribe, if they had the key.</summary>
  public void OpenBox(uint account, TribeType tribe) =>
    db.Execute("UPDATE medals SET seen = 1 WHERE account_id = $a AND medal = $m;", ("$a", account), ("$m", (long)Editions.KeyOf(tribe)));

  /// <summary>What somebody says their set looks like, without the special editions that they have no key for.</summary>
  public Kit WithoutLocked(uint account, Kit kit) => kit.Special == 0 ? kit
    : kit with { Special = (ushort)(kit.Special & Editions.OpenedBy(Read(account).Select(entry => entry.Medal))) };

  private List<MedalEntry> Read(uint account) => db.Query("""
    SELECT m.medal, m.game_id, COALESCE(h.name, ''), m.earned_at, m.seen
    FROM medals m LEFT JOIN match_history h ON h.account_id = m.account_id AND h.game_id = m.game_id
    WHERE m.account_id = $a ORDER BY m.earned_at, m.medal;
    """, row => new MedalEntry {
    Medal = (Medal)row.GetByte(0), AccountId = account, GameId = Database.MatchOf(row.GetString(1)), Match = row.GetString(2),
    EarnedAtUnixMs = row.GetInt64(3), IsNew = !row.GetBoolean(4)
  }, ("$a", account));
}
