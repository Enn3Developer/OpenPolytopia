using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;

namespace ModelForge.Check;

/// <summary>Goes through all the models on disk, also those that somebody has carved by hand, and says what is wrong with them.</summary>
public static class Inspection {
  /// <summary>Whether everything is as it should be.</summary>
  /// <param name="folder">Where the models are.</param>
  /// <param name="chosen">Which of them to look at.</param>
  public static bool Run(string folder, Func<string, bool> chosen) {
    var clock = Stopwatch.StartNew();
    var found = new ConcurrentDictionary<string, List<Finding>>();
    var roads = Roads.In(folder);
    var all = Directory.EnumerateFiles(folder, "*.glb", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/')[..^".glb".Length]).ToList();
    var files = all.Where(chosen).ToList();
    if (files.Count == 0) {
      Console.WriteLine($"There are no such models in {folder}.");
      return false;
    }
    Parallel.ForEach(files, () => new Inspector(), (path, _, inspector) => {
      found[path] = Look(inspector, folder, path, roads);
      return inspector;
    }, _ => { });

    var (wrong, forgiven, needed) = (0, 0, new HashSet<Pardon>());
    foreach (var (path, list) in found.OrderBy(f => f.Key, StringComparer.Ordinal)) {
      foreach (var finding in list) {
        if (Array.Find(Pardon.All, pardon => pardon.Covers(path, finding)) is { } pardon) {
          needed.Add(pardon);
          forgiven++;
          continue;
        }
        Console.WriteLine($"{path}: {finding.What.ToString().ToLowerInvariant()}: {finding.Text}");
        wrong++;
      }
    }
    // A pardon that nobody needs any more would hide the next mistake. Whether that's so one only knows after a look at everybody it is for.
    foreach (var pardon in Pardon.All.Except(needed).Where(pardon => all.Any(pardon.IsFor) && all.Where(pardon.IsFor).All(chosen)))
      Console.WriteLine($"Nobody needs the pardon for {pardon.Models} any more ({pardon.What.ToString().ToLowerInvariant()}: {pardon.Why}).");
    Console.WriteLine($"{Many(files.Count, "model")}, {(wrong == 0 ? "nothing wrong" : $"{Many(wrong, "thing")} wrong")}, {forgiven} meant to be like that, {clock.Elapsed.TotalSeconds:F1}s");
    return wrong == 0;
  }

  private static string Many(int count, string what) => $"{count} {what}{(count == 1 ? "" : "s")}";

  /// <summary>
  /// The model, together with what it's never seen without. Everybody has a head on their shoulders: under it there may be a hole, and capes hang
  /// from it. And what is painted on a crest lies on its board.
  /// </summary>
  private static Carving Whole(string folder, string path) {
    var model = Read(folder, path);
    var steps = path.Split('/');
    var (other, at) = model.Sockets.TryGetValue("head", out var neck) ? ("heads/" + (steps.Length > 2 ? steps[1] : "imperius"), neck)
      : steps[0] != "crest" || !path.Contains('_') ? (null, default)
      : (path.StartsWith("crest/symbol_", StringComparison.Ordinal) ? "crest/shield" : path[..path.LastIndexOf('_')], Matrix4x4.Identity);
    return other != null && File.Exists(Path.Combine(folder, other + ".glb")) ? Carving.Of(path, model, Read(folder, other).At(at)) : model;
  }

  internal static Carving Read(string folder, string path) => Carving.Read(File.ReadAllBytes(Path.Combine(folder, path + ".glb")), path);

  private static List<Finding> Look(Inspector inspector, string folder, string path, Roads? roads) {
    try {
      return inspector.Look(Whole(folder, path), roads?.Below(path) ?? []);
    }
    catch (Exception e) when (IsAboutTheFile(e)) {
      return [new Finding(Flaw.Broken, 1, $"it can't be read: {e.Message}")];
    }
  }

  /// <summary>Whether something has gone wrong because of what is in a file, and not because of us.</summary>
  internal static bool IsAboutTheFile(Exception e) =>
    e is InvalidDataException or KeyNotFoundException or System.Text.Json.JsonException or IndexOutOfRangeException or ArgumentException or InvalidOperationException;
}
