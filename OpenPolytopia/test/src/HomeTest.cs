namespace OpenPolytopia;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>Playing on this computer: a real server inside the game, with a real database.</summary>
public class HomeTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Static;

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);

  /// <summary>Plays in a home of its own, and leaves everything as it was. Tests have to be async themselves: nobody waits for the others.</summary>
  private async Task AtHomeAsync(Func<NetworkNode, Task> play) {
    var (profiles, database) = (Profiles.FilePath, HomeServer.FilePath);
    var folder = Directory.CreateTempSubdirectory("openpolytopia-home-").FullName;
    (Profiles.FilePath, HomeServer.FilePath) = (Path.Combine(folder, "profiles.cfg"), Path.Combine(folder, "home.db"));
    var network = new NetworkNode { AutoConnect = false };
    TestScene.AddChild(network);
    try {
      network.Open(new Profile(ServerAddress.Here, "Clara"));
      await Until(() => network.Authenticated, "Nobody asks for a password at home");
      await play(network);
    }
    finally {
      network.Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      network.QueueFree();
      (Profiles.FilePath, HomeServer.FilePath) = (profiles, database);
    }
  }

  private async Task<ulong> SetTableAsync(NetworkNode network, uint seats) {
    var table = 0ul;
    network.OnLobbyCreated += (_, id) => table = id;
    network.CreateLobby(new CreateLobbyPacket { MaxPlayers = seats, WorldSize = 11, TimerMode = 2 });
    await Until(() => table != 0, "The table has to be set");
    return table;
  }

  [Test, Timeout(40_000)]
  public async Task TestANameIsEnoughAndTheMatchIsStillThereTomorrow() => await AtHomeAsync(async network => {
    (network.AtHome, network.AccountName, network.Profile!.NeedsPassword).ShouldBe((true, "Clara", false));
    var table = await SetTableAsync(network, 2);
    network.AddBot(table, 2, uint.MaxValue, 0);
    await Until(() => network.Lobbies.Any(l => l.Id == table && l.PlayersCount == 2), "The bot sits down");
    network.StartLobby(table);
    await Until(() => network.ActiveGameId == table, "The match has to start");
    var state = network.ActiveGameState!;
    (state.Turn, state.CurrentPlayer, state.Players.Count).ShouldBe((1u, 1u, 2));
    network.ActiveGameClock.ShouldBeNull("There is no hurry");
    network.EndTurn(table, 1);
    await Until(() => network.MyGames.Any(g => g.GameId == table && (g.CurrentPlayer == 2 || g.Turn == 2)) || Ask(network), "The bot takes its turn");

    // Closing the game and opening it again is like leaving the room and coming back.
    network.Leave();
    network.Authenticated.ShouldBeFalse();
    network.Open(Profiles.All.Single());
    await Until(() => network.Authenticated && network.MyGames.Count == 1, "The match is waiting on the table");
    (network.MyGames[0].GameId, network.MyGames[0].TimerMode).ShouldBe((table, 2u));

    // The same name on a computer that has forgotten the list finds the same matches.
    network.Leave();
    Profiles.Forget(Profiles.All.Single());
    network.Open(new Profile(ServerAddress.Here, "clara"));
    await Until(() => network.Authenticated && network.MyGames.Count == 1, "Names are enough");
  });

  [Test, Timeout(40_000)]
  public async Task TestTheComputerGoesFromOnePlayerToTheOther() => await AtHomeAsync(async network => {
    var clara = network.PlayerId;
    var table = await SetTableAsync(network, 2);
    network.SeatFriend(table, "Dario");
    await Until(() => network.Lobbies.Any(l => l.Id == table && l.PlayersCount == 2), "Dario sits down");
    network.StartLobby(table);
    await Until(() => network.ActiveGameId == table, "The match has to start");
    var hers = network.ActiveGameState!;
    network.TakeMissed(table).ShouldBeNull("She has just come");
    network.EndTurn(table, 1);
    network.SitDown(table, 2);
    await Until(() => network.ActiveGameState != hers, "Dario sees the match");
    (network.PlayerId != clara, network.AccountName, network.ActiveGameState!.CurrentPlayer).ShouldBe((true, "Dario", 2u));
    var missed = network.TakeMissed(table).ShouldNotBeNull("It began without him");
    (missed.Then!.CurrentPlayer, missed.News.Count).ShouldBe((1u, 1));
    network.TakeMissed(table).ShouldBeNull("Once is enough");
    network.SitBack();
    (network.PlayerId, network.AccountName).ShouldBe((clara, "Clara"));
  });

  [Test, Timeout(40_000)]
  public async Task TestAnotherWindowPlaysWithTheSameMatches() {
    var (path, before) = (Path.Combine(Directory.CreateTempSubdirectory("openpolytopia-window-").FullName, "home.db"), HomeServer.FilePath);
    HomeServer.FilePath = path;
    try {
      using (var other = HomeServer.TakeKey(path)) {
        other.ShouldNotBeNull();
        HomeServer.TakeKey(path).ShouldBeNull("There is one key");
        var asking = HomeServer.OpenAsync();
        await Task.Delay(150);
        asking.IsCompleted.ShouldBeFalse("The other window is still opening");
        HomeServer.WriteOnTheDoor(path, 4242);
        (await asking).ShouldBe(4242);
        File.Exists(path).ShouldBeFalse("Nobody else touches the matches");
      }
      // The other window closes: now the matches are here.
      (await HomeServer.OpenAsync()).ShouldNotBe(4242);
      HomeServer.TakeKey(path).ShouldBeNull();
      File.Exists(path).ShouldBeTrue();
    }
    finally {
      HomeServer.Close();
      HomeServer.FilePath = before;
    }
  }

  private static bool Ask(NetworkNode network) {
    if (Engine.GetProcessFrames() % 30 == 0) network.RefreshMyGames();
    return false;
  }
}
