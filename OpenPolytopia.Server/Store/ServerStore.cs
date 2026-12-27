namespace OpenPolytopia.Server;

using System.Threading.Channels;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What an action leaves behind. A lobby or a match without a state has nothing more to say, and its row goes away.</summary>
public sealed record StateChanges {
  /// <summary>What belongs to nobody in particular; null when it's still the same.</summary>
  public string? Server { get; init; }
  public Dictionary<ulong, string?> Lobbies { get; init; } = [];
  public Dictionary<ulong, string?> Games { get; init; } = [];
  /// <summary>What has been recorded of some matches since the last time.</summary>
  public Dictionary<ulong, List<ReplayPage>> Pages { get; init; } = [];
  /// <summary>New display names, by account.</summary>
  public Dictionary<uint, string> Renames { get; init; } = [];
  /// <summary>Pieces that somebody has just painted, by account.</summary>
  public Dictionary<uint, (Kit Kit, long ChangedAt)> Kits { get; init; } = [];
  public List<ArchivedGame> CompletedGames { get; init; } = [];
  public List<CompletedMatchRecord> CompletedMatches { get; init; } = [];
  public bool IsEmpty => Server == null && Lobbies.Count == 0 && Games.Count == 0 && Pages.Count == 0 && Renames.Count == 0 &&
                         Kits.Count == 0 && CompletedGames.Count == 0 && CompletedMatches.Count == 0;
  /// <summary>Whether somebody may have another place on a leaderboard now, or another name.</summary>
  public bool IsOnLeaderboards => CompletedMatches.Count > 0 || Renames.Count > 0;
}

/// <summary>
/// Everything that has to be there tomorrow. Each of its parts knows about its own tables; what happens on the server is written into all
/// of them together, see <see cref="SaveStateAsync"/>.
/// </summary>
internal sealed class ServerStore : IDisposable {
  /// <summary>As many as fit into one go to the disk.</summary>
  private const int MOST_TOGETHER = 32;
  private const uint USUAL_LEADERBOARD = 25, USUAL_HISTORY = 20, LONGEST_LIST = 100;

  private readonly Database _db;
  private readonly History _history;
  private readonly Channel<(StateChanges Changes, TaskCompletionSource Written)> _toWrite =
    Channel.CreateUnbounded<(StateChanges, TaskCompletionSource)>(new UnboundedChannelOptions { SingleReader = true });
  private readonly Task _writing;

  /// <summary>What is still going on.</summary>
  public StateRows State { get; }
  public Accounts Accounts { get; }
  public Archive Archive { get; }
  public Rankings Rankings { get; }
  public DailyResults Days { get; }
  public MedalShelf Medals { get; }

  public ServerStore(string path, TimeProvider? time = null) {
    _db = new Database(path);
    (State, _history, Accounts) = (new StateRows(_db), new History(_db), new Accounts(_db, time ?? TimeProvider.System));
    (Archive, Rankings, Days) = (new Archive(_db), new Rankings(_db), new DailyResults(_db));
    Medals = new MedalShelf(_db, _history, Days);
    try {
      Migrations.Run(_db);
      Accounts.ForgetOldSessions();
    }
    catch {
      _db.Dispose();
      throw;
    }
    _writing = Task.Run(WriteTogetherAsync);
  }

  // Looking things up ------------------------------------------------------------------------------------------------

  /// <summary>All of <see cref="State"/> at once, for whoever has the time and the room.</summary>
  public StoredState LoadState() => State.Load();

  /// <summary>The best players of a bracket. Whoever doesn't say how many they want gets the usual ones.</summary>
  public List<LeaderboardEntry> GetLeaderboard(byte bracket, uint limit = 0) =>
    Rankings.BestOf((Bracket)Math.Min(bracket, (byte)Bracket.Teams), Math.Min(limit == 0 ? USUAL_LEADERBOARD : limit, LONGEST_LIST));

  /// <summary>How good somebody is, and their last matches.</summary>
  public MatchHistoryPacket GetMatchHistory(uint account, uint limit = 0) {
    var history = Rankings.StatsOf(account);
    history.Matches = _history.LastOf(account, Math.Min(limit == 0 ? USUAL_HISTORY : limit, LONGEST_LIST));
    return history;
  }

  /// <inheritdoc cref="History.PeopleOf"/>
  public List<uint> PeopleOf(ulong match) => _history.PeopleOf(match);

  /// <inheritdoc cref="History.Between"/>
  public List<HeadToHead> GetHeadToHead(uint account, IEnumerable<uint> others) => _history.Between(account, others);

  // Writing things down ----------------------------------------------------------------------------------------------

  /// <summary>Writes everything that an action has changed, or nothing at all if any of it can't be written.</summary>
  public void SaveState(StateChanges changes) {
    _db.Transaction(() => Write(changes));
    if (changes.IsOnLeaderboards) Rankings.Forget();
  }

  /// <summary>
  /// The same, and it's done when it's on the disk. Going there is what takes the time: whoever comes while somebody else is on the way
  /// goes with the next one, and all of them arrive together.
  /// </summary>
  public Task SaveStateAsync(StateChanges changes) {
    var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    return _toWrite.Writer.TryWrite((changes, written)) ? written.Task : Task.FromException(new ObjectDisposedException(nameof(ServerStore)));
  }

  private async Task WriteTogetherAsync() {
    List<(StateChanges Changes, TaskCompletionSource Written)> together = [];
    while (await _toWrite.Reader.WaitToReadAsync()) {
      together.Clear();
      while (together.Count < MOST_TOGETHER && _toWrite.Reader.TryRead(out var next)) together.Add(next);
      if (together.Count > 1 && TryWrite(together)) continue;
      // Alone, whoever can't be written doesn't keep the others from it.
      foreach (var one in together) {
        try { SaveState(one.Changes); }
        catch (Exception e) {
          one.Written.SetException(e);
          continue;
        }
        one.Written.SetResult();
      }
    }
  }

  private bool TryWrite(List<(StateChanges Changes, TaskCompletionSource Written)> together) {
    try {
      _db.Transaction(() => {
        foreach (var one in together) Write(one.Changes);
      });
    }
    catch (Exception) { return false; }
    if (together.Exists(one => one.Changes.IsOnLeaderboards)) Rankings.Forget();
    foreach (var one in together) one.Written.SetResult();
    return true;
  }

  private void Write(StateChanges changes) {
    State.Save(changes);
    foreach (var (account, name) in changes.Renames) Accounts.Rename(account, name);
    foreach (var (account, painted) in changes.Kits) Accounts.Paint(account, painted.Kit, painted.ChangedAt);
    foreach (var match in changes.CompletedGames) Archive.Keep(match);
    foreach (var match in changes.CompletedMatches) Record(match);
  }

  /// <summary>Everything that a match leaves behind for the people who have played it.</summary>
  private void Record(CompletedMatchRecord match) {
    Archive.KeepRecording(match);
    if (_history.Knows(match.GameId)) return;
    Days.Add(match);
    List<CompletedMatchPlayer> people = [.. match.Players.Where(player => !player.IsBot && Accounts.Exists(player.AccountId))];
    foreach (var (person, change) in people.Zip(Rankings.Count(match, people))) {
      _history.Add(match, person, change);
      Medals.Give(match, person);
    }
  }

  public void Dispose() {
    _toWrite.Writer.TryComplete();
    _writing.Wait();
    _db.Dispose();
  }
}
