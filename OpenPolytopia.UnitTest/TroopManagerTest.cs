namespace OpenPolytopia;

using System.Linq;
using Common;
using Shouldly;
using static GameTestFixture;

public class TroopManagerTest {
  private readonly TroopManager _troops = new(10);

  public TroopManagerTest() => _troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());

  [Fact]
  public void TestLifecycleAndMutations() {
    _troops.SpawnTroop(P(0, 0), 1, 1, TroopType.Warrior);
    (_troops[0u].IsValid(), _troops[0u].Type, _troops[0u].Player, _troops[0u].City).ShouldBe((true, TroopType.Warrior, 1u, 1u));
    _troops.SpawnTroop(P(1, 0), 1, 1, TroopType.Warrior);
    _troops[1].IsValid().ShouldBeTrue();
    _troops.DeleteTroop(P(1, 0));
    _troops[1].IsValid().ShouldBeFalse();
    _troops.SpawnTroop(P(2, 0), 1, 1, TroopType.Warrior);
    _troops.MoveTroop(P(2, 0), P(3, 0));
    (_troops[2].IsValid(), _troops[3].IsValid()).ShouldBe((false, true));
    _troops.SpawnTroop(P(4, 0), 1, 1, TroopType.Warrior);
    _troops.SetVeteran(P(4, 0));
    _troops[4].Veteran.ShouldBeTrue();
    _troops.SpawnTroop(P(5, 0), 1, 1, TroopType.Warrior);
    _troops.ModifyTroop(P(5, 0), (ref TroopData t) => t.Player = 2);
    _troops[5].Player.ShouldBe(2u);
    _troops.SetRaw(6, new TroopData { Player = 1, Type = TroopType.Rider, Hp = 5 }.Raw);
    (_troops[6].Type, _troops[6].Hp).ShouldBe((TroopType.Rider, 5u));
  }

  [Fact]
  public void TestTroops() {
    _troops.SpawnTroop(P(7, 0), 1, 1, TroopType.Warrior);
    _troops.SpawnTroop(P(8, 0), 2, 1, TroopType.Archer);
    _troops.Troops().Select(e => e.Index).ToArray().ShouldBe([7u, 8u]);
  }
}
