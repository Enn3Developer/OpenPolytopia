namespace OpenPolytopia;

using OpenPolytopia.Common;

/// <summary>What can be seen of what a unit does.</summary>
internal static class Bodies {
  private static bool Can(TroopType type, Skill skill) => GameData.Current.Troops.Contains(type) && GameData.Current.Troops[type].Skills.HasSkill(skill);

  /// <summary>Ships and sea creatures: they lie in the water and leave a wake.</summary>
  public static bool Floats(this TroopType type) => Can(type, Skill.Water);
  public static bool Flies(this TroopType type) => Can(type, Skill.Fly);
  /// <summary>Enemies can't see it from afar.</summary>
  public static bool Hides(this TroopType type) => Can(type, Skill.Hide);

  /// <summary>Pieces that are longer than wide look better from the side than from the front.</summary>
  public static bool IsLong(this TroopType type) => type switch {
    TroopType.Jelly or TroopType.Puffer => false,
    TroopType.Rider or TroopType.Knight or TroopType.Catapult or TroopType.BattleSled or TroopType.IceFortress or TroopType.Hexapod or TroopType.Doomux or
      TroopType.Centipede or TroopType.Polytaur or TroopType.Exida or TroopType.Kiton or TroopType.Larva or TroopType.BabyDragon or TroopType.FireDragon => true,
    _ => type.Floats(),
  };
}
