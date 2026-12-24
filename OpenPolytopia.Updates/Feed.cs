namespace OpenPolytopia.Updates;

using System.Net;

/// <summary>Where the releases are, and which addresses may be asked for them.</summary>
public sealed record Feed {
  private const string OFFICIAL = "https://github.com/" + ReleaseNews.OUR_REPOSITORY + "/releases";

  private readonly string _releases;

  private Feed(string releases, bool isTest) => (_releases, IsTest) = (releases, isTest);

  /// <summary>The releases of the game.</summary>
  public static Feed Official { get; } = new(OFFICIAL, isTest: false);

  /// <summary>Whether it's a server on this computer, for a test.</summary>
  public bool IsTest { get; }

  /// <summary>
  /// A server that plays the part of GitHub, for tests. It can only be on this computer: whoever manages to add something to
  /// how the game is started doesn't get to say where its updates come from.
  /// </summary>
  /// <param name="releases">What is instead of <c>https://github.com/…/releases</c>.</param>
  public static Feed? ForTest(string? releases) =>
    Uri.TryCreate(releases, UriKind.Absolute, out var address) && IsHere(address) ? new Feed(address.AbsoluteUri.TrimEnd('/'), isTest: true) : null;

  /// <summary>The first word about the last release.</summary>
  public Uri News => new($"{_releases}/latest/download/{ReleaseNews.NAME}");

  /// <summary>The first word about a release in particular.</summary>
  public Uri NewsOf(string version) => FileOf(version, ReleaseNews.NAME);

  /// <summary>A file of a release.</summary>
  public Uri FileOf(string version, string name) => new($"{_releases}/download/v{version}/{name}");

  /// <summary>Whether an address may be asked. GitHub sends to another server of its own for the files, and nobody else has anything to do with it.</summary>
  public bool Allows(Uri address) {
    if (IsTest) return IsHere(address);
    return address is { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0 } &&
      (address.IdnHost == "github.com" || address.IdnHost.EndsWith(".githubusercontent.com", StringComparison.Ordinal));
  }

  private static bool IsHere(Uri address) =>
    address is { IsAbsoluteUri: true, Scheme: "http", UserInfo.Length: 0 } && IPAddress.TryParse(address.DnsSafeHost, out var ip) && IPAddress.IsLoopback(ip);
}
