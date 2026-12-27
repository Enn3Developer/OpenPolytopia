namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>Who is called when it's their turn. Clara has the whole game, Bob only a connection, and the server is a real one.</summary>
public class CallsTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
  private const string PASSWORD = "wooden-meeple-42";

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);

  private sealed class Guest(int port) : IDisposable {
    private readonly ClientConnection _line = new("127.0.0.1", port);
    private readonly List<IPacket> _heard = [];

    public Task ConnectAsync() => _line.ConnectAsync();
    public Task SendAsync(IPacket packet) => _line.SendPacketAsync(packet);
    public bool Has<T>(Func<T, bool>? which = null) where T : IPacket {
      while (_line.IncomingPackets.TryDequeue(out var packet)) _heard.Add(packet);
      return _heard.OfType<T>().Any(packet => which == null || which(packet));
    }
    public T Last<T>() where T : IPacket => _heard.OfType<T>().Last();
    public void Dispose() => _line.Dispose();
  }

  private async Task OnlineAsync(Func<NetworkNode, Guest, Node, Task> play) {
    using var eyes = new EyesClosed();
    using var server = new GameServer(0, "127.0.0.1", Path.Combine(Directory.CreateTempSubdirectory("openpolytopia-calls-").FullName, "server.db"));
    // On threads of its own, like in the game: a new scene can keep this one busy for a while, and nobody would answer.
    var serving = Task.Run(server.RunAsync);
    var profiles = Profiles.FilePath;
    Profiles.FilePath = "user://calls_test.cfg";
    var host = new Node3D();
    TestScene.AddChild(host);
    var network = new NetworkNode { AutoConnect = false };
    host.AddChild(network);
    var port = await server.Listening;
    using var bob = new Guest(port);
    try {
      network.ConnectTo(new ServerAddress("127.0.0.1", port));
      network.Register("Clara", PASSWORD);
      await Until(() => network.Authenticated, "Clara has an account");
      await bob.ConnectAsync();
      await bob.SendAsync(new HandshakePacket { Version = NetworkConstants.VERSION });
      await Until(() => bob.Has<HandshakeResponsePacket>(), "Bob is at the door");
      await bob.SendAsync(new RegisterAccountPacket { Username = "Bob", Password = PASSWORD });
      await Until(() => bob.Has<AuthenticationPacket>(answer => answer.Ok), "Bob has an account");
      await play(network, bob, host);
    }
    finally {
      (NetworkNode.Instance ?? network).Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      host.QueueFree();
      Profiles.FilePath = profiles;
      for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
      server.Stop();
      await serving;
    }
  }

  /// <summary>Clara sits down at Bob's table, and is ready.</summary>
  private async Task<ulong> SitAtBobsTableAsync(NetworkNode network, Guest bob, uint seats) {
    await bob.SendAsync(new CreateLobbyPacket { MaxPlayers = seats, WorldSize = 11, TimerMode = 0 });
    await Until(() => bob.Has<CreateLobbyResponsePacket>(answer => answer.LobbyId != 0), "Bob sets a table");
    var table = bob.Last<CreateLobbyResponsePacket>().LobbyId;
    network.JoinLobby(table, TribeType.Bardur);
    await Until(() => bob.Has<LobbyUpdatedPacket>(news => news.Lobby.Id == table && news.Lobby.PlayersCount == 2), "Clara sits down");
    network.SetReady(table, true);
    await Until(() => bob.Has<LobbyUpdatedPacket>(news => news.Lobby.Id == table && news.Lobby.Players.All(p => p.Ready || p.Name == "Bob")), "Clara is ready");
    return table;
  }

  /// <summary>Clara plays with a bot while she waits for Bob, and then Bob starts.</summary>
  [Test, Timeout(60_000)]
  public async Task TestAMatchThatStartsDoesNotTakeAnybodyAwayFromAnotherOne() => await OnlineAsync(async (network, bob, host) => {
    var theirs = await SitAtBobsTableAsync(network, bob, 2);
    var hers = 0ul;
    network.OnLobbyCreated += (_, id) => hers = id;
    network.CreateLobby(new CreateLobbyPacket { MaxPlayers = 2, WorldSize = 11, TimerMode = 0 });
    await Until(() => hers != 0, "Clara sets another table");
    network.AddBot(hers, 1);
    await Until(() => network.Lobbies.Any(l => l.Id == hers && l.PlayersCount == 2), "With a bot");
    network.StartLobby(hers);
    await Until(() => network.ActiveGameId == hers, "Her match starts");
    var name = network.Lobbies.First(l => l.Id == theirs).Name;
    var game = GD.Load<PackedScene>("res://src/PolyGame.tscn").Instantiate<PolyGame>();
    host.AddChild(game);
    var calls = 0;
    NetworkNode.Instance!.OnCalledBack += _ => calls++;
    var log = (List<(string Message, Color)>)typeof(GameHud).GetField("_activityLog", ANY)!.GetValue(typeof(PolyGame).GetField("_hud", ANY)!.GetValue(game))!;

    await bob.SendAsync(new StartLobbyPacket { LobbyId = theirs });
    await Until(() => log.Any(line => line.Message == $"{name} has started"), "She hears that they have begun");
    await Until(() => bob.Has<GameStatePacket>(match => match.GameId == theirs), "Bob sees the match");
    (NetworkNode.Instance.ActiveGameId, calls).ShouldBe((hers, 0), "It's Bob's turn, and she is still at her own match");
    await bob.SendAsync(new EndTurnPacket { GameId = theirs, ExpectedTurn = 1 });
    await Until(() => calls == 1, "Her minute has begun there: somebody has to tell her");
    NetworkNode.Instance.ActiveGameId.ShouldBe(hers);
  });

  /// <summary>Clara is in the lobby. Bob ends a turn, and in the next one he gives up.</summary>
  [Test, Timeout(60_000)]
  public async Task TestWhoGivesUpPassesTheTurnLikeEverybodyElse() => await OnlineAsync(async (network, bob, _) => {
    var table = await SitAtBobsTableAsync(network, bob, 3);
    await bob.SendAsync(new AddBotPacket { LobbyId = table, Difficulty = 1, Tribe = uint.MaxValue });
    await Until(() => bob.Has<LobbyUpdatedPacket>(news => news.Lobby.Id == table && news.Lobby.PlayersCount == 3), "And a bot");
    var calls = 0;
    network.OnCalledBack += _ => calls++;
    async Task GoToTheLobbyAsync() {
      network.CloseGame(table);
      await Until(() => network.ActiveGameId == 0, "She gets up");
    }
    await bob.SendAsync(new StartLobbyPacket { LobbyId = table });
    await Until(() => network.ActiveGameId == table, "Bob starts");
    await GoToTheLobbyAsync();
    await bob.SendAsync(new EndTurnPacket { GameId = table, ExpectedTurn = 1 });
    await Until(() => calls == 1, "Bob has ended his turn, and Clara hears about it");

    network.OpenGame(table);
    await Until(() => network.ActiveGameId == table, "She plays");
    network.EndTurn(table, 1);
    await Until(() => bob.Has<TurnStartedPacket>(turn => turn is { Turn: 2, PlayerId: 1 }), "It's Bob's turn again");
    await GoToTheLobbyAsync();
    await bob.SendAsync(new ResignGamePacket { GameId = table });
    await Until(() => calls == 2, "It's her turn again, and her clock is running");
  });
}
