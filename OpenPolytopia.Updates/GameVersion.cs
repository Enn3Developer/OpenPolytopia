namespace OpenPolytopia.Updates;

using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>A version like <c>0.4.0</c> or <c>0.4.0-rc.1</c>, in the order of semantic versions: the candidates come before the real one.</summary>
public sealed partial record GameVersion : IComparable<GameVersion> {
  [GeneratedRegex(@"^(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})(?:-([0-9A-Za-z-]{1,40}(?:\.[0-9A-Za-z-]{1,40}){0,9}))?$", RegexOptions.CultureInvariant)]
  private static partial Regex Pattern();

  private readonly int[] _numbers;
  private readonly string[] _candidate;

  /// <summary>How it's written, without a <c>v</c> before it.</summary>
  public string Text { get; }

  private GameVersion(string text, int[] numbers, string[] candidate) => (Text, _numbers, _candidate) = (text, numbers, candidate);

  public static GameVersion? TryParse(string? text) {
    if (text == null || Pattern().Match(text) is not { Success: true } match) return null;
    int[] numbers = [.. Enumerable.Range(1, 3).Select(i => int.Parse(match.Groups[i].ValueSpan, CultureInfo.InvariantCulture))];
    return new GameVersion(text, numbers, match.Groups[4].Success ? match.Groups[4].Value.Split('.') : []);
  }

  public static GameVersion Parse(string text) => TryParse(text) ?? throw new FormatException($"'{text}' is not a version");

  public int CompareTo(GameVersion? other) {
    if (other == null) return 1;
    for (var i = 0; i < _numbers.Length; i++) if (_numbers[i] != other._numbers[i]) return _numbers[i].CompareTo(other._numbers[i]);
    if (_candidate.Length == 0 || other._candidate.Length == 0) return other._candidate.Length.CompareTo(_candidate.Length);
    for (var i = 0; i < Math.Min(_candidate.Length, other._candidate.Length); i++) {
      var (mine, its) = (_candidate[i], other._candidate[i]);
      var (isNumber, isItsNumber) = (ulong.TryParse(mine, CultureInfo.InvariantCulture, out var number), ulong.TryParse(its, CultureInfo.InvariantCulture, out var itsNumber));
      var order = isNumber && isItsNumber ? number.CompareTo(itsNumber) : isNumber != isItsNumber ? (isNumber ? -1 : 1) : string.CompareOrdinal(mine, its);
      if (order != 0) return order;
    }
    return _candidate.Length.CompareTo(other._candidate.Length);
  }

  public bool Equals(GameVersion? other) => other?.Text == Text;
  public override int GetHashCode() => Text.GetHashCode(StringComparison.Ordinal);
  public override string ToString() => Text;

  public static bool operator >(GameVersion one, GameVersion other) => one.CompareTo(other) > 0;
  public static bool operator <(GameVersion one, GameVersion other) => one.CompareTo(other) < 0;
  public static bool operator >=(GameVersion one, GameVersion other) => one.CompareTo(other) >= 0;
  public static bool operator <=(GameVersion one, GameVersion other) => one.CompareTo(other) <= 0;
}
