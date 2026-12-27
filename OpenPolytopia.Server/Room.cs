namespace OpenPolytopia.Server;

/// <summary>
/// The room where all the tables are. Any number of people can be busy in it at the same time, each at another table; or one alone, who
/// moves the furniture. Whoever waits to be alone is next: until they are done nobody else comes in.
/// </summary>
public sealed class Room : IDisposable {
  /// <summary>Everybody goes through the door, one after the other. The floor belongs to whoever is inside, together or alone.</summary>
  private readonly SemaphoreSlim _door = new(1, 1), _floor = new(1, 1);
  private int _inside;

  public async Task EnterAsync(CancellationToken ct = default) {
    await _door.WaitAsync(ct);
    try {
      if (Interlocked.Increment(ref _inside) == 1) await _floor.WaitAsync(ct);
    }
    catch {
      Interlocked.Decrement(ref _inside);
      throw;
    }
    finally { _door.Release(); }
  }

  public void Leave() {
    if (Interlocked.Decrement(ref _inside) == 0) _floor.Release();
  }

  public async Task EnterAloneAsync(CancellationToken ct = default) {
    await _door.WaitAsync(ct);
    try { await _floor.WaitAsync(ct); }
    catch {
      _door.Release();
      throw;
    }
  }

  public void LeaveAlone() {
    _floor.Release();
    _door.Release();
  }

  public void Dispose() {
    _door.Dispose();
    _floor.Dispose();
  }
}
