namespace OpenPolytopia;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>How the people of the special editions walk: everybody in another way, and all of them get there.</summary>
public class GaitTest(Node testScene) : TestClass(testScene) {
  private const int SIZE = 16;
  private const float HURRY = 6f;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  private static readonly TribeType[] _tribes = Enum.GetValues<TribeType>();

  private static IEnumerable<(string Name, Gait Gait)> Everybody() {
    yield return ("wood", Gait.Hop);
    foreach (var tribe in _tribes) {
      yield return ($"{tribe}, on foot", Gait.OfExplorer(new Edition(tribe, true)));
      foreach (var type in (TroopType[])[TroopType.Rider, TroopType.Knight, TroopType.Giant, TroopType.Catapult]) yield return ($"{type} of {tribe}", Gait.Of(type, new Edition(tribe, true)));
    }
  }

  [Test]
  public void TestEverybodyBeginsAndEndsStandingStraight() {
    foreach (var (name, gait) in Everybody()) for (var tiles = 1; tiles <= 6; tiles++) {
      foreach (var end in (bool[])[false, true]) {
        var pose = gait.At(end ? tiles : 0f, tiles);
        pose.Along.ShouldBe(end ? 1f : 0f, 0.001f, name);
        pose.Height.ShouldBe(0f, 0.001f, name);
        pose.Turn.Length().ShouldBeLessThan(0.001f, name);
        (pose.Shape - Vector3.One).Length().ShouldBeLessThan(0.001f, name);
      }
    }
  }

  /// <summary>Two pictures that follow each other never look like two different pieces.</summary>
  [Test]
  public void TestNobodyJumpsWithoutJumping() {
    const int PICTURES = 400;
    foreach (var (name, gait) in Everybody()) for (var tiles = 1; tiles <= 3; tiles++) {
      var (before, place) = (gait.At(0f, tiles), 0f);
      for (var i = 1; i <= PICTURES * tiles; i++) {
        var way = (float)i / PICTURES;
        var pose = gait.At(way, tiles);
        var now = Math.Min((int)way, tiles - 1) + pose.Along;
        now.ShouldBeInRange(place - 0.001f, place + 0.03f, $"{name} at {way}");
        pose.Height.ShouldBeInRange(-0.001f, 2f, name);
        Mathf.Abs(pose.Height - before.Height).ShouldBeLessThan(0.07f, $"{name} at {way}");
        (pose.Turn - before.Turn).Length().ShouldBeLessThan(0.05f, $"{name} at {way}");
        pose.Shape.Y.ShouldBeInRange(0.8f, 1.2f, name);
        (before, place) = (pose, now);
      }
    }
  }

  [Test]
  public void TestEverybodyHasAnotherWay() {
    _tribes.Select(tribe => Gait.OfExplorer(new Edition(tribe, true))).ShouldBeUnique();
    foreach (var (name, gait) in Everybody()) {
      // Nobody has to wait for longer than two hops for every one, and on a long way it doesn't add up.
      gait.Over(1f).ShouldBeInRange(1f, 2.4f, name);
      (gait.Over(12f) * 12f).ShouldBeLessThan(18f, name);
    }
    foreach (var tribe in _tribes) {
      Gait.OfExplorer(tribe).ShouldBe(Gait.Hop);
      foreach (var type in Enum.GetValues<TroopType>()) Gait.Of(type, tribe).ShouldBe(Gait.Hop, "They are made of wood");
    }
    Gait.Of(TroopType.Polytaur, new Edition(TribeType.Imperius, true)).ShouldBe(Gait.Hop, "It has only changed sides");
  }

  /// <summary>Sixteen peoples on their way at the same time, each in a row of its own.</summary>
  [Test]
  public async Task TestAllOfThemGetThere() {
    using var eyes = new EyesClosed();
    var (grid, troops) = (new Grid(SIZE), new TroopManager(SIZE));
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    for (var i = 0u; i < SIZE * SIZE; i++) grid[i] = new Tile(TileKind.Field);
    static Vector2I[] WayOf(int row) => [.. Enumerable.Range(2, 4).Select(x => new Vector2I(x, row))];
    foreach (var tribe in _tribes) {
      var type = tribe switch { TribeType.Aquarion => TroopType.Mermaid, TribeType.Cymanti => TroopType.Shaman, _ => TroopType.Warrior };
      troops.SpawnTroop(WayOf((int)tribe)[^1], (uint)tribe + 1, 0, type);
    }
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 12, WorldSize = SIZE, Turn = 3, CurrentPlayer = 1,
      Tiles = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => troops[(uint)i].Raw)],
      Players = [.. _tribes.Select(tribe => new GamePlayerData { PlayerId = (uint)tribe + 1, AccountId = 101 + (uint)tribe, Name = $"{tribe}", Alive = true, TeamId = 1, Tribe = (uint)tribe, Kit = default(Kit).With(tribe, true) })],
    }, 101u);
    var board = new BoardRenderer { Pace = HURRY };
    TestScene.AddChild(board);
    try {
      board.RenderFull(state);
      var pieces = (IDictionary)typeof(BoardRenderer).GetField("_pieces", ANY)!.GetValue(board)!;
      static T Of<T>(object piece, string name) => (T)piece.GetType().GetProperty(name, ANY)!.GetValue(piece)!;
      var marching = _tribes.Select(tribe => (Tribe: tribe, Piece: pieces[WayOf((int)tribe)[^1]]!)).Select(one => (one.Tribe, one.Piece, Root: Of<Node3D>(one.Piece, "Root"), Figure: Of<Node3D>(one.Piece, "Figure"), Place: Of<Node3D>(one.Piece, "Root").Position)).ToList();
      foreach (var (tribe, _, root, _, place) in marching) {
        board.AnimateTroopMove(WayOf((int)tribe));
        root.Position.DistanceTo(place).ShouldBeGreaterThan(1f, $"{tribe} starts where it was");
      }
      var end = Time.GetTicksMsec() + 8000;
      while (marching.Exists(one => Of<bool>(one.Piece, "IsTraveling"))) {
        await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
        foreach (var (tribe, _, root, _, place) in marching) (root.Position.Y - place.Y).ShouldBeInRange(-0.001f, 0.6f, $"{tribe} is in the ground or in the clouds");
        Time.GetTicksMsec().ShouldBeLessThan(end, "Somebody never gets there");
      }
      foreach (var (tribe, _, root, figure, place) in marching) {
        root.Position.DistanceTo(place).ShouldBeLessThan(0.001f, $"{tribe}");
        figure.Rotation.Length().ShouldBeLessThan(0.001f, $"{tribe}");
        // It may still be settling down.
        figure.Scale.Y.ShouldBeInRange(0.7f, 1.1f, $"{tribe}");
      }
    }
    finally {
      board.QueueFree();
      await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
  }
}
