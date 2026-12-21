namespace OpenPolytopia.Common;

using System;

public class DamageCalculator {
  public static void ComputeMeleeDamage(uint attack, uint hp, uint maxHp, uint enemyDefense, uint enemyHp,
    uint enemyMaxHp, out uint attackDamage, out uint defenseDamage, float enemyDefenseBonus = 1.0f) =>
    ComputeMeleeDamage((float)attack, hp, maxHp, enemyDefense, enemyHp, enemyMaxHp,
      out attackDamage, out defenseDamage, enemyDefenseBonus);

  public static void ComputeMeleeDamage(float attack, uint hp, uint maxHp, uint enemyDefense, uint enemyHp,
    uint enemyMaxHp, out uint attackDamage, out uint defenseDamage, float enemyDefenseBonus = 1.0f) {
    var attackForce = attack * ((float)hp / maxHp);
    var defenseForce = enemyDefense * ((float)enemyHp / enemyMaxHp) * enemyDefenseBonus;
    var totalDamage = attackForce + defenseForce;
    if (totalDamage <= 0f) {
      attackDamage = 0;
      defenseDamage = 0;
      return;
    }
    attackDamage = (uint)MathF.Round((attackForce / totalDamage) * attack * 4.5f, MidpointRounding.AwayFromZero);
    defenseDamage = (uint)MathF.Round((defenseForce / totalDamage) * enemyDefense * 4.5f, MidpointRounding.AwayFromZero);
  }

  public static uint ComputeRangedDamage(uint attack, uint hp, uint maxHp, uint enemyDefense, uint enemyHp,
    uint enemyMaxHp, float enemyDefenseBonus = 1.0f) {
    ComputeMeleeDamage(attack, hp, maxHp, enemyDefense, enemyHp, enemyMaxHp, out var damage, out _, enemyDefenseBonus);
    return damage;
  }

  public static uint ComputeSplashDamage(uint attack, uint hp, uint maxHp, uint enemyDefense, uint enemyHp,
    uint enemyMaxHp, float enemyDefenseBonus = 1.0f) =>
    ComputeRangedDamage(attack, hp, maxHp, enemyDefense, enemyHp, enemyMaxHp, enemyDefenseBonus) / 2;
}
