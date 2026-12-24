namespace OpenPolytopia.Updates;

using System.Globalization;

/// <summary>
/// How somebody asks for a test of the updates on the command line of the game: the releases come from a server on the same
/// computer, and nobody has to press any button. Without a server on this computer there is no test, whatever else is written there.
/// </summary>
/// <param name="Feed">The server that plays the part of GitHub.</param>
/// <param name="Key">The public half of the key that signs its releases.</param>
/// <param name="IsNow">Whether the game restarts as soon as it can, and closes when there is nothing left to do.</param>
/// <param name="IsLater">Whether it closes as soon as the new version is ready, which gets in the next time that it's started.</param>
/// <param name="IsBlind">Whether a new version is put in place without being tried first.</param>
/// <param name="Patience">How many seconds a new version has for its first screen.</param>
/// <param name="Log">Where everybody writes down what happens.</param>
public sealed record Rehearsal(Feed Feed, string Key, bool IsNow, bool IsLater, bool IsBlind, int Patience, string? Log) {
  private const string FEED = "--update-feed=", KEY = "--update-key=", NOW = "--update-now", LATER = "--update-later", BLIND = "--update-blind", PATIENCE = "--update-patience=", LOG = "--update-log=";
  /// <summary>A file next to the note of a package that says how it misbehaves: <c>crash</c> or <c>hang</c> before the first screen.</summary>
  public const string MANNERS = "manners.txt";

  public static Rehearsal? In(IReadOnlyList<string> arguments) {
    string? Find(string name) => arguments.FirstOrDefault(argument => argument.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
    return Feed.ForTest(Find(FEED)) is { } feed && Find(KEY) is { Length: > 0 } key
      ? new Rehearsal(feed, key, arguments.Contains(NOW), arguments.Contains(LATER), arguments.Contains(BLIND), int.TryParse(Find(PATIENCE), CultureInfo.InvariantCulture, out var patience) && patience > 0 ? patience : Errand.USUAL_PATIENCE, Find(LOG))
      : null;
  }

  /// <summary>What to write on the command line.</summary>
  public static IReadOnlyList<string> Write(string releases, string key, string log, bool isNow = true, bool isBlind = false, int patience = Errand.USUAL_PATIENCE) =>
    [FEED + releases, KEY + key, LOG + log, PATIENCE + patience.ToString(CultureInfo.InvariantCulture), isNow ? NOW : LATER, .. isBlind ? (string[])[BLIND] : []];

  /// <summary>How a package that was made for a rehearsal misbehaves. Null if it behaves.</summary>
  public static string? MannersOf(Installation game) {
    ArgumentNullException.ThrowIfNull(game);
    return game.CardFile is { } card && Disk.TryRead(Path.Combine(Path.GetDirectoryName(card)!, MANNERS)) is { } manners ? System.Text.Encoding.UTF8.GetString(manners).Trim() : null;
  }

  /// <summary>What a copy of the game says at the end, for who is waiting for it.</summary>
  public static string Verdict(string version, UpdateStatus status) {
    ArgumentNullException.ThrowIfNull(status);
    return $"DONE {version} {status.Stage} {status.News?.Version ?? "-"} {status.Trouble}";
  }
}
