namespace OpenPolytopia;

using Server;
using Shouldly;

public class DoormanTest {
  [Fact]
  public void TestWhoeverGuessesHasToDoItSlowly() {
    var (doorman, now) = (new Doorman(), DateTimeOffset.UnixEpoch);
    for (var i = 0; i < 60; i++) doorman.MayTry("10.0.0.1", now.AddSeconds(i * 0.5)).ShouldBeTrue($"Try {i + 1}");
    doorman.MayTry("10.0.0.1", now.AddSeconds(31)).ShouldBeFalse();
    doorman.MayTry("10.0.0.2", now.AddSeconds(31)).ShouldBeTrue("They have nothing to do with it");

    doorman.MayTry("10.0.0.1", now.AddSeconds(60)).ShouldBeTrue("The first one was a minute ago");
    doorman.MayTry("10.0.0.1", now.AddSeconds(60)).ShouldBeFalse("The second one wasn't");
    doorman.MayTry("10.0.0.1", now.AddMinutes(2)).ShouldBeTrue();
  }
}
