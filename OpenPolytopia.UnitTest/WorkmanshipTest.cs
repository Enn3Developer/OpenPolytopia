namespace OpenPolytopia;

using System.Diagnostics;
using System.Reflection;
using Common.Gameplay;
using Server;
using Shouldly;
using UpdateForge;

/// <summary>Whoever builds a release finds out whether its code is as fast as it can be.</summary>
public class WorkmanshipTest {
  /// <summary>How the compiler writes the attribute down: its length, two bytes that never change, the modes, and nothing else.</summary>
  private static byte[] Written(DebuggableAttribute.DebuggingModes modes) => [8, 1, 0, .. BitConverter.GetBytes((int)modes), 0, 0];

  private static DebuggableAttribute.DebuggingModes ModesOf(Assembly assembly) =>
    assembly.GetCustomAttribute<DebuggableAttribute>().ShouldNotBeNull().DebuggingFlags;

  /// <summary>A copy of an assembly, as if somebody had built it with other modes.</summary>
  private static string Rebuild(Assembly assembly, string folder, DebuggableAttribute.DebuggingModes modes) {
    var bytes = File.ReadAllBytes(assembly.Location);
    var here = bytes.AsSpan().IndexOf(Written(ModesOf(assembly)));
    here.ShouldBeGreaterThan(0);
    Written(modes).CopyTo(bytes, here);
    var file = Path.Combine(folder, Path.GetFileName(assembly.Location));
    File.WriteAllBytes(file, bytes);
    return file;
  }

  [Fact]
  public void TestItSeesTheSameAsTheRuntime() {
    foreach (var assembly in (Assembly[])[typeof(Game).Assembly, typeof(GameServer).Assembly, typeof(object).Assembly]) {
      var isSlow = assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true;
      Workmanship.IsOptimized(assembly.Location).ShouldBe(!isSlow, assembly.Location);
    }
  }

  [Fact]
  public void TestNobodySendsOutASlowGame() {
    const DebuggableAttribute.DebuggingModes fast = DebuggableAttribute.DebuggingModes.IgnoreSymbolStoreSequencePoints;
    const DebuggableAttribute.DebuggingModes slow = fast | DebuggableAttribute.DebuggingModes.DisableOptimizations;
    var package = Directory.CreateTempSubdirectory("openpolytopia-workmanship-").FullName;
    try {
      Should.Throw<InvalidOperationException>(() => Workmanship.Inspect(package)).Message.ShouldContain("nobody can tell");
      var data = Directory.CreateDirectory(Path.Combine(package, "data_OpenPolytopia")).FullName;
      var files = (string[])[Rebuild(typeof(Game).Assembly, data, fast), Rebuild(typeof(GameServer).Assembly, data, fast)];
      Workmanship.Inspect(package).ShouldBe(files);
      Rebuild(typeof(GameServer).Assembly, data, slow);
      Should.Throw<InvalidOperationException>(() => Workmanship.Inspect(package)).Message.ShouldContain(": OpenPolytopia.Server.dll in ");
    }
    finally { Directory.Delete(package, recursive: true); }
  }
}
