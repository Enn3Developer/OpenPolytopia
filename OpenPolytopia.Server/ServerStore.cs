// cspell:words AUTOINCREMENT elo ffa
namespace OpenPolytopia.Server;

using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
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
  int Score, bool IsBot);
public sealed record CompletedMatchRecord(ulong GameId, uint GameMode, uint MapType, uint WorldSize,
  bool FogEnabled, uint Turns, int WinnerPlayerId, byte WinnerTeamId, long FinishedAtUnixMs,
  uint GridSize, byte[] StaticTerrain, byte[] CompressedFrames, IReadOnlyList<CompletedMatchPlayer> Players);

/// <summary>Thread-safe SQLite store for accounts, sessions, server snapshots, and completed games.</summary>
public sealed partial class ServerStore : IDisposable {
  public const int SCHEMA_VERSION = 3;
  private static readonly JsonSerializerOptions _jsonOptions = new() { IncludeFields = true };
  public const int MIN_USERNAME_LENGTH = 3;
  public const int MAX_USERNAME_LENGTH = 32;
  public const int MIN_PASSWORD_LENGTH = 12;
  public const int MAX_PASSWORD_LENGTH = 128;
  public const int PBKDF2_ITERATIONS = 600_000;
  private const int SALT_SIZE = 16;
  private const int HASH_SIZE = 32;
  private const int TOKEN_SIZE = 32;
  public static TimeSpan SessionLifetime { get; } = TimeSpan.FromDays(30);
  private static readonly byte[] _dummySalt = new byte[SALT_SIZE];

  private readonly SqliteConnection _connection;
  private readonly TimeProvider _timeProvider;
  private readonly Lock _lock = new();
  private bool _disposed;

  public ServerStore(string databasePath, TimeProvider? timeProvider = null) {
    ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
    _timeProvider = timeProvider ?? TimeProvider.System;
    _connection = new SqliteConnection(new SqliteConnectionStringBuilder {
      DataSource = databasePath, Mode = SqliteOpenMode.ReadWriteCreate, ForeignKeys = true, Pooling = false
    }.ToString());
    _connection.Open();
    try {
      Execute("PRAGMA journal_mode = WAL;");
      Execute("PRAGMA foreign_keys = ON;");
      Migrate();
    }
    catch {
      _connection.Dispose();
      throw;
    }
  }

  public AuthResult Register(string username, string password) {
    var normalized = NormalizeUsername(username);
    ValidatePassword(password);
    var salt = RandomNumberGenerator.GetBytes(SALT_SIZE);
    var hash = DeriveKey(password, salt);
    return WithTransaction(tx => {
      if (FindAccountByUsername(tx, normalized) is not null)
        throw new ArgumentException($"an account named '{normalized}' already exists", nameof(username));
      var id = (uint)(long)Scalar(
        "INSERT INTO accounts (username, display_name, salt, hash, iterations) VALUES ($u, $d, $s, $h, $i) RETURNING id;",
        tx, ("$u", normalized), ("$d", username), ("$s", salt), ("$h", hash), ("$i", PBKDF2_ITERATIONS))!;
      var account = new Account { Id = id, Username = normalized, DisplayName = username };
      return new AuthResult(account, CreateSession(tx, account.Id));
    });
  }

  public AuthResult? Login(string username, string password) {
    ArgumentNullException.ThrowIfNull(username);
    ArgumentNullException.ThrowIfNull(password);
    if (!IsValidUsername(username) || !IsValidPassword(password)) {
      DeriveKey(password.Length == 0 ? "\0" : password, _dummySalt);
      return null;
    }
    var normalized = username.ToLowerInvariant();
    var record = WithTransaction(tx => FindAccountByUsername(tx, normalized));
    var hash = Rfc2898DeriveBytes.Pbkdf2(password, record?.Salt ?? _dummySalt,
      record?.Iterations ?? PBKDF2_ITERATIONS, HashAlgorithmName.SHA256, HASH_SIZE);
    if (record is null || !CryptographicOperations.FixedTimeEquals(hash, record.Hash)) return null;
    return WithTransaction(tx => {
      var current = FindAccountByUsername(tx, normalized);
      if (current == null || !CryptographicOperations.FixedTimeEquals(current.Hash, record.Hash)) return null;
      return new AuthResult(current.Account, CreateSession(tx, current.Account.Id));
    });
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

  public bool Logout(string token) =>
    TryHashToken(token, out var tokenHash) && WithTransaction(tx => DeleteSession(tx, tokenHash) > 0);
  public string? LoadState() => WithLock(() => Scalar("SELECT state FROM server_state WHERE id = 0;") as string);

  public void SaveState(string state, IReadOnlyDictionary<uint, string>? renamedAccounts = null,
    IReadOnlyList<ArchivedGame>? completedGames = null,
    IReadOnlyList<CompletedMatchRecord>? completedMatches = null) {
    ArgumentNullException.ThrowIfNull(state);
    WithTransaction(tx => {
      Execute("INSERT INTO server_state (id, state) VALUES (0, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state;",
        tx, ("$s", state));
      if (renamedAccounts != null) {
        foreach (var (accountId, name) in renamedAccounts) {
          if (name.Length is < 1 or > 32 || name.Any(char.IsControl)) throw new ArgumentException("Invalid display name");
          if (Execute("UPDATE accounts SET display_name = $n WHERE id = $id", tx, ("$n", name), ("$id", accountId)) != 1)
            throw new ArgumentException("Unknown account");
        }
      }
      if (completedGames != null) {
        foreach (var game in completedGames) {
          var id = game.Id.ToString(CultureInfo.InvariantCulture);
          Execute("INSERT INTO completed_games (id, state) VALUES ($id, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state",
            tx, ("$id", id), ("$s", game.State));
          foreach (var account in game.Accounts)
            Execute("INSERT OR IGNORE INTO completed_game_members (game_id, account_id) VALUES ($id, $a)", tx, ("$id", id), ("$a", account));
        }
      }
      if (completedMatches != null) {
        foreach (var match in completedMatches) RecordCompletedMatch(tx, match);
      }
      return 0;
    });
  }

  public List<LeaderboardEntry> GetLeaderboard(byte bracket, uint limit = 25) => WithLock(() => {
    var clamped = Math.Clamp(limit == 0 ? 25u : limit, 1u, 100u);
    var eloColumn = BracketColumn(bracket);
    using var cmd = Command($"""
      SELECT s.account_id, a.display_name, s.{eloColumn}, s.wins, s.losses, s.highest_score, s.favorite_tribe
      FROM player_stats s
      JOIN accounts a ON a.id = s.account_id
      ORDER BY s.{eloColumn} DESC, s.wins DESC, s.account_id ASC
      LIMIT $limit;
      """, null, ("$limit", (long)clamped));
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
    return entries;
  });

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
             winner_player_id, winner_team_id, elo_delta, finished_at, has_replay, summary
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
          Summary = reader.GetString(12)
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
    tx.Commit();
  }

  private void RecordCompletedMatch(SqliteTransaction tx, CompletedMatchRecord match) {
    var gameIdText = match.GameId.ToString(CultureInfo.InvariantCulture);
    var hasReplay = match.StaticTerrain.Length > 0 && match.CompressedFrames.Length > 0;
    if (hasReplay) {
      var playersMeta = match.Players
        .Select(p => new ReplayPlayerMeta { PlayerId = (uint)p.PlayerId, Name = p.Name, Tribe = p.Tribe, TeamId = p.TeamId })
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

    byte bracket = match.Players.Any(p => p.TeamId > 0) ? (byte)2 : match.Players.Count == 2 ? (byte)0 : (byte)1;
    var eloColumn = BracketColumn(bracket);
    var botsCount = match.Players.Count(p => p.IsBot || LobbyManager.IsBotAccountId(p.AccountId));
    var isRanked = botsCount == 0 && match.FogEnabled && match.Turns >= 4;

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
          q.PlayerId != p.PlayerId && !(bracket == 2 && p.TeamId > 0 && p.TeamId == q.TeamId)).ToList();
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
          highest_score = MAX(highest_score, $score),
          favorite_tribe = $favorite
        WHERE account_id = $a;
        """, tx,
        ("$elo", isRanked ? newElo : currentElo[p.PlayerId]),
        ("$win", isWin ? 1 : 0),
        ("$loss", isWin ? 0 : 1),
        ("$score", p.Score),
        ("$favorite", favoriteTribe),
        ("$a", (long)p.AccountId));
      Execute("""
        INSERT OR IGNORE INTO match_history (
          game_id, account_id, game_mode, map_type, world_size, is_ranked, player_count,
          turns, winner_player_id, winner_team_id, elo_delta, finished_at, has_replay, summary
        ) VALUES ($gameId, $a, $mode, $map, $size, $ranked, $players, $turns, $winnerPlayer, $winnerTeam, $delta, $finished, $replay, $summary);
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
        ("$summary", summary));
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
    return IsValidUsername(username) ? username.ToLowerInvariant()
      : throw new ArgumentException($"a username must be {MIN_USERNAME_LENGTH} to {MAX_USERNAME_LENGTH} ASCII letters, digits or underscores", nameof(username));
  }
  private static void ValidatePassword(string password) {
    ArgumentNullException.ThrowIfNull(password);
    if (!IsValidPassword(password))
      throw new ArgumentException($"a password must be {MIN_PASSWORD_LENGTH} to {MAX_PASSWORD_LENGTH} characters long", nameof(password));
  }
  private static bool IsValidUsername(string? u) =>
    u is not null && u.Length is >= MIN_USERNAME_LENGTH and <= MAX_USERNAME_LENGTH &&
    u.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
  private static bool IsValidPassword(string? p) =>
    p is not null && p.Length is >= MIN_PASSWORD_LENGTH and <= MAX_PASSWORD_LENGTH;
  private static byte[] DeriveKey(string password, byte[] salt) =>
    Rfc2898DeriveBytes.Pbkdf2(password, salt, PBKDF2_ITERATIONS, HashAlgorithmName.SHA256, HASH_SIZE);
  private static bool TryHashToken(string? token, out byte[] tokenHash) {
    tokenHash = [];
    if (token is null) return false;
    Span<byte> raw = stackalloc byte[TOKEN_SIZE];
    if (!Convert.TryFromBase64String(token, raw, out var written) || written != TOKEN_SIZE) return false;
    tokenHash = SHA256.HashData(raw);
    return true;
  }
}
