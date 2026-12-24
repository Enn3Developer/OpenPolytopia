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
    var table = new TableTop(new ModelLibrary(), room);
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
}
