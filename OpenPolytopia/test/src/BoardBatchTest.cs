namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>Only the part of the board that can be seen goes to the graphics card: nobody must ever notice.</summary>
public class BoardBatchTest(Node testScene) : TestClass(testScene) {
  private const int SIZE = 30;
  private const float GROUND = 0.25f;

  private static readonly Vector3 _light = new Vector3(0.28f, -0.82f, -0.51f).Normalized();

  /// <summary>A wood as big as the biggest board, one tree for every tile.</summary>
  private void WithWood(Action<ModelBatcher, PieceModel, Func<HashSet<Vector2I>>> test) {
    var root = new Node3D();
    TestScene.AddChild(root);
    try {
      var tree = new ModelLibrary()["trees/imperius_a"];
      var wood = new ModelBatcher(root, GD.Load<Material>("res://assets/materials/paint_scenery.tres"), IsometricCamera.View, _light);
      wood.Begin();
      foreach (var tile in Tiles()) wood.Add(tree, new Transform3D(Basis.Identity, PlaceOf(tile)), Colors.White);
      wood.Commit(new Aabb(new Vector3(-8f, -2f, -8f), new Vector3(SIZE + 16f, 8f, SIZE + 16f)));
      test(wood, tree, () => Shown(root));
    }
    finally {
      root.QueueFree();
    }
  }

  private static IEnumerable<Vector2I> Tiles() => Enumerable.Range(0, SIZE * SIZE).Select(i => new Vector2I(i % SIZE, i / SIZE));
  private static Vector3 PlaceOf(Vector2I tile) => new(tile.X, GROUND, tile.Y);

  /// <summary>The tiles of everything that the graphics card has been given.</summary>
  private static HashSet<Vector2I> Shown(Node scenery) {
    var tiles = new HashSet<Vector2I>();
    foreach (var batch in scenery.GetChildren().OfType<MultiMeshInstance3D>().Where(b => b.Visible)) {
      for (var i = 0; i < batch.Multimesh.VisibleInstanceCount; i++) {
        var at = batch.Multimesh.GetInstanceTransform(i).Origin;
        tiles.Add(new Vector2I(Mathf.RoundToInt(at.X), Mathf.RoundToInt(at.Z)));
      }
    }
    return tiles;
  }

  /// <summary>The smallest box around some points of the board, as they are on screen.</summary>
  private static Rect2 Around(IEnumerable<Vector3> points) {
    var at = points.Select(p => ModelBatcher.OnScreen(IsometricCamera.View, p)).ToList();
    var low = new Vector2(at.Min(p => p.X), at.Min(p => p.Y));
    return new Rect2(low, new Vector2(at.Max(p => p.X), at.Max(p => p.Y)) - low);
  }

  private static Rect2 ViewOf(Vector2 tile, float height) {
    var size = new Vector2(height * 16f / 9f, height);
    return new Rect2(ModelBatcher.OnScreen(IsometricCamera.View, new Vector3(tile.X, 0f, tile.Y)) - (size * 0.5f), size);
  }

  [Test]
  public void TestWhatCanBeSeenIsNeverLeftOut() => WithWood((wood, tree, shown) => {
    shown().Count.ShouldBe(SIZE * SIZE, "Before anybody looks, everything has to be there");

    var part = tree.Parts.ShouldHaveSingleItem();
    var box = part.Transform * part.Mesh.GetAabb();
    var random = new Random(3);
    for (var look = 0; look < 40; look++) {
      var view = ViewOf(new Vector2(random.NextSingle(), random.NextSingle()) * SIZE, 4f + (random.NextSingle() * 14f));
      wood.ShowOnly(view);
      // The camera slips as far as it can without anything being picked again: that is where something would be missing.
      var slip = view.Size.Y * 0.119f;
      view.Position += new Vector2(look % 2 == 0 ? slip : -slip, look % 4 < 2 ? slip : -slip);
      wood.ShowOnly(view);
      var there = shown();
      foreach (var tile in Tiles()) {
        var corners = Enumerable.Range(0, 8).Select(i => PlaceOf(tile) + box.GetEndpoint(i)).ToList();
        if (view.Intersects(Around(corners))) there.ShouldContain(tile, $"A tree is missing at {tile}, looking at {view}");
        // Whoever is outside of the screen can still cast a shadow on it.
        var shadow = corners.Select(c => c + (_light * ((c.Y - GROUND) / -_light.Y)));
        if (view.Intersects(Around(shadow))) there.ShouldContain(tile, $"The shadow of {tile} is missing, looking at {view}");
      }
    }
  });

  [Test]
  public void TestMostOfABigBoardStaysHome() => WithWood((wood, _, shown) => {
    wood.ShowOnly(ViewOf(new Vector2(6f, 6f), 9.5f));
    var there = shown();
    there.ShouldContain(new Vector2I(6, 6));
    there.ShouldNotContain(new Vector2I(25, 25));
    there.Count.ShouldBeLessThan(SIZE * SIZE / 2);

    wood.ShowOnly(ViewOf(new Vector2(25f, 25f), 9.5f));
    shown().ShouldContain(new Vector2I(25, 25));
    shown().ShouldNotContain(new Vector2I(6, 6));

    wood.ShowOnly(null);
    shown().Count.ShouldBe(SIZE * SIZE);
  });

  [Test]
  public void TestBatchesCanGrowShrinkAndComeBack() => WithWood((wood, tree, shown) => {
    void Plant(int count) {
      wood.Begin();
      foreach (var tile in Tiles().Take(count)) wood.Add(tree, new Transform3D(Basis.Identity, PlaceOf(tile)), Colors.White);
      wood.Commit(new Aabb(new Vector3(-8f, -2f, -8f), new Vector3(SIZE + 16f, 8f, SIZE + 16f)));
    }
    foreach (var count in (int[])[3, 0, 200, 200, 1, 900, 0, 5]) {
      Plant(count);
      shown().SetEquals(Tiles().Take(count)).ShouldBeTrue($"{count} trees were planted, {shown().Count} are there");
    }
  });

  [Test]
  public async Task TestTheBoardFollowsTheCamera() {
    async Task Frames(int count) {
      for (var i = 0; i < count; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 9, WorldSize = SIZE, Turn = 1, CurrentPlayer = 1, FogEnabled = false,
      Tiles = [.. Enumerable.Repeat(new Tile(TileKind.Field).Raw, SIZE * SIZE)], Troops = new uint[SIZE * SIZE],
      Players = [new() { PlayerId = 1, AccountId = 101, Name = "Alice", Alive = true }],
    }, 101);

    var world = new Node3D();
    TestScene.AddChild(world);
    try {
      var (board, camera) = (new BoardRenderer(), new IsometricCamera());
      world.AddChild(board);
      world.AddChild(camera);
      camera.ConfigureBounds(state.WorldSize, BoardRenderer.TILE_SIZE);
      board.RenderFull(state);
      foreach (var tile in (Vector2I[])[new(2, 2), new(27, 27), new(2, 27)]) {
        camera.FocusOnTile(tile, instant: true);
        await Frames(3);
        var there = Shown(board.GetNode("Scenery"));
        there.ShouldContain(tile);
        there.ShouldNotContain(new Vector2I(SIZE - 1 - tile.X, SIZE - 1 - tile.Y));
      }

      // Whoever looks at it from another side gets all of it, and so do the menus, which have no such camera.
      var other = new Camera3D { Current = true, Position = new Vector3(15f, 30f, 40f), RotationDegrees = new Vector3(-45f, 0f, 0f) };
      world.AddChild(other);
      await Frames(3);
      Tiles().All(Shown(board.GetNode("Scenery")).Contains).ShouldBeTrue();
      camera.Camera.Current = true;
      await Frames(3);
      Shown(board.GetNode("Scenery")).Count.ShouldBeLessThan(SIZE * SIZE);

      var menu = new Node3D();
      world.AddChild(menu);
      var table = new BoardRenderer();
      menu.AddChild(table);
      table.RenderFull(state);
      await Frames(2);
      Tiles().All(Shown(table.GetNode("Scenery")).Contains).ShouldBeTrue();
    }
    finally {
      world.QueueFree();
    }
  }

  /// <summary>Without them, a whole board seen from far away has millions of triangles smaller than a pixel.</summary>
  [Test]
  public void TestEveryModelGetsSimplerFromAfar() {
    var folders = new Queue<string>(["res://assets/models"]);
    var models = 0;
    while (folders.TryDequeue(out var folder)) {
      foreach (var sub in DirAccess.GetDirectoriesAt(folder)) folders.Enqueue($"{folder}/{sub}");
      foreach (var file in DirAccess.GetFilesAt(folder).Where(f => f.EndsWith(".glb.import", StringComparison.Ordinal))) {
        var import = new ConfigFile();
        import.Load($"{folder}/{file}").ShouldBe(Error.Ok);
        import.GetValue("params", "meshes/generate_lods").AsBool().ShouldBeTrue($"{folder}/{file}: turn on Meshes > Generate LODs in the import settings");
        models++;
      }
    }
    models.ShouldBeGreaterThan(300);
  }
}
