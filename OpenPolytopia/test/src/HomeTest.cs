namespace OpenPolytopia;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>Playing on this computer: a real server inside the game, with a real database.</summary>
public class HomeTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Static;

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);
  /// <summary>Whoever has been thrown away is only gone when the frame is over.</summary>
  private async Task FinishFrameAsync() {
    for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
  }

  /// <summary>Plays in a home of its own, and leaves everything as it was. Tests have to be async themselves: nobody waits for the others.</summary>
  private async Task AtHomeAsync(Func<NetworkNode, Task> play) {
    using var eyes = new EyesClosed();
    var (profiles, database, sets) = (Profiles.FilePath, HomeServer.FilePath, MySet.FilePath);
    var folder = Directory.CreateTempSubdirectory("openpolytopia-home-").FullName;
    (Profiles.FilePath, HomeServer.FilePath, MySet.FilePath) = (Path.Combine(folder, "profiles.cfg"), Path.Combine(folder, "home.db"), Path.Combine(folder, "sets.cfg"));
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
      (Profiles.FilePath, HomeServer.FilePath, MySet.FilePath) = (profiles, database, sets);
      MySet.Leave();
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
    network.TakeMissed(network.ActiveGameState!).ShouldBeNull("She has just come");
    network.EndTurn(table, 1);
    network.SitDown(table, 2);
    await Until(() => network.ActiveGameState != hers, "Dario sees the match");
    (network.PlayerId != clara, network.AccountName, network.ActiveGameState!.CurrentPlayer).ShouldBe((true, "Dario", 2u));
    var missed = network.TakeMissed(network.ActiveGameState!).ShouldNotBeNull("It began without him");
    (missed.Then!.CurrentPlayer, missed.News.Count).ShouldBe((1u, 1));
    network.TakeMissed(network.ActiveGameState!).ShouldBeNull("Once is enough");
    network.SitBack();
    (network.PlayerId, network.AccountName).ShouldBe((clara, "Clara"));
  });

  /// <summary>Whoever only comes over to play has pieces of their own, too, and the ones of the owner stay as they are.</summary>
  [Test, Timeout(40_000)]
  public async Task TestAFriendPaintsTheirOwnPieces() => await AtHomeAsync(async network => {
    MySet.Paint(new Kit { Paint = 5, Symbol = CrestSymbol.Fox });
    var hers = MySet.Kit;
    var table = await SetTableAsync(network, 2);
    network.SeatFriend(table, "Dario");
    await Until(() => network.Lobbies.Any(l => l.Id == table && l.PlayersCount == 2), "Dario sits down");
    network.StartLobby(table);
    await Until(() => network.ActiveGameId == table, "The match has to start");
    Kit KitOnTheBoard(uint player) => network.ActiveGameState!.Players.Single(p => p.PlayerId == player).Kit;
    KitOnTheBoard(1).ShouldBe(hers);

    var seen = network.ActiveGameState!;
    network.SitDown(table, 2);
    await Until(() => network.ActiveGameState != seen, "Dario sees the match");
    MySet.Kit.ShouldBe(default, "He has never painted anything, and hers isn't his");
    MySet.Paint(new Kit { Paint = 9, Stand = StandWood.Ebony });
    network.SitBack();
    await Until(() => MySet.Kit == hers, "Clara finds hers as she has left it");

    seen = network.ActiveGameState!;
    network.SitDown(table, 2);
    await Until(() => network.ActiveGameState != seen && MySet.Kit.Stand == StandWood.Ebony, "And Dario finds his");
    (KitOnTheBoard(1), KitOnTheBoard(2).Stand).ShouldBe((hers, StandWood.Ebony), "Their server has kept them apart, too");
  });

  /// <summary>A computer that sleeps loses the connection: whoever was sitting in front of it has to find everything as it was.</summary>
  [Test, Timeout(60_000)]
  public async Task TestTheComputerSleepsDuringTheTurnOfAFriend() => await AtHomeAsync(async network => {
    var table = await SetTableAsync(network, 2);
    network.SeatFriend(table, "Dario");
    await Until(() => network.Lobbies.Any(l => l.Id == table && l.PlayersCount == 2), "Dario sits down");
    network.StartLobby(table);
    await Until(() => network.ActiveGameId == table, "The match has to start");
    var hers = network.ActiveGameState!;
    network.EndTurn(table, 1);
    network.SitDown(table, 2);
    await Until(() => network.ActiveGameState != hers, "Dario sees the match");
    network.TakeMissed(network.ActiveGameState!);
    NetworkNode.JustSatDown = true;
    var game = GD.Load<PackedScene>("res://src/PolyGame.tscn").Instantiate<PolyGame>();
    TestScene.AddChild(game);
    try {
      var now = NetworkNode.Instance!;
      FieldInfo Field(string name) => typeof(PolyGame).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!;
      var (state, lid) = ((ClientGameState)Field("_state").GetValue(game)!, (BoxLid)Field("_lid").GetValue(game)!);
      await Until(() => !lid.IsDown, "He takes the lid away");
      state.MyPlayerId.ShouldBe(2u);

      var seated = new System.Collections.Generic.List<string>();
      // The match would start over in a scene of its own, but here there is no room for another one.
      now.OnSatDown += _ => {
        seated.Add(now.AccountName);
        Field("_passing").SetValue(game, false);
      };
      var seen = now.ActiveGameState;
      ((IDisposable)typeof(NetworkNode).GetField("_connection", ANY)!.GetValue(null)!).Dispose();
      await Until(() => !now.Authenticated, "The connection is gone");
      await Until(() => now.Authenticated && seated.Count > 0 && now.ActiveGameState != seen, "It comes back by itself, for the one who was playing");
      seated.ShouldBe(["Dario"]);
      state.MyPlayerId.ShouldBe(2u, "Nobody else's land is ever on the board");
    }
    finally {
      NetworkNode.Instance?.Leave();
      game.QueueFree();
      await FinishFrameAsync();
    }
  });

  /// <summary>Among people somebody has to keep the time, also when the last table was at home or somebody has changed the file.</summary>
  [Test, Timeout(60_000)]
  public async Task TestOnlyAtHomeAMatchCanDoWithoutAClock() {
    using var server = new GameServer(0, "127.0.0.1", Path.Combine(Directory.CreateTempSubdirectory("openpolytopia-online-").FullName, "server.db"));
    // On threads of its own, like in the game: a new scene can keep this one busy for a while, and nobody would answer.
    var serving = Task.Run(server.RunAsync);
    var (profiles, settings) = (Profiles.FilePath, Settings.Instance!);
    Profiles.FilePath = "user://clock_test.cfg";
    var before = settings.AtHome;
    await FinishFrameAsync();
    var host = new Node3D();
    TestScene.AddChild(host);
    var network = new NetworkNode { AutoConnect = false };
    host.AddChild(network);
    try {
      network.ConnectTo(new ServerAddress("127.0.0.1", await server.Listening));
      network.Register("Clara", "wooden-meeple-42");
      await Until(() => network.Authenticated, "She has an account");
      settings.AtHome = false;
      var usual = settings.Table;
      ChangeLobbyPacket Rules(uint timer) => new() { MapType = usual.MapType, WorldSize = usual.WorldSize, MaxPlayers = usual.MaxPlayers, GameMode = usual.GameMode, TimerMode = timer, TribeDraftMode = usual.TribeDraftMode, Teams = usual.Teams, FogEnabled = usual.FogEnabled, AllowSpectators = usual.AllowSpectators };
      settings.KeepTable(Rules(2));
      settings.Table.TimerMode.ShouldBe(0u);
      settings.AtHome = true;
      settings.Table.TimerMode.ShouldBe(2u);

      var lobby = new Lobby();
      host.AddChild(lobby);
      typeof(Lobby).GetMethod("SetTable", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(lobby, [new LobbyData { WorldSize = 11, MaxPlayers = 2, TimerMode = 2 }]);
      await Until(() => network.Lobbies.Count == 1, "Another try at the match of the day is a table with a clock");
      network.Lobbies[0].TimerMode.ShouldBe(0u);
      var clock = (OptionButton)typeof(Lobby).GetField("_timerButton", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(lobby)!;
      await Until(() => clock.IsVisibleInTree(), "She can change the rules");
      Enumerable.Range(0, clock.ItemCount).Select(clock.GetItemText).ShouldBe(["Live", "24 hours each"]);
      settings.KeepTable(Rules(usual.TimerMode));
    }
    finally {
      settings.AtHome = before;
      network.Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      host.QueueFree();
      Profiles.FilePath = profiles;
      server.Stop();
      await serving;
    }
  }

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
