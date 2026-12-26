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
  private const uint ENEMY = 20;
  private const float QUICK = 6f, SLOW = 0.15f;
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

  // On the board ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>Somebody on their way, and the place where they are going to stand.</summary>
  private sealed record Walker(TribeType Tribe, object Piece) {
    private static T Of<T>(object piece, string name) => (T)piece.GetType().GetProperty(name, ANY)!.GetValue(piece)!;
    public Node3D Root => Of<Node3D>(Piece, "Root");
    public Node3D Figure => Of<Node3D>(Piece, "Figure");
    public bool IsTraveling => Of<bool>(Piece, "IsTraveling");
    /// <summary>Where it belongs.</summary>
    public Vector3 Place => Of<Vector3>(Of<object>(Piece, "Look"), "Place");
  }

  private static Vector2I[] WayOf(int row) => [.. Enumerable.Range(2, 4).Select(x => new Vector2I(x, row))];
  private static Walker At(BoardRenderer board, TribeType tribe, Vector2I tile) => new(tribe, ((IDictionary)typeof(BoardRenderer).GetField("_pieces", ANY)!.GetValue(board)!)[tile]!);

  /// <summary>Sixteen peoples, each in a row of its own and at the end of its way, and behind that somebody who isn't happy to see them.</summary>
  private async Task WithEverybodyAsync(Func<BoardRenderer, ClientGameState, Func<Vector2I, uint>, Task> test) {
    using var eyes = new EyesClosed();
    var (grid, troops) = (new Grid(SIZE), new TroopManager(SIZE));
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    for (var i = 0u; i < SIZE * SIZE; i++) grid[i] = new Tile(TileKind.Field);
    foreach (var tribe in _tribes) {
      var type = tribe switch { TribeType.Aquarion => TroopType.Mermaid, TribeType.Cymanti => TroopType.Shaman, _ => TroopType.Warrior };
      troops.SpawnTroop(WayOf((int)tribe)[^1], (uint)tribe + 1, 0, type);
      troops.SpawnTroop(WayOf((int)tribe)[^1] + Vector2I.Right, ENEMY, 0, TroopType.Defender);
    }
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 12, WorldSize = SIZE, Turn = 3, CurrentPlayer = 1,
      Tiles = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => troops[(uint)i].Raw)],
      Players = [.. _tribes.Select(tribe => new GamePlayerData { PlayerId = (uint)tribe + 1, AccountId = 101 + (uint)tribe, Name = $"{tribe}", Alive = true, TeamId = 1, Tribe = (uint)tribe, Kit = default(Kit).With(tribe, true) }),
        new GamePlayerData { PlayerId = ENEMY, AccountId = 200, Name = "Somebody", Alive = true, TeamId = 1 }],
    }, 101u);
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    try {
      board.RenderFull(state);
      await test(board, state, grid.GridPositionToIndex);
    }
    finally {
      board.QueueFree();
      await NextFrame();
    }
  }

  private async Task NextFrame() => await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);

  /// <summary>Waits until all of them have arrived, and has a look at them on the way.</summary>
  private async Task Arrive(List<Walker> walkers, Action<Walker>? look = null) {
    for (var end = Time.GetTicksMsec() + 8000; walkers.Exists(one => one.IsTraveling);) {
      await NextFrame();
      walkers.ForEach(one => look?.Invoke(one));
      Time.GetTicksMsec().ShouldBeLessThan(end, "Somebody never gets there");
    }
  }

  [Test]
  public async Task TestAllOfThemGetThere() => await WithEverybodyAsync(async (board, _, _) => {
    board.Pace = QUICK;
    var marching = _tribes.Select(tribe => At(board, tribe, WayOf((int)tribe)[^1])).ToList();
    foreach (var one in marching) {
      board.AnimateTroopMove(WayOf((int)one.Tribe)).ShouldBeInRange(0.5f, 1.4f, "It says how long it's going to take");
      one.Root.Position.DistanceTo(one.Place).ShouldBeGreaterThan(1f, $"{one.Tribe} starts where it was");
    }
    await Arrive(marching, one => (one.Root.Position.Y - one.Place.Y).ShouldBeInRange(-0.001f, 0.6f, $"{one.Tribe} is in the ground or in the clouds"));
    foreach (var one in marching) {
      one.Root.Position.DistanceTo(one.Place).ShouldBeLessThan(0.001f, $"{one.Tribe}");
      one.Figure.Rotation.Length().ShouldBeLessThan(0.001f, $"{one.Tribe}");
      // It may still be settling down.
      one.Figure.Scale.Y.ShouldBeInRange(0.7f, 1.1f, $"{one.Tribe}");
    }
  });

  /// <summary>Over a friend everybody has to jump. Whoever floats goes on as high as before.</summary>
  [Test]
  public async Task TestNobodyFallsDownBehindAFriend() => await WithEverybodyAsync((board, state, indexOf) => {
    const float STEP = 0.004f;
    var friends = _tribes.Select(tribe => (At: WayOf((int)tribe)[1], Troop: new TroopData { Type = TroopType.Archer, Player = (uint)tribe + 1, Hp = 10 })).ToList();
    state.ApplyUpdate(new GameUpdate { Tiles = [.. friends.Select(friend => new TileUpdate { Index = indexOf(friend.At), Tile = state.Grid[friend.At].Raw, Troop = friend.Troop.Raw })] });
    board.RefreshTiles(state, friends.Select(friend => indexOf(friend.At)));
    var walkers = _tribes.Select(tribe => At(board, tribe, WayOf((int)tribe)[^1])).ToList();
    walkers.ForEach(one => board.AnimateTroopMove(WayOf((int)one.Tribe)));
    var (heights, highest) = (walkers.ToDictionary(one => one.Tribe, one => one.Root.Position.Y), _tribes.ToDictionary(tribe => tribe, _ => 0f));
    for (var time = 0f; walkers.Exists(one => one.IsTraveling); time += STEP) {
      time.ShouldBeLessThan(3f, "Somebody never gets there");
      foreach (var tween in TestScene.GetTree().GetProcessedTweens()) tween.CustomStep(STEP);
      foreach (var one in walkers) {
        var height = one.Root.Position.Y;
        Mathf.Abs(height - heights[one.Tribe]).ShouldBeLessThan(0.035f, $"{one.Tribe} after {time:0.00} s");
        (heights[one.Tribe], highest[one.Tribe]) = (height, Mathf.Max(highest[one.Tribe], height - one.Place.Y));
      }
    }
    foreach (var tribe in _tribes) highest[tribe].ShouldBeGreaterThan(0.2f, $"{tribe} walks right through the others");
    return Task.CompletedTask;
  });

  /// <summary>Whoever ends the turn while a piece is still walking changes how it looks, and not where it is.</summary>
  [Test]
  public async Task TestWhoeverChangesOnTheWayGoesOnFromThere() => await WithEverybodyAsync(async (board, state, indexOf) => {
    var ends = _tribes.ToDictionary(tribe => tribe, tribe => WayOf((int)tribe)[^1]);
    var before = await HalfwayAsync(board);
    // Everybody has just spent their turn.
    state.ApplyUpdate(new GameUpdate { Tiles = [.. ends.Values.Select(at => new TileUpdate { Index = indexOf(at), Tile = state.Grid[at].Raw, Troop = (state.Troops[at] with { Attacked = true }).Raw })] });
    board.Pace = QUICK;
    board.RefreshTiles(state, ends.Values.Select(indexOf));
    var after = _tribes.Select(tribe => At(board, tribe, ends[tribe])).ToList();
    foreach (var one in after) {
      one.Piece.ShouldNotBeSameAs(before[one.Tribe].Piece, $"{one.Tribe} looks the same as before");
      one.Root.Position.DistanceTo(before[one.Tribe].Place).ShouldBeLessThan(0.001f, $"{one.Tribe} has jumped");
      one.IsTraveling.ShouldBeTrue($"{one.Tribe}");
    }
    await Arrive(after);
    foreach (var one in after) one.Root.Position.DistanceTo(one.Place).ShouldBeLessThan(0.001f, $"{one.Tribe}");
  });

  /// <summary>Orders come faster than anybody can walk: they get to where the fight begins on their own feet, and quickly.</summary>
  [Test]
  public async Task TestWhoeverIsSentIntoAFightGetsThereFirst() {
    foreach (var isDeadly in (bool[])[false, true]) await WithEverybodyAsync(async (board, state, indexOf) => {
      var before = await HalfwayAsync(board);
      var stands = new Dictionary<TribeType, Vector2I>();
      board.Pace = QUICK;
      foreach (var tribe in _tribes) {
        var (from, target) = (WayOf((int)tribe)[^1], WayOf((int)tribe)[^1] + Vector2I.Right);
        var fighter = state.Troops[from] with { Attacked = true };
        stands[tribe] = isDeadly ? target : from;
        state.ApplyUpdate(new GameUpdate { Tiles = [
          new TileUpdate { Index = indexOf(from), Tile = state.Grid[from].Raw, Troop = isDeadly ? 0u : fighter.Raw },
          new TileUpdate { Index = indexOf(target), Tile = state.Grid[target].Raw, Troop = (isDeadly ? fighter : state.Troops[target] with { Hp = 4 }).Raw }] });
        board.RefreshTiles(state, [indexOf(from), indexOf(target)]);
        board.AnimateCombat(from, target, 5, 0, isDeadly);
      }
      var after = _tribes.Select(tribe => At(board, tribe, stands[tribe])).ToList();
      foreach (var one in after) one.Root.Position.DistanceTo(before[one.Tribe].Place).ShouldBeLessThan(0.001f, $"{one.Tribe} has jumped");
      // First they get there, then they strike, and whoever has won goes on to where the other one was.
      var blows = (List<Tween>)typeof(BoardRenderer).GetField("_running", ANY)!.GetValue(board)!;
      for (var end = Time.GetTicksMsec() + 8000; after.Exists(one => one.IsTraveling) || blows.Exists(blow => blow.IsRunning());) {
        await NextFrame();
        Time.GetTicksMsec().ShouldBeLessThan(end, "It never ends");
      }
      foreach (var one in after) one.Root.Position.DistanceTo(one.Place).ShouldBeLessThan(0.001f, $"{one.Tribe} isn't where it belongs");
    });
  }

  /// <summary>Sends everybody on their way, slowly, and says where they are after a while.</summary>
  private async Task<Dictionary<TribeType, (object Piece, Vector3 Place)>> HalfwayAsync(BoardRenderer board) {
    board.Pace = SLOW;
    var walkers = _tribes.Select(tribe => At(board, tribe, WayOf((int)tribe)[^1])).ToList();
    foreach (var one in walkers) board.AnimateTroopMove(WayOf((int)one.Tribe));
    var starts = walkers.ToDictionary(one => one.Tribe, one => one.Root.Position);
    for (var end = Time.GetTicksMsec() + 8000; walkers.Exists(one => one.Root.Position.DistanceTo(starts[one.Tribe]) < 0.3f);) {
      await NextFrame();
      Time.GetTicksMsec().ShouldBeLessThan(end, "Somebody hasn't even left");
    }
    walkers.ShouldAllBe(one => one.IsTraveling);
    return walkers.ToDictionary(one => one.Tribe, one => (one.Piece, one.Root.Position));
  }
}
