namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>What nobody asks for, and has to be done all the same.</summary>
public sealed partial class GameServer {
  /// <summary>How many matches that nobody comes back to are cleared away in a round.</summary>
  private const int MOST_FORGOTTEN = 5;

  /// <summary>Does something that can go wrong without anybody else having to suffer for it.</summary>
  private static async Task TryAsync(string what, Func<Task> action) {
    try { await action(); }
    catch (Exception e) when (e is not OperationCanceledException) {
      Console.Error.WriteLine($"{what} has failed, and it's as if nobody had tried: {e}");
    }
  }

  private async Task GoAroundAsync(CancellationToken ct) {
    using var timer = new PeriodicTimer(RoundInterval);
    try {
      while (await timer.WaitForNextTickAsync(ct)) await LookAroundAsync();
    }
    catch (OperationCanceledException) { }
  }

  /// <summary>
  /// Matches begin, tables that everybody has left go away, bots that have fallen asleep wake up, clocks ring, and matches where nobody has
  /// been for a while go to sleep. Whatever goes wrong at one table is no reason to leave out the others.
  /// </summary>
  internal async Task LookAroundAsync() {
    List<string> ready = [];
    await TryAsync("Looking for full tables", () => InTheHallAsync("the round of the hall", () => {
      ready = [.. _lobbyManager.Lobbies.Where(table => table.Starting).Select(Write)];
    }));
    foreach (var table in ready) await TryAsync("Beginning a match", () => BeginMatchAsync(table));
    var (late, forgotten) = (new List<ulong>(), new List<ulong>());
    await TryAsync("Looking after the tables", () => WithStateAsync("the round of the tables", () => {
      var now = Now;
      foreach (var table in _lobbyManager.RemoveAbandoned(now)) TellAboutTable(table, new LobbyDeletedPacket { LobbyId = table.Id });
      foreach (var match in _gameManager.Sessions) _bots.Wake(match);
      late = [.. _gameManager.Sessions.Where(match => IsLate(match, now)).Select(match => match.Id)];
      forgotten = _gameManager.FindFromBefore(Today - 1, MOST_FORGOTTEN);
      _gameManager.PutToBed(CanSleep, now);
      // Nobody is sitting at the tables where nothing is going on, and nobody is waiting to.
      foreach (var id in _tables.Keys.Where(id => id != READING_CORNER && _gameManager.Look(id) == null)) _tables.TryRemove(id, out _);
    }));
    // Whoever sits down at a table looks at the clock first.
    foreach (var id in late) await TryAsync($"The clock of match {id}", () => AtTableAsync(id, "a clock", () => { }));
    foreach (var id in forgotten) await TryAsync($"Match {id} of another day", () => AtTableAsync(id, "a match of another day", () => FinishForgotten(id)));
  }
}
