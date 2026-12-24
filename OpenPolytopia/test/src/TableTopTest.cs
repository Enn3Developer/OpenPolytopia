namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Godot;
using Shouldly;

/// <summary>What is on the table around the board: where it is, on which days, and what it does when somebody touches it.</summary>
public class TableTopTest(Node testScene) : TestClass(testScene) {
  private const float FRAME = 1f / 60f;
  private readonly ModelLibrary _models = new();
  private static readonly DateTime _anyDay = new(2026, 6, 10, 13, 0, 0);
  private static readonly (string Name, DateTime Day)[] _days = [
    ("any day", _anyDay), ("Christmas Eve", new(2026, 12, 24, 10, 0, 0)), ("New Year's Eve", new(2026, 12, 31, 23, 40, 0)), ("Halloween", new(2026, 10, 31, 21, 0, 0)), ("spring", new(2026, 4, 4, 12, 0, 0)),
  ];

  /// <summary>A table on some day, with a board of some size on it.</summary>
  private void WithTable(DateTime day, uint size, Action<TableTop, RoomLight> test) {
    var settings = Settings.Instance!;
    var light = settings.Light;
    settings.Light = TableLight.LikeOutside;
    TableClock.Set(day);
    var room = GD.Load<PackedScene>("res://assets/stage/stage.tscn").Instantiate<RoomLight>();
    TestScene.AddChild(room);
    var table = new TableTop(_models, room);
    TestScene.AddChild(table);
    try {
      table.Lay(size);
      test(table, room);
    }
    finally {
      table.Free();
      room.Free();
      settings.Light = light;
      TableClock.Set(null);
    }
  }

  private static List<TableThing> ThingsOn(TableTop table) => [.. table.GetChildren().OfType<TableThing>()];

  private static IEnumerable<Vector3> Corners(TableThing thing) => Enumerable.Range(0, 8).Select(i => thing.Transform * thing.Body.GetEndpoint(i));

  /// <summary>The corners of what a thing takes up on the cloth, one after the other.</summary>
  private static Vector2[] Footprint(TableThing thing) {
    var (low, high) = (thing.Body.Position, thing.Body.End);
    return [.. ((float X, float Z)[])[(low.X, low.Z), (high.X, low.Z), (high.X, high.Z), (low.X, high.Z)] is var box ? box.Select(p => thing.Transform * new Vector3(p.X, 0f, p.Z)).Select(p => new Vector2(p.X, p.Z)) : []];
  }

  /// <summary>Two things of the same kind have names with a number after them.</summary>
  private static string KindOf(TableThing thing) => thing.Name.ToString().TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

  [Test]
  public void TestTheCalendar() {
    Occasion On(int month, int day) => Occasions.On(new DateTime(2026, month, day));
    (On(12, 7), On(12, 8), On(12, 24), On(12, 30), On(1, 6), On(1, 7)).ShouldBe((Occasion.None, Occasion.Winter, Occasion.Winter, Occasion.Winter, Occasion.Winter, Occasion.None));
    (On(12, 31), On(1, 1), On(1, 2)).ShouldBe((Occasion.Winter | Occasion.NewYear, Occasion.Winter | Occasion.NewYear, Occasion.Winter));
    (On(10, 23), On(10, 24), On(11, 2), On(11, 3)).ShouldBe((Occasion.None, Occasion.Halloween, Occasion.Halloween, Occasion.None));
    (On(3, 19), On(3, 20), On(4, 30), On(5, 1)).ShouldBe((Occasion.None, Occasion.Spring, Occasion.Spring, Occasion.None));

    int Presents(int month, int day) => Occasions.Presents(new DateTime(2026, month, day));
    (Presents(12, 7), Presents(12, 8), Presents(12, 12), Presents(12, 23), Presents(12, 24), Presents(12, 31), Presents(1, 6), Presents(1, 7)).ShouldBe((0, 1, 2, 4, 5, 5, 5, 0));
    Occasions.CanOpenPresents(new DateTime(2026, 12, 24)).ShouldBeFalse("Not before tomorrow");
    (Occasions.CanOpenPresents(new DateTime(2026, 12, 25)), Occasions.CanOpenPresents(new DateTime(2027, 1, 3)), Occasions.CanOpenPresents(new DateTime(2026, 6, 25))).ShouldBe((true, true, false));
  }

  [Test]
  public void TestEverythingHasItsPlaceAroundAnyBoard() {
    // Away from the eyes of who looks at the board, and down.
    var view = -IsometricCamera.View.Z;
    var wrong = new SortedDictionary<string, SortedSet<int>>();
    void Complain(string about, int size) => (wrong.TryGetValue(about, out var sizes) ? sizes : wrong[about] = []).Add(size);
    foreach (var (name, day) in _days) {
      foreach (var size in Enumerable.Range((int)LobbyRules.MIN_WORLD_SIZE, (int)(LobbyRules.MAX_WORLD_SIZE - LobbyRules.MIN_WORLD_SIZE) + 1)) {
        WithTable(day, (uint)size, (table, _) => {
          var (low, high) = (-0.5f, size - 0.5f);
          var things = ThingsOn(table).Where(thing => thing.Position.Y < 0f).ToList();
          things.Count.ShouldBeGreaterThan(10);
          foreach (var thing in things) {
            foreach (var corner in Corners(thing)) {
              // What each of its corners hides from the player.
              var hidden = corner + (view * ((corner.Y - BoardRenderer.LAND_TOP_Y) / -view.Y));
              if (corner.Y > BoardRenderer.LAND_TOP_Y && hidden.X > low && hidden.X < high && hidden.Z > low && hidden.Z < high) Complain($"{thing.Name} hides the board, {name}", size);
              if (corner.X > low - 0.34f && corner.X < high + 0.34f && corner.Z > low - 0.34f && corner.Z < high + 0.34f) Complain($"{thing.Name} is in the tray, {name}", size);
            }
          }
          // Whatever is as flat as paper can lie below something else.
          var solid = things.Where(thing => thing.Body.End.Y > 0.03f).Select(thing => (Name: KindOf(thing), Shape: Footprint(thing))).ToList();
          for (var i = 0; i < solid.Count; i++) {
            for (var k = i + 1; k < solid.Count; k++) {
              // Presents belong under the branches of the fir.
              var pair = (solid[i].Name, solid[k].Name);
              if (pair is ("fir", "present" or "parcel") || Geometry2D.IntersectPolygons(solid[i].Shape, solid[k].Shape).Count == 0) continue;
              Complain($"{pair.Item1} and {pair.Item2} are in the same place, {name}", size);
            }
          }
        });
      }
    }
    string.Join("; ", wrong.Select(about => $"{about.Key} ({about.Value.Count} sizes, from {about.Value.Min})")).ShouldBe("");
  }

  // Hands on the table -------------------------------------------------------------------------------------------

  /// <summary>The first thing on the table with this name.</summary>
  private static T The<T>(TableTop table) where T : TableThing => ThingsOn(table).OfType<T>().First();

  /// <summary>Lets a thing finish what it's doing. Returns how long it took.</summary>
  private static float Rest(TableThing thing, Action? everyFrame = null) {
    var time = 0f;
    while (thing.IsMoving && time < 20f) {
      thing.Advance(FRAME);
      time += FRAME;
      everyFrame?.Invoke();
    }
    return time;
  }

  /// <summary>Every point of everything that can be seen of a thing and stands on the cloth, seen from its own place.</summary>
  private static List<(Node3D Mesh, Vector3[] Points)> PointsOf(TableThing thing) {
    var found = new List<(Node3D, Vector3[])>();
    void Look(Node node) {
      if (node is Wisp) return;
      if (node is MeshInstance3D { Mesh: { } mesh } piece) found.Add((piece, [.. mesh.GetFaces().Distinct()]));
      foreach (var child in node.GetChildren()) Look(child);
    }
    Look(thing);
    return found;
  }

  /// <summary>How low a thing goes: 0 is on the cloth.</summary>
  private static float LowestOf(TableThing thing, List<(Node3D Mesh, Vector3[] Points)> parts) => parts.Where(part => part.Mesh.IsVisibleInTree()).Min(part => {
    var there = thing.GlobalTransform.AffineInverse() * part.Mesh.GlobalTransform;
    return part.Points.Min(point => (there * point).Y);
  });

  [Test]
  public void TestWhateverIsTouchedMovesAndComesToRest() {
    foreach (var (name, day) in _days) {
      WithTable(day, 11, (table, _) => {
        foreach (var thing in ThingsOn(table)) thing.IsProcessing().ShouldBeFalse($"{thing.Name} costs something while nobody touches it, {name}");
        foreach (var thing in ThingsOn(table).Where(thing => thing.CanBeTouched)) {
          // Who has touched the first die has thrown the second one too.
          Rest(thing);
          for (var touch = 0; touch < 2; touch++) {
            thing.Poke();
            (thing.IsMoving, thing.IsProcessing()).ShouldBe((true, true), $"{thing.Name} doesn't move, {name}");
            Rest(thing).ShouldBeInRange(0.1f, 7f, $"{thing.Name}, {name}");
            (thing.IsMoving, thing.IsProcessing()).ShouldBe((false, false), $"{thing.Name} never stops, {name}");
          }
        }
      });
    }
  }

  [Test]
  public void TestNothingGoesThroughTheTable() {
    foreach (var (name, day) in _days.Append(("Christmas", new(2026, 12, 25, 10, 0, 0)))) {
      WithTable(day, 11, (table, _) => {
        // One of every kind is enough.
        foreach (var thing in ThingsOn(table).Where(thing => thing.CanBeTouched).DistinctBy(KindOf)) {
          var parts = PointsOf(thing);
          var before = LowestOf(thing, parts);
          for (var touch = 0; touch < 2; touch++) {
            thing.Poke();
            parts = PointsOf(thing);
            var (lowest, frame) = (float.MaxValue, 0);
            Rest(thing, () => {
              if (frame++ % 4 == 0) lowest = Mathf.Min(lowest, LowestOf(thing, parts));
            });
            lowest.ShouldBeGreaterThan(before - 0.035f, $"{thing.Name} goes through the table, {name}");
            LowestOf(thing, parts).ShouldBe(before, 0.02f, $"{thing.Name} doesn't lie on the table any more, {name}");
          }
        }
      });
    }
  }

  [Test]
  public void TestTheDiceAreThrownTogether() => WithTable(_anyDay, 11, (table, _) => {
    var dice = ThingsOn(table).OfType<Die>().ToList();
    dice.Count.ShouldBe(2);
    var seen = new HashSet<int>();
    for (var i = 0; i < 24; i++) {
      dice[i % 2].Poke();
      dice.ShouldAllBe(die => die.IsMoving, "Who takes one takes both");
      foreach (var die in dice) {
        Rest(die);
        die.Pips.ShouldBeInRange(1, 6);
        seen.Add(die.Pips);
      }
    }
    seen.Count.ShouldBeGreaterThan(3, "They always fall on the same faces");
  });

  [Test]
  public void TestTheCoinFallsOnBothSides() => WithTable(_anyDay, 11, (table, _) => {
    var coin = The<Coin>(table);
    var piece = coin.GetChild(0).GetChild<Node3D>(0);
    var heads = 0;
    for (var i = 0; i < 30; i++) {
      coin.Poke();
      Rest(coin);
      piece.Basis.Y.Dot(Vector3.Up).ShouldBe(coin.IsHeads ? 1f : -1f, 0.01f, "What it says isn't what can be seen");
      if (coin.IsHeads) heads++;
    }
    heads.ShouldBeInRange(1, 29);
  });

  [Test]
  public void TestTheNeedleFindsTheNorthAgain() => WithTable(_anyDay, 11, (table, _) => {
    var compass = The<CompassThing>(table);
    var needle = compass.GetChild(0).GetChild<Node3D>(1);
    var north = needle.Rotation.Y;
    var farthest = 0f;
    compass.Poke();
    Rest(compass, () => farthest = Mathf.Max(farthest, Mathf.Abs(Mathf.AngleDifference(north, needle.Rotation.Y))));
    farthest.ShouldBeGreaterThan(1f);
    Mathf.AngleDifference(north, needle.Rotation.Y).ShouldBe(0f, 0.001f);
  });

  [Test]
  public void TestThePencilRollsAwayAndBack() => WithTable(_anyDay, 11, (table, _) => {
    var pencil = The<Pencil>(table);
    var piece = pencil.GetChild(0).GetChild<Node3D>(0);
    var (place, body) = (piece.Position, pencil.Body);
    pencil.Poke();
    Rest(pencil);
    piece.Position.DistanceTo(place).ShouldBeInRange(0.3f, 0.6f);
    pencil.Body.GetCenter().DistanceTo(body.GetCenter()).ShouldBeInRange(0.3f, 0.6f, "It has to be touched where it is now");
    pencil.Poke();
    Rest(pencil);
    piece.Position.DistanceTo(place).ShouldBeLessThan(0.01f);
    pencil.Body.GetCenter().DistanceTo(body.GetCenter()).ShouldBeLessThan(0.01f);
  });

  [Test]
  public void TestTheCandleGoesOutAndLightsAgain() => WithTable(new DateTime(2026, 6, 10, 23, 30, 0), 11, (table, room) => {
    var candle = The<Candle>(table);
    RoomLight.IsCandleLit.ShouldBeTrue("It's dark");
    candle.Poke();
    Rest(candle).ShouldBeGreaterThan(Wisp.LIFE - 0.1f, "The smoke goes up for a while");
    RoomLight.IsCandleLit.ShouldBeFalse();
    candle.Poke();
    Rest(candle);
    RoomLight.IsCandleLit.ShouldBeTrue();
  });

  [Test]
  public void TestTheFirShinesWhenItIsDark() {
    Color GlowOf(TableTop table) => The<Fir>(table).GetChild(0).GetChild(0).GetChildren().OfType<GeometryInstance3D>().First().GetInstanceShaderParameter("flash").AsColor();
    Vector3 OnTheCloth(RoomLight room) => room.Cloth!.GetShaderParameter("lantern_light").AsVector3();
    var pools = new List<float>();
    foreach (var (hour, isDark) in ((int, bool)[])[(12, false), (22, true)]) {
      WithTable(new DateTime(2026, 12, 24, hour, 30, 0), 11, (table, room) => {
        room.Cloth = new ShaderMaterial();
        (GlowOf(table).A > 0f).ShouldBe(isDark, $"At {hour}");
        pools.Add(OnTheCloth(room).Length());
        // After the holidays nothing is left of it.
        TableClock.Set(new DateTime(2027, 1, 20, 22, 30, 0));
        room.Follow(0f);
        table.Refresh();
        OnTheCloth(room).ShouldBe(Vector3.Zero);
      });
    }
    pools[1].ShouldBeGreaterThan(pools[0] * 1.5f, "By day nobody notices what it does to the cloth");
  }

  [Test]
  public void TestPresentsWaitForTheDay() {
    WithTable(new DateTime(2026, 12, 24, 23, 59, 0), 11, (table, _) => {
      var present = The<Present>(table);
      present.Poke();
      Rest(present);
      present.IsOpen.ShouldBeFalse("Not before tomorrow");
      // Whoever stays up until midnight can open it.
      TableClock.Set(new DateTime(2026, 12, 25, 0, 0, 30));
      table.Refresh();
      The<Present>(table).ShouldBeSameAs(present);
      present.Poke();
      Rest(present);
      present.IsOpen.ShouldBeTrue();
    });
  }

  [Test]
  public void TestTheNotebookFollowsWhoReadsIt() => WithTable(_anyDay, 11, (table, _) => {
    var (notebook, asked) = (The<Notebook>(table), 0);
    notebook.Poke();
    Rest(notebook);
    notebook.IsOpen.ShouldBeTrue("Nobody listens: it opens on its own");
    notebook.Poke();
    Rest(notebook);
    notebook.IsOpen.ShouldBeFalse();

    void Ask() => asked++;
    table.NotebookTouched += Ask;
    notebook.Poke();
    (asked, notebook.IsOpen).ShouldBe((1, false), "Whoever listens decides");
    table.ShowNotebook(true);
    notebook.IsOpen.ShouldBeTrue();
    // Another board, and another table: it's still the same reader.
    table.Lay(14);
    The<Notebook>(table).ShouldNotBeSameAs(notebook);
    The<Notebook>(table).IsOpen.ShouldBeTrue();
    table.ShowNotebook(false);
    The<Notebook>(table).IsOpen.ShouldBeFalse();
    table.NotebookTouched -= Ask;
  });

  [Test]
  public void TestTheNewYearBeginsAtMidnight() {
    Timer? Countdown(TableTop table) => table.GetChildren().OfType<Timer>().SingleOrDefault();
    WithTable(new DateTime(2026, 12, 31, 23, 30, 0), 11, (table, _) => {
      Countdown(table).ShouldBeNull("There is still time");
      TableClock.Set(new DateTime(2026, 12, 31, 23, 59, 45));
      table.Refresh();
      table.Refresh();
      var countdown = Countdown(table).ShouldNotBeNull();
      countdown.WaitTime.ShouldBeInRange(13.0, 15.0);

      var began = 0;
      table.YearBegan += () => began++;
      TableClock.Set(new DateTime(2027, 1, 1, 0, 0, 0));
      countdown.EmitSignal(Timer.SignalName.Timeout);
      (began, The<AlarmClock>(table).IsMoving, The<Goblets>(table).IsMoving).ShouldBe((1, true, true));
      table.Refresh();
      table.GetChildren().OfType<Timer>().ShouldAllBe(timer => timer.IsQueuedForDeletion(), "Once a year is enough");
    });
  }

  [Test]
  public void TestAFingerFindsWhatIsThere() {
    var way = -IsometricCamera.View.Z;
    foreach (var (name, day) in _days) {
      WithTable(day, 16, (table, _) => {
        foreach (var thing in ThingsOn(table).Where(thing => thing.CanBeTouched)) {
          var found = table.ThingAt((thing.Transform * thing.Body.GetCenter()) - (way * 40f), way).ShouldNotBeNull($"{thing.Name} can't be touched, {name}");
          // What lies in front of it is touched instead.
          if (found != thing) Footprint(found).Average(p => p.X + p.Y).ShouldBeGreaterThan(Footprint(thing).Average(p => p.X + p.Y), $"{found.Name} is behind {thing.Name}, {name}");
        }
        for (var x = 0; x < 16; x++) for (var y = 0; y < 16; y++)
          table.ThingAt(new Vector3(x, BoardRenderer.LAND_TOP_Y, y) - (way * 40f), way).ShouldBeNull($"The board belongs to the match: ({x}, {y}), {name}");
      });
    }
  }

  [Test]
  public void TestOnlyAClickIsATouch() {
    TableClock.Set(_anyDay);
    var root = new Node3D();
    var (board, camera) = (new BoardRenderer { Name = "BoardRenderer" }, new IsometricCamera());
    TestScene.AddChild(root);
    try {
      root.AddChild(board);
      root.AddChild(camera);
      camera.ConfigureBounds(11, BoardRenderer.TILE_SIZE);
      camera.FocusOnTile(new Vector2I(10, 5), instant: true);
      board.Things.Lay(11);
      var coin = The<Coin>(board.Things);
      Vector2 On(Vector3 place) => camera.Camera.UnprojectPosition(place);
      void Press(Vector2 at, bool down) => camera._UnhandledInput(new InputEventMouseButton { Position = at, ButtonIndex = MouseButton.Left, Pressed = down });
      bool IsHand() => (bool)typeof(IsometricCamera).GetField("_isHand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(camera)!;
      var spot = On(coin.GlobalTransform * coin.Body.GetCenter());

      camera._UnhandledInput(new InputEventMouseMotion { Position = spot });
      IsHand().ShouldBeTrue("The pointer says what can be touched");
      camera._UnhandledInput(new InputEventMouseMotion { Position = On(new Vector3(5f, BoardRenderer.LAND_TOP_Y, 5f)) });
      IsHand().ShouldBeFalse();

      Press(spot, down: true);
      camera._UnhandledInput(new InputEventMouseMotion { Position = spot + new Vector2(60f, 0f) });
      Press(spot + new Vector2(60f, 0f), down: false);
      Press(spot, down: false);
      coin.IsMoving.ShouldBeFalse("The table was moved, not touched");

      Press(spot, down: true);
      coin.IsMoving.ShouldBeFalse("It isn't a click yet");
      Press(spot, down: false);
      coin.IsMoving.ShouldBeTrue();
    }
    finally {
      root.Free();
      TableClock.Set(null);
    }
  }

  [Test]
  public void TestTheCardsSpeakAndGetOutOfTheWay() => WithTable(_anyDay, 11, (table, _) => {
    var eye = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 14f, Basis = IsometricCamera.View, Position = new Vector3(5f, 0f, 5f) + (IsometricCamera.View.Z * 30f) };
    table.AddChild(eye);
    eye.MakeCurrent();
    var (deck, saying) = (The<CardDeck>(table), table.GetChildren().OfType<SayingCard>().Single());
    saying.IsShown.ShouldBeFalse();
    deck.Poke();
    Rest(deck);
    saying.IsShown.ShouldBeTrue();
    var first = saying.Words;
    Sayings.Advice.Concat(Sayings.Humor).ShouldContain(first);
    saying.IsProcessingInput().ShouldBeTrue();

    // A click somewhere else, and it leaves.
    saying._Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
    saying.IsProcessingInput().ShouldBeFalse();
    deck.Poke();
    Rest(deck);
    (saying.IsShown, saying.Words != first).ShouldBe((true, true), "The next one says something else");
    table.Visible = false;
    saying.IsShown.ShouldBeFalse("Nobody is at the table any more");
    table.Visible = true;
  });
}
