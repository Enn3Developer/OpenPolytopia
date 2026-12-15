namespace OpenPolytopia;

using Common;
using Shouldly;

public class DamageCalculatorTest {
  [Theory]
  [InlineData(2u, 10u, 10u, 2u, 10u, 10u, 1.0f, 5u, 5u)]
  [InlineData(2u, 5u, 10u, 2u, 10u, 10u, 1.0f, 3u, 6u)]
  [InlineData(2u, 10u, 10u, 2u, 5u, 10u, 1.0f, 6u, 3u)]
  [InlineData(2u, 10u, 10u, 2u, 10u, 10u, 1.5f, 4u, 5u)]
  [InlineData(2u, 10u, 10u, 2u, 10u, 10u, 4.0f, 2u, 7u)]
  [InlineData(3u, 10u, 10u, 2u, 10u, 10u, 1.0f, 8u, 4u)]
  [InlineData(3u, 15u, 15u, 2u, 10u, 10u, 1.0f, 8u, 4u)]
  [InlineData(5u, 40u, 40u, 2u, 10u, 10u, 1.0f, 16u, 3u)]
  public void TestMeleeDamage(
    uint atk, uint atkHp, uint atkMax, uint def, uint defHp, uint defMax, float bonus,
    uint expectedAtk, uint expectedDef) {
    DamageCalculator.ComputeMeleeDamage(atk, atkHp, atkMax, def, defHp, defMax, out var atkDmg, out var defDmg, bonus);
    atkDmg.ShouldBe(expectedAtk);
    defDmg.ShouldBe(expectedDef);
  }

  [Fact]
  public void TestRangedAndSplashDamage() {
    DamageCalculator.ComputeMeleeDamage(2, 10, 10, 2, 5, 10, out var meleeAtk, out _);
    DamageCalculator.ComputeRangedDamage(2, 10, 10, 2, 5, 10).ShouldBe(meleeAtk);
    DamageCalculator.ComputeRangedDamage(2, 10, 10, 2, 10, 10, 1.5f).ShouldBe(4u);

    DamageCalculator.ComputeSplashDamage(2, 10, 10, 2, 10, 10).ShouldBe(2u);
    DamageCalculator.ComputeSplashDamage(3, 10, 10, 2, 10, 10).ShouldBe(4u);
    DamageCalculator.ComputeSplashDamage(2, 10, 10, 2, 10, 10, 1.5f).ShouldBe(2u);
  }
}
