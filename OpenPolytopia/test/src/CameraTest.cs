namespace OpenPolytopia;

using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>Where the camera goes, and what the pointer holds on to: all of it without a screen.</summary>
public class CameraTest(Node testScene) : TestClass(testScene) {
  private static float Pass(CameraRig rig, float seconds) {
    for (var time = 0f; time < seconds; time += 0.02f) rig.GoOn(0.02f, 12f, 11f);
    return rig.Left;
  }

  [Test]
  public void TestItStaysOverTheBoard() {
    var rig = new CameraRig();
    rig.Fit(11);
    (rig.Goal, rig.GoalSize) = (new Vector3(100f, 5f, -100f), 100f);
    rig.Goal.ShouldBe(new Vector3(11.35f, 0f, -1.35f), "A little more than a tile over the edge");
    rig.GoalSize.ShouldBe(CameraRig.FAR);
    rig.GoalSize = 0.1f;
    rig.GoalSize.ShouldBe(CameraRig.CLOSEST);
    rig.Fit(30);
    rig.GoalSize = 100f;
    rig.GoalSize.ShouldBe(34.5f, 0.01f, "All of a big board has to fit");
    // A smaller board brings it back at once: there is nothing else to look at.
    rig.Arrive();
    rig.Fit(11);
    (rig.Size, rig.Goal.X).ShouldBe((CameraRig.FAR, 11.35f));
  }

  [Test]
  public void TestItGetsThereWithoutJumping() {
    var rig = new CameraRig();
    rig.Fit(20);
    rig.StartFrom(new Vector3(2f, 0f, 2f), CameraRig.USUAL);
    rig.Goal = new Vector3(12f, 0f, 2f);
    rig.GoOn(0.02f, 12f, 11f).ShouldBeTrue();
    rig.Place.X.ShouldBeInRange(2.1f, 5f, "It has only just left");
    Pass(rig, 2f).ShouldBe(0f);
    (rig.Place, rig.GoOn(0.02f, 12f, 11f)).ShouldBe((rig.Goal, false), "It lies still then, down to the last digit");
  }

  [Test]
  public void TestABlowIsOverInAMoment() {
    var shake = new CameraShake();
    shake.IsGoingOn.ShouldBeFalse();
    shake.Add(0.10f, 0.16f);
    shake.Add(0.02f, 0.05f);
    shake.GoOn(0.01f).Length().ShouldBeInRange(0.02f, 0.14f, "The second one is weaker, and doesn't matter");
    shake.GoOn(0.10f);
    shake.IsGoingOn.ShouldBeTrue();
    shake.GoOn(0.10f).ShouldBe(Vector2.Zero);
    shake.IsGoingOn.ShouldBeFalse();
  }

  [Test]
  public void TestAFingerThatRestsMeansTheSameTile() {
    var (grip, lost, tile) = (new Grip(), 0, new Vector2I(3, 4));
    grip.Lost += () => lost++;
    grip.Move(new Vector2(100f, 100f), 16f);
    grip.Hold(tile);
    grip.CountClick();
    (grip.Tile, grip.IsSameClick, grip.Covers(new Vector2(110f, 100f), 16f), grip.Covers(new Vector2(130f, 100f), 16f)).ShouldBe((tile, true, true, false));
    grip.Move(new Vector2(110f, 105f), 16f);
    (grip.Tile, lost).ShouldBe((tile, 0), "Hands aren't made of stone");
    // The board slides away below it by itself, and it still means the same.
    grip.Follow();
    grip.Move(new Vector2(122f, 105f), 16f);
    grip.Tile.ShouldBe(tile);
    grip.Move(new Vector2(160f, 105f), 16f);
    (grip.Tile, grip.IsSameClick, lost).ShouldBe(((Vector2I?)null, false, 1));
    // Whoever moves the board with two fingers aims at something else, too.
    grip.Hold(tile);
    grip.Slip(new Vector2(5f, 0f), 16f);
    grip.Tile.ShouldBe(tile);
    grip.Slip(new Vector2(15f, 0f), 16f);
    (grip.Tile, lost).ShouldBe(((Vector2I?)null, 2));
  }

  [Test]
  public void TestATileComesOutTheShortestWay() {
    var screen = new Rect2(0f, 0f, 1280f, 720f);
    var card = new Rect2(16f, 420f, 360f, 280f);
    WayOut.Find(new Vector2(800f, 300f), 80f, screen, [card], []).ShouldBeNull("Nothing covers it");
    var middle = new Vector2(340f, 600f);
    var right = WayOut.Find(middle, 80f, screen, [card], []).ShouldNotBeNull();
    (right.X, right.Y).ShouldSatisfyAllConditions(way => way.X.ShouldBeInRange(80f, 120f), way => way.Y.ShouldBe(0f));
    // With something else there it goes up.
    var up = WayOut.Find(middle, 80f, screen, [card], [new Rect2(380f, 300f, 700f, 400f)]).ShouldNotBeNull();
    (up.X, up.Y < -150f).ShouldBe((0f, true));
    WayOut.Find(middle, 80f, screen, [card], [new Rect2(380f, 0f, 900f, 720f), new Rect2(0f, 0f, 380f, 420f)]).ShouldBeNull("There is no place left");
  }
}
