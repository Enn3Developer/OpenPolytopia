namespace OpenPolytopia.Server;

using System.Security.Cryptography;
using OpenPolytopia.Common;

public sealed record Account {
  public required uint Id { get; init; }
  public required string Username { get; init; }
  public required string DisplayName { get; init; }
}

/// <param name="Account">Who has come in.</param>
/// <param name="Token">What they can come back with, without the password.</param>
public sealed record AuthResult(Account Account, string Token);

/// <summary>Who has an account, how they prove that it's theirs, and what belongs to them: a name and a set of pieces.</summary>
internal sealed class Accounts(Database db, TimeProvider time) {
  /// <summary>How long somebody can come back without their password.</summary>
  public static readonly TimeSpan SESSION_LIFETIME = TimeSpan.FromDays(30);
  private const int SALT_SIZE = 16, HASH_SIZE = 32, TOKEN_SIZE = 32;
  private static readonly byte[] _noSalt = new byte[SALT_SIZE];

  /// <summary>
  /// How often a new password is stirred, so that nobody can try out many of them. Every account remembers its own number. Tests have
  /// better things to do.
  /// </summary>
  public int PasswordRounds { get; set; } = 600_000;

  /// <summary>An account, and what is left of its password.</summary>
  private sealed record Vault(Account Account, byte[] Salt, byte[] Hash, int Rounds) {
    public bool OpensWith(string password) => CryptographicOperations.FixedTimeEquals(Stir(password, Salt, Rounds), Hash);
  }

  private static byte[] Stir(string password, byte[] salt, int rounds) =>
    Rfc2898DeriveBytes.Pbkdf2(password, salt, rounds, HashAlgorithmName.SHA256, HASH_SIZE);

  // Coming in --------------------------------------------------------------------------------------------------------

  public AuthResult Register(string username, string password) {
    if (!AccountRules.IsUsername(username)) throw new ArgumentException("Nobody can be called like that", nameof(username));
    if (!AccountRules.IsPassword(password)) throw new ArgumentException("That is no good password", nameof(password));
    var (name, salt, rounds) = (username.ToLowerInvariant(), RandomNumberGenerator.GetBytes(SALT_SIZE), PasswordRounds);
    var hash = Stir(password, salt, rounds);
    return db.Transaction(() => {
      if (Find(name) != null) throw new ArgumentException($"Somebody is already called {name}", nameof(username));
      var id = (long)db.Scalar(
        "INSERT INTO accounts (username, display_name, salt, hash, iterations) VALUES ($u, $d, $s, $h, $i) RETURNING id;",
        ("$u", name), ("$d", username), ("$s", salt), ("$h", hash), ("$i", rounds))!;
      return Admit(new Account { Id = (uint)id, Username = name, DisplayName = username });
    });
  }

  /// <summary>Null when that isn't right. It takes the same time whatever is wrong, so nobody finds out who has an account here.</summary>
  public AuthResult? Login(string username, string password) {
    var vault = AccountRules.IsUsername(username) && AccountRules.IsPassword(password) ? Find(username.ToLowerInvariant()) : null;
    if (vault != null) return vault.OpensWith(password) ? Admit(vault.Account) : null;
    Stir("nobody", _noSalt, PasswordRounds);
    return null;
  }

  /// <summary>
  /// Somebody who comes in person where all the accounts have the same password: they are who they say, even if nobody has seen them
  /// before. Null if that can't be a name, or if somebody else has it with another password.
  /// </summary>
  public Account? Meet(string username, string password) {
    if (!AccountRules.IsUsername(username)) return null;
    var vault = Find(username.ToLowerInvariant());
    return vault == null ? Register(username, password).Account : vault.OpensWith(password) ? vault.Account : null;
  }

  /// <summary>Somebody comes back with what they got the last time.</summary>
  public Account? Resume(string token) => HashOf(token) is not { } hash ? null : db.Query("""
    SELECT a.id, a.username, a.display_name FROM sessions s JOIN accounts a ON a.id = s.account_id
    WHERE s.token_hash = $h AND s.expires_at > $now;
    """, row => new Account { Id = (uint)row.GetInt64(0), Username = row.GetString(1), DisplayName = row.GetString(2) },
    ("$h", hash), ("$now", time.GetUtcNow().ToUnixTimeMilliseconds())).FirstOrDefault();

  public bool Logout(string token) =>
    HashOf(token) is { } hash && db.Execute("DELETE FROM sessions WHERE token_hash = $h;", ("$h", hash)) > 0;

  /// <summary>Throws away what nobody can come back with any more.</summary>
  public void ForgetOldSessions() =>
    db.Execute("DELETE FROM sessions WHERE expires_at <= $now;", ("$now", time.GetUtcNow().ToUnixTimeMilliseconds()));

  private Vault? Find(string username) => db.Query(
    "SELECT id, username, display_name, salt, hash, iterations FROM accounts WHERE username = $u;",
    row => new Vault(new Account { Id = (uint)row.GetInt64(0), Username = row.GetString(1), DisplayName = row.GetString(2) },
      row.GetFieldValue<byte[]>(3), row.GetFieldValue<byte[]>(4), row.GetInt32(5)),
    ("$u", username)).FirstOrDefault();

  private AuthResult Admit(Account account) {
    var (token, now) = (RandomNumberGenerator.GetBytes(TOKEN_SIZE), time.GetUtcNow());
    db.Execute("INSERT INTO sessions (token_hash, account_id, created_at, expires_at) VALUES ($h, $a, $c, $e);",
      ("$h", SHA256.HashData(token)),
      ("$a", account.Id), ("$c", now.ToUnixTimeMilliseconds()), ("$e", now.Add(SESSION_LIFETIME).ToUnixTimeMilliseconds()));
    return new AuthResult(account, Convert.ToBase64String(token));
  }

  /// <summary>Whoever steals the database can't come in with what is in it: the tokens themselves aren't there.</summary>
  private static byte[]? HashOf(string token) {
    Span<byte> raw = stackalloc byte[TOKEN_SIZE];
    return Convert.TryFromBase64String(token, raw, out var written) && written == TOKEN_SIZE ? SHA256.HashData(raw) : null;
  }

  // What belongs to them ---------------------------------------------------------------------------------------------

  public bool Exists(uint account) => db.Has("SELECT 1 FROM accounts WHERE id = $a;", ("$a", account));

  /// <summary>Gives somebody another name.</summary>
  public void Rename(uint account, string name) {
    if (!AccountRules.IsDisplayName(name)) throw new ArgumentException("Nobody can be called like that", nameof(name));
    if (db.Execute("UPDATE accounts SET display_name = $n WHERE id = $a;", ("$n", name), ("$a", account)) != 1)
      throw new ArgumentException($"There is no account {account}", nameof(account));
  }

  /// <summary>What the pieces of somebody look like, and since when; 0 if they have never painted them.</summary>
  public (Kit Kit, long ChangedAt) KitOf(uint account) => db.Query("SELECT kit, kit_changed_at FROM accounts WHERE id = $a;",
    row => (row.GetString(0) is { Length: > 0 } kit ? Row.Read<Kit>(kit) : default, row.GetInt64(1)), ("$a", account)).FirstOrDefault();

  public void Paint(uint account, Kit kit, long changedAt) => db.Execute("UPDATE accounts SET kit = $k, kit_changed_at = $t WHERE id = $a;",
    ("$k", Row.Write(kit)), ("$t", changedAt), ("$a", account));
}
