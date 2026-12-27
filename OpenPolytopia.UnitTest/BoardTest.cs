namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>The pieces on the board, and everything that belongs to them, without anybody who plays with them.</summary>
public class BoardTest {
  private readonly Board _board = new(Field.SMALL, GameData.Current);

  /// <summary>A centipede, its head first.</summary>
  private void PlaceCentipede(params Vector2I[] parts) {
    foreach (var part in parts) _board.Troops.SpawnTroop(part, 1, 0, part == parts[0] ? TroopType.Centipede : TroopType.Segment);
    _board.Tie(parts[0], parts.Skip(1));
  }

  [Fact]
  public void TestEverythingThatBelongsToATroopComesAlong() {
    _board.Troops.SpawnTroop(P(1, 1), 1, 0, TroopType.Raft);
    _board.ModifyTroopNote(P(1, 1), (ref TroopNote note) => (note.Carried, note.Kills, note.Facing) = (TroopType.Archer, 2, Vector2I.Up));
    _board.SetTroopStatus(P(1, 1), TroopStatusFlags.Poisoned);
    _board.Move(P(1, 1), P(2, 1));
    var note = _board.GetTroopNote(P(2, 1));
    (note.Carried, note.Kills, note.Facing).ShouldBe((TroopType.Archer, 2u, Vector2I.Up));
    _board.GetTroopStatus(P(2, 1)).ShouldBe(TroopStatusFlags.Poisoned);
    _board.Troops[P(2, 1)].Moved.ShouldBeFalse("What it may still do is up to the rules");
    (_board.Troops[P(1, 1)].IsValid(), _board.GetTroopNote(P(1, 1)).Raw).ShouldBe((false, 0u));
    _board.GetTroopStatus(P(1, 1)).ShouldBe(TroopStatusFlags.None);
    _board.Troops.SpawnTroop(P(1, 1), 2, 0, TroopType.Warrior);
    Should.Throw<InvalidOperationException>(() => _board.Move(P(1, 1), P(2, 1)));
    _board.Troops[P(1, 1)].Player.ShouldBe(2u, "Nothing happens when the way is blocked");
  }

  [Fact]
  public void TestSegmentsFollowTheirHead() {
    PlaceCentipede(P(4, 1), P(3, 1), P(2, 1));
    _board.Move(P(4, 1), P(5, 2));
    _board.WholeBodyOf(P(3, 1)).ShouldBe([P(5, 2), P(4, 1), P(3, 1)]);
    (_board.GetTroopNote(P(5, 2)).Tail, _board.GetTroopNote(P(5, 2)).Dragged).ShouldBe((2u, false));
    (_board.GetTroopNote(P(4, 1)).Tail, _board.GetTroopNote(P(4, 1)).Dragged).ShouldBe((1u, true));
    _board.GetTroopNote(P(3, 1)).Facing.ShouldBe(Vector2I.Right, "Everybody looks at the one in front");
    _board.Troops[P(2, 1)].IsValid().ShouldBeFalse();
  }

  [Fact]
  public void TestAPartThatIsPushedKeepsItsPlace() {
    PlaceCentipede(P(4, 1), P(3, 1), P(2, 1));
    _board.Push(P(3, 1), P(3, 2));
    _board.WholeBodyOf(P(3, 2)).ShouldBe([P(4, 1), P(3, 2), P(2, 1)]);
    _board.Push(P(4, 1), P(4, 0));
    _board.SegmentsOf(P(4, 0)).ShouldBe([P(3, 2), P(2, 1)], "The others don't move");
  }

  [Fact]
  public void TestWhatIsLeftOfACentipedeGoesOnAlone() {
    PlaceCentipede(P(5, 1), P(4, 1), P(3, 1), P(2, 1));
    _board.Troops.ModifyTroop(P(3, 1), (ref TroopData troop) => troop.Hp -= 4);
    _board.Remove(P(4, 1));
    _board.WholeBodyOf(P(5, 1)).ShouldBe([P(5, 1)]);
    _board.WholeBodyOf(P(2, 1)).ShouldBe([P(3, 1), P(2, 1)]);
    var head = _board.Troops[P(3, 1)];
    (head.Type, head.Hp).ShouldBe((TroopType.Centipede, _board.Troops[TroopType.Centipede].MaxHp - 4), "It takes its wounds along");
  }

  [Fact]
  public void TestEatingMakesItLonger() {
    PlaceCentipede(P(4, 1), P(3, 1));
    _board.Grow(P(4, 1), P(5, 1));
    _board.WholeBodyOf(P(5, 1)).ShouldBe([P(5, 1), P(4, 1), P(3, 1)]);
    (_board.Troops[P(4, 1)].Type, _board.Troops[P(4, 1)].Attacked).ShouldBe((TroopType.Segment, true));
  }

  [Fact]
  public void TestACityCountsItsPeople() {
    var city = _board.Cities.RegisterCity(P(1, 1));
    _board.Troops.SpawnTroop(P(1, 1), 1, 0, TroopType.Warrior);
    _board.MoveIn(P(1, 1), city);
    (_board.Troops[P(1, 1)].City, _board.Cities[city].Troops).ShouldBe((city, 1));
    _board.Troops.SpawnTroop(P(2, 1), 1, 0, TroopType.Dagger);
    _board.MoveIn(P(2, 1), city);
    (_board.Troops[P(2, 1)].City, _board.Cities[city].Troops).ShouldBe((0u, 1), "A dagger lives nowhere");
    _board.Remove(P(1, 1));
    _board.Cities[city].Troops.ShouldBe(0);
    _board.Cities.ModifyCity(city, (ref CityData data) => (data.Troops, data.Parks) = (data.Troops - 1, 99));
    (_board.Cities[city].Troops, _board.Cities[city].Parks).ShouldBe((0, CityData.MOST), "Not fewer than nobody, and not more than fit");
  }
}
