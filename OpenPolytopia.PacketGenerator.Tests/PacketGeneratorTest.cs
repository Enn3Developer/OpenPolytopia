namespace OpenPolytopia.PacketGenerator.Tests;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

public class PacketGeneratorTest {
  private static readonly string Prelude = BuildPrelude();

  private static string BuildPrelude() {
    var stubs = string.Join("\n", new[] {
      ("Byte", "byte", "0"), ("SByte", "sbyte", "0"), ("Short", "short", "0"),
      ("UShort", "ushort", "0"), ("Int", "int", "0"), ("Long", "long", "0"),
      ("ULong", "ulong", "0"), ("UIntArray", "uint[]", "[]"),
    }.Select(s =>
      $"  public static class {s.Item1}Serialization {{\n" +
      $"    public static void Serialize({s.Item2} v, List<byte> b) {{ }}\n" +
      $"    public static {s.Item2} Read(byte[] b, ref uint i) => {s.Item3};\n  }}"));

    return $$"""
      using System;
      using System.Collections.Generic;
      namespace OpenPolytopia.Common.Network {
        public interface INetworkSerializable {
          void Serialize(List<byte> bytes);
          void Deserialize(byte[] bytes, ref uint index);
        }
        public static class StringSerialization {
          public static void Serialize(string v, List<byte> b) {
            var encoded = System.Text.Encoding.UTF8.GetBytes(v);
            UIntSerialization.Serialize((uint)encoded.Length, b);
            b.AddRange(encoded);
          }
          public static string Read(byte[] b, ref uint i) {
            var len = UIntSerialization.Read(b, ref i);
            return System.Text.Encoding.UTF8.GetString(b, (int)((i += len) - len), (int)len);
          }
        }
        public static class UIntSerialization {
          public static void Serialize(uint v, List<byte> b) => b.AddRange(BitConverter.GetBytes(v));
          public static uint Read(byte[] b, ref uint i) => BitConverter.ToUInt32(b, (int)(i += 4) - 4);
        }
        public static class BoolSerialization {
          public static void Serialize(bool v, List<byte> b) => b.Add(v ? (byte)1 : (byte)0);
          public static bool Read(byte[] b, ref uint i) => b[i++] == 1;
        }
        public static class StringListSerialization {
          public static void Serialize(List<string> v, List<byte> b) {
            UIntSerialization.Serialize((uint)v.Count, b);
            v.ForEach(s => StringSerialization.Serialize(s, b));
          }
          public static void Deserialize(List<string> v, byte[] b, ref uint i) {
            for (var n = UIntSerialization.Read(b, ref i); n > 0; n--) v.Add(StringSerialization.Read(b, ref i));
          }
        }
        public static class ListSerialization {
          public static void Serialize<T>(List<T> v, List<byte> b) where T : INetworkSerializable { }
          public static void Deserialize<T>(List<T> v, byte[] b, ref uint i) where T : INetworkSerializable, new() { }
        }
      {{stubs}}
      }
      namespace OpenPolytopia.Common.Network.Packets {
        [AttributeUsage(AttributeTargets.Class)] public sealed class GeneratedPacketAttribute : Attribute { }
        [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)] public sealed class PacketFieldAttribute : Attribute { }
        public interface IPacket : OpenPolytopia.Common.Network.INetworkSerializable { }
      }
      """;
  }

  [Fact]
  public void GeneratesFieldsPropertiesAndSerializableMembersInDeclarationOrder() {
    var generated = RunAndGenerate("""
      [GeneratedPacket]
      public partial class ExamplePacket : IPacket {
        [PacketField] public string Name = "";
        [PacketField] public uint Count { get; set; }
        [PacketField] public Child Child { get; set; } = new();
      }
      """);

    Assert.Contains("StringSerialization.Serialize(this.Name, bytes);", generated);
    Assert.Contains("UIntSerialization.Serialize(this.Count, bytes);", generated);
    Assert.Contains("__SerializePacketField(this.Child, bytes);", generated);
    var iName = generated.IndexOf("this.Name", StringComparison.Ordinal);
    var iCount = generated.IndexOf("this.Count", StringComparison.Ordinal);
    var iChild = generated.IndexOf("this.Child", StringComparison.Ordinal);
    Assert.True(iName < iCount && iCount < iChild);
  }

  [Fact]
  public void GeneratesEveryEnumUnderlyingType() {
    var types = new[] {
      ("Byte", "byte"), ("SByte", "sbyte"), ("Short", "short"), ("UShort", "ushort"),
      ("Int", "int"), ("UInt", "uint"), ("Long", "long"), ("ULong", "ulong"),
    };
    var enums = string.Join("\n", types.Select(t => $"public enum {t.Item1}Enum : {t.Item2} {{ Value }}"));
    var fields = string.Join("\n", types.Select(t => t.Item1 == "ULong"
      ? $"[PacketField] public {t.Item1}Enum {t.Item1} {{ get; set; }}"
      : $"[PacketField] public {t.Item1}Enum {t.Item1};"));
    var generated = RunAndGenerate($"{enums}\n[GeneratedPacket] public partial class EnumPacket : IPacket {{\n{fields}\n}}");

    foreach (var (name, cast) in types)
      Assert.Contains($"{name}Serialization.Serialize(({cast})this.{name}, bytes);", generated);
  }

  [Fact]
  public void GeneratesAnEmptyPacket() {
    var generated = RunAndGenerate("[GeneratedPacket] public partial class EmptyPacket : IPacket { }");
    Assert.Contains("public void Serialize", generated);
    Assert.Contains("public void Deserialize", generated);
  }

  [Fact]
  public void GeneratesNullableValueReferenceCollectionAndSerializableMembers() {
    var generated = RunAndGenerate("""
      public enum Choice : byte { None, One }
      public struct ChildValue : INetworkSerializable {
        public void Serialize(List<byte> bytes) { }
        public void Deserialize(byte[] bytes, ref uint index) { }
      }
      [GeneratedPacket]
      public partial class NullablePacket : IPacket {
        [PacketField] public string? Name;
        [PacketField] public uint? Count { get; set; }
        [PacketField] public Choice? Choice;
        [PacketField] public uint[]? Values;
        [PacketField] public List<string>? Tags;
        [PacketField] public List<Child>? Children;
        [PacketField] public Child? Child;
        [PacketField] public ChildValue? Value;
      }
      """);

    Assert.Equal(8, generated.Split("BoolSerialization.Serialize").Length - 1);
    Assert.Equal(8, generated.Split("BoolSerialization.Read").Length - 1);
    foreach (var expected in new[] {
      "UIntSerialization.Serialize(__packetField1.Value, bytes);",
      "ByteSerialization.Serialize((byte)__packetField2.Value, bytes);",
      "var __packetField4 = new global::System.Collections.Generic.List<string>();",
      "var __packetField5 = new global::System.Collections.Generic.List<global::Test.Child>();",
      "var __packetField6 = new global::Test.Child();",
      "var __packetField7 = new global::Test.ChildValue();",
    }) {
      Assert.Contains(expected, generated);
    }
  }

  [Fact]
  public void RejectsNullableSerializableTypesThatCannotBeConstructed() {
    var (runResult, _) = Run("""
      public interface IChild : INetworkSerializable { }
      [GeneratedPacket] public partial class NullablePacket : IPacket { [PacketField] public IChild? Child; }
      """);
    Assert.Equal("OPG008", Assert.Single(runResult.Results.Single().Diagnostics).Id);
  }

  [Fact]
  public void GeneratedNullableMembersRoundTripNullAndPresentValues() {
    var (_, compilation) = Run("""
      [GeneratedPacket]
      public partial class NullablePacket : IPacket {
        [PacketField] public string? Name;
        [PacketField] public uint? Count;
        [PacketField] public List<string>? Tags;
        [PacketField] public Child? Child;
      }
      public static class Harness {
        public static bool Verify() {
          var bytes = new List<byte>();
          new NullablePacket().Serialize(bytes);
          uint i = 0;
          var p = new NullablePacket();
          p.Deserialize(bytes.ToArray(), ref i);
          if (!bytes.SequenceEqual(new byte[] { 0, 0, 0, 0 }) || i != 4 ||
              p.Name != null || p.Count != null || p.Tags != null || p.Child != null) return false;
          bytes.Clear();
          new NullablePacket { Name = "hello", Count = 42, Tags = ["one", "two"], Child = new() { Value = 7 } }.Serialize(bytes);
          i = 0;
          p = new NullablePacket();
          p.Deserialize(bytes.ToArray(), ref i);
          return i == bytes.Count && p.Name == "hello" && p.Count == 42 &&
                 p.Tags?.SequenceEqual(["one", "two"]) == true && p.Child?.Value == 7;
        }
      }
      """);

    Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    using var stream = new MemoryStream();
    var emitResult = compilation.Emit(stream);
    Assert.True(emitResult.Success, string.Join(Environment.NewLine, emitResult.Diagnostics));
    var verify = System.Reflection.Assembly.Load(stream.ToArray()).GetType("Test.Harness")!.GetMethod("Verify")!;
    Assert.True((bool)verify.Invoke(null, null)!);
  }

  [Fact]
  public void ReportsInvalidPacketFieldsAndManualMethods() {
    var (runResult, _) = Run("""
      public class NotAPacket { [PacketField] public uint Value; }
      [GeneratedPacket] public partial class GeneratedNotPacket { }
      [GeneratedPacket] public class NotPartialPacket : IPacket { [PacketField] public uint Value; }
      [GeneratedPacket] public partial class UnsupportedPacket : IPacket { [PacketField] public object Value = new(); }
      [GeneratedPacket] public partial class ReadonlyPacket : IPacket { [PacketField] public readonly uint Value; }
      [GeneratedPacket] public partial class ManualPacket : IPacket {
        [PacketField] public uint Value;
        public void Serialize(List<byte> bytes) { }
        public void Deserialize(byte[] bytes, ref uint index) { }
      }
      """);

    var diagnostics = runResult.Results.Single().Diagnostics;
    foreach (var id in new[] { "OPG001", "OPG002", "OPG003", "OPG004", "OPG007" })
      Assert.Contains(diagnostics, d => d.Id == id);
    var manualWarnings = diagnostics.Where(d => d.Id == "OPG005").ToArray();
    Assert.Equal(2, manualWarnings.Length);
    Assert.All(manualWarnings, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
  }

  private static string RunAndGenerate(string body) {
    var (runResult, compilation) = Run(body);
    var result = Assert.Single(runResult.Results);
    Assert.Empty(result.Diagnostics);
    Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    return result.GeneratedSources.Single().SourceText.ToString();
  }

  private static (GeneratorDriverRunResult RunResult, Compilation OutputCompilation) Run(string body) {
    var source = $$"""
      {{Prelude}}
      #nullable enable
      namespace Test {
        using OpenPolytopia.Common.Network;
        using OpenPolytopia.Common.Network.Packets;
        using System.Linq;
        public sealed class Child : INetworkSerializable {
          public uint Value;
          public void Serialize(List<byte> bytes) => UIntSerialization.Serialize(Value, bytes);
          public void Deserialize(byte[] bytes, ref uint index) => Value = UIntSerialization.Read(bytes, ref index);
        }
      {{body}}
      }
      """;
    var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest));
    var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
      .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
    var compilation = CSharpCompilation.Create(
      "GeneratorTests", [tree], refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    var driver = CSharpGeneratorDriver.Create(new PacketGenerator())
      .RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);
    return (driver.GetRunResult(), outputCompilation);
  }
}
