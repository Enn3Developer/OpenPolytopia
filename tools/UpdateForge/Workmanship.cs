namespace UpdateForge;

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

/// <summary>
/// Looks at how our own code in a package was built. For a while every release was four times as slow as it could be, because the export of
/// Godot has a configuration of its own, and .NET only optimizes the one that it knows. The game looked the same, so nobody noticed.
/// </summary>
internal static class Workmanship {
  /// <summary>Goes through a folder, and complains if there is nothing of ours in it, or something that .NET may not make fast.</summary>
  public static IReadOnlyList<string> Inspect(string folder) {
    const string ours = "OpenPolytopia*.dll";
    List<string> files = [.. Directory.EnumerateFiles(folder, ours, SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
    if (files.Count == 0) throw new InvalidOperationException($"There is no {ours} in {folder}, so nobody can tell how it was built");
    var slow = string.Join(", ", files.Where(file => !IsOptimized(file)).Select(Path.GetFileName));
    return slow.Length == 0 ? files : throw new InvalidOperationException(
      $"Built like for debugging, and .NET won't make it any faster: {slow} in {folder}. See Optimize in Directory.Build.props");
  }

  /// <summary>Whether .NET may optimize an assembly when it runs. The compiler has written it down inside.</summary>
  public static bool IsOptimized(string file) {
    using var reader = new PEReader(File.OpenRead(file));
    var metadata = reader.GetMetadataReader();
    foreach (var handle in metadata.GetAssemblyDefinition().GetCustomAttributes()) {
      var attribute = metadata.GetCustomAttribute(handle);
      if (NameOf(metadata, attribute) != nameof(DebuggableAttribute)) continue;
      // Two bytes that are always the same, and then the modes.
      var value = metadata.GetBlobReader(attribute.Value);
      value.ReadUInt16();
      return ((DebuggableAttribute.DebuggingModes)value.ReadInt32() & DebuggableAttribute.DebuggingModes.DisableOptimizations) == 0;
    }
    return true;
  }

  private static string NameOf(MetadataReader metadata, CustomAttribute attribute) =>
    attribute.Constructor.Kind == HandleKind.MemberReference &&
    metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is { Kind: HandleKind.TypeReference } type
      ? metadata.GetString(metadata.GetTypeReference((TypeReferenceHandle)type).Name) : "";
}
