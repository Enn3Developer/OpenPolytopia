namespace OpenPolytopia.Data;

using System;
using System.IO;
using Common;
using Godot;
using FileAccess = Godot.FileAccess;

/// <summary>Reads and writes <see cref="Common"/> JSON data files as Godot resources.</summary>
public static class JsonData {
  public static bool Handles(string path) => ResourceClassOf(path) != null;
  public static string? ResourceClassOf(string path) => Path.GetFileName(path) switch {
    "troops.json" => nameof(TroopsResource),
    "tribes.json" => nameof(TribesResource),
    "tech_tree.json" => nameof(TechTreeResource),
    _ => null
  };
  public static bool IsResourceClass(string className) =>
    className is nameof(TroopsResource) or nameof(TribesResource) or nameof(TechTreeResource);
  public static bool Handles(Resource resource) => resource is TroopsResource or TribesResource or TechTreeResource;
  public static bool Handles(Resource resource, string path) =>
    Handles(resource) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
    ResourceClassOf(path) is var rc && (rc == null || rc == resource.GetType().Name);

  public static Resource? Parse(string path, string json) => Path.GetFileName(path) switch {
    "troops.json" => TroopsResource.FromData(EmbeddedResources.ParseTroops(json)!),
    "tribes.json" => TribesResource.FromData(EmbeddedResources.ParseTribes(json)!),
    "tech_tree.json" => TechTreeResource.FromData(EmbeddedResources.ParseTechTree(json)!),
    _ => null
  };
  public static string? Serialize(Resource resource) => resource switch {
    TroopsResource troops => EmbeddedResources.Serialize(troops.ToData()),
    TribesResource tribes => EmbeddedResources.Serialize(tribes.ToData()),
    TechTreeResource techTree => EmbeddedResources.Serialize(techTree.ToData()),
    _ => null
  };

  public static Resource? Load(string path) {
    if (!Handles(path)) return null;
    using var file = Open(path, FileAccess.ModeFlags.Read);
    return Parse(path, file.GetAsText());
  }
  public static void Save(Resource resource, string path) {
    if (!Handles(resource, path)) {
      throw new ArgumentException($"{resource.GetType().Name} can't be saved as {path}", nameof(path));
    }
    var json = Serialize(resource)!;
    using var file = Open(path, FileAccess.ModeFlags.Write);
    file.StoreString(json + "\n");
  }

  private static FileAccess Open(string path, FileAccess.ModeFlags mode) =>
    FileAccess.Open(path, mode) ?? throw new IOException($"can't open {path}: {FileAccess.GetOpenError()}");
}
