namespace OpenPolytopia;

using System.Linq;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>Two cubes for all the days of a month.</summary>
public class DayCalendarTest(Node testScene) : TestClass(testScene) {
  [Test]
  public void TestTheCubesCanShowEveryDay() {
    var calendar = new DayCalendar(1);
    TestScene.AddChild(calendar);
    try {
      foreach (var day in Enumerable.Range(1, 31).Append(1)) {
        calendar.Turn(day);
        var frames = 0;
        while (calendar.IsProcessing() && frames++ < 300) calendar.Advance(1f / 60f);
        frames.ShouldBeLessThan(150);
        (calendar.Day, calendar.Read()).ShouldBe((day, $"{day:00}"));
      }
    }
    finally { calendar.QueueFree(); }
  }

  [Test]
  public void TestTheCubesNeverGoThroughEachOther() {
    var calendar = new DayCalendar(1);
    TestScene.AddChild(calendar);
    try {
      var cubes = calendar.GetChildren().OfType<SubViewport>().Single().GetChildren().OfType<Node3D>().TakeLast(2).ToList();
      foreach (var day in (int[])[3, 6, 13, 16, 2, 25, 31, 1]) {
        calendar.Turn(day);
        for (var frames = 0; calendar.IsProcessing() && frames < 300; frames++) {
          calendar.Advance(1f / 60f);
          // Spheres inside of them: half a side is 0.25.
          cubes[0].Position.DistanceTo(cubes[1].Position).ShouldBeGreaterThan(0.5f, $"On the way to {day}");
        }
      }
    }
    finally { calendar.QueueFree(); }
  }
}
