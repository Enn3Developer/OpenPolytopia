using System.Diagnostics;
using ModelForge.Check;
using ModelForge.Kit;
using ModelForge.Models;

// Usage: dotnet run --project tools/ModelForge -- [--force] [--only text] [--out folder]
//        dotnet run --project tools/ModelForge -- --check [--only text] [--out folder]
//
// Existing models are never touched unless --force is given: the .glb files in the repository are the
// source of truth and may have been edited by hand in Blender. With --check nothing is written at all:
// the models are looked at as they are, and whatever is wrong with them is listed.
var force = args.Contains("--force");
var only = Option("--only");
var output = Option("--out") ?? Path.Combine(FindRepository(), "OpenPolytopia", "assets", "models");
bool Chosen(string path) => only == null || only.Split(',').Any(part => path.Contains(part, StringComparison.OrdinalIgnoreCase));
if (args.Contains("--check")) return Inspection.Run(output, Chosen) ? 0 : 1;
Directory.CreateDirectory(output);

var clock = Stopwatch.StartNew();
Save("palette.png", () => Png.Encode(256, 256, 3, Paints.Render(16)));
Save("grain.png", () => Png.Encode(256, 256, 1, Grain.Render(256)));
Save("../ui/fonts/carved_token.ttf", () => FontFile.Write("Carved Token", "Made for OpenPolytopia, same license as the game.", Letters.All(), Letters.Kerning()));

var models = Catalog.All()
  .Where(m => Chosen(m.Path))
  .ToList();
if (models.GroupBy(m => m.Path).FirstOrDefault(g => g.Count() > 1) is { } twin) throw new InvalidOperationException($"Duplicate model {twin.Key}");

int written = 0, skipped = 0, triangles = 0;
var bytes = 0L;
Parallel.ForEach(models, model => {
  var file = Path.Combine(output, model.Path + ".glb");
  if (File.Exists(file) && !force) {
    Interlocked.Increment(ref skipped);
    return;
  }
  var (data, tris, _) = Glb.Write(model, string.Concat(Enumerable.Repeat("../", model.Path.Count(c => c == '/'))) + "palette.png");
  Directory.CreateDirectory(Path.GetDirectoryName(file)!);
  File.WriteAllBytes(file, data);
  Interlocked.Increment(ref written);
  Interlocked.Add(ref triangles, tris);
  Interlocked.Add(ref bytes, data.Length);
});
Console.WriteLine($"{written} models written ({triangles:N0} triangles, {bytes / 1024:N0} KB), {skipped} kept as they are, {clock.Elapsed.TotalSeconds:F1}s");
return 0;

string? Option(string name) {
  var at = Array.IndexOf(args, name);
  return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

void Save(string name, Func<byte[]> render) {
  var file = Path.GetFullPath(Path.Combine(output, name));
  if (File.Exists(file) && !force) return;
  Directory.CreateDirectory(Path.GetDirectoryName(file)!);
  File.WriteAllBytes(file, render());
}

static string FindRepository() {
  for (var dir = new DirectoryInfo(Environment.CurrentDirectory); dir != null; dir = dir.Parent) {
    if (File.Exists(Path.Combine(dir.FullName, "OpenPolytopia.sln")) && Directory.Exists(Path.Combine(dir.FullName, "tools"))) return dir.FullName;
  }
  throw new DirectoryNotFoundException("Run this from inside the OpenPolytopia repository, or pass --out.");
}
