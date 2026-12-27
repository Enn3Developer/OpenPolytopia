namespace OpenPolytopia.Server;

/// <summary>
/// Counts how often somebody tries to come in. Whoever forgets their password can try for a while; whoever guesses can't.
/// </summary>
internal sealed class Doorman {
  private const int MOST_TRIES = 60;
  /// <summary>How many addresses he can remember.</summary>
  private const int MEMORY = 4096;
  private static readonly TimeSpan GRUDGE = TimeSpan.FromMinutes(1);

  private readonly Dictionary<string, Queue<DateTimeOffset>> _tries = [];
  private readonly Lock _lock = new();

  /// <summary>Whether somebody from this address can try. If they can, they have.</summary>
  public bool MayTry(string address, DateTimeOffset now) {
    lock (_lock) {
      foreach (var (other, times) in _tries) {
        while (times.TryPeek(out var time) && now - time >= GRUDGE) times.Dequeue();
        if (times.Count == 0) _tries.Remove(other);
      }
      if (!_tries.TryGetValue(address, out var tries)) {
        // Whoever comes from everywhere at once must not keep the others out: the one who hasn't tried for the longest time is forgotten.
        if (_tries.Count >= MEMORY) _tries.Remove(_tries.MinBy(other => other.Value.Peek()).Key);
        _tries[address] = tries = new();
      }
      if (tries.Count >= MOST_TRIES) return false;
      tries.Enqueue(now);
      return true;
    }
  }
}
