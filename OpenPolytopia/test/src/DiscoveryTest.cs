namespace OpenPolytopia;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>Tiles that turn over, and the clouds above the ones that wait for it.</summary>
public class DiscoveryTest(Node testScene) : TestClass(testScene) {
  private const int SIZE = 14;
  private const uint ME = 1, ENEMY = 2;
  private const float GROUND = 0.25f;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

  /// <summary>A board with a bit of everything on it, seen by a player who knows a corner of it.</summary>
  private sealed class World {
    public readonly Grid Grid = new(SIZE);
    public readonly TroopManager Troops = new(SIZE);
    public readonly ClientGameState State = new();
    private readonly uint[] _sensed;

    public World(int seed, Func<Vector2I, bool> known) {
      var random = new Random(seed);
      Troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
      for (var i = 0u; i < SIZE * SIZE; i++) {
        var kind = random.Next(10) switch { < 4 => TileKind.Field, < 6 => TileKind.Forest, < 7 => TileKind.Mountain, < 9 => TileKind.Water, _ => TileKind.Ocean };
        Grid[i] = new Tile(kind) { Biome = (TribeType)random.Next(5), Modifier = random.Next(2), Roads = kind == TileKind.Field && random.Next(4) == 0, Ruin = kind is TileKind.Field or TileKind.Ocean && random.Next(12) == 0 };
      }
      foreach (var (at, player, id) in ((Vector2I, uint, int)[])[(new(2, 2), ME, 1), (new(6, 6), ENEMY, 2), (new(11, 10), ENEMY, 3)]) {
        var town = new Tile(TileKind.Village) { Owner = (int)player, City = id };
        town.SetCustomData(new CityData { Owner = (int)player, Level = 3, Capital = id < 3, Wall = id == 2 });
        Grid[at] = town;
        Troops.SpawnTroop(at, player, (uint)id, TroopType.Warrior);
      }
      var fog = new byte[((SIZE * SIZE) + 7) / 8];
      for (var i = 0u; i < SIZE * SIZE; i++) if (known(Grid.IndexToGridPosition(i))) fog[i >> 3] |= (byte)(1 << (int)(i & 7));
      State.LoadState(new GameStatePacket {
        Result = GameActionResult.Ok, GameId = (uint)seed, WorldSize = SIZE, Turn = 3, CurrentPlayer = ME, FogEnabled = true, FogMask = fog,
        // Whoever plays the Elyrion feels some of the ruins.
        SensedRuins = _sensed = [.. Enumerable.Range(0, 4).Select(_ => (uint)random.Next(SIZE * SIZE))],
        // The server never says a word about what is still covered.
        Tiles = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => known(Grid.IndexToGridPosition((uint)i)) ? Grid[(uint)i].Raw : 0ul)],
        Troops = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => known(Grid.IndexToGridPosition((uint)i)) ? Troops[(uint)i].Raw : 0u)],
        Players = [new() { PlayerId = ME, AccountId = 101, Name = "Alice", Alive = true }, new() { PlayerId = ENEMY, AccountId = 102, Name = "Bob", Alive = true }],
      }, 101);
    }

    /// <summary>What the server says when somebody gets to see some tiles.</summary>
    public List<uint> Discover(Func<Vector2I, bool> seen) {
      var found = Enumerable.Range(0, SIZE * SIZE).Select(i => (uint)i).Where(i => !State.IsTileExplored(i) && seen(Grid.IndexToGridPosition(i))).ToList();
      State.ApplyUpdate(new GameUpdate { Players = [.. State.Players], SensedRuins = _sensed, Tiles = [.. found.Select(i => new TileUpdate { Index = i, Tile = Grid[i].Raw, Troop = Troops[i].Raw })] });
      return found;
    }

    /// <summary>What the server says when a piece goes from one tile to another.</summary>
    public List<uint> Move(Vector2I from, Vector2I to) {
      var (left, taken) = (Grid.GridPositionToIndex(from), Grid.GridPositionToIndex(to));
      var piece = State.Troops[left].Raw;
      State.ApplyUpdate(new GameUpdate { Players = [.. State.Players], SensedRuins = _sensed, Tiles = [new TileUpdate { Index = left, Tile = Grid[left].Raw }, new TileUpdate { Index = taken, Tile = Grid[taken].Raw, Troop = piece }] });
      return [left, taken];
    }
  }

  private void WithBoard(ClientGameState state, Action<BoardRenderer> test) {
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    try {
      board.RenderFull(state);
      test(board);
    }
    finally {
      board.Free();
    }
  }

  private static T Field<T>(object of, string name) => (T)of.GetType().GetField(name, ANY)!.GetValue(of)!;

  /// <summary>Everything that a group of batches draws, in no special order.</summary>
  private static List<string> Drawn(BoardRenderer board, string batcher) {
    var all = new List<string>();
    foreach (DictionaryEntry entry in Field<IDictionary>(Field<object>(board, batcher), "_batches")) {
      var (mesh, material, shadow) = ((Mesh, Material, bool))entry.Key;
      var (count, data) = (Field<int>(entry.Value!, "Count"), Field<float[]>(entry.Value!, "Data"));
      for (var i = 0; i < count; i++) all.Add($"{mesh.GetInstanceId()} {material.ResourcePath} {shadow} {string.Join(' ', data.Skip(i * 16).Take(16).Select(f => f.ToString("0.000")))}");
    }
    all.Sort(StringComparer.Ordinal);
    return all;
  }

  private static int InTheAir(BoardRenderer board) => Field<IDictionary>(board, "_turning").Values.Cast<object>().Count(tile => !Property<bool>(tile, "IsDown"));

  private static List<string> Pieces(BoardRenderer board) => [.. board.GetNode("Troops").GetChildren().Select(piece => piece.Name.ToString()).Where(name => name.StartsWith("U_", StringComparison.Ordinal)).Order()];
  private static int Labels(BoardRenderer board) => board.GetNode("Tiles").GetChildCount();
  private static bool Near(Vector2I tile, Vector2I at, int distance) => Math.Max(Math.Abs(tile.X - at.X), Math.Abs(tile.Y - at.Y)) <= distance;

  private static void Wait(BoardRenderer board, double seconds) {
    for (var left = seconds; left > 0 && board.IsProcessing(); left -= 0.05) board._Process(0.05);
  }

  [Test]
  public void TestTheBoardIsTheSameOnceEverythingIsDown() {
    for (var seed = 1; seed <= 6; seed++) {
      var world = new World(seed, at => Near(at, new(2, 2), 2));
      WithBoard(world.State, board => {
        board.IsProcessing().ShouldBeFalse("Nothing moves until something is discovered");
        // One discovery after the other, the second while the first is still in the air.
        board.RefreshTiles(world.State, world.Discover(at => Near(at, new(4, 4), 3)));
        Wait(board, 0.3);
        board.IsProcessing().ShouldBeTrue();
        board.RefreshTiles(world.State, world.Discover(at => Near(at, new(9, 8), 3)));
        Wait(board, 10.0);

        board.IsProcessing().ShouldBeFalse("There is nothing left to turn over");
        Drawn(board, "_moving").ShouldBeEmpty();
        WithBoard(world.State, fresh => {
          Drawn(board, "_scenery").ShouldBe(Drawn(fresh, "_scenery"));
          Pieces(board).ShouldBe(Pieces(fresh));
          Labels(board).ShouldBe(Labels(fresh));
        });
      });
    }
  }

  /// <summary>How many sides of tiles have a fence, on land and in the water.</summary>
  private static int Fences(BoardRenderer board) {
    var count = 0;
    foreach (DictionaryEntry entry in Field<IDictionary>(Field<object>(board, "_scenery"), "_batches")) {
      var (mesh, _, _) = ((Mesh, Material, bool))entry.Key;
      if (mesh.ResourcePath.Contains("terrain/border.glb", StringComparison.Ordinal) || mesh.ResourcePath.Contains("terrain/border_buoys.glb", StringComparison.Ordinal))
        count += Field<int>(entry.Value!, "Count");
    }
    return count;
  }

  /// <summary>
  /// Somebody takes a village that is still covered. The land around it has an owner from then on, and what that looks like doesn't
  /// change when the village itself is found.
  /// </summary>
  [Test]
  public void TestFencesOnlyStandWhereTheLandIsKnownToEnd() {
    var village = new Vector2I(6, 6);
    var world = new World(5, at => at != village);
    WithBoard(world.State, board => {
      var before = Fences(board);
      before.ShouldBeGreaterThan(0, "The cities that are known have one");
      List<TileUpdate> taken = [];
      for (var i = 0u; i < SIZE * SIZE; i++) {
        var at = world.Grid.IndexToGridPosition(i);
        if (at == village || !Near(at, village, 1)) continue;
        world.Grid[i] = world.Grid[i] with { Owner = (int)ENEMY, City = 2 };
        taken.Add(new TileUpdate { Index = i, Tile = world.Grid[i].Raw });
      }
      world.State.ApplyUpdate(new GameUpdate { Players = [.. world.State.Players], Tiles = taken });
      board.RefreshTiles(world.State, taken.Select(tile => tile.Index));
      Fences(board).ShouldBe(before + 12, "Three on every side, and none around what nobody can see");
      board.RefreshTiles(world.State, world.Discover(at => at == village));
      Wait(board, 5.0);
      Fences(board).ShouldBe(before + 12);
    });
  }

  [Test]
  public void TestNobodyShowsUpBeforeTheTileIsDown() {
    var world = new World(3, at => Near(at, new(2, 2), 2));
    WithBoard(world.State, board => {
      Pieces(board).ShouldBe(["U_2_2"]);
      var found = world.Discover(at => Near(at, new(6, 6), 1));
      board.RefreshTiles(world.State, found);
      board._Process(0.05);
      Pieces(board).ShouldBe(["U_2_2"], "The tile below the warrior has just been picked up");
      Labels(board).ShouldBe(1);
      Drawn(board, "_moving").Count.ShouldBeGreaterThanOrEqualTo(found.Count, "Every tile has to be somewhere");

      Wait(board, 10.0);
      Pieces(board).ShouldBe(["U_2_2", "U_6_6"]);
      Labels(board).ShouldBe(2);
    });
  }

  /// <summary>Tiles can't disappear while they are picked up, not even for a frame, or be in two places.</summary>
  [Test]
  public void TestEveryTileIsAlwaysSomewhere() {
    static int Tiles(BoardRenderer board) {
      var models = Field<ModelLibrary>(board, "_models");
      var meshes = new[] { "land_a", "land_b", "land_c", "fog_a", "fog_b", "fog_c", "water" }.Select(name => models["terrain/" + name].Parts[0].Mesh.GetInstanceId().ToString()).ToHashSet();
      return new[] { "_scenery", "_moving" }.Sum(batcher => Drawn(board, batcher).Count(line => meshes.Contains(line.Split(' ')[0])));
    }
    var world = new World(2, at => Near(at, new(2, 2), 2));
    WithBoard(world.State, board => {
      Tiles(board).ShouldBe(SIZE * SIZE);
      board.RefreshTiles(world.State, world.Discover(at => Near(at, new(4, 4), 3)));
      InTheAir(board).ShouldBe(33);
      for (var step = 0; board.IsProcessing(); step++) {
        // The ones in the air show both of their sides.
        Tiles(board).ShouldBe((SIZE * SIZE) + InTheAir(board), $"after {step} steps");
        if (step == 8) board.RefreshTiles(world.State, world.Discover(at => Near(at, new(9, 8), 3)));
        else board._Process(0.04);
      }
      Tiles(board).ShouldBe(SIZE * SIZE);
    });
  }

  [Test]
  public void TestNobodyWaitsForTheTileTheyWalkOn() {
    var world = new World(3, at => Near(at, new(2, 2), 2));
    WithBoard(world.State, board => {
      board.RefreshTiles(world.State, world.Discover(at => Near(at, new(5, 5), 1)));
      board._Process(0.05);
      var before = InTheAir(board);
      before.ShouldBe(8);
      board.RefreshTiles(world.State, world.Move(new(2, 2), new(5, 4)));
      board.AnimateTroopMove(new Vector2I(2, 2), new Vector2I(5, 4));
      Pieces(board).ShouldBe(["U_5_4"], "It can't vanish until the tile is down");
      InTheAir(board).ShouldBe(before - 1, "Only the tile that it goes to has to hurry");
      var walker = board.GetNode<Node3D>("Troops/U_5_4").Position;
      new Vector2(walker.X, walker.Z).DistanceTo(new Vector2(2, 2)).ShouldBeLessThan(0.5f, "It walks from where it was");
    });
  }

  [Test]
  public void TestWhoeverIsDiscoveredComesDownFromAbove() {
    // One warrior goes out of sight in the same moment as another one of the same player is found.
    var world = new World(3, at => Near(at, new(2, 2), 2) || at == new Vector2I(11, 10));
    WithBoard(world.State, board => {
      var gone = world.Grid.GridPositionToIndex(new(11, 10));
      world.State.ApplyUpdate(new GameUpdate { Players = [.. world.State.Players], Tiles = [new TileUpdate { Index = gone, Tile = world.Grid[gone].Raw }] });
      board.RefreshTiles(world.State, [gone, .. world.Discover(at => at == new Vector2I(6, 6))]);
      board.UpdateHighlights(world.State, new Vector2I(2, 2), [], [new AttackTargetInfo(new(6, 6), 5, 5, false, false)]);
      List<Node3D> Markers() => [.. board.GetNode("Highlights").GetChildren().Cast<Node3D>().Where(marker => marker.Visible)];
      Markers().Count.ShouldBe(1, "Nobody can see yet that there is somebody to attack");
      while (InTheAir(board) > 0) board._Process(0.05);
      Markers().Count.ShouldBe(2);
      Pieces(board).ShouldBe(["U_2_2", "U_6_6"]);
      Property<Node3D>(Field<IDictionary>(board, "_pieces")[new Vector2I(6, 6)]!, "Figure").Position.Y.ShouldBeGreaterThan(0.5f);
    });
  }

  [Test]
  public void TestALookAtTheWholeBoardWaitsForNobody() {
    var world = new World(4, at => Near(at, new(2, 2), 2));
    WithBoard(world.State, board => {
      board.RefreshTiles(world.State, world.Discover(_ => true));
      Wait(board, 0.4);
      board.RenderFull(world.State);
      board.IsProcessing().ShouldBeFalse();
      Drawn(board, "_moving").ShouldBeEmpty();
      WithBoard(world.State, fresh => Drawn(board, "_scenery").ShouldBe(Drawn(fresh, "_scenery")));
    });

    // Replays can go too fast to see anything turn.
    world = new World(4, at => Near(at, new(2, 2), 2));
    WithBoard(world.State, board => {
      board.Pace = 16f;
      board.RefreshTiles(world.State, world.Discover(_ => true));
      board.IsProcessing().ShouldBeFalse();
      WithBoard(world.State, fresh => Drawn(board, "_scenery").ShouldBe(Drawn(fresh, "_scenery")));
    });
  }

  /// <summary>Looks at every corner of every cloud: at what is behind it for the player, and at where its shadow falls.</summary>
  [Test]
  public void TestCloudsNeverCoverWhatIsKnown() {
    var models = new ModelLibrary();
    var corners = new Dictionary<string, Vector3[]>();
    Vector3[] CornersOf(string name) {
      if (!corners.TryGetValue(name, out var all))
        corners[name] = all = [.. models[name].Parts.SelectMany(part => part.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array().Distinct().Select(v => part.Transform * v))];
      return all;
    }
    var light = GD.Load<PackedScene>("res://assets/stage/stage.tscn").Instantiate<Node3D>();
    var sun = -light.GetNode<Node3D>("Lamp").Transform.Basis.Z;
    light.Free();

    var hung = 0;
    for (var seed = 1; seed <= 60; seed++) {
      var random = new Random(seed);
      var places = Enumerable.Range(0, 3).Select(_ => new Vector2I(random.Next(SIZE), random.Next(SIZE))).ToList();
      var world = new World(seed, at => places.Any(place => Near(at, place, 1 + (seed % 2))));
      WithBoard(world.State, board => {
        var clouds = Field<IDictionary>(board, "_clouds").Values.Cast<object>().ToList();
        hung += clouds.Count;
        foreach (var cloud in clouds) {
          var (place, size, yaw) = (Property<Vector3>(cloud, "Place"), Property<float>(cloud, "Size"), Property<float>(cloud, "Yaw"));
          foreach (var wisp in Property<IEnumerable>(cloud, "Wisps").Cast<object>()) {
            var scale = size * Property<float>(wisp, "Size");
            var at = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw + Property<float>(wisp, "Yaw"))).Scaled(new Vector3(scale, scale, scale)), place + (new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Property<Vector3>(wisp, "Place") * size));
            foreach (var corner in CornersOf(Property<string>(wisp, "Model"))) {
              foreach (var (way, drift) in from way in (Vector3[])[-IsometricCamera.View.Z, sun] from drift in _drifts select (way, drift)) {
                var point = (at * corner) + drift;
                var spot = point + (way * ((point.Y - GROUND) / -way.Y));
                var tile = new Vector2I(Mathf.RoundToInt(spot.X), Mathf.RoundToInt(spot.Z));
                if (!world.State.IsInside(tile)) continue;
                var what = $"seed {seed}: the cloud at {place} {(way == sun ? "casts its shadow on" : "covers")} {tile}";
                world.State.IsTileExplored(tile).ShouldBeFalse(what);
                world.State.SensesRuinAt(tile).ShouldBeFalse(what + ", where there is a ruin to see");
              }
            }
          }
        }
      });
    }
    hung.ShouldBeGreaterThan(100, "There should be clouds to look at");
  }

  /// <summary>The wind can take them as far as this.</summary>
  private static readonly Vector3[] _drifts = [Vector3.Zero, new(0.3f, 0f, 0.3f), new(-0.3f, 0f, 0.3f), new(0.3f, 0f, -0.3f), new(-0.3f, 0f, -0.3f)];

  private static T Property<T>(object of, string name) => (T)of.GetType().GetProperty(name, ANY)!.GetValue(of)!;

  [Test]
  public void TestCloudsWithLessRoomShrinkLittleByLittle() {
    var shrunk = 0;
    for (var seed = 1; seed <= 24; seed++) {
      var world = new World(seed, at => Near(at, new(2, 2), 2));
      WithBoard(world.State, board => {
        Dictionary<Vector2I, float> Sizes() => Field<IDictionary>(board, "_clouds") is var clouds ? clouds.Keys.Cast<Vector2I>().ToDictionary(field => field, field => Property<float>(clouds[field]!, "Size")) : [];
        var changing = Field<IDictionary>(board, "_changing");
        float SizeNow(Vector2I field) => Property<float>(typeof(BoardRenderer).GetMethod("Halfway", ANY)!.Invoke(board, [changing[field]!])!, "Size");
        var before = Sizes();
        board.RefreshTiles(world.State, world.Discover(at => Near(at, new(6 + (seed % 3), 6 + (seed / 3 % 3)), 1)));
        var smaller = Sizes().Where(cloud => before.TryGetValue(cloud.Key, out var size) && size > cloud.Value).ToDictionary();
        shrunk += smaller.Count;
        while (changing.Count > 0) {
          foreach (var field in smaller.Keys.Where(field => changing.Contains(field))) {
            var now = SizeNow(field);
            (before[field] - now).ShouldBeInRange(-0.001f, before[field] * 0.06f, "Nobody should notice from one frame to the next");
            before[field] = now;
          }
          board._Process(0.05);
        }
        foreach (var (field, size) in smaller) (before[field] - size).ShouldBeInRange(-0.001f, size * 0.06f);
      });
    }
    shrunk.ShouldBeGreaterThan(3, "Some clouds should have to shrink");
  }

  [Test]
  public void TestCloudsMakeWayForGood() {
    var world = new World(5, at => Near(at, new(2, 2), 2));
    WithBoard(world.State, board => {
      var before = Field<IDictionary>(board, "_clouds").Keys.Cast<Vector2I>().ToList();
      before.ShouldNotBeEmpty();
      // Nothing new: they stay where they are.
      board.RefreshTiles(world.State, [0]);
      Field<IDictionary>(board, "_clouds").Keys.Cast<Vector2I>().ShouldBe(before, ignoreOrder: true);

      board.RefreshTiles(world.State, world.Discover(_ => true));
      Field<IDictionary>(board, "_clouds").Count.ShouldBe(0);
      Field<IDictionary>(board, "_changing").Count.ShouldBe(before.Count);
      Wait(board, 10.0);
      Field<IDictionary>(board, "_changing").Count.ShouldBe(0);
      Drawn(board, "_scenery").ShouldNotContain(line => line.Contains("paint_cloud", StringComparison.Ordinal));
    });
  }
}
