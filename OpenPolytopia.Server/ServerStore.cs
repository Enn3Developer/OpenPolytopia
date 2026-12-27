// cspell:words AUTOINCREMENT elo ffa
namespace OpenPolytopia.Server;

using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

public sealed record Account {
  public required uint Id { get; init; }
  public required string Username { get; init; }
  public required string DisplayName { get; init; }
}
public sealed record AuthResult(Account Account, string Token);
public sealed record ArchivedGame(ulong Id, string State, IReadOnlyCollection<uint> Accounts);
public sealed record CompletedMatchPlayer(int PlayerId, uint AccountId, string Name, uint Tribe, byte TeamId,
  int Score, bool IsBot) {
  public byte Paint { get; init; }
  public Kit Kit { get; init; }
}
public sealed record CompletedMatchRecord(ulong GameId, uint GameMode, uint MapType, uint WorldSize,
  bool FogEnabled, uint Turns, int WinnerPlayerId, byte WinnerTeamId, long FinishedAtUnixMs,
  uint GridSize, byte[] StaticTerrain, byte[] CompressedFrames, IReadOnlyList<CompletedMatchPlayer> Players) {
  public string Name { get; init; } = "";
  /// <summary>The day it was the match of, if it was one of those.</summary>
  public int? Day { get; init; }
  public MatchTale Tale { get; init; } = new();
  /// <summary>What the people who played it have done, by player.</summary>
  public IReadOnlyDictionary<int, Feats> Feats { get; init; } = new Dictionary<int, Feats>();
  /// <summary>What the table had agreed on: rankings and medals are for matches by the book.</summary>
  public HouseRules House { get; init; }
}

/// <summary>The board of a day: the best ones, and where the player is.</summary>
public sealed record DailyBoard(List<DailyEntry> Best, uint HowMany, uint MyPlace, int MyScore, ulong MyGame);

/// <summary>Everything that is alive on the server, as it was saved: a row for each lobby and one for each match, by id.</summary>
public sealed record StoredState(string? Server, IReadOnlyDictionary<ulong, string> Lobbies, IReadOnlyDictionary<ulong, string> Games);

/// <summary>What an action leaves behind. A lobby or a match without a state has nothing more to say, and its row goes away.</summary>
public sealed record StateChanges {
  /// <summary>What belongs to nobody in particular; null when it's still the same.</summary>
  public string? Server { get; init; }
  public Dictionary<ulong, string?> Lobbies { get; init; } = [];
  public Dictionary<ulong, string?> Games { get; init; } = [];
  /// <summary>New display names, by account.</summary>
  public Dictionary<uint, string> Renames { get; init; } = [];
  /// <summary>Pieces that somebody has just painted, by account.</summary>
  public Dictionary<uint, (Kit Kit, long ChangedAt)> Kits { get; init; } = [];
  public List<ArchivedGame> CompletedGames { get; init; } = [];
  public List<CompletedMatchRecord> CompletedMatches { get; init; } = [];
  public bool IsEmpty => Server == null && Lobbies.Count == 0 && Games.Count == 0 && Renames.Count == 0 && Kits.Count == 0 &&
                         CompletedGames.Count == 0 && CompletedMatches.Count == 0;
}

/// <summary>Thread-safe SQLite store for accounts, sessions, server snapshots, and completed games.</summary>
public sealed partial class ServerStore : IDisposable {
  public const int SCHEMA_VERSION = 8;
  private static readonly JsonSerializerOptions _jsonOptions = new() { IncludeFields = true };
  /// <summary>
  /// How often a new password is stirred, so that nobody can try out many of them. Every account remembers its own number. Tests have
  /// better things to do.
  /// </summary>
  internal int PasswordRounds { get; set; } = 600_000;
  private const int SALT_SIZE = 16;
  private const int HASH_SIZE = 32;
  private const int TOKEN_SIZE = 32;
  public static TimeSpan SessionLifetime { get; } = TimeSpan.FromDays(30);
  private static readonly byte[] _dummySalt = new byte[SALT_SIZE];

  private readonly SqliteConnection _connection;
  private readonly TimeProvider _timeProvider;
  private readonly Lock _lock = new();
  /// <summary>The leaderboards that somebody has asked for, until another match is over or somebody gets another name.</summary>
  private readonly Dictionary<(byte Bracket, uint Limit), List<LeaderboardEntry>> _leaderboards = [];
  private bool _disposed;

  /// <summary>As many as fit into one go to the disk.</summary>
  private const int MOST_TOGETHER = 32;
  private readonly Channel<(StateChanges Changes, TaskCompletionSource Written)> _toWrite =
    Channel.CreateUnbounded<(StateChanges, TaskCompletionSource)>(new UnboundedChannelOptions { SingleReader = true });
  private readonly Task _writing;

  public ServerStore(string databasePath, TimeProvider? timeProvider = null) {
    ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
    _timeProvider = timeProvider ?? TimeProvider.System;
    _connection = new SqliteConnection(new SqliteConnectionStringBuilder {
      DataSource = databasePath, Mode = SqliteOpenMode.ReadWriteCreate, ForeignKeys = true, Pooling = false
    }.ToString());
    _connection.Open();
    try {
      Execute("PRAGMA journal_mode = WAL;");
      // Every transaction waits for the disk: what somebody has been told is still true after a power cut.
      Execute("PRAGMA synchronous = FULL;");
      Execute("PRAGMA foreign_keys = ON;");
      Migrate();
      Execute("DELETE FROM sessions WHERE expires_at <= $now;", null, ("$now", _timeProvider.GetUtcNow().ToUnixTimeMilliseconds()));
    }
    catch {
      _connection.Dispose();
      throw;
    }
    _writing = Task.Run(WriteTogetherAsync);
  }

  public AuthResult Register(string username, string password) {
    var normalized = NormalizeUsername(username);
    ValidatePassword(password);
    var (salt, rounds) = (RandomNumberGenerator.GetBytes(SALT_SIZE), PasswordRounds);
    var hash = DeriveKey(password, salt, rounds);
    return WithTransaction(tx => {
      if (FindAccountByUsername(tx, normalized) is not null)
        throw new ArgumentException($"an account named '{normalized}' already exists", nameof(username));
      var id = (uint)(long)Scalar(
        "INSERT INTO accounts (username, display_name, salt, hash, iterations) VALUES ($u, $d, $s, $h, $i) RETURNING id;",
        tx, ("$u", normalized), ("$d", username), ("$s", salt), ("$h", hash), ("$i", rounds))!;
      var account = new Account { Id = id, Username = normalized, DisplayName = username };
      return new AuthResult(account, CreateSession(tx, account.Id));
    });
  }

  public AuthResult? Login(string username, string password) {
    ArgumentNullException.ThrowIfNull(username);
    ArgumentNullException.ThrowIfNull(password);
    if (!AccountRules.IsUsername(username) || !AccountRules.IsPassword(password)) {
      DeriveKey(password.Length == 0 ? "\0" : password, _dummySalt, PasswordRounds);
      return null;
    }
    var normalized = username.ToLowerInvariant();
    var record = WithTransaction(tx => FindAccountByUsername(tx, normalized));
    var hash = DeriveKey(password, record?.Salt ?? _dummySalt, record?.Iterations ?? PasswordRounds);
    if (record is null || !CryptographicOperations.FixedTimeEquals(hash, record.Hash)) return null;
    return WithTransaction(tx => {
      var current = FindAccountByUsername(tx, normalized);
      if (current == null || !CryptographicOperations.FixedTimeEquals(current.Hash, record.Hash)) return null;
      return new AuthResult(current.Account, CreateSession(tx, current.Account.Id));
    });
  }

  /// <summary>
  /// Somebody who comes in person where all the accounts have the same password: they are who they say, even if nobody has seen
  /// them before. Null if that can't be a name, or if somebody else has it with another password.
  /// </summary>
  public Account? Meet(string username, string password) {
    if (!AccountRules.IsUsername(username)) return null;
    var known = WithTransaction(tx => FindAccountByUsername(tx, username.ToLowerInvariant()));
    return known == null ? Register(username, password).Account
      : CryptographicOperations.FixedTimeEquals(DeriveKey(password, known.Salt, known.Iterations), known.Hash) ? known.Account : null;
  }

  public Account? Resume(string token) {
    if (!TryHashToken(token, out var tokenHash)) return null;
    return WithTransaction(tx => {
      using var cmd = Command(
        "SELECT sessions.expires_at, accounts.id, accounts.username, accounts.display_name FROM sessions JOIN accounts ON accounts.id = sessions.account_id WHERE sessions.token_hash = $h;",
        tx, ("$h", tokenHash));
      Account? account;
      using (var reader = cmd.ExecuteReader()) {
        if (!reader.Read()) return null;
        account = reader.GetInt64(0) <= _timeProvider.GetUtcNow().ToUnixTimeMilliseconds() ? null
          : new Account { Id = (uint)reader.GetInt64(1), Username = reader.GetString(2), DisplayName = reader.GetString(3) };
      }
      if (account is null) DeleteSession(tx, tokenHash);
      return account;
    });
  }

  /// <summary>What the pieces of an account look like, and since when; 0 if nobody has ever painted them.</summary>
  public (Kit Kit, long ChangedAt) GetKit(uint accountId) => WithLock<(Kit, long)>(() => {
    using var cmd = Command("SELECT kit, kit_changed_at FROM accounts WHERE id = $id;", null, ("$id", (long)accountId));
    using var reader = cmd.ExecuteReader();
    return reader.Read() ? (ReadKit(reader.GetString(0)), reader.GetInt64(1)) : default;
  });

  public bool Logout(string token) =>
    TryHashToken(token, out var tokenHash) && WithTransaction(tx => DeleteSession(tx, tokenHash) > 0);
  public StoredState LoadState() => WithLock(() => new StoredState(
    Scalar("SELECT state FROM server_state WHERE id = 0;") as string, LoadRows("lobbies"), LoadRows("games")));

  private Dictionary<ulong, string> LoadRows(string table) {
    using var cmd = Command($"SELECT id, state FROM {table} ORDER BY id;");
    using var reader = cmd.ExecuteReader();
    Dictionary<ulong, string> rows = [];
    while (reader.Read()) rows.Add((ulong)reader.GetInt64(0), reader.GetString(1));
    return rows;
  }

  private void SaveRows(SqliteTransaction tx, string table, Dictionary<ulong, string?> rows) {
    foreach (var (id, state) in rows) {
      if (state == null) Execute($"DELETE FROM {table} WHERE id = $id;", tx, ("$id", (long)id));
      else
        Execute($"INSERT INTO {table} (id, state) VALUES ($id, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state;",
          tx, ("$id", (long)id), ("$s", state));
    }
  }

  /// <summary>Writes everything that an action has changed, or nothing at all if any of it can't be written.</summary>
  public void SaveState(StateChanges changes) {
    ArgumentNullException.ThrowIfNull(changes);
    WithTransaction(tx => {
      Write(tx, changes);
      return 0;
    });
  }

  /// <summary>
  /// The same, and it's done when it's on the disk. Going there is what takes the time: whoever comes while somebody else is on the way goes with
  /// the next one, and all of them arrive together.
  /// </summary>
  public Task SaveStateAsync(StateChanges changes) {
    ArgumentNullException.ThrowIfNull(changes);
    var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    return _toWrite.Writer.TryWrite((changes, written)) ? written.Task : Task.FromException(new ObjectDisposedException(nameof(ServerStore)));
  }

  private async Task WriteTogetherAsync() {
    List<(StateChanges Changes, TaskCompletionSource Written)> together = [];
    while (await _toWrite.Reader.WaitToReadAsync()) {
      together.Clear();
      while (together.Count < MOST_TOGETHER && _toWrite.Reader.TryRead(out var next)) together.Add(next);
      if (together.Count > 1 && TryWrite(together)) continue;
      // Alone, whoever can't be written doesn't keep the others from it.
      foreach (var one in together) {
        try { SaveState(one.Changes); }
        catch (Exception e) {
          one.Written.SetException(e);
          continue;
        }
        one.Written.SetResult();
      }
    }
  }

  private bool TryWrite(List<(StateChanges Changes, TaskCompletionSource Written)> together) {
    try {
      WithTransaction(tx => {
        foreach (var one in together) Write(tx, one.Changes);
        return 0;
      });
    }
    catch (Exception) { return false; }
    foreach (var one in together) one.Written.SetResult();
    return true;
  }

  private void Write(SqliteTransaction tx, StateChanges changes) {
    if (changes.Server != null)
      Execute("INSERT INTO server_state (id, state) VALUES (0, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state;",
        tx, ("$s", changes.Server));
    SaveRows(tx, "lobbies", changes.Lobbies);
    SaveRows(tx, "games", changes.Games);
    foreach (var (accountId, name) in changes.Renames) {
      if (name.Length is < 1 or > 32 || name.Any(char.IsControl)) throw new ArgumentException("Invalid display name");
      if (Execute("UPDATE accounts SET display_name = $n WHERE id = $id", tx, ("$n", name), ("$id", accountId)) != 1)
        throw new ArgumentException("Unknown account");
    }
    foreach (var (accountId, painted) in changes.Kits)
      Execute("UPDATE accounts SET kit = $k, kit_changed_at = $t WHERE id = $id", tx, ("$k", JsonSerializer.Serialize(painted.Kit, _jsonOptions)), ("$t", painted.ChangedAt), ("$id", accountId));
    foreach (var game in changes.CompletedGames) {
      var id = game.Id.ToString(CultureInfo.InvariantCulture);
      Execute("INSERT INTO completed_games (id, state) VALUES ($id, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state",
        tx, ("$id", id), ("$s", game.State));
      foreach (var account in game.Accounts)
        Execute("INSERT OR IGNORE INTO completed_game_members (game_id, account_id) VALUES ($id, $a)", tx, ("$id", id), ("$a", account));
    }
    foreach (var match in changes.CompletedMatches) RecordCompletedMatch(tx, match);
    if (changes.CompletedMatches.Count > 0 || changes.Renames.Count > 0) _leaderboards.Clear();
  }

  /// <summary>
  /// The best players of a bracket. Only matches of that bracket count, and only the ones against other people: nobody
  /// climbs a leaderboard by beating bots. Nor do the ones with house rules.
  /// </summary>
  public List<LeaderboardEntry> GetLeaderboard(byte bracket, uint limit = 25) => WithLock(() => {
    var clamped = Math.Clamp(limit == 0 ? 25u : limit, 1u, 100u);
    // It takes a while to work out, and meanwhile nobody can save anything.
    if (_leaderboards.TryGetValue((bracket, clamped), out var known)) return known;
    var eloColumn = BracketColumn(bracket);
    using var cmd = Command($"""
      WITH played AS (
        SELECT h.account_id, h.won, h.score, h.tribe FROM match_history h
        WHERE h.bracket = $bracket AND h.house = 0 AND EXISTS (
          SELECT 1 FROM match_history o WHERE o.game_id = h.game_id AND o.account_id <> h.account_id)
      )
      SELECT p.account_id, a.display_name, s.{eloColumn}, SUM(p.won), COUNT(*) - SUM(p.won), MAX(p.score),
        (SELECT f.tribe FROM played f WHERE f.account_id = p.account_id
         GROUP BY f.tribe ORDER BY COUNT(*) DESC, f.tribe ASC LIMIT 1)
      FROM played p
      JOIN player_stats s ON s.account_id = p.account_id
      JOIN accounts a ON a.id = p.account_id
      GROUP BY p.account_id
      ORDER BY s.{eloColumn} DESC, SUM(p.won) DESC, p.account_id ASC
      LIMIT $limit;
      """, null, ("$bracket", (long)Math.Min(bracket, TEAM_BRACKET)), ("$limit", (long)clamped));
    using var reader = cmd.ExecuteReader();
    List<LeaderboardEntry> entries = [];
    while (reader.Read()) {
      entries.Add(new LeaderboardEntry {
        AccountId = (uint)reader.GetInt64(0),
        Name = reader.GetString(1),
        Elo = reader.GetInt32(2),
        Wins = (uint)reader.GetInt64(3),
        Losses = (uint)reader.GetInt64(4),
        HighestScore = reader.GetInt32(5),
        FavoriteTribe = (uint)reader.GetInt64(6)
      });
    }
    return _leaderboards[(bracket, clamped)] = entries;
  });

  /// <summary>How a day went: the first try of everybody. With the same score, whoever got there first is ahead.</summary>
  public DailyBoard GetDailyBoard(int day, uint accountId, uint limit = 10) => WithLock(() => {
    using var cmd = Command("""
      SELECT r.account_id, a.display_name, r.score, r.won, ROW_NUMBER() OVER (ORDER BY r.score DESC, r.finished_at, r.account_id), COUNT(*) OVER (), r.game_id
      FROM daily_results r JOIN accounts a ON a.id = r.account_id WHERE r.day = $d ORDER BY 5;
      """, null, ("$d", day));
    using var reader = cmd.ExecuteReader();
    var (best, howMany, myPlace, myScore, myGame) = (new List<DailyEntry>(), 0u, 0u, 0, 0ul);
    while (reader.Read()) {
      var (account, place) = ((uint)reader.GetInt64(0), (uint)reader.GetInt64(4));
      howMany = (uint)reader.GetInt64(5);
      if (account == accountId) (myPlace, myScore, myGame) = (place, reader.GetInt32(2), ulong.Parse(reader.GetString(6), CultureInfo.InvariantCulture));
      if (place <= limit) best.Add(new DailyEntry { AccountId = account, Name = reader.GetString(1), Score = reader.GetInt32(2), Won = reader.GetInt64(3) != 0 });
    }
    return new DailyBoard(best, howMany, myPlace, myScore, myGame);
  });

  /// <summary>
  /// The day that a match which is over was the one of, and whether somebody has already had their go at that day. Null for
  /// all the other matches.
  /// </summary>
  public (int Day, bool HasPlayed)? FindDay(ulong gameId, uint accountId) => WithLock<(int, bool)?>(() => {
    using var cmd = Command("SELECT day, EXISTS (SELECT 1 FROM daily_results mine WHERE mine.day = r.day AND mine.account_id = $a) FROM daily_results r WHERE game_id = $g;",
      null, ("$a", (long)accountId), ("$g", gameId.ToString(CultureInfo.InvariantCulture)));
    using var reader = cmd.ExecuteReader();
    return reader.Read() ? (reader.GetInt32(0), reader.GetInt64(1) != 0) : null;
  });

  /// <summary>How many days in a row somebody has played. Today still has time: it only counts if it's done.</summary>
  public uint GetDailyStreak(uint accountId, int today) => WithLock(() => StreakOf(null, accountId, today));

  private uint StreakOf(SqliteTransaction? tx, uint accountId, int today) {
    using var cmd = Command("SELECT day FROM daily_results WHERE account_id = $a AND day <= $d ORDER BY day DESC;", tx, ("$a", (long)accountId), ("$d", today));
    using var reader = cmd.ExecuteReader();
    var (streak, expected) = (0u, today);
    while (reader.Read()) {
      var day = reader.GetInt32(0);
      if (streak == 0 && day == today - 1) expected = day;
      if (day != expected) break;
      streak++;
      expected--;
    }
    return streak;
  }

  public MatchHistoryPacket GetMatchHistory(uint accountId, uint limit = 20) => WithLock(() => {
    var clamped = Math.Clamp(limit == 0 ? 20u : limit, 1u, 100u);
    var packet = new MatchHistoryPacket {
      AccountId = accountId,
      Elo1v1 = 1000,
      EloFfa = 1000,
      EloTeam = 1000
    };
    using (var statsCmd = Command(
             "SELECT elo_1v1, elo_ffa, elo_team, wins, losses, highest_score FROM player_stats WHERE account_id = $a;",
             null, ("$a", (long)accountId))) {
      using var reader = statsCmd.ExecuteReader();
      if (reader.Read()) {
        packet.Elo1v1 = reader.GetInt32(0);
        packet.EloFfa = reader.GetInt32(1);
        packet.EloTeam = reader.GetInt32(2);
        packet.Wins = (uint)reader.GetInt64(3);
        packet.Losses = (uint)reader.GetInt64(4);
        packet.HighestScore = reader.GetInt32(5);
      }
    }
    using (var histCmd = Command("""
      SELECT game_id, game_mode, map_type, world_size, is_ranked, player_count, turns,
             winner_player_id, winner_team_id, elo_delta, finished_at, has_replay, summary, name
      FROM match_history
      WHERE account_id = $a
      ORDER BY finished_at DESC
      LIMIT $limit;
      """, null, ("$a", (long)accountId), ("$limit", (long)clamped))) {
      using var reader = histCmd.ExecuteReader();
      while (reader.Read()) {
        packet.Matches.Add(new MatchHistoryEntry {
          GameId = ulong.Parse(reader.GetString(0), CultureInfo.InvariantCulture),
          GameMode = (uint)reader.GetInt64(1),
          MapType = (uint)reader.GetInt64(2),
          WorldSize = (uint)reader.GetInt64(3),
          IsRanked = reader.GetInt64(4) != 0,
          PlayerCount = (uint)reader.GetInt64(5),
          Turns = (uint)reader.GetInt64(6),
          WinnerPlayerId = (uint)reader.GetInt64(7),
          WinnerTeamId = (byte)reader.GetInt64(8),
          MyEloDelta = reader.GetInt32(9),
          FinishedAtUnixMs = reader.GetInt64(10),
          HasReplay = reader.GetInt64(11) != 0,
          Summary = reader.GetString(12),
          Name = reader.GetString(13)
        });
      }
    }
    return packet;
  });

  public MatchReplayPacket? LoadMatchReplay(ulong gameId) => WithLock(() => {
    using var cmd = Command(
      "SELECT grid_size, static_terrain, players_json, compressed_frames FROM match_replays WHERE game_id = $id;",
      null, ("$id", gameId.ToString(CultureInfo.InvariantCulture)));
    using var reader = cmd.ExecuteReader();
    if (!reader.Read()) return null;
    var players = JsonSerializer.Deserialize<List<ReplayPlayerMeta>>(reader.GetString(2), _jsonOptions) ?? [];
    return new MatchReplayPacket {
      Result = GameActionResult.Ok,
      GameId = gameId,
      GridSize = (uint)reader.GetInt64(0),
      StaticTerrain = (byte[])reader.GetValue(1),
      Players = players,
      CompressedFrames = (byte[])reader.GetValue(3)
    };
  });

  public string? LoadCompletedGame(ulong gameId, uint accountId) => WithLock(() =>
    Scalar("SELECT state FROM completed_games JOIN completed_game_members ON id = game_id WHERE id = $id AND account_id = $a",
      null, ("$id", gameId.ToString(CultureInfo.InvariantCulture)), ("$a", accountId)) as string);

  public IReadOnlyList<ulong> CompletedGameIds(uint accountId) => WithLock(() => {
    using var cmd = Command("SELECT game_id FROM completed_game_members WHERE account_id = $a", null, ("$a", accountId));
    using var reader = cmd.ExecuteReader();
    List<ulong> ids = [];
    while (reader.Read()) ids.Add(ulong.Parse(reader.GetString(0), CultureInfo.InvariantCulture));
    return ids;
  });

  public void Dispose() {
    _toWrite.Writer.TryComplete();
    _writing.Wait();
    lock (_lock) {
      if (_disposed) return;
      _disposed = true;
      _connection.Dispose();
    }
  }

  private void Migrate() {
    using var tx = _connection.BeginTransaction();
    var current = Convert.ToInt64(Scalar("PRAGMA user_version;", tx));
    if (current > SCHEMA_VERSION)
      throw new InvalidOperationException($"database schema version {current} is newer than the supported version {SCHEMA_VERSION}");
    if (current == SCHEMA_VERSION) return;
    if (current == 0)
      Execute("""
        CREATE TABLE accounts (id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT NOT NULL UNIQUE, display_name TEXT NOT NULL, salt BLOB NOT NULL, hash BLOB NOT NULL, iterations INTEGER NOT NULL) STRICT;
        CREATE TABLE sessions (token_hash BLOB PRIMARY KEY, account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE, created_at INTEGER NOT NULL, expires_at INTEGER NOT NULL) STRICT;
        CREATE INDEX sessions_account_id ON sessions(account_id);
        CREATE TABLE server_state (id INTEGER PRIMARY KEY CHECK (id = 0), state TEXT NOT NULL) STRICT;
        PRAGMA user_version = 1;
        """, tx);
    if (current < 2)
      Execute("""
        CREATE TABLE IF NOT EXISTS completed_games (id TEXT PRIMARY KEY, state TEXT NOT NULL) STRICT;
        CREATE TABLE IF NOT EXISTS completed_game_members (game_id TEXT NOT NULL REFERENCES completed_games(id), account_id INTEGER NOT NULL, PRIMARY KEY(account_id, game_id)) STRICT;
        PRAGMA user_version = 2;
        """, tx);
    if (current < 3)
      Execute("""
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
        PRAGMA user_version = 3;
        """, tx);
    if (current < 4) {
      AddColumn(tx, "match_history", "bracket INTEGER NOT NULL DEFAULT 1");
      AddColumn(tx, "match_history", "won INTEGER NOT NULL DEFAULT 0");
      AddColumn(tx, "match_history", "score INTEGER NOT NULL DEFAULT 0");
      AddColumn(tx, "match_history", "tribe INTEGER NOT NULL DEFAULT 0");
      Execute("""
        CREATE INDEX IF NOT EXISTS match_history_bracket ON match_history(bracket, account_id);
        CREATE INDEX IF NOT EXISTS match_history_game ON match_history(game_id);
        PRAGMA user_version = 4;
        """, tx);
      SortHistoryIntoBrackets(tx);
    }
    if (current < 5) {
      AddColumn(tx, "match_history", "name TEXT NOT NULL DEFAULT ''");
      // Lobbies and matches used to be all in one row, written again from top to bottom at every move.
      Execute("""
        CREATE TABLE lobbies (id INTEGER PRIMARY KEY, state TEXT NOT NULL) STRICT;
        CREATE TABLE games (id INTEGER PRIMARY KEY, state TEXT NOT NULL) STRICT;
        INSERT INTO lobbies (id, state) SELECT value ->> 'Id', value FROM server_state, json_each(state, '$.Lobbies');
        INSERT INTO games (id, state) SELECT value ->> 'Id', value FROM server_state, json_each(state, '$.Games');
        UPDATE server_state SET state = json_remove(state, '$.Lobbies', '$.Games');
        PRAGMA user_version = 5;
        """, tx);
    }
    if (current < 6)
      Execute("""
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
        PRAGMA user_version = 6;
        """, tx);
    if (current < 7)
      Execute("""
        CREATE TABLE medals (
          account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
          medal INTEGER NOT NULL,
          game_id TEXT NOT NULL,
          earned_at INTEGER NOT NULL,
          seen INTEGER NOT NULL DEFAULT 0,
          PRIMARY KEY(account_id, medal)
        ) STRICT;
        PRAGMA user_version = 7;
        """, tx);
    if (current < 8) {
      AddColumn(tx, "accounts", "kit TEXT NOT NULL DEFAULT ''");
      AddColumn(tx, "accounts", "kit_changed_at INTEGER NOT NULL DEFAULT 0");
      AddColumn(tx, "match_history", "house INTEGER NOT NULL DEFAULT 0");
      Execute("PRAGMA user_version = 8;", tx);
    }
    tx.Commit();
  }

  private void AddColumn(SqliteTransaction tx, string table, string definition) {
    var name = definition[..definition.IndexOf(' ')];
    if (Scalar("SELECT 1 FROM pragma_table_info($t) WHERE name = $n;", tx, ("$t", table), ("$n", name)) == null)
      Execute($"ALTER TABLE {table} ADD COLUMN {definition};", tx);
  }

  /// <summary>Older histories don't say who won in which bracket: the archived matches do.</summary>
  private void SortHistoryIntoBrackets(SqliteTransaction tx) {
    List<(string GameId, uint PlayerCount, uint WinnerTeamId, string? State)> games = [];
    using (var cmd = Command("""
             SELECT h.game_id, MAX(h.player_count), MAX(h.winner_team_id), g.state
             FROM match_history h LEFT JOIN completed_games g ON g.id = h.game_id GROUP BY h.game_id;
             """, tx)) {
      using var reader = cmd.ExecuteReader();
      while (reader.Read())
        games.Add((reader.GetString(0), (uint)reader.GetInt64(1), (uint)reader.GetInt64(2),
          reader.IsDBNull(3) ? null : reader.GetString(3)));
    }

    foreach (var game in games) {
      var archived = game.State == null ? null : JsonSerializer.Deserialize<ArchivedMatch>(game.State, _jsonOptions);
      var players = archived?.Game?.Players ?? [];
      var bracket = BracketOf(players.Any(p => p.TeamId > 0) || game.WinnerTeamId > 0,
        players.Count > 0 ? players.Count : (int)game.PlayerCount);
      Execute("UPDATE match_history SET bracket = $b WHERE game_id = $g;", tx, ("$b", (long)bracket), ("$g", game.GameId));
      if (archived?.Game is not { } match || archived.Accounts == null) continue;
      var winnerTeam = players.FirstOrDefault(p => p.Id == match.Winner)?.TeamId ?? 0;
      foreach (var player in players) {
        if (!archived.Accounts.TryGetValue(player.Id, out var accountId)) continue;
        var won = player.Id == match.Winner || (winnerTeam > 0 && player.TeamId == winnerTeam);
        Execute("UPDATE match_history SET won = $w, score = $s, tribe = $t WHERE game_id = $g AND account_id = $a;", tx,
          ("$w", won ? 1 : 0), ("$s", player.Score), ("$t", (long)player.Tribe), ("$g", game.GameId),
          ("$a", (long)accountId));
      }
    }
  }

  /// <summary>The little of an archived match that its history needs.</summary>
  private sealed record ArchivedMatch(ArchivedState? Game, Dictionary<int, uint>? Accounts);
  private sealed record ArchivedState(int Winner, List<ArchivedPlayer>? Players);
  private sealed record ArchivedPlayer(int Id, Common.TribeType Tribe, byte TeamId, int Score);

  private const byte DUEL_BRACKET = 0;
  private const byte FREE_FOR_ALL_BRACKET = 1;
  private const byte TEAM_BRACKET = 2;

  private static byte BracketOf(bool hasTeams, int players) =>
    hasTeams ? TEAM_BRACKET : players == 2 ? DUEL_BRACKET : FREE_FOR_ALL_BRACKET;

  private void RecordCompletedMatch(SqliteTransaction tx, CompletedMatchRecord match) {
    var gameIdText = match.GameId.ToString(CultureInfo.InvariantCulture);
    var hasReplay = match.StaticTerrain.Length > 0 && match.CompressedFrames.Length > 0;
    if (hasReplay) {
      var playersMeta = match.Players
        .Select(p => new ReplayPlayerMeta { PlayerId = (uint)p.PlayerId, Name = p.Name, Tribe = p.Tribe, TeamId = p.TeamId, Paint = p.Paint, Kit = p.Kit })
        .ToList();
      var playersJson = JsonSerializer.Serialize(playersMeta, _jsonOptions);
      Execute("""
        INSERT OR IGNORE INTO match_replays (game_id, grid_size, static_terrain, players_json, compressed_frames)
        VALUES ($id, $size, $terrain, $players, $frames);
        """, tx, ("$id", gameIdText), ("$size", (long)match.GridSize), ("$terrain", match.StaticTerrain),
        ("$players", playersJson), ("$frames", match.CompressedFrames));
    }

    if (Scalar("SELECT 1 FROM match_history WHERE game_id = $id LIMIT 1;", tx, ("$id", gameIdText)) != null)
      return;

    if (match.Day is { } day && match.Players.FirstOrDefault(p => !p.IsBot) is { } person)
      Execute("INSERT OR IGNORE INTO daily_results (day, account_id, game_id, score, won, finished_at) VALUES ($d, $a, $g, $s, $w, $f);", tx, ("$d", day),
        ("$a", (long)person.AccountId), ("$g", gameIdText), ("$s", person.Score), ("$w", person.PlayerId == match.WinnerPlayerId ? 1 : 0), ("$f", match.FinishedAtUnixMs));

    var bracket = BracketOf(match.Players.Any(p => p.TeamId > 0), match.Players.Count);
    var eloColumn = BracketColumn(bracket);
    var botsCount = match.Players.Count(p => p.IsBot || LobbyManager.IsBotAccountId(p.AccountId));
    var isRanked = botsCount == 0 && match.FogEnabled && match.Turns >= 4 && match.House == HouseRules.None;

    List<CompletedMatchPlayer> humans = [];
    foreach (var p in match.Players) {
      if (p.IsBot || LobbyManager.IsBotAccountId(p.AccountId)) continue;
      if (Scalar("SELECT 1 FROM accounts WHERE id = $id;", tx, ("$id", (long)p.AccountId)) == null) continue;
      humans.Add(p);
    }
    if (humans.Count == 0) return;

    Dictionary<int, int> currentElo = new(humans.Count);
    Dictionary<int, bool> won = new(humans.Count);
    foreach (var p in humans) {
      Execute("INSERT OR IGNORE INTO player_stats (account_id) VALUES ($id);", tx, ("$id", (long)p.AccountId));
      currentElo[p.PlayerId] = Convert.ToInt32(
        Scalar($"SELECT {eloColumn} FROM player_stats WHERE account_id = $id;", tx, ("$id", (long)p.AccountId)));
      won[p.PlayerId] = p.PlayerId == match.WinnerPlayerId ||
                        (match.WinnerTeamId > 0 && p.TeamId == match.WinnerTeamId);
    }

    Dictionary<int, int> eloDeltas = new(humans.Count);
    foreach (var p in humans) {
      var delta = 0;
      if (isRanked) {
        var opponents = humans.Where(q =>
          q.PlayerId != p.PlayerId && !(bracket == TEAM_BRACKET && p.TeamId > 0 && p.TeamId == q.TeamId)).ToList();
        if (opponents.Count > 0) {
          var totalDelta = 0.0;
          var eloP = currentElo[p.PlayerId];
          var wonP = won[p.PlayerId];
          foreach (var q in opponents) {
            var eloQ = currentElo[q.PlayerId];
            var wonQ = won[q.PlayerId];
            var expected = 1.0 / (1.0 + Math.Pow(10.0, (eloQ - eloP) / 400.0));
            var actual = wonP && !wonQ ? 1.0 : !wonP && wonQ ? 0.0
              : p.Score > q.Score ? 1.0 : p.Score < q.Score ? 0.0 : 0.5;
            totalDelta += (32.0 / opponents.Count) * (actual - expected);
          }
          var rounded = (int)Math.Round(totalDelta, MidpointRounding.AwayFromZero);
          var newElo = Math.Max(100, eloP + rounded);
          delta = newElo - eloP;
        }
      }
      eloDeltas[p.PlayerId] = delta;
    }

    var summary = string.Join(", ", match.Players
      .OrderByDescending(p => p.Score)
      .Select(p => $"{p.Name}: {p.Score}"));
    if (summary.Length > 256) summary = summary[..256];

    foreach (var p in humans) {
      var delta = eloDeltas[p.PlayerId];
      var newElo = currentElo[p.PlayerId] + delta;
      var isWin = won[p.PlayerId];
      Execute("""
        INSERT INTO player_tribe_plays (account_id, tribe, games) VALUES ($a, $t, 1)
        ON CONFLICT(account_id, tribe) DO UPDATE SET games = games + 1;
        """, tx, ("$a", (long)p.AccountId), ("$t", (long)p.Tribe));
      var favoriteTribe = Convert.ToInt64(Scalar(
        "SELECT tribe FROM player_tribe_plays WHERE account_id = $a ORDER BY games DESC, tribe ASC LIMIT 1;",
        tx, ("$a", (long)p.AccountId)));
      Execute($"""
        UPDATE player_stats SET
          {eloColumn} = $elo,
          wins = wins + $win,
          losses = losses + $loss,
          highest_score = CASE WHEN $house = 0 THEN MAX(highest_score, $score) ELSE highest_score END,
          favorite_tribe = $favorite
        WHERE account_id = $a;
        """, tx,
        ("$elo", isRanked ? newElo : currentElo[p.PlayerId]),
        ("$win", isWin ? 1 : 0),
        ("$loss", isWin ? 0 : 1),
        ("$score", p.Score),
        ("$favorite", favoriteTribe),
        ("$house", (long)match.House),
        ("$a", (long)p.AccountId));
      Execute("""
        INSERT OR IGNORE INTO match_history (
          game_id, account_id, game_mode, map_type, world_size, is_ranked, player_count,
          turns, winner_player_id, winner_team_id, elo_delta, finished_at, has_replay, summary, bracket, won, score, tribe, name, house
        ) VALUES ($gameId, $a, $mode, $map, $size, $ranked, $players, $turns, $winnerPlayer, $winnerTeam, $delta, $finished, $replay, $summary,
          $bracket, $win, $score, $tribe, $name, $house);
        """, tx,
        ("$gameId", gameIdText),
        ("$a", (long)p.AccountId),
        ("$mode", (long)match.GameMode),
        ("$map", (long)match.MapType),
        ("$size", (long)match.WorldSize),
        ("$ranked", isRanked ? 1 : 0),
        ("$players", match.Players.Count),
        ("$turns", (long)match.Turns),
        ("$winnerPlayer", match.WinnerPlayerId),
        ("$winnerTeam", match.WinnerTeamId),
        ("$delta", delta),
        ("$finished", match.FinishedAtUnixMs),
        ("$replay", hasReplay ? 1 : 0),
        ("$summary", summary),
        ("$bracket", (long)bracket),
        ("$win", isWin ? 1 : 0),
        ("$score", p.Score),
        ("$tribe", (long)p.Tribe),
        ("$name", match.Name),
        ("$house", (long)match.House));
      GiveMedals(tx, match, p, isWin);
    }
  }

  private static string BracketColumn(byte bracket) => bracket switch {
    1 => "elo_ffa",
    2 => "elo_team",
    _ => "elo_1v1"
  };

  private T WithLock<T>(Func<T> action) {
    lock (_lock) {
      ObjectDisposedException.ThrowIf(_disposed, this);
      return action();
    }
  }
  private T WithTransaction<T>(Func<SqliteTransaction, T> action) => WithLock(() => {
    using var tx = _connection.BeginTransaction();
    var result = action(tx);
    tx.Commit();
    return result;
  });
  private SqliteCommand Command(string sql, SqliteTransaction? tx = null, params (string Name, object Value)[] args) {
    var cmd = _connection.CreateCommand();
    cmd.Transaction = tx;
    cmd.CommandText = sql;
    foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
    return cmd;
  }
  private int Execute(string sql, SqliteTransaction? tx = null, params (string Name, object Value)[] args) {
    using var cmd = Command(sql, tx, args);
    return cmd.ExecuteNonQuery();
  }
  private object? Scalar(string sql, SqliteTransaction? tx = null, params (string Name, object Value)[] args) {
    using var cmd = Command(sql, tx, args);
    return cmd.ExecuteScalar();
  }

  private sealed record AccountRecord(Account Account, byte[] Salt, byte[] Hash, int Iterations);

  private AccountRecord? FindAccountByUsername(SqliteTransaction tx, string normalized) {
    using var cmd = Command("SELECT id, username, display_name, salt, hash, iterations FROM accounts WHERE username = $u;",
      tx, ("$u", normalized));
    using var reader = cmd.ExecuteReader();
    if (!reader.Read()) return null;
    var account = new Account { Id = (uint)reader.GetInt64(0), Username = reader.GetString(1), DisplayName = reader.GetString(2) };
    return new AccountRecord(account, (byte[])reader.GetValue(3), (byte[])reader.GetValue(4), reader.GetInt32(5));
  }

  private static Kit ReadKit(string json) => json.Length == 0 ? default : JsonSerializer.Deserialize<Kit>(json, _jsonOptions);

  private string CreateSession(SqliteTransaction tx, uint accountId) {
    var token = RandomNumberGenerator.GetBytes(TOKEN_SIZE);
    var now = _timeProvider.GetUtcNow();
    Execute("INSERT INTO sessions (token_hash, account_id, created_at, expires_at) VALUES ($h, $a, $c, $e);", tx,
      ("$h", SHA256.HashData(token)), ("$a", (long)accountId),
      ("$c", now.ToUnixTimeMilliseconds()), ("$e", now.Add(SessionLifetime).ToUnixTimeMilliseconds()));
    return Convert.ToBase64String(token);
  }

  private int DeleteSession(SqliteTransaction tx, byte[] tokenHash) =>
    Execute("DELETE FROM sessions WHERE token_hash = $h;", tx, ("$h", tokenHash));
  private static string NormalizeUsername(string username) {
    ArgumentNullException.ThrowIfNull(username);
    return AccountRules.IsUsername(username) ? username.ToLowerInvariant()
      : throw new ArgumentException($"a username must be {AccountRules.MIN_USERNAME_LENGTH} to {AccountRules.MAX_USERNAME_LENGTH} ASCII letters, digits or underscores", nameof(username));
  }
  private static void ValidatePassword(string password) {
    ArgumentNullException.ThrowIfNull(password);
    if (!AccountRules.IsPassword(password))
      throw new ArgumentException($"a password must be {AccountRules.MIN_PASSWORD_LENGTH} to {AccountRules.MAX_PASSWORD_LENGTH} characters long", nameof(password));
  }
  private static byte[] DeriveKey(string password, byte[] salt, int rounds) =>
    Rfc2898DeriveBytes.Pbkdf2(password, salt, rounds, HashAlgorithmName.SHA256, HASH_SIZE);
  private static bool TryHashToken(string? token, out byte[] tokenHash) {
    tokenHash = [];
    if (token is null) return false;
    Span<byte> raw = stackalloc byte[TOKEN_SIZE];
    if (!Convert.TryFromBase64String(token, raw, out var written) || written != TOKEN_SIZE) return false;
    tokenHash = SHA256.HashData(raw);
    return true;
  }
}
