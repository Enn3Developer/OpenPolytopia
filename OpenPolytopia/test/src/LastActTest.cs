namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>How a player leaves the board, and how a match ends.</summary>
public class LastActTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 11, ME = 1, ENEMY = 2, OTHER = 3;
  private const float FRAME = 1f / 30f;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  private static readonly Vector2I _home = new(2, 2), _enemyHome = new(8, 8);
  private static readonly Vector2I[] _mine = [new(2, 3), new(3, 5), new(6, 2)], _theirs = [new(8, 7), new(7, 5), new(4, 8), new(9, 3)];

  private readonly ModelLibrary _models = new();

  private static GameStatePacket Match(uint cities = 3) {
    var (grid, troops, cells) = (new Grid(SIZE), new TroopManager(SIZE), (int)(SIZE * SIZE));
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    for (var i = 0u; i < cells; i++) grid[i] = new Tile(TileKind.Field);
    foreach (var (at, player) in ((Vector2I, uint)[])[(_home, ME), (_enemyHome, ENEMY)]) {
      if ((cities & player) == 0) continue;
      var tile = new Tile(TileKind.Village) { Owner = (int)player, City = (int)player, Modifier = (int)VillageTileModifier.City };
      tile.SetCustomData(new CityData { Owner = (int)player, Level = 2, Capital = true });
      grid[at] = tile;
    }
    grid[_theirs[2]] = new Tile(TileKind.Mountain);
    foreach (var at in _mine) troops.SpawnTroop(at, ME, 0, TroopType.Warrior);
    foreach (var (at, type) in _theirs.Zip([TroopType.Warrior, TroopType.Knight, TroopType.Giant, TroopType.Catapult])) troops.SpawnTroop(at, ENEMY, 0, type);
    troops.SpawnTroop(new Vector2I(5, 9), OTHER, 0, TroopType.Archer);
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 77, WorldSize = SIZE, Turn = 5, CurrentPlayer = ME,
      Tiles = [.. Enumerable.Range(0, cells).Select(i => grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, cells).Select(i => troops[(uint)i].Raw)],
      Players = [.. ((uint Id, string Name)[])[(ME, "Alice"), (ENEMY, "Bob"), (OTHER, "Clara")] is var players ? players.Select(p => new GamePlayerData { PlayerId = p.Id, AccountId = 100 + p.Id, Name = p.Name, Alive = true }) : []],
    };
  }

  /// <summary>What the server says when nothing of the enemy is left on the board.</summary>
  private static GameUpdate WithoutTheEnemy(ClientGameState state) => new() {
    Tiles = [.. _theirs.Select(at => new TileUpdate { Index = state.Grid.GridPositionToIndex(at), Tile = state.Grid[at].Raw })],
  };

  private void WithBoard(Action<BoardRenderer, ClientGameState> test) {
    var (board, state) = (new BoardRenderer(), new ClientGameState());
    state.LoadState(Match(), 100 + ME);
    TestScene.AddChild(board);
    try {
      board.RenderFull(state);
      test(board, state);
    }
    finally {
      board.Free();
    }
  }

  private static LastAct ActOf(BoardRenderer board) => board.GetNode<LastAct>("LastAct");
  private static List<Vector2I> Standing(BoardRenderer board) => [.. board.GetNode("Troops").GetChildren().Select(piece => piece.Name.ToString().Split('_')).Select(name => new Vector2I(int.Parse(name[1]), int.Parse(name[2])))];
  private static Node3D FigureAt(BoardRenderer board, Vector2I at) => board.GetNode<Node3D>($"Troops/U_{at.X}_{at.Y}").GetChild(0).GetChild<Node3D>(0);
  private static int Numbers(BoardRenderer board) => board.GetNode("Effects").GetChildren().OfType<Label3D>().Count(label => label.Text.StartsWith('-'));

  private static float PlayOut(LastAct act, Action<float>? everyFrame = null) {
    var time = 0f;
    while (!act.IsOver && time < 30f) {
      act.Advance(FRAME);
      time += FRAME;
      everyFrame?.Invoke(time);
    }
    return time;
  }

  /// <summary>How low a figure goes when a piece is in some pose, with every point of its model.</summary>
  private static float Lowest(Vector3[] points, Transform3D pose) => points.Min(point => (pose * point).Y);

  private Vector3[] PointsOf(TroopType type, TribeType tribe) {
    var figure = _models.PlaceUnit(type, tribe, Colors.White);
    var points = new List<Vector3>();
    void Look(Node node, Transform3D parent) {
      var at = node is Node3D spatial ? parent * spatial.Transform : parent;
      if (node is MeshInstance3D { Mesh: { } mesh }) points.AddRange(mesh.GetFaces().Distinct().Select(point => at * point));
      foreach (var child in node.GetChildren()) Look(child, at);
    }
    Look(figure, Transform3D.Identity);
    figure.Free();
    return [.. points];
  }

  [Test]
  public void TestEveryPieceLiesOnTheBoard() {
    var types = Enum.GetValues<TroopType>().Where(type => ResourceLoader.Exists($"res://assets/models/{ModelLibrary.UnitFile(type)}.glb")).ToList();
    types.Count.ShouldBeGreaterThan(40);
    var wrong = new List<string>();
    foreach (var type in types) {
      var (points, shape) = (PointsOf(type, TribeType.Bardur), new Silhouette(_models, type, TribeType.Bardur, 1f));
      var ground = Lowest(points, Transform3D.Identity);
      foreach (var way in (Vector3[])[Vector3.Right, new Vector3(-1f, 0f, 1f).Normalized()]) {
        var fall = new Toppling(shape, 0f, way, 1.2f);
        var start = fall.At(0f);
        (start.Origin.Length() < 0.001f && start.Basis.IsEqualApprox(Basis.Identity)).ShouldBeTrue($"{type} moves before it falls");
        var pose = fall.At(Toppling.LENGTH);
        (pose.Basis.Y.Y < 0.45f).ShouldBeTrue($"{type} doesn't lie down");
        // Its sword can sink into the board, but it can't hang in the air.
        if (Lowest(points, pose) - ground is var gap && gap > 0.06f) wrong.Add($"{type} {gap:0.00}");
      }
    }
    string.Join(", ", wrong).ShouldBe("");
  }

  [Test]
  public void TestPiecesFallOneAfterTheOtherAndAreTakenAway() => WithBoard((board, state) => {
    var story = new MatchStory(state, board);
    var news = new List<string>();
    story.OnNews += (text, _, _) => news.Add(text);
    story.Tell(new PlayerEliminatedPacket { GameId = 77, PlayerId = ENEMY, Update = WithoutTheEnemy(state) });

    news.ShouldBe(["Bob has been eliminated!"]);
    Standing(board).ShouldBe([.. _mine, new Vector2I(5, 9)], ignoreOrder: true);
    Numbers(board).ShouldBe(0, "Nobody has hurt them");
    var act = ActOf(board);
    (act.FallenCount, act.IsProcessing()).ShouldBe((_theirs.Length, true));

    // From their capital on: every one has its own moment to hit the board.
    var pieces = act.GetChildren().OfType<Node3D>().ToList();
    var down = new float[pieces.Count];
    PlayOut(act, time => {
      for (var i = 0; i < pieces.Count; i++)
        if (down[i] == 0f && GodotObject.IsInstanceValid(pieces[i]) && pieces[i].Basis.Y.Normalized().Y < 0.2f) down[i] = time;
    }).ShouldBeInRange(2f, 5f);
    down.ShouldAllBe(time => time > 0f);
    down.ShouldBe(down.Order());
    down.Distinct().Count().ShouldBe(down.Length);
    (act.FallenCount, act.IsProcessing()).ShouldBe((0, false), "Nobody is on the board any more, and nothing costs");
  });

  [Test]
  public void TestLosingTheLastCityIsTheSame() => WithBoard((board, state) => {
    new MatchStory(state, board).Tell(new CityCapturedPacket { GameId = 77, PlayerId = ME, Position = _enemyHome, PreviousOwner = ENEMY, EliminatedPlayer = ENEMY, Update = WithoutTheEnemy(state) });
    ActOf(board).FallenCount.ShouldBe(_theirs.Length);
    Numbers(board).ShouldBe(0);
  });

  [Test]
  public void TestWhoWatchesInAHurryMissesIt() => WithBoard((board, state) => {
    board.Pace = 16f;
    new MatchStory(state, board).Tell(new PlayerEliminatedPacket { GameId = 77, PlayerId = ENEMY, Update = WithoutTheEnemy(state) });
    Standing(board).Count.ShouldBe(_mine.Length + 1);
    board.HasNode("LastAct").ShouldBeFalse();
  });

  [Test]
  public void TestTheWinnersHopFromTheCapitalOn() => WithBoard((board, state) => {
    board.Endings.Celebrate(state, winner: 0).ShouldBe(0f, "Nobody has won");
    var seconds = board.Endings.Celebrate(state, ME);
    seconds.ShouldBeInRange(2f, 4f);
    var act = ActOf(board);
    var (highest, first) = (_mine.ToDictionary(at => at, _ => 0f), new Dictionary<Vector2I, float>());
    var chips = 0;
    PlayOut(act, time => {
      foreach (var at in _mine) {
        var height = FigureAt(board, at).Position.Y;
        highest[at] = Mathf.Max(highest[at], height);
        if (height > 0.01f) first.TryAdd(at, time);
      }
      foreach (var at in _theirs) FigureAt(board, at).Position.Y.ShouldBe(0f, "They have nothing to celebrate");
      chips = Math.Max(chips, act.FindChildren("*", nameof(MultiMeshInstance3D), owned: false).Cast<MultiMeshInstance3D>().Sum(batch => batch.Multimesh.VisibleInstanceCount));
    }).ShouldBeInRange(seconds, 14f);

    highest.Values.ShouldAllBe(height => height > 0.3f);
    first.OrderBy(piece => piece.Value).Select(piece => piece.Key).ShouldBe(_mine, "Joy starts at home");
    foreach (var at in _mine) (FigureAt(board, at).Position, FigureAt(board, at).Rotation).ShouldBe((Vector3.Zero, Vector3.Zero));
    chips.ShouldBeInRange(60, 160);
    act.IsProcessing().ShouldBeFalse();
    act.GetChildren().Count(child => !child.IsQueuedForDeletion()).ShouldBe(0, "The table has been swept");
  });

  [Test]
  public void TestThePartyWaitsForWhoIsFalling() => WithBoard((board, state) => {
    var alone = board.Endings.Celebrate(state, ME);
    board.RenderFull(state);
    new MatchStory(state, board).Tell(new PlayerEliminatedPacket { GameId = 77, PlayerId = ENEMY, Update = WithoutTheEnemy(state) });
    board.Endings.Celebrate(state, ME).ShouldBeGreaterThan(alone + Toppling.HIT);
    var act = ActOf(board);
    while (act.FallsFor > 0.05f) {
      act.Advance(FRAME);
      FigureAt(board, _mine[0]).Position.Y.ShouldBe(0f);
    }
  });

  [Test]
  public void TestGoingBackInTimePutsEverythingInItsPlace() => WithBoard((board, state) => {
    new MatchStory(state, board).Tell(new PlayerEliminatedPacket { GameId = 77, PlayerId = ENEMY, Update = WithoutTheEnemy(state) });
    board.Endings.Celebrate(state, ME);
    var act = ActOf(board);
    for (var i = 0; i < 60; i++) act.Advance(FRAME);
    act.IsOver.ShouldBeFalse();

    state.LoadState(Match(), 100 + ME);
    board.RenderFull(state);
    (act.IsOver, act.FallenCount, act.IsProcessing()).ShouldBe((true, 0, false));
    act.GetChildren().ShouldAllBe(child => child.IsQueuedForDeletion());
    Standing(board).Count.ShouldBe(_mine.Length + _theirs.Length + 1);
    foreach (var at in _mine) FigureAt(board, at).Position.ShouldBe(Vector3.Zero);
  });
}
