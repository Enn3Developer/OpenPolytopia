namespace OpenPolytopia.PacketGenerator;

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

[Generator]
public sealed class PacketGenerator : IIncrementalGenerator {
  private const string NetworkNs = "global::OpenPolytopia.Common.Network.";
  private const string PacketsNs = "OpenPolytopia.Common.Network.Packets.";
  private static readonly SymbolEqualityComparer Eq = SymbolEqualityComparer.Default;

  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var packets = context.SyntaxProvider.ForAttributeWithMetadataName(
      PacketsNs + "GeneratedPacketAttribute",
      static (node, _) => node is ClassDeclarationSyntax,
      static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol);
    var members = context.SyntaxProvider.ForAttributeWithMetadataName(
      PacketsNs + "PacketFieldAttribute",
      static (node, _) => node is VariableDeclaratorSyntax or PropertyDeclarationSyntax,
      static (ctx, _) => ctx.TargetSymbol);

    context.RegisterSourceOutput(
      context.CompilationProvider.Combine(packets.Collect()).Combine(members.Collect()),
      static (ctx, input) => Execute(input.Left.Left, input.Left.Right, input.Right, ctx));
  }

  private static void Execute(
    Compilation compilation,
    ImmutableArray<INamedTypeSymbol> generatedPackets,
    ImmutableArray<ISymbol> attributedMembers,
    SourceProductionContext context) {
    if (generatedPackets.IsDefaultOrEmpty && attributedMembers.IsDefaultOrEmpty) return;

    var packetInterface = compilation.GetTypeByMetadataName(PacketsNs + "IPacket");
    var serializableInterface = compilation.GetTypeByMetadataName("OpenPolytopia.Common.Network.INetworkSerializable");
    if (packetInterface is null || serializableInterface is null) return;

    void Report(DiagnosticDescriptor d, Location? loc, params object?[] args) =>
      context.ReportDiagnostic(Diagnostic.Create(d, loc, args));

    var packetSet = new HashSet<INamedTypeSymbol>(generatedPackets, Eq);
    foreach (var member in attributedMembers) {
      if (member.ContainingType is not null && !packetSet.Contains(member.ContainingType)) {
        Report(Diagnostics.GeneratedPacketRequired, MemberLocation(member), member.Name, member.ContainingType.ToDisplayString());
      }
    }

    foreach (var packet in generatedPackets.OrderBy(static p => p.ToDisplayString(), StringComparer.Ordinal)) {
      var members = attributedMembers
        .Where(m => Eq.Equals(m.ContainingType, packet))
        .Distinct(Eq)
        .OrderBy(static m => m.Locations.FirstOrDefault()?.SourceTree?.FilePath, StringComparer.Ordinal)
        .ThenBy(static m => m.Locations.FirstOrDefault()?.SourceSpan.Start ?? 0)
        .ToArray();

      if (!Implements(packet, packetInterface)) {
        Report(Diagnostics.PacketOnly, SyntaxLocation(packet), packet.ToDisplayString());
        continue;
      }

      var manualSerialize = FindManualMethod(packet, "Serialize", false);
      var manualDeserialize = FindManualMethod(packet, "Deserialize", true);
      if (members.Length > 0) {
        if (manualSerialize is not null) Report(Diagnostics.ManualImplementation, SyntaxLocation(manualSerialize), packet.Name, "Serialize");
        if (manualDeserialize is not null) Report(Diagnostics.ManualImplementation, SyntaxLocation(manualDeserialize), packet.Name, "Deserialize");
      }

      if (!IsPartial(packet)) {
        Report(Diagnostics.PartialRequired, SyntaxLocation(packet), packet.Name);
        continue;
      }
      if (packet.TypeKind != TypeKind.Class || packet.ContainingType is not null || packet.TypeParameters.Length != 0) {
        Report(Diagnostics.SimpleClassRequired, SyntaxLocation(packet), packet.Name);
        continue;
      }

      var plans = new List<(string Name, Strategy Strategy)>();
      var hasErrors = false;
      foreach (var member in members) {
        if (!IsWritable(member)) {
          Report(Diagnostics.WritableRequired, MemberLocation(member), member.Name);
          hasErrors = true;
          continue;
        }

        var type = member is IFieldSymbol f ? f.Type : ((IPropertySymbol)member).Type;
        var strategy = GetStrategy(type, serializableInterface, out var needsCtor);
        if (strategy is null) {
          Report(needsCtor ? Diagnostics.NullableConstructionRequired : Diagnostics.UnsupportedType,
            MemberLocation(member), member.Name, type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
          hasErrors = true;
          continue;
        }
        plans.Add((Escape(member.Name), strategy));
      }

      if (hasErrors || (manualSerialize is not null && manualDeserialize is not null)) continue;

      context.AddSource(GetHintName(packet),
        SourceText.From(Render(packet, plans, manualSerialize is null, manualDeserialize is null), Encoding.UTF8));
    }
  }

  private static bool Implements(ITypeSymbol type, INamedTypeSymbol targetInterface) =>
    Eq.Equals(type, targetInterface) || type.AllInterfaces.Any(c => Eq.Equals(c, targetInterface));

  private static bool IsPartial(INamedTypeSymbol type) => type.DeclaringSyntaxReferences
    .Select(r => r.GetSyntax()).OfType<ClassDeclarationSyntax>()
    .All(d => d.Modifiers.Any(SyntaxKind.PartialKeyword));

  private static bool IsWritable(ISymbol member) => member switch {
    IFieldSymbol f => !f.IsStatic && !f.IsConst && !f.IsReadOnly,
    IPropertySymbol p => !p.IsStatic && !p.IsIndexer && p.GetMethod is not null && p.SetMethod is { IsInitOnly: false },
    _ => false,
  };

  private static Strategy? GetStrategy(ITypeSymbol type, INamedTypeSymbol serializableInterface, out bool needsCtor) {
    needsCtor = false;
    var isNullableValue = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
    if (!isNullableValue && !(type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated))
      return GetNonNullableStrategy(type, serializableInterface);

    var underlyingType = isNullableValue
      ? ((INamedTypeSymbol)type).TypeArguments[0]
      : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
    var underlying = GetNonNullableStrategy(underlyingType, serializableInterface);
    if (underlying is null) return null;
    if (underlying.RequiresConstruction && !HasUsableParameterlessConstructor(underlyingType)) {
      needsCtor = true;
      return null;
    }
    return new Strategy(Kind.Nullable, underlying: underlying, underlyingType: FullName(underlyingType), isValueType: isNullableValue);
  }

  private static Strategy? GetNonNullableStrategy(ITypeSymbol type, INamedTypeSymbol serializableInterface) {
    if (type is INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } u })
      return IntegralHelper(u.SpecialType) is { } h ? new Strategy(Kind.Enum, h, FullName(u), FullName(type)) : null;
    if (IntegralHelper(type.SpecialType) is { } intHelper) return new Strategy(Kind.Read, intHelper);

    return FullName(type) switch {
      "bool" => new Strategy(Kind.Read, "BoolSerialization"),
      "string" => new Strategy(Kind.Read, "StringSerialization"),
      "global::Godot.Vector2I" => new Strategy(Kind.Read, "Vector2ISerialization"),
      "uint[]" => new Strategy(Kind.Read, "UIntArraySerialization"),
      "ulong[]" => new Strategy(Kind.Read, "ULongArraySerialization"),
      "global::System.Collections.Generic.List<string>" => new Strategy(Kind.Mutate, "StringListSerialization"),
      _ when type is INamedTypeSymbol { IsGenericType: true } n &&
             FullName(n.ConstructedFrom) == "global::System.Collections.Generic.List<T>" &&
             Implements(n.TypeArguments[0], serializableInterface) &&
             HasUsableParameterlessConstructor(n.TypeArguments[0]) => new Strategy(Kind.Mutate, "ListSerialization"),
      _ when Implements(type, serializableInterface) => Strategy.Serializable,
      _ => null,
    };
  }

  private static string? IntegralHelper(SpecialType type) => type switch {
    SpecialType.System_Byte => "ByteSerialization",
    SpecialType.System_SByte => "SByteSerialization",
    SpecialType.System_Int16 => "ShortSerialization",
    SpecialType.System_UInt16 => "UShortSerialization",
    SpecialType.System_Int32 => "IntSerialization",
    SpecialType.System_UInt32 => "UIntSerialization",
    SpecialType.System_Int64 => "LongSerialization",
    SpecialType.System_UInt64 => "ULongSerialization",
    _ => null,
  };

  private static bool HasUsableParameterlessConstructor(ITypeSymbol type) =>
    type.IsValueType || (type is INamedTypeSymbol { IsAbstract: false } named &&
      named.InstanceConstructors.Any(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public));

  private static IMethodSymbol? FindManualMethod(INamedTypeSymbol packet, string name, bool isDeserialize) =>
    packet.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(m =>
      !m.IsStatic && m.ReturnsVoid &&
      (m.Name == name || m.ExplicitInterfaceImplementations.Any(e => e.Name == name)) &&
      (isDeserialize
        ? m.Parameters.Length == 2 && m.Parameters[0].RefKind == RefKind.None &&
          m.Parameters[0].Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Byte } &&
          m.Parameters[1].RefKind == RefKind.Ref && m.Parameters[1].Type.SpecialType == SpecialType.System_UInt32
        : m.Parameters.Length == 1 && m.Parameters[0].RefKind == RefKind.None &&
          m.Parameters[0].Type is INamedTypeSymbol { Name: "List", Arity: 1 } list &&
          list.TypeArguments[0].SpecialType == SpecialType.System_Byte));

  private static string Render(
    INamedTypeSymbol packet, List<(string Name, Strategy Strategy)> members, bool genSerialize, bool genDeserialize) {
    var sb = new StringBuilder("// <auto-generated />\n#nullable enable\n");
    if (!packet.ContainingNamespace.IsGlobalNamespace) {
      sb.Append($"namespace {packet.ContainingNamespace.ToDisplayString()};\n\n");
    }
    sb.Append($"partial class {Escape(packet.Name)}\n{{\n");
    if (genSerialize) {
      sb.Append("  public void Serialize(global::System.Collections.Generic.List<byte> bytes)\n  {\n");
      for (var i = 0; i < members.Count; i++) members[i].Strategy.EmitSerialize(sb, members[i].Name, i, "    ");
      sb.Append("  }\n");
    }
    if (genDeserialize) {
      if (genSerialize) sb.Append('\n');
      sb.Append("  public void Deserialize(byte[] bytes, ref uint index)\n  {\n");
      for (var i = 0; i < members.Count; i++) members[i].Strategy.EmitDeserialize(sb, members[i].Name, i, "    ");
      sb.Append("  }\n");
    }
    if (members.Any(static m => m.Strategy.IsSerializable)) {
      if (genSerialize)
        sb.Append($"\n  private static void __SerializePacketField<T>(T value, global::System.Collections.Generic.List<byte> bytes)\n    where T : {NetworkNs}INetworkSerializable => value.Serialize(bytes);\n");
      if (genDeserialize)
        sb.Append($"\n  private static void __DeserializePacketField<T>(ref T value, byte[] bytes, ref uint index)\n    where T : {NetworkNs}INetworkSerializable => value.Deserialize(bytes, ref index);\n");
    }
    return sb.Append("}\n").ToString();
  }

  private static string FullName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
  private static string GetHintName(INamedTypeSymbol packet) =>
    FullName(packet).Replace("global::", "").Replace('<', '_').Replace('>', '_') + ".Packet.g.cs";
  private static string Escape(string id) => SyntaxFacts.GetKeywordKind(id) != SyntaxKind.None ? "@" + id : id;
  private static Location? MemberLocation(ISymbol member) => member.Locations.FirstOrDefault(static l => l.IsInSource);
  private static Location? SyntaxLocation(ISymbol symbol) =>
    symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax().GetLocation() ?? MemberLocation(symbol);

  private enum Kind { Read, Mutate, Serializable, Enum, Nullable }

  private sealed class Strategy(
    Kind kind, string? helper = null, string? serialized = null, string? declared = null,
    Strategy? underlying = null, string? underlyingType = null, bool isValueType = false) {
    public static readonly Strategy Serializable = new(Kind.Serializable);
    public bool IsSerializable => kind == Kind.Serializable || underlying?.IsSerializable == true;
    public bool RequiresConstruction => kind is Kind.Mutate or Kind.Serializable;

    public void EmitSerialize(StringBuilder sb, string m, int i, string ind) {
      if (kind != Kind.Nullable) {
        EmitSerializeValue(sb, $"this.{m}", ind);
        return;
      }
      var tmp = $"__packetField{i}";
      sb.Append($"{ind}var {tmp} = this.{m};\n{ind}{NetworkNs}BoolSerialization.Serialize({tmp} != null, bytes);\n{ind}if ({tmp} != null)\n{ind}{{\n");
      underlying!.EmitSerializeValue(sb, isValueType ? $"{tmp}.Value" : tmp, ind + "  ");
      sb.Append($"{ind}}}\n");
    }

    private void EmitSerializeValue(StringBuilder sb, string v, string ind) => sb.Append(kind switch {
      Kind.Serializable => $"{ind}__SerializePacketField({v}, bytes);\n",
      Kind.Enum => $"{ind}{NetworkNs}{helper}.Serialize(({serialized}){v}, bytes);\n",
      _ => $"{ind}{NetworkNs}{helper}.Serialize({v}, bytes);\n",
    });

    public void EmitDeserialize(StringBuilder sb, string m, int i, string ind) {
      if (kind == Kind.Nullable) {
        sb.Append($"{ind}if ({NetworkNs}BoolSerialization.Read(bytes, ref index))\n{ind}{{\n");
        underlying!.EmitDeserializeNullable(sb, m, i, underlyingType!, ind + "  ");
        sb.Append($"{ind}}}\n{ind}else\n{ind}{{\n{ind}  this.{m} = null;\n{ind}}}\n");
        return;
      }
      var tmp = $"__packetField{i}";
      sb.Append(kind switch {
        Kind.Read => $"{ind}this.{m} = {NetworkNs}{helper}.Read(bytes, ref index);\n",
        Kind.Enum => $"{ind}this.{m} = ({declared}){NetworkNs}{helper}.Read(bytes, ref index);\n",
        Kind.Mutate => $"{ind}{NetworkNs}{helper}.Deserialize(this.{m}, bytes, ref index);\n",
        _ => $"{ind}var {tmp} = this.{m};\n{ind}__DeserializePacketField(ref {tmp}, bytes, ref index);\n{ind}this.{m} = {tmp};\n",
      });
    }

    private void EmitDeserializeNullable(StringBuilder sb, string m, int i, string typeName, string ind) {
      if (!RequiresConstruction) {
        EmitDeserialize(sb, m, i, ind);
        return;
      }
      var tmp = $"__packetField{i}";
      sb.Append($"{ind}var {tmp} = new {typeName}();\n");
      sb.Append(kind == Kind.Mutate
        ? $"{ind}{NetworkNs}{helper}.Deserialize({tmp}, bytes, ref index);\n"
        : $"{ind}__DeserializePacketField(ref {tmp}, bytes, ref index);\n");
      sb.Append($"{ind}this.{m} = {tmp};\n");
    }
  }
}
