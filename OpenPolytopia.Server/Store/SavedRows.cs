namespace OpenPolytopia.Server;

/// <summary>
/// Things that have a row of their own in the database. Whoever takes one by its id may be about to change it: when the
/// time comes to save, the ones that were taken are compared with their rows, and nobody looks at the others. So
/// <see cref="Values"/> is only for reading.
/// <para>All of that is for whoever is alone. While many are busy, each with one of them, <see cref="Look"/>, <see cref="RowOf"/> and what
/// commits or undoes a single one are the only things that they may touch.</para>
/// </summary>
public sealed class SavedRows<T> where T : class {
  private readonly Dictionary<ulong, T> _items = [];
  /// <summary>What the database says about each of them.</summary>
  private readonly Dictionary<ulong, string> _rows = [];
  private readonly HashSet<ulong> _taken = [];
  private readonly Lock _lock = new();

  public IReadOnlyCollection<T> Values => _items.Values;
  public bool Contains(ulong id) => _items.ContainsKey(id);

  /// <summary>Takes one, to change it or not.</summary>
  public T? this[ulong id] {
    get {
      if (!_items.TryGetValue(id, out var item)) return null;
      _taken.Add(id);
      return item;
    }
  }

  /// <summary>
  /// Looks at one without taking it, for those who have no business with it: whatever goes wrong then, nobody puts it back.
  /// </summary>
  public T? Look(ulong id) {
    lock (_lock) return _items.GetValueOrDefault(id);
  }

  /// <summary>What the database says about one of them.</summary>
  public string? RowOf(ulong id) {
    lock (_lock) return _rows.GetValueOrDefault(id);
  }

  /// <summary>Now the database knows about this one. Without a row there is nothing more to say about it, and it goes away.</summary>
  public void Commit(ulong id, string? row) {
    lock (_lock) {
      if (row != null) {
        _rows[id] = row;
        return;
      }
      _rows.Remove(id);
      _items.Remove(id);
    }
  }

  /// <summary>Something that the database has known all along is here now, with its row.</summary>
  public void Bring(ulong id, T item, string row) {
    lock (_lock) (_items[id], _rows[id]) = (item, row);
  }

  /// <summary>Nobody needs this one here for now. The database keeps it.</summary>
  public void PutAway(ulong id) {
    lock (_lock) {
      _items.Remove(id);
      _rows.Remove(id);
    }
  }

  /// <summary>Puts a single one back as the database has it.</summary>
  public T? Undo(ulong id, Func<ulong, string, T> read) {
    var item = RowOf(id) is { } row ? read(id, row) : null;
    lock (_lock) {
      if (item == null) _items.Remove(id);
      else _items[id] = item;
    }
    return item;
  }

  public IReadOnlyCollection<ulong> TakenIds => _taken;
  /// <summary>The ones that somebody has taken since the last time that everything was saved, as far as they are still here.</summary>
  public IEnumerable<KeyValuePair<ulong, T>> Taken => _taken.Where(_items.ContainsKey).Select(id => KeyValuePair.Create(id, _items[id]));

  /// <summary>Takes all the ones that are like that.</summary>
  public List<T> Take(Func<T, bool> isOne) {
    List<T> taken = [];
    foreach (var (id, item) in _items) {
      if (!isOne(item)) continue;
      _taken.Add(id);
      taken.Add(item);
    }
    return taken;
  }

  public bool TryAdd(ulong id, T item) {
    if (!_items.TryAdd(id, item)) return false;
    _taken.Add(id);
    return true;
  }

  public void Remove(ulong id) {
    if (_items.Remove(id)) _taken.Add(id);
  }

  /// <summary>
  /// The rows as they were found when the server started. Whatever came out of them has just been added, and is compared
  /// with them like everything else: this version may tell the same things in other words.
  /// </summary>
  public void Load(IReadOnlyDictionary<ulong, string> rows) {
    foreach (var (id, row) in rows) _rows[id] = row;
  }

  /// <summary>What the database doesn't know yet: the rows to write, and null for the ones that have to go.</summary>
  public Dictionary<ulong, string?> Changes(Func<T, string> write) {
    Dictionary<ulong, string?> changes = [];
    foreach (var id in _taken) {
      var row = _items.TryGetValue(id, out var item) ? write(item) : null;
      if (row != _rows.GetValueOrDefault(id)) changes[id] = row;
    }
    return changes;
  }

  /// <summary>Now the database knows.</summary>
  public void Commit(IReadOnlyDictionary<ulong, string?> changes) {
    foreach (var (id, row) in changes) {
      if (row == null) _rows.Remove(id);
      else _rows[id] = row;
    }
    _taken.Clear();
  }

  /// <summary>Whatever was taken goes back to what the database says. The others stay as they are.</summary>
  public void Undo(Func<ulong, string, T> read) {
    foreach (var id in _taken) {
      if (_rows.TryGetValue(id, out var row)) _items[id] = read(id, row);
      else _items.Remove(id);
    }
    _taken.Clear();
  }

  /// <summary>Who is different from their row without having been taken: nobody would save them.</summary>
  public IEnumerable<ulong> Forgotten(Func<T, string> write) =>
    _items.Where(item => !_taken.Contains(item.Key) && write(item.Value) != _rows.GetValueOrDefault(item.Key)).Select(item => item.Key);
}
