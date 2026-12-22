namespace OpenPolytopia.Common;

using System;

/// <summary>The combat formula: both sides' force decides how much of their strength gets through.</summary>
public static class DamageCalculator {
  private const float STRENGTH = 4.5f;

  /// <summary>Damage done by the attacker and sent back by the defender, before rounding.</summary>
  public static (float Attack, float Defense) Compute(float attack, uint hp, uint maxHp, float enemyDefense,
    uint enemyHp, uint enemyMaxHp, float enemyDefenseBonus = 1f) {
    var attackForce = attack * ((float)hp / maxHp);
    var defenseForce = enemyDefense * ((float)enemyHp / enemyMaxHp) * enemyDefenseBonus;
    var total = attackForce + defenseForce;
    return total <= 0f
      ? (0f, 0f)
      : (attackForce / total * attack * STRENGTH, defenseForce / total * enemyDefense * STRENGTH);
  }

  public static uint Round(float damage) => (uint)MathF.Round(damage, MidpointRounding.AwayFromZero);

  public static void ComputeMeleeDamage(float attack, uint hp, uint maxHp, float enemyDefense, uint enemyHp,
    uint enemyMaxHp, out uint attackDamage, out uint defenseDamage, float enemyDefenseBonus = 1.0f) {
    var (dealt, returned) = Compute(attack, hp, maxHp, enemyDefense, enemyHp, enemyMaxHp, enemyDefenseBonus);
    attackDamage = Round(dealt);
    defenseDamage = Round(returned);
  }

  public static uint ComputeRangedDamage(float attack, uint hp, uint maxHp, float enemyDefense, uint enemyHp,
    uint enemyMaxHp, float enemyDefenseBonus = 1.0f) =>
    Round(Compute(attack, hp, maxHp, enemyDefense, enemyHp, enemyMaxHp, enemyDefenseBonus).Attack);

  /// <summary>Half of a full attack, never nothing: splashes, explosions, stomps and tentacles.</summary>
  public static uint ComputeSplashDamage(float attack, uint hp, uint maxHp, float enemyDefense, uint enemyHp,
    uint enemyMaxHp, float enemyDefenseBonus = 1.0f) {
    var damage = Compute(attack, hp, maxHp, enemyDefense, enemyHp, enemyMaxHp, enemyDefenseBonus).Attack;
    return damage <= 0f ? 0u : Math.Max(1u, Round(damage / 2f));
  }
}
