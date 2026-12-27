namespace OpenPolytopia;

using System.Linq;
using Chickensoft.GoDotTest;
using Godot;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;
using Shouldly;

/// <summary>A match on film, without anybody who watches it.</summary>
public class FilmTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 11, ANNA = 1, BEN = 2;

  /// <summary>A match in which nothing happens but turns: every one has two frames.</summary>
  private static Film Of(int turns) {
    var recorder = new ReplayRecorder(SIZE, 30, [ANNA, BEN]);
    recorder.Add(new ReplayFrame {
      Event = ReplayEvent.Board, Player = ANNA, Numbers = [1],
      Update = new GameUpdate { Players = [.. new[] { ANNA, BEN }.Select(id => new GamePlayerData { PlayerId = id, Alive = true, Score = 100 })], Tiles = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => new TileUpdate { Index = (uint)i })] },
    });
    for (var turn = 2u; turn <= turns; turn++) {
      recorder.Add(ReplayFrame.Of(new TurnStartedPacket { Turn = turn, PlayerId = ANNA }, new GameUpdate { Players = [new GamePlayerData { PlayerId = ANNA, Alive = true, Score = 100 * (int)turn }] })!);
      recorder.Add(ReplayFrame.Of(new TurnStartedPacket { Turn = turn, PlayerId = BEN }, new GameUpdate())!);
    }
    return new Film(new MatchReplayPacket {
      Result = GameActionResult.Ok, GameId = 7, GridSize = SIZE, StaticTerrain = new byte[SIZE * SIZE], CompressedFrames = recorder.ToArray(),
      Players = [new() { PlayerId = ANNA, Name = "Anna", Paint = 3 }, new() { PlayerId = BEN, Name = "Ben" }],
    });
  }

  [Test]
  public void TestItGoesOnAtItsOwnPace() {
    var film = Of(4);
    (film.IsEmpty, film.IsMoving, film.Told, film.LastTurn, film.Moment, film.Speed).ShouldBe((false, true, 1, 4u, 0f, 1f));
    film.IsDue.ShouldBeTrue("Nobody waits at the beginning");
    film.Next().Turn.ShouldBe(2u);
    film.IsDue.ShouldBeFalse();
    film.Pass(0.27f);
    film.IsDue.ShouldBeFalse("A turn takes a little longer than that");
    film.Pass(0.02f);
    film.IsDue.ShouldBeTrue();
    // Whoever walks for longer is waited for, and nobody else.
    film.Next();
    film.WaitFor(0.1f);
    film.WaitFor(0f);
    film.Pass(0.28f);
    film.IsDue.ShouldBeTrue();
    film.Next();
    film.WaitFor(1f);
    film.Pass(1f);
    film.IsDue.ShouldBeFalse();
    film.Pass(0.2f);
    while (!film.IsAtTheEnd) film.Next();
    film.IsOver.ShouldBeFalse("The last one has to be seen, too");
    film.Pass(10f);
    (film.IsOver, film.IsDue, film.Moment).ShouldBe((true, false, 1f));
  }

  [Test]
  public void TestAnyMomentCanBeFound() {
    var film = Of(4);
    // Frame 1 is the board, 2 and 3 belong to turn 2, and so on.
    (film.TurnFrom(1, forward: true), film.TurnFrom(2, forward: true), film.TurnFrom(3, forward: true), film.TurnFrom(6, forward: true)).ShouldBe((2, 4, 4, 7));
    (film.TurnFrom(7, forward: false), film.TurnFrom(6, forward: false), film.TurnFrom(3, forward: false), film.TurnFrom(1, forward: false)).ShouldBe((6, 4, 2, 1));
    (film.At(0f), film.At(1f), film.At(0.55f)).ShouldBe((1, 7, 4));
    film.JumpTo(400);
    (film.Told, film.IsAtTheEnd, film.Still().Turn).ShouldBe((7, true, 4u));
    film.JumpTo(-3);
    film.Told.ShouldBe(1, "Before the first one there isn't even a board");
    film.JumpTo(4);
    var still = film.Still();
    (still.Turn, still.Players.Count, still.Players[0].Name, still.Players[0].Paint, still.Players[0].Score).ShouldBe((3u, 2, "Anna", (byte)3, 300));
    film.Scores().Select(sample => (sample.Turn, sample.Scores[0])).ShouldBe([(1u, 100), (2u, 200), (3u, 300), (4u, 400), (4u, 400)]);
  }

  [Test]
  public void TestALongOneIsInAHurry() {
    Of(20).Speed.ShouldBe(1f);
    var film = Of(600);
    film.Speed.ShouldBe(4f, "Nobody has more than some minutes for a match that is over");
    foreach (var speed in new[] { 8f, 16f, 1f, 2f }) {
      film.ChangeSpeed();
      film.Speed.ShouldBe(speed);
    }
  }

  [Test]
  public void TestABrokenOneIsEmpty() {
    var film = new Film(new MatchReplayPacket { GridSize = SIZE, StaticTerrain = new byte[SIZE * SIZE], Players = [], CompressedFrames = [0, 1, 2] });
    (film.IsEmpty, film.IsMoving, film.Told, film.IsAtTheEnd).ShouldBe((true, false, 0, true));
  }
}
