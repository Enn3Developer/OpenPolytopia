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

/// <summary>Clara, Dario and a bot around the same computer: when the lid falls, and who can take it away.</summary>
public class PassingTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);
  private static T Of<T>(object from, string field) => (T)from.GetType().GetField(field, ANY)!.GetValue(from)!;
  private static void PressEnter(BoxLid lid) => lid._Input(new InputEventKey { Keycode = Key.Enter, Pressed = true });
  private Task UntilReadyAsync(BoxLid lid) => Until(() => lid.IsDown && !Of<Button>(lid, "_ready").Disabled, "Somebody has to be able to sit down");

  /// <summary>Plays from Clara's first turn, in a home of its own.</summary>
  private async Task AtTheTableAsync(Func<MatchScreen, BoxLid, ulong, Task> play) {
    using var eyes = new EyesClosed();
    using var fresh = new FreshStart();
    var network = fresh.Session;
    var host = new Node3D();
    TestScene.AddChild(host);
    host.AddChild(new NetworkNode { AutoConnect = false });
    try {
      await fresh.StayHomeAsync(TestScene);
      var table = 0ul;
      network.News.On<CreateLobbyResponsePacket>(answer => table = answer.LobbyId);
      network.CreateLobby(new CreateLobbyPacket { MaxPlayers = 3, WorldSize = 11, TimerMode = 2 });
      await Until(() => table != 0, "The table has to be set");
      network.SeatFriend(table, "Dario");
      await Until(() => network.Lobbies.Any(l => l.Id == table && l.PlayersCount == 2), "Dario sits down");
      network.AddBot(table, 2);
      await Until(() => network.Lobbies.Any(l => l.Id == table && l.PlayersCount == 3), "And a bot");
      network.StartLobby(table);
      await Until(() => network.Match.Id == table, "The match has to start");
      var game = GD.Load<PackedScene>("res://src/Screens/MatchScreen.tscn").Instantiate<MatchScreen>();
      host.AddChild(game);
      var lid = Of<BoxLid>(game, "_lid");
      lid.IsDown.ShouldBeTrue("It opens with the lid on");
      await UntilReadyAsync(lid);
      PressEnter(lid);
      lid.IsDown.ShouldBeFalse("It's Clara, and she takes it away");
      await play(game, lid, table);
    }
    finally {
      host.QueueFree();
      for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
  }

  /// <summary>Whoever has just ended a turn with the Enter key may press it once more.</summary>
  [Test, Timeout(60_000)]
  public async Task TestOneKeyTooManyDoesNotSeatAFriend() => await AtTheTableAsync(async (game, lid, match) => {
    var seated = 0;
    Session.Current.News.On<SatDownPacket>(_ => {
      seated++;
      // The match would start over in a scene of its own, but here there is no room for another one.
      typeof(MatchScreen).GetField("_passing", ANY)!.SetValue(game, false);
    });
    Session.Current.EndTurn(match, 1);
    await Until(() => lid.IsDown, "It's Dario's turn");
    PressEnter(lid);
    await UntilReadyAsync(lid);
    seated.ShouldBe(0, "The lid hadn't even landed");
    PressEnter(lid);
    await Until(() => seated == 1, "Now it's him");
    Session.Current.AccountName.ShouldBe("Dario");
  });

  [Test, Timeout(60_000)]
  public async Task TestTheLidFallsAlsoWhenSomebodyGivesUp() => await AtTheTableAsync(async (game, lid, match) => {
    Session.Current.ResignGame(match);
    await Until(() => Of<ClientGameState>(game, "_state").CurrentPlayerId == 2, "It's Dario's turn");
    await Until(() => lid.IsDown, "And he has to get it");
  });
}
