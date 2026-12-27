namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>What nobody asks for, and has to be done all the same.</summary>
public sealed partial class GameServer {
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
  /// Matches begin, tables that everybody has left go away, bots that have fallen asleep wake up, and clocks ring. Whatever goes wrong at
  /// one table is no reason to leave out the others.
  /// </summary>
  internal async Task LookAroundAsync() {
    foreach (var table in await StartingTablesAsync()) await TryAsync("Beginning a match", () => BeginMatchAsync(table));
    List<ulong> late = [];
    await TryAsync("Looking after the tables", () => WithStateAsync("the round of the tables", () => {
      var now = Now;
      foreach (var id in _lobbyManager.RemoveAbandoned(now)) Broadcast(new LobbyDeletedPacket { LobbyId = id });
      foreach (var match in _gameManager.Sessions) _bots.Wake(match);
      late = [.. _gameManager.Sessions.Where(match => IsLate(match, now)).Select(match => match.Id)];
    }));
    // Whoever sits down at a table looks at the clock first.
    foreach (var id in late) await TryAsync($"The clock of match {id}", () => AtTableAsync(id, "a clock", () => { }));
  }
}
