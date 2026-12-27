namespace OpenPolytopia.Server;

/// <summary>Everything that is alive on the server, as it was saved: a row for each lobby and one for each match, by id.</summary>
public sealed record StoredState(string? Server, IReadOnlyDictionary<ulong, string> Lobbies, IReadOnlyDictionary<ulong, string> Games);

/// <summary>The rows of what is still going on. Nobody here knows what is written in them.</summary>
internal sealed class StateRows(Database db) {
  public StoredState Load() => db.Transaction(() =>
    new StoredState(db.Scalar("SELECT state FROM server_state WHERE id = 0;") as string, Load("lobbies"), Load("games")));

  /// <summary>Writes the rows that are different now. What has none any more goes away.</summary>
  public void Save(string? server, IReadOnlyDictionary<ulong, string?> lobbies, IReadOnlyDictionary<ulong, string?> games) {
    if (server != null) Save("server_state", 0, server);
    foreach (var (id, row) in lobbies) Save("lobbies", id, row);
    foreach (var (id, row) in games) Save("games", id, row);
  }

  private Dictionary<ulong, string> Load(string table) =>
    db.Query($"SELECT id, state FROM {table} ORDER BY id;", row => (Id: (ulong)row.GetInt64(0), State: row.GetString(1))).ToDictionary();

  private void Save(string table, ulong id, string? row) {
    if (row == null) db.Execute($"DELETE FROM {table} WHERE id = $id;", ("$id", id));
    else
      db.Execute($"INSERT INTO {table} (id, state) VALUES ($id, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state;", ("$id", id),
        ("$s", row));
  }
}
