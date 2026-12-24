namespace UpdateForge;

using OpenPolytopia.Updates;

/// <summary>What is new in a version, in a few lines: they are in <c>HEADLINES.md</c>, and on the parcel that arrives with the update.</summary>
internal static class Headlines {
  private const string FILE = "HEADLINES.md";

  /// <summary>The lines about a version. A candidate has the ones of the version that it wants to become.</summary>
  public static IReadOnlyList<string> Of(string version) {
    var lines = Read(File.ReadLines(Path.Combine(Repository(), FILE)), version.Split('-')[0]);
    if (lines.Count == 0) Console.WriteLine($"::warning::{FILE} says nothing about {version}: whoever gets it won't know what is new");
    return lines;
  }

  internal static IReadOnlyList<string> Read(IEnumerable<string> file, string version) {
    List<string> lines = [.. file.SkipWhile(line => line.Trim() != $"## {version}").Skip(1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal)).Where(line => line.StartsWith("- ", StringComparison.Ordinal)).Select(line => line[2..].Trim())];
    if (lines.Count > ReleaseNews.MOST_HEADLINES || lines.Exists(line => line.Length > ReleaseNews.LONGEST_HEADLINE))
      throw new InvalidOperationException($"{FILE} has room for {ReleaseNews.MOST_HEADLINES} lines of {ReleaseNews.LONGEST_HEADLINE} letters for every version, and {version} needs more");
    return lines;
  }

  private static string Repository() {
    for (var folder = new DirectoryInfo(Environment.CurrentDirectory); folder != null; folder = folder.Parent) if (File.Exists(Path.Combine(folder.FullName, FILE))) return folder.FullName;
    throw new InvalidOperationException($"Run this from inside the repository: there is no {FILE} here");
  }
}
