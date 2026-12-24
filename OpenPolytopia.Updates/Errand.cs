namespace OpenPolytopia.Updates;

using System.Globalization;

/// <summary>What a copy of the game has been started for, when it isn't to play. It never opens a window for these.</summary>
/// <param name="Kind">What to do.</param>
/// <param name="Target">The file where a new version says its word, or the program of the game that has to be replaced.</param>
/// <param name="Sender">The game that has sent somebody, and that has to leave.</param>
/// <param name="Watched">A game that has already been started, and has to show its first screen.</param>
/// <param name="Patience">How many seconds a new version has for its first screen. Some computers are slow, and an antivirus wants to look at everything first.</param>
/// <param name="Log">Where to write down what happens.</param>
/// <param name="Arguments">What the game was started with, to start it again in the same way.</param>
public sealed record Errand(ErrandKind Kind, string Target, int Sender = 0, int Watched = 0, int Patience = Errand.USUAL_PATIENCE, string? Log = null, IReadOnlyList<string>? Arguments = null) {
  public const int USUAL_PATIENCE = 180;
  private const string TRY = "--update-try=", INSTALL = "--update-install=", SENDER = "--update-sender=", WATCH = "--update-watch=", PATIENCE = "--update-patience=", LOG = "--update-log=", REST = "--update-end";

  /// <summary>Finds an errand among the arguments of the game. Null if somebody wants to play.</summary>
  public static Errand? In(IReadOnlyList<string> arguments) {
    ArgumentNullException.ThrowIfNull(arguments);
    var rest = arguments.TakeWhile(argument => argument != REST).ToList();
    string? Find(string name) => rest.Find(argument => argument.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
    int Number(string name, int usual) => int.TryParse(Find(name), CultureInfo.InvariantCulture, out var number) && number > 0 ? number : usual;
    if (Find(TRY) is { Length: > 0 } word) return new Errand(ErrandKind.Try, word);
    if (Find(INSTALL) is not { Length: > 0 } program) return null;
    return new Errand(ErrandKind.Install, program, Number(SENDER, 0), Number(WATCH, 0), Number(PATIENCE, USUAL_PATIENCE), Find(LOG), [.. arguments.Skip(rest.Count + 1)]);
  }

  /// <summary>How to ask for it on a command line.</summary>
  public IReadOnlyList<string> Write() {
    if (Kind == ErrandKind.Try) return [TRY + Target];
    List<string> written = [INSTALL + Target, PATIENCE + Patience.ToString(CultureInfo.InvariantCulture)];
    if (Sender > 0) written.Add(SENDER + Sender.ToString(CultureInfo.InvariantCulture));
    if (Watched > 0) written.Add(WATCH + Watched.ToString(CultureInfo.InvariantCulture));
    if (Log != null) written.Add(LOG + Log);
    return [.. written, REST, .. Arguments ?? []];
  }
}

public enum ErrandKind {
  /// <summary>Show that this version starts here at all: say a word and leave.</summary>
  Try,
  /// <summary>Put this version in the place of the old one, or finish what somebody else has begun, and start the game.</summary>
  Install,
}
