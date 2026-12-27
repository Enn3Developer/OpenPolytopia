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
using static SoundManager;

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

  private static object? Untold(MatchScreen game) => typeof(MatchScreen).GetField("_untold", ANY)!.GetValue(game);

  private MatchScreen Open(Node host) {
    var game = GD.Load<PackedScene>("res://src/Screens/MatchScreen.tscn").Instantiate<MatchScreen>();
    host.AddChild(game);
    Untold(game).ShouldNotBeNull("There is something to see");
    return game;
  }

  /// <summary>Clara, who has an account on a server that says whatever is needed.</summary>
  private async Task WithClaraAsync(Func<FakeServer, Func<IPacket[], Task>, Node, Task> test) {
    using var eyes = new EyesClosed();
    using var server = new FakeServer();
    using var fresh = new FreshStart();
    var host = new Node3D();
    TestScene.AddChild(host);
    host.AddChild(new NetworkNode { AutoConnect = false });
    async Task SendAsync(IPacket[] packets) {
      foreach (var packet in packets) await server.SendAsync(packet);
    }
    try {
      await fresh.LoginAsync(TestScene, server.Address);
      await test(server, SendAsync, host);
    }
    finally {
      host.QueueFree();
      for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
  }

  /// <returns>The moment that the board shows when there is nothing left to tell.</returns>
  private async Task<(uint Turn, uint Current)> TellTwoStoriesAsync(bool skips) {
    var shown = (0u, 0u);
    await WithClaraAsync(async (server, send, host) => {
      await send([new MissedPacket { GameId = MATCH, Count = 7 }, State(5, 1), Starts(5, 2),
        .. Enumerable.Range(0, 6).Select(i => new ChatMessagePacket { GameId = MATCH, SenderId = 2, SenderName = "Dario", Text = $"Hello {i}" }), State(5, 2)]);
      await Until(() => Session.Current.Match.State is { CurrentPlayer: 2 }, "The match is there");
      var game = Open(host);

      server.HangUp();
      await Until(() => server.Take<JoinGamePacket>() != null, "The game asks for the match again as soon as it can");
      Untold(game).ShouldNotBeNull("It isn't over yet");
      await send([new MissedPacket { GameId = MATCH, Count = 1 }, State(5, 2), Starts(6, 1), State(6, 1)]);
      await Until(() => Session.Current.Match.State is { Turn: 6 }, "It's her turn now");
      if (skips) typeof(MatchScreen).GetMethod("SkipNews", ANY)!.Invoke(game, []);
      await Until(() => {
        // What matters is how it ends: the rest is told in a hurry.
        typeof(MatchScreen).GetField("_pace", ANY)!.SetValue(game, 0.05);
        return Untold(game) == null;
      }, "Everything has been told");
      var state = (ClientGameState)typeof(MatchScreen).GetField("_state", ANY)!.GetValue(game)!;
      shown = (state.Turn, state.CurrentPlayerId);
    });
    return shown;
  }

  [Test, Timeout(60_000)]
  public async Task TestSkippingEndsInThePresent() => (await TellTwoStoriesAsync(skips: true)).ShouldBe((6u, 1u));

  [Test, Timeout(60_000)]
  public async Task TestWaitingEndsInThePresentToo() => (await TellTwoStoriesAsync(skips: false)).ShouldBe((6u, 1u));

  /// <summary>What has happened a while ago sounds like what happens now, and once is enough.</summary>
  [Test, Timeout(40_000)]
  public async Task TestNewsAreHeardWhenTheyAreTold() => await WithClaraAsync(async (_, send, host) => {
    var players = SoundManager.Instance.ShouldNotBeNull().GetChildren().OfType<AudioStreamPlayer>().ToList();
    var takes = Enumerable.Range(0, TakesOf(SoundClip.Tech)).Select(take => PathOf(SoundClip.Tech, take)).ToList();
    int Learned() => players.Count(player => takes.Contains(player.Stream?.ResourcePath ?? ""));
    void Hush() {
      foreach (var player in players) player.Stream = null;
    }
    TechResearchedPacket Learns(string what) => new() { GameId = MATCH, PlayerId = 2, TechId = what };
    await send([new MissedPacket { GameId = MATCH, Count = 1 }, State(5, 2), Learns("riding"), State(5, 2)]);
    await Until(() => Session.Current.Match.State != null, "The match is there");
    Hush();
    var game = Open(host);
    Learned().ShouldBe(0, "Nothing has been told yet");
    await Until(() => Untold(game) == null, "Everything has been told");
    Learned().ShouldBe(1);
    Hush();
    await send([Learns("hunting")]);
    await Until(() => Learned() > 0, "Now it happens in front of her");
    Learned().ShouldBe(1);
  });
}
