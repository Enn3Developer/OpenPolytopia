// cspell:words AUTOINCREMENT
namespace OpenPolytopia.Server;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPolytopia.Common;

/// <summary>
/// Turns the database of an older server into the one that this version knows, one step after the other. What a step does never changes any
/// more: somewhere there is a server that still has to take it.
/// </summary>
internal static class Migrations {
  /// <summary>How many steps there are.</summary>
  public const int VERSION = 9;

  private static readonly Action<Database>[] _steps = [
    CreateAccounts, CreateArchive, CreateHistory, SortHistoryIntoBrackets, GiveEverythingARow, CreateDailyResults, CreateMedals,
    AddKitsAndHouseRules, FoldMatches
  ];

  public static void Run(Database db) => db.Transaction(() => {
    var version = Convert.ToInt32(db.Scalar("PRAGMA user_version;"), CultureInfo.InvariantCulture);
    if (version > VERSION)
      throw new InvalidOperationException($"The database is from a newer server: it has version {version}, this one knows {VERSION}");
    foreach (var step in _steps[version..]) step(db);
    if (version < VERSION) db.Execute($"PRAGMA user_version = {VERSION};");
  });

  private static void CreateAccounts(Database db) => db.Execute("""
    CREATE TABLE accounts (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      username TEXT NOT NULL UNIQUE,
      display_name TEXT NOT NULL,
      salt BLOB NOT NULL,
      hash BLOB NOT NULL,
      iterations INTEGER NOT NULL
    ) STRICT;
    CREATE TABLE sessions (
      token_hash BLOB PRIMARY KEY,
      account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      created_at INTEGER NOT NULL,
      expires_at INTEGER NOT NULL
    ) STRICT;
    CREATE INDEX sessions_account_id ON sessions(account_id);
    CREATE TABLE server_state (id INTEGER PRIMARY KEY CHECK (id = 0), state TEXT NOT NULL) STRICT;
    """);

  private static void CreateArchive(Database db) => db.Execute("""
    CREATE TABLE IF NOT EXISTS completed_games (id TEXT PRIMARY KEY, state TEXT NOT NULL) STRICT;
    CREATE TABLE IF NOT EXISTS completed_game_members (
      game_id TEXT NOT NULL REFERENCES completed_games(id),
      account_id INTEGER NOT NULL,
      PRIMARY KEY(account_id, game_id)
    ) STRICT;
    """);

  /// <summary>Nobody uses favorite_tribe and player_tribe_plays any more: the history knows all about it.</summary>
  private static void CreateHistory(Database db) => db.Execute("""
    CREATE TABLE IF NOT EXISTS player_stats (
      account_id INTEGER PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
      elo_1v1 INTEGER NOT NULL DEFAULT 1000,
      elo_ffa INTEGER NOT NULL DEFAULT 1000,
      elo_team INTEGER NOT NULL DEFAULT 1000,
      wins INTEGER NOT NULL DEFAULT 0,
      losses INTEGER NOT NULL DEFAULT 0,
      highest_score INTEGER NOT NULL DEFAULT 0,
      favorite_tribe INTEGER NOT NULL DEFAULT 0
    ) STRICT;
    CREATE TABLE IF NOT EXISTS player_tribe_plays (
      account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      tribe INTEGER NOT NULL,
      games INTEGER NOT NULL,
      PRIMARY KEY(account_id, tribe)
    ) STRICT;
    CREATE TABLE IF NOT EXISTS match_history (
      game_id TEXT NOT NULL,
      account_id INTEGER NOT NULL,
      game_mode INTEGER NOT NULL,
      map_type INTEGER NOT NULL,
      world_size INTEGER NOT NULL,
      is_ranked INTEGER NOT NULL,
      player_count INTEGER NOT NULL,
      turns INTEGER NOT NULL,
      winner_player_id INTEGER NOT NULL,
      winner_team_id INTEGER NOT NULL,
      elo_delta INTEGER NOT NULL,
      finished_at INTEGER NOT NULL,
      has_replay INTEGER NOT NULL,
      summary TEXT NOT NULL,
      PRIMARY KEY(account_id, game_id)
    ) STRICT;
    CREATE INDEX IF NOT EXISTS match_history_account_finished ON match_history(account_id, finished_at DESC);
    CREATE TABLE IF NOT EXISTS match_replays (
      game_id TEXT PRIMARY KEY,
      grid_size INTEGER NOT NULL,
      static_terrain BLOB NOT NULL,
      players_json TEXT NOT NULL,
      compressed_frames BLOB NOT NULL
    ) STRICT;
    """);

  /// <summary>Older histories don't say who won in which bracket: the archived matches do.</summary>
  private static void SortHistoryIntoBrackets(Database db) {
    AddColumn(db, "match_history", "bracket INTEGER NOT NULL DEFAULT 1");
    AddColumn(db, "match_history", "won INTEGER NOT NULL DEFAULT 0");
    AddColumn(db, "match_history", "score INTEGER NOT NULL DEFAULT 0");
    AddColumn(db, "match_history", "tribe INTEGER NOT NULL DEFAULT 0");
    db.Execute("""
      CREATE INDEX IF NOT EXISTS match_history_bracket ON match_history(bracket, account_id);
      CREATE INDEX IF NOT EXISTS match_history_game ON match_history(game_id);
      """);
    var matches = db.Query("""
      SELECT h.game_id, MAX(h.player_count), MAX(h.winner_team_id), g.state
      FROM match_history h LEFT JOIN completed_games g ON g.id = h.game_id GROUP BY h.game_id;
      """, row => (row.GetString(0), row.GetInt32(1), row.GetInt64(2) > 0, row.IsDBNull(3) ? null : row.GetString(3)));
    foreach (var (id, count, hasTeams, state) in matches) {
      var archived = state == null ? null : Row.Read<ArchivedMatch>(state);
      var players = archived?.Game?.Players ?? [];
      var bracket = Brackets.Of(hasTeams || players.Any(player => player.TeamId > 0), players.Count > 0 ? players.Count : count);
      db.Execute("UPDATE match_history SET bracket = $b WHERE game_id = $g;", ("$b", (long)bracket), ("$g", id));
      if (archived is not { Game: { } match, Accounts: { } accounts }) continue;
      var winners = players.FirstOrDefault(player => player.Id == match.Winner)?.TeamId ?? 0;
      foreach (var player in players) {
        if (!accounts.TryGetValue(player.Id, out var account)) continue;
        var hasWon = player.Id == match.Winner || (winners > 0 && player.TeamId == winners);
        db.Execute("UPDATE match_history SET won = $w, score = $s, tribe = $t WHERE game_id = $g AND account_id = $a;",
          ("$w", hasWon), ("$s", player.Score), ("$t", (long)player.Tribe), ("$g", id), ("$a", account));
      }
    }
  }

  /// <summary>The little of an archived match that its history needs.</summary>
  private sealed record ArchivedMatch(ArchivedState? Game, Dictionary<int, uint>? Accounts);
  private sealed record ArchivedState(int Winner, List<ArchivedPlayer>? Players);
  private sealed record ArchivedPlayer(int Id, TribeType Tribe, byte TeamId, int Score);

  /// <summary>Lobbies and matches used to be all in one row, written again from top to bottom at every move.</summary>
  private static void GiveEverythingARow(Database db) {
    AddColumn(db, "match_history", "name TEXT NOT NULL DEFAULT ''");
    db.Execute("""
      CREATE TABLE lobbies (id INTEGER PRIMARY KEY, state TEXT NOT NULL) STRICT;
      CREATE TABLE games (id INTEGER PRIMARY KEY, state TEXT NOT NULL) STRICT;
      INSERT INTO lobbies (id, state) SELECT value ->> 'Id', value FROM server_state, json_each(state, '$.Lobbies');
      INSERT INTO games (id, state) SELECT value ->> 'Id', value FROM server_state, json_each(state, '$.Games');
      UPDATE server_state SET state = json_remove(state, '$.Lobbies', '$.Games');
      """);
  }

  private static void CreateDailyResults(Database db) => db.Execute("""
    CREATE TABLE daily_results (
      day INTEGER NOT NULL,
      account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      game_id TEXT NOT NULL,
      score INTEGER NOT NULL,
      won INTEGER NOT NULL,
      finished_at INTEGER NOT NULL,
      PRIMARY KEY(account_id, day)
    ) STRICT;
    CREATE INDEX daily_results_score ON daily_results(day, score DESC, finished_at);
    """);

  private static void CreateMedals(Database db) => db.Execute("""
    CREATE TABLE medals (
      account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
      medal INTEGER NOT NULL,
      game_id TEXT NOT NULL,
      earned_at INTEGER NOT NULL,
      seen INTEGER NOT NULL DEFAULT 0,
      PRIMARY KEY(account_id, medal)
    ) STRICT;
    """);

  private static void AddKitsAndHouseRules(Database db) {
    AddColumn(db, "accounts", "kit TEXT NOT NULL DEFAULT ''");
    AddColumn(db, "accounts", "kit_changed_at INTEGER NOT NULL DEFAULT 0");
    AddColumn(db, "match_history", "house INTEGER NOT NULL DEFAULT 0");
  }

  private static void AddColumn(Database db, string table, string definition) {
    var name = definition[..definition.IndexOf(' ')];
    if (!db.Has("SELECT 1 FROM pragma_table_info($t) WHERE name = $n;", ("$t", table), ("$n", name)))
      db.Execute($"ALTER TABLE {table} ADD COLUMN {definition};");
  }

  /// <summary>
  /// Matches used to be written out in full, and everything that had ever happened in them once more after every order. Now they are folded,
  /// and the recordings have their own pages. Whoever looks for the best players finds them in order.
  /// </summary>
  private static void FoldMatches(Database db) {
    db.Execute("""
      ALTER TABLE games RENAME TO unfolded_games;
      CREATE TABLE games (id INTEGER PRIMARY KEY, state BLOB NOT NULL) STRICT;
      CREATE TABLE recordings (
        game_id INTEGER NOT NULL,
        page INTEGER NOT NULL,
        is_bound INTEGER NOT NULL,
        bytes BLOB NOT NULL,
        PRIMARY KEY(game_id, page)
      ) STRICT, WITHOUT ROWID;
      CREATE TABLE finished_games (id TEXT PRIMARY KEY, state BLOB NOT NULL) STRICT;
      CREATE TABLE finished_game_members (
        game_id TEXT NOT NULL REFERENCES finished_games(id),
        account_id INTEGER NOT NULL,
        PRIMARY KEY(account_id, game_id)
      ) STRICT;
      """);
    foreach (var id in db.Query("SELECT id FROM unfolded_games;", row => row.GetInt64(0))) {
      var row = (string)db.Scalar("SELECT state FROM unfolded_games WHERE id = $id;", ("$id", id))!;
      byte[]? recording = null;
      try {
        var match = JsonNode.Parse(row)!.AsObject();
        if (match["Recording"] is { } written) recording = Convert.FromBase64String(written.GetValue<string>());
        match.Remove("Recording");
        row = match.ToJsonString();
      }
      // It goes along as it is. Whoever starts the server hears about it, and all the others can play.
      catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException) {
        Console.Error.WriteLine($"Nobody can read match {id}, and it stays as it is: {e.Message}");
      }
      if (recording != null)
        db.Execute("INSERT INTO recordings (game_id, page, is_bound, bytes) VALUES ($id, 0, 1, $bytes);", ("$id", id), ("$bytes", recording));
      db.Execute("INSERT INTO games (id, state) VALUES ($id, $s);", ("$id", id), ("$s", StateRows.Fold(row)));
    }
    foreach (var id in db.Query("SELECT id FROM completed_games;", row => row.GetString(0))) {
      var state = (string)db.Scalar("SELECT state FROM completed_games WHERE id = $id;", ("$id", id))!;
      db.Execute("INSERT INTO finished_games (id, state) VALUES ($id, $s);", ("$id", id), ("$s", StateRows.Fold(state)));
    }
    db.Execute("""
      INSERT INTO finished_game_members (game_id, account_id) SELECT game_id, account_id FROM completed_game_members;
      DROP TABLE completed_game_members;
      DROP TABLE completed_games;
      DROP TABLE unfolded_games;
      CREATE INDEX player_stats_1v1 ON player_stats(elo_1v1 DESC);
      CREATE INDEX player_stats_ffa ON player_stats(elo_ffa DESC);
      CREATE INDEX player_stats_team ON player_stats(elo_team DESC);
      """);
  }
}
