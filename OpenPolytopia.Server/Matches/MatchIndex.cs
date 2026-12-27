namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using System.Collections.Immutable;

/// <summary>
/// Which matches somebody has to do with, by the number of their account or of their connection. It's written down at every table, by many
/// of them at the same time.
/// </summary>
internal sealed class MatchIndex {
  private readonly ConcurrentDictionary<uint, ImmutableArray<ulong>> _matches = new();

  public ImmutableArray<ulong> this[uint who] => _matches.GetValueOrDefault(who, []);
  /// <summary>Whether there are any.</summary>
  public bool Has(uint who) => _matches.ContainsKey(who);

  public void Add(uint who, ulong match) =>
    _matches.AddOrUpdate(who, [match], (_, before) => before.Contains(match) ? before : before.Add(match));

  public void Remove(uint who, ulong match) {
    while (_matches.TryGetValue(who, out var before)) {
      var after = before.Remove(match);
      if (after.IsEmpty ? _matches.TryRemove(new(who, before)) : _matches.TryUpdate(who, after, before)) return;
    }
  }
}
