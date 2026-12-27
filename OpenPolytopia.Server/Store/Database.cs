namespace OpenPolytopia.Server;

using System.Globalization;
using Microsoft.Data.Sqlite;

/// <summary>
/// The file where everything is written down. There are two pens for it, or rather a pen and a pair of glasses: whoever writes waits for the
/// disk, and nobody who only wants to look something up has to wait with them. What has to be written all together, or not at all, goes into
/// a <see cref="Transaction{T}"/>.
/// </summary>
internal sealed class Database : IDisposable {
  private readonly SqliteConnection _connection;
  /// <summary>For looking things up. It sees what has been written completely, and nothing of what somebody is still writing.</summary>
  private readonly SqliteConnection _reader;
  private readonly Lock _lock = new(), _readLock = new();
  /// <summary>What is being written right now: whatever is asked for in the meantime is a part of it.</summary>
  private SqliteTransaction? _transaction;
  private bool _isClosed;

  public Database(string path) {
    ArgumentException.ThrowIfNullOrWhiteSpace(path);
    SqliteConnection To(SqliteOpenMode mode) => new(new SqliteConnectionStringBuilder {
      DataSource = path, Mode = mode, ForeignKeys = true, Pooling = false
    }.ToString());
    (_connection, _reader) = (To(SqliteOpenMode.ReadWriteCreate), To(SqliteOpenMode.ReadOnly));
    try {
      _connection.Open();
      Execute("PRAGMA journal_mode = WAL;");
      // Every transaction waits for the disk: what somebody has been told is still true after a power cut.
      Execute("PRAGMA synchronous = FULL;");
      _reader.Open();
    }
    catch {
      _reader.Dispose();
      _connection.Dispose();
      throw;
    }
  }

  /// <summary>Does several things that belong together. If anything goes wrong none of them has happened.</summary>
  public T Transaction<T>(Func<T> action) {
    lock (_lock) {
      ObjectDisposedException.ThrowIf(_isClosed, this);
      if (_transaction != null) return action();
      using var transaction = _connection.BeginTransaction();
      _transaction = transaction;
      try {
        var result = action();
        transaction.Commit();
        return result;
      }
      finally { _transaction = null; }
    }
  }

  /// <inheritdoc cref="Transaction{T}"/>
  public void Transaction(Action action) => Transaction(() => {
    action();
    return true;
  });

  /// <summary>Changes something, and returns how many rows have changed.</summary>
  public int Execute(string sql, params ReadOnlySpan<(string Name, object Value)> args) {
    lock (_lock) {
      using var command = Command(_connection, sql, args);
      return command.ExecuteNonQuery();
    }
  }

  /// <summary>Whoever is in the middle of writing something reads their own words; everybody else the ones that count.</summary>
  private (SqliteConnection Connection, Lock Lock) Glasses => _lock.IsHeldByCurrentThread ? (_connection, _lock) : (_reader, _readLock);

  /// <summary>A single value; null when there is no row.</summary>
  public object? Scalar(string sql, params ReadOnlySpan<(string Name, object Value)> args) {
    var (connection, mine) = Glasses;
    lock (mine) {
      using var command = Command(connection, sql, args);
      return command.ExecuteScalar();
    }
  }

  /// <summary>Whether there is a row like that.</summary>
  public bool Has(string sql, params ReadOnlySpan<(string Name, object Value)> args) => Scalar(sql, args) != null;

  /// <summary>All the rows, as something that is easier to work with.</summary>
  public List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params ReadOnlySpan<(string Name, object Value)> args) {
    var (connection, mine) = Glasses;
    lock (mine) {
      using var command = Command(connection, sql, args);
      using var reader = command.ExecuteReader();
      List<T> rows = [];
      while (reader.Read()) rows.Add(read(reader));
      return rows;
    }
  }

  private SqliteCommand Command(SqliteConnection connection, string sql, ReadOnlySpan<(string Name, object Value)> args) {
    ObjectDisposedException.ThrowIf(_isClosed, this);
    var command = connection.CreateCommand();
    if (connection == _connection) command.Transaction = _transaction;
    command.CommandText = sql;
    foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value);
    return command;
  }

  /// <summary>The ids of matches that are over are written as text. They always have been.</summary>
  public static string TextOf(ulong match) => match.ToString(CultureInfo.InvariantCulture);
  public static ulong MatchOf(string text) => ulong.Parse(text, CultureInfo.InvariantCulture);

  public void Dispose() {
    lock (_lock) {
      lock (_readLock) {
        _isClosed = true;
        _reader.Dispose();
        _connection.Dispose();
      }
    }
  }
}
