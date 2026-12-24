namespace OpenPolytopia;

using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>The connection goes away while somebody is looking at what they have missed, and comes back with more.</summary>
public class CatchingUpTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
  private const ulong MATCH = 7;

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);

  private static GameStatePacket State(uint turn, uint current) => new() {
    Result = GameActionResult.Ok, GameId = MATCH, WorldSize = 11, Turn = turn, CurrentPlayer = current, Tiles = new ulong[121], Troops = new uint[121],
    Players = [.. Enumerable.Range(1, 2).Select(i => new GamePlayerData { PlayerId = (uint)i, AccountId = (uint)i, Name = i == 1 ? "Clara" : "Dario", Tribe = (uint)i, Alive = true })],
  };
  private static TurnStartedPacket Starts(uint turn, uint player) => new() { GameId = MATCH, Turn = turn, PlayerId = player };

  /// <returns>The moment that the board shows when there is nothing left to tell.</returns>
  private async Task<(uint Turn, uint Current)> TellTwoStoriesAsync(bool skips) {
    using var server = new FakeServer();
    var profiles = Profiles.FilePath;
    Profiles.FilePath = "user://catching_up_test.cfg";
    var host = new Node3D();
    TestScene.AddChild(host);
    var network = new NetworkNode { AutoConnect = false };
    host.AddChild(network);
    async Task SendAsync(params IPacket[] packets) {
      foreach (var packet in packets) await server.SendAsync(packet);
    }
    try {
      network.ConnectTo(server.Address);
      network.Login("Clara", "wooden-meeple-42");
      await Until(() => network.Authenticated, "She gets in");
      await SendAsync([new MissedPacket { GameId = MATCH, Count = 7 }, State(5, 1), Starts(5, 2),
        .. Enumerable.Range(0, 6).Select(i => new ChatMessagePacket { GameId = MATCH, SenderId = 2, SenderName = "Dario", Text = $"Hello {i}" }), State(5, 2)]);
      await Until(() => network.ActiveGameState is { CurrentPlayer: 2 }, "The match is there");
      var game = GD.Load<PackedScene>("res://src/PolyGame.tscn").Instantiate<PolyGame>();
      host.AddChild(game);
      bool IsCatchingUp() => typeof(PolyGame).GetField("_untold", ANY)!.GetValue(game) != null;
      IsCatchingUp().ShouldBeTrue("There is something to see");

      ((IDisposable)typeof(NetworkNode).GetField("_connection", ANY)!.GetValue(null)!).Dispose();
      await Until(() => server.Take<JoinGamePacket>() != null, "The game asks for the match again as soon as it can");
      IsCatchingUp().ShouldBeTrue("It isn't over yet");
      await SendAsync(new MissedPacket { GameId = MATCH, Count = 1 }, State(5, 2), Starts(6, 1), State(6, 1));
      await Until(() => NetworkNode.Instance!.ActiveGameState is { Turn: 6 }, "It's her turn now");
      if (skips) typeof(PolyGame).GetMethod("SkipNews", ANY)!.Invoke(game, []);
      await Until(() => !IsCatchingUp(), "Everything has been told");
      var state = (ClientGameState)typeof(PolyGame).GetField("_state", ANY)!.GetValue(game)!;
      return (state.Turn, state.CurrentPlayerId);
    }
    finally {
      NetworkNode.Instance?.Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      host.QueueFree();
      Profiles.FilePath = profiles;
      for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
  }

  [Test, Timeout(60_000)]
  public async Task TestSkippingEndsInThePresent() => (await TellTwoStoriesAsync(skips: true)).ShouldBe((6u, 1u));

  [Test, Timeout(60_000)]
  public async Task TestWaitingEndsInThePresentToo() => (await TellTwoStoriesAsync(skips: false)).ShouldBe((6u, 1u));
}
