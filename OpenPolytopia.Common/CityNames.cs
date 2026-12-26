namespace OpenPolytopia.Common;

using System.Collections.Generic;

/// <summary>
/// The names of the cities. Every tribe puts them together from syllables of its own language, and never uses one twice
/// in the same match.
/// </summary>
public static class CityNames {
  /// <summary>How long the name can be that somebody gives to a city: it has to fit on a sign.</summary>
  public const int LONGEST = 16;

  /// <summary>How a tribe speaks: a name is a beginning, sometimes something in the middle, and an ending.</summary>
  private sealed record Language(string[] Beginnings, string[] Middles, string[] Endings) {
    /// <summary>One name for every number, up to as many as there are; <paramref name="seed"/> changes all of them.</summary>
    public string Name(uint number, uint seed) {
      var (beginnings, rhymes) = ((uint)Beginnings.Length, (uint)(Middles.Length * Endings.Length));
      var beginning = (number + seed) % beginnings;
      // Every beginning goes through its own rhymes in leaps, so that names that look alike are far from each other.
      var leap = rhymes * 5 / 8;
      while (Gcd(leap, rhymes) != 1) leap++;
      var rhyme = ((number / beginnings * leap) + (Mix(seed + beginning) % rhymes)) % rhymes;
      return Beginnings[beginning] + Middles[rhyme % Middles.Length] + Endings[rhyme / Middles.Length];
    }

    private static uint Gcd(uint a, uint b) => b == 0 ? a : Gcd(b, a % b);
  }

  // cspell:disable
  private static readonly Dictionary<TribeType, Language> _languages = new() {
    [TribeType.Imperius] = new(
      ["Aur", "Ver", "Luc", "Tib", "Oct", "Cael", "Mar", "Vesp", "Cap", "Sab", "Flav", "Dom"],
      ["", "el", "in", "or"],
      ["ia", "um", "entia", "ona", "ium", "anum", "ora"]),
    [TribeType.Bardur] = new(
      ["Bjor", "Skal", "Hal", "Grim", "Tor", "Ulf", "Krag", "Var", "Snor", "Fen", "Dag", "Rag"],
      ["", "na", "un"],
      ["vik", "heim", "gard", "stad", "fjell", "skog", "nes", "holt"]),
    [TribeType.Oumaji] = new(
      ["Sah", "Qas", "Zaf", "Nur", "Kham", "Dun", "Tam", "Jaz", "Fay", "Zir", "Had", "Bas"],
      ["", "ir", "am", "ud"],
      ["ra", "iya", "aan", "esh", "oud", "eem"]),
    [TribeType.Kickoo] = new(
      ["Ti", "Mo", "Wa", "La", "Ka", "Nu", "Hu", "Pa", "Ko", "Lo"],
      ["ri", "lu", "na", "ho", "pe"],
      ["loa", "nui", "lani", "wai", "toa", "mea"]),
    [TribeType.Vengir] = new(
      ["Mor", "Dra", "Kraz", "Vex", "Gul", "Thrax", "Nek", "Zar", "Urg", "Bal", "Rax", "Skar"],
      ["", "ga", "zu", "o"],
      ["dun", "goth", "mok", "zul", "kar", "vog"]),
    [TribeType.Elyrion] = new(
      ["Ael", "Syl", "Lir", "Faen", "Nym", "Thal", "Elo", "Ily", "Cae", "Wyn"],
      ["", "ri", "lo", "mi", "va"],
      ["wen", "riel", "thas", "dor", "nore", "lys"]),
    [TribeType.XinXi] = new(
      ["Shan", "Lian", "Qing", "Zhao", "Hua", "Jin", "Mei", "Long", "Yun", "Feng", "Bao", "Tian"],
      ["", "bei", "nan", "xi"],
      ["zhou", "jing", "ling", "yang", "men", "hai"]),
    [TribeType.Zebasi] = new(
      ["Zu", "Ki", "Nya", "Mba", "Lu", "Ta", "Ndo", "Vu", "Go", "Ye"],
      ["ri", "la", "mbo", "ngo", "ku"],
      ["zi", "wa", "ndi", "mba", "sa", "ge"]),
    [TribeType.Hoodrick] = new(
      ["Oak", "Elm", "Fern", "Ash", "Bram", "Thorn", "Hazel", "Moss", "Rook", "Fox", "Alder", "Birch"],
      ["", "en"],
      ["wood", "ley", "ford", "shaw", "wick", "dell", "combe", "hurst", "mere", "stead", "glen", "croft"]),
    [TribeType.AiMo] = new(
      ["Lha", "Ten", "Nam", "Dor", "Kang", "Pem", "Tse", "Gya", "Cho", "Rin"],
      ["", "ga", "ri", "lu", "mo"],
      ["dzong", "phu", "gyal", "tsa", "chen", "sang"]),
    [TribeType.Quetzali] = new(
      ["Xo", "Tla", "Itz", "Coa", "Yax", "Cuau", "Te", "Chi", "Zac", "Ahu"],
      ["chi", "pan", "ca", "to", "huit"],
      ["tlan", "tepec", "calli", "nal", "tzin", "milco"]),
    [TribeType.Yadakk] = new(
      ["Sam", "Buk", "Tur", "Kar", "Ord", "Shir", "Kaz", "Mer", "Alt", "Bar"],
      ["", "ar", "il", "ud", "yk"],
      ["kand", "abad", "bek", "gul", "tau", "kent"]),
    [TribeType.Polaris] = new(
      ["Nuk", "Iq", "Sik", "Tup", "Qam", "An", "Aup", "Il", "Nan", "Pang"],
      ["a", "i", "ul", "ar", "it"],
      ["tuk", "liq", "suaq", "miut", "niq", "juaq"]),
    [TribeType.Aquarion] = new(
      ["Nere", "Pela", "Cora", "Trito", "Naia", "Ocea", "Ane", "Gala", "Delo", "Mari"],
      ["", "li", "mo", "da", "ra"],
      ["ssa", "gia", "polis", "ntis", "nthos", "mene"]),
    [TribeType.Cymanti] = new(
      ["Xik", "Chit", "Myc", "Skar", "Thr", "Kly", "Hym", "Mand", "Crix", "Zyl"],
      ["a", "i", "o", "ik", "u"],
      ["zix", "ptera", "mora", "xa", "thrips", "tik"]),
    [TribeType.Luxidoor] = new(
      ["Lux", "Exi", "Gau", "Emu", "Nau", "Pou", "Sal", "Vel", "Omi", "Ruj", "Zin"],
      ["", "i", "ou", "a"],
      ["pur", "luss", "niss", "door", "gaux", "mond", "lyss"]),
  };
  // cspell:enable

  /// <summary>
  /// The name of a city: the same for everybody who asks, different from all the others of its match, and new in the
  /// next one.
  /// </summary>
  public static string NameFor(TribeType tribe, uint cityId, ulong match) {
    if (!_languages.TryGetValue(tribe, out var language)) language = _languages[TribeType.Imperius];
    return language.Name(cityId, Mix(unchecked((uint)(match ^ (match >> 32)))) >> 8);
  }

  /// <summary>A word that begins like the cities of a tribe and ends in another way.</summary>
  internal static string NameWith(TribeType tribe, string[] endings, uint number, ulong seed) {
    if (!_languages.TryGetValue(tribe, out var language)) language = _languages[TribeType.Imperius];
    return (language with { Middles = [""], Endings = endings }).Name(number, Mix(unchecked((uint)(seed ^ (seed >> 32)))) >> 8);
  }

  /// <summary>Turns a number into another one that has nothing to do with it.</summary>
  private static uint Mix(uint value) {
    value = unchecked((value + 0x9E37_79B9u) * 0x85EB_CA6Bu);
    value = unchecked((value ^ (value >> 15)) * 0xC2B2_AE35u);
    return value ^ (value >> 13);
  }
}
