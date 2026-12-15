// cspell:words AUTOINCREMENT
namespace OpenPolytopia.Server;

using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

public sealed record Account {
  public required uint Id { get; init; }
  public required string Username { get; init; }
  public required string DisplayName { get; init; }
}
public sealed record AuthResult(Account Account, string Token);
public sealed record ArchivedGame(ulong Id, string State, IReadOnlyCollection<uint> Accounts);

/// <summary>Thread-safe SQLite store for accounts, sessions, server snapshots, and completed games.</summary>
public sealed partial class ServerStore : IDisposable {
  public const int SCHEMA_VERSION = 2;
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
    IReadOnlyList<ArchivedGame>? completedGames = null) {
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
      return 0;
    });
  }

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
    Execute("""
      CREATE TABLE completed_games (id TEXT PRIMARY KEY, state TEXT NOT NULL) STRICT;
      CREATE TABLE completed_game_members (game_id TEXT NOT NULL REFERENCES completed_games(id), account_id INTEGER NOT NULL, PRIMARY KEY(account_id, game_id)) STRICT;
      PRAGMA user_version = 2;
      """, tx);
    tx.Commit();
  }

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
