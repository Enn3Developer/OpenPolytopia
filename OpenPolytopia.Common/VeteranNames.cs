namespace OpenPolytopia.Common;

using System.Collections.Generic;

/// <summary>
/// The names that units earn when they become veterans. They sound like the cities of their tribe, and nobody has the name of
/// another one who fights for the same player.
/// </summary>
public static class VeteranNames {
  /// <summary>As many as a <see cref="TroopNote"/> can tell apart; after that they start again.</summary>
  public const uint COUNT = 31;

  // cspell:disable
  private static readonly Dictionary<TribeType, string[]> _endings = new() {
    [TribeType.Imperius] = ["ius", "ica", "inus", "ina", "illa", "ullus"],
    [TribeType.Bardur] = ["hild", "nar", "dis", "mund", "run", "vald"],
    [TribeType.Oumaji] = ["im", "ira", "id", "een", "ar", "isa"],
    [TribeType.Kickoo] = ["lei", "keo", "nalu", "mana", "lika", "hani"],
    [TribeType.Vengir] = ["gash", "tha", "ok", "ulda", "dak", "inna"],
    [TribeType.Elyrion] = ["ith", "anna", "orin", "elle", "ion", "ara"],
    [TribeType.XinXi] = [" Li", " Wei", " Rui", " Fang", " Ming", " Xue"],
    [TribeType.Zebasi] = ["beri", "lani", "kesha", "tunde", "kumbo", "mari"],
    [TribeType.Hoodrick] = ["ie", "win", "bert", "a", "kin", "lyn"],
    [TribeType.AiMo] = ["zin", "dup", "kar", "mo", "dolma", "tso"],
    [TribeType.Quetzali] = ["chitl", "li", "tzal", "mitl", "nochi", "quil"],
    [TribeType.Yadakk] = ["gan", "han", "ira", "bolat", "ai", "dar"],
    [TribeType.Polaris] = ["a", "alik", "una", "ijaq", "asuk", "ella"],
    [TribeType.Aquarion] = ["kos", "mon", "lia", "ne", "don", "ssos"],
    [TribeType.Cymanti] = ["ira", "it", "oth", "ubi", "ex", "ala"],
    [TribeType.Luxidoor] = ["iss", "oux", "andra", "ando", "elle", "uss"],
  };
  // cspell:enable

  /// <param name="tribe">The tribe it fights for.</param>
  /// <param name="number">Which veteran of its player it is, from 1.</param>
  /// <param name="player">Its player: two of the same tribe don't share their heroes.</param>
  /// <param name="match">The match.</param>
  public static string NameFor(TribeType tribe, uint number, uint player, ulong match) =>
    CityNames.NameWith(tribe, _endings.GetValueOrDefault(tribe, _endings[TribeType.Imperius]), number, unchecked((match * 31) + player));
}
