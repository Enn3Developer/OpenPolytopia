namespace OpenPolytopia;

using System.Linq;
using Common;
using Shouldly;

public class TroopTest {
  [Fact]
  public void TestPropertiesLifecycleAndResource() {
    var t = new TroopData();
    (t.Veteran, t.Attacked, t.Moved, t.City, t.Hp, t.Type, t.Player, t.IsValid())
      .ShouldBe((false, false, false, 0u, 0u, TroopType.Warrior, 0u, false));

    t = new TroopData { Veteran = true, Attacked = true, Moved = true, City = 2, Hp = 2, Type = TroopType.Archer, Player = 2 };
    (t.Veteran, t.Attacked, t.Moved, t.City, t.Hp, t.Type, t.Player, t.IsValid())
      .ShouldBe((true, true, true, 2u, 2u, TroopType.Archer, 2u, true));

    t.ResetActions();
    (t.Attacked, t.Moved).ShouldBe((false, false));

    t.Player = 16;
    t.Player.ShouldBe(16u);
    t.Delete();
    t.IsValid().ShouldBeFalse();

    var src = new TroopData { Player = 16, Type = TroopType.Archer, Hp = 7, City = 3, Moved = true, Veteran = true };
    var copy = new TroopData { Raw = src.Raw };
    (copy.Player, copy.Type, copy.Hp, copy.City, copy.Moved, copy.Veteran)
      .ShouldBe((16u, TroopType.Archer, 7u, 3u, true, true));

    var data = EmbeddedResources.LoadTroops().ShouldNotBeNull();
    var warrior = data.Troops.Single(e => e.Type == TroopType.Warrior).Troop;
    var knight = data.Troops.Single(e => e.Type == TroopType.Knight).Troop;
    (warrior.Cost, warrior.RequiredTech).ShouldBe((2u, (string?)null));
    (knight.Cost, knight.RequiredTech).ShouldBe((8u, "chivalry"));
  }
}
