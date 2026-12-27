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

/// <summary>Land that goes below the sea and comes back, with whatever stands on it.</summary>
public class FloodTest(Node testScene) : TestClass(testScene) {
  private const int SIZE = 8;
  private const uint ME = 1, ENEMY = 2;
  private const float LAND = 0.25f, SEA = 0.09f;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  private static readonly Vector2I _here = new(3, 3), _next = new(4, 3), _shore = new(3, 6);

  private readonly Grid _grid = new(SIZE);
  private ClientGameState _state = null!;

  /// <summary>Fields with a farm, a hut and some trees on them, and the sea at the bottom.</summary>
  private ClientGameState NewState() {
    var troops = new TroopManager(SIZE);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    for (var i = 0u; i < SIZE * SIZE; i++) {
      var at = _grid.IndexToGridPosition(i);
      _grid[i] = new Tile(at.Y == 7 ? TileKind.Water : (at.X + at.Y) % 3 == 0 ? TileKind.Forest : TileKind.Field) { Owner = at.X < 5 ? (int)ME : 0 };
    }
    _grid.ModifyTile(_next, (ref Tile t) => (t.Building, t.Modifier) = ((int)FieldTileBuilding.Farm, (int)FieldTileModifier.Crop));
    troops.SpawnTroop(_here, ME, 0, TroopType.Warrior);
    troops.SpawnTroop(new Vector2I(6, 1), ENEMY, 0, TroopType.Crab);
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 9, WorldSize = SIZE, Turn = 3, CurrentPlayer = ME,
      Tiles = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => _grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => troops[(uint)i].Raw)],
      Players = [new() { PlayerId = ME, AccountId = 101, Name = "Alice", Alive = true }, new() { PlayerId = ENEMY, AccountId = 102, Name = "Bob", Alive = true, Tribe = (uint)TribeType.Aquarion }],
    }, 101);
    return state;
  }

  /// <summary>What the server says when water comes or goes, and maybe somebody with it.</summary>
  private List<uint> Change(TileOverlay overlay, params (Vector2I At, uint Troop)[] tiles) {
    _state.ApplyUpdate(new GameUpdate {
      Players = [.. _state.Players],
      Tiles = [.. tiles.Select(tile => new TileUpdate { Index = _grid.GridPositionToIndex(tile.At), Tile = _grid[tile.At].Raw, Troop = tile.Troop, Overlay = (byte)overlay })]
    });
    return [.. tiles.Select(tile => _grid.GridPositionToIndex(tile.At))];
  }

  private uint TroopAt(Vector2I at) => _state.Troops[at].Raw;

  private BoardRenderer NewBoard() {
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    board.RenderFull(_state);
    return board;
  }

  /// <summary>How many tiles there are to see, whatever is on them.</summary>
  private static int Ground(BoardRenderer board) => board.All() is var drawn ? drawn.Count("terrain/land_") + drawn.Count("terrain/water.glb") : 0;

  private static float HeightOf(BoardRenderer board, Vector2I at) => board.GetNode<Node3D>($"Troops/U_{at.X}_{at.Y}").Position.Y;

  /// <summary>Whether the foam around a piece can be seen; null if it has none.</summary>
  private static bool? HasFoam(BoardRenderer board, Vector2I at) => board.Pieces.All[at].Foam?.Visible;

  private static bool IsMoving(BoardRenderer board) => board.Tides.IsBusy;

  [Test]
  public void TestATileSinksWithWhoeverStandsOnIt() {
    _state = NewState();
    var board = NewBoard();
    try {
      var splashes = board.Listen(Noise.Splash);
      foreach (var isFlooded in new[] { true, false, true }) {
        var (from, to) = isFlooded ? (LAND, SEA) : (SEA, LAND);
        board.RefreshTiles(_state, Change(isFlooded ? TileOverlay.Flooded : TileOverlay.None, (_here, TroopAt(_here)), (_next, 0), (_shore, 0)));
        // Nobody jumps, and nothing is ever missing.
        HeightOf(board, _here).ShouldBe(from, 0.002f);
        var last = from;
        if (isFlooded) HasFoam(board, _here).ShouldBe(false, "There is no water yet");
        for (var time = 0; time < 40 && IsMoving(board); time++) {
          Ground(board).ShouldBe(SIZE * SIZE);
          board._Process(0.05);
          var height = HeightOf(board, _here);
          (isFlooded ? last - height : height - last).ShouldBeInRange(-0.03f, 0.06f);
          last = height;
        }
        IsMoving(board).ShouldBeFalse();
        HeightOf(board, _here).ShouldBe(to, 0.0001f);
        HasFoam(board, _here).ShouldBe(isFlooded ? true : null);
        board.Moving().ShouldBeEmpty();

        // From here on it's as if it had always been like that.
        var fresh = NewBoard();
        try { board.Still().ShouldBe(fresh.Still()); }
        finally { fresh.Free(); }
      }
      splashes.Count.ShouldBe(9);
    }
    finally { board.Free(); }
  }

  [Test]
  public void TestWhatStandsInTheWaterHasFoamAroundIt() {
    _state = NewState();
    var board = NewBoard();
    try {
      int Foam(string model) {
        var mesh = board.Models[model].Foam.ShouldNotBeNull().Parts.ShouldHaveSingleItem().Mesh;
        var count = board.GetNode("Troops").FindChildren("*", "MeshInstance3D", owned: false).Count(node => ((MeshInstance3D)node).Mesh == mesh);
        return count + board.Placer.Scenery.Copies.Count(copy => copy.Mesh == mesh);
      }
      int[] All() => [Foam("buildings/farm"), Foam("trees/imperius_a") + Foam("trees/imperius_b"), Foam("units/warrior")];
      All().ShouldBe([0, 0, 0]);
      Change(TileOverlay.Flooded, (_here, TroopAt(_here)), (_next, 0));
      board.RenderFull(_state);
      // The farm, the trees behind the warrior, and the warrior.
      All().ShouldBe([1, 5, 1]);
      // Ships have a wake instead, and nothing else that floats has any foam to bring along.
      foreach (var dry in new[] { "units/raft", "units/baby_dragon", "buildings/port", "buildings/mine" }) board.Models[dry].Foam.ShouldBeNull();
    }
    finally { board.Free(); }
  }

  [Test]
  public async Task TestTheWaterComesWithWhoeverBringsIt() {
    _state = NewState();
    var board = NewBoard();
    try {
      var (from, to) = (new Vector2I(6, 1), new Vector2I(6, 2));
      foreach (var isReplaced in new[] { false, true }) {
        var story = new MatchStory(_state, board);
        var crab = new TroopData { Type = TroopType.Crab, Player = ENEMY, Hp = 40, Moved = true };
        story.Tell(new TroopMovedPacket {
          GameId = 9, PlayerId = ENEMY, From = from, To = to, Update = new GameUpdate {
            Players = [.. _state.Players],
            Tiles = [
              new TileUpdate { Index = _grid.GridPositionToIndex(from), Tile = _grid[from].Raw, Overlay = (byte)_state.GetOverlay(from) },
              new TileUpdate { Index = _grid.GridPositionToIndex(to), Tile = _grid[to].Raw, Troop = crab.Raw, Overlay = (byte)TileOverlay.Flooded },
            ]
          }
        });
        IsMoving(board).ShouldBeFalse("It isn't there yet");
        // A piece that gets hurt on its way is another one, and the water comes all the same.
        if (isReplaced) board.RefreshTiles(_state, Change(TileOverlay.Flooded, (to, new TroopData { Type = TroopType.Crab, Player = ENEMY, Hp = 7, Moved = true }.Raw)));
        for (var tries = 0; tries < 100 && board.Tides.IsWaiting; tries++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
        board.Tides.IsWaiting.ShouldBeFalse();
        IsMoving(board).ShouldBeTrue();
        for (var time = 0; time < 40; time++) board._Process(0.05);
        HeightOf(board, to).ShouldBe(SEA, 0.0001f);
        (from, to) = (to, to + Vector2I.Down);
      }
    }
    finally { board.Free(); }
  }
}
