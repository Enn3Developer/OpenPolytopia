namespace OpenPolytopia;

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

/// <summary>Small things that every sentence needs.</summary>
internal static class Phrases {
  /// <summary>Clara, Dario and Bea.</summary>
  public static string List(IReadOnlyList<string> names) => names.Count switch {
    0 => "",
    1 => names[0],
    _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
  };

  /// <summary>1 coin, 2 coins.</summary>
  public static string Count(long number, string thing) => $"{number} {thing}{(number is 1 or -1 ? "" : "s")}";

  /// <summary>1st, 2nd, 3rd.</summary>
  public static string Ordinal(uint place) => $"{place}" + ((place % 100) is >= 11 and <= 13 ? "th" : (place % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

  /// <summary>A score as English writes it, whatever the language of the computer.</summary>
  public static string Points(int score) => score.ToString("N0", CultureInfo.InvariantCulture);

  /// <summary>A number as the rule book writes it, whatever the language of the computer.</summary>
  public static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

  /// <summary>Mind Bender, for <c>MindBender</c>.</summary>
  public static string Spaced(string value) {
    if (string.IsNullOrEmpty(value)) return value;
    var sb = new StringBuilder(value.Length + 4);
    for (var i = 0; i < value.Length; i++) {
      var ch = value[i];
      if (i > 0 && char.IsUpper(ch) && (char.IsLower(value[i - 1]) || (i + 1 < value.Length && char.IsLower(value[i + 1]))))
        sb.Append(' ');
      sb.Append(ch);
    }
    return sb.ToString();
  }
}
