namespace OpenPolytopia.PacketGenerator.Tests;

using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

/// <summary>
/// Packets that somebody could write, compiled together with the real protocol. Most of the tests also run what comes out: it's not
/// important what the code looks like, but that everything arrives.
/// </summary>
public class PacketGeneratorTest {
  /// <summary>What every snippet begins with. The list of all packets has its other half in there, as in the real one.</summary>
  private const string BEGINNING = """
    #nullable enable
    using System.Collections.Generic;
    using OpenPolytopia.Common.Network;
    using OpenPolytopia.Common.Network.Packets;
    namespace OpenPolytopia.Common.Network {
      public static partial class PacketCatalog { public static partial IPacket? Create(uint id); }
    }
    namespace Test {
      public enum Color : byte { Red, Green }
      public enum Deep : ulong { Low, High = 1ul << 40 }
      [Wire] public partial class Child { public uint Value; public List<string> Toys = new(); }
      [Wire] public partial struct Point { public short X, Y; }

    """;

  private static readonly MetadataReference[] _references = [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
    .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path))];

  private static CSharpCompilation Compile(string body) => CSharpCompilation.Create("Snippet",
    [CSharpSyntaxTree.ParseText($"{BEGINNING}{body}\n}}", new CSharpParseOptions(LanguageVersion.Latest))], _references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

  /// <summary>What the generator has to say about something.</summary>
  private static Diagnostic[] ComplaintsAbout(string body) =>
    [.. CSharpGeneratorDriver.Create(new PacketGenerator()).RunGenerators(Compile(body)).GetRunResult().Diagnostics];

  /// <summary>Compiles it with everything that is generated, and loads it.</summary>
  private static Assembly Load(string body) {
    CSharpGeneratorDriver.Create(new PacketGenerator()).RunGeneratorsAndUpdateCompilation(Compile(body), out var whole, out var complaints);
    Assert.Empty(complaints);
    using var stream = new MemoryStream();
    var result = whole.Emit(stream);
    Assert.True(result.Success, string.Join('\n', result.Diagnostics.Where(problem => problem.Severity == DiagnosticSeverity.Error)));
    return Assembly.Load(stream.ToArray());
  }

  private static object? Run(string body) => Load(body).GetType("Test.Program")!.GetMethod("Main")!.Invoke(null, null);

  /// <summary>Sends something to somebody who has never seen it.</summary>
  private const string SEND = """
    public static class Send {
      public static (T Back, int Length) Over<T>(T packet) where T : INetworkSerializable, new() {
        var bytes = new List<byte>();
        packet.Serialize(bytes);
        var (back, index) = (new T(), 0u);
        back.Deserialize(bytes.ToArray(), ref index);
        if (index != bytes.Count) throw new System.Exception($"{index} of {bytes.Count} bytes");
        return (back, bytes.Count);
      }
    }
    """;

  [Fact]
  public void EverythingPublicGoesOverInTheOrderInWhichItIsWritten() {
    var bytes = (byte[])Run("""
      [Packet(3)]
      public partial class Example : IPacket {
        public const byte NEVER = 9;
        public static byte Shared = 9;
        private byte _secret = 9;
        public byte First = 1;
        public byte Second { get; set; } = 2;
        [NotOnTheWire] public byte Mine = 9;
        public byte Worked => (byte)(First + _secret);
        public byte this[int i] { get => 9; set { } }
        public byte Third = 3, Fourth = 4;
      }
      public static class Program {
        public static byte[] Main() {
          var bytes = new List<byte>();
          new Example().Serialize(bytes);
          return bytes.ToArray();
        }
      }
      """)!;
    Assert.Equal([1, 2, 3, 4], bytes);
  }

  [Fact]
  public void EveryKindOfThingArrives() => Assert.Equal("", Run(SEND + """
    [Packet(1)]
    public partial class Everything : IPacket {
      public bool Bool; public byte Byte; public sbyte SByte; public short Short; public ushort UShort; public int Int; public uint UInt;
      public long Long; public ulong ULong; public string String = ""; public Color Color; public Deep Deep; public Godot.Vector2I Place;
      public byte[] Bytes = []; public uint[] UInts = []; public ulong[] ULongs = [];
      public List<uint> Numbers = []; public List<string> Words = []; public List<Child> Children = [];
      public Child Child = new(); public Point Point; public int @class;
    }
    public static class Program {
      public static string Main() {
        var sent = new Everything {
          Bool = true, Byte = 1, SByte = -2, Short = -3, UShort = 4, Int = -5, UInt = 6, Long = -7, ULong = 8, String = "è",
          Color = Color.Green, Deep = Deep.High, Place = new(-9, 10), Bytes = [11, 12], UInts = [13], ULongs = [14],
          Numbers = [15, 16], Words = ["a", ""], Children = [new Child { Value = 17, Toys = ["x"] }, new Child()],
          Child = new Child { Value = 18 }, Point = new Point { X = 19, Y = -20 }, @class = 21
        };
        var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        string Tell(Everything what) => System.Text.Json.JsonSerializer.Serialize(what, options);
        var (back, _) = Send.Over(sent);
        return Tell(back) == Tell(sent) ? "" : Tell(back);
      }
    }
    """));

  [Fact]
  public void WithAQuestionMarkSomethingMayBeMissing() => Assert.Equal("", Run(SEND + """
    [Packet(1)]
    public partial class Maybe : IPacket {
      public string? Name; public uint? Count; public Color? Color; public uint[]? Numbers; public List<string>? Words;
      public List<Child>? Children; public Child? Child; public Point? Point;
    }
    public static class Program {
      public static string Main() {
        var (nothing, length) = Send.Over(new Maybe());
        if (length != 8) return $"{length} bytes for nothing";
        if (nothing.Name != null || nothing.Count != null || nothing.Color != null || nothing.Numbers != null || nothing.Words != null ||
            nothing.Children != null || nothing.Child != null || nothing.Point != null) return "something has come out of nothing";
        var (all, _) = Send.Over(new Maybe {
          Name = "", Count = 0, Color = Test.Color.Green, Numbers = [], Words = ["one"], Children = [new Child { Value = 2 }],
          Child = new Child { Value = 3 }, Point = new Point { Y = 4 }
        });
        return (all.Name, all.Count, all.Color, all.Numbers?.Length, all.Words?[0]) == ("", 0u, Test.Color.Green, 0, "one") &&
          (all.Children?[0].Value, all.Child?.Value, all.Point?.Y) == (2u, 3u, (short)4) ? "" : "something has changed on the way";
      }
    }
    """));

  [Fact]
  public void ListsAreReplacedAndNotContinued() => Assert.Equal(1, Run("""
    [Packet(1)] public partial class Lists : IPacket { public List<uint> Numbers = [7]; }
    public static class Program {
      public static int Main() {
        var bytes = new List<byte>();
        new Lists().Serialize(bytes);
        var (used, index) = (new Lists { Numbers = [1, 2, 3] }, 0u);
        used.Deserialize(bytes.ToArray(), ref index);
        return used.Numbers.Count;
      }
    }
    """));

  [Fact]
  public void EveryPacketIsInTheCatalogWithItsNumber() => Assert.Equal("Second First Second:7 First:300 none", Run("""
    [Packet(300)] public partial class First : IPacket;
    [Packet(7)] public partial class Second : IPacket;
    public static class Program {
      public static string Main() => $"{PacketCatalog.Create(7)!.GetType().Name} {PacketCatalog.Create(300)!.GetType().Name} " +
        $"Second:{((IPacket)new Second()).Id} First:{((IPacket)new First()).Id} {PacketCatalog.Create(8)?.GetType().Name ?? "none"}";
    }
    """));

  [Fact]
  public void WhoeverWritesThemselvesOnlyGetsANumber() => Assert.Equal("5 42", Run("""
    [Packet(5)]
    public partial class ByHand : IPacket {
      public object? Anything;
      public void Serialize(List<byte> bytes) => bytes.Add(42);
      public void Deserialize(byte[] bytes, ref uint index) => index++;
    }
    public static class Program {
      public static string Main() {
        var bytes = new List<byte>();
        new ByHand().Serialize(bytes);
        return $"{((IPacket)new ByHand()).Id} {bytes[0]}";
      }
    }
    """));

  [Theory]
  [InlineData("OPG001", "[Packet(1)] public partial class Wrong;")]
  [InlineData("OPG002", "[Packet(1)] public class Wrong : IPacket;")]
  [InlineData("OPG003", "[Packet(1)] public partial class Wrong : IPacket { public object Value = new(); }")]
  [InlineData("OPG003", "[Wire] public partial class Wrong { public List<object> Values = []; }")]
  [InlineData("OPG004", "[Packet(1)] public partial class Wrong : IPacket { public readonly uint Value; }")]
  [InlineData("OPG004", "[Wire] public partial class Wrong { public uint Value { get; init; } }")]
  [InlineData("OPG005", "[Packet(1)] public partial class Wrong : IPacket { public void Serialize(List<byte> bytes) { } }")]
  [InlineData("OPG006", "[Wire] public partial class Wrong<T>;")]
  [InlineData("OPG006", "public partial class Outside { [Packet(1)] public partial class Wrong : IPacket; }")]
  [InlineData("OPG007", "[Wire] public partial class Wrong { public Bad Value = new(1); } [Wire] public partial class Bad(int size) { }")]
  [InlineData("OPG007", "public interface IThing : INetworkSerializable; [Wire] public partial class Wrong { public IThing? Value; }")]
  [InlineData("OPG008", "[Packet(4)] public partial class Wrong : IPacket; [Packet(4)] public partial class Other : IPacket;")]
  public void WhatIsWrongIsSaidWhereItIs(string expected, string body) {
    var complaint = Assert.Single(ComplaintsAbout(body));
    Assert.Equal((expected, DiagnosticSeverity.Error), (complaint.Id, complaint.Severity));
    var where = complaint.Location.SourceSpan;
    Assert.Contains($"{BEGINNING}{body}"[where.Start..where.End], new[] { "Wrong", "Value", "Values" });
  }

  /// <summary>Whoever types anywhere else doesn't have to wait for all the packets.</summary>
  [Fact]
  public void NothingHappensAsLongAsThePacketsStayTheSame() {
    const string packet = "[Packet(1)] public partial class Example : IPacket { public Child? Child; }";
    GeneratorDriver driver = CSharpGeneratorDriver.Create([new PacketGenerator().AsSourceGenerator()],
      driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
    driver = driver.RunGenerators(Compile($"{packet} public class Other {{ public int Before; }}"));
    driver = driver.RunGenerators(Compile($"{packet} public class Other {{ public string After = \"\"; }}"));
    var result = driver.GetRunResult().Results.Single();
    var outputs = result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(step => step.Outputs).ToList();
    Assert.NotEmpty(outputs);
    Assert.All(outputs, output => Assert.True(output.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged));
  }
}
