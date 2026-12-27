namespace OpenPolytopia;

using Shouldly;

public class ServerStoreTransactionTest {
  [Fact]
  public void RenameAndSnapshotCommitTogether() {
    using var db = new TempDatabase();
    using var store = db.Open();
    var login = store.Accounts.Register("alice", "correct horse battery");
    store.SaveState(new() { Lobbies = { [7] = "updated" }, Renames = { [login.Account.Id] = "New name" } });
    store.Accounts.Resume(login.Token)!.DisplayName.ShouldBe("New name");
    store.LoadState().Lobbies.ShouldBe([new(7, "updated")]);
  }

  [Fact]
  public void FailedRenameRollsBackSnapshot() {
    using var db = new TempDatabase();
    using var store = db.Open();
    store.SaveState(new() { Server = "before", Lobbies = { [7] = "a table", [8] = "another" }, Games = { [6] = "a match" } });
    // A table becomes a match, another one changes and a match ends: none of it without the rest.
    Should.Throw<ArgumentException>(() => store.SaveState(new() {
      Server = "after", Lobbies = { [7] = null, [8] = "changed" }, Games = { [6] = null, [7] = "a new match" }, Renames = { [123] = "Unknown" }
    }));
    var state = store.LoadState();
    state.Server.ShouldBe("before");
    state.Lobbies.ShouldBe([new(7, "a table"), new(8, "another")]);
    state.Games.ShouldBe([new(6, "a match")]);
  }

  /// <summary>Many matches are written down at the same time. They go to the disk together, but nobody pays for somebody else's mistake.</summary>
  [Fact]
  public async Task TestThoseWhoArriveTogetherAreWrittenTogether() {
    using var db = new TempDatabase();
    var store = db.Open();
    var written = Enumerable.Range(1, 200).Select(i => (Id: (ulong)i, Done: store.SaveStateAsync(i % 50 == 0
      ? new() { Games = { [(ulong)i] = "never" }, Renames = { [999] = "Nobody" } }
      : new() { Games = { [(ulong)i] = $"match {i}" } }))).ToList();
    foreach (var (id, done) in written) {
      if (id % 50 == 0) await Should.ThrowAsync<ArgumentException>(done);
      else await done.WaitAsync(TimeSpan.FromSeconds(20));
    }
    store.LoadState().Games.Count.ShouldBe(196);
    store.LoadState().Games[7].ShouldBe("match 7");

    // Whoever has handed something in before the door closes finds it there the next day.
    var last = store.SaveStateAsync(new() { Games = { [1] = "the last word" } });
    store.Dispose();
    last.IsCompletedSuccessfully.ShouldBeTrue();
    await Should.ThrowAsync<ObjectDisposedException>(store.SaveStateAsync(new() { Games = { [1] = "too late" } }));
    store.Dispose();
    using var again = db.Open();
    again.LoadState().Games[1].ShouldBe("the last word");
  }
}
