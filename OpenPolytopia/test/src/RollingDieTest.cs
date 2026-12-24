namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>The die on the sign of a table, thrown again and again.</summary>
public class RollingDieTest(Node testScene) : TestClass(testScene) {
  private const float HALF = 0.17f, FRAME = 1f / 60f;
  private static readonly Dictionary<int, Vector3> _faces = new() {
    [1] = Vector3.Back, [2] = Vector3.Down, [3] = Vector3.Right, [4] = Vector3.Left, [5] = Vector3.Up, [6] = Vector3.Forward,
  };

  private static float Lowest(Transform3D body) => (
    from x in (float[])[-HALF, HALF] from y in (float[])[-HALF, HALF] from z in (float[])[-HALF, HALF] select (body * new Vector3(x, y, z)).Y).Min();

  [Test]
  public void TestEveryThrowIsAnotherOneAndEndsOnAFace() {
    var die = new RollingDie(() => { }, "Throw it");
    TestScene.AddChild(die);
    var landings = 0;
    die.Landed += () => landings++;
    try {
      HashSet<int> seen = [];
      for (var i = 1; i <= 100; i++) {
        var before = die.Pips;
        die.Throw();
        (die.IsInTheAir, die.IsRolling).ShouldBe((true, true));
        var (turn, highest) = (die.Body.Basis.GetRotationQuaternion(), 0f);
        var frames = 0;
        for (; die.IsRolling; frames++) {
          die.Advance(FRAME);
          var now = die.Body.Basis.GetRotationQuaternion();
          turn.AngleTo(now).ShouldBeLessThan(Mathf.DegToRad(20f), "It turns: it never jumps from one side to another");
          Lowest(die.Body).ShouldBeGreaterThan(-0.001f, "It can't go into the wood");
          (turn, highest) = (now, Mathf.Max(highest, die.Body.Origin.Y));
        }
        landings.ShouldBe(i);
        (frames * FRAME).ShouldBeInRange(1.2f, 1.8f, "Long enough to enjoy it");
        highest.ShouldBeGreaterThan(HALF * 4f);

        die.Pips.ShouldNotBe(before);
        seen.Add(die.Pips);
        (die.Body.Basis * _faces[die.Pips]).DistanceTo(Vector3.Up).ShouldBeLessThan(0.001f, $"{die.Pips} should be up");
        die.Body.Origin.DistanceTo(new Vector3(0f, HALF, 0f)).ShouldBeLessThan(0.001f, "Back to its place");
        die.Advance(FRAME);
        die.IsRolling.ShouldBeFalse();
      }
      seen.Count.ShouldBe(6);
    }
    finally { die.QueueFree(); }
  }

  [Test]
  public void TestItCanBeThrownAgainWhileItBounces() {
    var die = new RollingDie(() => { }, "Throw it");
    TestScene.AddChild(die);
    try {
      die.Throw();
      while (die.IsInTheAir) die.Advance(FRAME);
      for (var i = 0; i < 8; i++) die.Advance(FRAME);
      var before = die.Body;
      die.Throw();
      die.Advance(0.001f);
      die.Body.Origin.DistanceTo(before.Origin).ShouldBeLessThan(0.02f, "It leaps from where it is");
      while (die.IsRolling) die.Advance(FRAME);
      (die.Body.Basis * _faces[die.Pips]).Y.ShouldBe(1f, 0.001f);
    }
    finally { die.QueueFree(); }
  }
}
