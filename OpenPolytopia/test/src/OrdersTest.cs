namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>From what the player wants to what the server is told: nothing gets lost on the way, and nothing is said twice.</summary>
public class OrdersTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
  private const ulong MATCH = 78;
  private static readonly Vector2I _unit = new(5, 5), _crop = new(4, 6);

  // The queue ----------------------------------------------------------------------------------------------------------

  [Test]
  public void TestOneAfterTheOther() {
    var (orders, sent, pointless) = (new Orders(), new List<string>(), new List<(string, GameActionResult)>());
    var isTaken = false;
    orders.OnPointless += (order, why) => pointless.Add((order.About, why));
    bool Give(string what, Func<GameActionResult>? check = null) => orders.Give(new Order(what, () => sent.Add(what)) { Check = check ?? (() => GameActionResult.Ok) });
    void Done() {
      orders.Answer(isAccepted: true);
      orders.Finish().ShouldBeTrue();
      orders.GoOn();
    }

    Give("a").ShouldBeTrue();
    Give("a").ShouldBeFalse("It's on its way");
    Give("b").ShouldBeTrue();
    Give("b").ShouldBeFalse("It's in the queue");
    Give("c", () => isTaken ? GameActionResult.TileOccupied : GameActionResult.Ok).ShouldBeTrue();
    Give("d").ShouldBeTrue();
    (sent.Count, orders.IsBusy).ShouldBe((1, true));
    orders.Finish().ShouldBeFalse("Somebody else has done something: the server hasn't answered yet");
    orders.Answer(isAccepted: true);
    orders.Finish().ShouldBeTrue();
    orders.All.Select(order => order.About).ShouldBe(["b", "c", "d"], "They are still there while everybody looks at what has happened");
    orders.GoOn().ShouldBeFalse();
    sent.ShouldBe(["a", "b"]);
    Give("a").ShouldBeTrue("That was another time");
    isTaken = true;
    Done();
    sent.ShouldBe(["a", "b", "d"]);
    pointless.ShouldBe([("c", GameActionResult.TileOccupied)]);
    Done();
    Done();
    (sent.Count, orders.IsBusy, orders.All.Count()).ShouldBe((4, false, 0));

    // A no is a no to everything that was counting on it.
    Give("e");
    Give("f");
    orders.Answer(isAccepted: false);
    orders.GoOn();
    (sent.Count, orders.IsBusy).ShouldBe((5, false));
    // An answer to nobody.
    orders.Answer(isAccepted: true);
    orders.Finish().ShouldBeFalse();
  }

  // The match ------------------------------------------------------------------------------------------------------------

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);
  private async Task<T> Expect<T>(FakeServer server) where T : class, IPacket {
    T? packet = null;
    await Until(() => (packet = server.Take<T>()) != null, $"Nobody has sent a {typeof(T).Name}");
    return packet!;
  }
  /// <summary>Whether the game has kept something to itself: what it sends after that has arrived already.</summary>
  private async Task<bool> Nobody<T>(FakeServer server) where T : class, IPacket {
    NetworkNode.Instance!.SendChatMessage(MATCH, "So far");
    await Expect<ChatMessagePacket>(server);
    return server.Take<T>() == null;
  }

  private sealed class Seat(MatchScreen game, FakeServer server) {
    public T Of<T>(string field) => (T)typeof(MatchScreen).GetField(field, ANY)!.GetValue(game)!;
    public ClientGameState State => Of<ClientGameState>("_state");
    public GameHud Hud => Of<GameHud>("_hud");
    public Button Token => (Button)typeof(GameHud).GetField("_endTurnButton", ANY)!.GetValue(Hud)!;
    public (string, bool) Says => (Token.Text, Token.Disabled);
    public void Do(string method, params object?[] with) => typeof(MatchScreen).GetMethod(method, ANY)!.Invoke(game, with);
    public void Build() => ((Action<Vector2I, BuildingType>)typeof(GameHud).GetField("OnBuildPressed", ANY)!.GetValue(Hud)!)(_crop, BuildingType.Farm);

    private GameUpdate Change(params (Vector2I At, uint Troop)[] tiles) => new() {
      Tiles = [.. tiles.Select(tile => new TileUpdate { Index = State.Grid.GridPositionToIndex(tile.At), Tile = State.Grid[tile.At].Raw, Troop = tile.Troop })], Players = [.. State.Players]
    };
    /// <summary>The unit goes, and there it's done.</summary>
    public async Task MovesAsync(Vector2I from, Vector2I to, bool isDone = true) {
      var unit = State.Troops[from];
      if (isDone) (unit.Moved, unit.Attacked) = (true, true);
      await server.SendAsync(new MoveTroopResponsePacket { Result = GameActionResult.Ok });
      await server.SendAsync(new TroopMovedPacket { GameId = MATCH, PlayerId = 1, From = from, To = to, Update = Change((from, 0), (to, unit.Raw)) });
    }
    public async Task BuildsAsync() {
      await server.SendAsync(new BuildResponsePacket { Result = GameActionResult.Ok });
      await server.SendAsync(new BuildingBuiltPacket { GameId = MATCH, PlayerId = 1, Position = _crop, Building = (uint)BuildingType.Farm, Update = Change() });
    }
    public Task PassesAsync(uint turn, uint player) => server.SendAsync(new TurnStartedPacket { GameId = MATCH, Turn = turn, PlayerId = player, Update = Change() });
  }

  /// <summary>Clara is sitting in front of a match, and it's her turn.</summary>
  private async Task PlayAsync(Func<Seat, FakeServer, Task> play) {
    using var eyes = new EyesClosed();
    using var server = new FakeServer();
    var profiles = Profiles.FilePath;
    Profiles.FilePath = "user://orders_test.cfg";
    var host = new Node3D();
    TestScene.AddChild(host);
    var network = new NetworkNode { AutoConnect = false };
    host.AddChild(network);
    try {
      network.ConnectTo(server.Address);
      network.Login("Clara", "wooden-meeple-42");
      await Until(() => network.Authenticated, "She gets in");
      await server.SendAsync(ClicksTest.Match(account: 1));
      await Until(() => network.ActiveGameState != null, "The match is there");
      var game = GD.Load<PackedScene>("res://src/Screens/MatchScreen.tscn").Instantiate<MatchScreen>();
      host.AddChild(game);
      var seat = new Seat(game, server);
      await Until(() => seat.Says == ("End Turn", false), "It's her turn");
      await play(seat, server);
    }
    finally {
      (NetworkNode.Instance ?? network).Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      host.QueueFree();
      DirAccess.RemoveAbsolute(Profiles.FilePath);
      Profiles.FilePath = profiles;
      for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
  }

  /// <summary>The last things of a turn come one right after the other, and the server is far away.</summary>
  [Test, Timeout(60_000)]
  public async Task TestNobodyWaitsForTheServerBeforeTheTurnEnds() => await PlayAsync(async (seat, server) => {
    var there = _unit + Vector2I.Right;
    seat.Do("Move", _unit, there);
    seat.Hud.UnitsUnderWay.ShouldBe(1);
    seat.Build();
    seat.Build();
    seat.Hud.PressEndTurn();
    seat.Says.ShouldBe(("Waiting...", true), "She has passed the token on, and she can see it");
    seat.Do("Move", _unit, _unit + Vector2I.Up);
    (await Expect<MoveTroopPacket>(server)).To.ShouldBe(there);
    (await Nobody<BuildPacket>(server)).ShouldBeTrue("One after the other");
    await seat.MovesAsync(_unit, there);
    (await Expect<BuildPacket>(server)).Position.ShouldBe(_crop);
    (await Nobody<EndTurnPacket>(server)).ShouldBeTrue("The farm comes first");
    await seat.BuildsAsync();
    (await Expect<EndTurnPacket>(server)).ExpectedTurn.ShouldBe(5u);
    (await Nobody<BuildPacket>(server)).ShouldBeTrue("One farm is enough");
    server.Take<MoveTroopPacket>().ShouldBeNull("After the end of the turn nobody moves");
    seat.Says.ShouldBe(("Waiting...", true), "Nothing has changed about that");
    await server.SendAsync(new EndTurnResponsePacket { Result = GameActionResult.Ok });
    await seat.PassesAsync(5, 2);
    await Until(() => !seat.State.IsMyTurn, "Now it's Bob");
    seat.Of<Orders>("_orders").IsBusy.ShouldBeFalse();
    await seat.PassesAsync(6, 1);
    await Until(() => seat.Says == ("End Turn", false), "And now it's her again");
  });

  /// <summary>The last unit gets where it was sent, and there it could still hit somebody: that deserves a question.</summary>
  [Test, Timeout(60_000)]
  public async Task TestWhoeverCanStillDoSomethingIsNotForgotten() => await PlayAsync(async (seat, server) => {
    seat.Do("Move", _unit, _unit + Vector2I.Right);
    seat.Hud.PressEndTurn();
    await Expect<MoveTroopPacket>(server);
    await seat.MovesAsync(_unit, _unit + Vector2I.Right, isDone: false);
    await Until(() => seat.Says == ("Confirm End?", false), "It could still go somewhere");
    (await Nobody<EndTurnPacket>(server)).ShouldBeTrue();
    seat.Hud.PressEndTurn();
    await Expect<EndTurnPacket>(server);
    // Whoever is sure from the beginning is only asked once.
    await server.SendAsync(new EndTurnResponsePacket { Result = GameActionResult.InvalidParameters });
    await Until(() => seat.Says == ("End Turn", false), "The server doesn't want that");
    seat.Do("Move", _unit + Vector2I.Right, _unit);
    await Expect<MoveTroopPacket>(server);
    seat.Hud.AskToEndTurn();
    seat.Hud.PressEndTurn();
    await seat.MovesAsync(_unit + Vector2I.Right, _unit, isDone: false);
    await Expect<EndTurnPacket>(server);
  });

  /// <summary>Whoever has given the next orders was counting on this one.</summary>
  [Test, Timeout(60_000)]
  public async Task TestANoTakesTheRestAlong() => await PlayAsync(async (seat, server) => {
    seat.Do("Move", _unit, _unit + Vector2I.Right);
    seat.Build();
    seat.Hud.PressEndTurn();
    await Expect<MoveTroopPacket>(server);
    await server.SendAsync(new MoveTroopResponsePacket { Result = GameActionResult.HiddenEnemy });
    await Until(() => seat.Says == ("End Turn", false), "It's still her turn");
    (await Nobody<BuildPacket>(server)).ShouldBeTrue();
    server.Take<EndTurnPacket>().ShouldBeNull();
    server.Take<JoinGamePacket>().ShouldBeNull("Somebody in the fog is no reason to begin from the beginning");
    // This one the rules had allowed here. Then the board isn't as it should be.
    seat.Build();
    await Expect<BuildPacket>(server);
    await server.SendAsync(new BuildResponsePacket { Result = GameActionResult.TileNotOwned });
    (await Expect<JoinGamePacket>(server)).GameId.ShouldBe(MATCH);
  });

  /// <summary>She has pressed the button and gone to make some tea. The line breaks in that very moment.</summary>
  [Test, Timeout(60_000)]
  public async Task TestTheTurnEndsEvenIfTheLineBreaks() => await PlayAsync(async (seat, server) => {
    void Break() => ((IDisposable)typeof(NetworkNode).GetField("_connection", ANY)!.GetValue(null)!).Dispose();
    seat.Hud.AskToEndTurn();
    seat.Hud.PressEndTurn();
    await Expect<EndTurnPacket>(server);
    Break();
    await Expect<JoinGamePacket>(server);
    (await Nobody<EndTurnPacket>(server)).ShouldBeTrue("Maybe it has ended already");
    await server.SendAsync(ClicksTest.Match(account: 1));
    (await Expect<EndTurnPacket>(server)).ExpectedTurn.ShouldBe(5u);

    // It had ended: nobody ends the next one.
    Break();
    await Until(() => server.Take<JoinGamePacket>() != null, "She comes back");
    var next = ClicksTest.Match(account: 1);
    next.Turn = 6;
    await server.SendAsync(next);
    await Until(() => seat.State.Turn == 6 && seat.Says == ("End Turn", false), "It's another turn");
    (await Nobody<EndTurnPacket>(server)).ShouldBeTrue();

    // As long as there is no line the button doesn't pretend.
    typeof(NetworkNode).GetField("_authenticated", ANY)!.SetValue(null, false);
    await Until(() => seat.Token.Disabled && seat.Token.Text != "End Turn", "Nobody can hear her");
    typeof(NetworkNode).GetField("_authenticated", ANY)!.SetValue(null, true);
    await Until(() => seat.Says == ("End Turn", false), "Now they can");
  });

  /// <summary>Whatever the reason: whoever waits for somebody who is waiting for them would wait forever.</summary>
  [Test, Timeout(60_000)]
  public async Task TestABoardThatIsBehindCatchesUp() => await PlayAsync(async (seat, server) => {
    Task SayAsync(uint turn, uint player, bool isThere = true, ulong match = MATCH) => server.SendAsync(new PulseResponsePacket { GameId = match, IsThere = isThere, Turn = turn, CurrentPlayer = player });
    await SayAsync(5, 1);
    await SayAsync(9, 2, match: MATCH + 1);
    (await Nobody<JoinGamePacket>(server)).ShouldBeTrue("Everything is as it should be");
    await seat.PassesAsync(5, 2);
    await SayAsync(6, 1);
    await Expect<JoinGamePacket>(server);
    await SayAsync(6, 1);
    (await Nobody<JoinGamePacket>(server)).ShouldBeTrue("Once is enough");
    var now = ClicksTest.Match(account: 1);
    now.Turn = 6;
    await server.SendAsync(now);
    await Until(() => seat.State.Turn == 6 && seat.Says == ("End Turn", false), "It's her turn, and has been for a while");
    // The server doesn't even know that she is looking.
    void LetItRest() => typeof(NetworkNode).GetField("_nextRepair", ANY)!.SetValue(null, 0ul);
    LetItRest();
    await SayAsync(0, 0, isThere: false);
    await Expect<JoinGamePacket>(server);

    // One order gets lost, and nobody ever says a word about it. The ones behind it don't wait forever.
    LetItRest();
    seat.Build();
    await Expect<BuildPacket>(server);
    seat.Hud.PressEndTurn();
    typeof(Orders).GetField("_sentAt", ANY)!.SetValue(seat.Of<Orders>("_orders"), Time.GetTicksMsec() - 10_000);
    await Expect<JoinGamePacket>(server);
    await Until(() => !seat.Of<Orders>("_orders").IsBusy && !seat.Token.Disabled, "She can go on");
  });

  /// <summary>
  /// When a match opens, the scene that has asked for it goes away at once. Whatever comes right after that is for the next one: lost news are
  /// how somebody waits for others who are waiting for them.
  /// </summary>
  [Test, Timeout(60_000)]
  public async Task TestNewsRightBehindTheMatchAreNotLost() {
    using var server = new FakeServer();
    var profiles = Profiles.FilePath;
    Profiles.FilePath = "user://orders_test.cfg";
    var (lobby, match) = (new Node(), new Node());
    var (first, second) = (new NetworkNode { AutoConnect = false }, new NetworkNode { AutoConnect = false });
    lobby.AddChild(first);
    match.AddChild(second);
    TestScene.AddChild(lobby);
    var turns = new List<uint>();
    try {
      first.ConnectTo(server.Address);
      first.Login("Clara", "wooden-meeple-42");
      await Until(() => first.Authenticated, "She gets in");
      first.OnGameState += _ => TestScene.RemoveChild(lobby);
      second.OnTurnStarted += news => turns.Add(news.Turn);
      List<byte> together = [];
      PacketProtocol.FramePacket(ClicksTest.Match(account: 1), together);
      for (var turn = 6u; turn < 9; turn++) PacketProtocol.FramePacket(new TurnStartedPacket { GameId = MATCH, Turn = turn, PlayerId = 1 }, together);
      await ((NetworkConnection)typeof(FakeServer).GetField("_guest", ANY)!.GetValue(server)!).SendFrameAsync(together.ToArray());
      await Until(() => !lobby.IsInsideTree(), "The match opens");
      for (var i = 0; i < 3; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
      TestScene.AddChild(match);
      await Until(() => turns.Count == 3, "Somebody has listened to them who doesn't care");
      turns.ShouldBe([6u, 7u, 8u]);
    }
    finally {
      (NetworkNode.Instance ?? second).Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      lobby.QueueFree();
      match.QueueFree();
      DirAccess.RemoveAbsolute(Profiles.FilePath);
      Profiles.FilePath = profiles;
    }
  }
}
