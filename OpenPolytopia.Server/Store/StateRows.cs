namespace OpenPolytopia.Server;

using System.Text;
using OpenPolytopia.Common.Gameplay;

/// <summary>Everything that is alive on the server, as it was saved: a row for each lobby and one for each match, by id.</summary>
public sealed record StoredState(string? Server, IReadOnlyDictionary<ulong, string> Lobbies, IReadOnlyDictionary<ulong, string> Games);

/// <summary>
/// The rows of what is still going on. Nobody here knows what is written in them. A match changes with every order that somebody gives, so
/// its row is folded as small as it gets, see <see cref="Press"/>; and its recording, which only ever gets longer, has a place of its own
/// where a page is added each time.
/// </summary>
internal sealed class StateRows(Database db) {
  public StoredState Load() => db.Transaction(() =>
    new StoredState(LoadServer(), LoadLobbies(), LoadMatchIds().ToDictionary(id => id, id => LoadMatch(id)!)));

  public string? LoadServer() => db.Scalar("SELECT state FROM server_state WHERE id = 0;") as string;
  public Dictionary<ulong, string> LoadLobbies() =>
    db.Query("SELECT id, state FROM lobbies ORDER BY id;", row => ((ulong)row.GetInt64(0), row.GetString(1))).ToDictionary();

  public List<ulong> LoadMatchIds() => db.Query("SELECT id FROM games ORDER BY id;", row => (ulong)row.GetInt64(0));
  public string? LoadMatch(ulong id) =>
    db.Scalar("SELECT state FROM games WHERE id = $id;", ("$id", id)) is byte[] folded ? Unfold(folded) : null;
  public List<ReplayPage> LoadRecording(ulong id) => db.Query(
    "SELECT page, bytes, is_bound FROM recordings WHERE game_id = $id ORDER BY page;",
    row => new ReplayPage(row.GetInt32(0), row.GetFieldValue<byte[]>(1), row.GetBoolean(2)), ("$id", id));

  /// <summary>Writes the rows that are different now. What has none any more goes away.</summary>
  public void Save(StateChanges changes) {
    if (changes.Server != null) Save("server_state", 0, changes.Server);
    foreach (var (id, row) in changes.Lobbies) Save("lobbies", id, row);
    foreach (var (id, row) in changes.Games) Save("games", id, row == null ? null : Fold(row));
    foreach (var (id, pages) in changes.Pages) {
      foreach (var page in pages) Save(id, page);
    }
    foreach (var (id, _) in changes.Games.Where(match => match.Value == null))
      db.Execute("DELETE FROM recordings WHERE game_id = $id;", ("$id", id));
  }

  private void Save(ulong match, ReplayPage page) {
    // Whatever is there already is loose pages that have been bound, or a recording that nobody could read any more.
    db.Execute("DELETE FROM recordings WHERE game_id = $id AND page >= $page;", ("$id", match), ("$page", page.Number));
    db.Execute("INSERT INTO recordings (game_id, page, is_bound, bytes) VALUES ($id, $page, $bound, $bytes);", ("$id", match),
      ("$page", page.Number), ("$bound", page.IsBound ? 1 : 0), ("$bytes", page.Bytes));
  }

  private void Save(string table, ulong id, object? row) {
    if (row == null) db.Execute($"DELETE FROM {table} WHERE id = $id;", ("$id", id));
    else
      db.Execute($"INSERT INTO {table} (id, state) VALUES ($id, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state;", ("$id", id),
        ("$s", row));
  }

  public static byte[] Fold(string row) => Press.Fold(Encoding.UTF8.GetBytes(row));
  public static string Unfold(byte[] folded) => Encoding.UTF8.GetString(Press.Unfold(folded));
}
