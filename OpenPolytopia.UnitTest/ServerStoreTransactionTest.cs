namespace OpenPolytopia;

using Server;
using Shouldly;

public class ServerStoreTransactionTest {
  [Fact]
  public void RenameAndSnapshotCommitTogether() {
    using var store = new ServerStore(":memory:");
    var login = store.Register("alice", "correct horse battery");
    store.SaveState(new() { Lobbies = { [7] = "updated" }, Renames = { [login.Account.Id] = "New name" } });
    store.Resume(login.Token)!.DisplayName.ShouldBe("New name");
    store.LoadState().Lobbies.ShouldBe([new(7, "updated")]);
  }

  [Fact]
  public void FailedRenameRollsBackSnapshot() {
    using var store = new ServerStore(":memory:");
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
}
