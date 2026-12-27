namespace OpenPolytopia.Common;

/// <summary>What names and passwords may look like. The game asks before it bothers the server, and the server asks again.</summary>
public static class AccountRules {
  public const int MIN_USERNAME_LENGTH = 3, MAX_USERNAME_LENGTH = 32;
  public const int MIN_PASSWORD_LENGTH = 12, MAX_PASSWORD_LENGTH = 128;

  public static bool IsUsername(string? name) =>
    name is { Length: >= MIN_USERNAME_LENGTH and <= MAX_USERNAME_LENGTH } && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '_');
  /// <summary>What the others get to read can have spaces and accents, as long as it fits into a line.</summary>
  public static bool IsDisplayName(string? name) => name is { Length: > 0 and <= MAX_USERNAME_LENGTH } && !name.Any(char.IsControl);
  public static bool IsPassword(string? password) => password is { Length: >= MIN_PASSWORD_LENGTH and <= MAX_PASSWORD_LENGTH };
}
